using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Map=System.Collections.Generic.Dictionary<string,object>;
[assembly:AssemblyTitle("阿九的尖塔Mod管理器")]
[assembly:AssemblyCompany("阿九")]
#if LOCAL_ONLY
[assembly:AssemblyProduct("阿九的尖塔Mod管理器（本地模式）")]
#else
[assembly:AssemblyProduct("阿九的尖塔Mod管理器")]
#endif


static class Entry {
    static ManagerUpdate updates;
    internal static ManagerUpdate Updates{
        get{
            if(updates==null)updates=new ManagerUpdate(ExecutionSafety.ProgramPath,Home);
            return updates;
        }
    }
    internal static string DisplayVersion{
        get{
            string v=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            var parts=new Version(v);
            return "v"+parts.Major+"."+parts.Minor;
        }
    }
    public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SpireModDesk");
    public static byte[] Resource(string name){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var data=new MemoryStream()){stream.CopyTo(data);return data.ToArray();}
    }
    public static string Asset(string name){return System.Text.Encoding.UTF8.GetString(Resource(name));}
#if !FULL_DESKTOP
    static readonly Dictionary<string,Assembly> WebComponents=new Dictionary<string,Assembly>(StringComparer.OrdinalIgnoreCase);
    static Assembly Resolve(object sender, ResolveEventArgs e){
        string n=new AssemblyName(e.Name).Name;
        if(n=="Microsoft.Web.WebView2.Core"||n=="Microsoft.Web.WebView2.WinForms")
        {
            lock(WebComponents){
                Assembly assembly;
                if(!WebComponents.TryGetValue(n,out assembly))
                    WebComponents[n]=assembly=Assembly.Load(Resource(n+".dll"));
                return assembly;
            }
        }
        return null;
    }
#endif
    static string activeLoader;
    public static string Lib {get{return activeLoader??Path.Combine(Home,"Runtime",StartupStorage.WebVersion);}}
    [STAThread]
    public static void Main(string[] args){
#if FULL_DESKTOP
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
#endif
        if(LocationDialog.StopIfBlocked(args))return;
#if !FULL_DESKTOP
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
#else
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
#endif
        StartupAudit.Begin(args);
        UpdateSource.UseModernTls();
        try{
            Home=StartupStorage.ChooseHome(Home);
            SteamAppIdGuard.Prepare(Home);
            int exitCode;
            if(!StartupAudit.LocalOnly&&UpdateSwap.HandleArgs(args,out exitCode)){Environment.ExitCode=exitCode;return;}
            bool owns;
            using(var m=new Mutex(true,@"Local\SpireModDesk_v1",out owns)){
                if(!owns){MessageBox.Show(UiLanguage.T("管理器已经打开，请切换到现有窗口。"),"阿九的尖塔Mod管理器");return;}
                if(!StartupAudit.LocalOnly&&UpdateSwap.HealthId==""){
                    UpdateSwap.CleanupPrevious();
                    if(Updates.ShouldAutoStart()){
                        try{Updates.Install();return;}
                        catch(Exception e){Updates.Fail(ManagerUpdate.ErrorText(e,"管理器未能更新，已保留原版本。"));}
                    }
                }
                activeLoader=StartupStorage.Loader(Resource("WebView2Loader.dll"),Lib,StartupStorage.PrivateAreas(Home,false));
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Run();GC.KeepAlive(m);
            }
        }catch(Exception ex){if(UpdateSwap.HealthId!=""||args.Length>0&&args[0]=="--apply-manager-update"){Environment.ExitCode=24;return;}MessageBox.Show(UiLanguage.T(ex.Message),"阿九的尖塔Mod管理器",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    static void Run(){Application.Run(new DeskWindow());}
}
// Only interface language is stored here. No game or playset data is rewritten.
static class UiLanguage {
    static readonly string[] Codes={"zh","en","ja"};
    static string Setting {get{return Path.Combine(Entry.Home,"language.txt");}}
    static int Selection;
    static readonly Dictionary<string,string[]> Words=new Dictionary<string,string[]>(StringComparer.Ordinal);
    static UiLanguage(){
        try{
            if(File.Exists(Setting)&&new FileInfo(Setting).Length<32)
                Selection=Math.Max(0,Array.IndexOf(Codes,File.ReadAllText(Setting).Trim()));
        }catch{Selection=0;}
        foreach(var row in Entry.Asset("locales.tsv").Split('\n')){
            var parts=row.TrimEnd('\r').Split('\t');
            if(parts.Length==3)Words.Add(parts[0],parts);
        }
    }
    public static string Current{get{return Codes[Selection];}}
    public static string T(string value){
        string[] parts;
        return Selection>0&&Words.TryGetValue(value,out parts)?parts[Selection]:value;
    }
    public static string Save(string code){
        int next=Array.IndexOf(Codes,code);
        if(next<0)throw new InvalidDataException("Unknown language");
        if(Selection==next)return code;
        var temp=Setting+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Entry.Home);
            File.WriteAllText(temp,code,System.Text.Encoding.ASCII);
            if(File.Exists(Setting))File.Replace(temp,Setting,null);
            else File.Move(temp,Setting);
        }catch{
            try{File.Delete(temp);}catch{}
            throw new IOException("语言设置未保存，请检查管理器数据目录权限。");
        }
        Selection=next;
        return code;
    }
}

