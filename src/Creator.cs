using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
#if FULL_DESKTOP
using PhotoSauce.MagicScaler;
#endif
using Map=System.Collections.Generic.Dictionary<string,object>;

// The UI uses the actual Steamworks call boundary, never translated error
// text, to decide if a new item or submission may already exist.
sealed class PublishIssue : IOException
{
    public readonly string Stage,NewId;
    public PublishIssue(string stage,string newId,Exception reason)
        :base((newId==""?"":"Steam 已创建项目 "+newId+"。\n")+reason.Message,reason){
        Stage=stage;NewId=newId;
    }
}
sealed class PublishDraft
{
    static readonly Encoding U8=new UTF8Encoding(false,true);
    public readonly ulong Id;
    public readonly string Title,Description,Note;
    public readonly string Language;
    public readonly int Visibility;
    public readonly string[] Tags;
    public readonly ulong[] Dependencies;
    public readonly int[] Descriptors;
    public readonly string Expected;
    static string Field(Map data,string key,int max)
    {
        object v;
        string s=data.TryGetValue(key,out v)?(v as string??"").Trim():"";
        if(s.Contains("\0")||U8.GetByteCount(s)>max)throw new InvalidDataException("存在无效字符或字段过长，请检查标题、简介、标签和更新说明。");
        return s;
    }
    public PublishDraft(Map data)
    {
        string id=Field(data,"workshop",20);
        Id=id==""?0:SteamBridge.Identifier(id);
        string mode=Field(data,"intent",20);
        if(mode!=""&&mode!=(Id==0?"new":"update"))throw new InvalidDataException("发布方式与工坊目标不匹配，请重新选择。");
        Expected=Field(data,"expected",32);
        Dependencies=Field(data,"dependencies",2048).Split(new[]{',','，',' ','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries)
            .Select(SteamBridge.Identifier).Distinct().ToArray();
        if(Dependencies.Length>50||Dependencies.Contains(Id))throw new InvalidDataException("最多添加 50 个工坊前置，并且不能引用自己。");
        object raw;object[] labels=data.TryGetValue("descriptors",out raw)?raw as object[]:new object[0];
        if(labels==null||labels.Any(v=>!(v is int)||(int)v<1||(int)v>5))throw new InvalidDataException("内容标识无效。");
        Descriptors=labels.Cast<int>().Distinct().ToArray();
        Title=Field(data,"title",128);
        Description=Field(data,"description",7999);Note=Field(data,"note",7999);
        Language=Field(data,"language",32).ToLowerInvariant();
        if(Language=="")Language="english";
        if(!new[]{"english","schinese","tchinese","japanese","koreana","thai","bulgarian","czech","danish","dutch","finnish","french","german","greek","hungarian","italian","norwegian","polish","portuguese","brazilian","romanian","russian","spanish","latam","swedish","turkish","ukrainian","vietnamese"}.Contains(Language))
            throw new InvalidDataException("作品语言无效，请从语言分类中选择。");
        if(Id==0&&Title=="")throw new InvalidDataException("新作品需要填写标题。");
        if(Title.Any(Char.IsControl))throw new InvalidDataException("标题含有无法支持的字符。");
        if(Note=="")throw new InvalidDataException("请写一段简短的更新说明。");
        if(!data.ContainsKey("visibility")||!(data["visibility"] is int))throw new InvalidDataException("请选择可见性。");
        Visibility=(int)data["visibility"];
        if(Visibility<(Id==0?0:-1)||Visibility>3)throw new InvalidDataException("可见性选项无效。");
        Tags=Field(data,"tags",1024).Split(new[]{',','，'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(Tags.Length>32||Tags.Any(x=>U8.GetByteCount(x)>100||x.Any(Char.IsControl)))
            throw new InvalidDataException("标签超过 32 个、过长或包含无效字符。");
        if(!data.ContainsKey("confirm")||!Object.Equals(data["confirm"],true))
           throw new InvalidDataException("需要先确认作品、文件和可见性。");
    }
}
sealed class Studio
{
    public string Folder="";
    ContentSet files;
    AuthorWorkspace workspace;
    byte[] cover;
    string coverExt,autoImage="",staging="",archive="",digest="",createdId="";
    public void Clear()
    {
        cover=null;coverExt="";files=null;workspace=null;Folder="";autoImage="";archive=digest=createdId="";
        if(staging!=""){LocalMods.Cleanup(staging);staging="";}
    }
    static string Temp()
    {
        string value=LocalMods.Under(Entry.Home,@".SpireModDesk\prepare-"+Guid.NewGuid().ToString("N"));
        LocalMods.CheckParents(value);
        if(File.Exists(value)||Directory.Exists(value))throw new IOException("暂存目录已存在。");
        return value;
    }
    public object Inspect(string folder,List<string> workshops)
    {
        Clear();
        if(String.IsNullOrEmpty(folder))throw new InvalidOperationException("请选择作品目录或 ZIP 文件。");
        string source=Path.GetFullPath(folder);
        if(workshops.Any(p=>FolderLibrary.Below(source,p))||Regex.IsMatch(source,@"(?i)[\\/]workshop[\\/]content[\\/]\d+[\\/]"))
            throw new InvalidOperationException("请选择你自己的分发包，不能直接发布来自工坊订阅目录的文件。");
        try{
            int excluded=0;
            if(File.Exists(source)){
                staging=Temp();archive=source;
                excluded=LocalMods.ExpandForAuthor(archive,staging,out digest);
                source=LocalMods.Under(staging,"Files");
            }
            workspace=new AuthorWorkspace(source);
            files=new ContentSet(workspace.Content,true);Folder=Path.GetFullPath(folder);
            autoImage=workspace.Image;
            if(autoImage=="")autoImage=AuthorWorkspace.AnimatedCovers
                .Select(s=>Path.Combine(workspace.Content,s)).FirstOrDefault(File.Exists)??"";
            if(autoImage=="")autoImage=files.Mod.cover;
            if(autoImage=="")autoImage=new[]{"image.png","image.jpg","image.jpeg","cover.png","preview.png","mod_image.png"}
                .Select(s=>Path.Combine(workspace.Content,s)).FirstOrDefault(File.Exists)??"";
            var m=files.Mod;
            var members=files.Members;
            var bundledIds=new HashSet<string>(members.Select(x=>x.id),StringComparer.OrdinalIgnoreCase);
            var required=members.SelectMany(x=>x.deps).Where(d=>!d.optional&&!bundledIds.Contains(d.id))
                .Select(d=>d.id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return new {root=Folder,id=m.id,name=m.name,version=m.version,description=m.description,dll=m.dll,bytes=files.Size,
                members=members.Select(x=>new{x.id,x.name,x.version,folder=x==m?"":x.path.Substring(files.Root.Length+1)}).ToArray(),
                files=files.Items,excluded=files.Excluded+excluded,omitted=files.Omitted,
                warnings=members.SelectMany(x=>x.warnings.Select(w=>x==m?w:x.id+" · "+w)).Concat(workspace.Notes).ToArray(),
                key=files.ContentKey,source=archive!=""?"zip":workspace.Official?"workspace":"folder",official=workspace.Official,hasImage=autoImage!="",
                hints=workspace.Hints,linked=workspace.Id,lastKey=workspace.LastKey,requires=required};
        }
        catch{Clear();throw;}
    }
    public object UseBundled()
    {
        if(autoImage=="")throw new InvalidOperationException("分发包中没有可用的预览图。");
        return SetCover(autoImage);
    }
    const int PhotoLimit=1024*1024;
    static byte[] Compress(Image src,out int width,out int height,out string type)
    {
        var codec=ImageCodecInfo.GetImageEncoders().First(x=>x.MimeType=="image/jpeg");
        double ratio=Math.Min(1,1800.0/Math.Max(src.Width,src.Height));
        for(int n=0;n<6;n++,ratio*=.78)
        {
            width=Math.Max(1,(int)Math.Round(src.Width*ratio));height=Math.Max(1,(int)Math.Round(src.Height*ratio));
            using(var pic=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            using(var g=Graphics.FromImage(pic))
            {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                if(src.RawFormat.Guid==ImageFormat.Png.Guid){
                    g.DrawImage(src,0,0,width,height);
                    using(var ms=new MemoryStream()){
                        pic.Save(ms,ImageFormat.Png);
                        if(ms.Length<PhotoLimit){type="png";return ms.ToArray();}
                    }
                }
                g.Clear(Color.FromArgb(35,25,34));g.DrawImage(src,0,0,width,height);
                foreach(long quality in new long[]{94,87,79}){
                    using(var pars=new EncoderParameters(1))
                    using(var ms=new MemoryStream()){
                        pars.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,quality);
                        pic.Save(ms,codec,pars);
                        if(ms.Length<PhotoLimit){type="jpeg";return ms.ToArray();}
                    }
                }
            }
        }
        throw new InvalidDataException("预览图太大，请换一张更小的图片。");
    }
    // Re-encode from the original on each attempt. The static photo encoder
    // draws a single frame, so a GIF must never fall back to that path.
    static byte[] CompressGif(byte[] source,int frames,ref int width,ref int height)
    {
#if FULL_DESKTOP
        // Bound the work for highly compressed animations. Start with an
        // estimate, then use the actual encoded size for the next scale.
        long pixels=(long)width*height*frames;
        if(pixels>240000000L||frames>1200)
            throw new InvalidDataException("GIF 太长或分辨率过高，请缩短动画或降低分辨率后再试。");
        double scale=Math.Min(1,Math.Min(1800.0/Math.Max(width,height),Math.Sqrt(12000000.0/pixels)));
        scale=Math.Min(scale,Math.Sqrt((double)PhotoLimit/source.Length));
        for(int attempt=0;attempt<5;attempt++){
            var settings=new ProcessImageSettings{
                Width=Math.Max(1,(int)Math.Round(width*scale)),
                Height=Math.Max(1,(int)Math.Round(height*scale)),
                ResizeMode=CropScaleMode.Max,
                DecoderOptions=new GifDecoderOptions(Range.All,false),
                EncoderOptions=new GifEncoderOptions(attempt<2?256:128,null,DitherMode.None)
            };
            if(!settings.TrySetEncoderFormat("image/gif"))break;
            using(var output=new MemoryStream()){
                MagicImageProcessor.ProcessImage(source,output,settings);
                if(output.Length>=PhotoLimit){
                    scale*=Math.Min(.85,.93*Math.Sqrt((double)PhotoLimit/output.Length));
                    continue;
                }
                output.Position=0;
                using(var check=Image.FromStream(output,false,true)){
                    if(check.RawFormat.Guid!=ImageFormat.Gif.Guid||check.GetFrameCount(FrameDimension.Time)!=frames)break;
                    width=check.Width;height=check.Height;
                    return output.ToArray();
                }
            }
        }
#endif
        throw new InvalidDataException("无法在保留动画的情况下压缩封面，请选用小于 1 MB 的 GIF。");
    }
    public object SetCover(string file)
    {
        if(file==""){cover=null;coverExt="";return null;}
        if(files==null)throw new InvalidOperationException("请先选择作品。");
        var f=new FileInfo(file);LocalMods.CheckParents(f.DirectoryName);
        if(!f.Exists||f.Length<12||f.Length>48L*1024*1024||(f.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("请选择不超过 48 MB 的 JPG、PNG 或 GIF 普通图片文件。");
        byte[] bytes;
        using(var input=File.OpenRead(f.FullName))
        using(var reader=new BinaryReader(input)){
            if(input.Length!=f.Length)throw new IOException("图片已变更，请重新选择。");
            bytes=reader.ReadBytes((int)f.Length);
            if(bytes.Length!=f.Length)throw new IOException("图片已变更，请重新选择。");
        }
        bool jpeg=bytes[0]==255&&bytes[1]==216,png=bytes[0]==137&&bytes[1]==80&&bytes[2]==78&&bytes[3]==71;
        string header=Encoding.ASCII.GetString(bytes,0,6);
        bool gif=header=="GIF87a"||header=="GIF89a";
        if(!jpeg&&!png&&!gif)throw new InvalidDataException("请选择 JPG、PNG 或 GIF 图片。");
        // Check the GIF logical screen before the decoder allocates a canvas.
        if(gif&&(long)BitConverter.ToUInt16(bytes,6)*BitConverter.ToUInt16(bytes,8)>48000000)
            throw new InvalidDataException("封面尺寸无效或超过 4800 万像素。");
        int width,height,frames=1;
        string ext=gif?"gif":jpeg?"jpeg":"png";
        bool compressed;
        try{
            using(var m=new MemoryStream(bytes,false))
            using(var image=Image.FromStream(m,false,gif)){
                width=image.Width;height=image.Height;
                if(width<1||height<1||(long)width*height>48000000)
                    throw new InvalidDataException("封面尺寸无效或超过 4800 万像素。");
                if(image.RawFormat.Guid!=(gif?ImageFormat.Gif:jpeg?ImageFormat.Jpeg:ImageFormat.Png).Guid)
                    throw new InvalidDataException("请选择 JPG、PNG 或 GIF 图片。");
                compressed=bytes.Length>=PhotoLimit||Math.Max(width,height)>8192;
                if(gif){
                    frames=image.GetFrameCount(FrameDimension.Time);
                    if(compressed)bytes=CompressGif(bytes,frames,ref width,ref height);
                }else if(compressed)bytes=Compress(image,out width,out height,out ext);
                else using(var probe=new Bitmap(image,16,16)){probe.GetPixel(0,0);}
            }
        }catch(InvalidDataException){throw;}
        catch(Exception ex){throw new InvalidDataException("封面无法解码，请重新导出 JPG、PNG 或 GIF 后再试。",ex);}
        // Commit only after validation so cancelling or failing to replace a
        // picture cannot desynchronize the editor and the upload.
        var result=new {name=f.Name,width,height,frames,bytes=bytes.Length,compressed,format=ext,
            data="data:image/"+ext+";base64,"+Convert.ToBase64String(bytes)};
        coverExt=ext=="jpeg"?".jpg":"."+ext;cover=bytes;
        return result;
    }
    public object Publish(string game,Map args,Action<string> progress,Action<string> remember)
    {
        if(files==null)throw new InvalidOperationException("请先重新选择作品目录或 ZIP。");
        var d=new PublishDraft(args);
        if(files.Members.Length>1&&(!args.ContainsKey("bundle")||!Object.Equals(args["bundle"],true)))
            throw new InvalidDataException("请核对主 MOD 与子 MOD 后再一起提交。");
        if(d.Id==0&&cover==null)throw new InvalidDataException("请为新作品选择一张预览图。");
        if(createdId!=""&&d.Id.ToString(CultureInfo.InvariantCulture)!=createdId)
            throw new PublishIssue("created",createdId,new InvalidOperationException("请使用已创建的工坊编号继续上传。"));
        if(workspace.Id!=""&&d.Id!=0&&workspace.Id!=d.Id.ToString(CultureInfo.InvariantCulture))
            throw new InvalidDataException("mod_id.txt 与工坊目标不一致，已停止更新。请选对工作目录。");
        if(workspace.Id!=""&&d.Id==0&&!Object.Equals(args.ContainsKey("separate")?args["separate"]:null,true))
            throw new InvalidDataException("该工作目录已绑定工坊作品，需明确确认另建新作品。");
        if(!Object.Equals(args["mod"],files.Mod.id)||(args.ContainsKey("key")&&!Object.Equals(args["key"],files.ContentKey)))throw new InvalidDataException("发布源已更改。");
        string temp=Temp(),content=LocalMods.Under(temp,"Content");
        try
        {
            progress("正在校验文件并准备上传内容…");
            if(archive!="")LocalMods.CheckArchive(archive,digest);
            else{
                var now=new AuthorWorkspace(Folder);
                if(now.Id!=workspace.Id||now.Content!=workspace.Content)throw new IOException("工作目录或工坊编号已变更，请重新选择。");
                var current=new ContentSet(now.Content,true,false);
                if(!files.Items.Select(i=>i.relative).SequenceEqual(current.Items.Select(i=>i.relative)))
                    throw new IOException("文件清单发生变化，请重新选择作品并核对。");
            }
            files.Copy(content);
            string preview=null;
            if(cover!=null){preview=Path.Combine(temp,"preview"+coverExt);File.WriteAllBytes(preview,cover);}
            progress("正在连接 Steam 并验证作者…");
            using(var api=new SteamBridge(game,progress))
            {
                Map result=api.Publish(d,content,preview,id=>{createdId=id;remember(id);});
                result["hash"]=files.ContentKey;result["mod"]=files.Mod.id;result["version"]=files.Mod.version;
                result["files"]=files.Items.Count;result["bytes"]=files.Size;result["name"]=files.Mod.name;
                result["members"]=files.Members.Select(x=>x.id).ToArray();
                Clear();return result;
            }
        }
        finally{LocalMods.Cleanup(temp);}
    }
}
