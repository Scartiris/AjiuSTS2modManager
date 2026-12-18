using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    public static int Main() {
        var temp=Directory.CreateTempSubdirectory("SpireModDesk-QA-");
        try {
            Run(temp.FullName);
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
