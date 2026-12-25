using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

// v0.115.0 SettingsSave and Mod Launch Manager (plan v1).
// No DLLs or scripts from the mods are loaded by this component.
public static class Config
{
    const string PlanName = "mod_launch_last_plan.json";
    const string Workshop = "steam_workshop";
    const string Local = "mods_directory";
    const int MaxSize = 16 * 1024 * 1024;
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly object Gate = new object();
    static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength=MaxSize }; }
    static InvalidDataException Invalid() { return new InvalidDataException("MOD 配置格式无法识别，请在游戏内检查配置后重新扫描。"); }
    static Exception Changed() { return new IOException("配置已被其他程序更改。请重新扫描并确认当前状态。"); }

    static string Hash(byte[] bytes)
    {
        if (bytes == null) return "-";
        using (SHA256 h = SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "");
    }

    static byte[] ReadFile(string path, bool optional)
    {
        if (path == null && optional) return null;
        try
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length > MaxSize) throw Invalid();
                using (var reader = new BinaryReader(file)) return reader.ReadBytes((int)file.Length);
            }
        }
        catch (FileNotFoundException) { if (optional) return null; }
        catch (DirectoryNotFoundException) { if (optional) return null; }
        throw new FileNotFoundException("未找到配置文件 " + Path.GetFileName(path) + "，请先运行游戏并正常退出，再重新扫描。");
    }

    static Map Parse(byte[] bytes, string name)
    {
        try
        {
            var value = Json().DeserializeObject(Utf8.GetString(bytes).TrimStart('\ufeff')) as Map;
            if (value == null) throw Invalid();
            return value;
        }
        catch (Exception e) { throw new InvalidDataException("无法读取 " + name + "，请确认文件是完整的 UTF-8 JSON。", e); }
    }

    static object Field(Map d, string k)
    {
        object value;
        return d != null && d.TryGetValue(k, out value) ? value : null;
    }
    static string Str(Map d, string k) { return Field(d,k) as string ?? ""; }
    static bool Flag(Map d, string k)
    {
        object value = Field(d,k);
        if (!(value is bool)) throw Invalid();
        return (bool)value;
    }
    static object[] Entries(Map d, string k)
    {
        object[] a = Field(d,k) as object[];
        if (a == null) throw Invalid();
        return a;
    }
    static string Key(Map row) { return Str(row,"source") + "\0" + Str(row,"id"); }
    static string NativeSource(string s)
    {
        return s == "SteamWorkshop" ? Workshop : s == "ModsDirectory" ? Local : s;
    }
    static string LauncherKey(Map row)
    {
        string source = NativeSource(Str(row,"source"));
        string id = Str(row,"id");
        string item = Str(row,"workshop_item_id");
        return source + "\0" + id + (source == Workshop ? "\0" + item : "");
    }

    static object[] Display(object[] rows, bool plan)
    {
        var items = new List<object>();
        foreach (object obj in rows)
        {
            Map row = obj as Map;
            string source = Str(row,"source"), id = Str(row,"id");
            if (String.IsNullOrWhiteSpace(id) || String.IsNullOrWhiteSpace(source)) throw Invalid();
            Map mod = new Map {
                {"id",id}, {"source",plan ? NativeSource(source) : source},
                {"enabled",Flag(row,plan ? "enabled" : "is_enabled")}
            };
            if (plan)
            {
                mod["workshopId"] = Str(row,"workshop_item_id");
                mod["path"] = Str(row,"path");
            }
            items.Add(mod);
        }
        return items.ToArray();
    }

    // A missing subscription can leave an entry in the launch plan. Compare
    // only the shared IDs so that these dormant entries do not cause noise.
    static bool Diff(object[] items, object[] planItems)
    {
        var a = new Dictionary<string,int>(StringComparer.Ordinal);
        for (int i=0; i<items.Length; i++) a[Key((Map)items[i])] = i;
        int last=-1;
        foreach (Map row in planItems)
        {
            int i;
            if (!a.TryGetValue(Key(row), out i)) continue;
            if (i <= last || Flag(row,"enabled") != Flag((Map)items[i],"enabled")) return true;
            last = i;
        }
        return false;
    }

    static string PlanFor(string settingsPath)
    {
        DirectoryInfo account = Directory.GetParent(settingsPath);
        if (account == null || account.Parent == null || account.Parent.Parent == null ||
            !account.Parent.Name.Equals("steam",StringComparison.OrdinalIgnoreCase)) return null;
        return Path.Combine(account.Parent.Parent.FullName, "ModLaunchManager", "accounts", "steam", account.Name, PlanName);
    }

    class State
    {
        public readonly string SettingsPath, PlanPath, Revision;
        public readonly byte[] Native, Plan;
        public readonly Map Mods, Launcher;
        public readonly object[] Rows, LauncherRows, Items, PlanItems;
        public readonly bool Enabled;
        public State(string path, string snapshot)
        {
            if (String.IsNullOrWhiteSpace(path) || !String.Equals("settings.save",Path.GetFileName(path),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请选择游戏账号目录中的 settings.save。");
            SettingsPath = Path.GetFullPath(path);
            PlanPath = PlanFor(SettingsPath);
            Native = ReadFile(snapshot == null ? SettingsPath : Path.Combine(snapshot,"settings.save"),false);
            Plan = ReadFile(snapshot == null ? PlanPath : Path.Combine(snapshot,PlanName),true);
            Revision = Hash(Native) + "." + Hash(Plan);
            Map game = Parse(Native,"settings.save");
            Mods = Field(game,"mod_settings") as Map;
            if (Mods == null)
            {
                if (!game.ContainsKey("schema_version") || Field(game,"mod_settings") != null) throw Invalid();
                Mods = new Map();
            }
            Enabled = Field(Mods,"mods_enabled") != null && Flag(Mods,"mods_enabled");
            Rows = Field(Mods,"mod_list") == null ? new object[0] : Entries(Mods,"mod_list");
            Items = Display(Rows,false);
            LauncherRows = new object[0];
            if (Plan != null)
            {
                Launcher = Parse(Plan,PlanName);
                if (!Object.Equals(Field(Launcher,"version"),1))
                    throw new InvalidDataException("Mod Launch Manager 方案版本不兼容，已停止操作。");
                LauncherRows = Entries(Launcher,"entries");
            }
            PlanItems = Display(LauncherRows,true);
        }
        public void Verify(string revision)
        {
            if (!String.Equals(revision,Revision,StringComparison.Ordinal)) throw Changed();
        }
    }

    public static Map Read(string settingsPath)
    {
        lock (Gate)
        {
            State s = new State(settingsPath,null);
            return new Map {
                {"revision",s.Revision}, {"enabled",s.Enabled}, {"items",s.Items},
                {"modRevision",Hash(Utf8.GetBytes(Json().Serialize(s.Mods)))+"."+Hash(s.Plan)},
                {"hasPlan",s.Plan != null}, {"planDiff",s.Plan != null && Diff(s.Items,s.PlanItems)}, {"planItems",s.PlanItems}
            };
        }
    }

    static bool Validate(object[] input)
    {
        if (input == null) throw Invalid();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        bool launcher = false;
        foreach (object obj in input)
        {
            Map item = obj as Map;
            string id = Str(item,"id"), source = Str(item,"source");
            string path=Str(item,"path"), workshopId=Str(item,"workshopId");
            bool on = Flag(item,"enabled");
            if (String.IsNullOrWhiteSpace(id) || id.IndexOf('\0') >=0 || (source != Workshop && source != Local))
                throw Invalid();
            if (!keys.Add(Key(item))) throw new InvalidDataException("同一来源存在重复 MOD ID，无法安全应用：" + id);
            if (!Path.IsPathRooted(path) || !Directory.Exists(path))
                throw new IOException("MOD 目录不存在，请重新扫描：" + id);
            if (source == Workshop && !Regex.IsMatch(workshopId,@"\A[0-9]{1,20}\z")) throw Invalid();
            if (source == Local && workshopId != "") throw Invalid();
            if (id == "ModLaunchManager" && on) launcher = true;
        }
        return launcher;
    }

    // Keep extra metadata on matched rows; preserve historical subscriptions
    // as-is after the current list. Workshop identity includes the item ID.
    static object[] Merge(object[] input, object[] old, bool plan)
    {
        var output = new List<object>();
        var previous = new Dictionary<string,Map>(StringComparer.Ordinal);
        foreach (Map row in old)
        {
            string k = plan ? LauncherKey(row) : Key(row);
            if (!previous.ContainsKey(k)) previous.Add(k,row);
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (Map item in input)
        {
            string source = Str(item,"source");
            string k = Key(item);
            if (plan && source == Workshop) k += "\0" + Str(item,"workshopId");
            used.Add(k);
            Map existing;
            Map row = previous.TryGetValue(k,out existing) ? new Map(existing) : new Map();
            row["id"] = Str(item,"id");
            row[plan ? "enabled" : "is_enabled"] = Flag(item,"enabled");
            if (plan)
            {
                row["source"] = source == Workshop ? "SteamWorkshop" : "ModsDirectory";
                row["path"] = Path.GetFullPath(Str(item,"path")).Replace('\\','/');
                if (source == Workshop) row["workshop_item_id"] = Str(item,"workshopId");
            }
            else row["source"] = source;
            output.Add(row);
        }
        foreach (Map row in old)
            if (!used.Contains(plan ? LauncherKey(row) : Key(row))) output.Add(row);
        return output.ToArray();
    }

    // Replace only the mod_settings value. This keeps unrelated key bindings,
    // graphics, sound, future settings and their original number formats intact.
    static byte[] WithMods(byte[] raw, Map mods)
    {
        string text = Utf8.GetString(raw);
        string value = Json().Serialize(mods);
        int depth = 0, start = -1, end = -1;
        bool found = false;
        for (int i=0;i<text.Length;i++)
        {
            char c=text[i];
            if (c == '"')
            {
                int first=i++;
                while (i<text.Length && text[i]!='"') { if (text[i]=='\\') ++i; ++i; }
                if (depth != 1 || text.Substring(first,i-first+1) != "\"mod_settings\"") continue;
                int p=i+1;
                while (p<text.Length && Char.IsWhiteSpace(text[p])) ++p;
                if (p==text.Length || text[p]!=':') continue;
                if (found) throw Invalid();
                found=true;
                ++p;
                while (p<text.Length && Char.IsWhiteSpace(text[p])) ++p;
                start=p;
                if (p+4<=text.Length && text.Substring(p,4)=="null") end=p+4;
                else if (p==text.Length || text[p]!='{') throw Invalid();
            }
            else if (c=='{' || c=='[') ++depth;
            else if (c=='}' || c==']')
            {
                --depth;
                if (found && end<0 && depth==1) end=i+1;
            }
        }
        if (!found)
        {
            if (Parse(raw,"settings.save").ContainsKey("mod_settings")) throw Invalid();
            text=text.Insert(text.LastIndexOf('}'),",\"mod_settings\":"+value);
        }
        else
        {
            if (end<=start) throw Invalid();
            text=text.Substring(0,start)+value+text.Substring(end);
        }
        byte[] result=Utf8.GetBytes(text);
        if (result.Length>MaxSize || Field(Parse(result,"settings.save"),"mod_settings") as Map == null) throw Invalid();
        return result;
    }

    public static void Apply(string settingsPath, string revision, bool enabled, object[] items, string backupRoot)
    {
        lock (Gate)
        {
            State s = new State(settingsPath,null);
            s.Verify(revision);
            bool launcher = Validate(items);
            Map mods = new Map(s.Mods);
            mods["mod_list"] = Merge(items,s.Rows,false);
            mods["mods_enabled"] = enabled;
            byte[] native = WithMods(s.Native,mods), plan = null;
            if (enabled && launcher && s.Plan != null)
            {
                Map next = new Map(s.Launcher);
                next["entries"] = Merge(items,s.LauncherRows,true);
                next["written_utc"] = DateTimeOffset.UtcNow.ToString("o",CultureInfo.InvariantCulture);
                plan = Utf8.GetBytes(Json().Serialize(next));
                if (plan.Length>MaxSize) throw Invalid();
                Parse(plan,PlanName);
            }
            Commit(s,native,plan,backupRoot);
        }
    }

    static string Store(string path, string backupRoot)
    {
        if (String.IsNullOrWhiteSpace(backupRoot)) throw new InvalidDataException("未设置备份位置。");
        string identity=Hash(Utf8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())).Substring(0,24);
        return Path.Combine(Path.GetFullPath(backupRoot),identity);
    }
    static bool ValidKey(string key)
    {
        return key!=null && Regex.IsMatch(key,@"\A[0-9]{8}-[0-9]{9}-[a-f0-9]{12}\z");
    }
    static void SaveNew(string path, byte[] bytes)
    {
        using (var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            f.Write(bytes,0,bytes.Length);
            f.Flush(true);
        }
    }
    static string Backup(State s, string root)
    {
        DateTime now = DateTime.Now;
        string key = now.ToString("yyyyMMdd-HHmmssfff",CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0,12);
        string dir=Path.Combine(Store(s.SettingsPath,root),key);
        Directory.CreateDirectory(dir);
        int count=0;
        foreach (Map row in s.Items) if (Flag(row,"enabled")) ++count;
        Map info = new Map {
            {"key",key}, {"time",now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)},
            {"revision",s.Revision}, {"count",count}, {"total",s.Items.Length},
            {"enabled",s.Enabled}, {"hasPlan",s.Plan!=null}
        };
        SaveNew(Path.Combine(dir,"settings.save"),s.Native);
        if (s.Plan!=null) SaveNew(Path.Combine(dir,PlanName),s.Plan);
        new State(s.SettingsPath,dir).Verify(s.Revision);
        SaveNew(Path.Combine(dir,"info.json"),Utf8.GetBytes(Json().Serialize(info)));
        return dir;
    }

    public static object[] History(string settingsPath, string backupRoot)
    {
        var results = new List<object>();
        if (String.IsNullOrWhiteSpace(settingsPath)) return results.ToArray();
        string dir=Store(settingsPath,backupRoot);
        if (!Directory.Exists(dir)) return results.ToArray();
        string[] dirs=Directory.GetDirectories(dir);
        Array.Sort(dirs,StringComparer.Ordinal);
        for (int i=dirs.Length-1;i>=0;i--)
        {
            string key=Path.GetFileName(dirs[i]);
            if (!ValidKey(key)) continue;
            try
            {
                Map info=Parse(ReadFile(Path.Combine(dirs[i],"info.json"),false),"info.json");
                if (Str(info,"key")==key) results.Add(info);
            }
            catch (IOException) {}
            catch (InvalidDataException) {}
            catch (UnauthorizedAccessException) {}
        }
        return results.ToArray();
    }

    public static void Restore(string settingsPath,string revision,string key,string backupRoot)
    {
        lock (Gate)
        {
            if (!ValidKey(key)) throw new InvalidDataException("备份编号无效。");
            State s = new State(settingsPath,null);
            s.Verify(revision);
            string dir = Path.Combine(Store(s.SettingsPath,backupRoot),key);
            Map info = Parse(ReadFile(Path.Combine(dir,"info.json"),false),"info.json");
            State before = new State(settingsPath,dir);
            if (Str(info,"key") != key || Str(info,"revision") != before.Revision)
                throw new InvalidDataException("备份校验失败，已取消还原。");
            Commit(s,WithMods(s.Native,before.Mods),s.Plan == null ? null : before.Plan,backupRoot);
        }
    }

    static void Replace(string path, byte[] expected, byte[] content)
    {
        string temp = Path.Combine(Path.GetDirectoryName(path),".sts2mm-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            SaveNew(temp,content);
            if (Hash(ReadFile(path,false))!=Hash(expected)) throw Changed();
            File.Replace(temp,path,null);
        }
        finally { try { File.Delete(temp); } catch (IOException) {} catch (UnauthorizedAccessException) {} }
    }
    static void Commit(State s, byte[] native, byte[] plan, string backupRoot)
    {
        string backup = Backup(s,backupRoot);
        if (Hash(ReadFile(s.PlanPath,true))!=Hash(s.Plan)) throw Changed();
        Replace(s.SettingsPath,s.Native,native);
        if (plan == null) return;
        try { Replace(s.PlanPath,s.Plan,plan); }
        catch (Exception error)
        {
            try { Replace(s.SettingsPath,native,s.Native); }
            catch (Exception rollback)
            {
                throw new IOException("同步方案失败，配置未能自动回滚。请检查备份目录 " + backup + "。原因：" + rollback.Message,error);
            }
            throw new IOException("无法同步 Mod Launch Manager 方案，原游戏设置已回滚。原因：" + error.Message,error);
        }
    }
}
