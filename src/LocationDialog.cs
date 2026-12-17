using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// This form also works before the browser runtime, cache and game are opened.
internal sealed class LocationDialog:Form {
    readonly ExecutionSafety check;
    readonly Color page=Color.FromArgb(31,24,31),tile=Color.FromArgb(46,35,43),ink=Color.FromArgb(248,236,231),
        gold=Color.FromArgb(249,199,129),muted=Color.FromArgb(206,188,193),rose=Color.FromArgb(252,145,156);
    readonly float scale;
    readonly Label status;
    readonly Button move;
    readonly PictureBox avatar;
    static string T(string s){return UiLanguage.T(s);}
    int P(int v){return (int)Math.Round(v*scale);}
    Rectangle R(int x,int y,int w,int h){return new Rectangle(P(x),P(y),P(w),P(h));}
    Font TypeFace(int size,bool bold){return new Font("Microsoft YaHei UI",size*scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    Label Say(string text,int x,int y,int w,int h,int size,Color color,bool bold=false){
        var l=new Label{Text=text,ForeColor=color,Bounds=R(x,y,w,h),Font=TypeFace(size,bold),UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(l);return l;
    }
    Button ActionButton(string caption,int x,int w,bool main){
        var b=new Button{Text=T(caption),Bounds=R(x,397,w,40),UseMnemonic=false,Font=TypeFace(14,true),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
            ForeColor=main?Color.White:ink,BackColor=main?Color.FromArgb(173,52,77):Color.FromArgb(57,44,54)};
        b.FlatAppearance.BorderColor=main?Color.FromArgb(214,93,115):Color.FromArgb(96,75,82);
        Controls.Add(b);return b;
    }
    static string Level(int n){
        switch(ExecutionSafety.Code(n)){
            case "untrusted":return T("不受信任");
            case "low":return T("低完整性");
            case "medium":return T("中等完整性");
            case "high":return T("高完整性");
            case "system":return T("系统完整性");
            case "default":return T("默认标签");
            default:return T("无法确认");
        }
    }
    void Badge(string title,int level,int x){
        var b=Say(T(title)+"  ·  "+Level(level),x,109,202,43,14,ExecutionSafety.IsLow(level)?rose:muted,true);
        b.BackColor=tile;b.TextAlign=ContentAlignment.MiddleCenter;
    }
    internal LocationDialog(ExecutionSafety s){
        check=s;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
        Text="阿九的尖塔Mod管理器  ·  "+T("运行位置");
        try{using(var st=new MemoryStream(Entry.Resource("logo.png")))using(var source=Image.FromStream(st)){
            avatar=new PictureBox{Bounds=R(26,22,62,62),SizeMode=PictureBoxSizeMode.Zoom,Image=new Bitmap(source)};
            Controls.Add(avatar);
        }}catch{}
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        FormBorderStyle=FormBorderStyle.FixedSingle;StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.None;AutoScroll=true;BackColor=page;ForeColor=ink;
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(P(688),Math.Max(300,work.Width-24)),Math.Min(P(461),Math.Max(250,work.Height-70)));
        AutoScrollMinSize=new Size(P(678),P(453));
        Say("阿九大魔王    ✦    Mod Manager v"+typeof(LocationDialog).Assembly.GetName().Version.ToString(3),102,21,561,24,13,gold,true);
        Say(T(check.Blocked?"请换个文件夹再打开管理器":"选择管理器的存放位置"),101,46,562,40,23,ink,true);
        Badge("进程",check.ProcessLevel,27);Badge("程序文件",check.FileLevel,243);Badge("所在目录",check.DirectoryLevel,459);
        Say(T(check.Blocked?"Windows 标记了低完整性。为避免 Steam 反复报错，本次启动已停止，未调用 Steam。":"建议把管理器放在自己的普通文件夹，避免从下载目录、临时目录或压缩包中直接运行。"),27,161,634,54,15,check.Blocked?rose:ink,true);
        Say(T("关闭窗口后，在“文档”中新建一个文件夹，把原 ZIP 重新解压到那里，再双击新目录中的 EXE。请勿复制到游戏的 Mods 目录。"),27,216,634,67,15,ink);
        var location=Say(check.Location,27,290,634,39,13,muted);location.BackColor=tile;location.AutoEllipsis=true;location.Padding=new Padding(P(9),0,P(9),0);
        status=Say("",27,336,634,52,13,gold);
        bool allowCopy=check.ProcessLevel>=ExecutionSafety.Medium;
        status.Text=T(allowCopy?"也可选择普通目录复制程序。保留原文件，不覆盖同名文件，不会自动运行。":"当前权限可能无法写入普通目录。请在文件资源管理器中重新解压，无需管理员权限。");
        var path=ActionButton("复制文件位置",27,161,false);
        path.Click+=delegate{try{Clipboard.SetText(check.Location);status.Text=T("已复制当前程序的完整路径。");}catch{status.Text=T("无法写入剪贴板，请按上面的步骤重新解压。");}};
        if(allowCopy){move=ActionButton("选择目录并复制",264,213,false);move.Click+=CopyHere;}
        var close=ActionButton(check.Blocked?"关闭管理器":"关闭",491,170,true);
        close.Click+=delegate{Close();};AcceptButton=close;CancelButton=close;
        FormClosed+=delegate{if(avatar!=null&&avatar.Image!=null)avatar.Image.Dispose();};
    }
    // File.Copy uses Windows copy semantics, preserving any Internet zone stream.
    // Do not elevate, remove a label, overwrite, launch or delete a file.
    internal static string CopyVerified(ExecutionSafety source,string folder){
        if(source.ProcessLevel<ExecutionSafety.Medium||ExecutionSafety.TokenLevel()<ExecutionSafety.Medium)
            throw new UnauthorizedAccessException();
        if(!Directory.Exists(folder)||String.IsNullOrEmpty(source.Location))throw new IOException();
        folder=Path.GetFullPath(folder);
        if(folder.Length<=3||folder[1]!=':'||folder[2]!='\\')throw new IOException();
        var drive=new DriveInfo(folder.Substring(0,3));
        if(drive.DriveType!=DriveType.Fixed||!String.Equals(drive.DriveFormat,"NTFS",StringComparison.OrdinalIgnoreCase))throw new IOException();
        UpdateFormat.CheckParents(folder);
        var destination=Path.Combine(folder,Path.GetFileName(source.Location));
        var target=ExecutionSafety.Inspect(destination,source.ProcessLevel);
        if(File.Exists(destination)||Directory.Exists(destination)||target.Blocked||target.Caution||target.DirectoryLevel==ExecutionSafety.Unknown)throw new IOException();
        var before=UpdateFormat.FileData(source.Location,UpdateFormat.MaxApp);
        File.Copy(source.Location,destination,false);
        if(!before.SequenceEqual(UpdateFormat.FileData(destination,UpdateFormat.MaxApp)))throw new IOException();
        var completed=ExecutionSafety.Inspect(destination,source.ProcessLevel);
        return completed.Blocked||completed.FileLevel==ExecutionSafety.Unknown?"check":"ok";
    }
    void CopyHere(object sender,EventArgs args){
        try{
            using(var browse=new FolderBrowserDialog{Description=T("请选择下载目录以外的普通空文件夹。"),ShowNewFolderButton=true}){
                if(browse.ShowDialog(this)!=DialogResult.OK)return;
                string result=CopyVerified(check,browse.SelectedPath);
                move.Enabled=false;
                status.Text=T(result=="ok"?"已复制并核对程序。关闭此窗口后，从刚才选择的文件夹打开新副本。":"副本仍有权限风险，请勿打开。请将原 ZIP 重新解压到其他普通文件夹。");
            }
        }catch{status.Text=T("未能确认复制成功。请选择本地 NTFS 普通目录，避开同名文件，或直接重新解压原 ZIP。");}
    }
    internal static bool StopIfBlocked(string[] args){
        var s=ExecutionSafety.Current();
        if(!s.Blocked)return false;
        Environment.ExitCode=26;
        if(args.Length>0&&(args[0]=="--apply-manager-update"||args[0]=="--confirm-manager-start"))return true;
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var dialog=new LocationDialog(s))dialog.ShowDialog();
        }catch{MessageBox.Show(ExecutionSafety.Move,"阿九的尖塔Mod管理器",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        return true;
    }
}
