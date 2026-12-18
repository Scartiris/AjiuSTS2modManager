using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

// Disk discovery only. Do not ask the shell to execute, resolve, or repair a .lnk,
// enumerate steam.exe modules, or open a Valve registry key during discovery.
sealed partial class Desk
{
    static string ShortcutRoot(string path){
        try{
            var f=new FileInfo(path);
            if(!f.Exists||f.Length<80||f.Length>65536||(f.Attributes&FileAttributes.ReparsePoint)!=0)return "";
            byte[] data=File.ReadAllBytes(f.FullName);
            if(data.Length!=f.Length||BitConverter.ToUInt32(data,0)!=76||
               new Guid(data.Skip(4).Take(16).ToArray())!=new Guid("00021401-0000-0000-C000-000000000046"))return "";
            uint flags=BitConverter.ToUInt32(data,20);
            if((flags&2)==0)return "";
            int start=76;
            if((flags&1)!=0)start+=2+BitConverter.ToUInt16(data,start);
            if(start>data.Length-28)return "";
            int count=BitConverter.ToInt32(data,start),header=BitConverter.ToInt32(data,start+4);
            if(count<28||count>data.Length-start||header<28||header>count||
               (BitConverter.ToUInt32(data,start+8)&1)==0)return "";
            int offset=header>=36?BitConverter.ToInt32(data,start+28):0;
            bool unicode=offset>0;
            if(!unicode)offset=BitConverter.ToInt32(data,start+16);
            if(offset<header||offset>=count)return "";
            int end=start+count,at=start+offset,pos=at,unit=unicode?2:1;
            while(pos+unit<=end&&(data[pos]!=0||unicode&&data[pos+1]!=0))pos+=unit;
            if(pos+unit>end||pos-at>2048)return "";
#if FULL_DESKTOP
            var ansi=Encoding.GetEncoding(0);
#else
            var ansi=Encoding.Default;
#endif
            string target=(unicode?Encoding.Unicode:ansi).GetString(data,at,pos-at);
            if(!Regex.IsMatch(target,@"^[a-zA-Z]:\\")||target.IndexOf(':',2)>=0||
               !target.EndsWith(@"\steam.exe",StringComparison.OrdinalIgnoreCase))return "";
            var disk=new DriveInfo(target.Substring(0,3));
            if(disk.DriveType!=DriveType.Fixed||!File.Exists(target))return "";
            return Path.GetDirectoryName(Path.GetFullPath(target));
        }catch{return "";}
    }
    static void FindLocalLibraries(List<string> roots){
        string here=AppDomain.CurrentDomain.BaseDirectory;
        // Steam libraries may be anywhere. A subscribed copy can find the game in
        // its own library even if there is no Steam shortcut and the client is off.
        var local=new DirectoryInfo(here);
        if(local.Parent!=null&&local.Parent.Parent!=null&&local.Parent.Parent.Parent!=null&&
           local.Parent.Parent.Parent.Parent!=null&&local.Parent.Parent.Parent.Parent.Parent!=null&&
           local.Parent.Name==App&&Names.Equals(local.Parent.Parent.Name,"content")&&
           Names.Equals(local.Parent.Parent.Parent.Name,"workshop")&&Names.Equals(local.Parent.Parent.Parent.Parent.Name,"steamapps")&&
           Regex.IsMatch(local.Name,@"\A[0-9]{1,20}\z"))
            AddFolder(roots,local.Parent.Parent.Parent.Parent.Parent.FullName);
        if(local.Parent!=null&&local.Parent.Parent!=null&&Names.Equals(local.Parent.Name,"Mods")&&IsGame(local.Parent.Parent.FullName))
            here=local.Parent.Parent.FullName;
        if(IsGame(here)){
            var gameFolder=new DirectoryInfo(here);
            if(gameFolder.Parent!=null&&gameFolder.Parent.Parent!=null&&gameFolder.Parent.Parent.Parent!=null&&
              Names.Equals(gameFolder.Parent.Name,"common")&&Names.Equals(gameFolder.Parent.Parent.Name,"steamapps"))
                AddFolder(roots,gameFolder.Parent.Parent.Parent.FullName);
        }
        foreach(var item in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms,
                                  Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
            string dir=Environment.GetFolderPath(item,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrWhiteSpace(dir)||!Regex.IsMatch(dir,@"^[a-zA-Z]:\\"))continue;
            foreach(string name in new[]{@"Steam\Steam.lnk","Steam.lnk"})
                AddFolder(roots,ShortcutRoot(Path.Combine(dir,name)));
        }
        foreach(var type in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}){
            string dir=Environment.GetFolderPath(type,Environment.SpecialFolderOption.DoNotVerify);
            if(!String.IsNullOrEmpty(dir))AddFolder(roots,Path.Combine(dir,"Steam"));
        }
        foreach(var drive in DriveInfo.GetDrives()){
            try{
                if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)continue;
                foreach(string path in new[]{"Steam","SteamLibrary",@"Program Files (x86)\Steam",@"Program Files\Steam",@"Games\Steam",@"Games\SteamLibrary"})
                    AddFolder(roots,Path.Combine(drive.Name,path));
            }catch{}
        }
    }
    // Match the user's chosen game profile only. Never infer the logged-in Steam
    // account or return these numbers to the view. A direct session verifies its own account.
    internal static uint ProfileAccount(string file){
        try{
            if(String.IsNullOrWhiteSpace(file)||!Names.Equals(Path.GetFileName(file),"settings.save"))return 0;
            var d=Directory.GetParent(file);ulong value;
            const ulong first=76561197960265728UL;
            if(d==null||d.Parent==null||!Names.Equals(d.Parent.Name,"steam")||
               !UInt64.TryParse(d.Name,NumberStyles.None,CultureInfo.InvariantCulture,out value)||
               value<=first||value-first>UInt32.MaxValue)return 0;
            return (uint)(value-first);
        }catch{return 0;}
    }
}
