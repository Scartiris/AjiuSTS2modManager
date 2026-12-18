using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Map=System.Collections.Generic.Dictionary<string,object>;
[assembly:AssemblyTitle("阿九·管理器发版助手")]
[assembly:AssemblyProduct("阿九·管理器发版助手")]
[assembly:AssemblyCompany("阿九")]
[assembly:AssemblyVersion("1.0.0.0")]

static class PublishDesk {
    static Assembly Resolve(object sender, ResolveEventArgs e){
        string n=new AssemblyName(e.Name).Name;
        if(n=="Microsoft.Web.WebView2.Core"||n=="Microsoft.Web.WebView2.WinForms")return Assembly.Load(Read(n+".dll"));
        return null;
    }
    internal static byte[] Read(string name){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var buf=new MemoryStream()){s.CopyTo(buf);return buf.ToArray();}
    }
    internal static string Text(string name){return UpdateFormat.Utf8.GetString(Read(name));}
    static string activeLoader;
    internal static string Lib {get{return activeLoader??Path.Combine(PublisherKeys.Root,"WebViewRuntime",StartupStorage.WebVersion);}}
    [STAThread]static int Main(){
        if(ExecutionSafety.Current().Blocked){MessageBox.Show("检测到低完整性。请将发版助手和管理器放入普通目录，再从该目录打开。","阿九·管理器发版助手",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 26;}
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
        try{
            activeLoader=StartupStorage.Loader(Read("WebView2Loader.dll"),Path.Combine(PublisherKeys.Root,"WebViewRuntime",StartupStorage.WebVersion),StartupStorage.PrivateAreas(PublisherKeys.Root,true));
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            ShowDesk();return 0;
        }catch(Exception e){MessageBox.Show(e.Message,"阿九·发版助手",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
    static void ShowDesk(){Application.Run(new ReleaseWindow());}
}
// This report concerns the executable publisher. The update channel uses its own key.
internal static class WindowsSignature {
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr owner,ref Guid action,ref Trust data);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileRef{public uint size;[MarshalAs(UnmanagedType.LPWStr)]public string path;public IntPtr handle,subject;}
    [StructLayout(LayoutKind.Sequential)]struct Trust{
        public uint size;public IntPtr callback,client;public uint ui,checks,choice;
        public IntPtr file;public uint state;public IntPtr data,url;public uint flags,context;public IntPtr settings;
    }
    internal static string Check(string path){
        var file=new FileRef{size=(uint)Marshal.SizeOf(typeof(FileRef)),path=path};
        var p=Marshal.AllocHGlobal((int)file.size);
        try{
            Marshal.StructureToPtr(file,p,false);
            try{
                var policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                var data=new Trust{size=(uint)Marshal.SizeOf(typeof(Trust)),ui=2,choice=1,file=p,flags=0x1000};
                int status=WinVerifyTrust(new IntPtr(-1),ref policy,ref data);
                return status==0?"verified":status==unchecked((int)0x800B0100)?"unsigned":"invalid";
            }finally{Marshal.DestroyStructure(p,typeof(FileRef));}
        }catch{return "invalid";}
        finally{Marshal.FreeHGlobal(p);}
    }
}
sealed class ReleaseWindow:Form {
    readonly WebView2 view=new WebView2();
    string active="",prior="",output="",previewHash="",priorHash="";
    bool busy;
    BuiltRelease last;
    Dictionary<string,string> lastDigests=new Dictionary<string,string>();
    const string Title="阿九·管理器发版助手";
    static string Preferences{get{return Path.Combine(PublisherKeys.Root,"release-settings.json");}}
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        try{int on=1;DwmSetWindowAttribute(Handle,20,ref on,4);int col=0x21171e;DwmSetWindowAttribute(Handle,35,ref col,4);}catch{}
    }
    public ReleaseWindow(){
        Text=Title;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var bounds=Screen.FromPoint(Cursor.Position).WorkingArea;
        double scale;using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96d;
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(27,19,25);view.DefaultBackgroundColor=BackColor;
        Size=new Size(Math.Min(bounds.Width-36,(int)(1100*scale)),Math.Min(bounds.Height-30,(int)(853*scale)));
        MinimumSize=new Size(Math.Min(bounds.Width-24,(int)(730*scale)),Math.Min(bounds.Height-16,(int)(546*scale)));
        view.Dock=DockStyle.Fill;Controls.Add(view);
        FormClosing+=(s,e)=>{if(busy&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        Shown+=Setup;
    }
    async void Setup(object sender,EventArgs ev){
        try{
            await BrowserStartup.Start(view,PublishDesk.Lib,Path.Combine(PublisherKeys.Root,"View"),StartupStorage.PrivateAreas(PublisherKeys.Root,true));
            var core=view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;core.Settings.IsZoomControlEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;
            core.NewWindowRequested+=(s,e)=>e.Handled=true;view.AllowExternalDrop=false;
            bool first=true;
            core.NavigationStarting+=(s,e)=>{e.Cancel=!first;first=false;};
            core.WebMessageReceived+=Message;
            var html=PublishDesk.Text("Publisher.html").Replace("@css",PublishDesk.Text("Publisher.css")).Replace("@app",PublishDesk.Text("Publisher.js"));
            foreach(string name in new[]{"logo.png","plush.png","shelf.jpg"})html=html.Replace("@"+name,Convert.ToBase64String(PublishDesk.Read(name)));
            core.NavigateToString(html);
        }catch(Exception e){MessageBox.Show(this,BrowserStartup.Explain(e,s=>s),Title);Close();}
    }
    void Send(string id,object data,string error){
        if(!IsDisposed&&view.CoreWebView2!=null)view.CoreWebView2.PostWebMessageAsJson(UpdateFormat.Json().Serialize(new {id=id,data=data,error=error}));
    }
    static string Read(Map d,string key){
        object v;
        return d!=null&&d.TryGetValue(key,out v)?(v as string??""):"";
    }
    static string ChooseFile(IWin32Window owner,string title){
        using(var dialog=new OpenFileDialog{Title=title,Filter="阿九的尖塔Mod管理器 (*.exe)|*.exe",CheckFileExists=true,Multiselect=false,RestoreDirectory=true}){
            return dialog.ShowDialog(owner)==DialogResult.OK?dialog.FileName:"";
        }
    }
    object ProgramInfo(string file,bool old){
        var bytes=UpdateFormat.FileData(file,UpdateFormat.MaxApp);
        bool desktop;var v=ReleaseBuilder.InspectKind(file,bytes,out desktop);string hash=UpdateFormat.Hex(bytes);
        if(old){prior=file;priorHash=hash;}else{active=file;previewHash=hash;}
        var signature=WindowsSignature.Check(file);
        return new{path=file,version=v,size=bytes.Length,sha=hash,auth=signature,kind=desktop?"完整版":"兼容版"};
    }
    object Snapshot(){
        string source="",mirror="",notes="",hint="";
        string app=Path.Combine(Application.StartupPath,UpdateFormat.AppName+".exe");
        if(File.Exists(Preferences)){
            try{
                var data=UpdateFormat.Json().DeserializeObject(UpdateFormat.Utf8.GetString(UpdateFormat.FileData(Preferences,65536))) as Map;
                source=UpdateFormat.NormalizeSource(Read(data,"source"));mirror=UpdateFormat.NormalizeSource(Read(data,"mirror"));
                if(Directory.Exists(Read(data,"folder")))output=Read(data,"folder");
                if(!File.Exists(app)&&File.Exists(Read(data,"program")))app=Read(data,"program");
                if(Read(data,"hash")!=""){hint=Read(data,"hash");notes=Read(data,"notes");}
            }catch{}
        }
        object current=null;
        if(File.Exists(app)){try{current=ProgramInfo(app,false);}catch{}}
        if(previewHash!=hint)notes="";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.3.0")notes="新增管理器本体更新、作者签名校验和增量更新。保留播放集、联机分享、三语界面与本地和工坊重复标红。";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.4.0")notes="修复部分 Windows 环境连接 GitHub 更新源失败的问题。改进更新失败后的手动重试，并避免重复提示。";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.5.0")notes="修复部分电脑启动时组件目录拒绝访问的问题。新增工坊订阅自动更新、下载进度和退订即时刷新，保留播放集与加载顺序。";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.6.0")notes="启动时默认跟随 Steam 的本机订阅记录自动刷新，避免主动连接客户端引发注册表权限提示。保留实时检查、主动更新、退订刷新和加载顺序。";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.7.0")notes="标准版默认从本机文件识别游戏和工坊更新，启动时不读取 Steam 注册表。新增启动诊断、完整联机码预览与复制校验。按游戏账号区分订阅时间，改进退订刷新和小窗口重复提示。";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.8.0")notes="创意工坊默认用浏览器打开。右键可复制链接或选择 Steam 客户端。上传和更新会区分尚未提交、已创建编号、提交被拒与回执待核实，保留草稿并防止重复创建。启动诊断分列浏览器和 Steam 协议请求。";
        if(notes==""&&current!=null&&FileVersionInfo.GetVersionInfo(active).FileVersion=="1.0.9.0")notes="启动前核对进程、EXE 和所在目录的 Windows 完整性。检测到低完整性就提示换目录，暂停调用 Steam。普通下载目录提供迁移建议。左键在独立的内置工坊浏览，右键可选浏览器或 Steam 客户端。启动诊断新增窗口、进程和完整性信息，保留上传、更新与联机分享。";
        // Reuse only a signed release next to the author console, and only for the
        // exact binary picked above. Do not silently bind a different destination.
        if(current!=null&&notes==""){
            try{
                var nearby=Path.Combine(Application.StartupPath,"本体发行文件");
                bool desktop=UpdateFormat.DesktopAssembly(UpdateFormat.FileData(active,UpdateFormat.MaxApp))!=null;
                var file=Path.Combine(nearby,desktop?UpdateFormat.DesktopManifest:UpdateFormat.LegacyManifest);
                if(File.Exists(file)){
                    var existing=UpdateFormat.ReadFor(UpdateFormat.FileData(file,UpdateFormat.MaxFeed),desktop?UpdateFormat.DesktopProduct:UpdateFormat.Product);
                    if(existing.sha256==previewHash){
                        output=nearby;notes=existing.notes;
                        var channel=Path.Combine(nearby,UpdateFormat.TicketName);
                        if(source==""&&File.Exists(channel)){
                            var t=UpdateFormat.ReadTicket(UpdateFormat.FileData(channel,UpdateFormat.MaxTicket));
                            source=t.source;mirror=t.mirror;
                        }
                    }
                }
            }catch{}
        }
        string keyState="missing";
        if(PublisherKeys.Installed){
            try{using(var key=PublisherKeys.OpenMatching(UpdateFormat.PublicKey)){keyState="ready";}}
            catch{keyState="mismatch";}
        }
        return new{program=current,folder=output,source=source,mirror=mirror,notes=notes,key=UpdateFormat.KeyId,keyState=keyState,github=GitDraft.Available};
    }
    void Cache(ReleaseJob input){
        var json=UpdateFormat.Json().Serialize(new {program=input.program,folder=input.folder,source=last.source,mirror=last.mirror,hash=last.release.sha256,notes=last.release.notes});
        UpdateFormat.AtomicFile(Preferences,UpdateFormat.Utf8.GetBytes(json));
    }
    object Build(Map data){
        if(active==""||output=="")throw new InvalidDataException("请选择管理器程序与发版目录。");
        if(!Object.Equals(data.ContainsKey("confirm")?data["confirm"]:null,true))throw new InvalidDataException("请先核对发版清单。");
        if(previewHash!=UpdateFormat.Hex(UpdateFormat.FileData(active,UpdateFormat.MaxApp))||
          (prior!=""&&priorHash!=UpdateFormat.Hex(UpdateFormat.FileData(prior,UpdateFormat.MaxApp))))
            throw new InvalidDataException("程序已发生变化，请重新选择并核对。");
        if(WindowsSignature.Check(active)=="invalid")throw new InvalidDataException("Windows 未能验证此程序的代码签名。请核实证书链和时间戳后再生成更新。");
        var job=new ReleaseJob{program=active,previous=prior,folder=output,source=Read(data,"source"),mirror=Read(data,"mirror"),notes=Read(data,"notes")};
        last=null;lastDigests.Clear();
        var b=ReleaseBuilder.Generate(job,s=>BeginInvoke(new Action(()=>Send("progress",s,null))));
        var pair=ReleaseBuilder.IncludeSibling(b);
        last=b;
        foreach(string f in b.files)lastDigests.Add(f,UpdateFormat.Hex(UpdateFormat.FileData(f,UpdateFormat.MaxArchive)));
        string warn="";
        try{Cache(job);}catch{warn="发版成功。未能保存本机表单，下次需重新填写。";}
        return new {version=b.release.version,from=b.release.fromVersion,delta=b.release.patchSize,full=b.release.fullSize,hasCode=b.code!="",folder=b.folder,pair=pair,
            files=b.files.Select(f=>new{name=Path.GetFileName(f),size=new FileInfo(f).Length,starter=f==b.playerPack}).ToArray(),
            source=b.source,mirror=b.mirror,player=Path.GetFileName(b.playerPack),notes=b.release.notes,sha=b.release.sha256,warning=warn,github=GitDraft.Available};
    }
    static void Browse(string value){Process.Start(new ProcessStartInfo(value){UseShellExecute=true});}
    static string ReleaseUrl(string address){
        if(UpdateSource.IsGitHub(address))return address+"/releases/new";
        if(UpdateSource.IsGitee(address))return address+"/releases/new";
        throw new InvalidDataException("自管站点请通过自己的发布工具同步。");
    }
    bool PasswordDialog(bool restore,out string value){
        value="";
        using(var prompt=new Form{Text=restore?"从备份恢复发布密钥":"备份发布密钥",StartPosition=FormStartPosition.CenterParent,
           ClientSize=new Size(480,restore?205:265),FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,
           Font=new Font("Microsoft YaHei UI",10),BackColor=Color.FromArgb(41,29,35),ForeColor=Color.FromArgb(249,229,213),AutoScaleMode=AutoScaleMode.Dpi}){
            var title=new Label{Text=restore?"请在这里输入备份口令。":"将备份放在私人的离线存储中。口令至少 14 个字符，忘记后无法恢复。",Location=new Point(18,15),Size=new Size(444,49)};
            var a=new TextBox{Location=new Point(20,80),Width=438,MaxLength=300,UseSystemPasswordChar=true};
            var b=new TextBox{Location=new Point(20,143),Width=438,MaxLength=300,UseSystemPasswordChar=true,Visible=!restore};
            int y=restore?140:202;
            var cancel=new Button{Text="取消",Location=new Point(236,y),Size=new Size(102,36),FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
            var go=new Button{Text=restore?"恢复":"备份",Location=new Point(350,y),Size=new Size(110,36),FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
            prompt.Controls.AddRange(new Control[]{title,new Label{Text="备份口令",Location=new Point(18,54),Size=new Size(240,23)},a,
              new Label{Text="再次输入",Location=new Point(18,117),Size=new Size(240,23),Visible=!restore},b,cancel,go});
            prompt.CancelButton=cancel;prompt.AcceptButton=go;
            if(prompt.ShowDialog(this)!=DialogResult.OK)return false;
            if(!restore&&a.Text!=b.Text)throw new InvalidDataException("两次输入的口令不同。");
            value=a.Text;return true;
        }
    }
    async Task<object> Backup(bool restore){
        using(FileDialog p=restore?(FileDialog)new OpenFileDialog{CheckFileExists=true}:new SaveFileDialog{FileName="阿九-发布密钥-"+UpdateFormat.KeyId+".spirekey",OverwritePrompt=true}){
            p.Filter="发版密钥备份 (*.spirekey)|*.spirekey";p.RestoreDirectory=true;
            if(p.ShowDialog(this)!=DialogResult.OK)return null;
            var path=p.FileName;
            if(!restore){
                var dir=Path.GetDirectoryName(path);
                if(File.Exists(path)||!path.EndsWith(".spirekey",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("请使用新的 .spirekey 文件名，不覆盖已有备份。");
                if((!String.IsNullOrEmpty(output)&&(dir+"\\").StartsWith(output.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))||
                   File.Exists(Path.Combine(dir,UpdateFormat.LegacyManifest))||File.Exists(Path.Combine(dir,UpdateFormat.DesktopManifest))||
                   System.Text.RegularExpressions.Regex.IsMatch(dir,@"(?i)(?:^|\\)(?:mods|workshop)(?:$|\\)"))
                    throw new InvalidDataException("密钥不能放在发版目录、游戏 MOD 或工坊目录中。");
                UpdateFormat.CheckParents(dir);
            }
            string password;
            if(!PasswordDialog(restore,out password))return null;
            await Task.Run(()=>{if(restore)PublisherKeys.Restore(path,password,UpdateFormat.PublicKey);else PublisherKeys.Backup(path,password,UpdateFormat.PublicKey);});
            password=null;return true;
        }
    }
    async void Message(object sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(e.Source!="about:blank")return;string id="";
        try{
            var data=UpdateFormat.Json().DeserializeObject(e.WebMessageAsJson) as Map;
            id=Read(data,"id");string cmd=Read(data,"op");
            if(busy){Send(id,null,"请等当前操作结束。");return;}
            busy=true;
            try{
                object result=null;
                switch(cmd){
                 case "init":result=await Task.Run(()=>Snapshot());break;
                 case "program":case "prior":{
                    string f=ChooseFile(this,cmd=="prior"?"选上一次已发给玩家的原版程序":"选这一次准备发布的新版程序");
                    if(f!="")result=ProgramInfo(f,cmd=="prior");break;
                 }
                 case "forget":prior="";priorHash="";result=true;break;
                 case "folder":{
                    using(var p=new FolderBrowserDialog{Description="请选择空文件夹，或上一版发布目录。选中自动同步文件夹会把发行文件同步到该位置。",ShowNewFolderButton=true}){
                        if(p.ShowDialog(this)!=DialogResult.OK)break;
                        ReleaseBuilder.ValidateFolder(p.SelectedPath);result=output=p.SelectedPath;
                    }
                    break;
                 }
                 case "backup":case "restore":result=await Backup(cmd=="restore");break;
                 case "license":result=PublishDesk.Text("THIRD-PARTY.txt");break;
                 case "build":result=await Task.Run(()=>Build(data));break;
                 case "ticket":{
                    var addr=UpdateFormat.NormalizeSource(Read(data,"source"));var fallback=UpdateFormat.NormalizeSource(Read(data,"mirror"));
                    if(addr=="")throw new InvalidOperationException("请先填写主更新源。");
                    if(MessageBox.Show(this,"签发后，粘贴该更新码的玩家将检查以下地址。请确认它们由你控制。\n\n"+addr+"\n"+fallback,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)break;
                    using(var key=PublisherKeys.OpenMatching(UpdateFormat.PublicKey))Clipboard.SetText(UpdateFormat.Code(ReleaseBuilder.Ticket(addr,fallback,key)));
                    result=true;break;
                 }
                 case "createGitHub":Browse("https://github.com/new");break;
                 case "createGitee":Browse("https://gitee.com/projects/new");break;
                 default:{
                    if(last==null)throw new InvalidOperationException("请先生成当前版本。");
                    switch(cmd){
                     case "folderOpen":if(Directory.Exists(last.folder)&&Path.IsPathRooted(last.folder))Browse(last.folder);break;
                     case "copy":if(last.code!="")Clipboard.SetText(last.code);else throw new InvalidDataException("未配置在线地址。");break;
                     case "tag":Clipboard.SetText("v"+last.release.version);break;
                     case "notes":Clipboard.SetText(last.release.notes);break;
                     case "site":Browse(ReleaseUrl(Read(data,"which")=="mirror"?last.mirror:last.source));break;
                     case "github":{
                        string address=UpdateSource.IsGitHub(last.source)?last.source:last.mirror;
                        if(!UpdateSource.IsGitHub(address))throw new InvalidDataException("本次未配置 GitHub 仓库。");
                        if(MessageBox.Show(this,"通过已登录的 GitHub CLI 上传下列文件和说明，仅创建草稿。请在 GitHub 核对后自行发布。\n\n"+address+"  v"+last.release.version+"\n\n"+String.Join("\n",last.files.Select(Path.GetFileName)),Title,
                            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)break;
                        foreach(var f in last.files)if(UpdateFormat.Hex(UpdateFormat.FileData(f,UpdateFormat.MaxArchive))!=lastDigests[f])throw new IOException("发版文件已变化，请重新生成。");
                        result=await Task.Run(()=>GitDraft.Upload(address,last));break;
                     }
                     default:throw new InvalidOperationException("操作无效。");
                    }
                    break;
                 }
                }
                Send(id,result,null);
            }finally{busy=false;}
        }catch(Exception ex){Send(id,null,ex.GetBaseException().Message);}
    }
}
