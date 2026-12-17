using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

// Looking at a local Steam record never loads Steamworks, starts steam.exe or writes
// to the registry. Process and account identifiers stay inside this process.
static class SteamAccess
{
    const string SteamPath=@"Software\Valve\Steam";
    const string ProcessPath=SteamPath+@"\ActiveProcess";
    const string NotReady="请先打开 Steam 并登录。客户端就绪后再检查，仍可管理本地 MOD。";
    const string Unverified="检测到 Steam 正在运行，但无法核实当前登录会话。请等 Steam 完成登录。若客户端提示注册表不可写，请先在 Steam 中处理。";
    const string Changed="Steam 登录账号已变化，连接已停止。请核对当前账号后重试。";
    const string Rights="Steam 的用户注册表权限受限。已暂停连接，请单独打开 Steam 检查提示。管理器不会更改注册表。";
    const string Session="管理器与 Steam 的运行权限不一致。请用同一个 Windows 账号正常启动两个程序。";
    static readonly object gate=new object();
    static int connectedPid;
    static uint connectedUser;
    static long connectedAt;
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern IntPtr OpenProcess(uint access,bool inherit,int process);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool GetTokenInformation(IntPtr token,int kind,out int info,int size,out int needed);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    static bool SameContext(int pid){
        IntPtr process=OpenProcess(0x1000,false,pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if(process==IntPtr.Zero)return false;
        try{
            IntPtr token;
            if(!OpenProcessToken(process,8,out token))return false; // TOKEN_QUERY
            try{
                if(ExecutionSafety.IsLow(ExecutionSafety.TokenLevel(token)))throw new InvalidOperationException(ExecutionSafety.LowClient);
                using(var steam=new WindowsIdentity(token))
                using(var local=WindowsIdentity.GetCurrent()){
                    int a,b,n;
                    return local.User!=null && local.User.Equals(steam.User) &&
                       GetTokenInformation(token,20,out a,4,out n) &&
                       GetTokenInformation(local.Token,20,out b,4,out n) && a==b;
                }
            }finally{CloseHandle(token);}
        }finally{CloseHandle(process);}
    }
    static uint Number(RegistryKey key,string value){
        object raw=key.GetValue(value,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        if(raw is int)return unchecked((uint)(int)raw);
        if(raw is long&&(long)raw>0&&(long)raw<=UInt32.MaxValue)return (uint)(long)raw;
        uint n;
        return UInt32.TryParse((raw as string??"").Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out n)?n:0;
    }
    // A visible process alone is not proof of login or a safe account to use.
    // Consult it only to explain an absent or stale client record.
    static string NoSession(){
        try{
            var clients=Process.GetProcessesByName("steam");
            try{
                if(clients.Length==0)return NotReady;
                using(var self=Process.GetCurrentProcess())
                    foreach(var p in clients)if(p.SessionId==self.SessionId)return Unverified;
                return Session;
            }finally{foreach(var p in clients)p.Dispose();}
        }catch{return Unverified;}
    }
    static string Identify(out int pid,out uint account,out long started){
        StartupAudit.RegistryRead();
        pid=0;account=0;started=0;
        try{
            using(var active=Registry.CurrentUser.OpenSubKey(ProcessPath,false)){
                if(active==null)return NoSession();
                pid=unchecked((int)Number(active,"pid"));
                account=Number(active,"ActiveUser");
            }
        }catch{return Rights;}
        if(pid<=0||account==0)return NoSession();
        try{
            using(var p=Process.GetProcessById(pid))
            using(var self=Process.GetCurrentProcess()){
                if(!String.Equals(p.ProcessName,"steam",StringComparison.OrdinalIgnoreCase))return NoSession();
                if(p.SessionId!=self.SessionId)return Session;
                started=p.StartTime.ToUniversalTime().Ticks;
            }
            return "";
        }catch(ArgumentException){return NoSession();}
        catch{return Session;}
    }
    // RegOpenKeyEx verifies requested access only. Never create a key, change an ACL,
    // set a value, or repair or restart the client on another application's behalf.
    static bool Allows(string name,RegistryRights rights,bool optional){
        StartupAudit.RegistryRead();
        try{
            if(optional)using(var existing=Registry.CurrentUser.OpenSubKey(name,false)){
                if(existing==null)return true;
            }
            using(var key=Registry.CurrentUser.OpenSubKey(name,RegistryKeyPermissionCheck.Default,rights))
                return key!=null;
        }catch{return false;}
    }
    internal static object Diagnose(){
        StartupAudit.RequireOnline();
        int pid;uint user;long start;
        string info=Identify(out pid,out user,out start);
        bool same=false;
        if(info=="")try{same=SameContext(pid);}catch{}
        var parent=RegistryRights.SetValue|RegistryRights.CreateSubKey;
        var paths=new[]{SteamPath,ProcessPath,SteamPath+@"\Apps",SteamPath+@"\Apps\2868840"};
        var status=new string[paths.Length];
        for(int i=0;i<paths.Length;i++){
            try{
                StartupAudit.RegistryRead();
                using(var k=Registry.CurrentUser.OpenSubKey(paths[i],false)){
                    if(k==null){status[i]="absent";continue;}
                }
                status[i]=Allows(paths[i],i==0||i==2?parent:RegistryRights.SetValue,false)?"ok":"denied";
            }catch{status[i]="denied";}
        }
        string state=info==""?"identified":info==NotReady?"offline":info==Rights?"denied":info==Session?"different":"unverified";
        return new {access=status,context=info==""?(same?"ok":"different"):info==Session?"different":"unknown",session=state};
    }
    internal static bool Connected{
        get{
            lock(gate){if(connectedPid==0)return false;}
            int pid;uint user;long start;
            if(Identify(out pid,out user,out start)!="")return false;
            lock(gate)return connectedPid==pid&&connectedUser==user&&connectedAt==start;
        }
    }
    internal static bool SameProfile(uint selected){
        lock(gate)return connectedUser!=0&&selected==connectedUser;
    }
    internal static void Clear(){
        lock(gate){connectedPid=0;connectedUser=0;connectedAt=0;}
    }
    internal static void Confirm(ulong steamId){
        int pid;uint user;long start;
        string issue=Identify(out pid,out user,out start);
        if(issue!=""||user!=unchecked((uint)steamId)){
            Clear();throw new InvalidOperationException(issue!=""?issue:Changed);
        }
        lock(gate){connectedPid=pid;connectedUser=user;connectedAt=start;}
    }
    internal static void CheckRunningLevel(){
        Process[] all;
        try{all=Process.GetProcessesByName("steam");}catch{return;}
        try{
            using(var me=Process.GetCurrentProcess())foreach(var p in all){
                try{
                    if(me.SessionId!=p.SessionId)continue;
                    if(!SameContext(p.Id))throw new InvalidOperationException(Session);
                }catch(InvalidOperationException e){
                    if(e.Message==Session||e.Message==ExecutionSafety.LowClient)throw;
                }catch{}
            }
        }finally{foreach(var p in all)p.Dispose();}
    }
    internal static void RequireClient(){
        SteamNotices.Protect();
        int pid;uint user;long start;
        string error=Identify(out pid,out user,out start);
        if(error==""){
            try{if(!SameContext(pid))error=Session;}catch(InvalidOperationException ex){error=ex.Message==ExecutionSafety.LowClient?ExecutionSafety.LowClient:Session;}catch{error=Session;}
        }
        if(error==""){
            var parent=RegistryRights.SetValue|RegistryRights.CreateSubKey;
            if(!Allows(SteamPath,parent,false) ||
               !Allows(ProcessPath,RegistryRights.SetValue,false) ||
               !Allows(SteamPath+@"\Apps",parent,true) ||
               !Allows(SteamPath+@"\Apps\2868840",RegistryRights.SetValue,true))error=Rights;
        }
        if(error!=""){Clear();throw new InvalidOperationException(error);}
    }
}
