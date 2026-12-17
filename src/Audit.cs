using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// All indexes are read as plain data. This code never loads any MOD assembly.
internal sealed class ResourceAudit
{
    static readonly Encoding Strict=new UTF8Encoding(false,true);
    static readonly StringComparer Ord=StringComparer.Ordinal;
    static readonly HashSet<string> Metadata=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "project.binary","project.godot","icon.svg","icon.png","icon.svg.import","icon.png.import",
        "mod_image.png","mod_image.png.import","mod_manifest.json","manifest.json",
        ".godot/uid_cache.bin",".godot/global_script_class_cache.cfg",".godot/extension_list.cfg",
        ".godot/scene_groups_cache.cfg",".godot/editor/filesystem_cache8",".godot/.gdignore"
    };
    static readonly Regex ImportTarget=new Regex(@"(?m)^\s*path(?:\.[a-z0-9]+)?\s*=\s*""res://([^""\r\n]+)""",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200));
    class Item
    {
        public int mod;
        public string path,file,hash;
        public long offset,size;
        public bool encrypted,removed,parsed;
        public Dictionary<string,string> text;
    }
    class Detail
    {
        public string path,detail,kind;
        public int level,changes;
        public string[] samples;
    }
    class Pair
    {
        public int a,b,level,count;
        public List<Detail> files=new List<Detail>();
        public Pair(int i,int j){a=i;b=j;}
    }
    readonly List<ModItem> mods;
    readonly Dictionary<string,List<Item>> resources=new Dictionary<string,List<Item>>(Ord);
    readonly Dictionary<long,Pair> pairs=new Dictionary<long,Pair>();
    readonly List<string> warnings=new List<string>();
    int readCount,indexed,ignored,entries,eligible,common;
    long textLeft=36L*1024*1024;
    const int MaxEntries=350000, MaxCompare=80000, MaxGroups=3000;
    public ResourceAudit(List<ModItem> items){mods=items;}
    public object Catalog(int i){
        var m=mods[i];
        var f=new DirectoryInfo(m.path).GetFiles().FirstOrDefault(a=>String.Equals(a.Name,m.id+".pck",StringComparison.OrdinalIgnoreCase)&&(a.Attributes&FileAttributes.ReparsePoint)==0);
        if(f==null)return new {entries=0,files=new string[0]};
        ReadIndex(i,f.FullName);
        return new {entries=entries,files=resources.Keys.OrderBy(x=>x).Take(18000).ToArray()};
    }
    static bool Useful(string p){
        if(Metadata.Contains(p) || p.StartsWith("packages/",StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(".godot/imported/icon.svg-",StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(".godot/imported/icon.png-",StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(".godot/imported/mod_image.png-",StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(".godot/editor/",StringComparison.OrdinalIgnoreCase))return false;
        return !p.EndsWith(".cs",StringComparison.OrdinalIgnoreCase)&&!p.EndsWith(".uid",StringComparison.OrdinalIgnoreCase)
            && !p.EndsWith(".csproj",StringComparison.OrdinalIgnoreCase);
    }
    static string Normalize(string p){
        p=p.TrimEnd('\0').Replace('\\','/');
        if(p.StartsWith("res://",StringComparison.Ordinal))p=p.Substring(6);
        while(p.StartsWith("./",StringComparison.Ordinal))p=p.Substring(2);
        return p;
    }
    void ReadIndex(int i,string path){
        var add=new Dictionary<string,Item>(Ord);
        using(FileStream f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan))
        using(BinaryReader br=new BinaryReader(f,Strict)){
            if(f.Length<100 || br.ReadUInt32()!=0x43504447)throw new InvalidDataException("不是可识别的 GDPC 包");
            uint format=br.ReadUInt32();
            if(format!=2 && format!=3)throw new InvalidDataException("此版本暂不支持（PCK "+format+"）");
            f.Position=20;
            uint flags=br.ReadUInt32();
            if((flags&1)!=0)throw new InvalidDataException("目录已加密，未读取");
            long fileBase=br.ReadInt64();
            long directory=format==3?br.ReadInt64():96;
            if(fileBase<0||fileBase>f.Length||directory<96||directory>f.Length-4)throw new InvalidDataException("目录偏移异常");
            f.Position=directory;
            uint count=br.ReadUInt32();
            if(count>150000||entries+count>MaxEntries || (long)count*40>f.Length-f.Position)throw new InvalidDataException("资源条目数超出范围");
            long indexSize=0;
            for(int n=0;n<count;n++){
                int length=br.ReadInt32();
                if(length<=0||length>4096||f.Position+length+36>f.Length||(indexSize+=length)>32*1024*1024)
                    throw new InvalidDataException("资源目录不完整");
                string key=Normalize(Strict.GetString(br.ReadBytes(length)));
                long pos=br.ReadInt64(),len=br.ReadInt64();byte[] md5=br.ReadBytes(16);uint kind=br.ReadUInt32();
                if(key==""||key.Any(Char.IsControl))continue;
                if(pos<0||len<0||pos>f.Length-fileBase||len>f.Length-fileBase-pos)throw new InvalidDataException("资源偏移或长度异常");
                if(!Useful(key)){ignored++;continue;}
                if(md5.Length!=16)throw new EndOfStreamException();
                add[key]=new Item{path=key,file=path,mod=i,offset=fileBase+pos,size=len,
                    encrypted=(kind&1)!=0,removed=(kind&2)!=0,hash=md5.Any(b=>b!=0)?BitConverter.ToString(md5):""};
            }
            entries+=(int)count;
        }
        foreach(var kv in add){
            List<Item> group;
            if(!resources.TryGetValue(kv.Key,out group))resources[kv.Key]=group=new List<Item>(1);
            group.Add(kv.Value);
        }
        mods[i].resources=add.Count;
        indexed++;
    }
    static object Get(Map x,string key){object v;return x!=null&&x.TryGetValue(key,out v)?v:null;}
    static string AsText(object v){return Convert.ToString(v,CultureInfo.InvariantCulture)??"";}
    static string Rect(Map row,string key){
        var map=Get(row,key) as Map;
        if(map==null)return "";
        return String.Join(",",new[]{"x","y","w","h"}.Select(n=>AsText(Get(map,n))));
    }
    // Comparing regions, not pixel hashes, distinguishes atlas layout conflicts
    // from intentional card replacements with unchanged coordinates.
    static Dictionary<string,string> Atlas(Map json){
        var pages=Get(json,"textures") as object[];if(pages==null)return null;
        var values=new Dictionary<string,string>(Ord);
        foreach(var page in pages.OfType<Map>()){
            object[] sprites=Get(page,"sprites") as object[];if(sprites==null)continue;
            string file=AsText(Get(page,"image"))+" "+Rect(page,"size");
            foreach(var sprite in sprites.OfType<Map>()){
                var name=Get(sprite,"filename") as string;
                if(String.IsNullOrEmpty(name)||name.Length>1024||Get(sprite,"region")==null)continue;
                values[name]=file+"|"+Rect(sprite,"region")+"|"+Rect(sprite,"margin")+"|"+AsText(Get(sprite,"rotated"));
            }
        }
        return values.Count==0?null:values;
    }
    Dictionary<string,string> ReadText(Item x){
        if(x.parsed)return x.text;
        x.parsed=true;
        if(x.encrypted||x.removed||x.size<1||x.size>2*1024*1024||x.size>textLeft)return null;
        textLeft-=x.size;
        try{
            string content;
            using(var f=File.OpenRead(x.file))using(var br=new BinaryReader(f)){
                f.Position=x.offset;content=Strict.GetString(br.ReadBytes((int)x.size)).TrimStart('\ufeff').TrimEnd('\0');
            }
            if(x.path.EndsWith(".import")||x.path.EndsWith(".remap")){
                var matches=ImportTarget.Matches(content);
                if(matches.Count==0)return null;
                var targets=new Dictionary<string,string>();
                foreach(Match match in matches)targets[match.Groups[1].Value]="";
                return x.text=targets;
            }
            var serializer=new JavaScriptSerializer{MaxJsonLength=2*1024*1024,RecursionLimit=40};
            var obj=serializer.DeserializeObject(content) as Map;
            if(obj==null||obj.Count>25000)return null;
            if(x.path.EndsWith(".tpsheet"))return x.text=Atlas(obj);
            var result=new Dictionary<string,string>(Ord);
            foreach(var row in obj)result[row.Key]=serializer.Serialize(row.Value);
            return x.text=result;
        }catch{return null;}
    }
    static string Short(string s,int n){return s.Length<=n?s:s.Substring(0,Char.IsHighSurrogate(s[n-1])?n-1:n)+"…";}
    static string[] Sample(IEnumerable<string> values){return values.Take(4).Select(k=>Short(k,130)).ToArray();}
    Detail Difference(Item x,Item y){
        if(x.removed==y.removed&&x.size==y.size&&x.hash!=""&&x.hash==y.hash)return null;
        string p=x.path;
        var d=new Detail{path=Short(p,420),kind="resource",level=2,detail="同一路径提供了不同的资源，可能互相覆盖。",samples=new string[0]};
        if(x.removed||y.removed){
            d.kind="remove";d.detail="一方声明删除该路径，另一方也提供此资源。";return d;
        }
        bool atlas=p.EndsWith(".tpsheet"),json=p.EndsWith(".json"),remap=p.EndsWith(".import")||p.EndsWith(".remap");
        if(atlas||json||remap){
            var a=ReadText(x);var b=ReadText(y);
            if(a!=null&&b!=null){
                var both=a.Keys.Intersect(b.Keys,Ord).ToArray();
                var changed=both.Where(key=>a[key]!=b[key]).ToArray();
                int left=a.Count-both.Length,right=b.Count-both.Length;
                if(changed.Length==0&&left==0&&right==0)return null;
                d.changes=changed.Length;
                d.samples=changed.Length==0?Sample(a.Keys.Except(b.Keys).Concat(b.Keys.Except(a.Keys))):Sample(changed);
                if(remap){
                    d.kind="remap";d.detail="同一引入路径指向不同的资源文件。";return d;
                }
                if(atlas){
                    d.kind="atlas";
                    d.detail=changed.Length+" 个同名图块的位置或图集信息不同"+(left+right>0?"，另有 "+(left+right)+" 个仅在一方出现":"")+"。若游戏按整张图集加载，可能出现错图或缺图。";
                    return d;
                }
                d.kind="json";
                bool text=p.IndexOf("localization/",StringComparison.OrdinalIgnoreCase)>=0;
                d.level=changed.Length>0&&!text?2:1;
                d.detail=(text?"本地化文本":"JSON 数据")+"中 "+changed.Length+" 个同名键的值不同，另有 "+(left+right)+" 个键仅在一方出现。";
                return d;
            }
            if(remap){d.level=1;d.kind="remap";d.detail="导入信息有差异，无法确认目标资源是否相同。";}
            else if(json){d.level=1;d.kind="json";d.detail="JSON 文件不同，未能逐项比较。";}
        }
        if(x.hash==""||y.hash==""){d.level=1;d.detail="同一路径缺少可比对的校验值，请核实。";}
        return d;
    }
    bool Compare(){
        int comparisons=0,details=0;
        foreach(List<Item> group in resources.Values){
            if(group.Count<2)continue;common++;
            for(int i=0;i<group.Count-1;i++)for(int j=i+1;j<group.Count;j++){
                if(++comparisons>MaxCompare)return false;
                Item x=group[i],y=group[j];
                var d=Difference(x,y);
                if(d==null){readCount++;continue;}
                long k=((long)x.mod<<32)+(uint)y.mod;
                Pair pair;
                if(!pairs.TryGetValue(k,out pair)){
                    if(pairs.Count>=MaxGroups)return false;
                    pairs[k]=pair=new Pair(x.mod,y.mod);
                }
                pair.count++;
                pair.level=Math.Max(pair.level,d.level);
                if(pair.files.Count<100 && details<5000){pair.files.Add(d);details++;}
                else if(d.kind=="atlas"||d.level>pair.files.Select(t=>t.level).DefaultIfEmpty(0).Min()){
                    int idx=pair.files.FindLastIndex(t=>t.kind!="atlas"&&t.level<=d.level);
                    if(idx>=0)pair.files[idx]=d;
                }
            }
        }
        return true;
    }
    public object Run(){
        for(int i=0;i<mods.Count;i++){
            var m=mods[i];
            if(!m.pck)continue;
            eligible++;
            if(m.id.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
            string path=Path.Combine(m.path,m.id+".pck");
            if(!File.Exists(path))continue;
            try{
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("已跳过链接");
                ReadIndex(i,path);
            }catch(Exception ex){warnings.Add(m.id+" · "+Short(ex.Message,135));}
        }
        if(!Compare())warnings.Add("同名资源过多，已达到分析上限，报告为部分结果。");
        foreach(var p in pairs.Values)p.files=p.files.OrderByDescending(d=>d.kind=="atlas").ThenByDescending(d=>d.level).ThenByDescending(d=>d.changes).ToList();
        return new{pairs=pairs.Values.OrderByDescending(o=>o.level).ThenByDescending(o=>o.count).ToArray(),
            warnings=warnings,packs=eligible,read=indexed,entries=entries,ignored=ignored,common=common,identical=readCount};
    }
}
internal static class LogReview {
    static readonly Regex Warning=new Regex(@"(?i)^\s*(?:\[(?:error|warn|warning|fatal)\]|(?:error|warning|fatal):)|(?:^| )[\w.]+Exception:",RegexOptions.CultureInvariant);
    static readonly Regex Ws=new Regex(@"(?i)2868840[\\/](\d+)[\\/]");
    static readonly Regex Account=new Regex(@"\b[0-9]{16,20}\b");
    public static object Load(string root,List<ModItem> mods){
        string file=Path.Combine(root,"logs","godot.log");
        if(!File.Exists(file))return new{time="",items=new object[0],total=0};
        var lines=new List<string>();
        using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(fs.Length>4*1024*1024)fs.Seek(-4*1024*1024,SeekOrigin.End);
            using(var reader=new StreamReader(fs,Encoding.UTF8,true)){
                while(!reader.EndOfStream&&lines.Count<80000)lines.Add(reader.ReadLine()??"");
            }
        }
        int total=0;
        var items=new List<object>();var seen=new HashSet<string>();
        for(int n=lines.Count-1;n>=0;n--){
            string text=lines[n].Trim();
            if(text.Length>2048)text=text.Substring(0,2048);
            if(!Warning.IsMatch(text)||text.StartsWith("at ")||text.StartsWith("System.")&&n>0&&Warning.IsMatch(lines[n-1]))continue;
            Match tag=Ws.Match(text);
            int id=-1;
            if(tag.Success)id=mods.FindIndex(m=>m.workshop==tag.Groups[1].Value);
            if(id<0)id=mods.FindIndex(m=>m.id.Length>2&&text.IndexOf("["+m.id+"]",StringComparison.OrdinalIgnoreCase)>=0);
            if(id<0)id=mods.FindIndex(m=>text.IndexOf(m.id+".dll",StringComparison.OrdinalIgnoreCase)>=0||text.IndexOf(m.id+".pck",StringComparison.OrdinalIgnoreCase)>=0);
            if(id<0 && !Regex.IsMatch(text,@"(?i)(mod\s|modding|harmony|\.pck\b|\.dll\b|workshop|modded|patching|missingmethod|typeload|manifest)"))continue;
            if(tag.Success)text=text.Substring(0,Math.Max(0,text.LastIndexOf(" ",tag.Index)+1))+"…/workshop/"+text.Substring(tag.Index);
            text=Account.Replace(text.Replace(root,"%SlayTheSpire2%").Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"%USERPROFILE%"),"…");
            if(!seen.Add(text))continue;
            total++;
            if(items.Count<40)items.Add(new{index=id,message=text.Length>410?text.Substring(0,410)+"…":text});
        }
        return new {time=File.GetLastWriteTime(file).ToString("yyyy-MM-dd HH:mm"),items=items,total=total};
    }
}

