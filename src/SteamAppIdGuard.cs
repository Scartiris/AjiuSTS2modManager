using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

// A manager copied into the game's directory can encounter steam_appid.txt.
// Steam uses that file to associate any process started from the directory with
// the game. That makes Steam believe the manager itself is the running game and
// causes a later rungameid request to wait forever. Move only this exact marker
// out of the directory for the manager lifetime, then restore it on exit.
static class SteamAppIdGuard
{
    const string App = "2868840";
    static readonly object Gate = new object();
    static string source = "";
    static string backup = "";
    static bool moved;
    static string warning = "";
    internal static string Warning { get { return warning; } }
    internal static bool Moved { get { lock (Gate) return moved; } }

    internal static void Prepare(string home)
    {
        lock (Gate)
        {
            if (moved || !String.IsNullOrWhiteSpace(Warning)) return;
            source = Path.Combine(Application.StartupPath, "steam_appid.txt");
            if (!File.Exists(source)) return;
            try
            {
                string value = File.ReadAllText(source, Encoding.UTF8).Trim();
                if (value != App) return;
                Directory.CreateDirectory(home);
                backup = Path.Combine(home, "steam_appid-" + App + ".manager-backup");
                if (File.Exists(backup))
                {
                    backup = Path.Combine(home, "steam_appid-" + App + "-" +
                        Guid.NewGuid().ToString("N") + ".manager-backup");
                }
                File.Move(source, backup);
                moved = true;
                AppDomain.CurrentDomain.ProcessExit += Restore;
            }
            catch (Exception ex)
            {
                warning = "游戏目录中的 steam_appid.txt 无法临时移出，Steam 可能会把管理器误判为游戏。请关闭管理器后手动移走该文件，再重新启动。";
                try { File.AppendAllText(Path.Combine(home, "startup.log"), DateTime.Now.ToString("s") + " " + ex.Message + Environment.NewLine, Encoding.UTF8); } catch { }
            }
        }
    }

    static void Restore(object sender, EventArgs args)
    {
        lock (Gate)
        {
            if (!moved || source == "" || backup == "") return;
            try
            {
                if (!File.Exists(source) && File.Exists(backup)) File.Move(backup, source);
            }
            catch { }
            moved = false;
        }
    }
}
