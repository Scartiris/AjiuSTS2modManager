using System;
using System.Reflection;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Globalization;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class UpdatePrefs {
    public string ticket="",folder="",mode="notify",lastCheck="",skip="",highest="",highestHash="",failed="";
    public string highestProduct=UpdateFormat.Product;
    public bool disabled;
}

sealed class ManagerUpdate {
    internal readonly string Program,Current,Home;
    internal readonly string ManagedBy;
    internal static string OwnerOf(string program){
        string dir=Path.GetDirectoryName(Path.GetFullPath(program)).TrimEnd('\\');
        if(System.Text.RegularExpressions.Regex.IsMatch(dir,@"(?i)\\workshop\\content\\2868840\\[0-9]{1,20}(?:\\|$)"))return "steam";
        if(System.Text.RegularExpressions.Regex.IsMatch(dir,@"(?i)\\mods\\SpireModDesk(?:\\|$)")||
           File.Exists(Path.Combine(dir,"SpireModDesk.json")))return "author";
        return "";
    }
    readonly string prefsPath,cachePath,readyPath,queuePath,noticePath;
    UpdatePrefs prefs;
    UpdateTicket ticket;
    UpdateRelease found;
    byte[] signed;
    UpdateSource primary;
    readonly List<UpdateSource> foundSources=new List<UpdateSource>();
    string error="",notice="",cachedHash="",currentHash=null,proposedTicket="",proposedFolder="",proposedId="";
    bool cached,scheduled,wasDelta;
    public Action<string,int,int> Progress=delegate{};
    internal ManagerUpdate(string program,string clientHome){
        Program=Path.GetFullPath(program);
        ManagedBy=OwnerOf(Program);
        Current=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        Home=Storage(Program,clientHome);
        prefsPath=Path.Combine(Home,"settings.json");cachePath=Path.Combine(Home,"download.bin");
        readyPath=Path.Combine(Home,"release.json");queuePath=Path.Combine(Home,"on-start.txt");noticePath=Path.Combine(Home,"notice.txt");
        prefs=new UpdatePrefs();
        // Workshop installations and an author's prepared submission must remain immutable.
        if(ManagedBy!=""){prefs.disabled=true;prefs.mode="manual";return;}
        try{
            UpdateFormat.CheckParents(Home);
            if(File.Exists(prefsPath))prefs=UpdateFormat.Json().Deserialize<UpdatePrefs>(UpdateFormat.Utf8.GetString(UpdateFormat.FileData(prefsPath,32768)))??new UpdatePrefs();
            if(!Modes.Contains(prefs.mode))prefs.mode="notify";
            if(!String.IsNullOrEmpty(prefs.ticket)){
                ticket=UpdateFormat.ReadTicket(UpdateFormat.TicketBytes(prefs.ticket));
                prefs.folder="";
            }else if(!String.IsNullOrEmpty(prefs.folder)){
                if(!ValidFolderName(prefs.folder))throw new InvalidDataException("请选择发版文件所在的本地或同步盘目录。");
            }else if(!prefs.disabled){
                string sidecar=Path.Combine(Path.GetDirectoryName(Program),UpdateFormat.TicketName);
                if(File.Exists(sidecar)){
                    var bytes=UpdateFormat.FileData(sidecar,UpdateFormat.MaxTicket);
                    ticket=UpdateFormat.ReadTicket(bytes);
                    prefs.ticket=UpdateFormat.Code(bytes);Save();
                }
#if FULL_DESKTOP
                else{
                    var bytes=Entry.Resource("DefaultChannel.txt");
                    ticket=UpdateFormat.ReadTicket(bytes);
                    prefs.ticket=UpdateFormat.Code(bytes);Save();
                }
#endif
            }
        }catch(Exception e){
            prefs=new UpdatePrefs{disabled=true};ticket=null;
            error=ErrorText(e,"无法载入更新设置，请重新连接更新源。");
        }
        try{
            if(File.Exists(noticePath)){
                string value=UpdateFormat.Utf8.GetString(UpdateFormat.FileData(noticePath,512));
                if(value=="restored"||value=="updated"||value=="failed"||value=="unconfirmed")notice=value;
            }
        }catch{}
        // The on-disk payload is verified again before every handoff, even after an offline restart.
        try{
            if(File.Exists(readyPath)&&File.Exists(cachePath)){
                var data=UpdateFormat.FileData(readyPath,UpdateFormat.MaxFeed);
                var r=UpdateFormat.ReadRelease(data);
                if(UpdateFormat.Newer(r.version,Current)&&Allowed(r)&&Connected){
                    UpdateFormat.CheckNewFile(cachePath,r);
                    signed=data;found=r;cached=true;cachedHash=r.sha256;
                    if(File.Exists(queuePath)){
                        string q=UpdateFormat.Utf8.GetString(UpdateFormat.FileData(queuePath,180));
                        scheduled=q==r.sha256+"|"+CurrentHash();
                        if(!scheduled)ForgetQueue();
                    }
                }else ClearCache();
            }else if(File.Exists(queuePath))ForgetQueue();
        }catch{
            error="已下载的更新未通过复核，请重新下载。";ForgetQueue();
        }
    }
    static readonly string[] Modes={"notify","auto","manual"};
    internal static string Storage(string program,string clientHome){
        var name=UpdateFormat.Hex(UpdateFormat.Utf8.GetBytes(Path.GetFullPath(program).ToUpperInvariant())).Substring(0,24);
        return Path.Combine(clientHome,"ManagerUpdates",name);
    }
    internal static string ErrorText(Exception ex,string fallback){
        if(ex is OperationCanceledException)return "已取消本次更新。";
        if(ex is UnauthorizedAccessException)return "目录不可写，请将管理器放在有写入权限的普通文件夹。";
        if(ex is InvalidDataException||ex.GetType()==typeof(IOException)){
            if(ex.Message.Length<140&&ex.Message.EndsWith("。",StringComparison.Ordinal)&&!ex.Message.Contains("\\")&&!ex.Message.Contains("://"))return ex.Message;
        }
        return fallback;
    }
    static bool ValidFolderName(string s){
        return s!=null&&s.Length<512&&RegexPath(s)&&s.IndexOfAny(Path.GetInvalidPathChars())<0&&Path.GetFullPath(s).Equals(s,StringComparison.OrdinalIgnoreCase);
    }
    static bool RegexPath(string s){return s.Length>3&&Char.IsLetter(s[0])&&s[1]==':'&&s[2]=='\\'&&s.IndexOf(':',2)<0;}
    internal bool Connected{get{return ticket!=null||!String.IsNullOrEmpty(prefs.folder);}}
    internal bool Scheduled{get{return scheduled&&cached&&found!=null&&Connected;}}
    internal string CurrentHash(){
        return currentHash??(currentHash=HashSelf());
    }
    string HashSelf(){return UpdateFormat.Hex(UpdateFormat.FileData(Program,UpdateFormat.MaxApp));}
    void Ensure(){
        UpdateFormat.CheckParents(Home);Directory.CreateDirectory(Home);UpdateFormat.CheckParents(Home);
    }
    void Save(){
        Ensure();UpdateFormat.AtomicFile(prefsPath,UpdateFormat.Utf8.GetBytes(UpdateFormat.Json().Serialize(prefs)));
    }
    void DeleteKnown(string path){
        try{
            UpdateFormat.CheckParents(Home);
            if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0)File.Delete(path);
        }catch{}
    }
    void ForgetQueue(){scheduled=false;DeleteKnown(queuePath);}
    void ClearCache(){ForgetQueue();cached=false;cachedHash="";DeleteKnown(cachePath);DeleteKnown(readyPath);}
    void ClearSearch(){found=null;signed=null;primary=null;foundSources.Clear();wasDelta=false;}
    internal void Acknowledge(){notice="";DeleteKnown(noticePath);}
    bool Allowed(UpdateRelease r){
        return !UpdateFormat.IsVersion(prefs.highest)||UpdateFormat.Newer(r.version,prefs.highest)||
          (r.version==prefs.highest&&(r.sha256==prefs.highestHash||
             (prefs.highestProduct!=r.product&&r.product==UpdateFormat.ClientProduct&&r.version==Current&&r.sha256==CurrentHash())));
    }
    internal bool Available{get{return found!=null&&UpdateFormat.Newer(found.version,Current);}}
    internal bool DeltaAvailable{
        get{return Available&&found.patchSize>0&&found.fromVersion==Current&&found.fromSha256==CurrentHash();}
    }
    internal object Status(){
        bool available=Available;
        return new {current=Current,managedBy=ManagedBy,connected=Connected,mode=prefs.mode,source=ticket==null?prefs.folder:ticket.source,
            mirror=ticket==null?"":ticket.mirror,local=ticket==null&&Connected,used=primary==null?"":primary.Address,
            last=prefs.lastCheck,error=error,notice=notice,available=available,ignored=available&&prefs.skip==found.version,
            version=found==null?"":found.version,notes=found==null?"":found.notes,date=found==null?"":found.date,
            bytes=available?(DeltaAvailable?found.patchSize:found.fullSize):0,full=available?found.fullSize:0,
            delta=available&&DeltaAvailable,downloaded=available&&cached,scheduled=Scheduled,wasDelta=wasDelta,
            key=UpdateFormat.KeyId,paused=available&&prefs.failed==found.version};
    }
    internal object PreviewCode(string value){
        var b=UpdateFormat.TicketBytes(value);var t=UpdateFormat.ReadTicket(b);
        proposedId=Guid.NewGuid().ToString("N");proposedTicket=UpdateFormat.Code(b);proposedFolder="";
        return new {id=proposedId,source=t.source,mirror=t.mirror,local=false};
    }
    internal object PreviewFolder(string value){
        string full=Path.GetFullPath(value).TrimEnd('\\');
        if(!ValidFolderName(full)||!Directory.Exists(full))throw new IOException("请选择发版文件所在的本地或同步盘目录。");
        var bytes=UpdateFormat.FileData(Path.Combine(full,UpdateFormat.Manifest),UpdateFormat.MaxFeed);
        var r=UpdateFormat.ReadRelease(bytes);
        proposedId=Guid.NewGuid().ToString("N");proposedTicket="";proposedFolder=full;
        return new {id=proposedId,source=full,mirror="",local=true,version=r.version};
    }
    internal object Bind(string id){
        if(String.IsNullOrEmpty(id)||id!=proposedId)throw new InvalidOperationException("请重新核对更新源。");
        var t=proposedTicket!=""?UpdateFormat.ReadTicket(UpdateFormat.TicketBytes(proposedTicket)):null;
        var previous=prefs;
        prefs=new UpdatePrefs{folder=proposedFolder,ticket=proposedTicket,mode=previous.mode,highest=previous.highest,highestHash=previous.highestHash,highestProduct=previous.highestProduct,failed=previous.failed};
        try{Save();}catch{prefs=previous;throw;}
        proposedId="";ticket=t;ClearCache();ClearSearch();error="";return Status();
    }
    internal object Disconnect(){
        var previous=prefs;
        prefs=new UpdatePrefs{disabled=true,mode=previous.mode,highest=previous.highest,highestHash=previous.highestHash,highestProduct=previous.highestProduct,failed=previous.failed};
        try{Save();}catch{prefs=previous;throw;}
        proposedId="";ticket=null;ClearCache();ClearSearch();error="";return Status();
    }
    internal object SetMode(string value){
        if(!Modes.Contains(value))throw new InvalidOperationException("请选择有效的更新方式。");
        var old=prefs.mode;prefs.mode=value;try{Save();}catch{prefs.mode=old;throw;}
        if(value!="auto")ForgetQueue();
        return Status();
    }
    internal object Skip(bool hide){
        prefs.skip=hide&&Available?found.version:"";Save();
        if(hide)ForgetQueue();return Status();
    }
    IEnumerable<UpdateSource> Sources(){
        if(ticket!=null){
            yield return new UpdateSource(ticket.source,false);
            if(ticket.mirror!="")yield return new UpdateSource(ticket.mirror,false);
        }else if(!String.IsNullOrEmpty(prefs.folder))yield return new UpdateSource(prefs.folder,true);
    }
    internal object Check(bool background,CancellationToken cancellation){
        if(!Connected||background&&prefs.mode=="manual")return Status();
        try{
            Progress("正在检查管理器更新…",0,0);
            var valid=new List<Tuple<UpdateSource,UpdateRelease,byte[]>>();
            string problem="";
            foreach(var source in Sources()){
                cancellation.ThrowIfCancellationRequested();
                try{
                    byte[] data;
                    var model=source.Read(cancellation,out data);
                    if(!Allowed(model))throw new InvalidDataException("更新源返回了旧版或同版本的不同程序，已停止。");
                    valid.Add(Tuple.Create(source,model,data));
                }catch(OperationCanceledException){throw;}
                catch(Exception e){
                    if(problem=="")problem=ErrorText(e,"更新源暂时无法访问，请稍后再试。");
                }
            }
            cancellation.ThrowIfCancellationRequested();
            if(valid.Count==0)throw new IOException(problem!=""?problem:"更新源暂时无法访问，请稍后再试。");
            var best=valid.OrderByDescending(x=>new Version(x.Item2.version)).First();
            var modelBest=best.Item2;
            if(valid.Any(x=>x.Item2.version==modelBest.version&&x.Item2.sha256!=modelBest.sha256))
                throw new InvalidDataException("两个更新源的同一版本内容不同，已停止。");
            if(modelBest.version==Current&&modelBest.sha256!=CurrentHash())
                throw new InvalidDataException("当前版本号对应不同的构建，已拒绝覆盖。");
            if(UpdateFormat.Newer(Current,modelBest.version))throw new InvalidDataException("本机版本高于更新源，已保留本机版本。");
            if(cached&&cachedHash!=modelBest.sha256)ClearCache();
            foundSources.Clear();
            foundSources.AddRange(valid.Where(x=>x.Item2.version==modelBest.version&&x.Item2.fullSha256==modelBest.fullSha256).Select(x=>x.Item1));
            primary=best.Item1;found=modelBest;signed=best.Item3;
            error="";prefs.lastCheck=DateTime.Now.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
            prefs.highest=found.version;prefs.highestHash=found.sha256;prefs.highestProduct=found.product;
            if(prefs.skip!=found.version)prefs.skip="";
            if(prefs.failed!=found.version)prefs.failed="";
            Save();
            if(Available&&prefs.mode=="auto"&&prefs.skip==""&&prefs.failed==""&&!Scheduled)
                return Prepare(true,cancellation);
        }catch(OperationCanceledException){throw;}
        catch(Exception e){error=ErrorText(e,"更新源暂时无法访问，请稍后再试。");}
        return Status();
    }
    byte[] GetPayload(bool delta,CancellationToken ct){
        var name=delta?found.PatchName:found.FullName;int length=delta?found.patchSize:found.fullSize;
        string why="更新下载中断，原版本已保留。";
        foreach(var src in foundSources){
            ct.ThrowIfCancellationRequested();
            try{
                string label=delta?"正在下载增量包…":"正在下载完整更新包…";
                Progress(label,0,length);
                var payload=src.Get(name,found.version,length,ct,(n,size)=>Progress(label,n,size));
                ct.ThrowIfCancellationRequested();
                Progress("正在验证签名与程序文件…",0,0);
                var bytes=delta?UpdateFormat.Patch(UpdateFormat.FileData(Program,UpdateFormat.MaxApp),payload,found):UpdateFormat.Unpack(payload,found);
                primary=src;wasDelta=delta;return bytes;
            }catch(OperationCanceledException){throw;}
            catch(Exception ex){why=ErrorText(ex,why);}
        }
        throw new InvalidDataException(why);
    }
    internal object Prepare(bool queue,CancellationToken ct){
        if(!Available||!Connected||signed==null)throw new InvalidOperationException("请先检查管理器更新。");
        if(!Allowed(found))throw new InvalidDataException("更新源返回了旧版或同版本的不同程序，已停止。");
        if(!cached){
            if(foundSources.Count==0)throw new InvalidOperationException("请先检查管理器更新。");
            byte[] next=null;
            if(DeltaAvailable){
                try{next=GetPayload(true,ct);}
                catch(InvalidDataException){Progress("增量包不匹配，正在改用完整更新包。",0,0);}
            }
            if(next==null)next=GetPayload(false,ct);
            ct.ThrowIfCancellationRequested();
            Ensure();ForgetQueue();
            if(next.Length!=found.size||UpdateFormat.Hex(next)!=found.sha256)throw new InvalidDataException("新版程序校验失败，原版本已保留。");
            UpdateFormat.AtomicFile(cachePath,next);
            try{
                UpdateFormat.CheckNewFile(cachePath,found);
                UpdateFormat.AtomicFile(readyPath,signed);
                cached=true;cachedHash=found.sha256;
            }catch{ClearCache();throw;}
        }
        ct.ThrowIfCancellationRequested();
        if(queue){
            if(!Ready())throw new InvalidOperationException("已下载的更新未通过复核，请重新下载。");
            UpdateFormat.AtomicFile(queuePath,UpdateFormat.Utf8.GetBytes(found.sha256+"|"+CurrentHash()));
            scheduled=true;
            // This branch is reachable after a failed attempt only on explicit user request.
            prefs.failed="";
        }
        prefs.skip="";error="";Save();return Status();
    }
    internal object CancelQueue(){ForgetQueue();if(prefs.mode=="auto"){prefs.mode="notify";Save();}return Status();}
    internal bool Ready(){
        if(!Available||!Connected||!cached||!Allowed(found))return false;
        var r=UpdateFormat.ReadRelease(UpdateFormat.FileData(readyPath,UpdateFormat.MaxFeed));
        if(r.sha256!=found.sha256||r.version!=found.version||HashSelf()!=CurrentHash())return false;
        UpdateFormat.CheckNewFile(cachePath,r);return true;
    }
    internal void Install(){
        if(ManagedBy!="")throw new InvalidOperationException("请在独立目录运行管理器后再更新。");
        if(!Ready())throw new InvalidDataException("已下载的更新未通过复核，请重新下载。");
        // Disarm before handoff. A failed new launch must never trigger a retry loop.
        ForgetQueue();prefs.failed=found.version;Save();
        UpdateSwap.Start(Program,CurrentHash(),readyPath,cachePath,found);
    }
    internal void Fail(string reason){error=reason;ForgetQueue();}
    internal bool ShouldAutoStart(){return Scheduled&&prefs.failed!=found.version&&prefs.skip!=found.version;}
    internal object SyncAction(string op,Map a,CancellationToken ct){
        if(ManagedBy!=""&&op!="managerStatus")throw new InvalidOperationException("请在独立目录运行管理器后再更新。");
        string value=a!=null&&a.ContainsKey("value")?a["value"] as string:"";
        switch(op){
          case "managerStatus":return Status();
          case "managerPreview":return PreviewCode(value);
          case "managerBind":return Bind(value);
          case "managerRemove":return Disconnect();
          case "managerMode":return SetMode(value);
          case "managerSkip":return Skip(value=="yes");
          case "managerCheck":return Check(value=="auto",ct);
          case "managerDownload":return Prepare(value=="later",ct);
          case "managerUnschedule":return CancelQueue();
          case "managerNoted":Acknowledge();return true;
          default:throw new InvalidDataException("不支持的管理器更新操作。");
        }
    }
}
