using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;

// Local, synthetic library only. No login, Steam API, network, saved games or real MODs.
static class WorkshopChecks {
    static int passed;
    static void Expect(bool result, string test) {
        if (!result) throw new InvalidDataException(test);
        Console.WriteLine("OK " + test);
        passed++;
    }
    static string Acf(bool complete) {
        string installed=complete ? "\"51\"\n{\n\"manifest\" \"34\"\n}\n" : "";
        return "\"AppWorkshop\"\n{\n\"appid\" \"2868840\"\n\"NeedsDownload\" \""+(complete?"0":"1")+"\"\n"+
            "\"WorkshopItemsInstalled\"\n{\n"+installed+"}\n\"WorkshopItemDetails\"\n{\n"+
            "\"51\"\n{\n\"manifest\" \"34\"\n\"subscribedby\" \"321\"\n\"BytesDownloaded\" \""+(complete?"100":"15")+"\"\n\"BytesToDownload\" \"100\"\n}\n"+
            "\"52\"\n{\n\"manifest\" \"35\"\n\"subscribedby\" \"654\"\n}\n}\n}\n";
    }
    static void Run(string test) {
        Entry.Home=test;
        string steam=Path.Combine(test,"steamapps","workshop"),root=Path.Combine(steam,"content","2868840");
        string acf=Path.Combine(steam,"appworkshop_2868840.acf"),local=Path.Combine(test,"game","mods","Local");
        string nested=Path.Combine(root,"51","bundle","inner"),json=Path.Combine(nested,"Sample.json");
        var roots=new List<string>{root};
        var warnings=new List<string>();
        const string mod="{\"id\":\"Sample\",\"version\":\"1.0\",\"has_pck\":false,\"has_dll\":false}";
        Directory.CreateDirectory(local);
        File.WriteAllText(Path.Combine(local,"Local.json"),mod.Replace("Sample","Local"));
        using var files=new WorkshopFiles();
        var none=files.Snapshot(roots);
        Directory.CreateDirectory(steam);
        File.WriteAllText(acf,Acf(false));
        var waiting=files.Snapshot(roots);
        Expect(waiting!=none,"first library record before first installation");
        var report=SteamWorkshopCache.Read(roots,321,new HashSet<ulong>(),CancellationToken.None);
        Expect(report.waiting&&report.items.Length==1&&report.items[0].id=="51"&&report.items[0].done==15,"profile-specific download progress");
        Directory.CreateDirectory(nested);
        File.WriteAllText(json,mod);
        var initial=Scanner.Scan(Path.Combine(test,"game"),roots,warnings);
        Expect(initial.Count==1&&initial[0].id=="Local","partial workshop payload hidden on startup");
        File.WriteAllText(json,"{");
        File.WriteAllText(acf,Acf(true));
        string before=files.Snapshot(roots);
        Expect(before!=waiting,"installation state changed");
        Expect(Scanner.Scan(Path.Combine(test,"game"),roots,warnings).Count==1,"incomplete nested JSON ignored");
        Thread.Sleep(1200);
        before=files.Snapshot(roots);
        File.WriteAllText(json,mod);
        Expect(SpinWait.SpinUntil(()=>files.Snapshot(roots)!=before,5000),"late nested write detected without another ACF edit");
        Expect(SpinWait.SpinUntil(()=>!files.Settling,5000),"writer settled");
        var latest=Scanner.Scan(Path.Combine(test,"game"),roots,warnings);
        Expect(latest.Count==2&&latest[1].workshop=="51","new item discovered");
        Expect(Desk.ReindexWorkshop(initial,latest).SequenceEqual(new[]{0}),"existing draft maps correctly");
        File.WriteAllText(Path.Combine(nested,"Extra.json"),mod.Replace("Sample","Extra"));
        var multi=Scanner.Scan(Path.Combine(test,"game"),roots,warnings);
        Expect(multi.Count==3&&Desk.ReindexWorkshop(latest,multi).SequenceEqual(new[]{0,2}),"more than one MOD in an item");
        File.WriteAllText(Path.Combine(local,"Sample.json"),mod);
        var duplicate=Scanner.Scan(Path.Combine(test,"game"),roots,warnings);
        Expect(duplicate.Count(r=>r.sharedInstallId=="Sample")==2,"local and workshop duplicate marked");
        File.WriteAllText(acf,"\"AppWorkshop\"\n{\n");
        File.Move(json,json+".unavailable");
        var retired=new HashSet<string>();
        SteamWorkshopCache.FindRemoved(roots,latest,initial,retired);
        Expect(retired.Count==0&&Desk.ReindexWorkshop(latest,initial,retired)==null,"truncated record cannot prove a removal");
        File.WriteAllText(acf,"\"AppWorkshop\"\n{\n\"appid\" \"2868840\"\n\"WorkshopItemsInstalled\"\n{\n}\n\"WorkshopItemDetails\"\n{\n}\n}\n");
        File.Move(Path.Combine(nested,"Extra.json"),Path.Combine(nested,"Extra.offline"));
        SteamWorkshopCache.FindRemoved(roots,latest,initial,retired);
        Expect(Desk.ReindexWorkshop(latest,initial,retired).SequenceEqual(new[]{0,-1}),"removed installation rebased without substituting a copy");
    }
    // Exercise both publish paths up to the point where the native client
    // would receive the paths. The fixture has no game or Steam components.
    static void CheckStaging(Studio studio, bool update, byte[] expected) {
        var args=new Dictionary<string,object>{
            {"intent",update?"update":"new"},{"workshop",update?"3860000000":""},{"mod","Sample"},
            {"title","Sample"},{"visibility",2},{"note","Test"},{"confirm",true}
        };
        bool inspected=false;
        try {
            studio.Publish("",args,message=>{
                if(!message.Contains("Steam"))return;
                string stage=Directory.EnumerateDirectories(Path.Combine(Entry.Home,".SpireModDesk"),"prepare-*")
                    .Single(p=>Directory.Exists(Path.Combine(p,"Content")));
                var images=Directory.GetFiles(stage,"preview.*");
                Expect(expected==null?images.Length==0:
                    Path.GetFileName(images.Single())=="preview.gif"&&File.ReadAllBytes(images.Single()).SequenceEqual(expected),
                    (update?"update":"create")+(expected==null?" preserves original":" stages the exact GIF preview"));
                Expect(Directory.GetFiles(Path.Combine(stage,"Content")).Length==1,"workspace cover is outside MOD content");
                inspected=true;
                throw new OperationCanceledException();
            },id=>throw new Exception("unexpected Steam action"));
        } catch(OperationCanceledException) when(inspected) { return; }
        throw new Exception("staging check did not run");
    }
    static void CoverChecks(string root) {
        // A looping red/blue GIF with 100 ms and 200 ms frames.
        const string encoded="R0lGODlhAQABAIAAAP8AAAAA/yH/C05FVFNDQVBFMi4wAwEAAAAh+QQACgAAACwAAAAAAQABAAACAkQBACH5BAAUAAAALAAAAAABAAEAAAICTAEAOw==";
        byte[] gif=Convert.FromBase64String(encoded);
        string author=Path.Combine(root,"author"),content=Path.Combine(author,"content");
        Directory.CreateDirectory(content);
        File.WriteAllText(Path.Combine(content,"Sample.json"),"{\"id\":\"Sample\",\"has_dll\":false,\"has_pck\":false}");
        File.WriteAllText(Path.Combine(author,"workshop.json"),"{}");
        string file=Path.Combine(author,"image.GIF"),png=Path.Combine(author,"image.png"),jpg=Path.Combine(root,"test.jpg");
        using(var image=new System.Drawing.Bitmap(8,8)){
            image.Save(png,System.Drawing.Imaging.ImageFormat.Png);
            image.Save(jpg,System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        File.WriteAllBytes(file,gif);
        string zip=Path.Combine(root,"author.zip");
        ZipFile.CreateFromDirectory(author,zip,CompressionLevel.Fastest,true);
        var studio=new Studio();
        JsonElement Preview(object value)=>JsonSerializer.SerializeToElement(value);
        void Exact(object value,string name){
            var cover=Preview(value);
            Expect(cover.GetProperty("frames").GetInt32()==2&&!cover.GetProperty("compressed").GetBoolean()&&
                cover.GetProperty("data").GetString()=="data:image/gif;base64,"+encoded,name);
        }
        studio.Inspect(author,new List<string>());
        Exact(studio.UseBundled(),"workspace image.gif takes precedence over image.png");
        CheckStaging(studio,false,gif);
        studio.Inspect(zip,new List<string>());
        CheckStaging(studio,true,null);
        Exact(studio.UseBundled(),"nested workspace ZIP reads animated cover");
        CheckStaging(studio,true,gif);
        studio.SetCover("");
        CheckStaging(studio,true,null);
        Expect(Preview(studio.SetCover(png)).GetProperty("format").GetString()=="png"&&
            Preview(studio.SetCover(jpg)).GetProperty("format").GetString()=="jpeg","static JPG and PNG remain usable");
        Exact(studio.SetCover(file),"manual selection retains all GIF bytes");
        string bad=Path.Combine(root,"broken.gif");
        File.WriteAllBytes(bad,gif.Take(16).ToArray());
        try { studio.SetCover(bad);throw new Exception("accepted truncated GIF"); }
        catch(InvalidDataException){Expect(true,"invalid GIF rejected");}
        CheckStaging(studio,true,gif);

        // A legal GIF comment brings the image exactly to Steam's exclusive limit.
        using var padded=new MemoryStream();
        padded.Write(gif,0,gif.Length-1);
        padded.WriteByte(0x21);padded.WriteByte(0xfe);
        while(padded.Length<1048576-2){
            int n=(int)Math.Min(255,1048576-3-padded.Length);
            padded.WriteByte((byte)n);padded.Write(new byte[n]);
        }
        padded.WriteByte(0);padded.WriteByte(0x3b);
        string big=Path.Combine(root,"large.gif");
        File.WriteAllBytes(big,padded.ToArray());
        var resized=Preview(studio.SetCover(big));
        byte[] copy=Convert.FromBase64String(resized.GetProperty("data").GetString().Split(',')[1]);
        Expect(resized.GetProperty("compressed").GetBoolean()&&copy.Length<1048576&&
            resized.GetProperty("frames").GetInt32()==2&&File.ReadAllBytes(big).SequenceEqual(padded.ToArray()),
            "1 MiB GIF produces a smaller animated copy without changing source");
        using(var stream=new MemoryStream(copy))
        using(var image=(System.Drawing.Bitmap)System.Drawing.Image.FromStream(stream)){
            byte[] delays=image.GetPropertyItem(0x5100).Value;
            Expect(BitConverter.ToInt32(delays,0)==10&&BitConverter.ToInt32(delays,4)==20&&
                BitConverter.ToUInt16(image.GetPropertyItem(0x5101).Value,0)==0,"frame delays and infinite loop preserved");
            var first=image.GetPixel(0,0);
            image.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time,1);
            Expect(first.R>first.B&&image.GetPixel(0,0).B>first.B,"compressed frames contain different pixels");
        }
        CheckStaging(studio,false,copy);
        studio.Clear();
        File.WriteAllBytes(Path.Combine(content,"cover.gif"),gif);
        studio.Inspect(content,new List<string>());
        Exact(studio.UseBundled(),"plain MOD folder supports cover.gif");
        studio.Clear();
    }
    public static int Main() {
        var temp=Directory.CreateTempSubdirectory("SpireModDesk-QA-");
        try {
            Run(temp.FullName);
            CoverChecks(temp.FullName);
            Console.WriteLine("PASS "+passed+" Workshop checks");
            return 0;
        } finally {
            var own=new DirectoryInfo(temp.FullName);
            if(own.Exists&&own.Name.StartsWith("SpireModDesk-QA-",StringComparison.Ordinal)&&
              string.Equals(own.Parent.FullName.TrimEnd('\\'),Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)&&
              (own.Attributes&FileAttributes.ReparsePoint)==0)own.Delete(true);
        }
    }
}
