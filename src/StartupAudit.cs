using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;

// Only search exact, localized Steam error captions. No other window text is
// enumerated or retained. No input is sent to a dialog or to another process.
static class StartupAudit{
    internal const string Offline="本地模式已暂停联网和 Steam 操作。需要这些功能时，请关闭本地版并打开标准版。";
    static readonly Stopwatch elapsed=Stopwatch.StartNew();
    static readonly object gate=new object();
    static int registry,native,links,art,web,refused,peak,firstWindows,firstProcesses;
    static SteamNotices visible=new SteamNotices();
    static string owner="";
    static int when=-1,atRegistry,atNative,atLinks,atArt,atWeb,atRefused;
    static bool initial;
    static readonly HashSet<string> remote=new HashSet<string>(StringComparer.Ordinal){
        "covers","published","ownedItem","coverSources","subscriptions","steamItem","publish","uploadReview","launch","gameWindow","closeGame","workshopInfo",
        "workshopCheck","workshopRefresh","workshopDisk","installedReview","managerFolder","managerPreview","managerCheck","managerBind","managerInstall","managerDownload"
    };
#if LOCAL_ONLY
    internal static bool LocalOnly=true;
#else
    internal static bool LocalOnly;
#endif
    internal static void Begin(string[] args){
        if(args.Any(x=>x=="--local-only"))LocalOnly=true;
        Observe(true);
    }
    internal static void RequireOnline(){
        if(LocalOnly)throw new InvalidOperationException(Offline);
    }
    internal static void Check(string action){
        if(remote.Contains(action)||action.StartsWith("manager",StringComparison.Ordinal))RequireOnline();
    }
    internal static void ArtworkRequest(){RequireOnline();Interlocked.Increment(ref art);}
    internal static void RegistryRead(){RequireOnline();ExecutionSafety.BeforeSteam();Interlocked.Increment(ref registry);}
    internal static void NativeCall(){RequireOnline();SteamNotices.Protect();Interlocked.Increment(ref native);}
    internal static void WorkshopWeb(){RequireOnline();Interlocked.Increment(ref web);}
    internal static void BlockedRedirect(){Interlocked.Increment(ref refused);}
    internal static void SteamLink(){RequireOnline();SteamNotices.Protect();Interlocked.Increment(ref links);}
    internal static bool Observe(bool first=false){
        lock(gate){
            visible=SteamNotices.Read();
            peak=Math.Max(peak,visible.Windows);
            if(visible.Windows>0&&when<0){
                when=(int)elapsed.Elapsed.TotalSeconds;initial=first;
                atRegistry=Volatile.Read(ref registry);atNative=Volatile.Read(ref native);
                atLinks=Volatile.Read(ref links);atArt=Volatile.Read(ref art);atWeb=Volatile.Read(ref web);
                atRefused=Volatile.Read(ref refused);
                firstWindows=visible.Windows;firstProcesses=visible.Processes;
                owner=visible.Owners.FirstOrDefault()??"unknown";
            }
            return visible.Windows>0;
        }
    }
    internal static object Snapshot(){
        Observe();
        lock(gate){
            return new{integrity=ExecutionSafety.Current().Report(),localOnly=LocalOnly,seconds=(int)elapsed.Elapsed.TotalSeconds,owner=owner,when=when,
                initial=initial,windows=visible.Windows,processes=visible.Processes,peak=peak,
                owners=visible.Owners.Distinct().ToArray(),refused=Volatile.Read(ref refused),
                registry=Volatile.Read(ref registry),native=Volatile.Read(ref native),
                links=Volatile.Read(ref links),art=Volatile.Read(ref art),web=Volatile.Read(ref web),
                before=new{windows=firstWindows,processes=firstProcesses,refused=atRefused,registry=atRegistry,native=atNative,links=atLinks,art=atArt,web=atWeb}};
        }
    }
}
