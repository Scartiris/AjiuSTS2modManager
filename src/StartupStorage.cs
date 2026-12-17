using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text;

internal static class StartupStorage
{
    internal const string WebVersion="1.0.2903.40";
    const string Marker=".spire-data-home";
    internal static bool OtherHome,OtherRuntime,OtherView;
    internal static string AlternateArea(string name){
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify);
        return String.IsNullOrWhiteSpace(local)?"":Path.Combine(local,name);
    }
    static string Roaming(string name){
        string basePath=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,Environment.SpecialFolderOption.DoNotVerify);
        return String.IsNullOrWhiteSpace(basePath)?"":Path.Combine(basePath,name);
    }
    static string Low(string name){
        string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify);
        return String.IsNullOrWhiteSpace(profile)?"":Path.Combine(profile,"AppData","LocalLow",name);
    }
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static bool Full(string path){
        return !String.IsNullOrEmpty(path)&&path.Length>3&&Char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\';
    }
    // Test a fresh file, not Directory.Exists or the directory's read-only attribute.
    // Never change permissions, delete other files, or use a shared temp directory.
    internal static bool Writable(string directory){
        try{
            if(!Full(directory))return false;
            UpdateFormat.CheckParents(directory);
            Directory.CreateDirectory(directory);
            UpdateFormat.CheckParents(directory);
            string probe=Path.Combine(directory,".write-test-"+Guid.NewGuid().ToString("N"));
            using(var f=new FileStream(probe,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,16,FileOptions.DeleteOnClose)){
                f.WriteByte(37);f.Flush();f.Position=0;
                return f.ReadByte()==37;
            }
        }catch{return false;}
    }
    static bool Marked(string path){
        try{
            string marker=Path.Combine(path,Marker);
            return File.Exists(marker)&&Encoding.ASCII.GetString(UpdateFormat.FileData(marker,96))=="SpireModDesk/1";
        }catch{return false;}
    }
    internal static string HomeDirectory(string preferred,params string[] alternatives){
        var safe=alternatives.Where(Full).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        // Keep the selected fallback stable when permissions change between launches.
        foreach(string candidate in safe){
            if(!Marked(candidate))continue;
            if(Writable(candidate)){OtherHome=true;return candidate;}
        }
        if(Writable(preferred))return preferred;
        foreach(string candidate in safe){
            if(!Writable(candidate))continue;
            try{
                string tag=Path.Combine(candidate,Marker);
                if(!File.Exists(tag))UpdateFormat.CreateFile(tag,Encoding.ASCII.GetBytes("SpireModDesk/1"));
                if(!Marked(candidate))continue;
                OtherHome=true;return candidate;
            }catch{}
        }
        throw new IOException("无法在当前 Windows 用户的本地或漫游应用数据目录创建管理器文件。请检查剩余空间及当前用户的写入权限。");
    }
    internal static string ChooseHome(string home){
        return HomeDirectory(home,AlternateArea("SpireModDesk.Data"),Low("SpireModDesk.Data"),Roaming("SpireModDesk.Data"));
    }
    internal static string[] PrivateAreas(string home,bool author){
        string name=author?"SpireModDeskPublisher.Cache":"SpireModDesk.Cache";
        return new[]{home,AlternateArea(name),Low(name),Roaming(name)}.Where(Full).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string Loader(byte[] dll,string primary,IEnumerable<string> roots){
        string key=UpdateFormat.Hex(dll).Substring(0,16);
        var choices=new List<string>{primary};
        foreach(var root in roots)if(Full(root))choices.Add(Path.Combine(root,"Components",WebVersion+"-"+key));
        foreach(var folder in choices.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                if(!Full(folder))continue;
                UpdateFormat.CheckParents(folder);
                string file=Path.Combine(folder,"WebView2Loader.dll");
                if(!File.Exists(file)){
                    if(!Writable(folder))continue;
                    // Create a new file and switch atomically. Never load or replace an
                    // existing unrelated DLL when a path is read-only, locked or damaged.
                    string incoming=Path.Combine(folder,".loader-"+Guid.NewGuid().ToString("N")+".tmp");
                    try{
                        UpdateFormat.CreateFile(incoming,dll);
                        File.Move(incoming,file);
                    }catch(IOException){if(!File.Exists(file))continue;}
                    finally{try{if(File.Exists(incoming))File.Delete(incoming);}catch{}}
                }
                if(!UpdateFormat.FileData(file,dll.Length).SequenceEqual(dll))continue;
                OtherRuntime=!Same(folder,primary);
                return folder;
            }catch{}
        }
        throw new IOException("无法准备 WebView2 组件。已尝试当前用户的多个缓存目录，请检查可用空间、文件夹权限及系统的应用控制提示。");
    }
    internal static IEnumerable<string> ViewFolders(string original,IEnumerable<string> roots){
        var list=new List<string>{original};
        foreach(string root in roots)if(Full(root))list.Add(Path.Combine(root,"BrowserProfile"));
        foreach(string folder in list.Distinct(StringComparer.OrdinalIgnoreCase)){
            if(!Writable(folder))continue;
            OtherView=!Same(folder,original);
            yield return folder;
        }
    }
}
