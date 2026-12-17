using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

// The game's release tag may be identical on two different Steam branches.
// MountedConfig describes what Steam installed. UserConfig is the requested channel.
internal sealed class GameRelease
{
    public string version="", branch="", channel="", requested="", origin="", build="";
    public bool pending;
    public string stamp {get{return String.Join("|",version,branch,channel,requested,origin,build,pending.ToString());}}
    static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    static readonly Regex Token=new Regex(@"\G\s*(?:(?<brace>[{}])|""(?<value>[^""\r\n]{0,4096})""|//[^\r\n]*)",RegexOptions.CultureInvariant);
    static string Clean(string text){
        if(text==null||text.Length>96||text.Any(Char.IsControl))return "";
        return text.Trim();
    }
    static string Read(Map map,string key){object v;return map.TryGetValue(key,out v)?Clean(v as string):"";}
    static string Channel(string name){
        return name==""||Names.Equals(name,"none")||Names.Equals(name,"default")?"public":name;
    }
    internal bool UseManifest(string text,string gameFolder){
        // Only accept relevant sections of a complete manifest for this install.
        var stack=new List<string>();
        var root=new Dictionary<string,string>(Names);
        string key=null,mounted=null,desired=null;
        bool finished=false,started=false;
        int pos=0,entries=0;
        while(pos<text.Length){
            var match=Token.Match(text,pos);
            if(!match.Success){
                if(String.IsNullOrWhiteSpace(text.Substring(pos)))break;
                return false;
            }
            pos+=match.Length;
            if(++entries>80000)return false;
            if(!match.Groups["brace"].Success&&!match.Groups["value"].Success)continue;
            if(finished)return false;
            if(match.Groups["brace"].Value=="{"){
                if(key==null||stack.Count>16)return false;
                if(stack.Count==0){
                    if(started||!Names.Equals(key,"AppState"))return false;
                    started=true;
                }else if(stack.Count==1){
                    if(Names.Equals(key,"MountedConfig")){if(mounted!=null)return false;mounted="";}
                    else if(Names.Equals(key,"UserConfig")){if(desired!=null)return false;desired="";}
                }
                stack.Add(key);key=null;
            }else if(match.Groups["brace"].Value=="}"){
                if(stack.Count==0||key!=null)return false;
                stack.RemoveAt(stack.Count-1);
                if(stack.Count==0)finished=true;
            }else{
                string val=match.Groups["value"].Value;
                if(key==null){key=val;continue;}
                if(stack.Count==0)return false;
                if(stack.Count==1){
                    if(root.ContainsKey(key))return false;
                    root[key]=val;
                }else if(stack.Count==2&&Names.Equals(key,"BetaKey")){
                    if(val.Length>96||val.Any(Char.IsControl))return false;
                    if(Names.Equals(stack[1],"MountedConfig")){if(mounted!="")return false;mounted=val.Trim();}
                    if(Names.Equals(stack[1],"UserConfig")){if(desired!="")return false;desired=val.Trim();}
                }
                key=null;
            }
        }
        string app,dir,flags,bid;
        if(!finished||!root.TryGetValue("appid",out app)||app!="2868840"||
            !root.TryGetValue("installdir",out dir)||!Names.Equals(dir,gameFolder))return false;
        if(root.TryGetValue("buildid",out bid)&&Regex.IsMatch(bid,@"^[0-9]{1,20}$"))build=bid;
        if(mounted!=null){
            channel=Channel(mounted);origin="mounted";
            requested=desired==null?channel:Channel(desired);
            pending=!Names.Equals(channel,requested);
            return true;
        }
        // A selection alone is not proof that a download completed.
        if(desired!=null&&root.TryGetValue("StateFlags",out flags)&&flags=="4"){
            channel=Channel(desired);origin="selected";
            return true;
        }
        return false;
    }
    internal static GameRelease Load(string game,Map release){
        var info=new GameRelease{version=Read(release,"version"),branch=Read(release,"branch"),channel=Read(release,"channel"),origin="release"};
        if(String.IsNullOrEmpty(game))return info;
        try{
            var dir=new DirectoryInfo(game);
            var common=dir.Parent;
            if(common==null||common.Parent==null||!Names.Equals(common.Name,"common"))return info;
            var f=new FileInfo(Path.Combine(common.Parent.FullName,"appmanifest_2868840.acf"));
            if(!f.Exists||f.Length<=0||f.Length>2*1024*1024||(f.Attributes&FileAttributes.ReparsePoint)!=0)return info;
            LocalMods.CheckParents(f.DirectoryName);
            long length=f.Length,stamp=f.LastWriteTimeUtc.Ticks;
            string text;
            using(var input=new StreamReader(new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),new UTF8Encoding(false,true)))
                text=input.ReadToEnd();
            f.Refresh();
            if(f.Exists&&length==f.Length&&stamp==f.LastWriteTimeUtc.Ticks)info.UseManifest(text,dir.Name);
        }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.Security.SecurityException){}
        return info;
    }
}
sealed partial class Desk{
    GameRelease InstalledRelease(List<string> warnings){
        return GameRelease.Load(game,String.IsNullOrEmpty(game)?new Map():TryRead(Path.Combine(game,"release_info.json"),warnings));
    }
}
