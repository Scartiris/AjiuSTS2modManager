using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Read only Steam's content revision fields. Activity timestamps and account-specific
// fields are excluded, so opening the client does not itself trigger a refresh.
static class WorkshopDisk
{
    static readonly Regex VersionLine=new Regex(@"^\s*""(manifest|latest_manifest|timeupdated|latest_timeupdated)""\s+""([0-9]{1,21})""\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex NumberLine=new Regex(@"^\s*""([0-9]{1,20})""\s*$",RegexOptions.CultureInvariant);
    internal static string Stamp(IEnumerable<string> roots)
    {
        var records=new List<string>();
        foreach(string root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                var parent=Directory.GetParent(root);
                if(parent==null||parent.Parent==null)continue;
                // A subscription may create its directory before or after Steam writes the ACF.
                // Read the direct children in one enumeration, without opening any MOD files.
                var dir=new DirectoryInfo(root);
                if(dir.Exists){
                    LocalMods.CheckParents(root);
                    records.Add("root/"+dir.FullName);
                    foreach(var entry in dir.EnumerateDirectories()){
                        ulong number;
                        if((entry.Attributes&FileAttributes.ReparsePoint)!=0||
                           !UInt64.TryParse(entry.Name,NumberStyles.None,CultureInfo.InvariantCulture,out number)||number==0)continue;
                        records.Add("folder/"+entry.Name+"/"+entry.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                    }
                }
                string file=Path.Combine(parent.Parent.FullName,"appworkshop_2868840.acf");
                var info=new FileInfo(file);
                if(!info.Exists)continue;
                if(info.Length>16*1024*1024||info.Length==0||(info.Attributes&FileAttributes.ReparsePoint)!=0)return "";
                LocalMods.CheckParents(info.DirectoryName);
                long length=info.Length,modified=info.LastWriteTimeUtc.Ticks;
                var data=new List<string>();
                using(var reader=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8)){
                    string s,id="",section="";int level=0,lines=0;
                    while((s=reader.ReadLine())!=null){
                        if(++lines>500000||s.Length>4096)return "";
                        var text=s.Trim();
                        if(text=="{"){level++;continue;}
                        if(text=="}"){
                            if(--level<0)return "";
                            if(level<3)id="";
                            if(level<2)section="";
                            continue;
                        }
                        if(level==1){
                            if(text.Equals("\"WorkshopItemsInstalled\"",StringComparison.OrdinalIgnoreCase))section="i";
                            if(text.Equals("\"WorkshopItemDetails\"",StringComparison.OrdinalIgnoreCase))section="d";
                        }else if(level==2&&section!=""){
                            var m=NumberLine.Match(text);
                            id=m.Success?m.Groups[1].Value:"";
                        }else if(level==3&&id!=""&&section!=""){
                            var v=VersionLine.Match(text);
                            if(v.Success)data.Add(section+id+"/"+v.Groups[1].Value.ToLowerInvariant()+"/"+v.Groups[2].Value);
                        }
                    }
                    if(level!=0)return "";
                }
                info.Refresh();
                if(!info.Exists||info.Length!=length||info.LastWriteTimeUtc.Ticks!=modified)return "";
                records.Add("acf/"+file);
                records.AddRange(data);
            }catch{return "";}
        }
        if(records.Count==0)return "";
        records.Sort(StringComparer.Ordinal);
        return UpdateFormat.Hex(Encoding.UTF8.GetBytes(String.Join("\n",records))).Substring(0,24);
    }
}