partial class DeskWindow:Form {
    WebView2 view=new WebView2();
    Desk desk=new Desk();
    bool busy,changed,autoApply,preparingClose;
    bool coverBusy,updateBusy,handoff;
    CancellationTokenSource updateCancel;
    async Task UpdateMessage(string id,string op,Map a){
        if(op=="managerReady"){UpdateSwap.ConfirmStartup();Reply(id,true,null);return;}
        if(op=="managerCancel"){if(updateCancel!=null)updateCancel.Cancel();Reply(id,true,null);return;}
        if(updateBusy){Reply(id,null,"管理器更新正在进行，请稍候。");return;}
        var updates=Entry.Updates;
        if(updates.ManagedBy!=""&&op!="managerStatus"&&op!="managerNoted"){
            Reply(id,null,"请在独立目录运行管理器后再更新。");return;
        }
        if(op=="managerFolder"){
            using(var picker=new FolderBrowserDialog{Description=UiLanguage.T("请选择发版文件所在的本地或同步盘目录。"),ShowNewFolderButton=false}){
                if(picker.ShowDialog(this)!=DialogResult.OK){Reply(id,null,null);return;}
                string selected=picker.SelectedPath;
                try{Reply(id,updates.PreviewFolder(selected),null);}
                catch(Exception ex){Reply(id,null,ManagerUpdate.ErrorText(ex,"无法载入更新设置，请重新连接更新源。"));}
                return;
            }
        }
        if(op=="managerInstall"){
            if(changed){Reply(id,null,"请先保存加载顺序，再重启更新。");return;}
            if(busy||handoff){Reply(id,null,"上一项操作还未完成，请稍后再试。");return;}
            if(a==null||!a.ContainsKey("confirm")||!Object.Equals(a["confirm"],true)){
                Reply(id,null,"请在更新页确认安装。");return;
            }
            busy=true;
            try{
                await StopSubscriptionWatch();updates.Install();handoff=true;Reply(id,true,null);
            }catch(Exception ex){Reply(id,null,ManagerUpdate.ErrorText(ex,"无法启动更新助手，已保留当前版本。"));}
            finally{busy=false;}
            if(handoff)Close();return;
        }
        updateBusy=true;
        using(var cancel=new CancellationTokenSource()){
            updateCancel=cancel;
            try{
                var progress=new Progress<object>(p=>{if(!IsDisposed&&!Disposing)Reply("managerProgress",p,null);});
                updates.Progress=(s,n,total)=>((IProgress<object>)progress).Report(new {label=s,bytes=n,total=total});
                var result=await Task.Run(()=>updates.SyncAction(op,a,cancel.Token));
                if(!IsDisposed&&!Disposing)Reply(id,result,null);
            }catch(Exception ex){
                Reply(id,null,ManagerUpdate.ErrorText(ex,"管理器未能更新，已保留原版本。"));
            }finally{
                updateCancel=null;updates.Progress=delegate{};updateBusy=false;
            }
        }
    }
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    public DeskWindow(){
        Text="阿九的尖塔Mod管理器"+(StartupAudit.LocalOnly?" · "+UiLanguage.T("本地模式"):"");
        var observe=new System.Windows.Forms.Timer{Interval=1200};
        int samples=0;
        observe.Tick+=delegate{
            StartupAudit.Observe();if(++samples>=500)observe.Stop();
        };
        Shown+=delegate{observe.Start();};
        FormClosed+=delegate{observe.Dispose();};
        desk.Translate=UiLanguage.T;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);StartPosition=FormStartPosition.CenterScreen;
        var bounds=Screen.FromPoint(Cursor.Position).WorkingArea;
        double scale;
        using(Graphics g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96d;
        Size=new Size(Math.Min((int)(1536*scale),bounds.Width-38),Math.Min((int)(954*scale),bounds.Height-32));
        MinimumSize=new Size(Math.Min((int)(1010*scale),bounds.Width-12),Math.Min((int)(640*scale),bounds.Height-16));
        if(Width<1250*scale||Height<735*scale)WindowState=FormWindowState.Maximized;
        BackColor=Color.FromArgb(23,18,19);view.DefaultBackgroundColor=BackColor;
        view.Dock=DockStyle.Fill;Controls.Add(view);Shown+=Setup;
        desk.Progress=s=>{
            if(IsDisposed||!IsHandleCreated)return;
            BeginInvoke(new Action(()=>Reply("progress",s,null)));
        };
        FormClosed+=delegate{if(endSubscriptionWatch!=null)endSubscriptionWatch.Cancel();if(updateCancel!=null)updateCancel.Cancel();desk.CloseWorkshop();desk.CloseStudio();};
        FormClosing+=delegate(object s,FormClosingEventArgs e){
            if(handoff||e.CloseReason!=CloseReason.UserClosing)return;
            if(changed&&autoApply&&view.CoreWebView2!=null){
                e.Cancel=true;
                if(!preparingClose){
                    preparingClose=true;
                    Reply("flushOnClose",true,null);
                }
                return;
            }
            if(busy){e.Cancel=true;return;}
            if(changed)e.Cancel=MessageBox.Show(this,UiLanguage.T("仍有未保存的调整。确定放弃这些调整并退出吗？"),UiLanguage.T("关闭管理器"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
        };
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        try{int on=1;DwmSetWindowAttribute(Handle,20,ref on,4);int col=0x161318;DwmSetWindowAttribute(Handle,35,ref col,4);}catch{}
    }
    async void Setup(object sender,EventArgs args){
        try{
            var env=await BrowserStartup.Start(view,Entry.Lib,Path.Combine(Entry.Home,"WebView"),StartupStorage.PrivateAreas(Entry.Home,false));
            CoreWebView2 core=view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.Settings.IsZoomControlEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsStatusBarEnabled=false;
            view.AllowExternalDrop=false;
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            bool initial=true;
            core.NavigationStarting+=(s,e)=>{e.Cancel=!initial;initial=false;};
            core.WebMessageReceived+=Message;
            var html=Entry.Asset("ui.html").Replace("Mod Manager v1.0","Mod Manager "+Entry.DisplayVersion).Replace("@css",Entry.Asset("style.css")+"\n"+Entry.Asset("Theme.css")+"\n"+Entry.Asset("ManagerUpdate.css")+"\n"+Entry.Asset("WorkshopSync.css")+"\n"+Entry.Asset("ModDesk.css")+"\n"+Entry.Asset("Guide.css"))
                .Replace("@script","'use strict';\nconst DESK_LOCALE='"+UiLanguage.Current+"', MANAGER_VERSION='"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3)+"', DESK_WORDS="+Json().Serialize(Entry.Asset("locales.tsv"))+";\n"+Entry.Asset("Language.js")+"\n"+Entry.Asset("app.js")+"\n"+Entry.Asset("AutoApply.js")+"\n"+Entry.Asset("Profiles.js")+"\n"+Entry.Asset("Tools.js")+"\n"+Entry.Asset("Workspace.js")+"\n"+Entry.Asset("Creator.js")+"\n"+Entry.Asset("Advanced.js")+"\n"+Entry.Asset("Gallery.js")+"\n"+Entry.Asset("Coop.js")+"\n"+Entry.Asset("Duplicates.js")+"\n"+Entry.Asset("ManagerUpdate.js")+"\n"+Entry.Asset("StartupAudit.js")+"\n"+Entry.Asset("WorkshopSync.js")+"\n"+Entry.Asset("Compatibility.js")+"\n"+Entry.Asset("ModDrag.js")+"\n"+Entry.Asset("Guide.js")+"\nboot();");
            const string local="https://assets.spire.invalid/";
            var images=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            foreach(var res in new[]{"sky.jpg","logo.png","plush.png","shy.png","fierce.png"}){
                images[local+res]=Entry.Resource(res);
                string type=res.EndsWith("jpg")?"jpeg":"png";
                html=html.Replace("data:image/"+type+";base64,@"+Path.GetFileNameWithoutExtension(res),local+res);
            }
            var guide=Assembly.GetExecutingAssembly().GetManifestResourceNames()
                .Where(n=>n.StartsWith("guide-",StringComparison.Ordinal)&&n.EndsWith(".png",StringComparison.Ordinal))
                .ToDictionary(n=>local+n,n=>n,StringComparer.Ordinal);
            core.AddWebResourceRequestedFilter(local+"*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(s,e)=>{
                byte[] image;
                string shot;
                if(guide.TryGetValue(e.Request.Uri,out shot)){
                    var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(shot);
                    e.Response=env.CreateWebResourceResponse(stream,200,"OK","Content-Type: image/png\r\nCache-Control: no-store");
                }else if(images.TryGetValue(e.Request.Uri,out image)){
                    string type=e.Request.Uri.EndsWith("jpg")?"image/jpeg":"image/png";
                    e.Response=env.CreateWebResourceResponse(new MemoryStream(image,false),200,"OK","Content-Type: "+type+"\r\nCache-Control: no-store");
                }else e.Response=env.CreateWebResourceResponse(null,404,"Not Found","");
            };
            view.SizeChanged+=delegate{FitWindow();};
            FitWindow();
            core.NavigateToString(html);
        }catch(Exception ex){
            if(UpdateSwap.HealthId!=""){Close();return;}
#if WEBVIEW_INSTALLER
            if(!StartupAudit.LocalOnly&&OfferRuntime(ex)){Close();return;}
#endif
            MessageBox.Show(this,BrowserStartup.Explain(ex,UiLanguage.T),Text);
            Close();
        }
    }
#if WEBVIEW_INSTALLER
    bool OfferRuntime(Exception error){
        for(Exception e=error;e!=null;e=e.InnerException){
            if(!(e is WebView2RuntimeNotFoundException))continue;
            if(MessageBox.Show(this,UiLanguage.T("此电脑缺少 Microsoft Edge WebView2。现在运行微软安装助手吗？需要联网，安装完成后请重新打开管理器。"),
                 Text,MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return true;
            try{
                var setup=Entry.Resource("MicrosoftEdgeWebview2Setup.exe");
                string folder=Path.Combine(Entry.Home,"Runtime","WebViewSetup");
                UpdateFormat.CheckParents(folder);Directory.CreateDirectory(folder);
                string target=Path.Combine(folder,"MicrosoftEdgeWebview2Setup.exe");
                if(!File.Exists(target))UpdateFormat.CreateFile(target,setup);
                using(var read=File.OpenRead(target)){
                    if(!UpdateFormat.FileData(target,setup.Length).SequenceEqual(setup)||
                       UpdateFormat.Hex(setup)!="aa0d34bc63ae42c4f6164c2ee6ecfdf573004a2d073234ef23394a8d8ada2577")
                        throw new InvalidDataException();
                    using(var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{
                        FileName=target,WorkingDirectory=folder,UseShellExecute=true
                    }))return p!=null;
                }
            }catch{return false;}
        }
        return false;
    }
#endif
    void FitWindow(){
        if(view.CoreWebView2==null||view.Width<200||view.Height<200||WindowState==FormWindowState.Minimized)return;
        using(var g=view.CreateGraphics()){
            double scale=g.DpiX/96.0;
            var fit=Math.Max(.48,Math.Min(1,Math.Min(view.Width/(scale*982),view.Height/(scale*582))));
            if(Math.Abs(view.ZoomFactor-fit)>.005)view.ZoomFactor=fit;
        }
    }
    static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64*1024*1024,RecursionLimit=65};}
    bool infoBusy;
    async void Message(object sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(e.Source!="about:blank")return;
        string id="";
        try{
            var request=Json().DeserializeObject(e.WebMessageAsJson) as Map;
            id=(string)request["id"];string op=(string)request["op"];var a=request["data"] as Map;
            if(op=="startupAudit"){Reply(id,StartupAudit.Snapshot(),null);return;}
            if(op=="managerLocation"){
                using(var dialog=new LocationDialog(ExecutionSafety.Current()))dialog.ShowDialog(this);
                Reply(id,true,null);return;
            }
            if(op=="steamPermissionCheck"){
                StartupAudit.RequireOnline();
                if(busy||handoff||subscriptionWatch!=null){Reply(id,null,"上一项操作还未完成，请稍后再试。");return;}
                var checks=await Task.Run(()=>SteamAccess.Diagnose());Reply(id,checks,null);return;
            }
            StartupAudit.Check(op);
            if(op=="workshopInfo"){
                if(infoBusy){Reply(id,null,"上一项操作还未完成，请稍后再试。");return;}
                infoBusy=true;
                try{
                    bool cached=a.ContainsKey("allowCache")&&Object.Equals(a["allowCache"],true);
                    var result=await Task.Run(()=>Workshop.Info(a["ids"] as object[],cached));
                    Reply(id,result,null);
                }finally{infoBusy=false;}
                return;
            }
            if(op=="gameStatus"){
                var status=await Task.Run(()=>Desk.Running());
                Reply(id,status,null);return;
            }
            if(op=="workshopCheck"||op=="workshopStop"||op=="workshopDisk"){await WorkshopMessage(id,op,a);return;}
            if(op.StartsWith("manager",StringComparison.Ordinal)){await UpdateMessage(id,op,a);return;}
            if(op=="license"){
                var terms=Entry.Asset("THIRD-PARTY.txt");
#if FULL_DESKTOP
                terms+="\n\nMicrosoft .NET\n"+Entry.Asset("Core-LICENSE.TXT")+"\n"+Entry.Asset("Core-THIRD-PARTY-NOTICES.TXT")+
                       "\n\nMicrosoft Windows Desktop\n"+Entry.Asset("Desktop-LICENSE");
#endif
                Reply(id,terms,null);return;
            }
            if(op=="language"){Reply(id,UiLanguage.Save((string)a["code"]),null);return;}
            if(op=="dirty"){changed=(bool)a["value"];autoApply=a.ContainsKey("auto")&&Object.Equals(a["auto"],true);return;}
            if(op=="closeReady"){
                if(!preparingClose)return;
                preparingClose=false;
                if(!busy&&!changed&&Object.Equals(a["ready"],true))BeginInvoke(new Action(Close));
                return;
            }
            if(op=="covers"){
                if(coverBusy){Reply(id,null,"正在更新工坊封面，请稍候。");return;}
                coverBusy=true;
                try{
                    var progress=new Progress<int[]>(n=>{if(!Disposing&&!IsDisposed)Reply("coversProgress",n,null);});
                    var fetch=desk.CoverJob(a,(n,total)=>((IProgress<int[]>)progress).Report(new int[]{n,total}));
                    var result=await Task.Run(fetch);
                    if(!IsDisposed&&!Disposing)Reply(id,result,null);
                }finally{coverBusy=false;}
                return;
            }
            if(busy){Reply(id,null,"上一项操作还未完成，请稍后再试。");return;}
            busy=true;
            try{
                if(sessionRequired.Contains(op))await StopSubscriptionWatch();
                object result;
                if(op=="previewPicker"){
                    var read=desk.PickPreview(this);
                    result=read==null?null:await Task.Run(read);
                }
                else if(op=="authorZipPicker"||op=="sourcePicker"||op=="coverPicker"||op=="folderPicker"||op=="zipPicker"||op=="browse"||op=="import"||op=="export"||op=="open"||op=="launch"||op=="copy"||op=="paste")result=desk.Interactive(this,op,a);
                else result=await Task.Run(()=>desk.Action(op,a));
                Reply(id,result,null);
            }finally{busy=false;}
        }catch(PublishIssue ex){
            Reply(id,new {stage=ex.Stage,createdId=ex.NewId},ex.InnerException.Message);
        }catch(Exception ex){Reply(id,null,ex.Message);}
    }
    void Reply(string id,object result,string error){
        if(!IsDisposed && !Disposing && !view.IsDisposed && view.CoreWebView2!=null)view.CoreWebView2.PostWebMessageAsJson(Json().Serialize(new {id=id,data=result,error=error}));
    }
}
