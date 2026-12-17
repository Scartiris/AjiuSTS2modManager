using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Text.RegularExpressions;
using System.Globalization;

// One-shot helper runs the installed image from a fresh sibling staging directory.
// No service, scheduled task, login entry, shell command or elevated process is installed.
static class UpdateSwap {
    const string Host="SpireModDesk.Update.exe",TempImage="verified.bin",Index="release.json",Prior="previous.bin",Failed="failed.bin";
    const string Hint="manager-update-cleanup.txt",Prefix="Update-";
    internal static string HealthId="";
    internal static bool HealthSent;
    static string Signal(string kind,string id){return @"Local\SpireModDesk."+kind+"."+id;}
    static bool IsNonce(string value){return value!=null&&Regex.IsMatch(value,@"\A[0-9a-f]{32}\z");}
    static string StageRoot(string program){return Path.Combine(Path.GetDirectoryName(program),".SpireModDesk");}
    static string Stage(string program,string id){return Path.Combine(StageRoot(program),Prefix+id);}
    static string CurrentPath(){return Path.GetFullPath(Assembly.GetExecutingAssembly().Location);}
    static Process Run(string path,string args){
        return Process.Start(new ProcessStartInfo{FileName=path,Arguments=args,WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false,CreateNoWindow=true});
    }
    static void Clean(string program,string nonce){
        if(!IsNonce(nonce))return;
        string dir=Stage(program,nonce);
        UpdateFormat.CheckParents(dir);
        if(!Directory.Exists(dir))return;
        foreach(string name in new[]{Index,TempImage,Prior,Failed,Host}){
            string path=Path.Combine(dir,name);
            if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0)File.Delete(path);
        }
        Directory.Delete(dir,false);
    }
    internal static void CleanupPrevious(){
        try{
            string program=CurrentPath(),storage=ManagerUpdate.Storage(program,Entry.Home);
            string path=Path.Combine(storage,Hint);
            if(!File.Exists(path))return;
            string nonce=UpdateFormat.Utf8.GetString(UpdateFormat.FileData(path,100));
            if(!IsNonce(nonce))return;
            if(nonce==HealthId&&!HealthSent)return;
            Clean(program,nonce);File.Delete(path);
        }catch{}
    }
    internal static bool HandleArgs(string[] args,out int status){
        status=0;
        if(args.Length==0)return false;
        if(args[0]=="--apply-manager-update"){
            status=Finish(args);return true;
        }
        if(args[0]=="--confirm-manager-start"&&args.Length==2&&IsNonce(args[1]))HealthId=args[1];
        return false;
    }
    internal static void ConfirmStartup(){
        if(HealthSent)return;
        HealthSent=true;
        if(!IsNonce(HealthId))return;
        try{using(var ev=EventWaitHandle.OpenExisting(Signal("Healthy",HealthId)))ev.Set();}catch{}
    }
    internal static void Start(string program,string oldHash,string release,string image,UpdateRelease candidate){
        if(!String.Equals(program,CurrentPath(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请从需要更新的管理器中开始安装。");
        string nonce=Guid.NewGuid().ToString("N"),temp=Stage(program,nonce),helper=Path.Combine(temp,Host);
        bool started=false,committed=false;
        try{
            UpdateFormat.CheckParents(temp);
            if(Directory.Exists(temp))throw new IOException();
            Directory.CreateDirectory(temp);UpdateFormat.CheckParents(temp);
            UpdateFormat.CreateFile(Path.Combine(temp,Index),UpdateFormat.FileData(release,UpdateFormat.MaxFeed));
            UpdateFormat.CreateFile(Path.Combine(temp,TempImage),UpdateFormat.FileData(image,UpdateFormat.MaxApp));
            UpdateFormat.CheckNewFile(Path.Combine(temp,TempImage),candidate);
            UpdateFormat.CreateFile(helper,UpdateFormat.FileData(program,UpdateFormat.MaxApp));
            if(UpdateFormat.Hex(UpdateFormat.FileData(helper,UpdateFormat.MaxApp))!=oldHash)throw new InvalidDataException("本机管理器已发生变化，请重新打开。");
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Signal("Ready",nonce)))
            using(var commit=new EventWaitHandle(false,EventResetMode.ManualReset,Signal("Commit",nonce)))
            using(var me=Process.GetCurrentProcess())
            using(var child=Run(helper,"--apply-manager-update "+me.Id.ToString(CultureInfo.InvariantCulture))){
                if(child==null)throw new IOException();
                started=true;
                for(int i=0;i<220&&!child.HasExited;i++){
                    if(ready.WaitOne(80)){
                        if(child.HasExited)break;
                        commit.Set();committed=true;return;
                    }
                }
                throw new IOException("无法启动更新助手，已保留当前版本。");
            }
        }finally{
            if(!committed&&!started)try{Clean(program,nonce);}catch{}
        }
    }
    static void WriteState(string program,string nonce,string outcome,bool cleanup){
        try{
            string root=ManagerUpdate.Storage(program,Entry.Home);
            UpdateFormat.CheckParents(root);Directory.CreateDirectory(root);
            UpdateFormat.AtomicFile(Path.Combine(root,"notice.txt"),UpdateFormat.Utf8.GetBytes(outcome));
            if(cleanup)UpdateFormat.AtomicFile(Path.Combine(root,Hint),UpdateFormat.Utf8.GetBytes(nonce));
        }catch{}
    }
    static void MarkForCleanup(string program,string id){
        try{
            var root=ManagerUpdate.Storage(program,Entry.Home);
            UpdateFormat.AtomicFile(Path.Combine(root,Hint),UpdateFormat.Utf8.GetBytes(id));
        }catch{}
    }
    static bool Matches(string path,string hash){
        try{return UpdateFormat.Hex(UpdateFormat.FileData(path,UpdateFormat.MaxApp))==hash;}catch{return false;}
    }
    static int Finish(string[] args){
        // Neither command-line arguments nor the server may provide a destination path.
        // It is derived exclusively from the running, byte-identical original process.
        int pid;
        if(args.Length!=2||!Int32.TryParse(args[1],NumberStyles.None,CultureInfo.InvariantCulture,out pid)||pid<=0)return 12;
        string me=CurrentPath();
        string dir=Path.GetDirectoryName(me),leaf=Path.GetFileName(dir);
        if(Path.GetFileName(me)!=Host||!leaf.StartsWith(Prefix,StringComparison.Ordinal))return 13;
        string id=leaf.Substring(Prefix.Length);
        if(!IsNonce(id))return 14;
        string program="",prior=Path.Combine(dir,Prior),next=Path.Combine(dir,TempImage),failed=Path.Combine(dir,Failed);
        string oldHash="",newHash="";
        bool committed=false,replaced=false,mayBeRunning=false;
        try{
            using(var ready=EventWaitHandle.OpenExisting(Signal("Ready",id)))
            using(var go=EventWaitHandle.OpenExisting(Signal("Commit",id)))
            using(var parent=Process.GetProcessById(pid)){
                program=Path.GetFullPath(parent.MainModule.FileName);
                if(!String.Equals(dir,Stage(program,id),StringComparison.OrdinalIgnoreCase)||!program.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return 15;
                UpdateFormat.CheckParents(dir);
                if(File.Exists(prior)||File.Exists(failed))return 16;
                var own=UpdateFormat.FileData(me,UpdateFormat.MaxApp);
                oldHash=UpdateFormat.Hex(own);
                if(!Matches(program,oldHash))return 17;
                var data=UpdateFormat.ReadRelease(UpdateFormat.FileData(Path.Combine(dir,Index),UpdateFormat.MaxFeed));
                newHash=data.sha256;
                if(!UpdateFormat.Newer(data.version,UpdateFormat.BinaryVersion(program)))return 18;
                UpdateFormat.CheckNewFile(next,data);
                ready.Set();
                if(!go.WaitOne(30000)||!parent.WaitForExit(60000))return 19;
                committed=true;
            }
            UpdateFormat.CheckParents(dir);
            if(!Matches(program,oldHash)||!Matches(next,newHash))throw new IOException();
            for(int n=0;;n++){
                try{File.Replace(next,program,prior);replaced=true;break;}
                catch(IOException){
                    if(n>=32||!Matches(program,oldHash)||!Matches(next,newHash))throw;
                    Thread.Sleep(120);
                }
            }
            if(!Matches(program,newHash)||!Matches(prior,oldHash))throw new IOException();
            using(var healthy=new EventWaitHandle(false,EventResetMode.ManualReset,Signal("Healthy",id))){
                WriteState(program,id,"updated",false);
                using(var child=Run(program,"--confirm-manager-start "+id)){
                    if(child==null)throw new IOException();
                    mayBeRunning=true;
                    for(int i=0;i<900;i++){
                        if(healthy.WaitOne(100)){
                            MarkForCleanup(program,id);return 0;
                        }
                        if(child.HasExited){
                            mayBeRunning=false;
                            if(healthy.WaitOne(0)){MarkForCleanup(program,id);return 0;}
                            throw new IOException();
                        }
                    }
                    // A live window is never killed. Preserve both versions if it did not acknowledge.
                    WriteState(program,id,"unconfirmed",false);
                    return 20;
                }
            }
        }catch{
            if(!committed)return 21;
            if(!mayBeRunning){
                try{
                    UpdateFormat.CheckParents(dir);
                    if(replaced&&Matches(prior,oldHash)&&Matches(program,newHash)){
                        File.Replace(prior,program,failed);
                    }else if(!File.Exists(program)&&Matches(prior,oldHash))File.Move(prior,program);
                    if(Matches(program,oldHash)){
                        WriteState(program,id,replaced?"restored":"failed",true);
                        using(var retry=Run(program,"")){}
                        return 22;
                    }
                }catch{}
            }
            if(!String.IsNullOrEmpty(program))WriteState(program,id,"unconfirmed",false);
            return 23;
        }
    }
}