// ACF and top-level folder polling cover startup and first subscriptions. File events
// also catch a manifest that Steam finishes later, including a nested or in-place write.
// Events are hints only. They never load files or alter the current list on their own.
sealed class WorkshopFiles:IDisposable
{
    readonly Dictionary<string,FileSystemWatcher> watchers=new Dictionary<string,FileSystemWatcher>(StringComparer.OrdinalIgnoreCase);
    long generation,lastWrite;
    bool closed;
    void Touch(){
        Interlocked.Exchange(ref lastWrite,Stopwatch.GetTimestamp());
        Interlocked.Increment(ref generation);
    }
    void Changed(object sender,FileSystemEventArgs e){
        string name=e.Name??"";
        if(e.ChangeType==WatcherChangeTypes.Changed&&
            !name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)&&
            !name.EndsWith(".pck",StringComparison.OrdinalIgnoreCase)&&
            !name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))return;
        Touch();
    }
    void LostEvents(object sender,ErrorEventArgs e){Touch();}
    internal bool Settling{
        get{long at=Interlocked.Read(ref lastWrite);return at!=0&&Stopwatch.GetTimestamp()-at<Stopwatch.Frequency;}
    }
    internal string Snapshot(List<string> roots){
        lock(watchers){
            if(!closed&&!StartupAudit.LocalOnly){
                foreach(string root in watchers.Keys.ToArray()){
                    if(roots.Contains(root,StringComparer.OrdinalIgnoreCase)&&Directory.Exists(root)&&watchers[root].EnableRaisingEvents)continue;
                    watchers[root].Dispose();watchers.Remove(root);
                }
                foreach(var root in roots){
                    if(watchers.ContainsKey(root)||!Directory.Exists(root)||watchers.Count>=32)continue;
                    FileSystemWatcher w=null;
                    try{
                        LocalMods.CheckParents(root);
                        w=new FileSystemWatcher(root){
                            IncludeSubdirectories=true,
                            NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Size
                        };
                        w.Created+=Changed;w.Deleted+=Changed;w.Renamed+=Changed;w.Changed+=Changed;w.Error+=LostEvents;
                        w.EnableRaisingEvents=true;watchers.Add(root,w);
                    }catch{if(w!=null)w.Dispose();} // Unsupported volume. Disk polling stays active.
                }
            }
        }
        var stamp=WorkshopDisk.Stamp(roots);
        return stamp==""?"":stamp+"."+Interlocked.Read(ref generation).ToString(CultureInfo.InvariantCulture);
    }
    public void Dispose(){
        lock(watchers){
            closed=true;
            foreach(var watch in watchers.Values)watch.Dispose();
            watchers.Clear();
        }
    }
}

