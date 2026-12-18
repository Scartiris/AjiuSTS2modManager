using System;
using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

// Read Steam's local AppWorkshop files without starting any client session. ACF
// is a cache, never authority to subscribe, unsubscribe, or request a download.
sealed class SteamWorkshopCache
{
    // Author snapshots describe past uploads as well as the current build.
    // Keep these separate from the manifest Steam has selected for download.
    sealed class Snapshot{
        internal ulong manifest;
        internal string lower,upper;
    }
    sealed class Item{
        internal readonly List<Snapshot> snapshots=new List<Snapshot>();
        internal ulong installedManifest,target,installedTime,time;
        internal long bytes,total,installedSize=-1;
        internal bool mine,installed,details;
    }
    readonly Dictionary<ulong,Item> items=new Dictionary<ulong,Item>();
    static readonly Regex Line=new Regex("^\"([^\"\\r\\n]{1,128})\"(?:\\s+\"([^\"\\r\\n]*)\")?$",RegexOptions.CultureInvariant);
    static readonly Regex Members=new Regex(@"^\s*\d{1,10}(?:[\s,;]+\d{1,10})*\s*$",RegexOptions.CultureInvariant);
    internal bool fileValid,needs,downloading,hasMembers;
    bool seenApp,seenDetails,seenInstalled;
    readonly uint user;
    internal SteamWorkshopCache(uint account){user=account;}
    static bool IsMember(string list,uint user){
        if(user==0||!Members.IsMatch(list))return false;
        return Regex.Split(list.Trim(),@"[\s,;]+").Contains(user.ToString(CultureInfo.InvariantCulture));
    }
    internal bool Parse(TextReader reader,CancellationToken cancel){
        var stack=new List<string>();
        string line,open=null;int lines=0;
        Item item=null;Snapshot shot=null;
        bool first=true;
        while((line=reader.ReadLine())!=null){
            if((++lines%100)==0)cancel.ThrowIfCancellationRequested();
            if(lines>500000||line.Length>4096)return false;
            var text=line.Trim();
            if(text.Length==0||text.StartsWith("//",StringComparison.Ordinal))continue;
            if(text=="{"){
                if(open==null||stack.Count>18)return false;
                if(stack.Count==0){
                    if(!first||open!="appworkshop")return false;
                    first=false;
                }
                stack.Add(open);open=null;
                if(stack.Count==2&&stack[1]=="workshopitemdetails")seenDetails=true;
                if(stack.Count==2&&stack[1]=="workshopitemsinstalled")seenInstalled=true;
                if(stack.Count==5&&stack[1]=="workshopitemdetails"&&stack[3]=="author_snapshots"&&item!=null)shot=new Snapshot();
                if(stack.Count==3&&(stack[1]=="workshopitemdetails"||stack[1]=="workshopitemsinstalled")){
                    ulong id;
                    if(!UInt64.TryParse(stack[2],NumberStyles.None,CultureInfo.InvariantCulture,out id)||id==0||id==UInt64.MaxValue)return false;
                    if(!items.TryGetValue(id,out item)){
                        if(items.Count>=30000)return false;
                        items[id]=item=new Item();
                    }
                    if(stack[1]=="workshopitemsinstalled"){
                        if(item.installed)return false;
                        item.installed=true;
                    }else{
                        if(item.details)return false;
                        item.details=true;
                    }
                }
                continue;
            }
            if(open!=null)return false;
            if(text=="}"){
                if(stack.Count==0)return false;
                if(stack.Count==5&&shot!=null){
                    if(shot.manifest!=0&&shot.lower!=null&&shot.upper!=null&&item.snapshots.Count<8192)
                        item.snapshots.Add(shot);
                    shot=null;
                }
                if(stack.Count==3)item=null;
                stack.RemoveAt(stack.Count-1);continue;
            }
            var match=Line.Match(text);
            if(!match.Success)return false;
            string name=match.Groups[1].Value.ToLowerInvariant();
            if(!match.Groups[2].Success){open=name;continue;}
            string raw=match.Groups[2].Value;
            if(stack.Count==0)return false;
            if(stack.Count==1){
                if(name=="appid"){if(raw!="2868840"||seenApp)return false;seenApp=true;}
                else if(name=="needsupdate")needs=raw=="1";
                else if(name=="needsdownload")downloading=raw=="1";
                continue;
            }
            if(stack.Count==5&&shot!=null){
                if(name=="manifest")UInt64.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out shot.manifest);
                if(raw.Length<=64&&raw.IndexOf('|')<0&&!raw.Any(Char.IsControl)){
                    if(name=="game_branch_min")shot.lower=raw.Trim().ToLowerInvariant();
                    if(name=="game_branch_max")shot.upper=raw.Trim().ToLowerInvariant();
                }
                continue;
            }
            // Deeper author_snapshots can refer to a different game branch.
            if(stack.Count!=3||item==null)continue;
            if(stack[1]=="workshopitemdetails"&&name=="subscribedby"){
                if(!Members.IsMatch(raw))continue;
                hasMembers=true;
                if(IsMember(raw,user))item.mine=true;
                continue;
            }
            ulong n;
            if(!UInt64.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out n))continue;
            if(stack[1]=="workshopitemsinstalled"){
                if(name=="manifest")item.installedManifest=n;
                if(name=="timeupdated")item.installedTime=n;
                if(name=="size"&&n<=Int64.MaxValue)item.installedSize=(long)n;
            }else{
                // Steam selects "manifest" for the current branch. "latest_manifest"
                // can be a different build and alone is not evidence of an update.
                if(name=="manifest")item.target=n;
                if(name=="timeupdated")item.time=n;
                if(name=="bytesdownloaded"&&n<=Int64.MaxValue)item.bytes=(long)n;
                if(name=="bytestodownload"&&n<=Int64.MaxValue)item.total=(long)n;
            }
        }
        return fileValid=stack.Count==0&&open==null&&seenApp&&seenDetails;
    }
    internal IEnumerable<WorkshopRow> Rows(){
        if(!fileValid)yield break;
        foreach(var pair in items){
            Item f=pair.Value;
            if(user==0?!f.installed:!f.mine)continue;
            bool different=f.installedManifest>0&&f.target>0?f.installedManifest!=f.target:
                f.installedTime>0&&f.time>f.installedTime;
            bool partial=(needs||downloading)&&f.total>0&&f.bytes<f.total;
            bool update=!f.installed||partial||((needs||downloading)&&different);
            string phase=partial?"queued":update?(f.installed?"available":"waiting"):"ok";
            var row=new WorkshopRow{id=pair.Key.ToString(CultureInfo.InvariantCulture),phase=phase,
                flags=1u|(f.installed?4u:0u)|(update?8u:0u)|(partial?32u:0u)};
            if(partial){row.done=f.bytes;row.total=f.total;}
            yield return row;
        }
    }
    static SteamWorkshopCache FileSnapshot(string dir,uint user,CancellationToken cancel){
        var parent=Directory.GetParent(dir);
        if(parent==null||parent.Parent==null)return null;
        var file=new FileInfo(Path.Combine(parent.Parent.FullName,"appworkshop_2868840.acf"));
        if(!file.Exists)return null;
        long length=file.Length,stamp=file.LastWriteTimeUtc.Ticks;
        if(length<=0||length>16*1024*1024||(file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
        LocalMods.CheckParents(file.DirectoryName);
        var cache=new SteamWorkshopCache(user);
        using(var reader=new StreamReader(new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),new UTF8Encoding(false,true))){
            if(!cache.Parse(reader,cancel))return null;
        }
        file.Refresh();
        if(!file.Exists||file.Length!=length||file.LastWriteTimeUtc.Ticks!=stamp)return null;
        return cache;
    }
    internal static long InstalledSize(string root,ulong id,out ulong manifest){
        var cache=FileSnapshot(root,0,CancellationToken.None);
        Item item;manifest=0;
        if(cache==null||!cache.items.TryGetValue(id,out item)||!item.installed||item.installedManifest==0)return -1;
        manifest=item.installedManifest;
        return item.installedSize;
    }
    // Also used on startup and F5, when there may be no previous UI snapshot or
    // selected account. Never treat a partly downloaded tree as ready to enable.
    internal static HashSet<string> PendingIds(string root){
        var result=new HashSet<string>(StringComparer.Ordinal);
        try{
            var cache=FileSnapshot(root,0,CancellationToken.None);
            if(cache==null||!cache.seenInstalled)return result;
            foreach(var pair in cache.items){
                var item=pair.Value;
                if(item.details&&(!item.installed||(cache.needs||cache.downloading)&&item.total>item.bytes))
                    result.Add(pair.Key.ToString(CultureInfo.InvariantCulture));
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}catch(ArgumentException){}catch(System.Security.SecurityException){}
        return result;
    }
    // A disk-only refresh cannot infer a cancellation from a missing account entry.
    // Only retire a missing installation when the original library no longer lists
    // the item in either section of a complete, stable snapshot.
    internal static void FindRemoved(IEnumerable<string> roots,List<ModItem> before,List<ModItem> after,HashSet<string> retired){
        var present=new HashSet<string>(after.Select(m=>m.workshop),StringComparer.Ordinal);
        var missing=before.Where(m=>m.workshop!=""&&!present.Contains(m.workshop)&&!retired.Contains(m.workshop)).ToArray();
        if(missing.Length==0)return;
        foreach(string root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                string prefix=Path.GetFullPath(root).TrimEnd('\\')+"\\";
                var cache=FileSnapshot(root,0,CancellationToken.None);
                if(cache==null||!cache.seenInstalled||cache.downloading)continue;
                foreach(var mod in missing){
                    ulong number;
                    if(!mod.manifest.StartsWith(prefix+mod.workshop+"\\",StringComparison.OrdinalIgnoreCase)||
                       !UInt64.TryParse(mod.workshop,out number)||cache.items.ContainsKey(number)||File.Exists(mod.manifest))continue;
                    retired.Add(mod.workshop);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}catch(ArgumentException){}catch(System.Security.SecurityException){}
        }
    }
    internal static void AttachCompatibility(IEnumerable<string> roots,List<ModItem> mods){
        foreach(string root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                var cache=FileSnapshot(root,0,CancellationToken.None);
                if(cache==null)continue;
                string prefix=Path.GetFullPath(root).TrimEnd('\\')+"\\";
                foreach(var mod in mods){
                    ulong id;Item item;
                    if(!UInt64.TryParse(mod.workshop,out id)||!mod.manifest.StartsWith(prefix+mod.workshop+"\\",StringComparison.OrdinalIgnoreCase)||
                       !cache.items.TryGetValue(id,out item)||!item.installed||item.installedManifest==0)continue;
                    mod.workshopRanges=item.snapshots.Where(x=>x.manifest==item.installedManifest)
                        .Select(x=>x.lower+"|"+x.upper).Distinct().Take(128).ToArray();
                    mod.workshopPending=item.target!=0&&item.target!=item.installedManifest;
                }
            }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}catch(ArgumentException){}catch(System.Security.SecurityException){}
        }
    }
    internal static WorkshopReport Read(IEnumerable<string> roots,uint user,HashSet<ulong> hold,CancellationToken cancel){
        var result=WorkshopReport.Info("cache");
        result.cached=true;
        var rows=new Dictionary<string,WorkshopRow>(StringComparer.Ordinal);
        bool seen=false,complete=true;
        foreach(var root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            cancel.ThrowIfCancellationRequested();
            try{
                var cache=FileSnapshot(root,user,cancel);
                if(cache==null){
                    if(Directory.Exists(root))complete=false;
                    continue;
                }
                if(!cache.seenInstalled||!cache.hasMembers&&cache.items.Count>0)complete=false;
                if(cache.hasMembers||cache.items.Count==0||user==0)seen=true;
                foreach(var row in cache.Rows()){
                    if(hold.Contains(UInt64.Parse(row.id,CultureInfo.InvariantCulture)))continue;
                    WorkshopRow old;
                    if(!rows.TryGetValue(row.id,out old)||old.phase=="waiting"||row.phase=="ok")rows[row.id]=row;
                }
            }catch(OperationCanceledException){throw;}catch{complete=false;}
        }
        if(seen){
            result.profileComplete=complete&&user!=0;
            result.status="ready";result.items=rows.Values.ToArray();result.count=rows.Count;
            result.waiting=result.items.Any(row=>row.phase=="queued");
        }
        return result;
    }
}
