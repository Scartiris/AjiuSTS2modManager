using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

// Look only for exact Steam error captions. Never read message bodies or click buttons.
internal sealed class SteamNotices {
    static readonly string[] titles={"Steam 错误","Steam 错誤","Steam 錯誤","Steam Error","Steam - Error","Steam エラー","Steam エラーが発生しました","Steam - 错误","Steam错误"};
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)]static extern uint AssocQueryString(uint flags,uint kind,string scheme,string verb,StringBuilder output,ref uint len);
    internal const string Pending="Steam 正在显示错误窗口。已暂停新的客户端请求，请先处理 Steam 的错误提示。";
    internal readonly Dictionary<uint,int> Counts=new Dictionary<uint,int>();
    internal readonly List<string> Owners=new List<string>();
    internal int Windows{get{return Counts.Values.Sum();}}
    internal int Processes{get{return Counts.Count;}}
    internal bool SteamError{get{return Owners.Any(IsSteam);}}
    internal static bool IsSteam(string label){
        return label=="steam.exe"||label=="steamwebhelper.exe"||label=="steamservice.exe"||label=="gameoverlayui.exe";
    }
    static string Category(string name){
        switch((name??"").ToLowerInvariant()){
            case "steam":case "steamwebhelper":case "steamservice":case "gameoverlayui":
            case "msedgewebview2":case "chrome":case "msedge":case "firefox":case "brave":case "opera":case "vivaldi":
            case "qqbrowser":case "360chrome":case "360chromex":case "360se":case "explorer":
            case "watt toolkit":case "watttoolkit":case "steam++":case "steamtools":return name.ToLowerInvariant()+".exe";
            case "阿九的尖塔mod管理器":case "spiremoddesk":case "spiremoddesk-local":return "阿九管理器";
            case "wyccc's mod manager":return "Wyccc";
            default:return "other";
        }
    }
    internal static string Handler(string scheme){
        if(scheme!="https"&&scheme!="steam")return "unknown";
        try{
            var buf=new StringBuilder(32768);uint n=32768;
            if(AssocQueryString(0x1000,2,scheme,"open",buf,ref n)!=0){
                buf.Clear();n=32768;
                if(AssocQueryString(0x1000,2,scheme,null,buf,ref n)!=0)return "unknown";
            }
            return Category(Path.GetFileNameWithoutExtension(buf.ToString().Trim('"')));
        }catch{return "unknown";}
    }
    internal static string Classify(uint pid){
        try{
            using(var me=Process.GetCurrentProcess())if(me.Id==pid)return "self";
            using(var proc=Process.GetProcessById((int)pid))return Category(proc.ProcessName);
        }catch{return "unknown";}
    }
    internal static SteamNotices Read(){
        var live=new SteamNotices();
        var seen=new HashSet<IntPtr>();
        try{
            foreach(string title in titles){
                var h=IntPtr.Zero;
                for(int i=0;i<128;i++){
                    h=FindWindowEx(IntPtr.Zero,h,null,title);
                    if(h==IntPtr.Zero)break;
                    if(!IsWindowVisible(h)||!seen.Add(h))continue;
                    uint id;GetWindowThreadProcessId(h,out id);if(id==0)continue;
                    int count;
                    if(!live.Counts.TryGetValue(id,out count))live.Owners.Add(Classify(id));
                    live.Counts[id]=count+1;
                }
            }
        }catch{}
        return live;
    }
    internal static void Protect(){
        ExecutionSafety.BeforeSteam();
        if(Read().SteamError)throw new InvalidOperationException(Pending);
    }
}
