using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// Optional integration with the official GitHub CLI. No credentials are requested or stored here.
// The author approves the exact target and assets in a native dialog. It always creates a draft.
static class GitDraft {
    static string Binary {
        get{
            var global=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI");
            var user=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","GitHub CLI");
            return new[]{Path.Combine(global,"gh.exe"),Path.Combine(global,"bin","gh.exe"),Path.Combine(user,"bin","gh.exe"),Path.Combine(user,"gh.exe")}
                .FirstOrDefault(f=>Path.IsPathRooted(f)&&File.Exists(f))??"";
        }
    }
    internal static bool Available{get{return File.Exists(Binary);}}
    static string Quote(string arg){
        if(String.IsNullOrEmpty(arg)||arg.Any(Char.IsControl)||arg.Contains("\"")||arg.EndsWith("\\"))
            throw new InvalidDataException("不支持的发版文件名。");
        return "\""+arg+"\"";
    }
    internal static string Args(string repo,BuiltRelease b){
        if(!UpdateSource.IsGitHub(repo)||UpdateFormat.NormalizeSource(repo)!=repo||!UpdateFormat.IsVersion(b.release.version))throw new InvalidDataException("请使用公开的 GitHub 仓库。");
        return "release create "+Quote("v"+b.release.version)+" --repo "+Quote(repo.Substring("https://github.com/".Length))+
           " --draft --title "+Quote(UpdateFormat.AppName+" v"+b.release.version)+" --notes-file - "+
           String.Join(" ",b.files.Select(Quote));
    }
    internal static bool Upload(string repo,BuiltRelease b){
        if(!Available)throw new FileNotFoundException("请安装并登录 GitHub CLI，或用“打开发布页”手动添加发行附件。");
        var info=new ProcessStartInfo{FileName=Binary,WorkingDirectory=PublisherKeys.Root,UseShellExecute=false,
            CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,Arguments=Args(repo,b)};
        info.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";
        info.EnvironmentVariables["GH_HOST"]="github.com";
        using(var p=Process.Start(info)){
            var stdout=p.StandardOutput.ReadToEndAsync();
            var stderr=p.StandardError.ReadToEndAsync();
            byte[] utf=UpdateFormat.Utf8.GetBytes(b.release.notes);
            p.StandardInput.BaseStream.Write(utf,0,utf.Length);p.StandardInput.BaseStream.Flush();p.StandardInput.BaseStream.Close();
            if(!p.WaitForExit(240000))throw new IOException("尚未确认上传结果。请先检查仓库中的草稿，避免重复创建。");
            Task.WaitAll(new Task[]{stdout,stderr},5000);
            if(p.ExitCode!=0)throw new IOException("未确认草稿已创建。请检查 GitHub CLI 的登录状态、发布权限与同名草稿，或手动添加附件。");
            return true;
        }
    }
}
