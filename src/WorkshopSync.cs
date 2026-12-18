using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

// Only this game's active Steam subscriptions are eligible. An ID from a UI row,
// a local manifest or a shared playset is never used to start an automatic download.
interface IWorkshopClient:IDisposable
{
    bool Online();
    ulong[] Subscribed();
    uint Status(ulong item);
    bool Queue(ulong item);
    bool Bytes(ulong item,out ulong done,out ulong total);
    void Receive(Action<ulong,int> result);
}

sealed partial class SteamBridge:IWorkshopClient
{
    [UnmanagedFunctionPointer(C)]delegate uint SubCount(IntPtr self,byte disabled);
    [UnmanagedFunctionPointer(C)]delegate uint SubList(IntPtr self,[Out]ulong[] files,uint length,byte disabled);
    [UnmanagedFunctionPointer(C)]delegate byte ByteStatus(IntPtr self,ulong item,out ulong done,out ulong total);
    [UnmanagedFunctionPointer(C)]delegate byte UserLoggedIn(IntPtr self);
    [UnmanagedFunctionPointer(C)]delegate int ClientPipe();
    [UnmanagedFunctionPointer(C)]delegate void Frame(int pipe);
    [UnmanagedFunctionPointer(C)]delegate byte MessageNext(int pipe,ref SteamMessage result);
    [StructLayout(LayoutKind.Sequential)]struct SteamMessage
    {
        internal int user,kind;
        internal IntPtr data;
        internal int length;
    }

    int watchPipe;
    Frame runFrame,releaseMessage;
    MessageNext nextMessage;
    State checkState;
    BoolOpt enqueue;
    ByteStatus byteStatus;

    bool IWorkshopClient.Online()
    {
        IntPtr self=Func<Interface>("SteamUser_v023")();
        return self!=IntPtr.Zero&&Func<UserLoggedIn>("ISteamUser_BLoggedOn")(self)!=0;
    }
    ulong[] IWorkshopClient.Subscribed()
    {
        // Disabled subscriptions stay untouched. The trailing flag is also safe for
        // older Windows x64 versions where the method took no optional argument.
        uint total=Api<SubCount>("GetNumSubscribedItems")(ugc,0);
        if(total>30000)throw new InvalidDataException("Steam 返回的订阅数量异常。");
        checkState=Api<State>("GetItemState");
        if(total==0)return new ulong[0];
        var ids=new ulong[total];
        uint taken=Api<SubList>("GetSubscribedItems")(ugc,ids,total,0);
        if(taken>total)throw new InvalidDataException("Steam 返回的订阅数量异常。");
        byteStatus=Api<ByteStatus>("GetItemDownloadInfo");
        return ids.Take((int)taken).Where(v=>v!=0&&v!=Invalid).Distinct().ToArray();
    }
    uint IWorkshopClient.Status(ulong item){return checkState(ugc,item);}
    bool IWorkshopClient.Bytes(ulong item,out ulong done,out ulong total){return byteStatus(ugc,item,out done,out total)!=0;}
    void StartDispatch()
    {
        if(watchPipe!=0)return;
        var begin=Func<VoidCall>("ManualDispatch_Init");
        runFrame=Func<Frame>("ManualDispatch_RunFrame");
        nextMessage=Func<MessageNext>("ManualDispatch_GetNextCallback");
        releaseMessage=Func<Frame>("ManualDispatch_FreeLastCallback");
        int p=Func<ClientPipe>("GetHSteamPipe")();
        if(p==0)throw new InvalidOperationException("无法连接 Steam 下载队列。");
        begin();watchPipe=p;
    }
    bool IWorkshopClient.Queue(ulong item)
    {
        StartDispatch();
        if(enqueue==null)enqueue=Api<BoolOpt>("DownloadItem");
        // Normal priority keeps any other Steam downloads running.
        return enqueue(ugc,item,0)!=0;
    }
    void IWorkshopClient.Receive(Action<ulong,int> result)
    {
        StartDispatch();
        runFrame(watchPipe);
        var msg=new SteamMessage();
        for(int n=0;n<4096&&nextMessage(watchPipe,ref msg)!=0;n++)
        {
            try{
                // DownloadItemResult_t, Windows x64. Other games share the same callback.
                if(msg.kind==3406&&msg.length>=20&&msg.data!=IntPtr.Zero&&(uint)Marshal.ReadInt32(msg.data,0)==App)
                    result(unchecked((ulong)Marshal.ReadInt64(msg.data,8)),Marshal.ReadInt32(msg.data,16));
            }finally{releaseMessage(watchPipe);}
        }
    }
}

