using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

// The web UI refers to mods by scan index. It never selects target file paths.
sealed partial class Desk
{
    const string App = "2868840", Exe = "SlayTheSpire2.exe";
    static readonly string Saves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlayTheSpire2");
    static readonly string Backups = Path.Combine(Entry.Home,"Backups");
    static readonly string Prefs = Path.Combine(Entry.Home,"preferences.json");
    static readonly string Paths = Path.Combine(Entry.Home,"paths.json");
    static readonly Encoding Utf8 = new UTF8Encoding(false,true);
    static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    const int Limit = 8 * 1024 * 1024;
    string game = "", settings = "", revision = "", modRevision = "";
    public Action<string> Progress=delegate{};
    public Func<string,string> Translate=s=>s;
    readonly Studio studio=new Studio();
    // Earlier versions stored one timestamp list for every Steam profile on this PC.
    // Only identify an account from the chosen settings. Never store its name or ID.
    string Subscriptions{
        get{
            uint profile=ProfileAccount(settings);
            if(profile==0)return Path.Combine(Entry.Home,"subscriptions.json");
            string key=UpdateFormat.Hex(BitConverter.GetBytes(profile)).Substring(0,24);
            return Path.Combine(Entry.Home,"Subscriptions",key+".json");
        }
    }
    Map CachedSubscriptions(List<string> warnings){
        if(ProfileAccount(settings)==0)return new Map();
        return TryRead(Subscriptions,warnings);
    }
    static readonly string LastPublished=Path.Combine(Entry.Home,"lastPublication.json");
    static readonly string Publications=Path.Combine(Entry.Home,"publicationHistory.json");
    public void CloseStudio(){studio.Clear();}
    readonly LocalMods packages=new LocalMods();
    string chosenZip="",externalRoot="";
    FolderLibrary library=new FolderLibrary(),localLibrary=new FolderLibrary();
    ContentSet incoming;
    List<ModItem> mods = new List<ModItem>();
    List<string> workshops = new List<string>();
    readonly Map steamCovers=new Map();

