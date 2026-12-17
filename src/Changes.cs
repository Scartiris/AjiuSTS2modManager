using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.IO;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// A local inventory journal, scoped to a game path. Only metadata is retained.
static class Changes
{
    static string FileName(string game)
    {
        using(var hash=SHA256.Create())
        {
            string key=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(game).ToUpperInvariant()))).Replace("-","").Substring(0,20);
            return Path.Combine(Entry.Home,"Changes",key+".json");
        }
    }
    static string Get(Map row,string key)
    {
        object value;return row!=null&&row.TryGetValue(key,out value)?value as string??"":"";
    }
    static string Key(Map m){return Get(m,"source")+"\t"+Get(m,"workshop")+"\t"+Get(m,"id");}
    static List<Map> Rows(Map row,string key)
    {
        object value;
        return row.TryGetValue(key,out value)&&value is object[]?((object[])value).OfType<Map>().ToList():new List<Map>();
    }
    static Map Snapshot(ModItem m)
    {
        return new Map{{"id",m.id},{"source",m.source},{"workshop",m.workshop},{"version",m.version},{"name",m.name},
                       {"updated",m.updated},{"bytes",m.bytes.ToString()},{"stamp",m.fileStamp}};
    }
    public static object Record(string game,List<ModItem> mods,bool reliable,List<string> warnings)
    {
        var empty=new Map{{"history",new object[0]},{"since",""},{"pending",false}};
        if(String.IsNullOrEmpty(game))return empty;
        try
        {
            string path=FileName(game);
            Map db=Desk.Read(path);
            var last=Rows(db,"mods");
            var history=Rows(db,"history");
            string now=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),since=Get(db,"since");
            bool initial=since=="";
            if(initial)since=now;
            if(!reliable||mods.GroupBy(m=>Key(Snapshot(m))).Any(g=>g.Count()>1))
                return new {history=history,since=since,pending=false,skipped=true};
            List<Map> updates=new List<Map>();
            var seen=last.GroupBy(Key).ToDictionary(g=>g.Key,g=>g.First());
            var next=mods.Select(Snapshot).ToList();
            if(!initial){
                foreach(Map m in next)
                {
                    Map before;string key=Key(m);string reason="";
                    if(!seen.TryGetValue(key,out before))reason="新增";
                    else if(Get(m,"version")!=Get(before,"version"))reason="版本变化";
                    else if(Get(m,"stamp")!=Get(before,"stamp")||Get(m,"bytes")!=Get(before,"bytes")||Get(m,"name")!=Get(before,"name"))reason="文件变化";
                    else if(Get(m,"updated")!=Get(before,"updated"))reason="文件变化";
                    if(reason!="")updates.Add(new Map(m){{"kind",reason},{"old",Get(before,"version")},{"oldTime",Get(before,"updated")}});
                    seen.Remove(key);
                }
                foreach(Map m in seen.Values)updates.Add(new Map(m){{"kind","移除"}});
            }
            if(updates.Count>0){
                history.Insert(0,new Map{{"time",now},{"items",updates.Take(500).ToArray()},{"total",updates.Count}});
                history=history.Take(30).ToList();
            }
            if(initial||updates.Count>0)
                Desk.Write(path,new Map{{"since",since},{"mods",next},{"history",history}});
            return new {history=history,since=since,pending=updates.Count>0};
        }
        catch(Exception ex){warnings.Add("无法保存本机变更记录。"+ex.Message);return empty;}
    }
}
