using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Public workshop thumbnails are fetched by workshop ID, independently of Steam login.
 // User can disable background refresh. This class never contacts a mod-provided URL.
static class Workshop
{
    const string Api="https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/";
    const string Prefix="data:image/jpeg;base64,";
    const int MaxItems=100, MaxResponse=6*1024*1024, MaxPhoto=2*1024*1024, MaxDuration=65000;
    static readonly string Root=Path.Combine(Entry.Home,"Workshop");
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    static readonly HashSet<string> Hosts=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "images.steamusercontent.com", "steamuserimages-a.akamaihd.net",
        "shared.fastly.steamstatic.com", "shared.akamai.steamstatic.com",
        "shared.steamstatic.com", "community.fastly.steamstatic.com",
        "community.akamai.steamstatic.com", "cdn.steamusercontent.com"
    };
    static JavaScriptSerializer Json() { return new JavaScriptSerializer {MaxJsonLength=MaxResponse,RecursionLimit=32}; }
    static IEnumerable<string> IDs(List<ModItem> mods)
    {
        return mods.Where(x=>x.source=="steam_workshop").Select(x=>x.workshop)
            .Where(id=>id!=null && Regex.IsMatch(id,@"\A[1-9][0-9]{0,19}\z")).Distinct();
    }
    static string Field(Map rec,string key,int limit)
    {
        object obj;
        if(rec==null || !rec.TryGetValue(key,out obj))return "";
        string s=Convert.ToString(obj,CultureInfo.InvariantCulture) ?? "";
        if(s.Length<=limit)return s;
        return s.Substring(0,Char.IsHighSurrogate(s[limit-1])?limit-1:limit);
    }
    static string PathFor(string id) { return Path.Combine(Root,id+".json"); }
    static string[] Tags(Map row) {
        object raw;if(row==null||!row.TryGetValue("tags",out raw))return new string[0];
        var tags=raw as object[];if(tags==null)return new string[0];
        return tags.Select(t=>t is string?(string)t:Field(t as Map,"tag",80))
            .Where(x=>!String.IsNullOrWhiteSpace(x)&&x.Length<=80).Distinct().Take(32).ToArray();
    }
    static readonly string PhotoRoot=Path.Combine(Entry.Home,"CoverImages");
    static string PhotoPath(string id) { return Path.Combine(PhotoRoot,id+".jpg"); }
    // Only use small JPEGs from our own thumbnail pipeline. Do not send unchecked bytes to the UI.
    static bool Jpeg(byte[] bytes)
    {
        if(bytes==null||bytes.Length<40||bytes.Length>=74980||bytes[0]!=255||bytes[1]!=216||
           bytes[bytes.Length-2]!=255||bytes[bytes.Length-1]!=217)return false;
        int i=2;
        bool validSize=false;
        while(i+4 < bytes.Length)
        {
            if(bytes[i++]!=255)return false;
            while(i < bytes.Length && bytes[i]==255)i++;
            if(i+3>=bytes.Length)return false;
            int mark=bytes[i++];
            int size=bytes[i]*256+bytes[i+1];
            if(size<2||i+size>bytes.Length-2)return false;
            if(mark==192||mark==193||mark==194)
            {
                if(size<8)return false;
                int h=bytes[i+3]*256+bytes[i+4],w=bytes[i+5]*256+bytes[i+6];
                validSize=w>0&&w<=512&&h>0&&h<=512;
            }
            if(mark==218)return validSize && i+size<bytes.Length-2;
            i+=size;
        }
        return false;
    }
    static byte[] Decode(string data)
    {
        if(String.IsNullOrEmpty(data) || !data.StartsWith(Prefix+"/9j/",StringComparison.Ordinal) || data.Length>=100000)return null;
        try{
            var bytes=Convert.FromBase64String(data.Substring(Prefix.Length));
            return Jpeg(bytes)?bytes:null;
        }catch(FormatException){return null;}
    }
    static void AtomicFile(string path,byte[] bytes)
    {
        string dir=Path.GetDirectoryName(path);
        Directory.CreateDirectory(dir);
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("缓存目录是链接。");
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("缓存文件是链接。");
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
        finally { try { File.Delete(temp); } catch {} }
    }
    static byte[] ReadPhoto(string id)
    {
        try{
            var f=new FileInfo(PhotoPath(id));
            if(!f.Exists||f.Length>=74980||f.Length<40||(f.Attributes&FileAttributes.ReparsePoint)!=0||
               (f.Directory.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            var bytes=File.ReadAllBytes(f.FullName);
            return Jpeg(bytes)?bytes:null;
        }catch{return null;}
    }
    static Map Load(string id) { string message; return Load(id,out message,false); }
    static Map Load(string id,out string message,bool mirror)
    {
        message="";
        Map record=null;
        byte[] photo=null;
        try
        {
            var file=new FileInfo(PathFor(id));
            if(file.Exists)
            {
                if(file.Length>192*1024 || (file.Attributes&FileAttributes.ReparsePoint)!=0 ||
                   (file.Directory.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
                var data=Json().DeserializeObject(File.ReadAllText(file.FullName,Utf8)) as Map;
                string title=Field(data,"title",384);
                string key=Field(data,"workshopId",32);
                if(String.IsNullOrWhiteSpace(title)||(key!=""&&key!=id))throw new InvalidDataException();
                string image=Field(data,"image",100000);
                photo=Decode(image);
                if(image!="" && photo==null)message="缓存图片损坏";
                record=new Map {{"title",title},{"tags",Tags(data)},{"description",Field(data,"description",12288)},
                    {"image",photo==null?"":image},{"updated",Field(data,"updated",32)},{"created",Field(data,"created",32)},
                    {"preview",Field(data,"preview",1024)},{"checked",file.LastWriteTime.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)}};
            }
        }
        catch(UnauthorizedAccessException){message="缓存没有读取权限";}
        catch(IOException){message="缓存暂时无法读取";}
        catch(Exception){message="缓存内容无效";}
        if(photo==null)
        {
            var fallback=ReadPhoto(id);
            if(fallback!=null)
            {
                if(record==null)record=new Map{{"title",""},{"tags",new string[0]},{"description",""},{"updated",""},{"created",""},{"preview",""},{"checked",""}};
                record["image"]=Prefix+Convert.ToBase64String(fallback);
                record["fallback"]=true;
            }
        }
        else if(mirror && record!=null)
        {
            // Copy 1.0 images to a separate cache so a bad metadata file cannot hide the artwork.
            try{
                var earlier=ReadPhoto(id);
                if(earlier==null||!earlier.SequenceEqual(photo))AtomicFile(PhotoPath(id),photo);
            }catch{message="备用封面暂时无法写入";}
        }
        return record;
    }
    static void Save(string id,Map rec)
    {
        rec["workshopId"]=id;
        AtomicFile(PathFor(id),Utf8.GetBytes(Json().Serialize(rec)));
    }
    // A portable copy is bound to the game installation, not a particular Windows profile.
    // Never import paths, subscriptions, settings or arbitrary URLs from another installation.
    const string PackName="Workshop-2868840.covers";
    const string PackFormat="SpireModDesk/2868840/covers/v1";
    const int PackLimit=64*1024*1024;
    static string PackPath(string game)
    {
        if(String.IsNullOrWhiteSpace(game)||!Path.IsPathRooted(game)||!File.Exists(Path.Combine(game,"SlayTheSpire2.exe")))return "";
        var full=new DirectoryInfo(Path.GetFullPath(game));
        if((full.Attributes&FileAttributes.ReparsePoint)!=0)return "";
        string d=Path.Combine(full.FullName,".SpireModDesk");
        if(Directory.Exists(d)&&(File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)return "";
        string file=Path.Combine(d,PackName);
        return File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0?"":file;
    }
    static Map PortableRecord(Map r,string id)
    {
        string image=Field(r,"image",100000);
        if(Decode(image)==null)return null;
        return new Map{{"workshopId",id},{"title",Field(r,"title",384)},{"tags",Tags(r)},{"image",image},
            {"preview",KnownPreview(r)==null?"":Field(r,"preview",1024)},{"updated",Field(r,"updated",32)},{"created",Field(r,"created",32)}};
    }
    static byte[] Digest(byte[] data)
    {
        using(var hash=SHA256.Create())return hash.ComputeHash(data);
    }
    static Map ReadPack(string path,HashSet<string> wanted,out string warning)
    {
        warning="";
        var result=new Map();
        if(String.IsNullOrEmpty(path)||!File.Exists(path)||wanted.Count==0)return result;
        try
        {
            var f=new FileInfo(path);
            if(f.Length<=0||f.Length>PackLimit||(f.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            using(var input=File.OpenRead(path))
            using(var reader=new BinaryReader(input,Utf8))
            {
                byte[] head=Encoding.ASCII.GetBytes(PackFormat);
                if(!reader.ReadBytes(head.Length).SequenceEqual(head))throw new InvalidDataException();
                int count=reader.ReadInt32();
                if(count<1||count>10000)throw new InvalidDataException();
                for(int j=0;j<count;j++)
                {
                    ulong number=reader.ReadUInt64();
                    string id=number.ToString(CultureInfo.InvariantCulture);
                    int n=reader.ReadInt32();
                    if(n<1||n>160*1024||n>input.Length-input.Position-32)throw new InvalidDataException();
                    if(!wanted.Contains(id)||result.ContainsKey(id)){input.Position+=n+32;continue;}
                    byte[] digest=reader.ReadBytes(32),raw=reader.ReadBytes(n);
                    if(!Digest(raw).SequenceEqual(digest)){warning="部分离线图片校验失败，已跳过";continue;}
                    try{
                        var item=Json().DeserializeObject(Utf8.GetString(raw)) as Map;
                        if(Field(item,"workshopId",32)!=id){warning="部分离线图片编号不符，已跳过";continue;}
                        Map clean=PortableRecord(item,id);
                        if(clean!=null)result[id]=clean;else warning="部分离线图片无效，已跳过";
                    }catch{warning="部分离线图片无效，已跳过";}
                }
                if(input.Position!=input.Length)throw new InvalidDataException();
            }
        }catch{warning="离线封面备份不完整，可在图库重新备份";result.Clear();}
        return result;
    }
    public static Map Backup(List<ModItem> mods,string game)
    {
        string path=PackPath(game);
        if(path=="")throw new InvalidOperationException("游戏目录无效，无法保存封面备份。");
        var ids=IDs(mods).ToArray();
        string note;
        var old=ReadPack(path,new HashSet<string>(ids),out note);
        var records=new List<byte[]>();
        var numbers=new List<ulong>();
        int remaining=PackLimit-128;
        foreach(string id in ids)
        {
            ulong key;
            if(!UInt64.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out key))continue;
            var record=PortableRecord(Load(id),id);
            if(record==null&&old.ContainsKey(id))record=(Map)old[id];
            if(record==null)continue;
            byte[] data=Utf8.GetBytes(Json().Serialize(record));
            if(data.Length>160*1024||data.Length+44>remaining||records.Count>=10000)
                throw new InvalidDataException("封面备份超过 64 MB，已保留上次的副本。");
            remaining-=44+data.Length;records.Add(data);numbers.Add(key);
        }
        if(records.Count==0)throw new InvalidOperationException("还没有可以备份的工坊封面，请先补图。");
        using(var buf=new MemoryStream())
        using(var writer=new BinaryWriter(buf,Utf8))
        {
            writer.Write(Encoding.ASCII.GetBytes(PackFormat));
            writer.Write(records.Count);
            for(int i=0;i<records.Count;i++){writer.Write(numbers[i]);writer.Write(records[i].Length);writer.Write(Digest(records[i]));writer.Write(records[i]);}
            writer.Flush();
            AtomicFile(path,buf.ToArray());
        }
        return new Map{{"count",records.Count},{"path",path},{"total",ids.Length}};
    }
    public static Map Cached(List<ModItem> mods,string game="")
    {
        var items=new Map();
        var reports=new Map();
        int used=0,images=0,backups=0,restored=0,sessionOnly=0;
        var ids=IDs(mods).ToArray();
        string archive="",warning="";
        try{archive=PackPath(game);}catch{warning="无法读取离线封面目录";}
        var missing=new HashSet<string>();
        foreach(string id in ids)
        {
            string note;
            Map rec=Load(id,out note,true);
            if(note!="")reports[id]=note;
            if(rec==null||Field(rec,"image",100000)==""||rec.ContainsKey("fallback"))missing.Add(id);
            if(rec!=null)items[id]=rec;
        }
        if(missing.Count>0&&archive!="")
        {
            var portable=ReadPack(archive,missing,out warning);
            foreach(var row in portable)
            {
                var rec=(Map)row.Value;
                string id=row.Key;
                if(items.ContainsKey(id))
                {
                    var cur=(Map)items[id];
                    foreach(string field in new[]{"title","description","created","updated","image","preview"})
                        if(Field(cur,field,100000)!="")rec[field]=cur[field];
                    if(Tags(cur).Length>0)rec["tags"]=Tags(cur);
                }
                if(String.IsNullOrWhiteSpace(Field(rec,"title",384)))rec["title"]=mods.First(m=>m.workshop==id).name;
                items[id]=rec;restored++;reports.Remove(id);
                try{
                    Save(id,rec);
                    AtomicFile(PhotoPath(id),Decode((string)rec["image"]));
                }catch{sessionOnly++;reports[id]="已读取离线副本，本机缓存暂时无法写入";}
                rec["portable"]=true;
            }
        }
        foreach(string id in ids)
        {
            if(!items.ContainsKey(id))continue;
            var rec=(Map)items[id];
            used+=Field(rec,"description",12288).Length+Field(rec,"image",100000).Length+512;
            if(used>22*1024*1024){used-=Field(rec,"description",12288).Length;rec["description"]="";}
            if(used>22*1024*1024){used-=Field(rec,"image",100000).Length;rec["image"]="";reports[id]="封面总量较大，暂未载入这张图片";}
            if(Field(rec,"image",100000).Length>0)images++;
            if(rec.ContainsKey("fallback"))backups++;
            rec.Remove("preview");rec.Remove("workshopId");
        }
        return new Map{{"items",items},{"images",images},{"total",ids.Length},{"backups",backups},{"reports",reports},
            {"portable",restored},{"isolated",sessionOnly},{"archive",archive!=""&&File.Exists(archive)},{"warning",warning}};
    }
    // A shared deadline and byte budget cover the API and every image, including chunked responses.
    sealed class Session
    {
        readonly Stopwatch watch=Stopwatch.StartNew();
        int budget=64*1024*1024;
        public byte[] Fetch(Uri uri,string post)
        {
            int timeout=Math.Min(post==null?9500:12500, MaxDuration-(int)watch.ElapsedMilliseconds);
            if(timeout<=0 || Volatile.Read(ref budget)<=0)throw new TimeoutException();
            StartupAudit.ArtworkRequest();
            HttpWebRequest req=(HttpWebRequest)WebRequest.Create(uri);
            req.AllowAutoRedirect=false;
            req.UserAgent="SpireModDesk/1.0";
            req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            req.Timeout=timeout;
            req.ReadWriteTimeout=timeout;
            req.ServicePoint.ConnectionLimit=8;
            req.ServicePoint.Expect100Continue=false;
            int max=post==null?MaxPhoto:MaxResponse;
            using(var timer=new Timer(_=>req.Abort(),null,timeout,Timeout.Infinite))
            try
            {
                if(post!=null)
                {
                    req.Method="POST";
                    req.KeepAlive=false;
                    req.ContentType="application/x-www-form-urlencoded";
                    byte[] body=Encoding.ASCII.GetBytes(post);
                    req.ContentLength=body.Length;
                    using(Stream send=req.GetRequestStream())send.Write(body,0,body.Length);
                }
                using(var reply=(HttpWebResponse)req.GetResponse())
                {
                    if(reply.StatusCode!=HttpStatusCode.OK || reply.ContentLength>max)throw new InvalidDataException();
                    using(var input=reply.GetResponseStream())
                    using(var data=new MemoryStream())
                    {
                        byte[] buf=new byte[16384];
                        int n;
                        while((n=input.Read(buf,0,buf.Length))>0)
                        {
                            if(Interlocked.Add(ref budget,-n)<0 || data.Length+n>max)throw new InvalidDataException();
                            data.Write(buf,0,n);
                        }
                        return data.ToArray();
                    }
                }
            }
            catch(WebException ex)
            {
                if(ex.Response!=null)ex.Response.Close();
                throw;
            }
        }
    }
    internal static Uri Preview(string raw)
    {
        Uri src;
        if(!Uri.TryCreate(raw,UriKind.Absolute,out src) || src.Scheme!=Uri.UriSchemeHttps ||
           src.Port!=443 || src.UserInfo!="" || !Hosts.Contains(src.Host) ||
           !Regex.IsMatch(src.AbsolutePath,@"\A/ugc/[A-Za-z0-9_./-]{1,512}\z")) return null;
        // Discard arbitrary query parameters. Never follow a redirect, even from a known CDN.
        return new Uri("https://"+src.Host+src.AbsolutePath+"?imw=384&imh=384&ima=fit&impolicy=Letterbox&letterbox=false");
    }
    static string Thumbnail(byte[] bytes)
    {
        if(bytes.Length<12 || !(bytes[0]==255 && bytes[1]==216 || bytes[0]==137 && bytes[1]==80 ||
            bytes[0]==71 && bytes[1]==73)) return "";
        using(var input=new MemoryStream(bytes))
        using(var src=Image.FromStream(input,false,false))
        {
            if(src.Width<1 || src.Height<1 || (long)src.Width*src.Height>12000000)return "";
            double scale=Math.Min(1,384.0/Math.Max(src.Width,src.Height));
            using(var img=new Bitmap(Math.Max(1,(int)(scale*src.Width)),Math.Max(1,(int)(scale*src.Height))))
            using(var result=new MemoryStream())
            {
                using(var g=Graphics.FromImage(img))
                {
                    g.Clear(Color.FromArgb(29,22,26));
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src,0,0,img.Width,img.Height);
                }
                img.Save(result,ImageFormat.Jpeg);
                return result.Length<74980 ? Prefix+Convert.ToBase64String(result.ToArray()) : "";
            }
        }
    }
    static string Date(string timestamp)
    {
        long seconds;
        if(!long.TryParse(timestamp,out seconds) || seconds<=0 || seconds>32503680000L)return "";
        return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(seconds)
            .ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
    }
    static Map Details(Session session,string[] ids)
    {
        string post="itemcount="+ids.Length+String.Concat(ids.Select((id,i)=>"&publishedfileids%5B"+i+"%5D="+id));
        var root=(Map)Json().DeserializeObject(Utf8.GetString(session.Fetch(new Uri(Api),post)).TrimStart('\ufeff'));
        var rows=(object[])((Map)root["response"])["publishedfiledetails"];
        var byId=new Map();
        foreach(var row in rows.OfType<Map>())
        {
            string id=Field(row,"publishedfileid",32);
            if(!ids.Contains(id) || Field(row,"result",8)!="1" || Field(row,"consumer_app_id",16)!="2868840")continue;
            if(!String.IsNullOrWhiteSpace(Field(row,"title",384)))byId[id]=row;
        }
        return byId;
    }
    // A recipient may not be subscribed yet. Only send numeric Workshop IDs to
    // Steam's public endpoint, never the invite, playset, local names or files.
    public static Map Info(object[] requested,bool allowCache=false){
        if(requested==null||requested.Length==0||requested.Length>MaxItems||requested.Any(x=>!(x is string)))
            throw new InvalidDataException("无效的工坊列表。");
        string[] ids=requested.Cast<string>().Distinct().ToArray();
        foreach(string id in ids)SteamBridge.Identifier(id);
        var result=new Map();
        var fetch=new List<string>();
        foreach(string id in ids){
            var cached=allowCache?Load(id):null;
            if(cached!=null&&!String.IsNullOrWhiteSpace(Field(cached,"title",384))){
                result[id]=new Map{{"title",Field(cached,"title",384)},{"created",Field(cached,"created",32)},{"updated",Field(cached,"updated",32)}};
                if(DateTime.UtcNow-LastCheck(id)<TimeSpan.FromHours(12))continue;
            }
            fetch.Add(id);
        }
        if(fetch.Count==0)return result;
        Map details;
        try{details=Details(new Session(),fetch.ToArray());}
        catch(Exception){if(allowCache&&result.Count>0)return result;throw;}
        foreach(var pair in details){
            var row=(Map)pair.Value;
            result[pair.Key]=new Map{{"title",Field(row,"title",384)},
                {"created",Date(Field(row,"time_created",16))},{"updated",Date(Field(row,"time_updated",16))}};
        }
        return result;
    }
    static bool Stale(string id)
    {
        try
        {
            Map cached=Load(id);
            if(cached==null || cached.ContainsKey("fallback"))return true;
            bool incomplete=Field(cached,"created",32)==""||Field(cached,"updated",32)=="";
            return DateTime.UtcNow-File.GetLastWriteTimeUtc(PathFor(id))>
                TimeSpan.FromHours(incomplete||Field(cached,"image",100000)==""?3:12);
        }
        catch{return true;}
    }
    static DateTime LastCheck(string id)
    {
        try{return File.GetLastWriteTimeUtc(PathFor(id));}catch{return DateTime.MinValue;}
    }
    static Uri KnownPreview(Map rec)
    {
        string path=Field(rec,"preview",1024);
        if(!Regex.IsMatch(path,@"\A/ugc/[a-zA-Z0-9_./-]{1,512}\z"))return null;
        return Preview("https://images.steamusercontent.com"+path);
    }
    static string Download(Session session,Uri preview)
    {
        if(preview==null)return "";
        for(int attempt=0;attempt<2;attempt++)
        {
            try
            {
                var file=session.Fetch(preview,null);
                var thumb=Thumbnail(file);
                if(thumb!="")return thumb;
            }
            catch(Exception){if(attempt==0)Thread.Sleep(160);}
        }
        return "";
    }
    public static Map Refresh(List<ModItem> mods,string mode="all",string only="",Map client=null,Action<int,int> progress=null)
    {
        string[] ids=IDs(mods).ToArray();
        if(only!=""&&!ids.Contains(only))throw new InvalidDataException("当前列表没有此工坊项目。");
        if(mode!="all"&&mode!="auto"&&mode!="missing"&&mode!="client")throw new InvalidDataException("未知的封面读取方式。");
        var selection=ids.Where(id=>only==""||id==only).Where(id=>
            (mode!="auto"||Stale(id))&&(mode!="missing"||Field(Load(id),"image",100000)==""))
            .OrderBy(id=>LastCheck(id)).ToArray();
        int count=0,done=0,metadata=0;
        var problems=new Map();
        var volatileData=new Map();
        if(selection.Length>0)
        {
            if((int)ServicePointManager.SecurityProtocol!=0)
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            bool unavailable=false;
            for(int start=0;start<selection.Length;start+=MaxItems)
            {
                var take=selection.Skip(start).Take(MaxItems).ToArray();
                var session=new Session();
                Map details=new Map(),oldItems=new Map();
                var query=new List<string>();
                foreach(string id in take)
                {
                    var old=Load(id);oldItems[id]=old;
                    object row;
                    if(client!=null&&client.TryGetValue(id,out row)&&row is Map&&Field((Map)row,"id",32)==id &&
                         Preview(Field((Map)row,"preview_url",2048))!=null)details[id]=row;
                    // A valid CDN path can still work when Steam's public metadata service is unavailable.
                    bool direct=Field(old,"image",100000)==""&&(KnownPreview(old)!=null||details.ContainsKey(id));
                    if(mode!="client"&&(!direct||mode=="all"||Field(old,"created",32)==""||Field(old,"updated",32)==""))query.Add(id);
                }
                if(!unavailable&&query.Count!=0)
                {
                    try
                    {
                        var online=Details(session,query.ToArray());
                        foreach(var row in online)
                            if(!details.ContainsKey(row.Key)||Preview(Field((Map)row.Value,"preview_url",2048))!=null)
                                details[row.Key]=row.Value;
                    }
                    catch(Exception){unavailable=true;}
                }
                Parallel.ForEach(take,new ParallelOptions {MaxDegreeOfParallelism=8}, id=>
                {
                    string why="";
                    try
                    {
                        object src=null;
                        details.TryGetValue(id,out src);
                        var row=src as Map;
                        var old=oldItems[id] as Map;
                        bool fromClient=Field(row,"id",32)==id;
                        string image=Field(old,"image",100000),prevKey=Field(old,"preview",1024);
                        Uri preview=Preview(Field(row,"preview_url",2048)),known=KnownPreview(old);
                        if(preview==null)preview=known;
                        if(row==null&&(preview==null||(image!=""&&only=="")))
                        {
                            why=unavailable?"Steam 资料连接失败":mode=="client"?"客户端未提供封面":"未取到工坊资料";
                            return;
                        }
                        bool fetched=false;
                        if(preview!=null&&(image==""||prevKey!=preview.AbsolutePath||only!=""))
                        {
                            string thumb=Download(session,preview);
                            if(thumb==""&&image==""&&known!=null&&known.AbsolutePath!=preview.AbsolutePath)
                            {
                                preview=known;thumb=Download(session,known);
                            }
                            if(thumb!=""){image=thumb;prevKey=preview.AbsolutePath;fetched=true;}
                            else
                            {
                                why="图片暂时下载失败";
                                if(image=="")prevKey=preview.AbsolutePath;
                            }
                        }
                        if(image==""&&preview==null)why="工坊没有可用预览";
                        if(row==null&&!fetched)return;
                        if(row!=null)Interlocked.Increment(ref metadata);
                        string title=Field(row,"title",384);
                        if(String.IsNullOrWhiteSpace(title))title=Field(old,"title",384);
                        if(String.IsNullOrWhiteSpace(title))title=mods.First(m=>m.workshop==id).name;
                        string updated=row==null?Field(old,"updated",32):fromClient?Field(row,"updated",32):Date(Field(row,"time_updated",16));
                        string created=row==null?Field(old,"created",32):fromClient?Field(row,"created",32):Date(Field(row,"time_created",16));
                        if(updated=="")updated=Field(old,"updated",32);
                        if(created=="")created=Field(old,"created",32);
                        var rec=new Map {{"title",title},{"tags",Tags(row??old)},{"description",Field(fromClient||row==null?old:row,"description",12288)},
                            {"image",image},{"preview",prevKey},{"updated",updated},{"created",created}};
                        try{Save(id,rec);}
                        catch{
                            why="本机缓存写入失败，本次仍可查看";
                            rec.Remove("preview");
                            lock(volatileData)volatileData[id]=rec;
                        }
                        Interlocked.Increment(ref count);
                    }
                    catch(Exception){why="工坊资料格式异常";}
                    finally
                    {
                        if(why!="")lock(problems)problems[id]=why;
                        int n=Interlocked.Increment(ref done);if(progress!=null)progress(n,selection.Length);
                    }
                });
            }
        }
        Map result=Cached(mods),items=(Map)result["items"],reports=(Map)result["reports"];
        foreach(var p in problems)reports[p.Key]=p.Value;
        foreach(var p in volatileData)items[p.Key]=p.Value;
        result["images"]=items.Values.OfType<Map>().Count(r=>Field(r,"image",100000)!="");
        result["count"]=count;result["requested"]=selection.Length;
        result["metadata"]=metadata;result["failed"]=selection.Length-count;
        return result;
    }
}
