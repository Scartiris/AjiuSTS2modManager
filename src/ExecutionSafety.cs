using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;

// Mandatory integrity is not the same thing as an Internet Zone.Identifier,
// an elevation flag, an Authenticode signature, or a folder named Downloads.
// Read the running token and the two applicable object labels separately.
internal sealed class ExecutionSafety {
    internal const int Unknown=-1,DefaultLabel=-2,Medium=0x2000;
    internal const string Move="检测到低完整性。已停止调用 Steam，请退出管理器，把原 ZIP 解压到普通文件夹后再打开。";
    internal const string Unclear="无法核实管理器的运行权限，已暂停调用 Steam。请从普通文件夹重新打开。";
    internal const string LowClient="检测到 Steam 以低完整性运行。已暂停连接，请正常退出 Steam，再从原安装位置打开。";
    internal readonly int ProcessLevel,FileLevel,DirectoryLevel;
    internal readonly string Location;
    internal readonly bool InDownloads,InTemp;
    internal bool Blocked{get{return IsLow(ProcessLevel)||IsLow(FileLevel)||IsLow(DirectoryLevel);}}
    internal bool Caution{get{return InDownloads||InTemp||ProcessLevel==Unknown;}}
    internal static bool IsLow(int level){return level>=0 && level<Medium;}
    internal static string Code(int level){
        if(level==DefaultLabel)return "default";
        if(level<0)return "unknown";
        if(level==0)return "untrusted";
        if(level<Medium)return "low";
        if(level<0x3000)return "medium";
        if(level<0x4000)return "high";
        return "system";
    }
    internal ExecutionSafety(string path,int process,int file,int directory,bool download,bool temp){
        Location=path;ProcessLevel=process;FileLevel=file;DirectoryLevel=directory;InDownloads=download;InTemp=temp;
    }
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool GetTokenInformation(IntPtr token,int info,IntPtr data,int length,out int used);
    [DllImport("advapi32.dll",EntryPoint="GetNamedSecurityInfoW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint GetNamedSecurityInfo(string path,int type,uint info,IntPtr owner,IntPtr group,IntPtr dacl,out IntPtr sacl,out IntPtr descriptor);
    [DllImport("advapi32.dll")]static extern bool GetAce(IntPtr acl,int index,out IntPtr ace);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr address);
    [DllImport("shell32.dll")]static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
    // SID S-1-16-<rid>, exactly one subauthority, identifier authority 16.
    static int LabelSid(IntPtr sid){
        if(sid==IntPtr.Zero||Marshal.ReadByte(sid)!=1||Marshal.ReadByte(sid,1)!=1)return Unknown;
        for(int n=2;n<7;n++)if(Marshal.ReadByte(sid,n)!=0)return Unknown;
        if(Marshal.ReadByte(sid,7)!=16)return Unknown;
        int value=Marshal.ReadInt32(sid,8);
        return value<0?Unknown:value;
    }
    internal static int TokenLevel(IntPtr token){
        if(token==IntPtr.Zero)return Unknown;
        IntPtr data=IntPtr.Zero;
        try{
            // TOKEN_MANDATORY_LABEL plus SECURITY_MAX_SID_SIZE.
            data=Marshal.AllocHGlobal(256);
            int n;
            if(!GetTokenInformation(token,25,data,256,out n)||n<12+IntPtr.Size||n>256)return Unknown;
            var sid=Marshal.ReadIntPtr(data);
            long offset=sid.ToInt64()-data.ToInt64();
            return offset>=IntPtr.Size&&offset<=n-12?LabelSid(sid):Unknown;
        }catch{return Unknown;}
        finally{if(data!=IntPtr.Zero)Marshal.FreeHGlobal(data);}
    }
    internal static int TokenLevel(){
        try{using(var me=WindowsIdentity.GetCurrent(TokenAccessLevels.Query))return TokenLevel(me.Token);}
        catch{return Unknown;}
    }
    internal static int LabelAcl(IntPtr acl){
        if(acl==IntPtr.Zero)return DefaultLabel;
        int count=(ushort)Marshal.ReadInt16(acl,4);
        for(int i=0;i<count;i++){
            IntPtr ace;
            if(!GetAce(acl,i,out ace)||ace==IntPtr.Zero)return Unknown;
            // SYSTEM_MANDATORY_LABEL_ACE_TYPE. An inherit-only entry does
            // not apply to the object on which it is found.
            if(Marshal.ReadByte(ace)!=0x11||(Marshal.ReadByte(ace,1)&8)!=0)continue;
            if((ushort)Marshal.ReadInt16(ace,2)<20)return Unknown;
            return LabelSid(IntPtr.Add(ace,8));
        }
        return DefaultLabel;
    }
    static bool DrivePath(string path){
        return !String.IsNullOrEmpty(path)&&path.Length>=3&&Char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\';
    }
    internal static int FileLabel(string path){
        IntPtr sd=IntPtr.Zero;
        try{
            // Request only LABEL_SECURITY_INFORMATION. No SACL audit access,
            // no permission changes, no attempt to create a test file.
            if(!DrivePath(path))return Unknown;
            if(new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Network)return Unknown;
            IntPtr acl;
            uint result=GetNamedSecurityInfo(path,1,0x10,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,out acl,out sd);
            return result==0?LabelAcl(acl):Unknown;
        }catch{return Unknown;}
        finally{if(sd!=IntPtr.Zero)LocalFree(sd);}
    }
    static string Downloads(){
        IntPtr path=IntPtr.Zero;
        try{
            Guid folder=new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if(SHGetKnownFolderPath(ref folder,0x4000,IntPtr.Zero,out path)==0&&path!=IntPtr.Zero)return Marshal.PtrToStringUni(path);
        }catch{}
        finally{if(path!=IntPtr.Zero)Marshal.FreeCoTaskMem(path);}
        try{
            string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify);
            return String.IsNullOrEmpty(profile)?"":Path.Combine(profile,"Downloads");
        }catch{return "";}
    }
    internal static bool Under(string file,string root){
        if(String.IsNullOrWhiteSpace(root)||String.IsNullOrWhiteSpace(file))return false;
        try{
            string parent=Path.GetFullPath(root).TrimEnd('\\','/')+"\\";
            return parent.Length>3&&Path.GetFullPath(file).StartsWith(parent,StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    internal static ExecutionSafety Inspect(string path,int level){
        string parent="",temp="";
        try{parent=Path.GetDirectoryName(path);}catch{}
        try{temp=Path.GetTempPath();}catch{}
        return new ExecutionSafety(path,level,FileLabel(path),FileLabel(parent),Under(path,Downloads()),Under(path,temp));
    }
    internal static string ProgramPath {
        get {
#if FULL_DESKTOP
            return Environment.ProcessPath??throw new IOException("无法定位管理器程序。");
#else
            return Assembly.GetExecutingAssembly().Location;
#endif
        }
    }
    internal static ExecutionSafety Current(){
        string path="";
        try{path=ProgramPath;}catch{}
        return Inspect(path,TokenLevel());
    }
    internal void Check(){
        if(Blocked)throw new InvalidOperationException(Move);
        if(ProcessLevel==Unknown)throw new InvalidOperationException(Unclear);
    }
    internal static void BeforeSteam(){Current().Check();}
    internal object Report(){
        return new {process=Code(ProcessLevel),file=Code(FileLevel),directory=Code(DirectoryLevel),
            location=InDownloads?"downloads":InTemp?"temp":"normal",blocked=Blocked};
    }
}
