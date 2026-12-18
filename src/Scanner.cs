using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using JsonMap = System.Collections.Generic.Dictionary<string, object>;

public class ModDependency
{
    public string id = "", min = "", max = "";
    public bool optional;
}

public class ModItem
{
    public string id = "", name = "", author = "", version = "", description = "";
    public string source = "", workshop = "", path = "", manifest = "", minGame = "";
    // Optional compatibility declarations used by newer and test-branch MODs.
    // Older manifests simply leave these fields empty and retain the existing
    // min/max game-version checks.
    public string gameBranch = "", gameChannel = "", targetGame = "";
    public string minBranch = "", maxBranch = "";
    public string[] gameBranches = new string[0], gameVersions = new string[0];
    public string[] workshopRanges = new string[0];
    public bool workshopPending;
    public string fileStamp = "",created = "", updated = "", image = "", cover = "";
    public bool? gameplay;
    public bool pck, dll;
    // Populated only for IDs that occur in both installation sources.
    public string sharedInstallId = "";
    public int resources;
    public long bytes;
    public string maxGame = "";
    public List<string> manifestTags = new List<string>();
    public List<string> conflicts = new List<string>();
    public List<string> before = new List<string>();
    public List<string> after = new List<string>();
    public List<ModDependency> deps = new List<ModDependency>();
    public List<string> warnings = new List<string>();
}

// Only read manifest data. Never load mod assemblies or interpret scripts.
internal static class Scanner
{
    const int MaxManifestBytes = 1024 * 1024;
    static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    static readonly string[] CoverNames = {
        "mod_image", "workshop_preview", "mod_preview", "preview", "thumbnail", "cover", "mod_icon", "icon"
    };

    public static List<ModItem> Scan(string gameDir, List<string> workshops, List<string> warnings, ISet<string> pending=null)
    {
        var list = new List<ModItem>();
        var visited = new HashSet<string>(Names);
        var json = new JavaScriptSerializer { RecursionLimit = 32, MaxJsonLength = MaxManifestBytes };
        if (warnings == null) warnings = new List<string>();
        if (!String.IsNullOrWhiteSpace(gameDir))
            Walk(new DirectoryInfo(Path.Combine(gameDir, "mods")), "", 0, json, visited, list, warnings);
        foreach (string root in workshops ?? new List<string>())
        {
            if (String.IsNullOrWhiteSpace(root)) continue;
            try
            {
                var dir = new DirectoryInfo(root);
                if (!ReadableRoot(dir, warnings)) continue;
                var incomplete=SteamWorkshopCache.PendingIds(root);
                foreach (var item in dir.GetDirectories().OrderBy(x => x.Name, Names))
                {
                    if(incomplete.Contains(item.Name)||pending!=null&&pending.Contains(item.Name))continue;
                    ulong number;
                    if (UInt64.TryParse(item.Name, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0)
                        Walk(item, item.Name, 0, json, visited, list, warnings);
                }
            }
            catch (Exception e) { warnings.Add("无法读取工坊目录 " + root + "：" + e.Message); }
        }

        // One workshop item can contain multiple manifests. Keep distinct IDs visible.
        foreach (var group in list.GroupBy(x => x.id, Names).Where(g => g.Count() > 1))
        {
            warnings.Add("重复的 MOD ID " + group.Key + "：" + String.Join("、", group.Select(x => x.manifest)));
            bool both=group.Any(x=>x.source=="mods_directory")&&group.Any(x=>x.source=="steam_workshop");
            foreach (var item in group)
            {
                if(both)item.sharedInstallId=group.Key;
                item.warnings.Add("存在相同 ID 的其他 MOD，请检查重复安装。");
            }
        }
        return list;
    }

    internal static List<ModItem> ScanDirectory(string folder,List<string> warnings)
    {
        var list = new List<ModItem>();
        Walk(new DirectoryInfo(folder),"",0,new JavaScriptSerializer{ RecursionLimit=32, MaxJsonLength=MaxManifestBytes },
             new HashSet<string>(Names),list,warnings);
        return list;
    }
    static bool ReadableRoot(DirectoryInfo folder, List<string> warnings)
    {
        if (!folder.Exists) return false;
        for (var f = folder; f != null; f = f.Parent)
            if ((f.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                warnings.Add("已跳过链接目录：" + f.FullName);
                return false;
            }
        return true;
    }

    static void Walk(DirectoryInfo dir, string workshop, int depth, JavaScriptSerializer json,
                     HashSet<string> visited, List<ModItem> list, List<string> warnings)
    {
        try
        {
            if (!visited.Add(dir.FullName)) return;
            if (depth == 0 && workshop == "" && !ReadableRoot(dir, warnings)) return;
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0 || depth > 16)
            {
                warnings.Add("已跳过链接或嵌套过深的目录：" + dir.FullName);
                return;
            }
            var files = new Dictionary<string, FileInfo>(Names);
            var children = new List<DirectoryInfo>();
            foreach (var entry in dir.GetFileSystemInfos())
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                if (entry is DirectoryInfo) children.Add((DirectoryInfo)entry);
                else if (entry is FileInfo) files[entry.Name] = (FileInfo)entry;
            }
            foreach (var f in files.Values.Where(x => Names.Equals(x.Extension, ".json")).OrderBy(x => x.Name, Names))
            {
                try
                {
                    var mod = ReadManifest(f, workshop, files, json, warnings);
                    if (mod != null) list.Add(mod);
                }
                catch (Exception e)
                {
                    if (LooksLikeManifest(f, files))
                        warnings.Add("无法解析清单 " + f.FullName + "：" + Short(e.Message, 140));
                }
            }
            // Empty folders or leftovers after unsubscribing (.log, .bak) are not mods.
            foreach (var child in children.OrderBy(x => x.Name, Names))
                Walk(child, workshop, depth + 1, json, visited, list, warnings);
        }
        catch (Exception e) { warnings.Add("无法扫描 " + dir.FullName + "：" + Short(e.Message, 140)); }
    }