sealed partial class Desk
{
    readonly WorkshopFiles workshopFiles=new WorkshopFiles();
    List<string> workshopLibraries=new List<string>();
    internal void CloseWorkshop(){workshopFiles.Dispose();}
    readonly WorkshopBatch workshopBatch=new WorkshopBatch();
    readonly object detachedLock=new object();
    readonly HashSet<string> newlySubscribed=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> deferredDownloads=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> detachedItems=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> absentAfterReceipt=new HashSet<string>(StringComparer.Ordinal);
    readonly Dictionary<string,DateTime> recentRemovals=new Dictionary<string,DateTime>();
    string subscriptionGame="";
    string subscriptionSettings="";
    string backgroundIssue="";
    // A short, per-profile hold prevents the last ACF snapshot from undoing
    // a confirmed receipt when the user immediately restarts the manager.
    const int ReceiptSeconds=45;
    void LoadReceipts(){
        if(ProfileAccount(settings)==0)return;
        try{
            var now=DateTime.UtcNow;
            foreach(var rec in Read(Subscriptions+".recent").Take(30000)){
                long ticks;ulong id;
                if(!UInt64.TryParse(rec.Key,NumberStyles.None,CultureInfo.InvariantCulture,out id)||id==0||id==UInt64.MaxValue||
                   id.ToString(CultureInfo.InvariantCulture)!=rec.Key||
                   !Int64.TryParse(rec.Value as string,NumberStyles.None,CultureInfo.InvariantCulture,out ticks)||
                   ticks<=now.Ticks||ticks>now.AddSeconds(ReceiptSeconds).Ticks)continue;
                recentRemovals[rec.Key]=new DateTime(ticks,DateTimeKind.Utc);
                if(mods.Any(m=>m.workshop==rec.Key))detachedItems.Add(rec.Key);
            }
        }catch{}
    }
    void SaveReceipts(){
        uint profile=ProfileAccount(settings);
        if(profile==0||!SteamAccess.SameProfile(profile))return;
        try{
            var data=new Map();
            var now=DateTime.UtcNow;
            foreach(var item in recentRemovals)if(item.Value>now)
                data[item.Key]=item.Value.Ticks.ToString(CultureInfo.InvariantCulture);
            Write(Subscriptions+".recent",data);
        }catch{}
    }
    string[] DetachedForScan(){
        lock(detachedLock){
            if(!Names.Equals(subscriptionGame,game)||!Names.Equals(subscriptionSettings,settings)){
                subscriptionGame=game;subscriptionSettings=settings;
                detachedItems.Clear();recentRemovals.Clear();newlySubscribed.Clear();deferredDownloads.Clear();absentAfterReceipt.Clear();
                steamCovers.Clear();backgroundIssue="";SteamAccess.Clear();LoadReceipts();
            }
            return detachedItems.Where(id=>mods.Any(m=>m.workshop==id)).ToArray();
        }
    }
    HashSet<ulong> RemovalHold(){
        lock(detachedLock){
            foreach(var stale in recentRemovals.Where(k=>k.Value<=DateTime.UtcNow).Select(k=>k.Key).ToArray())recentRemovals.Remove(stale);
            return new HashSet<ulong>(recentRemovals.Keys.Select(SteamBridge.Identifier));
        }
    }
    object SubscriptionAction(string kind,string[] ids){
        Map response;
        using(var client=new SteamBridge(game,Progress)){
            response=client.ChangeSubscriptions(kind,ids);
            string[] success=(string[])response["successful"];
            if(success.Length==0)return response;
            // An operation receipt takes precedence while the client cache catches up.
            try{
                var active=new HashSet<string>(((IWorkshopClient)client).Subscribed().Select(id=>id.ToString(CultureInfo.InvariantCulture)));
                if(kind=="unsubscribe")active.ExceptWith(success);
                if(kind=="subscribe")active.UnionWith(success);
                response["active"]=active.ToArray();
                var session=(IWorkshopClient)client;
                response["rows"]=active.Select(id=>{
                    uint f=session.Status(SteamBridge.Identifier(id));
                    return new WorkshopRow{id=id,flags=f,phase=(f&16)!=0?"downloading":(f&32)!=0?"queued":
                     (f&8)!=0?"available":(f&4)!=0?"ok":"waiting"};
                }).ToArray();
            }catch{}
            if(kind=="subscribe"||kind=="unsubscribe"){
                lock(detachedLock){
                    foreach(var id in success){
                        absentAfterReceipt.Remove(id);
                        if(kind=="unsubscribe"){
                            detachedItems.Add(id);newlySubscribed.Remove(id);
                            recentRemovals[id]=DateTime.UtcNow.AddSeconds(ReceiptSeconds);
                        }else{
                            detachedItems.Remove(id);recentRemovals.Remove(id);newlySubscribed.Add(id);
                        }
                    }
                    SaveReceipts();
                }
                // Purge only stale metadata for the exact accepted operations.
                try{
                    uint selected=ProfileAccount(settings);
                    var cache=selected!=0&&SteamAccess.SameProfile(selected)?Read(Subscriptions):new Map();bool dirty=false;
                    foreach(var id in success)if(cache.Remove(id))dirty=true;
                    if(dirty)Write(Subscriptions,cache);
                }catch{}
            }
        }
        return response;
    }
    static bool SteamRunning(){
        var clients=Process.GetProcessesByName("steam");
        foreach(var p in clients)p.Dispose();
        return clients.Length!=0;
    }
    List<string> WorkshopRoots()
    {
        var roots=workshops.ToList();
        if(IsGame(game)){
            foreach(var lib in workshopLibraries){
                var path=Path.Combine(lib,"workshop","content",App);
                if(!roots.Contains(path,Names)&&(Directory.Exists(path)||File.Exists(Path.Combine(lib,"workshop","appworkshop_2868840.acf"))))roots.Add(path);
            }
            var common=Directory.GetParent(game);
            if(common!=null&&common.Parent!=null&&Names.Equals(common.Name,"common"))
            {
                string content=Path.Combine(common.Parent.FullName,"workshop","content",App);
                // Before the first download there can be an ACF and no content directory yet.
                if(!roots.Contains(content,Names)&&File.Exists(Path.Combine(common.Parent.FullName,"workshop","appworkshop_2868840.acf")))roots.Add(content);
                else AddFolder(roots,content);
            }
        }
        return roots;
    }
    internal object WorkshopEnvironment()
    {
        var current=mods.ToArray();
        string[] gone;
        lock(detachedLock)gone=detachedItems.ToArray();
        bool cleaned=current.Any(m=>m.source=="steam_workshop"&&gone.Contains(m.workshop)&&!File.Exists(m.manifest));
        var disk=workshopFiles.Snapshot(WorkshopRoots());
        return new {release=InstalledRelease(new List<string>()),running=Running(),steam=SteamRunning(),disk=disk,settling=workshopFiles.Settling,cleaned=cleaned,connected=SteamAccess.Connected};
    }
    internal WorkshopReport SyncWorkshop(string reason,Action<WorkshopReport> signal,CancellationToken cancel)
    {
        if(reason!="background"&&reason!="check"&&reason!="once")throw new InvalidOperationException();
        StartupAudit.RequireOnline();
        if(!IsGame(game))return WorkshopReport.Info("missing");
        if(Running())return WorkshopReport.Info("game");
        string mode=Text(Read(Prefs),"workshopMode");
        if(mode=="")mode="auto";
        bool automatic=reason=="background";
        if(automatic&&mode!="auto"&&mode!="check"&&mode!="direct")return WorkshopReport.Info("off");
        bool request=mode=="auto"||mode=="direct"||reason=="once";
        cancel.ThrowIfCancellationRequested();
        var roots=WorkshopRoots();
        uint local=ProfileAccount(settings);
        if(!SteamRunning())return automatic?CachedWorkshop(roots,local,cancel):WorkshopReport.Info("offline");
        // All legacy settings and new installs start on disk only. A separate, explicit
        // opt-in enables native background checks. After a user-initiated client action
        // we may also follow a live download in that SAME logged-in process.
        if(automatic&&(mode!="direct"||backgroundIssue!="")){
            var cache=CachedWorkshop(roots,local,cancel);
            bool follow=backgroundIssue==""&&SteamAccess.Connected&&
                (cache.items.Any(x=>x.phase!="ok")||WaitingForNewFiles());
            if(!follow)return cache;
        }
        WorkshopReport report;
        try{
            using(IWorkshopClient client=new SteamBridge(game,null)){
                var displayed=mods.Where(m=>m.source=="steam_workshop").Select(m=>m.workshop).Distinct()
                    .Select(s=>{ulong id;return UInt64.TryParse(s,out id)?id:0UL;}).Where(id=>id!=0&&id!=UInt64.MaxValue).ToArray();
                report=workshopBatch.Run(client,request,!automatic,Running,signal,cancel,installed:displayed,justRemoved:RemovalHold());
            }
            backgroundIssue="";
        }catch(OperationCanceledException){throw;}
        catch(Exception e){
            SteamAccess.Clear();
            backgroundIssue=e is InvalidOperationException||e is NotSupportedException?e.Message:"暂时无法读取工坊下载状态。";
            return CachedWorkshop(roots,local,cancel);
        }
        cancel.ThrowIfCancellationRequested();
        if(report.status=="ready"||report.status=="pending"){
            lock(detachedLock){
                detachedItems.Clear();detachedItems.UnionWith(report.detached);
                report.newFiles=report.items.Any(row=>newlySubscribed.Contains(row.id)&&(row.phase=="ok"||row.phase=="updated"));
            }
        }
        report.disk=workshopFiles.Snapshot(roots);
        report.settling=workshopFiles.Settling;
        return report;
    }
    bool WaitingForNewFiles(){
        lock(detachedLock)return newlySubscribed.Count!=0;
    }
    WorkshopReport CachedWorkshop(List<string> roots,uint local,CancellationToken cancel){
        var hold=RemovalHold();
        var report=SteamWorkshopCache.Read(roots,local,new HashSet<ulong>(),cancel);
        report.disk=workshopFiles.Snapshot(roots);
        report.settling=workshopFiles.Settling;
        if(backgroundIssue!="")report.error=backgroundIssue;
        lock(detachedLock){
            // After a confirmed unsubscribe, Steam may temporarily return the old row.
            // A complete per-profile snapshot without it followed by a new subscription
            // is different from a stale row, even if the directory was never removed.
            if(report.profileComplete){
                var active=new HashSet<string>(report.items.Select(row=>row.id),StringComparer.Ordinal);
                foreach(var id in detachedItems.Concat(recentRemovals.Keys))
                    if(!active.Contains(id))absentAfterReceipt.Add(id);
                bool changed=false;
                foreach(string id in absentAfterReceipt.Where(active.Contains).ToArray()){
                    absentAfterReceipt.Remove(id);detachedItems.Remove(id);
                    if(recentRemovals.Remove(id))changed=true;
                    hold.Remove(SteamBridge.Identifier(id));newlySubscribed.Add(id);
                }
                if(changed)SaveReceipts();
            }
            report.detached=detachedItems.Where(id=>mods.Any(m=>m.workshop==id)).ToArray();
            report.items=report.items.Where(row=>!detachedItems.Contains(row.id)&&!hold.Contains(SteamBridge.Identifier(row.id))).ToArray();
            report.count=report.items.Length;
            report.waiting=report.items.Any(row=>row.phase=="queued");
            report.newFiles=report.items.Any(row=>(newlySubscribed.Contains(row.id)||deferredDownloads.Contains(row.id))&&row.phase=="ok");
            if(report.waiting){
                var existing=new HashSet<string>(mods.Select(m=>m.workshop),StringComparer.Ordinal);
                report.partialRefresh=!report.items.Any(r=>r.phase=="queued"&&existing.Contains(r.id))&&
                    report.items.Any(r=>r.phase=="ok"&&!existing.Contains(r.id)&&roots.Any(root=>Directory.Exists(Path.Combine(root,r.id))));
            }
        }
        return report;
    }
    static string IdentityForUpdate(ModItem m){return m.source+"\0"+m.workshop+"\0"+m.id;}
    // Rebase every index together, including selections and undo history in the UI.
    // Missing or ambiguous identities require a full review. Never substitute a local copy.
    internal static int[] ReindexWorkshop(List<ModItem> before,List<ModItem> after,HashSet<string> retired=null){
        var slots=Enumerable.Range(0,after.Count).GroupBy(i=>IdentityForUpdate(after[i]),StringComparer.Ordinal)
          .ToDictionary(group=>group.Key,group=>group.ToList(),StringComparer.Ordinal);
        var used=new HashSet<int>();var result=new List<int>();
        foreach(var m in before){
            List<int> all;
            if(!slots.TryGetValue(IdentityForUpdate(m),out all)){
                // Only acknowledge a confirmed unsubscription after Steam removes the files.
                // A renamed or unparseable update must never silently drop the user's selection.
                if(m.source=="steam_workshop"&&retired!=null&&retired.Contains(m.workshop)&&
                   !after.Any(n=>n.workshop==m.workshop)&&!File.Exists(m.manifest)){
                    result.Add(-1);continue;
                }
                return null;
            }
            var exact=all.Where(i=>Names.Equals(after[i].manifest,m.manifest)).ToArray();
            int chosen=exact.Length==1?exact[0]:all.Count==1?all[0]:-1;
            if(chosen<0||!used.Add(chosen))return null;
            result.Add(chosen);
        }
        return result.ToArray();
    }
    internal object RefreshWorkshop()
    {
        if(!IsGame(game)||Running())return new {status="game"};
        var roots=WorkshopRoots();
        var before=workshopFiles.Snapshot(roots);
        if(workshopFiles.Settling||before==""&&roots.Any(Directory.Exists))return new {status="later"};
        var warnings=new List<string>();
        // New subscriptions can download in parallel. Include completed items without
        // scanning an unfinished sibling, even when its JSON arrived before the payload.
        var snapshot=SteamWorkshopCache.Read(roots,ProfileAccount(settings),RemovalHold(),CancellationToken.None);
        var pending=new HashSet<string>(snapshot.items.Where(r=>r.phase=="queued"||r.phase=="waiting").Select(r=>r.id),StringComparer.Ordinal);
        if(mods.Any(m=>pending.Contains(m.workshop)))return new {status="later"};
        var latest=Scanner.Scan(game,roots,warnings,pending);
        SteamWorkshopCache.AttachCompatibility(roots,latest);
        bool reliable=warnings.Count==0;
        HashSet<string> retired;
        lock(detachedLock)retired=new HashSet<string>(detachedItems);
        SteamWorkshopCache.FindRemoved(roots,mods,latest,retired);
        var map=ReindexWorkshop(mods,latest,retired);
        if(map==null)return new {status="review",disk=before};
        var audit=new ResourceAudit(latest).Run();
        var covers=Workshop.Cached(latest,game);
        var disk=workshopFiles.Snapshot(roots);
        if(Running()||disk!=before||workshopFiles.Settling)return new {status="later"};
        var changes=Changes.Record(game,latest,reliable,warnings);
        // Leave config, revision, studio, drafts, subscriptions and preferences intact.
        mods=latest;workshops=roots;
        lock(detachedLock){
            detachedItems.RemoveWhere(id=>!mods.Any(m=>m.workshop==id));
            newlySubscribed.RemoveWhere(id=>mods.Any(m=>m.workshop==id)||snapshot.items.Any(r=>r.id==id&&r.phase=="ok"));
            deferredDownloads.Clear();deferredDownloads.UnionWith(pending);
        }
        return new{status="ready",release=InstalledRelease(new List<string>()),mods=mods,detached=DetachedForScan(),indexMap=map,workshops=roots,disk=disk,audit=audit,covers=covers,changes=changes,warnings=warnings};
    }
}
