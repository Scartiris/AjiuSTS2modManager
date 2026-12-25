using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

// A separate library of candidates. Only mods actually installed under Mods or Steam count as active.
sealed class FolderLibrary
{
    public List<ModItem> Found=new List<ModItem>();
    public List<Map> Loose=new List<Map>();
    public List<string> Warnings=new List<string>();
    public string Root="";
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    public static bool Below(string dir,string root)
    {
        string d=Path.GetFullPath(dir).TrimEnd('\\')+"\\", r=Path.GetFullPath(root).TrimEnd('\\')+"\\";
        return d.StartsWith(r,StringComparison.OrdinalIgnoreCase);
    }
    public static IEnumerable<FileInfo> Files(string root,int max)
    {
        if(!Directory.Exists(root))yield break;
        LocalMods.CheckParents(root);
        var queue=new Queue<DirectoryInfo>();
        queue.Enqueue(new DirectoryInfo(root));
        while(queue.Count>0)
        {
            var dir=queue.Dequeue();
            foreach(var item in dir.EnumerateFileSystemInfos())
            {
                if(--max<0)throw new InvalidDataException("文件太多，请选择范围更小的 MOD 目录。");
                if((item.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                if(item is DirectoryInfo)
                {
                    if(item.Name==".git"||item.Name==".vs"||item.Name==".SpireModDesk"||
                       item.Name==".godot"||item.Name=="node_modules")continue;
                    if(item.FullName.Substring(root.Length).Count(c=>c=='\\')<=16)queue.Enqueue((DirectoryInfo)item);
                }
                else if(item is FileInfo)yield return (FileInfo)item;
            }
        }
    }
    public static FolderLibrary Read(string root,List<ModItem> known)
    {
        var data=new FolderLibrary{Root=root};
        if(String.IsNullOrEmpty(root)||!Directory.Exists(root))return data;
        if(Path.GetPathRoot(root).TrimEnd('\\')==root.TrimEnd('\\'))throw new InvalidDataException("请选择 MOD 文件夹，不能直接扫描整个磁盘。");
        var files=new List<FileInfo>();
        try
        {
            files.AddRange(Files(root,26000));
            data.Found=known==null?Scanner.ScanDirectory(root,data.Warnings):known.Where(m=>m.source=="mods_directory"&&Below(m.path,root)).ToList();
            var locations=new HashSet<string>(data.Found.Select(m=>m.path),Ignore);
            var complete=new HashSet<string>(data.Found.Select(m=>m.manifest),Ignore);
            foreach(var f in files)
            {
                string ext=f.Extension.ToLowerInvariant();
                if(complete.Contains(f.FullName))continue;
                bool zip=ext==".zip"||ext==".rar"||ext==".7z";
                if(!zip&&ext!=".dll"&&ext!=".pck"&&ext!=".json")continue;
                if(!zip && locations.Any(dir=>Below(f.DirectoryName,dir)))continue;
                string stem=Path.GetFileNameWithoutExtension(f.Name);
                if(ext==".json"&&!Ignore.Equals(stem,"manifest")&&!Ignore.Equals(stem,"mod_manifest")&&
                   !File.Exists(Path.ChangeExtension(f.FullName,".dll"))&&!File.Exists(Path.ChangeExtension(f.FullName,".pck")))continue;
                string status=zip?(ext==".zip"?"ZIP 压缩包":"压缩包 · 请先解压"):ext==".json"?"清单待检查":"未匹配有效清单";
                data.Loose.Add(new Map{{"name",f.Name},{"path",f.FullName},{"status",status},{"zip",ext==".zip"},{"bytes",f.Length}});
                if(data.Loose.Count==300){data.Warnings.Add("仅显示前 300 个待检查文件。");break;}
            }
        }
        catch(Exception e){data.Warnings.Add(e.Message);}
        return data;
    }
    public object Info()
    {
        return new {root=Root,mods=Found.Select(m=>new {m.name,m.id,m.path,m.version,m.dll,m.pck,m.warnings}).ToArray(),loose=Loose,warnings=Warnings};
    }
}

// Inspect the exact set of distributable files before installing or submitting.
// Staging is private, short-lived and always outside the source tree.
sealed class ContentSet
{
    public class Part
    {
        public string relative;
        public long bytes;
        internal long stamp;
        internal byte[] digest;
    }
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    static readonly HashSet<string> Skip=new HashSet<string>(new[]{".git",".vs",".idea","node_modules","obj","bin",".godot",".vscode","__MACOSX","logs","saves","backups"},Ignore);
    static readonly HashSet<string> Exclude=new HashSet<string>(new[]{
        ".exe",".bat",".cmd",".ps1",".psm1",".reg",".url",".lnk",".sh",".py",".vbs",".com",".scr",".pif",".msi",".msix",".hta",".vbe",".js",".wsf",".cpl",".chm",".jse",".wsh",".scf",".so",".dylib",
        ".cs",".csproj",".sln",".user",".pdb",".tmp",".bak",".log",".dmp",".config",".zip",".rar",".7z",".save",".pem",".key",".spirekey",".dpapi",".spdelta",".channel",".pfx",".p12",".cer",".dat.old",".cache",".db",".sqlite"
    },Ignore);
    public readonly string Root;
    public readonly ModItem Mod;
    public readonly ModItem[] Members;
    public readonly List<Part> Items=new List<Part>();
    public long Size;
    public int Excluded;
    public readonly List<string> Omitted=new List<string>();
    public readonly string ContentKey="";
    public ContentSet(string source,bool publisher,bool fingerprint=true)
    {
        Root=Path.GetFullPath(source).TrimEnd('\\');
        if(!Directory.Exists(Root)||Root.Length<4||Path.GetFileName(Root).Equals("Mods",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请选择单个 MOD 的独立目录。");
        var files=FolderLibrary.Files(Root,16000).ToList();
        var scanErrors=new List<string>();
        var entries=Scanner.ScanDirectory(Root,scanErrors);
        var top=entries.Where(m=>Ignore.Equals(m.path,Root)).ToArray();
        if(!publisher&&(entries.Count!=1||top.Length!=1))
            throw new InvalidDataException("请直接选择仅含一个 MOD 的文件夹，清单应放在该文件夹首层。");
        if(publisher&&scanErrors.Count!=0)
            throw new InvalidDataException("无法完整检查上传目录，请先处理以下问题。"+Environment.NewLine+scanErrors[0]);
        if(top.Length!=1)
            throw new InvalidDataException("请选择主 MOD 所在的文件夹。首层需有一份主清单，每个子 MOD 放在独立子目录中。");
        Mod=top[0];
        Members=entries.OrderBy(m=>m==Mod?0:1).ThenBy(m=>m.path,Ignore).ToArray();
        var ids=new HashSet<string>(Ignore);
        var paths=new HashSet<string>(Ignore);
        foreach(var m in Members){
            LocalMods.SafePart(m.id);
            if(!ids.Add(m.id))throw new InvalidDataException("上传包内有重复的 MOD ID。"+Environment.NewLine+m.id);
            if(!paths.Add(m.path))throw new InvalidDataException("每个子 MOD 需使用独立目录。"+Environment.NewLine+m.path);
        }
        foreach(var f in files)
        {
            string relative=f.FullName.Substring(Root.Length+1);
            string[] parts=relative.Split('\\');
            if(parts.Any(p=>p.StartsWith(".")||Skip.Contains(p))||Exclude.Contains(f.Extension)||
               (f.Attributes&(FileAttributes.Hidden|FileAttributes.System))!=0||
               Ignore.Equals(f.Name,"SpireModDesk.latest.json")||Ignore.Equals(f.Name,"Thumbs.db")||Ignore.Equals(f.Name,"desktop.ini")||
               Ignore.Equals(f.Name,"steam_appid.txt")||Ignore.Equals(f.Name,"steam_api64.dll")||
               (publisher&&Regex.IsMatch(f.Name,@"(?i)^(?:preferences\.cfg|workshop\.json|mod_id\.txt|uploaded_content\.txt|steam_api\.dll|.*\.(?:userprefs|jse|wsh|scf|kdbx|snk|ppk|keystore))$"))||
               Regex.IsMatch(f.Name,@"(?i)^(?:mod_launch_last_plan|credentials?|settings\.save|secrets?|tokens?|passwords?)(?:[.-]|$)"))
            { Excluded++;if(publisher&&Omitted.Count<100)Omitted.Add(relative);continue; }
            foreach(string p in parts)LocalMods.SafePart(p);
            if(!Below(f.FullName))throw new InvalidDataException("文件不属于所选目录。");
            if(Items.Count>=6500||f.Length>1536L*1024*1024-Size)throw new InvalidDataException("单个 MOD 不能超过 6500 个文件或 1.5 GB。");
            Size+=f.Length;
            Items.Add(new Part{relative=relative,bytes=f.Length,stamp=f.LastWriteTimeUtc.Ticks});
        }
        // Validate the distributable set, not just files that happened to be present before filtering.
        var included=new HashSet<string>(Items.Where(x=>x.bytes>0).Select(x=>x.relative),Ignore);
        foreach(var m in Members){
            string prefix=m==Mod?"":m.path.Substring(Root.Length+1)+"\\";
            foreach(string name in new[]{Path.GetFileName(m.manifest),m.dll?m.id+".dll":null,m.pck?m.id+".pck":null})
                if(name!=null&&!included.Contains(prefix+name))
                    throw new InvalidDataException("缺少清单或清单要求的有效 DLL / PCK 文件。"+Environment.NewLine+prefix+name);
        }
        Items.Sort((a,b)=>Ignore.Compare(a.relative,b.relative));
        if(publisher&&fingerprint)ContentKey=UploadReview.Key(Items,Root);
    }
    bool Below(string path){return FolderLibrary.Below(path,Root);}
    public object Info(){return new {root=Root,id=Mod.id,name=Mod.name,version=Mod.version,description=Mod.description,dll=Mod.dll,bytes=Size,files=Items,excluded=Excluded,warnings=Mod.warnings};}
    public void Copy(string target)
    {
        if(Below(target)||Directory.Exists(target)||File.Exists(target))throw new InvalidDataException("需要空的独立暂存目录。");
        LocalMods.CheckParents(target);
        Directory.CreateDirectory(target);
        foreach(var part in Items)
        {
            var f=new FileInfo(Path.Combine(Root,part.relative));
            LocalMods.CheckParents(f.DirectoryName);
            if(!f.Exists||f.Length!=part.bytes||f.LastWriteTimeUtc.Ticks!=part.stamp||(f.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("文件在预览后发生变化，请重新选择目录。");
            string path=LocalMods.Under(target,part.relative);
            LocalMods.CheckParents(Path.GetDirectoryName(path));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var read=File.OpenRead(f.FullName))
            using(var write=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                if(part.digest==null)read.CopyTo(write);
                else
                {
                    using(var sha=System.Security.Cryptography.SHA256.Create())
                    {
                        byte[] buf=new byte[1024*128];int count;
                        while((count=read.Read(buf,0,buf.Length))>0){
                            write.Write(buf,0,count);sha.TransformBlock(buf,0,count,null,0);
                        }
                        sha.TransformFinalBlock(new byte[0],0,0);
                        if(!part.digest.SequenceEqual(sha.Hash))throw new IOException("文件内容在预览后发生变化，请重新选择分发目录。");
                    }
                }
            }
            if(new FileInfo(path).Length!=part.bytes)throw new IOException("复制不完整，已停止。");
        }
    }
    public void Install(string game,List<ModItem> existing,Action check)
    {
        check();
        if(existing.Any(m=>Ignore.Equals(m.id,Mod.id)))throw new InvalidOperationException("本机已安装相同 ID，请检查订阅或先移出旧版本。");
        string root=LocalMods.Root(game),to=LocalMods.Under(root,Mod.id);
        if(Directory.Exists(to)||File.Exists(to))throw new IOException("目标已存在，未覆盖。");
        string tmp=LocalMods.Under(game,@".SpireModDesk\prepare-"+Guid.NewGuid().ToString("N"));
        string staging=LocalMods.Under(tmp,"Mods");
        try
        {
            Copy(staging);
            var scanned=Scanner.Scan(tmp,null,new List<string>());
            if(scanned.Count!=1||scanned[0].id!=Mod.id)throw new InvalidDataException("暂存的 MOD 未通过清单检查。");
            check();Directory.CreateDirectory(root);LocalMods.CheckParents(to);Directory.Move(staging,to);
        }
        finally{LocalMods.Cleanup(tmp);}
    }
}

static class Artwork
{
    static string PathName {get{return Path.Combine(Entry.Home,"cover.jpg");}}
    public static string Read()
    {
        if(!File.Exists(PathName)||new FileInfo(PathName).Length>8*1024*1024)return "";
        return "data:image/jpeg;base64,"+Convert.ToBase64String(File.ReadAllBytes(PathName));
    }
    public static string Set(string path)
    {
        if(path==""){if(File.Exists(PathName))File.Delete(PathName);return "";}
        if(new FileInfo(path).Length>48*1024*1024)throw new InvalidDataException("封面文件不能超过 48 MB。");
        Directory.CreateDirectory(Entry.Home);
        string tmp=PathName+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var input=Image.FromFile(path))
            {
                if(input.Width<16 || input.Height<16 || (long)input.Width*input.Height>48000000L)throw new InvalidDataException("图片尺寸无效或超过 4800 万像素。");
                double scale=Math.Min(1,Math.Min(2400.0/input.Width,1600.0/input.Height));
                using(var pic=new Bitmap(Math.Max(1,(int)(input.Width*scale)),Math.Max(1,(int)(input.Height*scale))))
                using(var g=Graphics.FromImage(pic))
                {
                    g.Clear(Color.FromArgb(40,22,36));
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(input,0,0,pic.Width,pic.Height);
                    var codec=ImageCodecInfo.GetImageEncoders().First(x=>x.MimeType=="image/jpeg");
                    using(var pars=new EncoderParameters(1))
                    {
                        pars.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,94L);
                        pic.Save(tmp,codec,pars);
                    }
                }
            }
            if(new FileInfo(tmp).Length>8*1024*1024)throw new InvalidDataException("压缩后的图片仍超过 8 MB。");
            if(File.Exists(PathName))File.Replace(tmp,PathName,null);else File.Move(tmp,PathName);
            return Read();
        }
        finally{try{File.Delete(tmp);}catch{}}
    }
}