    static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength=Limit, RecursionLimit=48 }; }
    static object Get(Map map,string name)
    {
        object val;
        return map!=null && map.TryGetValue(name,out val) ? val : null;
    }
    static string Text(Map map,string name) { return Get(map,name) as string ?? ""; }
    internal static Map Read(string file)
    {
        var f = new FileInfo(file);
        if (!f.Exists) return new Map();
        if (f.Length>Limit) throw new InvalidDataException("文件超过 8 MB。");
        var data=Json().DeserializeObject(File.ReadAllText(file,Utf8)) as Map;
        if (data==null) throw new InvalidDataException("文件内容不是 JSON 对象。");
        return data;
    }
    static Map TryRead(string path,List<string> warnings)
    {
        try { return Read(path); }
        catch (Exception e) { warnings.Add("无法读取 "+Path.GetFileName(path)+"，"+e.Message);return new Map(); }
    }
    internal static void Write(string path,Map value)
    {
        if (value==null) throw new InvalidDataException("数据为空。");
        var bytes=Utf8.GetBytes(Json().Serialize(value));
        if (bytes.Length>Limit) throw new InvalidDataException("文件超过 8 MB。");
        string dir=Path.GetDirectoryName(path);
        Directory.CreateDirectory(dir);
        string temp=Path.Combine(dir,".spire-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            File.WriteAllBytes(temp,bytes);
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
        finally { try { File.Delete(temp); } catch {} }
    }
    static void AddFolder(List<string> list,string raw)
    {
        if (String.IsNullOrWhiteSpace(raw) || !Path.IsPathRooted(raw)) return;
        string path=Path.GetFullPath(raw).TrimEnd('\\');
        if (Directory.Exists(path) && !list.Contains(path,Names)) list.Add(path);
    }
    static List<string> Libraries()
    {
        var roots=new List<string>();
        FindLocalLibraries(roots);
        var folders=new List<string>();
        foreach (string root in roots)
        {
            AddFolder(folders,Path.Combine(root,"steamapps"));
            foreach(string sub in new[]{"steamapps","config"})
            {
                string file=Path.Combine(root,sub,"libraryfolders.vdf");
                try
                {
                    if (!File.Exists(file) || new FileInfo(file).Length>Limit) continue;
                    foreach(Match m in Regex.Matches(File.ReadAllText(file),@"""path""\s+""([^""]+)""",RegexOptions.IgnoreCase))
                        AddFolder(folders,Path.Combine(m.Groups[1].Value.Replace(@"\\",@"\"),"steamapps"));
                }
                catch {}
            }
        }
        return folders;
    }
    static bool IsGame(string dir)
    {
        return !String.IsNullOrEmpty(dir) && Path.IsPathRooted(dir) && File.Exists(Path.Combine(dir,Exe));
    }
    internal static bool Running()
    {
        var processes=Process.GetProcessesByName("SlayTheSpire2");
        foreach(var p in processes) p.Dispose();
        return processes.Length>0;
    }
    static void CheckClosed()
    {
        if (Running()) throw new InvalidOperationException("《杀戮尖塔 2》正在运行，请先退出游戏。");
    }
    // The browser never chooses an executable, PID or window. Re-identify the same instance
    // after the confirmation dialog, even if the user quit and restarted during the dialog.
    internal static string GameWindow(string directory,string confirmToken=null)
    {
        if(!IsGame(directory))throw new InvalidOperationException("请先设置游戏目录。");
        string expected=Path.GetFullPath(Path.Combine(directory,Exe));
        var candidates=Process.GetProcessesByName("SlayTheSpire2");
        try{
            int session;
            using(var me=Process.GetCurrentProcess())session=me.SessionId;
            Process gameWindow=null;
            foreach(var p in candidates){
                if(p.HasExited||p.SessionId!=session)continue;
                string file=p.MainModule.FileName;
                if(!Names.Equals(Path.GetFullPath(file),expected))continue;
                if(gameWindow!=null)throw new InvalidOperationException("检测到多个游戏实例，请在游戏中分别退出。");
                gameWindow=p;
            }
            if(gameWindow==null){
                if(candidates.Length==0)return "";
                throw new InvalidOperationException("运行中的游戏与所选目录不一致，未发送关闭请求。");
            }
            var target=gameWindow;
            string token=target.Id.ToString()+"/"+target.StartTime.ToUniversalTime().Ticks.ToString();
            if(target.MainWindowHandle==IntPtr.Zero)throw new InvalidOperationException("找不到可关闭的游戏窗口，请稍后重试或在游戏中退出。");
            if(confirmToken==null)return token;
            if(confirmToken!=token||target.HasExited)throw new InvalidOperationException("游戏进程已变化，请重新确认。");
            if(!target.CloseMainWindow())throw new InvalidOperationException("游戏未接受关闭请求，请在游戏内确认或退出。");
            return token;
        }catch(System.ComponentModel.Win32Exception){
            throw new InvalidOperationException("无法访问游戏窗口，请在游戏内正常退出。");
        }finally{foreach(var p in candidates)p.Dispose();}
    }
    void Discover(Map paths,List<string> warnings)
    {
        List<string> libs=Libraries();
        workshopLibraries=libs;
        game=Text(paths,"game");
        if(!IsGame(game)&&IsGame(Application.StartupPath))game=Application.StartupPath;
        if(!IsGame(game)){
            var parent=Directory.GetParent(Application.StartupPath.TrimEnd('\\'));
            if(parent!=null&&Names.Equals(parent.Name,"Mods")&&parent.Parent!=null&&IsGame(parent.Parent.FullName))
                game=parent.Parent.FullName;
        }
        if(!IsGame(game))
        {
            game=libs.Select(x=>Path.Combine(x,"common","Slay the Spire 2")).FirstOrDefault(IsGame) ?? "";
        }
        if(!IsGame(game))
        {
            warnings.Add("未找到 "+Exe+"，请在设置中选择游戏程序。");
            game="";
        }
        workshops=new List<string>();
        if(game!="")
        {
            var common=Directory.GetParent(game);
            if(common!=null && common.Parent!=null && Names.Equals(common.Name,"common"))
                AddFolder(workshops,Path.Combine(common.Parent.FullName,"workshop","content",App));
            foreach(string lib in libs)
                AddFolder(workshops,Path.Combine(lib,"workshop","content",App));
        }
        settings=Text(paths,"settings");
        if(settings=="")
        {
            string steam=Path.Combine(Saves,"steam");
            string[] found=Directory.Exists(steam)
                ? Directory.GetDirectories(steam).Select(x=>Path.Combine(x,"settings.save")).Where(File.Exists).ToArray()
                : new string[0];
            if(found.Length==1) settings=found[0];
            else if(found.Length>1) warnings.Add("检测到多个 Steam 账号，请在设置中选择对应账号的 settings.save。");
            else warnings.Add("未找到 settings.save，请先运行游戏并正常退出，或手动选择配置。");
        }
    }
    Map Scan()
    {
        revision="";studio.Clear();packages.Clear();chosenZip="";
        var warnings=new List<string>();
        if(SteamAppIdGuard.Warning!="")warnings.Add(SteamAppIdGuard.Warning);
        Discover(TryRead(Paths,warnings),warnings);
        var release=InstalledRelease(warnings);
        var cfg=new Map {{"revision",""},{"enabled",false},{"items",new object[0]},
            {"hasPlan",false},{"planDiff",false},{"planItems",new object[0]}};
        if(settings!="")
        {
            try { cfg=Config.Read(settings); }
            catch(Exception ex) { warnings.Add(ex.Message); }
        }
        int oldWarnings=warnings.Count;
        var startDisk=workshopFiles.Snapshot(WorkshopRoots());
        mods=Scanner.Scan(game,workshops,warnings);
        SteamWorkshopCache.AttachCompatibility(workshops,mods);
        object changes=Changes.Record(game,mods,oldWarnings==warnings.Count,warnings);
        revision=Text(cfg,"revision");
        modRevision=Text(cfg,"modRevision");
        incoming=null;library=new FolderLibrary();
        localLibrary=FolderLibrary.Read(game==""?"":Path.Combine(game,"Mods"),mods);
        return new Map {{"game",game},{"version",release.version},{"release",release},{"localOnly",StartupAudit.LocalOnly},{"integrity",ExecutionSafety.Current().Report()},{"workshops",workshops},{"settings",settings},
            {"detached",DetachedForScan()},{"alternateData",StartupStorage.OtherHome},{"alternateLoader",StartupStorage.OtherRuntime},{"alternateView",StartupStorage.OtherView},{"workshopDisk",startDisk},{"configNotes",warnings.Take(oldWarnings).ToArray()},{"config",cfg},{"mods",mods},{"warnings",warnings},{"running",Running()},
            {"changes",changes},{"subscribed",CachedSubscriptions(warnings)},{"lastPublication",TryRead(LastPublished,warnings)},{"publicationHistory",Get(TryRead(Publications,warnings),"items") as object[]??new object[0]},{"localCandidates",localLibrary.Loose.Count},{"cover",Artwork.Read()},{"home",Entry.Home},{"prefs",TryRead(Prefs,warnings)},{"covers",Workshop.Cached(mods,game)},{"audit",new ResourceAudit(mods).Run()}};
    }
    void Verify(Map a)
    {
        CheckClosed();
        if(revision=="" || revision!=Text(a,"revision"))
            throw new InvalidOperationException("当前配置不可用或已更改。请检查设置并重新扫描。");
    }
    static int Index(object value, int count)
    {
        if(!(value is int) || (int)value<0 || (int)value>=count)
            throw new InvalidDataException("MOD 索引无效，请重新扫描。");
        return (int)value;
    }
    void Apply(Map a,bool automatic=false)
    {
        Verify(a);
        object[] order=Get(a,"order") as object[];
        if(order==null || !(Get(a,"enabled") is bool)) throw new InvalidDataException("无效的 MOD 列表。");
        if(!IsGame(game)) throw new InvalidOperationException("请先选择游戏目录。");
        var ids=new List<int>();
        var on=new HashSet<int>();
        foreach(object raw in order)
        {
            int index=Index(raw,mods.Count);
            if(!on.Add(index)) throw new InvalidDataException("启用列表中有重复项。");
            ids.Add(index);
        }
        var latest=Scanner.Scan(game,workshops,new List<string>());
        if(!mods.Select(x=>x.manifest+"\0"+x.id+"\0"+x.version+"\0"+x.fileStamp+"\0"+x.bytes).SequenceEqual(latest.Select(x=>x.manifest+"\0"+x.id+"\0"+x.version+"\0"+x.fileStamp+"\0"+x.bytes)))
            throw new InvalidOperationException("已安装的 MOD 发生了变化，请重新扫描后再应用。");
        ids.AddRange(Enumerable.Range(0,mods.Count).Where(i=>!on.Contains(i)));
        object[] items=ids.Select(i=>(object)new Map{
            {"id",mods[i].id},{"source",mods[i].source},{"workshopId",mods[i].workshop},
            {"path",mods[i].path},{"enabled",on.Contains(i)}
        }).ToArray();
        CheckClosed();
        string expected=revision;
        if(automatic&&modRevision!=""){
            // The game can save audio/video settings on exit. Only rebase onto those
            // changes if the MOD list and the launcher plan are both unchanged.
            var disk=Config.Read(settings);
            if(Text(disk,"modRevision")==modRevision)expected=Text(disk,"revision");
        }
        CheckClosed();
        Config.Apply(settings,expected,(bool)a["enabled"],items,Backups);
    }
    // Capture scan data before starting the background request. Applying a playset can run concurrently.
    public Func<object> CoverJob(Map args,Action<int,int> progress)
    {
        var snapshot=mods.ToList();
        Map saved;
        saved=CachedSubscriptions(new List<string>());
        foreach(var rec in steamCovers)saved[rec.Key]=rec.Value;
        string mode=Text(args,"mode"),only=Text(args,"only");
        if(mode=="direct")
        {
            object[] choices=Get(args,"ids") as object[];
            if(choices==null||choices.Any(value=>!(value is string)))throw new InvalidDataException("工坊编号列表无效。");
            var wanted=new HashSet<string>(choices.Cast<string>());
            snapshot=snapshot.Where(m=>wanted.Contains(m.workshop)&&steamCovers.ContainsKey(m.workshop)).ToList();
            if(snapshot.Count==0)throw new InvalidOperationException("未取得可用的工坊图片地址。");
            mode="client";
        }
        return ()=>Workshop.Refresh(snapshot,mode==""?"all":mode,only,saved,progress);
    }
    public object Action(string op,Map a)
    {
        switch(op)
        {
            case "scan": return Scan();
            case "workshopRefresh":return RefreshWorkshop();
            case "backupCovers":return Workshop.Backup(mods,game);
            case "published":{
                CheckClosed();
                using(var client=new SteamBridge(game,Progress))return client.UserItems(true);
            }
            case "ownedItem":{
                CheckClosed();
                using(var client=new SteamBridge(game,Progress))return client.Owned(Text(a,"id"));
            }
            case "uploadReview":return UploadReview.Check(Text(a,"id"),Text(a,"key"));
            case "installedReview":{
                var mod=mods[Index(Get(a,"index"),mods.Count)];
                if(mod.workshop!=Text(a,"workshop"))throw new InvalidDataException("请重新扫描后再核对文件。");
                return UploadReview.Installed(mod,workshops);
            }
            case "coverSources":{
                CheckClosed();
                if(Object.Equals(Get(a,"background"),true)&&!SteamAccess.Connected)return 0;
                var ids=Get(a,"ids") as object[];
                var known=new HashSet<string>(mods.Where(m=>m.source=="steam_workshop").Select(m=>m.workshop));
                if(ids==null||ids.Length==0||ids.Length>known.Count||!ids.All(x=>x is string&&known.Contains((string)x)))
                    throw new InvalidDataException("请重新扫描后选择已安装的工坊项目。");
                using(var client=new SteamBridge(game,Progress)){
                    Map src=client.CoverSources(ids.Cast<string>().ToArray());
                    foreach(string id in ids)steamCovers.Remove(id);
                    foreach(var rec in src)steamCovers[rec.Key]=rec.Value;
                    return src.Count;
                }
            }
            case "subscriptions":{
                CheckClosed();
                Map subscribed=new Map();
                using(var client=new SteamBridge(game,Progress))
                {
                    foreach(Map r in client.UserItems(false))
                    {
                        r.Remove("description");r.Remove("mine");r.Remove("visibility");subscribed[Text(r,"id")]=r;
                    }
                }
                uint selected=ProfileAccount(settings);
                if(selected!=0&&SteamAccess.SameProfile(selected))Write(Subscriptions,subscribed);
                steamCovers.Clear();return subscribed;
            }
            case "steamItem":{
                CheckClosed();
                var ids=Get(a,"ids") as object[];
                if(ids==null||!ids.All(x=>x is string))throw new InvalidDataException("无效的工坊列表。");
                return SubscriptionAction(Text(a,"kind"),ids.Cast<string>().ToArray());
            }
            case "inspectSource":{
                string path=studio.Folder;
                if(Get(a,"index")!=null){
                    ModItem m=mods[Index(Get(a,"index"),mods.Count)];
                    if(m.source!="mods_directory")throw new InvalidOperationException("请选择本地 MOD。");path=m.path;
                }
                return studio.Inspect(path,workshops);
            }
            case "endSource":studio.Clear();return true;
            case "bundledPreview":return studio.UseBundled();
            case "clearPreview":return studio.SetCover("");
            case "publish":{
                CheckClosed();
                string intent=Text(a,"intent");
                if((intent!="new"&&intent!="update")||!UploadReview.ValidKey(Text(a,"key"))||(intent=="update"&&String.IsNullOrWhiteSpace(Text(a,"expected"))))
                    throw new InvalidDataException("缺少目标或文件核对信息，请重新选择。");
                var result=(Map)studio.Publish(game,a,Progress,id=>Write(LastPublished,new Map{{"id",id},{"mod",Text(a,"mod")},{"pending",true},{"time",DateTime.Now.ToString("yyyy-MM-dd HH:mm")}}));
                var entry=new Map(result);
                entry.Remove("warnings");entry.Remove("agreement");
                entry["time"]=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                entry["title"]=Text(a,"title")!=""?Text(a,"title"):Text(a,"originalTitle");
                entry["note"]=Text(a,"note");
                result["receipt"]=entry;
                try{
                    var items=Get(Read(Publications),"items") as object[]??new object[0];
                    Write(Publications,new Map{{"items",new object[]{entry}.Concat(items).Take(100).ToArray()}});
                    Write(LastPublished,entry);
                }catch{((List<string>)result["warnings"]).Add("Steam 已接收作品，本机未能保存完整记录。请记下上方工坊编号。");}
                return result;
            }
            case "resetArt":return Artwork.Set("");
            case "catalog":return new ResourceAudit(mods).Catalog(Index(Get(a,"index"),mods.Count));
            case "manifest":{
                string manifest=mods[Index(Get(a,"index"),mods.Count)].manifest;
                if((File.GetAttributes(manifest)&FileAttributes.ReparsePoint)!=0||new FileInfo(manifest).Length>1024*1024)throw new InvalidDataException("无法读取该清单。");
                return File.ReadAllText(manifest,Utf8);
            }
            case "folders":
                if(Text(a,"which")=="local") library=localLibrary;
                else if(Text(a,"which")=="external" && externalRoot!="")library=FolderLibrary.Read(externalRoot,null);
                else throw new InvalidOperationException("请先选择本地目录。");
                return library.Info();
            case "previewFolder":{
                var m=library.Found[Index(Get(a,"index"),library.Found.Count)];
                incoming=new ContentSet(m.path,false);
                if(!Names.Equals(incoming.Mod.id,m.id))throw new IOException("请重新扫描目录。");
                return incoming.Info();
            }
            case "installFolder":
                CheckClosed();
                if(incoming==null)throw new InvalidOperationException("请先选择本地 MOD。");
                incoming.Install(game,Scanner.Scan(game,workshops,new List<string>()),CheckClosed);
                return Scan();
            case "candidateZip":{
                CheckClosed();
                var z=library.Loose[Index(Get(a,"index"),library.Loose.Count)];
                if(!((bool)z["zip"]))throw new InvalidOperationException("仅支持 ZIP 格式。");
                return packages.Preview(Text(z,"path"),game,mods);
            }
            case "previewZip":
                CheckClosed();return packages.Preview(chosenZip,game,mods);
            case "installZip":
                CheckClosed();packages.Install(game,Scanner.Scan(game,workshops,new List<string>()),CheckClosed);return Scan();
            case "vault":return LocalMods.ListRemoved(game);
            case "removeLocal":{
                CheckClosed();
                ModItem item=mods[Index(Get(a,"index"),mods.Count)];
                var fresh=Scanner.Scan(game,workshops,new List<string>());
                if(!fresh.Any(m=>m.manifest==item.manifest&&m.id==item.id&&m.source==item.source&&m.version==item.version))
                    throw new InvalidOperationException("本地 MOD 已变更，请重新扫描。");
                LocalMods.Remove(game,item,fresh,CheckClosed);return Scan();
            }
            case "returnLocal":
                CheckClosed();LocalMods.Restore(game,Text(a,"key"),Scanner.Scan(game,workshops,new List<string>()),CheckClosed);return Scan();
            case "hashes":{
                var raw=Get(a,"indices") as object[];
                if(raw==null)throw new InvalidDataException("无效的文件核对列表。");
                var indices=raw.Select(x=>Index(x,mods.Count)).ToArray();
                return CoreFiles.Compute(mods,indices,Progress);
            }
            case "gameWindow":return GameWindow(game);
            case "closeGame":{
                string token=Text(a,"token");
                if(token==""||!Object.Equals(Get(a,"confirm"),true))throw new InvalidOperationException("请先确认关闭游戏。");
                return GameWindow(game,token)!="";
            }
            case "share": return Share.Encode(Get(a,"value") as Map);
            case "decode": return Share.Decode(Text(a,"code"));
            case "logs": return LogReview.Load(Saves,mods);
            case "covers": return CoverJob(a,null)();
            case "save": Write(Prefs,Get(a,"prefs") as Map);return true;
            case "apply": Apply(a);return Scan();
            case "applyFast":{
                Apply(a,true);
                var saved=Config.Read(settings);
                revision=Text(saved,"revision");
                modRevision=Text(saved,"modRevision");
                return saved;
            }
            case "history": return Config.History(settings,Backups);
            case "restore":
                Verify(a);
                Config.Restore(settings,revision,Text(a,"key"),Backups);
                return Scan();
            default: throw new InvalidOperationException("操作不受支持。");
        }
    }

    static void Shell(string target)
    {
        if(target.StartsWith("steam://",StringComparison.OrdinalIgnoreCase)){
            StartupAudit.RequireOnline();
            SteamNotices.Protect();
            SteamAccess.CheckRunningLevel();
            StartupAudit.SteamLink();
        }
        if(StartupAudit.LocalOnly&&(target.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||
             target.StartsWith("http://",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException(StartupAudit.Offline);
        using(var p=Process.Start(new ProcessStartInfo(target){UseShellExecute=true})) {}
    }
    static bool AllowedWorkshopUrl(string value)
    {
        Uri u;
        if(String.IsNullOrEmpty(value)||value.Length>4096||value.Any(c=>c<=' '||c=='\\'||c=='"')||
           !Uri.TryCreate(value,UriKind.Absolute,out u)||u.Scheme!=Uri.UriSchemeHttps||!u.IsDefaultPort||
           u.UserInfo.Length!=0||!u.Host.Equals("steamcommunity.com",StringComparison.OrdinalIgnoreCase))return false;
        if(!value.StartsWith("https://steamcommunity.com/",StringComparison.OrdinalIgnoreCase)||u.Fragment!="")return false;
        return (u.AbsolutePath=="/sharedfiles/filedetails/"&&Regex.IsMatch(u.Query,@"^\?id=[1-9][0-9]{0,19}$"))||
            (u.AbsolutePath=="/workshop/browse/"&&u.Query.StartsWith("?appid="+App+"&searchtext=",StringComparison.Ordinal))||
            (u.AbsolutePath=="/sharedfiles/workshoplegalagreement"&&u.Query=="");
    }
    object WorkshopPage(string url,string clientItem=null)
    {
        StartupAudit.RequireOnline();
        ExecutionSafety.BeforeSteam();
        if(!AllowedWorkshopUrl(url))throw new InvalidOperationException("位置无效。");
        if(clientItem!=null){
            // Never start or repair Steam in response to a web command.
            SteamAccess.RequireClient();
            try{Shell("steam://url/CommunityFilePage/"+clientItem);return true;}
            catch(System.ComponentModel.Win32Exception){throw new InvalidOperationException("无法打开 Steam 客户端。请复制工坊链接后手动打开。");}
        }
        try{
            string handler=SteamNotices.Handler("https");
            if(handler=="unknown"||SteamNotices.IsSteam(handler)){
                StartupAudit.BlockedRedirect();
                return new {copyUrl=url};
            }
            StartupAudit.WorkshopWeb();
            Shell(url);return true;
        }catch(System.ComponentModel.Win32Exception){return new {copyUrl=url};}
         catch(InvalidOperationException){return new {copyUrl=url};}
    }
    static string ItemPage(string number)
    {
        SteamBridge.Identifier(number);
        return "https://steamcommunity.com/sharedfiles/filedetails/?id="+number;
    }
    object Open(Map a)
    {
        string kind=Text(a,"kind"), path;
        switch(kind)
        {
            case "friends":Shell("steam://open/friends");return true;
            case "downloads":Shell("steam://open/downloads");return true;
            case "rules":ExecutionSafety.BeforeSteam();Shell("https://megacrit.com/sts2-mod-rules/");return true;
            case "agreement":return WorkshopPage("https://steamcommunity.com/sharedfiles/workshoplegalagreement");
            case "workshop":
            case "client":{
                string item=mods[Index(Get(a,"index"),mods.Count)].workshop;
                return WorkshopPage(ItemPage(item),kind=="client"?item:null);
            }
            case "loose":path=Path.GetDirectoryName(Text(library.Loose[Index(Get(a,"index"),library.Loose.Count)],"path"));break;
            case "candidate":path=library.Found[Index(Get(a,"index"),library.Found.Count)].path;break;
            case "game":path=game;break;
            case "mods":path=game==""?"":Path.Combine(game,"Mods");break;
            case "settings":path=settings==""?Saves:Path.GetDirectoryName(settings);break;
            case "home":path=Entry.Home;break;
            case "backups":path=Backups;Directory.CreateDirectory(path);break;
            case "logs":path=Path.Combine(Saves,"logs");break;
            case "mod":path=mods[Index(Get(a,"index"),mods.Count)].path;break;
            case "shopSearch":{
                string name=mods[Index(Get(a,"index"),mods.Count)].name??"";
                int len=Math.Min(name.Length,180);
                if(len>0&&Char.IsHighSurrogate(name[len-1]))len--;
                return WorkshopPage("https://steamcommunity.com/workshop/browse/?appid="+App+"&searchtext="+Uri.EscapeDataString(name.Substring(0,len)));
            }
            case "externalWorkshop":return WorkshopPage(ItemPage(Text(a,"id")));
            default: throw new InvalidDataException("位置无效。");
        }
        if(!Directory.Exists(path)) throw new DirectoryNotFoundException("找不到目录。"+path);
        Shell(path);return true;
    }
    object Browse(IWin32Window owner,string kind)
    {
        Map paths=new Map();
        if(kind!="auto")
        {
            bool chooseGame=kind=="game";
            if(!chooseGame && kind!="settings") throw new InvalidDataException("位置无效。");
            paths=TryRead(Paths,new List<string>());
            string expected=chooseGame?Exe:"settings.save";
            using(var dlg=new OpenFileDialog {
                RestoreDirectory=true,CheckFileExists=true,Multiselect=false,
                Title=chooseGame?Translate("选择杀戮尖塔 2 的游戏程序"):Translate("选择游戏账号下的 settings.save"),
                InitialDirectory=chooseGame?game:Path.Combine(Saves,"steam"),
                Filter=expected+"|"+expected,FileName=expected
            })
            {
                if(dlg.ShowDialog(owner)!=DialogResult.OK) return null;
                if(!Names.Equals(Path.GetFileName(dlg.FileName),expected)) throw new InvalidDataException("请选择 "+expected+"。");
                if(!chooseGame) Config.Read(dlg.FileName);
                paths[kind]=chooseGame?Path.GetDirectoryName(dlg.FileName):dlg.FileName;
            }
        }
        Write(Paths,paths);
        return Scan();
    }
    // Keep the native dialog on the UI thread and process frames on a worker.
    public Func<object> PickPreview(IWin32Window owner)
    {
        using(var input=new OpenFileDialog{RestoreDirectory=true,Filter=Translate("工坊主封面|*.png;*.jpg;*.jpeg;*.gif|GIF 动图|*.gif"),Title=Translate("选择工坊主封面（JPG、PNG 或 GIF）"),CheckFileExists=true})
        {
            if(input.ShowDialog(owner)!=DialogResult.OK)return null;
            string file=input.FileName;
            return ()=>studio.SetCover(file);
        }
    }
    public object Interactive(IWin32Window owner,string op,Map a)
    {
        string filter=Translate("播放集文件 (*.json)|*.json");
        switch(op)
        {
            case "authorZipPicker":
                using(var input=new OpenFileDialog{RestoreDirectory=true,Filter=Translate("单个 MOD 压缩包 (*.zip)|*.zip"),Title=Translate("选择自己的分发 ZIP，仅读取，不安装"),CheckFileExists=true,Multiselect=false})
                {
                    if(input.ShowDialog(owner)!=DialogResult.OK)return false;
                    studio.Clear();studio.Folder=input.FileName;return true;
                }
            case "sourcePicker":
                using(var input=new FolderBrowserDialog{Description=Translate("选择自己的 MOD 分发目录，或含 workshop.json 与 content 的官方工作目录"),SelectedPath=game==""?"":Path.Combine(game,"Mods"),ShowNewFolderButton=false})
                {
                    if(input.ShowDialog(owner)!=DialogResult.OK)return false;
                    studio.Clear();studio.Folder=input.SelectedPath;return true;
                }
            case "coverPicker":
                using(var input=new OpenFileDialog{RestoreDirectory=true,Filter=Translate("封面图片|*.png;*.jpg;*.jpeg;*.bmp"),Title=Translate("选择你画的管理器封面"),CheckFileExists=true})
                {
                    if(input.ShowDialog(owner)!=DialogResult.OK)return null;
                    return Artwork.Set(input.FileName);
                }
            case "folderPicker":
                using(var input=new FolderBrowserDialog{Description=Translate("选择要扫描的 MOD 目录，可包含多个 MOD 子文件夹"),ShowNewFolderButton=false,SelectedPath=externalRoot})
                {
                    if(input.ShowDialog(owner)!=DialogResult.OK)return false;
                    externalRoot=input.SelectedPath;return true;
                }
            case "zipPicker":
                CheckClosed();packages.Clear();chosenZip="";
                using(var input=new OpenFileDialog{RestoreDirectory=true,Filter=Translate("本地 MOD 压缩包 (*.zip)|*.zip"),Title=Translate("选择要安装的 MOD 压缩包"),CheckFileExists=true})
                {
                    if(input.ShowDialog(owner)!=DialogResult.OK)return false;
                    chosenZip=input.FileName;return true;
                }
            case "browse":return Browse(owner,Text(a,"kind"));
            case "open":return Open(a);
            case "launch":
                CheckClosed();
                if(!IsGame(game)) throw new InvalidOperationException("请先设置游戏目录。");
                Shell("steam://rungameid/"+App);return true;
            case "copy":
                string s=Text(a,"text");
                if(s.Length==0 || s.Length>Limit) throw new InvalidDataException("要复制的内容为空或太长。");
                if(Object.Equals(Get(a,"verifyShare"),true)){
                    try{
                        Clipboard.SetText(s);
                        if(Clipboard.GetText()!=s)throw new IOException();
                    }catch{throw new IOException("联机码未能完整写入剪贴板。请在“导入 / 导出”中选中完整联机码复制，或导出 JSON。");}
                    return true;
                }
                Clipboard.SetText(s);return true;
            case "paste":
                if(!Clipboard.ContainsText())throw new InvalidDataException("剪贴板中没有文字。");
                return Share.Decode(Clipboard.GetText());
            case "import":
                using(var input=new OpenFileDialog{RestoreDirectory=true,Filter=filter,Title=Translate("导入播放集")})
                {
                    if(input.ShowDialog(owner)!=DialogResult.OK) return null;
                    if(!Names.Equals(Path.GetExtension(input.FileName),".json")) throw new InvalidDataException("请选择 JSON 文件。");
                    return Read(input.FileName);
                }
            case "export":
                string name=String.Join("_",Text(a,"name").Split(Path.GetInvalidFileNameChars())).Trim().Trim('.');
                if(name=="") name=Translate("尖塔播放集");
                if(!name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)) name+=".json";
                using(var output=new SaveFileDialog { RestoreDirectory=true,Filter=filter,Title=Translate("导出播放集"),
                    FileName=name,DefaultExt="json",OverwritePrompt=true })
                {
                    if(output.ShowDialog(owner)!=DialogResult.OK) return null;
                    if(!Names.Equals(Path.GetExtension(output.FileName),".json")) throw new InvalidDataException("请保存为 JSON 文件。");
                    Write(output.FileName,Get(a,"value") as Map);
                    return true;
                }
            default: throw new InvalidOperationException("操作不受支持。");
        }
    }
}
