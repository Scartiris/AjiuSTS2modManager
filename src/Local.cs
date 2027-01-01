using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Mod archives never provide absolute destinations. The native picker supplies the ZIP.
// Only a verified, independent directory may cross the Mods boundary.
sealed class LocalMods
{
    const long MaxBytes = 1536L * 1024 * 1024;
    const int MaxEntries=6500;
    static readonly StringComparer Match=StringComparer.OrdinalIgnoreCase;
    static readonly Regex Reserved=new Regex(@"\A(CON|PRN|AUX|NUL|CLOCK\$|CONIN\$|CONOUT\$|LPT[0-9¹²³]|COM[0-9¹²³])\s*(\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Record=new Regex(@"\A\d{8}-\d{6}-[0-9a-f]{12}\z");
    static readonly Regex Unsupported=new Regex(@"\.(exe|msi|msix|cmd|bat|ps1|psm1|vbs|com|scr|lnk|url|reg|pif|hta|cpl|vbe|wsf|jse|wsh|scf|chm|js|py|sh|dylib|so)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    static readonly Func<string,InvalidDataException> Error=s=>new InvalidDataException(s);
    internal static void SafePart(string value)
    {
        if(String.IsNullOrWhiteSpace(value) || value.Length>148 || value.Trim()!=value ||
           value.EndsWith(".") || value.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
           Reserved.IsMatch(value) || value.Any(Char.IsControl) || value.IndexOf('\ufffd')>=0)
            throw Error("不支持的文件名或目录名，请检查压缩包。");
    }
    internal static string Under(string dir,string part)
    {
        string root=Path.GetFullPath(dir).TrimEnd('\\')+"\\", full=Path.GetFullPath(Path.Combine(root,part));
        if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase) || full.Length>245)
            throw Error("文件路径超出目标目录或长度限制。");
        return full;
    }
    internal static void CheckParents(string dir)
    {
        for(DirectoryInfo d=new DirectoryInfo(dir);d!=null;d=d.Parent)
        {
            FileAttributes attr;
            try {attr=File.GetAttributes(d.FullName);}
            catch(DirectoryNotFoundException){continue;}
            catch(FileNotFoundException){continue;}
            if((attr&FileAttributes.ReparsePoint)!=0 || (attr&FileAttributes.Directory)==0)
                throw Error("只允许操作独立的本地文件夹，已跳过链接或异常路径。");
        }
    }
    static void CheckTree(string path,int depth=0)
    {
        if(depth>18)throw Error("目录层级过深。");
        CheckParents(path);
        foreach(var f in new DirectoryInfo(path).GetFileSystemInfos())
        {
            if((f.Attributes&FileAttributes.ReparsePoint)!=0)throw Error("文件夹中含有链接，已停止操作。");
            if(f is DirectoryInfo)CheckTree(f.FullName,depth+1);
        }
    }
    internal static string Root(string game)
    {
        if(String.IsNullOrWhiteSpace(game)||!Path.IsPathRooted(game)||!File.Exists(Path.Combine(game,"SlayTheSpire2.exe")))
            throw Error("请先选择有效的游戏目录。");
        CheckParents(game);
        string root=Under(game,"Mods");
        CheckParents(root);
        return root;
    }
    static string Vault(string game)
    {
        Root(game);
        string dir=Under(game,@".SpireModDesk\Removed");
        CheckParents(dir);
        return dir;
    }
    static string Hash(FileStream stream)
    {
        using(var hash=SHA256.Create())
        {
            string result=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
            stream.Position=0;return result;
        }
    }
    static string Field(Map map,string name)
    {
        object val;return map!=null&&map.TryGetValue(name,out val)?Convert.ToString(val)??"":"";
    }
    static void Copy(ZipArchiveEntry entry,Stream dest)
    {
        using(var input=entry.Open())
        {
            byte[] buf=new byte[65536];long total=0;int n;
            while((n=input.Read(buf,0,buf.Length))!=0)
            {
                total+=n;
                if(total>entry.Length)throw Error("ZIP 解压长度不符。");
                dest.Write(buf,0,n);
            }
            if(total!=entry.Length)throw Error("压缩包不完整。");
        }
    }
    class Package
    {
        public Map Meta;
        public string Id,Folder,Target;
        public Dictionary<string,ZipArchiveEntry> Files=new Dictionary<string,ZipArchiveEntry>(Match);
    }
    static Package InspectZip(ZipArchive archive,string game,List<ModItem> existing,string privateRoot=null)
    {
        if(archive.Entries.Count>MaxEntries)throw Error("压缩包文件数超过 6500。");
        var map=new Dictionary<string,ZipArchiveEntry>(Match);
        long size=0;int jsonCount=0;
        var prop=typeof(ZipArchiveEntry).GetProperty("ExternalAttributes");
        foreach(var e in archive.Entries)
        {
            string path=e.FullName.Replace('/','\\');
            if(path.Length>236 || path.Length==0 || Path.IsPathRooted(path) || path.Contains(@"\\"))
                throw Error("ZIP 内含无效的路径。");
            string[] parts=path.TrimEnd('\\').Split('\\');
            if(parts.Length>16)throw Error("压缩包目录嵌套过深。");
            foreach(string part in parts)SafePart(part);
            if(prop!=null)
            {
                int attr=(int)prop.GetValue(e,null), mode=(attr>>16)&0xf000;
                if((attr&0x400)!=0 || (mode!=0&&mode!=0x4000&&mode!=0x8000))
                    throw Error("不支持包含链接或特殊文件的压缩包。");
            }
            if(path.EndsWith("\\")||parts[0]=="__MACOSX"||parts.Last()==".DS_Store")continue;
            if(Unsupported.IsMatch(path))throw Error("压缩包包含额外的程序、快捷方式或脚本。请选择只含 MOD 文件的 ZIP。");
            if(e.Length<0 || e.Length>MaxBytes-size)throw Error("解压后不能超过 1.5 GB。");
            size+=e.Length;
            if(map.ContainsKey(path))throw Error("压缩包中的文件重名。");
            map.Add(path,e);
        }
        var json=new JavaScriptSerializer { MaxJsonLength=1024*1024,RecursionLimit=32 };
        Map manifest=null;string stem="",basePath="";
        var manifestDirs=new HashSet<string>(Match);
        foreach(var pair in map.Where(x=>x.Key.EndsWith(".json",StringComparison.OrdinalIgnoreCase)))
        {
            if(pair.Value.Length>1024*1024)continue;
            if(++jsonCount>1024)throw Error("包含过多 JSON 文件。");
            Map data;
            using(var buf=new MemoryStream())
            {
                Copy(pair.Value,buf);
                try {data=json.DeserializeObject(Utf8.GetString(buf.ToArray()).TrimStart('\ufeff')) as Map;}
                catch(ArgumentException){continue;}
                catch(InvalidOperationException){continue;}
            }
            if(data==null||!data.ContainsKey("id"))continue;
            string id=data["id"] as string;
            if(String.IsNullOrWhiteSpace(id))continue;
            string file=Path.GetFileNameWithoutExtension(pair.Key),pre=Path.GetDirectoryName(pair.Key);
            if(pre!="")pre+="\\";
            if(!data.ContainsKey("has_dll")&&!data.ContainsKey("has_pck")&&
                !data.ContainsKey("hasDll")&&!data.ContainsKey("hasPck")&&
                !Match.Equals(file,"manifest")&&!Match.Equals(file,"mod_manifest")&&
                !map.ContainsKey(pre+file+".dll")&&!map.ContainsKey(pre+file+".pck"))continue;
            if(manifest!=null&&privateRoot==null)throw Error("此 ZIP 含多个 MOD。请将每个 MOD 单独打包。");
            if(!manifestDirs.Add(pre))
                throw Error("每个子 MOD 需使用独立目录。");
            // Only the creator may unpack a tree. Determine the parent independently of ZIP entry order.
            if(manifest==null||pre.Length<basePath.Length){manifest=data;stem=id;basePath=pre;}
        }
        if(manifest==null)throw Error("找不到有效的《杀戮尖塔 2》MOD 清单。请确认压缩包中包含对应 JSON。");
        if(manifestDirs.Any(p=>!p.StartsWith(basePath,StringComparison.OrdinalIgnoreCase)))
            throw Error("请选择主 MOD 所在的文件夹。首层需有一份主清单，每个子 MOD 放在独立子目录中。");
        SafePart(stem);
        if(existing.Any(m=>Match.Equals(m.id,stem)))throw Error("已有同名 MOD ID「"+stem+"」。请先检查重复订阅或移出旧版。");
        var pkg=new Package { Id=stem,Folder=stem,Target=privateRoot??Under(Root(game),stem) };
        if(Directory.Exists(pkg.Target)||File.Exists(pkg.Target))throw Error("同名目录或文件已存在，未覆盖原有内容。");
        foreach(var pair in map)
        {
            if(!pair.Key.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))continue;
            string relative=pair.Key.Substring(basePath.Length);
            Under(pkg.Target,relative);
            pkg.Files.Add(relative,pair.Value);
        }
        foreach(string ext in new[]{"dll","pck"})
        {
            bool declared;
            string value=Field(manifest,"has_"+ext);
            if(value=="")value=Field(manifest,ext=="dll"?"hasDll":"hasPck");
            ZipArchiveEntry payload;
            if(Boolean.TryParse(value,out declared)&&declared&&
               (!pkg.Files.TryGetValue(stem+"."+ext,out payload)||payload.Length==0))
                throw Error("清单声明的文件缺失或为空，请检查 "+stem+"."+ext);
        }
        // An official uploader workspace keeps its metadata one level above content.
        // Restore only the documented sibling files for publishing. Never install them as MOD files.
        if(privateRoot!=null&&basePath.EndsWith("content\\",StringComparison.OrdinalIgnoreCase)){
            string root=basePath.Substring(0,basePath.Length-"content\\".Length);
            if((root==""||root.EndsWith("\\",StringComparison.Ordinal))&&map.ContainsKey(root+"workshop.json")){
                var workspace=new Dictionary<string,ZipArchiveEntry>(Match);
                foreach(var item in pkg.Files)workspace.Add("content\\"+item.Key,item.Value);
                string cover=AuthorWorkspace.CoverFiles.FirstOrDefault(name=>map.ContainsKey(root+name));
                if(cover!=null)workspace.Add(cover,map[root+cover]);
                foreach(string file in new[]{"workshop.json","description.txt","mod_id.txt","uploaded_content.txt"}){
                    ZipArchiveEntry entry;
                    if(map.TryGetValue(root+file,out entry))workspace.Add(file,entry);
                }
                pkg.Files=workspace;
            }
        }
        pkg.Meta=new Map{{"id",stem},{"name",Field(manifest,"name")},{"version",Field(manifest,"version")},
             {"target",pkg.Target},{"count",pkg.Files.Count},{"bytes",pkg.Files.Values.Sum(x=>x.Length)},
             {"dll",pkg.Files.Keys.Any(x=>x.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))},
             {"excluded",map.Count-pkg.Files.Count}};
        return pkg;
    }

    // Publication reads the ZIP into an isolated temporary tree, never into Mods.
    // File names, declared sizes, duplicate manifests and payload checks are shared with installation.
    internal static int ExpandForAuthor(string file,string staging,out string digest)
    {
        if(!Match.Equals(Path.GetExtension(file),".zip"))throw Error("请选择 ZIP 压缩包。");
        CheckParents(Path.GetDirectoryName(file));
        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw Error("请选择普通 ZIP 文件。");
        if(Directory.Exists(staging)||File.Exists(staging))throw Error("临时路径已存在，请重试。");
        CheckParents(staging);
        string pending=Under(staging,"Files");
        using(var stream=File.OpenRead(file))
        {
            if(stream.Length>MaxBytes)throw Error("ZIP 文件不能超过 1.5 GB。");
            digest=Hash(stream);
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read,true))
            {
                var pkg=InspectZip(archive,"",new List<ModItem>(),pending);
                Directory.CreateDirectory(pending);
                foreach(var entry in pkg.Files)
                {
                    string path=Under(pending,entry.Key),dir=Path.GetDirectoryName(path);
                    CheckParents(dir);Directory.CreateDirectory(dir);
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))Copy(entry.Value,output);
                }
                CheckTree(pending);
                return (int)pkg.Meta["excluded"];
            }
        }
    }
    internal static void CheckArchive(string path,string digest)
    {
        CheckParents(Path.GetDirectoryName(path));
        if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw Error("ZIP 已移动或被替换，请重新选择。");
        using(var stream=File.OpenRead(path))
        {
            if(stream.Length>MaxBytes||Hash(stream)!=digest)throw Error("预览后 ZIP 已变更，请重新选择并核对内容。");
        }
    }
    string zipPath="",digest="",location="";
    public void Clear(){zipPath=digest=location="";}
    public Map Preview(string file,string game,List<ModItem> existing)
    {
        Clear();Root(game);
        if(!Match.Equals(Path.GetExtension(file),".zip"))throw Error("请选择 ZIP 文件。");
        using(var stream=File.OpenRead(file))
        {
            if(stream.Length>MaxBytes)throw Error("ZIP 文件不能超过 1.5 GB。");
            string sha=Hash(stream);
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true))
            {
                var pkg=InspectZip(zip,game,existing);
                zipPath=file;digest=sha;location=game;
                pkg.Meta["archive"]=Path.GetFileName(file);
                return pkg.Meta;
            }
        }
    }
    internal static void Cleanup(string dir)
    {
        // Only this operation's private, unpredictable staging directory.
        try
        {
            if(!Directory.Exists(dir)||!Regex.IsMatch(Path.GetFileName(dir),@"\Aprepare-[0-9a-f]{32}\z")||
                !Match.Equals(Directory.GetParent(dir).Name,".SpireModDesk"))return;
            CheckTree(dir);
            Directory.Delete(dir,true);
        }
        catch {}
    }
    public void Install(string game,List<ModItem> installed,Action check)
    {
        if(location!=game||digest==""||zipPath=="")throw Error("请重新选择 ZIP。");
        check();
        string file=zipPath,sha=digest;Clear();
        using(var stream=File.OpenRead(file))
        {
            if(Hash(stream)!=sha)throw Error("预览后压缩包已更改，请重新选择。");
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read,true))
            {
                var pkg=InspectZip(archive,game,installed);
                string staging=Under(game,(@".SpireModDesk\prepare-"+Guid.NewGuid().ToString("N")));
                string pending=Under(staging,"Mods");
                if(Directory.Exists(staging))throw Error("临时目录已存在，请重试。");
                CheckParents(pending);
                Directory.CreateDirectory(pending);
                try
                {
                    foreach(var pair in pkg.Files)
                    {
                        string path=Under(pending,pair.Key);
                        string dir=Path.GetDirectoryName(path);CheckParents(dir);Directory.CreateDirectory(dir);
                        using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            Copy(pair.Value,output);
                    }
                    var alerts=new List<string>();
                    var test=Scanner.Scan(staging,null,alerts);
                    if(test.Count!=1||test[0].id!=pkg.Id||!Match.Equals(test[0].path,pending)||
                       test[0].warnings.Any(s=>s.StartsWith("缺少文件")||s.StartsWith("空文件")))
                        throw Error("解压后未通过 MOD 清单检查，安装已取消。");
                    check();
                    CheckTree(pending);Directory.CreateDirectory(Root(game));CheckParents(pkg.Target);
                    Directory.Move(pending,pkg.Target);
                }
                finally {Cleanup(staging);}
            }
        }
    }
    public static void Remove(string game,ModItem item,List<ModItem> mods,Action check)
    {
        check();
        if(item.source!="mods_directory" || !String.IsNullOrEmpty(item.workshop))throw Error("不能移出创意工坊内容。");
        string source=Path.GetFullPath(item.path);
        string folder=Path.GetFileName(source);SafePart(folder);
        if(!Match.Equals(Path.GetDirectoryName(source),Root(game))||!File.Exists(item.manifest)||
           mods.Count(m=>Match.Equals(m.path,source)||m.path.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase))!=1)
            throw Error("仅支持移出 Mods 下的独立单一 MOD 文件夹。");
        CheckTree(source);
        string key=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,12);
        string dir=Under(Vault(game),key);
        string target=Under(dir,folder);
        CheckParents(dir);Directory.CreateDirectory(dir);
        check();Directory.Move(source,target);
    }
    static string Stored(string game,string key)
    {
        if(String.IsNullOrEmpty(key)||!Record.IsMatch(key))throw Error("移出记录无效。");
        string dir=Under(Vault(game),key);CheckParents(dir);
        string[] dirs=Directory.GetDirectories(dir);
        if(dirs.Length!=1)throw Error("没有可还原的唯一目录。");
        SafePart(Path.GetFileName(dirs[0]));CheckParents(dirs[0]);
        return dirs[0];
    }
    public static List<Map> ListRemoved(string game)
    {
        string path=Vault(game);
        var items=new List<Map>();
        if(!Directory.Exists(path))return items;
        foreach(string dir in Directory.GetDirectories(path).OrderByDescending(x=>x))
        {
            string k=Path.GetFileName(dir);
            if(!Record.IsMatch(k))continue;
            try
            {
                string source=Stored(game,k);
                items.Add(new Map{{"key",k},{"name",Path.GetFileName(source)},
                    {"time",k.Substring(0,4)+"-"+k.Substring(4,2)+"-"+k.Substring(6,2)+" "+k.Substring(9,2)+":"+k.Substring(11,2)}});
            }
            catch(IOException){} catch(InvalidDataException){} catch(UnauthorizedAccessException){}
        }
        return items;
    }
    public static void Restore(string game,string key,List<ModItem> installed,Action check)
    {
        check();
        string source=Stored(game,key),dir=Path.GetDirectoryName(source);
        string target=Under(Root(game),Path.GetFileName(source));
        if(Directory.Exists(target)||File.Exists(target))throw Error("同名 MOD 目录已存在。为避免覆盖，未还原。");
        CheckTree(source);
        var list=Scanner.ScanDirectory(source,new List<string>());
        if(list.Count!=1||!Match.Equals(list[0].path,source))throw Error("移出的文件夹内容已变化，未能识别独立 MOD。");
        if(installed.Any(m=>Match.Equals(m.id,list[0].id)))throw Error("已安装相同 ID 的 MOD，请先处理重复项。");
        Directory.CreateDirectory(Root(game));CheckParents(target);check();Directory.Move(source,target);
        try{Directory.Delete(dir,false);}catch{}
    }
}
