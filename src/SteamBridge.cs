using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Public Steamworks flat API for Windows x64, ISteamUGC020/021.
// Bind only the verified Valve library included with the installed game.
// The automatic workshop session and foreground Steam operations run exclusively.
sealed partial class SteamBridge:IDisposable
{
    public const uint App=2868840;
    static readonly Encoding U8=new UTF8Encoding(false,true);
    const ulong Invalid=UInt64.MaxValue;
    const CallingConvention C=CallingConvention.Cdecl;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr mod,string name);
    [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr mod);
    [DllImport("wintrust.dll",ExactSpelling=true)]static extern int WinVerifyTrust(IntPtr owner,ref Guid action,ref Trust data);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct TrustFile {public uint size;[MarshalAs(UnmanagedType.LPWStr)]public string path;public IntPtr handle,unknown;}
    [StructLayout(LayoutKind.Sequential)]
    struct Trust {
        public uint size; public IntPtr callback,client;public uint ui,checks,choice;
        public IntPtr file; public uint state; public IntPtr data,url;public uint flags,context;public IntPtr sig;
    }
    static bool Verified(string file,FileStream handle)
    {
        using(var h=SHA256.Create())
        {
            string sum=BitConverter.ToString(h.ComputeHash(handle)).Replace("-","");
            if(sum=="1ADD7F151FA644870A735AE86E68D1F019F296130D8E7C0A7ED3ECC7482DCCBC")return true;
        }
        var f=new TrustFile{size=(uint)Marshal.SizeOf(typeof(TrustFile)),path=file};
        var data=new Trust{size=(uint)Marshal.SizeOf(typeof(Trust)),ui=2,choice=1,flags=4096,file=Marshal.AllocHGlobal((int)f.size)};
        try
        {
            Marshal.StructureToPtr(f,data.file,false);
            var policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            if(WinVerifyTrust(new IntPtr(-1),ref policy,ref data)!=0)return false;
            var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
            string name=cert.GetNameInfo(X509NameType.SimpleName,false);
            return Regex.IsMatch(name??"",@"\AValve (Corp\.?|Corporation)\z",RegexOptions.IgnoreCase);
        }
        catch{return false;}
        finally{Marshal.DestroyStructure(data.file,typeof(TrustFile));Marshal.FreeHGlobal(data.file);}
    }
    [UnmanagedFunctionPointer(C)]delegate byte Init();
    [UnmanagedFunctionPointer(C)]delegate int InitFlat([Out]byte[] message);
    [UnmanagedFunctionPointer(C)]delegate void VoidCall();
    [UnmanagedFunctionPointer(C)]delegate IntPtr Interface();
    [UnmanagedFunctionPointer(C)]delegate uint CurrentApp(IntPtr self);
    [UnmanagedFunctionPointer(C)]delegate ulong SteamId(IntPtr self);
    [UnmanagedFunctionPointer(C)]delegate byte Finish(IntPtr self,ulong call,out byte failed);
    [UnmanagedFunctionPointer(C)]delegate byte Callback(IntPtr self,ulong call,[Out]byte[] result,int length,int type,out byte failed);
    [UnmanagedFunctionPointer(C)]delegate ulong ByUser(IntPtr self,uint account,int list,int type,int sort,uint creator,uint consumer,uint page);
    [UnmanagedFunctionPointer(C)]delegate ulong ById(IntPtr self,[In]ulong[] ids,uint count);
    [UnmanagedFunctionPointer(C)]delegate ulong IdCall(IntPtr self,ulong id);
    [UnmanagedFunctionPointer(C)]delegate byte ReadPreview(IntPtr self,ulong query,uint index,[Out]byte[] url,uint capacity);
    [UnmanagedFunctionPointer(C)]delegate byte ReadItem(IntPtr self,ulong query,uint index,[Out]byte[] details);
    [UnmanagedFunctionPointer(C)]delegate byte Release(IntPtr self,ulong query);
    [UnmanagedFunctionPointer(C)]delegate byte BoolOpt(IntPtr self,ulong value,byte yes);
    [UnmanagedFunctionPointer(C)]delegate uint State(IntPtr self,ulong id);
    [UnmanagedFunctionPointer(C)]delegate ulong Create(IntPtr self,uint game,int type);
    [UnmanagedFunctionPointer(C)]delegate ulong Start(IntPtr self,uint game,ulong id);
    [UnmanagedFunctionPointer(C)]delegate byte Change(IntPtr self,ulong update,[In]byte[] text);
    [UnmanagedFunctionPointer(C)]delegate byte Visible(IntPtr self,ulong update,int visibility);
    [UnmanagedFunctionPointer(C)]delegate byte TagCall(IntPtr self,ulong update,ref TagArray tags,byte admin);
    [UnmanagedFunctionPointer(C)]delegate byte Children(IntPtr self,ulong query,uint index,[Out]ulong[] items,uint max);
    [UnmanagedFunctionPointer(C)]delegate uint Descriptors(IntPtr self,ulong query,uint index,[Out]int[] items,uint max);
    [UnmanagedFunctionPointer(C)]delegate ulong Dependency(IntPtr self,ulong parent,ulong child);
    [UnmanagedFunctionPointer(C)]delegate ulong Submit(IntPtr self,ulong update,[In]byte[] notes);
    [UnmanagedFunctionPointer(C)]delegate int ProgressCall(IntPtr self,ulong update,out ulong sent,out ulong total);
    [StructLayout(LayoutKind.Sequential)]struct TagArray{public IntPtr values;public int length;}
    IntPtr library,ugc,utils;
    ulong user;
    bool initialized;
    readonly Action<string> progress;
    T Func<T>(string name) where T:class
    {
        IntPtr p=GetProcAddress(library,"SteamAPI_"+name);
        if(p==IntPtr.Zero)throw new NotSupportedException("游戏附带的 Steamworks 版本缺少 "+name+"，请更新游戏。");
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
    }
    T Api<T>(string name) where T:class{return Func<T>("ISteamUGC_"+name);}
    public SteamBridge(string game,Action<string> status)
    {
        progress=status??(s=>{});
        if(String.IsNullOrWhiteSpace(game))throw new InvalidOperationException("请先在设置中选择游戏。");
        StartupAudit.RequireOnline();
        SteamAccess.RequireClient();
        string path=Path.GetFullPath(Path.Combine(game,@"data_sts2_windows_x86_64\steam_api64.dll"));
        if(!File.Exists(path))throw new FileNotFoundException("找不到游戏自带的 Steamworks 组件，请在 Steam 中验证游戏文件。");
        LocalMods.CheckParents(Path.GetDirectoryName(path));
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("游戏的 Steamworks 组件不是普通文件。");
        using(var input=File.OpenRead(path))
        {
            if(!Verified(path,input))throw new InvalidOperationException("无法验证游戏目录中的 Valve 组件，请使用 Steam 验证游戏文件。");
            StartupAudit.NativeCall();
            library=LoadLibraryEx(path,IntPtr.Zero,0x900);
        }
        if(library==IntPtr.Zero)throw new InvalidOperationException("无法加载游戏自带的 Steamworks 组件。");
        try
        {
            string before=Environment.GetEnvironmentVariable("SteamAppId");
            try
            {
                Environment.SetEnvironmentVariable("SteamAppId",App.ToString(CultureInfo.InvariantCulture));
                // Modern Steamworks SDKs inline SteamAPI_Init. Their C ABI entry is InitFlat.
                if(GetProcAddress(library,"SteamAPI_InitFlat")!=IntPtr.Zero)
                {
                    int result=Func<InitFlat>("InitFlat")(new byte[1024]);
                    initialized=result==0;
                    if(result==2)throw new InvalidOperationException("请先启动 Steam 并登录，再重试读取工坊。");
                    if(result==3)throw new InvalidOperationException("Steam 客户端版本过旧，请先更新客户端。");
                }
                else initialized=Func<Init>(GetProcAddress(library,"SteamAPI_Init")!=IntPtr.Zero?"Init":"InitSafe")()!=0;
            }
            finally{Environment.SetEnvironmentVariable("SteamAppId",before);}
            if(!initialized)throw new InvalidOperationException("Steam 连接失败。请先登录拥有游戏的 Steam 账号，并确保管理器和客户端以相同权限运行。");
            utils=Func<Interface>(GetProcAddress(library,"SteamAPI_SteamUtils_v011")!=IntPtr.Zero?"SteamUtils_v011":"SteamUtils_v010")();
            if(utils==IntPtr.Zero||Func<CurrentApp>("ISteamUtils_GetAppID")(utils)!=App)
                throw new InvalidOperationException("Steam 返回的游戏编号不匹配，操作已停止。");
            ugc=Func<Interface>(GetProcAddress(library,"SteamAPI_SteamUGC_v021")!=IntPtr.Zero?"SteamUGC_v021":"SteamUGC_v020")();
            IntPtr who=Func<Interface>("SteamUser_v023")();
            if(ugc==IntPtr.Zero||who==IntPtr.Zero)throw new InvalidOperationException("此游戏版本的工坊接口不可用。");
            user=Func<SteamId>("ISteamUser_GetSteamID")(who);
            if(user==0)throw new InvalidOperationException("请先登录 Steam。");
            SteamAccess.Confirm(user);
        }
        catch{SteamAccess.Clear();Dispose();throw;}
    }
    public void Dispose()
    {
        if(library==IntPtr.Zero)return;
        try {if(initialized)Func<VoidCall>("Shutdown")();}
        finally {initialized=false;FreeLibrary(library);library=IntPtr.Zero;}
    }
    static string Result(int code)
    {
        switch(code){
            case 2:return "Steam 服务器暂时无法完成请求。";
            case 3:return "Steam 未联网。";
            case 8:return "Steam 未接受某项参数，请检查标题、标签或文件路径。";
            case 9:return "没有找到对应的工坊项目。";
            case 15:return "当前账号没有此项目的操作权限，请检查作者权限和工坊协议。";
            case 16:return "Steam 请求超时，请先查看工坊中的实际状态。";
            case 20:return "该服务暂时不可用。";
            case 21:return "请登录 Steam。";
            case 24:return "账号权限不足。";
            case 25:return "超过 Steam 对文件大小或数量的限制。";
            case 33:return "已有版本锁定，请稍后再试。";
            case 37:return "提交被 Steam 拒绝。";
            case 84:return "请求次数过多，请稍后再试。";
            default:return "Steam 返回错误。";
        }
    }
    static void Require(int code){if(code!=1)throw new InvalidOperationException(Result(code)+"（"+code+"）");}
    byte[] Await(ulong call,int type,int length,int seconds=40,ulong update=Invalid)
    {
        if(call==0||call==Invalid)throw new InvalidOperationException("Steam 没有接受请求，请检查客户端联网状态。");
        var wait=Func<Finish>("ISteamUtils_IsAPICallCompleted");
        var pump=Func<VoidCall>("RunCallbacks");
        var clock=Stopwatch.StartNew();byte fail;
        long next=0;
        while(wait(utils,call,out fail)==0)
        {
            if(clock.Elapsed.TotalSeconds>seconds)throw new TimeoutException("Steam 请求超时。请先检查项目实际状态，避免重复提交。");
            if(update!=Invalid&&clock.ElapsedMilliseconds>=next)
            {
                ulong sent,total;
                int step=Api<ProgressCall>("GetItemUpdateProgress")(ugc,update,out sent,out total);
                string[] states={"等待 Steam 确认","正在检查上传配置","正在整理内容","正在上传 MOD","正在上传预览图","等待工坊确认"};
                progress(states[Math.Min(5,Math.Max(0,step))]+(total>0?" · "+Math.Min(100,Math.Round(sent*100.0/total))+"%":"…"));
                next=clock.ElapsedMilliseconds+350;
            }
            pump();Thread.Sleep(80);
        }
        var bytes=new byte[length];
        if(fail!=0||Func<Callback>("ISteamUtils_GetAPICallResult")(utils,call,bytes,length,type,out fail)==0||fail!=0)
            throw new IOException("Steam 回执读取失败，请先在工坊确认实际结果。");
        return bytes;
    }
    static string StringAt(byte[] data,int at,int count)
    {
        int end=Array.IndexOf(data,(byte)0,at,count);
        return Encoding.UTF8.GetString(data,at,end<0?count:end-at);
    }
    static string Date(uint value)
    {
        return value==0?"":new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(value).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
    }
    // Windows x64 alignment: title and description start at 24 / 153. Owner follows at 8160.
    internal static Map Detail(byte[] buf,ulong account)
    {
        if(buf.Length<9216||BitConverter.ToInt32(buf,8)!=1||BitConverter.ToUInt32(buf,20)!=App)return null;
        if(BitConverter.ToInt32(buf,12)!=0)return null;
        return new Map{
            {"id",BitConverter.ToUInt64(buf,0).ToString(CultureInfo.InvariantCulture)},
            {"title",StringAt(buf,24,129)},{"description",StringAt(buf,153,8000)},
            {"mine",BitConverter.ToUInt64(buf,8160)==account},{"created",Date(BitConverter.ToUInt32(buf,8168))},
            {"updated",Date(BitConverter.ToUInt32(buf,8172))},{"subscribed",Date(BitConverter.ToUInt32(buf,8176))},
            {"visibility",BitConverter.ToInt32(buf,8180)},{"tags",StringAt(buf,8187,1025).Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)}
        };
    }
    List<Map> Query(ulong handle,out uint total,bool extended=false,bool localized=false)
    {
        if(handle==Invalid||handle==0)throw new InvalidOperationException("无法创建 Steam 工坊查询。");
        try
        {
            Api<BoolOpt>("SetReturnLongDescription")(ugc,handle,1);
            if(localized){
                var lang=UiLanguage.Current;
                try{Api<Change>("SetLanguage")(ugc,handle,Bytes(lang=="zh"?"schinese":lang=="ja"?"japanese":"english"));}
                catch(NotSupportedException){} // Older clients can still return the default title.
            }
            if(extended)Accepted(Api<BoolOpt>("SetReturnChildren")(ugc,handle,1),"读取工坊前置的请求");
            byte[] q=Await(Api<IdCall>("SendQueryUGCRequest")(ugc,handle),3401,280);
            Require(BitConverter.ToInt32(q,8));uint count=BitConverter.ToUInt32(q,12);
            total=BitConverter.ToUInt32(q,16);
            if(count>1000)throw new InvalidDataException("工坊查询结果无效。");
            ReadPreview preview=null;
            try{preview=Api<ReadPreview>("GetQueryUGCPreviewURL");}catch(NotSupportedException){}
            var result=new List<Map>();var read=Api<ReadItem>("GetQueryUGCResult");var state=Api<State>("GetItemState");
            for(uint j=0;j<count;j++)
            {
                byte[] data=new byte[16384];
                if(read(ugc,handle,j,data)==0)continue;
                var m=Detail(data,user);if(m==null)continue;
                if(extended){
                    uint children=BitConverter.ToUInt32(data,9768);
                    if(children>3000)throw new InvalidDataException("Steam 返回的前置数量异常，已停止。");
                    ulong[] required=new ulong[children];
                    if(children>0)Accepted(Api<Children>("GetQueryUGCChildren")(ugc,handle,j,required,children),"读取前置列表的请求");
                    m["dependencies"]=required.Where(v=>v>0&&v!=Invalid).Select(v=>v.ToString(CultureInfo.InvariantCulture)).Distinct().ToArray();
                    int[] labels=new int[5];
                    uint len=Api<Descriptors>("GetQueryUGCContentDescriptors")(ugc,handle,j,labels,5);
                    if(len>5)throw new InvalidDataException("Steam 返回的内容标识无效。");
                    m["descriptors"]=labels.Take((int)len).ToArray();
                }
                if(preview!=null){
                    var url=new byte[2048];
                    if(preview(ugc,handle,j,url,(uint)url.Length)!=0){
                        string raw=StringAt(url,0,url.Length);
                        if(Workshop.Preview(raw)!=null)m["preview_url"]=raw;
                    }
                }
                m["state"]=state(ugc,BitConverter.ToUInt64(data,0));result.Add(m);
            }
            return result;
        }
        finally{Api<Release>("ReleaseQueryUGCRequest")(ugc,handle);}
    }
    public List<Map> UserItems(bool published)
    {
        var result=new List<Map>();
        for(uint page=1;page<=60;page++)
        {
            progress((published?"正在读取已发布作品":"正在读取 Steam 订阅")+" · 第 "+page+" 页");
            uint total;
            var rows=Query(Api<ByUser>("CreateQueryUserUGCRequest")(ugc,(uint)user,published?0:6,0,published?3:4,0,App,page),out total,false,!published);
            result.AddRange(rows.Where(m=>!published||(bool)m["mine"]));
            if(page*50>=total)break;
        }
        return result;
    }
    Dictionary<ulong,Map> Find(ulong[] ids,bool extended=false,bool localized=false)
    {
        var known=new Dictionary<ulong,Map>();
        for(int n=0;n<ids.Length;n+=50)
        {
            uint total;ulong[] part=ids.Skip(n).Take(50).ToArray();
            var items=Query(Api<ById>("CreateQueryUGCDetailsRequest")(ugc,part,(uint)part.Length),out total,extended,localized);
            foreach(Map m in items)known[UInt64.Parse((string)m["id"],CultureInfo.InvariantCulture)]=m;
        }
        return known;
    }
    public Map Owned(string value,bool extended=true)
    {
        ulong id=Identifier(value);
        var items=Find(new[]{id},extended);
        if(!items.ContainsKey(id)||!(bool)items[id]["mine"])throw new InvalidOperationException("当前 Steam 账号不是此尖塔 MOD 的作者，或该项目不可访问。没有提交任何更新。");
        return items[id];
    }
    // Read only the public details of installed items. This path never edits a subscription.
    public Map CoverSources(string[] ids)
    {
        var numbers=ids.Select(Identifier).Distinct().ToArray();
        var result=new Map();
        for(int n=0;n<numbers.Length;n+=50)
        {
            progress("正在向 Steam 查询封面 · "+Math.Min(n+50,numbers.Length)+" / "+numbers.Length);
            ulong[] part=numbers.Skip(n).Take(50).ToArray();
            foreach(var pair in Find(part,false,true))
            {
                if(!part.Contains(pair.Key))continue;
                var item=pair.Value;
                if(!item.ContainsKey("preview_url"))continue;
                item.Remove("description");item.Remove("mine");item.Remove("state");
                item.Remove("visibility");item.Remove("subscribed");
                result[pair.Key.ToString(CultureInfo.InvariantCulture)]=item;
            }
        }
        return result;
    }
    public static ulong Identifier(string s)
    {
        ulong value;
        if(!Regex.IsMatch(s??"",@"\A[1-9][0-9]{0,19}\z")||!UInt64.TryParse(s,out value)||value==Invalid)
            throw new InvalidDataException("无效的工坊编号。");
        return value;
    }
    public Map ChangeSubscriptions(string action,string[] ids)
    {
        if(action!="subscribe"&&action!="unsubscribe"&&action!="download")throw new InvalidDataException("无效的 Steam 操作。");
        if(ids==null||ids.Length<1||ids.Length>500)throw new InvalidDataException("单次请操作 1 至 500 个工坊项目。");
        var numbers=ids.Select(Identifier).Distinct().ToArray();
        var known=Find(numbers,false,true);
        var info=new Map();
        foreach(var row in known){
            var item=row.Value;
            info[row.Key.ToString(CultureInfo.InvariantCulture)]=new Map{{"title",item["title"]},{"created",item["created"]},{"updated",item["updated"]}};
        }
        var failed=new List<string>();var successful=new List<string>();int n=0;
        foreach(ulong id in numbers)
        {
            string name=known.ContainsKey(id)?(string)known[id]["title"]:"";
            progress("正在处理工坊项目 "+(++n)+" / "+numbers.Length+" · "+(name==""?id.ToString():name));
            try
            {
                if(!known.ContainsKey(id))throw new InvalidDataException("此项目不可用，或不属于《杀戮尖塔 2》。");
                if(action=="download")
                {
                    uint state=Api<State>("GetItemState")(ugc,id);
                    if(!WorkshopBatch.Active(state))throw new InvalidOperationException("尚未订阅。");
                    if((state&48)==0&&Api<BoolOpt>("DownloadItem")(ugc,id,0)==0)throw new InvalidOperationException("Steam 未接受下载请求。");
                }
                else
                {
                    bool add=action=="subscribe";
                    var res=Await(Api<IdCall>(add?"SubscribeItem":"UnsubscribeItem")(ugc,id),add?1313:1315,16);
                    Require(BitConverter.ToInt32(res,0));
                    if(BitConverter.ToUInt64(res,8)!=id)throw new InvalidDataException("返回的项目编号不一致。");
                    if(add)try{Api<BoolOpt>("DownloadItem")(ugc,id,0);}catch{}
                }
                successful.Add(id.ToString(CultureInfo.InvariantCulture));
            }
            catch(Exception ex){failed.Add(id+"　"+ex.Message);}
        }
        return new Map{{"ok",successful.Count},{"successful",successful.ToArray()},{"failed",failed},{"info",info}};
    }
    static byte[] Bytes(string s){return U8.GetBytes(s+"\0");}
    static void Accepted(byte ok,string what){if(ok==0)throw new InvalidOperationException("Steam 未接受"+what+"，请检查内容和权限。");}
    void SetTags(ulong update,string[] labels)
    {
        var vals=new List<IntPtr>();
        var data=new TagArray{values=labels.Length==0?IntPtr.Zero:Marshal.AllocHGlobal(labels.Length*IntPtr.Size),length=labels.Length};
        try
        {
            for(int i=0;i<labels.Length;i++)
            {
                var raw=Bytes(labels[i]);var str=Marshal.AllocHGlobal(raw.Length);vals.Add(str);
                Marshal.Copy(raw,0,str,raw.Length);Marshal.WriteIntPtr(data.values,i*IntPtr.Size,str);
            }
            Accepted(Api<TagCall>("SetItemTags")(ugc,update,ref data,0),"项目标签");
        }
        finally{foreach(var ptr in vals)Marshal.FreeHGlobal(ptr);if(data.values!=IntPtr.Zero)Marshal.FreeHGlobal(data.values);}
    }
    public Map Publish(PublishDraft d,string content,string preview,Action<string> remember)
    {
        ulong id=d.Id;bool agreement=false;bool created=id==0;
        var priorDeps=new string[0];var priorLabels=new int[0];
        if(!created)
        {
            bool extended=d.Dependencies.Length>0||d.Descriptors.Length>0;
            var item=Owned(id.ToString(CultureInfo.InvariantCulture),extended);
            if(d.Expected!=""&&!Object.Equals(d.Expected,item["updated"]))
                throw new InvalidOperationException("这个作品在你打开后已更新。请先重新读取工坊目标，避免覆盖较新的版本。");
            if(extended){
                priorDeps=(string[])item["dependencies"];
                priorLabels=(int[])item["descriptors"];
            }
        }
        var extra=d.Dependencies.Where(n=>!priorDeps.Contains(n.ToString(CultureInfo.InvariantCulture))).ToArray();
        if(extra.Length>0)
        {
            progress("正在核对工坊前置…");
            var targets=Find(extra);
            foreach(var dep in extra)if(!targets.ContainsKey(dep))throw new InvalidOperationException("工坊前置 "+dep+" 不存在、不可访问或不属于本游戏。");
            Api<Dependency>("AddDependency");
        }
        if(d.Descriptors.Length>0)Api<Visible>("AddContentDescriptor");
        Api<Start>("StartItemUpdate");Api<Change>("SetItemContent");Api<Submit>("SubmitItemUpdate");
        if(preview!=null)Api<Change>("SetItemPreview");
        if(d.Title!="")Api<Change>("SetItemTitle");
        if(d.Description!="")Api<Change>("SetItemDescription");
        if(d.Title!=""||d.Description!="")Api<Change>("SetItemUpdateLanguage");
        if(d.Tags.Length>0)Api<TagCall>("SetItemTags");
        if(d.Visibility>=0)Api<Visible>("SetItemVisibility");
        string stage="before",newId="";
        try
        {
            if(created)
            {
                progress("正在创建新的工坊项目…");
                ulong creation=Api<Create>("CreateItem")(ugc,App,0);
                if(creation!=0&&creation!=Invalid)stage="creating";
                byte[] raw=Await(creation,3403,24);
                int response=BitConverter.ToInt32(raw,0);
                if(Rejected(response))stage="createRejected";
                Require(response);id=BitConverter.ToUInt64(raw,8);
                if(id==0||id==Invalid)throw new InvalidOperationException("创建结果缺少工坊编号，请先检查已发布作品。");
                stage="created";newId=id.ToString(CultureInfo.InvariantCulture);
                agreement=raw[16]!=0;remember(newId);
            }
            ulong update=Api<Start>("StartItemUpdate")(ugc,App,id);
            if(update==Invalid||update==0)throw new InvalidOperationException("无法创建工坊更新任务。");
            if(d.Title!=""||d.Description!="")Accepted(Api<Change>("SetItemUpdateLanguage")(ugc,update,Bytes(d.Language)),"作品语言");
            if(d.Title!="")Accepted(Api<Change>("SetItemTitle")(ugc,update,Bytes(d.Title)),"标题");
            if(d.Description!="")Accepted(Api<Change>("SetItemDescription")(ugc,update,Bytes(d.Description)),"说明");
            if(d.Visibility>=0)Accepted(Api<Visible>("SetItemVisibility")(ugc,update,d.Visibility),"可见性");
            SetTags(update,d.Tags);
            foreach(int mark in d.Descriptors.Except(priorLabels))
                Accepted(Api<Visible>("AddContentDescriptor")(ugc,update,mark),"内容标识");
            Accepted(Api<Change>("SetItemContent")(ugc,update,Bytes(content)),"MOD 文件夹");
            if(!String.IsNullOrEmpty(preview))Accepted(Api<Change>("SetItemPreview")(ugc,update,Bytes(preview)),"预览图");
            ulong submission=Api<Submit>("SubmitItemUpdate")(ugc,update,Bytes(d.Note));
            if(submission!=0&&submission!=Invalid)stage="submitting";
            byte[] result=Await(submission,3404,16,1800,update);
            ulong returned=BitConverter.ToUInt64(result,8);
            if(returned!=0 && returned!=id)throw new InvalidOperationException("项目编号与回执不匹配，请查看工坊实际状态。");
            int code=BitConverter.ToInt32(result,0);
            if(Rejected(code))stage="rejected";
            Require(code);agreement|=result[4]!=0;
            stage="received";
            var issues=new List<string>();
            foreach(ulong child in extra){
                try{
                    progress("作品已提交，正在添加前置 "+child+"…");
                    byte[] dep=Await(Api<Dependency>("AddDependency")(ugc,id,child),3412,24);
                    Require(BitConverter.ToInt32(dep,0));
                    if(BitConverter.ToUInt64(dep,8)!=id||BitConverter.ToUInt64(dep,16)!=child)
                        throw new InvalidDataException("工坊回执不一致，请到原页面核对。");
                }
                catch(Exception ex){issues.Add("前置 "+child+" 未确认添加成功。"+ex.Message);}
            }
            return new Map{{"id",id.ToString(CultureInfo.InvariantCulture)},{"created",created},{"agreement",agreement},{"warnings",issues}};
        }
        catch(Exception ex)
        {
            throw new PublishIssue(stage,newId,ex);
        }
    }
    // Treat timeouts, connectivity errors and unrecognized replies as ambiguous.
    static bool Rejected(int code)
    {
        switch(code){
            case 8:case 9:case 15:case 21:case 24:case 25:case 33:case 37:case 84:return true;
            default:return false;
        }
    }
}
