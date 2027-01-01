using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Globalization;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// The game's review service indexes each version by the exact files sent to Steam.
// Reference for the file format and status endpoint: megacrit/sts2-mod-uploader v0.4.0.
static class UploadReview
{
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    internal static bool ValidKey(string s){return Regex.IsMatch(s??"",@"\A[0-9a-f]{64}\z");}
    static void Number(Stream s,long n)
    {
        for(int i=7;i>=0;i--)s.WriteByte((byte)(n>>(i*8)));
    }
    public static string Key(List<ContentSet.Part> records,string root)
    {
        var files=records.Select(x=>new KeyValuePair<byte[],ContentSet.Part>(Utf8.GetBytes(x.relative.Replace('\\','/')),x)).ToList();
        files.Sort(delegate(KeyValuePair<byte[],ContentSet.Part> a,KeyValuePair<byte[],ContentSet.Part> b){
            int len=Math.Min(a.Key.Length,b.Key.Length);
            for(int i=0;i<len;i++){int diff=a.Key[i]-b.Key[i];if(diff!=0)return diff;}
            return a.Key.Length-b.Key.Length;
        });
        using(var stream=new MemoryStream())
        using(var hash=SHA256.Create()){
            foreach(var r in files)
            {
                var item=r.Value;
                var f=new FileInfo(Path.Combine(root,item.relative));
                LocalMods.CheckParents(f.DirectoryName);
                if(!f.Exists||f.Length!=item.bytes||f.LastWriteTimeUtc.Ticks!=item.stamp||(f.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("文件正在变化，请等编译完成后再选择。");
                using(var src=File.OpenRead(f.FullName))item.digest=hash.ComputeHash(src);
                Number(stream,r.Key.Length);stream.Write(r.Key,0,r.Key.Length);
                Number(stream,item.bytes);stream.Write(item.digest,0,item.digest.Length);
            }
            stream.Position=0;
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        }
    }
    // One Workshop item can contain several MODs. Hash the whole installed item,
    // without the exclusions applied to author uploads. Do not send file names.
    internal static Map Installed(ModItem mod,IEnumerable<string> roots)
    {
        ulong id;
        if(mod.source!="steam_workshop"||!UInt64.TryParse(mod.workshop,NumberStyles.None,CultureInfo.InvariantCulture,out id)||id==0)
            throw new InvalidDataException("请重新扫描后再核对文件。");
        string root=roots.FirstOrDefault(r=>FolderLibrary.Below(mod.manifest,Path.Combine(r,mod.workshop)));
        if(root==null)throw new InvalidDataException("请重新扫描后再核对文件。");
        string dir=Path.GetFullPath(Path.Combine(root,mod.workshop)).TrimEnd('\\');
        LocalMods.CheckParents(dir);
        ulong manifest;
        long expected=SteamWorkshopCache.InstalledSize(root,id,out manifest);
        if(expected<=0)return new Map{{"state","no-record"}};
        var list=new List<ContentSet.Part>();
        var pending=new Queue<DirectoryInfo>();pending.Enqueue(new DirectoryInfo(dir));
        long size=0;int count=0;
        while(pending.Count>0){
            var here=pending.Dequeue();
            LocalMods.CheckParents(here.FullName);
            foreach(var node in here.EnumerateFileSystemInfos()){
                if(++count>16000||(node.Attributes&FileAttributes.ReparsePoint)!=0)
                    return new Map{{"state","unsupported"}};
                if(node is DirectoryInfo){pending.Enqueue((DirectoryInfo)node);continue;}
                var f=(FileInfo)node;
                if(f.Length>1536L*1024*1024-size)return new Map{{"state","unsupported"}};
                size+=f.Length;
                list.Add(new ContentSet.Part{relative=f.FullName.Substring(dir.Length+1),bytes=f.Length,stamp=f.LastWriteTimeUtc.Ticks});
            }
        }
        var data=new Map{{"expected",expected},{"bytes",size},{"count",list.Count},{"state","changed"}};
        if(expected!=size||list.Count==0)return data;
        string digest=Key(list,dir);
        ulong after;
        if(SteamWorkshopCache.InstalledSize(root,id,out after)!=expected||after!=manifest)
            throw new IOException("文件已更新，请重新扫描。");
        foreach(var item in list){
            var f=new FileInfo(Path.Combine(dir,item.relative));
            if(!f.Exists||f.Length!=item.bytes||f.LastWriteTimeUtc.Ticks!=item.stamp||(f.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("文件已更新，请重新扫描。");
        }
        data["state"]="ready";data["key"]=digest;
        return data;
    }
    internal static Map Parse(string body,string id)
    {
        var invalid=new InvalidDataException("审核服务返回的资料无效，请稍后重试。");
        if(Utf8.GetByteCount(body)>4096)throw invalid;
        Map result=null;
        try{result=new JavaScriptSerializer{MaxJsonLength=4096,RecursionLimit=6}.DeserializeObject(body) as Map;}catch{throw invalid;}
        object v;
        if(result==null||!result.TryGetValue("item",out v)||!Object.Equals(v,id)||!result.TryGetValue("state",out v))throw invalid;
        string state=v as string;
        if(state!="approved"&&state!="waiting"&&state!="not-approved")throw invalid;
        var rules=new SortedSet<int>();
        if(result.TryGetValue("rules",out v)){
            var list=v as object[];if(list==null)throw invalid;
            foreach(object value in list){
                if(!(value is int)||(int)value<1||(int)value>99)throw invalid;
                rules.Add((int)value);
            }
        }
        string updated="";
        if(result.TryGetValue("updated",out v)){
            DateTimeOffset dt;
            if(!(v is string)||!DateTimeOffset.TryParse((string)v,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out dt))throw invalid;
            updated=dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
        }
        return new Map{{"state",state},{"rules",rules.ToArray()},{"updated",updated}};
    }
    public static Map Check(string id,string key)
    {
        SteamBridge.Identifier(id);
        if(!ValidKey(key))throw new InvalidDataException("没有该版本的上传校验值。");
        var req=(HttpWebRequest)WebRequest.Create("https://modstatus.megacrit.com/v1/"+id+"-"+key+".json");
        req.Timeout=req.ReadWriteTimeout=10000;req.AllowAutoRedirect=false;req.UserAgent="SpireModDesk/1.0";
        req.UseDefaultCredentials=false;req.CookieContainer=null;
        using(var timer=new Timer(o=>req.Abort(),null,10500,Timeout.Infinite))
        try{
            using(var reply=(HttpWebResponse)req.GetResponse()){
                if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength>4096)throw new InvalidDataException("暂时无法读取审核结果。");
                using(var data=reply.GetResponseStream()){
                    byte[] buf=new byte[4097];int size=0,n;
                    while(size<buf.Length&&(n=data.Read(buf,size,buf.Length-size))>0)size+=n;
                    if(size>4096)throw new InvalidDataException("审核回执超过长度限制。");
                    return Parse(Utf8.GetString(buf,0,size),id);
                }
            }
        }
        catch(WebException ex){
            using(var response=ex.Response as HttpWebResponse)
                if(response!=null&&response.StatusCode==HttpStatusCode.NotFound)return new Map{{"state","not-seen"}};
            throw new IOException("暂时无法连接 Mega Crit 审核服务，已提交的作品不受影响。请稍后重试。");
        }
    }
}

// Read the official four-file workspace without executing code or following any supplied paths.
sealed class AuthorWorkspace
{
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    public readonly string Source,Content,Image="",Id="",LastKey="";
    public readonly bool Official;
    public readonly Map Hints=new Map();
    public readonly List<string> Notes=new List<string>();
    // Fixed names only. An author can include a static fallback alongside image.gif.
    internal static readonly string[] AnimatedCovers={"image.gif","workshop_preview.gif","mod_preview.gif","preview.gif","cover.gif","mod_image.gif"};
    internal static readonly string[] CoverFiles=AnimatedCovers.Concat(new[]{"image.png","image.jpg","image.jpeg"}).ToArray();
    public static readonly string[] Categories={"nudity","frequent_violence","adult_only","gratuitous_nudity","general_mature"};
    static string ReadFile(string path,int limit)
    {
        var file=new FileInfo(path);
        if(!file.Exists||(file.Attributes&FileAttributes.ReparsePoint)!=0||file.Length>limit)
            throw new InvalidDataException("工作目录中的 "+file.Name+" 不可读或过大。");
        return File.ReadAllText(file.FullName,Utf8).Trim();
    }
    static string Text(Map config,string key)
    {
        object v;
        if(!config.TryGetValue(key,out v)||v==null)return "";
        if(!(v is string))throw new InvalidDataException("workshop.json 的 "+key+" 应填写为文本。");
        return ((string)v).Trim();
    }
    static string[] Values(Map config,string key)
    {
        object v;
        if(!config.TryGetValue(key,out v)||v==null)return new string[0];
        object[] list=v as object[];
        if(list==null||list.Length>128||list.Any(x=>!(x is string)&&!(x is int)&&!(x is long)&&!(x is decimal)))
            throw new InvalidDataException("workshop.json 的 "+key+" 应填写为数组。");
        return list.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture).Trim()).Where(x=>x!="").Distinct().ToArray();
    }
    public AuthorWorkspace(string folder)
    {
        Source=Path.GetFullPath(folder).TrimEnd('\\');Content=Source;
        LocalMods.CheckParents(Source);
        string meta=Path.Combine(Source,"workshop.json"),content=Path.Combine(Source,"content");
        string idFile=Path.Combine(Source,"mod_id.txt"),stamp=Path.Combine(Source,"uploaded_content.txt");
        if(File.Exists(idFile)){
            Id=ReadFile(idFile,64);SteamBridge.Identifier(Id);
            if(File.Exists(stamp)){
                string s=ReadFile(stamp,128).ToLowerInvariant();
                if(UploadReview.ValidKey(s))LastKey=s;
            }
        }
        if(!File.Exists(meta)||!Directory.Exists(content))return;
        Content=content;Official=true;LocalMods.CheckParents(Content);
        Map cfg;
        try{cfg=new JavaScriptSerializer{RecursionLimit=16,MaxJsonLength=1024*1024}.DeserializeObject(ReadFile(meta,1024*1024)) as Map;}
        catch{throw new InvalidDataException("无法读取工作目录下的 workshop.json，请检查格式或直接选择 content 文件夹。");}
        if(cfg==null)throw new InvalidDataException("workshop.json 需要一个 JSON 对象。");
        string desc=Path.Combine(Source,"description.txt");
        Image=CoverFiles.Select(name=>Path.Combine(Source,name)).FirstOrDefault(File.Exists)??"";
        Hints["title"]=Text(cfg,"title");
        Hints["description"]=File.Exists(desc)?ReadFile(desc,128*1024):Text(cfg,"description");
        Hints["note"]=Text(cfg,"changeNote");
        Hints["tags"]=String.Join(", ",Values(cfg,"tags"));
        string[] deps=Values(cfg,"dependencies");
        foreach(string d in deps)SteamBridge.Identifier(d);
        Hints["dependencies"]=String.Join(", ",deps);
        var descriptors=Values(cfg,"contentDescriptors").Select(x=>Array.IndexOf(Categories,x)+1).ToArray();
        if(descriptors.Contains(0))throw new InvalidDataException("workshop.json 包含无法识别的内容描述符。");
        Hints["descriptors"]=descriptors;
        string vis=Text(cfg,"visibility").Replace("_","").ToLowerInvariant();
        int vi=vis=="public"?0:vis=="friends"||vis=="friendsonly"?1:vis=="private"?2:vis=="unlisted"?3:-1;
        if(vi<0&&vis!="")throw new InvalidDataException("workshop.json 的 visibility 无效。");
        Hints["visibility"]=vi;
        if(Directory.Exists(Path.Combine(Source,"previews")))Notes.Add("只处理主封面，附加预览图请到工坊页面管理。");
        if(Text(cfg,"minBranch")!=""||Text(cfg,"maxBranch")!="")Notes.Add("请在工坊页面核对支持的游戏分支，本次不会调整分支限制。");
    }
}
