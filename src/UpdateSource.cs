using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

// An update source is either selected in the Windows folder dialog or authenticated by an author ticket.
// Network resources are public. This reader never uses Steam credentials, cookies or auth headers.
sealed class UpdateSource {
    internal readonly string Address;
    internal readonly bool Local;
    internal string SelectedTag="";
    internal UpdateSource(string address,bool local){
        Local=local;Address=local?Path.GetFullPath(address):UpdateFormat.NormalizeSource(address);
    }
    internal static bool IsGitHub(string address){return address.StartsWith("https://github.com/",StringComparison.Ordinal);}
    internal static bool IsGitee(string address){return address.StartsWith("https://gitee.com/",StringComparison.Ordinal);}
    internal string ApiAddress(){
        if(IsGitHub(Address))return "https://api.github.com/repos/"+Address.Substring("https://github.com/".Length)+"/releases/latest";
        if(IsGitee(Address))return "https://gitee.com/api/v5/repos/"+Address.Substring("https://gitee.com/".Length)+"/releases/latest";
        return "";
    }
    internal string AssetLocation(string name,string version){
        if(!Regex.IsMatch(name,@"\ASpireModDesk[A-Za-z0-9.-]{1,100}\z"))throw new InvalidDataException("管理器更新清单不完整或不适用于此版本。");
        if(Local)return Path.Combine(Address,name);
        if(ApiAddress()=="")return Address+"/"+name;
        string tag=SelectedTag;
        if(tag==""&&version!=""&&UpdateFormat.IsVersion(version))tag="v"+version;
        if(tag==""&&IsGitHub(Address))return Address+"/releases/latest/download/"+name;
        if(!UpdateFormat.IsVersion(tag.StartsWith("v")?tag.Substring(1):tag))throw new InvalidDataException("发行标签不是有效的管理器版本。");
        return Address+"/releases/download/"+tag+"/"+name;
    }
    internal static string ReadTag(byte[] raw){
        try{
            var j=UpdateFormat.Json();j.MaxJsonLength=1024*1024;j.RecursionLimit=25;
            var data=j.DeserializeObject(UpdateFormat.Utf8.GetString(raw)) as Map;
            if(data==null||!data.ContainsKey("tag_name")||data.ContainsKey("draft")&&Object.Equals(data["draft"],true)||
               data.ContainsKey("prerelease")&&Object.Equals(data["prerelease"],true))throw new InvalidDataException();
            string v=data["tag_name"] as string;
            if(!String.IsNullOrEmpty(v)&&UpdateFormat.IsVersion(v.StartsWith("v")?v.Substring(1):v))return v;
        }catch{}
        throw new InvalidDataException("发行标签不是有效的管理器版本。");
    }
    internal static bool RedirectAllowed(Uri original,Uri target){
        if(target==null||target.Scheme!="https"||!target.IsDefaultPort||target.IsLoopback||target.HostNameType!=UriHostNameType.Dns||target.UserInfo!=""||target.Fragment!="")return false;
        var h=target.IdnHost.ToLowerInvariant();
        if(h==original.IdnHost.ToLowerInvariant())return true;
        if(original.Host=="github.com")return h.EndsWith(".githubusercontent.com",StringComparison.Ordinal)||h=="github-releases.githubusercontent.com";
        if(original.Host=="gitee.com")return h.EndsWith(".gitee.com",StringComparison.Ordinal)||h.EndsWith(".giteeusercontent.com",StringComparison.Ordinal)||h.EndsWith(".giteeusercontent.cn",StringComparison.Ordinal)||h.EndsWith(".gitee.cn",StringComparison.Ordinal)||h.EndsWith(".aliyuncs.com",StringComparison.Ordinal);
        return false;
    }
    static byte[] ReadBounded(Stream s,int limit,long length,CancellationToken ct,Action<int,int> progress){
        if(length>limit||length==0)throw new InvalidDataException("找不到更新文件或大小不正确。");
        using(var ms=new MemoryStream()){
            var buffer=new byte[65536];int n,percent=-1;
            while(true){
                ct.ThrowIfCancellationRequested();
                n=s.Read(buffer,0,Math.Min(buffer.Length,limit+1-(int)ms.Length));
                if(n<=0)break;
                if(ms.Length+n>limit)throw new InvalidDataException("找不到更新文件或大小不正确。");
                ms.Write(buffer,0,n);
                int p=(int)(ms.Length*100/limit);
                if(p!=percent&&progress!=null){progress((int)ms.Length,limit);percent=p;}
            }
            ct.ThrowIfCancellationRequested();
            if(ms.Length==0||length>=0&&ms.Length!=length)throw new InvalidDataException("更新下载中断，原版本已保留。");
            return ms.ToArray();
        }
    }
    internal static void UseModernTls(){
        // Legacy framework applications can default to SSL3 and TLS 1.0, even on new Windows.
        // A zero value already delegates protocol selection to Windows.
        if((int)ServicePointManager.SecurityProtocol!=0)
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
    }
    internal static byte[] Remote(string url,int limit,CancellationToken ct,Action<int,int> progress){
        UseModernTls();
        Uri current=new Uri(url),origin=current;
        if(!RedirectAllowed(origin,origin))throw new IOException("更新地址或跳转地址不受支持。");
        for(int hop=0;hop<5;hop++){
            ct.ThrowIfCancellationRequested();
            var req=(HttpWebRequest)WebRequest.Create(current);
            req.AllowAutoRedirect=false;
            req.UserAgent="SpireModDesk-Updater/1";
            req.Timeout=req.ReadWriteTimeout=progress==null?9000:24000;
            req.UseDefaultCredentials=false;req.CookieContainer=null;
            req.AutomaticDecompression=DecompressionMethods.None;
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var cancel=ct.Register(req.Abort))
            using(var timer=new Timer(s=>req.Abort(),null,progress==null?12000:Math.Min(1800000,150000+(limit/65536)*1000),Timeout.Infinite))
            try{
                using(var res=(HttpWebResponse)req.GetResponse()){
                    int status=(int)res.StatusCode;
                    if(status==301||status==302||status==303||status==307||status==308){
                        Uri next;
                        if(String.IsNullOrWhiteSpace(res.Headers["Location"])||!Uri.TryCreate(current,res.Headers["Location"],out next)||!RedirectAllowed(origin,next))
                            throw new IOException("更新地址或跳转地址不受支持。");
                        current=next;continue;
                    }
                    if(status!=200)throw new IOException("更新源暂时无法访问，请稍后再试。");
                    using(var input=res.GetResponseStream())return ReadBounded(input,limit,res.ContentLength,ct,progress);
                }
            }catch(WebException e){
                var response=e.Response as HttpWebResponse;
                bool missing=response!=null&&(int)response.StatusCode==404;
                if(response!=null)response.Dispose();
                ct.ThrowIfCancellationRequested();
                throw new IOException(missing?"更新源还没有公开发行文件。":"更新源暂时无法访问，请稍后再试。");
            }
        }
        throw new InvalidDataException("更新地址或跳转地址不受支持。");
    }
    internal byte[] Get(string name,string version,int max,CancellationToken ct,Action<int,int> progress){
        ct.ThrowIfCancellationRequested();
        string path=AssetLocation(name,version);
        if(!Local)return Remote(path,max,ct,progress);
        UpdateFormat.CheckParents(Address);
        var f=new FileInfo(path);
        if(!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("请确认发版目录已同步完成，并且有更新清单和对应版本的文件。");
        using(var stream=f.OpenRead())return ReadBounded(stream,max,stream.Length,ct,progress);
    }
    internal UpdateRelease Read(CancellationToken ct,out byte[] manifest){
        if(!Local&&ApiAddress()!=""){
            try{SelectedTag=ReadTag(Remote(ApiAddress(),1024*1024,ct,null));}
            catch(IOException){if(!IsGitHub(Address))throw;SelectedTag="";}
        }
        manifest=Get(UpdateFormat.Manifest,"",UpdateFormat.MaxFeed,ct,null);
        var candidate=UpdateFormat.ReadRelease(manifest);
        if(SelectedTag!=""&&SelectedTag!=candidate.version&&SelectedTag!="v"+candidate.version)
            throw new InvalidDataException("发行标签与签名清单的版本不一致。");
        return candidate;
    }
}
