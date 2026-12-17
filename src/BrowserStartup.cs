using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static class BrowserStartup
{
    internal static async Task<CoreWebView2Environment> Start(WebView2 view,string loader,string preferred,IEnumerable<string> roots)
    {
        CoreWebView2Environment.SetLoaderDllFolderPath(loader);
        Exception last=null;
        foreach(string folder in StartupStorage.ViewFolders(preferred,roots)){
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,folder);
                await view.EnsureCoreWebView2Async(env);
                return env;
            }catch(WebView2RuntimeNotFoundException){throw;}
            catch(Exception error){
                last=error.GetBaseException();
                if(view.IsDisposed||view.Disposing||view.CoreWebView2!=null)throw;
            }
        }
        throw new IOException("无法创建可用的 WebView2 用户缓存。请检查当前用户的应用数据目录和剩余空间。",last);
    }
    internal static string Explain(Exception ex,Func<string,string> translate){
        for(var e=ex;e!=null;e=e.InnerException)
            if(e is WebView2RuntimeNotFoundException)return translate("找不到 Microsoft Edge WebView2 运行时，请安装微软官方的常青版运行时。")+
               "\nhttps://developer.microsoft.com/microsoft-edge/webview2/";
        string cause=ex.GetBaseException().Message;
        return translate(ex.Message)+(cause==ex.Message?"":"\n"+cause);
    }
}
