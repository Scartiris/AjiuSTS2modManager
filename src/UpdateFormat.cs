using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Collections.Generic;

// Common wire and file formats. Only the author program contains a signing routine.
sealed class UpdateEnvelope {
    public string body="",signature="";
}
sealed class UpdateTicket {
    public string product="",source="",mirror="";
}
sealed class UpdateRelease {
    public string product="",version="",date="",notes="";
    public string sha256="",fullSha256="",fromVersion="",fromSha256="",patchSha256="";
    public int size=0,fullSize=0,patchSize=0;
    internal bool IsDesktop {get{return product==UpdateFormat.DesktopProduct;}}
    internal string BaseName {get{return (IsDesktop?"SpireModDesk-Desktop-":"SpireModDesk-")+version;}}
    internal string FullName {get{return BaseName+".zip";}}
    internal string PatchName {get{return BaseName+"-from-"+fromVersion+".spdelta";}}
}
static class UpdateFormat {
    internal const int MaxFeed=65536,MaxTicket=8192,MaxApp=128*1024*1024,MaxArchive=MaxApp+131072;
    internal const string Product="SpireModDesk.windows-x64/1",AppName="阿九的尖塔Mod管理器";
    internal const string LegacyManifest="SpireModDesk.latest.json",DesktopManifest="SpireModDesk.desktop.json";
    internal const string DesktopProduct="SpireModDesk.desktop-x64/1";
#if FULL_DESKTOP
    internal const string Manifest=DesktopManifest,ClientProduct=DesktopProduct;
#else
    internal const string Manifest=LegacyManifest,ClientProduct=Product;
#endif
    internal const string TicketName="SpireModDesk.channel",Prefix="SMD1-";
    internal const string SignTicket="SpireModDesk/update-source/v1\n",SignRelease="SpireModDesk/windows-release/v1\n";
    internal static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    internal static string LoadPublic(){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("SpireUpdateKey.xml"))
        using(var r=new StreamReader(s,Utf8))return r.ReadToEnd().Trim();
    }
    internal static readonly string PublicKey=LoadPublic();
    internal static string KeyId {get{return Hex(Utf8.GetBytes(PublicKey)).Substring(0,16).ToUpperInvariant();}}
    internal static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=2*MaxFeed,RecursionLimit=8};}
    internal static string Hex(byte[] bytes){
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }
    internal static bool IsDigest(string value){return value!=null&&Regex.IsMatch(value,@"\A[a-f0-9]{64}\z");}
    internal static bool IsVersion(string value){
        if(value==null||!Regex.IsMatch(value,@"\A(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2}\z"))return false;
        Version v;return Version.TryParse(value,out v)&&v.Major<=65534&&v.Minor<=65534&&v.Build<=65534;
    }
    internal static bool Newer(string target,string current){return IsVersion(target)&&IsVersion(current)&&new Version(target)>new Version(current);}
    static T Verify<T>(byte[] data,string domain,int max){
        try{
            if(data==null||data.Length<100||data.Length>max)throw new InvalidDataException();
            var j=Json();
            var outer=j.Deserialize<UpdateEnvelope>(Utf8.GetString(data));
            if(outer==null||String.IsNullOrEmpty(outer.body)||outer.signature==null||outer.signature.Length!=512)throw new InvalidDataException();
            using(var key=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
               key.FromXmlString(PublicKey);
               if(!key.PublicOnly||key.KeySize!=3072||!key.VerifyData(Utf8.GetBytes(domain+outer.body),"SHA256",Convert.FromBase64String(outer.signature)))
                  throw new InvalidDataException();
            }
            return j.Deserialize<T>(outer.body);
        }
        catch(Exception){throw new InvalidDataException("阿九的更新签名未通过验证，已停止。");}
    }
    internal static UpdateRelease ReadRelease(byte[] raw){return ReadFor(raw,ClientProduct);}
    internal static UpdateRelease ReadFor(byte[] raw,string expectedProduct){
        var r=Verify<UpdateRelease>(raw,SignRelease,MaxFeed);
        DateTime dt;
        if(r==null||r.product!=expectedProduct||(r.product!=Product&&r.product!=DesktopProduct)||
           (!r.IsDesktop&&(r.size>48*1024*1024||r.fullSize>48*1024*1024+65536))||
           !IsVersion(r.version)||!IsDigest(r.sha256)||!IsDigest(r.fullSha256)||
           r.size<65536||r.size>MaxApp||r.fullSize<64||r.fullSize>MaxArchive||r.notes==null||r.notes.Length>4000||
           !DateTime.TryParseExact(r.date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out dt)||
           r.notes.Any(c=>Char.IsControl(c)&&c!='\n'&&c!='\r'&&c!='\t')||
           (r.patchSize!=0?(!Newer(r.version,r.fromVersion)||!IsDigest(r.fromSha256)||!IsDigest(r.patchSha256)||
                r.patchSize<16||r.patchSize>=r.fullSize):(r.fromVersion!=""||r.fromSha256!=""||r.patchSha256!="")))
            throw new InvalidDataException("管理器更新清单不完整或不适用于此版本。");
        return r;
    }
    internal static string NormalizeSource(string input){
        string s=(input??"").Trim().TrimEnd('/');
        if(s=="")return "";
        foreach(string manifest in new[]{LegacyManifest,DesktopManifest})
            if(s.EndsWith("/"+manifest,StringComparison.Ordinal))s=s.Substring(0,s.Length-manifest.Length-1).TrimEnd('/');
        Uri uri;
        if(s.Length>480||s.Contains("\\")||s.Any(Char.IsControl)||s.Contains("?")||s.Contains("#")||s.Contains("@")||
           !Uri.TryCreate(s,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.HostNameType!=UriHostNameType.Dns||
           uri.IsLoopback||!uri.IdnHost.Contains(".")||uri.IdnHost.EndsWith(".local",StringComparison.OrdinalIgnoreCase)||
           uri.UserInfo.Length!=0||uri.IdnHost.EndsWith(".")||Regex.IsMatch(s,@"(?i)(?:%2f|%5c|%2e|/\.{1,2}(?:/|$))"))
            throw new InvalidDataException("请使用公开 HTTPS 地址，不要含账号、令牌或查询参数。");
        string tail=uri.AbsolutePath.TrimEnd('/');
        if(uri.Host=="github.com"||uri.Host=="gitee.com"){
            tail=Regex.Replace(tail,@"/releases(?:/latest)?$","");
            if(tail.EndsWith(".git",StringComparison.Ordinal))tail=tail.Substring(0,tail.Length-4);
            if(!Regex.IsMatch(tail,@"\A/[0-9A-Za-z][0-9A-Za-z_-]{0,62}/[0-9A-Za-z_][0-9A-Za-z._-]{0,119}\z"))
                throw new InvalidDataException("请填写 GitHub 或 Gitee 的公开仓库主页。");
        }
        return "https://"+uri.IdnHost.ToLowerInvariant()+tail;
    }
    internal static UpdateTicket ReadTicket(byte[] bytes){
        var s=Verify<UpdateTicket>(bytes,SignTicket,MaxTicket);
        if(s==null||s.product!=Product||String.IsNullOrEmpty(s.source)||NormalizeSource(s.source)!=s.source||NormalizeSource(s.mirror)!=s.mirror||s.source==s.mirror)
            throw new InvalidDataException("无效的管理器更新码。");
        return s;
    }
    internal static string Code(byte[] b){return Prefix+Convert.ToBase64String(b).Replace('+','-').Replace('/','_').TrimEnd('=');}
    internal static byte[] TicketBytes(string code){
        try{
            if(code==null||code.Length>MaxTicket*2)throw new InvalidDataException();
            string value=Regex.Replace(code,@"\s+","");
            if(!value.StartsWith(Prefix,StringComparison.Ordinal))throw new InvalidDataException();
            var s=value.Substring(Prefix.Length).Replace('-','+').Replace('_','/');
            return Convert.FromBase64String(s.PadRight((s.Length+3)/4*4,'='));
        }catch{throw new InvalidDataException("请粘贴由作者提供的完整 SMD1- 更新码。");}
    }
    internal static void CheckParents(string path){
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("更新目录中有链接，请改用普通文件夹。");
    }
    internal static byte[] FileData(string path,int max){
        var f=new FileInfo(path);
        CheckParents(f.DirectoryName);
        if(!f.Exists||f.Length<1||f.Length>max||(f.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("找不到更新文件或大小不正确。");
        using(var src=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(src.Length!=f.Length)throw new IOException("更新文件正在变化，请稍后重试。");
            var b=new byte[(int)f.Length];Fill(src,b,0,b.Length);return b;
        }
    }
    internal static void Fill(Stream stream,byte[] b,int offset,int count){
        while(count>0){
            int n=stream.Read(b,offset,count);if(n<=0)throw new EndOfStreamException();
            offset+=n;count-=n;
        }
    }
    internal static void CreateFile(string dest,byte[] bytes){
        CheckParents(Path.GetDirectoryName(dest));
        using(var f=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            f.Write(bytes,0,bytes.Length);f.Flush(true);
        }
    }
    internal static void AtomicFile(string dest,byte[] bytes){
        var tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            CreateFile(tmp,bytes);
            if(File.Exists(dest)){
                if((File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException("更新目录中有链接，请改用普通文件夹。");
                File.Replace(tmp,dest,null);
            }else File.Move(tmp,dest);
        }finally{try{File.Delete(tmp);}catch{}}
    }
    // A self-contained .NET apphost is a native PE. Its assembly lives in the bundle.
    // Inspect the PE and bundle as data only. A signed release and SHA-256 are checked separately.
    static readonly byte[] BundleMarker={0x8b,0x12,0x02,0xb9,0x6a,0x61,0x20,0x38,0x72,0x7b,0x93,0x02,0x14,0xd7,0xa0,0x32,
        0x13,0xf5,0xb9,0xe6,0xef,0xae,0x33,0x18,0xee,0x3b,0x2d,0xce,0x24,0xb3,0x6a,0xae};
    static InvalidDataException WrongProgram(){return new InvalidDataException("请选择阿九的尖塔Mod管理器的正式 x64 程序。");}
    static string ReadName(BinaryReader r){
        int length=0;
        for(int shift=0;shift<=14;shift+=7){
            int b=r.ReadByte();length|=(b&127)<<shift;
            if(length>1024)throw WrongProgram();
            if(b<128){var block=r.ReadBytes(length);if(block.Length!=length)throw WrongProgram();return Utf8.GetString(block);}
        }
        throw WrongProgram();
    }
    internal static byte[] DesktopAssembly(byte[] image){
        if(image.Length<4096||image.Length>MaxApp||BitConverter.ToUInt16(image,0)!=0x5a4d)throw WrongProgram();
        int pe=BitConverter.ToInt32(image,60);
        if(pe<64||pe>image.Length-264||BitConverter.ToInt32(image,pe)!=0x4550||BitConverter.ToUInt16(image,pe+4)!=0x8664||
           BitConverter.ToUInt16(image,pe+24)!=0x20b)throw WrongProgram();
        if(BitConverter.ToUInt32(image,pe+24+112+14*8)!=0)return null;
        int at=8,end=Math.Min(image.Length-32,32*1024*1024);
        long offset=0;
        while(at<end){
            int start=Array.IndexOf(image,BundleMarker[0],at,end-at);if(start<0)break;
            at=start+1;
            int k=1;while(k<32&&image[start+k]==BundleMarker[k])k++;
            if(k==32){offset=BitConverter.ToInt64(image,start-8);break;}
        }
        if(offset<=at||offset>image.Length-64)throw WrongProgram();
        using(var stream=new MemoryStream(image,false))
        using(var r=new BinaryReader(stream,Utf8)){
            stream.Position=offset;
            if(r.ReadInt32()!=6||r.ReadInt32()!=0)throw WrongProgram();
            int count=r.ReadInt32();
            if(count<5||count>4096||ReadName(r)=="")throw WrongProgram();
            stream.Position+=40;
            byte[] entry=null;bool core=false,forms=false,view=false,config=false;
            for(int i=0;i<count;i++){
                long pos=r.ReadInt64(),size=r.ReadInt64(),compressed=r.ReadInt64();
                int type=r.ReadByte();string name=ReadName(r);
                if(pos<0||size<0||compressed<0||size>MaxApp||compressed>MaxApp||pos>offset-(compressed>0?compressed:size))throw WrongProgram();
                if(type==1&&name=="System.Private.CoreLib.dll")core=true;
                if(type==1&&name=="System.Windows.Forms.dll")forms=true;
                if(type==1&&name=="Microsoft.Web.WebView2.WinForms.dll")view=true;
                if(type==4&&name==AppName+".runtimeconfig.json")config=true;
                if(type!=1||name!=AppName+".dll")continue;
                if(entry!=null||size<1024||size>48*1024*1024)throw WrongProgram();
                entry=new byte[(int)size];
                if(compressed==0)Buffer.BlockCopy(image,(int)pos,entry,0,entry.Length);
                else using(var data=new MemoryStream(image,(int)pos,(int)compressed,false))
                using(var inflate=new DeflateStream(data,CompressionMode.Decompress)){
                    Fill(inflate,entry,0,entry.Length);if(inflate.ReadByte()!=-1)throw WrongProgram();
                }
            }
            if(!core||!forms||!view||!config||entry==null||entry[0]!=77||entry[1]!=90)throw WrongProgram();
            return entry;
        }
    }
    internal static string Identify(string path,byte[] image,out byte[] desktop){
        FileVersionInfo info=FileVersionInfo.GetVersionInfo(path);
        Version version;
        if(info.ProductName!=AppName||info.CompanyName!="阿九"||!Version.TryParse(info.FileVersion,out version)||
           version.Revision!=0||!IsVersion(version.ToString(3)))throw WrongProgram();
        desktop=DesktopAssembly(image);
        if(desktop==null&&AssemblyName.GetAssemblyName(path).Version!=version)throw WrongProgram();
        return version.ToString(3);
    }
    internal static string BinaryVersion(string path){
        byte[] desktop;return Identify(path,FileData(path,MaxApp),out desktop);
    }
    internal static void CheckNewFile(string path,UpdateRelease r){
        byte[] bytes=FileData(path,MaxApp);
        byte[] desktop;
        if(bytes.Length!=r.size||Hex(bytes)!=r.sha256||Identify(path,bytes,out desktop)!=r.version||(desktop!=null)!=r.IsDesktop)
            throw new InvalidDataException("新版程序校验失败，原版本已保留。");
    }
    internal static byte[] Unpack(byte[] data,UpdateRelease r){
        if(data.Length!=r.fullSize||Hex(data)!=r.fullSha256)throw new InvalidDataException("完整更新包校验失败，请稍后重试。");
        try{
            using(var zip=new ZipArchive(new MemoryStream(data,false),ZipArchiveMode.Read,false,Utf8)){
                if(zip.Entries.Count!=1||zip.Entries[0].FullName!=AppName+".exe"||zip.Entries[0].Length!=r.size)throw new InvalidDataException();
                byte[] b=new byte[r.size];
                using(var f=zip.Entries[0].Open()){Fill(f,b,0,b.Length);if(f.ReadByte()!=-1)throw new InvalidDataException();}
                if(Hex(b)!=r.sha256)throw new InvalidDataException();
                return b;
            }
        }catch{throw new InvalidDataException("完整更新包校验失败，请稍后重试。");}
    }
    // A patch contains only bounded literal runs and ranges from the exact prior executable.
    // Its digest is checked before decompression. The finished executable is verified independently.
    internal static byte[] Patch(byte[] before,byte[] patch,UpdateRelease release){
        if(patch.Length!=release.patchSize||release.patchSize<16||Hex(patch)!=release.patchSha256||Hex(before)!=release.fromSha256)
            throw new InvalidDataException("增量包不匹配，正在改用完整更新包。");
        try{
            using(var stream=new DeflateStream(new MemoryStream(patch,false),CompressionMode.Decompress))
            using(var r=new BinaryReader(stream)){
                if(r.ReadInt32()!=0x31444D53||r.ReadInt32()!=release.size)throw new InvalidDataException();
                byte[] data=new byte[release.size];int pos=0,runs=0;
                while(pos<data.Length){
                    int start=r.ReadInt32(),count=r.ReadInt32();
                    if(count<1||count>data.Length-pos||++runs>196608)throw new InvalidDataException();
                    if(start==-1)Fill(stream,data,pos,count);
                    else{
                        if(start<0||start>before.Length-count)throw new InvalidDataException();
                        Buffer.BlockCopy(before,start,data,pos,count);
                    }
                    pos+=count;
                }
                if(stream.ReadByte()!=-1||Hex(data)!=release.sha256)throw new InvalidDataException();
                return data;
            }
        }catch{throw new InvalidDataException("增量包不匹配，正在改用完整更新包。");}
    }
}