    static bool LooksLikeManifest(FileInfo f, Dictionary<string, FileInfo> files)
    {
        string stem = Path.GetFileNameWithoutExtension(f.Name);
        return Names.Equals(stem, "mod_manifest") || Names.Equals(stem, "manifest")
            || files.ContainsKey(stem + ".dll") || files.ContainsKey(stem + ".pck");
    }

    static ModItem ReadManifest(FileInfo f, string workshop, Dictionary<string, FileInfo> files,
                                JavaScriptSerializer json, List<string> warnings)
    {
        bool candidate = LooksLikeManifest(f, files);
        if (f.Length > MaxManifestBytes)
        {
            if (candidate) warnings.Add("清单超过 1 MB，已跳过：" + f.FullName);
            return null;
        }
        var raw = json.DeserializeObject(File.ReadAllText(f.FullName, Encoding.UTF8)) as JsonMap;
        if (raw == null)
        {
            if (candidate) warnings.Add("清单不是 JSON 对象：" + f.FullName);
            return null;
        }
        var fields = new JsonMap(Names);
        foreach (var p in raw) fields[p.Key] = p.Value;
        bool flags = Get(fields, "has_dll", "hasDll", "has_pck", "hasPck") != null;
        string id = Get(fields, "id") as string;
        if (String.IsNullOrWhiteSpace(id) || id.Length > 512 || id.Any(Char.IsControl))
        {
            if (candidate || flags) warnings.Add("清单缺少有效的 MOD ID：" + f.FullName);
            return null;
        }
        // Localization files, card catalogs and mod settings can also have an id.
        if (!flags && !(candidate && Get(fields, "name", "author", "version", "dependencies") != null)) return null;
        var mod = new ModItem {
            id = id, name = Field(fields, "name"), author = Field(fields, "author"),
            version = Field(fields, "version"), description = Short(Field(fields, "description"), 16384),
            source = workshop.Length == 0 ? "mods_directory" : "steam_workshop",
            workshop = workshop, path = f.DirectoryName, manifest = f.FullName,
            minGame = Short(Field(fields, "min_game_version", "minGameVersion"),96),
            gameplay = Flag(fields, "affects_gameplay", "affectsGameplay")
        };
        // These aliases are intentionally conservative. A MOD's own version is
        // never treated as a game version, so ordinary semantic versions do not
        // get a false branch warning.
        mod.targetGame = Short(Field(fields,"target_game_version","targetGameVersion","game_version","gameVersion","supported_game_version","supportedGameVersion"),96);
        mod.gameBranch = Short(Field(fields,"game_branch","gameBranch","target_game_branch","targetGameBranch","supported_game_branch","supportedGameBranch","target_branch","targetBranch","supported_branch","supportedBranch"),96);
        mod.gameChannel = Short(Field(fields,"game_channel","gameChannel","target_game_channel","targetGameChannel"),96);
        mod.minBranch = Short(Field(fields,"game_branch_min","gameBranchMin","min_game_branch","minGameBranch"),96);
        mod.maxBranch = Short(Field(fields,"game_branch_max","gameBranchMax","max_game_branch","maxGameBranch"),96);
        mod.gameBranches=GameValues(Get(fields,"supported_game_branches","supportedGameBranches","supported_branches","supportedBranches","game_branches","gameBranches","game_branch","gameBranch"));
        mod.gameVersions=GameValues(Get(fields,"supported_game_versions","supportedGameVersions","game_versions","gameVersions","supported_game_version","supportedGameVersion","game_version","gameVersion"));
        if(mod.gameBranch=="" && Flag(fields,"requires_game_beta","requiresGameBeta","requires_beta_branch","requiresBetaBranch")==true)mod.gameBranch="public-beta";
        if (mod.name == "") mod.name = id;
        foreach(string k in new[]{"tags","categories","category","mod_type","modType"}){
            object value=Get(fields,k);
            var group=value as object[];
            foreach(string name in group==null?new[]{value as string}:group.OfType<string>()){
                if(String.IsNullOrWhiteSpace(name)||name.Length>256)continue;
                foreach(string tag in name.Split(',','，',';')){
                    string t=tag.Trim();
                    if(t.Length>0&&t.Length<=80&&mod.manifestTags.Count<32&&!mod.manifestTags.Contains(t))mod.manifestTags.Add(t);
                }
            }
        }
        if (!flags) mod.warnings.Add("清单未声明 has_dll 或 has_pck。");
        bool? dll = Flag(fields, "has_dll", "hasDll"), pck = Flag(fields, "has_pck", "hasPck");
        mod.dll=dll==true;mod.pck=pck==true;
        mod.maxGame=Short(Field(fields,"max_game_version","maxGameVersion"),96);
        foreach(string key in new[]{"conflicts","incompatible","incompatible_with","incompatible_mods","conflicts_with","incompatibilities"})
            IDs(Get(fields,key),mod.conflicts);
        IDs(Get(fields,"load_before","loadBefore"),mod.before);
        IDs(Get(fields,"load_after","loadAfter"),mod.after);
        foreach(var file in files.Values.Where(x=>Names.Equals(x.Name,id+".dll")||Names.Equals(x.Name,id+".pck")||x==f))mod.bytes+=file.Length;
        // Data-only translation packs can legitimately declare both flags false.
        var stamp = f.LastWriteTime;
        CheckPayload(id, ".dll", dll, files, mod, ref stamp);
        CheckPayload(id, ".pck", pck, files, mod, ref stamp);
        mod.fileStamp=String.Join("-",files.Values.Where(x=>Names.Equals(x.Name,id+".dll")||Names.Equals(x.Name,id+".pck")||x==f).OrderBy(x=>x.Name,Names).Select(x=>x.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)));
        mod.created = f.CreationTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
        mod.updated = stamp.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        ReadDeps(mod, Get(fields, "dependencies"), false);
        ReadDeps(mod, Get(fields, "optional_dependencies", "optionalDependencies"), true);
        SetCover(mod, files);
        return mod;
    }

    static string[] GameValues(object raw){
        var array=raw as object[];
        if(array==null)array=new object[]{raw};
        if(array.Length>96||array.Any(v=>!(v is string)||((string)v).Length>96))return new string[0];
        return array.Cast<string>().Select(v=>v.Trim()).Where(v=>v!="").Distinct(Names).ToArray();
    }

    static void CheckPayload(string id, string ext, bool? required, Dictionary<string, FileInfo> files,
                             ModItem mod, ref DateTime stamp)
    {
        if (required != true) return;
        FileInfo f;
        // Look up the basename in the directory listing, never treat a manifest ID as a path.
        if (!files.TryGetValue(id + ext, out f)) mod.warnings.Add("缺少文件 " + id + ext);
        else if (f.Length == 0) mod.warnings.Add("空文件 " + f.Name);
        else if (f.LastWriteTime > stamp) stamp = f.LastWriteTime;
    }

    static void IDs(object raw,List<string> dest)
    {
        if(raw==null)return;
        var list=raw as IList;
        if(list!=null){foreach(object item in list)IDs(item,dest);return;}
        var obj=raw as JsonMap;
        string v=obj==null?raw as string:Field(obj,"id","mod_id","modId");
        if(!String.IsNullOrWhiteSpace(v)&&v.Length<513&&!dest.Contains(v.Trim()))dest.Add(v.Trim());
    }
    static void ReadDeps(ModItem mod, object raw, bool optional)
    {
        if (raw == null) return;
        var array = raw as IList;
        if (array == null) { mod.warnings.Add("清单中的依赖列表格式异常。"); return; }
        foreach (object obj in array)
        {
            var dep = new ModDependency { optional = optional };
            if (obj is string) dep.id = ((string)obj).Trim();
            else if (obj is JsonMap)
            {
                var values = (JsonMap)obj;
                dep.id = Field(values, "id");
                dep.min = Field(values, "min_version", "minVersion", "version");
                dep.max = Field(values, "max_version", "maxVersion");
                dep.optional |= Flag(values, "optional", "is_optional", "isOptional") == true;
            }
            if (dep.id.Length > 0) mod.deps.Add(dep);
            else mod.warnings.Add("无法识别清单中的一项依赖。");
        }
    }

    static object Get(JsonMap map, params string[] keys)
    {
        object v;
        foreach (string k in keys) if (map.TryGetValue(k, out v) && v != null) return v;
        return null;
    }

    static string Field(JsonMap map, params string[] keys)
    {
        object v = Get(map, keys);
        return v is IList || v is JsonMap ? "" : (Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Trim();
    }

    static bool? Flag(JsonMap map, params string[] keys)
    {
        bool result;
        return Boolean.TryParse(Field(map, keys), out result) ? (bool?)result : null;
    }

    static string Short(string value, int max)
    {
        if (value.Length <= max) return value;
        return value.Substring(0, Char.IsHighSurrogate(value[max - 1]) ? max - 1 : max) + "…";
    }

    static void SetCover(ModItem mod, Dictionary<string, FileInfo> files)
    {
        foreach (string stem in CoverNames)
        foreach (string ext in new[] { ".png", ".jpg", ".jpeg" })
        {
            FileInfo file;
            if (!files.TryGetValue(stem + ext, out file) || file.Length > 12 * 1024 * 1024 || file.Length == 0) continue;
            try
            {
                using (var stream = File.OpenRead(file.FullName))
                using (var src = Image.FromStream(stream, false, false))
                {
                    if (src.Width < 1 || src.Height < 1 || (long)src.Width * src.Height > 24000000) continue;
                    mod.cover = file.FullName;
                    double ratio = Math.Min(1, 192.0 / Math.Max(src.Width, src.Height));
                    int w = Math.Max(1, (int)(src.Width * ratio)), h = Math.Max(1, (int)(src.Height * ratio));
                    using (var thumb = new Bitmap(w, h))
                    using (var buf = new MemoryStream())
                    {
                        using (var g = Graphics.FromImage(thumb))
                        {
                            g.Clear(Color.FromArgb(31, 26, 29));
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(src, 0, 0, w, h);
                        }
                        thumb.Save(buf, ImageFormat.Jpeg);
                        mod.image = "data:image/jpeg;base64," + Convert.ToBase64String(buf.ToArray());
                    }
                    return;
                }
            }
            catch (Exception) { mod.cover = ""; } // A bad preview must not hide the mod.
        }
    }
}