sealed class WorkshopRow
{
    public string id="",phase="";
    public long done,total;
    public int result;
    public uint flags;
    internal bool pending,requested;
    internal int settled;
    internal WorkshopRow View(){return (WorkshopRow)MemberwiseClone();}
}
sealed class WorkshopReport
{
    public string status="",checkedAt="",disk="",error="";
    public string[] detached=new string[0];
    public int count;
    public bool waiting,changed,newFiles,cached,settling,partialRefresh;
    internal bool profileComplete;
    public WorkshopRow[] items=new WorkshopRow[0];
    internal static WorkshopReport Info(string value){
        return new WorkshopReport{status=value,checkedAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)};
    }
}

// Steam's official item flags, plus DownloadItemResult_t for our own queued work.
// No subscription changes, game folder writes or launches are available here.
sealed class WorkshopBatch
{
    const uint Sub=1,Installed=4,Needs=8,Downloading=16,Queued=32,Disabled=64;
    readonly Dictionary<ulong,DateTime> retryHere=new Dictionary<ulong,DateTime>();
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    internal static bool Active(uint f){return (f&(Sub|Disabled))==Sub;}
    internal static bool Eligible(uint f){return Active(f)&&(f&(Needs|Downloading|Queued))==Needs;}
    static void Measure(IWorkshopClient c,ulong id,WorkshopRow row){
        ulong done,total;
        if(c.Bytes(id,out done,out total)&&total>0&&total<=Int64.MaxValue&&done<=total){
            row.done=(long)done;row.total=(long)total;
        }
    }
    internal WorkshopReport Run(IWorkshopClient c,bool download,bool retry,Func<bool> running,
        Action<WorkshopReport> progress,CancellationToken stop,int tick=850,int maxSeconds=180,
        ulong[] installed=null,HashSet<ulong> justRemoved=null)
    {
        stop.ThrowIfCancellationRequested();
        if(running())return WorkshopReport.Info("game");
        if(!c.Online())return WorkshopReport.Info("offline");
        var ids=c.Subscribed().Where(v=>v!=0&&v!=UInt64.MaxValue&&(justRemoved==null||!justRemoved.Contains(v))).Distinct().ToArray();
        if(ids.Length>30000)throw new InvalidDataException("Steam 返回的订阅数量异常。");
        var rows=new Dictionary<ulong,WorkshopRow>();
        var pending=new HashSet<ulong>();
        var now=DateTime.UtcNow;
        foreach(var id in retryHere.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray())retryHere.Remove(id);
        foreach(ulong id in ids)
        {
            stop.ThrowIfCancellationRequested();
            uint f=c.Status(id);
            if(!Active(f))continue;
            var r=new WorkshopRow{id=id.ToString(Inv),flags=f};
            rows.Add(id,r);
            if((f&(Downloading|Queued))!=0){
                r.phase=(f&Downloading)!=0?"downloading":"queued";
                pending.Add(id);Measure(c,id,r);
            }else if((f&Needs)!=0){
                r.phase="available";
                if(download&&(retry||!retryHere.ContainsKey(id))){
                    stop.ThrowIfCancellationRequested();
                    if(running())return WorkshopReport.Info("game");
                    if(!c.Online())return WorkshopReport.Info("offline");
                    // Re-read immediately before asking the client, even if it was in the initial list.
                    r.flags=c.Status(id);
                    if(!Active(r.flags)){rows.Remove(id);continue;}
                    if(Eligible(r.flags)){
                        retryHere[id]=DateTime.UtcNow.AddMinutes(3);
                        stop.ThrowIfCancellationRequested();
                        if(c.Queue(id)){
                            r.phase="queued";r.pending=true;r.requested=true;pending.Add(id);
                        }else r.phase="failed";
                    }else if((r.flags&(Downloading|Queued))!=0){
                        r.phase=(r.flags&Downloading)!=0?"downloading":"queued";pending.Add(id);
                    }else r.phase=(r.flags&Installed)!=0?"ok":"waiting";
                }else if(download&&retryHere.ContainsKey(id))r.phase="retry";
            }else{
                r.phase=(f&Installed)!=0?"ok":"waiting";
                if(r.phase=="ok")retryHere.Remove(id);
            }
        }
        var detached=new List<string>();
        foreach(var id in (installed??new ulong[0]).Except(rows.Keys)){
            stop.ThrowIfCancellationRequested();
            uint flags=c.Status(id);
            if((flags&(Sub|Disabled))==0||justRemoved!=null&&justRemoved.Contains(id))detached.Add(id.ToString(Inv));
        }
        Func<string,WorkshopReport> snapshot=state=>{
            var report=WorkshopReport.Info(state);
            report.items=rows.Values.Select(r=>r.View()).ToArray();
            report.detached=detached.ToArray();
            report.count=report.items.Length;
            report.waiting=pending.Count>0;
            report.changed=report.items.Any(r=>r.phase=="updated");
            return report;
        };
        if(pending.Count==0)return snapshot("ready");
        progress(snapshot("watch"));
        var timer=Stopwatch.StartNew();
        string last="";
        while(pending.Count>0){
            if(stop.WaitHandle.WaitOne(tick))stop.ThrowIfCancellationRequested();
            if(running())return snapshot("game");
            if(!c.Online())return snapshot("offline");
            c.Receive((id,result)=>{
                if(pending.Contains(id)){
                    var row=rows[id];row.pending=false;row.result=result;
                    if(result!=1){
                        row.phase="failed";pending.Remove(id);
                        retryHere[id]=DateTime.UtcNow.AddMinutes(3);
                    }
                }
            });
            foreach(ulong id in pending.ToArray()){
                var r=rows[id];
                uint f=c.Status(id);r.flags=f;
                if(!Active(f)){pending.Remove(id);rows.Remove(id);retryHere.Remove(id);continue;}
                if((f&(Downloading|Queued))!=0){
                    r.phase=(f&Downloading)!=0?"downloading":"queued";r.settled=0;
                    Measure(c,id,r);continue;
                }
                if((f&(Installed|Needs))==Installed&&!r.pending){
                    // An unrelated queue can finish between connections. Require two stable frames
                    // if we did not receive the completion callback in this session.
                    if(r.result==1||++r.settled>=2){
                        r.phase="updated";r.done=r.total;pending.Remove(id);retryHere.Remove(id);
                    }else r.phase="finishing";
                }else{
                    r.phase="finishing";
                    if(++r.settled>=12){
                        r.phase="retry";pending.Remove(id);retryHere[id]=DateTime.UtcNow.AddMinutes(3);
                    }
                }
            }
            if(pending.Count==0)break;
            string marker=String.Join("|",rows.Values.Where(r=>r.phase!="ok").Select(r=>r.id+"/"+r.phase+"/"+r.done+"/"+r.total));
            if(last!=marker){progress(snapshot("watch"));last=marker;}
            // Do not keep a Steam session open indefinitely when downloads are paused.
            if(timer.Elapsed.TotalSeconds>=maxSeconds)return snapshot("pending");
        }
        return snapshot("ready");
    }
}
