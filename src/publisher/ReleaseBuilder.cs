using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Collections.Generic;

sealed class ReleaseJob {
    public string program="",previous="",folder="",notes="",source="",mirror="";
}
sealed class BuiltRelease {
    public UpdateRelease release;
    public string folder="",code="",source="",mirror="",playerPack="";
    public string[] files;
}
static class ReleaseBuilder {
    internal static byte[] Sign(object model,string domain,RSACryptoServiceProvider key){
        var json=UpdateFormat.Json();
        string body=json.Serialize(model);
        var signature=key.SignData(UpdateFormat.Utf8.GetBytes(domain+body),"SHA256");
        return UpdateFormat.Utf8.GetBytes(json.Serialize(new UpdateEnvelope{body=body,signature=Convert.ToBase64String(signature)}));
    }
    internal static byte[] Ticket(string source,string mirror,RSACryptoServiceProvider key){
        source=UpdateFormat.NormalizeSource(source);mirror=UpdateFormat.NormalizeSource(mirror);
        if(source==""||source==mirror)throw new InvalidDataException("主地址不能为空，备用地址应与主地址不同。");
        byte[] ticket=Sign(new UpdateTicket{product=UpdateFormat.Product,source=source,mirror=mirror},UpdateFormat.SignTicket,key);
        UpdateFormat.ReadTicket(ticket);return ticket;
    }
    static void Entry(ZipArchive zip,string name,byte[] bytes,DateTimeOffset timestamp){
        var entry=zip.CreateEntry(name,CompressionLevel.Optimal);
        entry.LastWriteTime=timestamp;
        using(var f=entry.Open())f.Write(bytes,0,bytes.Length);
    }
    // Our single-volume archives always start with the Chinese executable, with no
    // ZIP64 or archive comment. Windows Explorer needs bit 11 in BOTH headers.
    static void CheckFileNameEncoding(byte[] data){
        int end=data.Length-22;
        if(end<0||BitConverter.ToUInt32(data,end)!=0x06054b50||BitConverter.ToUInt16(data,end+20)!=0)
            throw new InvalidDataException("压缩包目录不完整，已停止发版。");
        int central=BitConverter.ToInt32(data,end+16);
        if(central<30||central>end-46||BitConverter.ToUInt32(data,0)!=0x04034b50||
           BitConverter.ToUInt32(data,central)!=0x02014b50||
           (BitConverter.ToUInt16(data,6)&0x800)==0||(BitConverter.ToUInt16(data,central+8)&0x800)==0)
            throw new InvalidDataException("压缩包缺少中文文件名标记。请换用空目录重新生成，再发给玩家。");
    }
    internal static byte[] Full(byte[] bytes,byte[] ticket){
        using(var ms=new MemoryStream()){
            // .NET Framework only marks explicitly encoded entries for the canonical Encoding.UTF8.
            using(var zip=new ZipArchive(ms,ZipArchiveMode.Create,true,Encoding.UTF8)){
                var timestamp=DateTimeOffset.Now;
                Entry(zip,UpdateFormat.AppName+".exe",bytes,timestamp);
                if(ticket!=null)Entry(zip,UpdateFormat.TicketName,ticket,timestamp);
            }
            byte[] archive=ms.ToArray();
            CheckFileNameEncoding(archive);
            return archive;
        }
    }
    const int Block=512;
    // Rolling Adler-style index is a match finder only. Every candidate is compared byte for byte.
    // The reconstruction is SHA-256 checked before a delta can be published.
    static uint Window(byte[] data,int at){
        uint a=0,b=0;
        unchecked{for(int pos=at;pos<at+Block;pos++){a+=data[pos];b+=a;}}
        return (b<<16)|(a&65535);
    }
    internal static byte[] Delta(byte[] old,byte[] next){
        var index=new Dictionary<uint,int>();
        for(int k=0;k<=old.Length-Block;k+=Block)index[Window(old,k)]=k;
        using(var ms=new MemoryStream()){
          using(var stream=new DeflateStream(ms,CompressionLevel.Optimal,true))
          using(var w=new BinaryWriter(stream)){
            w.Write(0x31444D53);w.Write(next.Length);
            int pos=0,raw=0;uint window=0;bool ready=false;
            while(pos<=next.Length-Block){
                int prior;
                if(!ready)window=Window(next,pos);
                if(index.TryGetValue(window,out prior)){
                    int n=0;
                    while(pos+n<next.Length&&prior+n<old.Length&&next[pos+n]==old[prior+n])n++;
                    if(n>=Block){
                        while(pos>raw&&prior>0&&old[prior-1]==next[pos-1]){pos--;prior--;n++;}
                        if(pos>raw){w.Write(-1);w.Write(pos-raw);w.Write(next,raw,pos-raw);}
                        w.Write(prior);w.Write(n);
                        pos+=n;raw=pos;ready=false;continue;
                    }
                }
                if(pos<next.Length-Block){
                    unchecked{
                        uint a=((window&65535)-next[pos]+next[pos+Block])&65535;
                        uint b=(window>>16)-(uint)Block*next[pos]+a;
                        window=(b<<16)|a;
                    }
                    ready=true;
                }
                pos++;
            }
            if(raw<next.Length){w.Write(-1);w.Write(next.Length-raw);w.Write(next,raw,next.Length-raw);}
          }
          return ms.ToArray();
        }
    }
    static bool Contains(byte[] bytes,byte[] needle){
        int start=0;
        while(start<=bytes.Length-needle.Length){
            int k=Array.IndexOf(bytes,needle[0],start);
            if(k<0||k>bytes.Length-needle.Length)return false;
            int n=1;while(n<needle.Length&&bytes[k+n]==needle[n])n++;
            if(n==needle.Length)return true;
            start=k+1;
        }
        return false;
    }
    internal static string Inspect(string path,byte[] bytes){
        bool ignored;
        return InspectKind(path,bytes,out ignored);
    }
    internal static string InspectKind(string path,byte[] bytes,out bool desktop){
        byte[] embedded;
        string version=UpdateFormat.Identify(path,bytes,out embedded);
        desktop=embedded!=null;
        var manager=embedded??bytes;
        if(!Contains(manager,UpdateFormat.Utf8.GetBytes(UpdateFormat.PublicKey))||
           !Contains(manager,Encoding.ASCII.GetBytes("ManagerUpdate.js")))
            throw new InvalidDataException("程序未内置这条通道的更新公钥，请选择支持同步的正式版本。");
        if(!desktop&&bytes.Length>48*1024*1024)throw new InvalidDataException("旧版更新通道仅支持 48 MiB 以内的兼容版程序。");
        return version;
    }
    internal static void ValidateFolder(string path){
        if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))throw new DirectoryNotFoundException("请选择专门保存发版文件的新文件夹。");
        string full=Path.GetFullPath(path).TrimEnd('\\');
        UpdateFormat.CheckParents(full);
        if(full.ToLowerInvariant()==Path.GetPathRoot(path).TrimEnd('\\').ToLowerInvariant()||
            full.StartsWith(PublisherKeys.Root,StringComparison.OrdinalIgnoreCase)||
            System.Text.RegularExpressions.Regex.IsMatch(full,@"(?i)(?:^|\\)(?:mods|workshop|SpireModDeskPublisher)(?:$|\\)"))
            throw new IOException("请使用单独的发版目录，不要选游戏 Mods、工坊、磁盘根目录或密钥目录。");
        if(!Directory.Exists(full))Directory.CreateDirectory(full);
        if(Directory.GetFileSystemEntries(full).Length!=0&&!File.Exists(Path.Combine(full,UpdateFormat.LegacyManifest))&&!File.Exists(Path.Combine(full,UpdateFormat.DesktopManifest)))
            throw new IOException("请先选择空目录，或选择上次生成过更新清单的目录。");
    }
    static void PutIfNew(string path,byte[] bytes){
        if(File.Exists(path)){
            if(UpdateFormat.Hex(UpdateFormat.FileData(path,UpdateFormat.MaxArchive))!=UpdateFormat.Hex(bytes))
                throw new IOException("发行目录已有同名但内容不同的文件。请使用新版本号或新的空目录。");
        }else UpdateFormat.AtomicFile(path,bytes);
    }
    // Combine only exact, verified sibling assets. Never glob the release directory.
    // Both channels share a single GitHub tag and the same signed source ticket.
    internal static bool IncludeSibling(BuiltRelease b){
        bool desktop=!b.release.IsDesktop;
        var main=Path.Combine(b.folder,desktop?UpdateFormat.DesktopManifest:UpdateFormat.LegacyManifest);
        if(!File.Exists(main))return false;
        var other=UpdateFormat.ReadFor(UpdateFormat.FileData(main,UpdateFormat.MaxFeed),desktop?UpdateFormat.DesktopProduct:UpdateFormat.Product);
        if(other.version!=b.release.version)return false;
        var list=b.files.ToList();
        var full=Path.Combine(b.folder,other.FullName);
        var image=UpdateFormat.Unpack(UpdateFormat.FileData(full,UpdateFormat.MaxArchive),other);
        list.Add(full);
        if(other.patchSize>0){
            var patch=Path.Combine(b.folder,other.PatchName);
            var bytes=UpdateFormat.FileData(patch,UpdateFormat.MaxArchive);
            if(bytes.Length!=other.patchSize||UpdateFormat.Hex(bytes)!=other.patchSha256)throw new InvalidDataException("另一路更新的增量包校验失败。");
            list.Add(patch);
        }
        if(b.code!=""){
            string starter=Path.Combine(b.folder,(desktop?"SpireModDesk-Desktop-Starter-":"SpireModDesk-Starter-")+other.version+".zip");
            var ticket=UpdateFormat.TicketBytes(b.code);
            UpdateFormat.ReadTicket(ticket);
            if(!UpdateFormat.FileData(starter,UpdateFormat.MaxArchive).SequenceEqual(Full(image,ticket)))
                throw new InvalidDataException("另一路首次安装包或更新源不匹配。请在同一目录使用相同地址重新生成。");
            if(desktop)b.playerPack=starter;
            list.Add(starter);
        }
        list.Add(main);
        b.files=list.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return true;
    }
    internal static BuiltRelease Generate(ReleaseJob job,Action<string> info){
        info("正在核对版本和发布公钥…");
        byte[] image=UpdateFormat.FileData(job.program,UpdateFormat.MaxApp);
        bool desktop;
        var v=InspectKind(job.program,image,out desktop);
        var product=desktop?UpdateFormat.DesktopProduct:UpdateFormat.Product;
        string note=(job.notes??"").Trim().Replace("\r\n","\n");
        if(note.Length<1||note.Length>4000)throw new InvalidDataException("请填写 1 到 4000 字的更新说明。");
        string source=UpdateFormat.NormalizeSource(job.source),mirror=UpdateFormat.NormalizeSource(job.mirror);
        if(source==""&&mirror!="")throw new InvalidDataException("填写备用地址前请先设置主地址。");
        string folder=Path.GetFullPath(job.folder);
        ValidateFolder(folder);
        var main=Path.Combine(folder,desktop?UpdateFormat.DesktopManifest:UpdateFormat.LegacyManifest);
        var files=new List<string>();
        using(var guard=new FileStream(Path.Combine(folder,".SpireModDesk.build.lock"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose))
        using(var key=PublisherKeys.OpenMatching(UpdateFormat.PublicKey)){
            byte[] ticket=source==""?null:Ticket(source,mirror,key);
            var old=File.Exists(main)?UpdateFormat.ReadFor(UpdateFormat.FileData(main,UpdateFormat.MaxFeed),product):null;
            var r=new UpdateRelease{product=product,version=v,notes=note,size=image.Length,sha256=UpdateFormat.Hex(image),date=DateTime.UtcNow.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)};
            if(old!=null&&old.version!=v&&!UpdateFormat.Newer(v,old.version))throw new InvalidDataException("发版目录已有更新版本，已阻止降级。");
            if(old!=null&&old.version==v&&old.sha256!=r.sha256)
                throw new InvalidDataException("此版本号已用于另一份程序。请提高版本号后重新编译。");
            byte[] before=null,patch=null,manifest=null,full=null;
            if(old!=null&&old.version==v){
                if(old.notes!=note)throw new InvalidDataException("该版本已有签名清单，请保持原说明或使用新的版本号。");
                r=old;
                full=UpdateFormat.FileData(Path.Combine(folder,r.FullName),UpdateFormat.MaxArchive);
                CheckFileNameEncoding(full);
                if(r.patchSize>0){
                    patch=UpdateFormat.FileData(Path.Combine(folder,r.PatchName),UpdateFormat.MaxArchive);
                    if(UpdateFormat.Hex(patch)!=r.patchSha256)throw new IOException("之前的增量包已损坏。");
                }
                manifest=UpdateFormat.FileData(main,UpdateFormat.MaxFeed);
            }else{
                info("正在压缩完整更新包…");
                full=Full(image,null);r.fullSize=full.Length;r.fullSha256=UpdateFormat.Hex(full);
                string from="";
                if(!String.IsNullOrWhiteSpace(job.previous)){
                    before=UpdateFormat.FileData(job.previous,UpdateFormat.MaxApp);
                    bool wasDesktop;
                    from=InspectKind(job.previous,before,out wasDesktop);
                    if(wasDesktop!=desktop)throw new InvalidDataException("增量包只能在相同版本类型之间生成。首次发布完整版时请将旧版留空。");
                    if(!UpdateFormat.Newer(v,from))throw new InvalidDataException("旧版必须低于本次版本。首次发版请将旧版留空。");
                }else if(old!=null){
                    before=UpdateFormat.Unpack(UpdateFormat.FileData(Path.Combine(folder,old.FullName),UpdateFormat.MaxArchive),old);
                    from=old.version;
                }
                if(before!=null){
                    info("正在计算差量并模拟玩家更新…");
                    var delta=Delta(before,image);
                    if(delta.Length+512<full.Length){
                        patch=delta;r.fromSha256=UpdateFormat.Hex(before);r.fromVersion=from;
                        r.patchSize=patch.Length;r.patchSha256=UpdateFormat.Hex(patch);
                        if(!UpdateFormat.Patch(before,patch,r).SequenceEqual(image))throw new InvalidDataException("增量自检不通过。");
                    }
                }
                manifest=Sign(r,UpdateFormat.SignRelease,key);
            }
            var parsed=UpdateFormat.ReadFor(manifest,product);
            if(!image.SequenceEqual(UpdateFormat.Unpack(full,parsed)))throw new InvalidDataException("完整包回读不一致。");
            info("正在核对签名并写入发行目录…");
            var fullPath=Path.Combine(folder,r.FullName);
            PutIfNew(fullPath,full);files.Add(fullPath);
            if(patch!=null){
                var patchPath=Path.Combine(folder,r.PatchName);
                PutIfNew(patchPath,patch);files.Add(patchPath);
            }
            string invite="",player=fullPath;
            if(ticket!=null){
                invite=UpdateFormat.Code(ticket);
                UpdateFormat.AtomicFile(Path.Combine(folder,UpdateFormat.TicketName),ticket);
                player=Path.Combine(folder,(desktop?"SpireModDesk-Desktop-Starter-":"SpireModDesk-Starter-")+v+".zip");
                UpdateFormat.AtomicFile(player,Full(image,ticket));
                files.Add(player);
            }
            // Commit only after all versioned payloads have been written and read back.
            if(UpdateFormat.Hex(UpdateFormat.FileData(fullPath,UpdateFormat.MaxArchive))!=r.fullSha256)throw new IOException("发布后完整包校验失败。");
            if(patch!=null&&UpdateFormat.Hex(UpdateFormat.FileData(Path.Combine(folder,r.PatchName),UpdateFormat.MaxArchive))!=r.patchSha256)throw new IOException("发布后增量包校验失败。");
            UpdateFormat.AtomicFile(main,manifest);files.Add(main);
            return new BuiltRelease{source=source,mirror=mirror,release=r,folder=folder,files=files.ToArray(),code=invite,playerPack=player};
        }
    }
}
