using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;

// On-demand co-op content check. Only manifest and declared payload files are read, as bytes.
// No file names, paths, credentials or file contents are returned.
static class CoreFiles
{
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
    public static string[] Compute(List<ModItem> mods, int[] indices,Action<string> status)
    {
        if(indices.Length>3000||indices.Distinct().Count()!=indices.Length||
           indices.Any(i=>i<0||i>=mods.Count))throw new InvalidDataException("请重新扫描后再核对文件。");
        var output=new List<string>();
        var buffer=new byte[1024*1024];
        int n=0;
        foreach(int i in indices){
            var mod=mods[i];string name=mod.id;
            LocalMods.CheckParents(mod.path);
            var files=new DirectoryInfo(mod.path).GetFiles();
            var core=new List<FileInfo>();
            var expected=new List<string>{Path.GetFileName(mod.manifest)};
            if(mod.dll)expected.Add(name+".dll");
            if(mod.pck)expected.Add(name+".pck");
            foreach(string basename in expected){
                var file=files.FirstOrDefault(x=>Ignore.Equals(x.Name,basename));
                if(file==null||(file.Attributes&FileAttributes.ReparsePoint)!=0||file.Length==0)
                    throw new InvalidDataException(name+" 的清单或主文件缺失，无法核对。");
                core.Add(file);
            }
            var primary=files.Where(x=>Ignore.Equals(x.Name,Path.GetFileName(mod.manifest))||Ignore.Equals(x.Name,name+".pck")||Ignore.Equals(x.Name,name+".dll")).OrderBy(x=>x.Name,Ignore);
            var stamp=String.Join("-",primary.Select(x=>x.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)));
            if(mod.fileStamp!=stamp||mod.bytes!=primary.Sum(x=>x.Length))throw new IOException(name+" 已有更新，请先重新扫描。");
            status("核对主文件 "+(++n)+" / "+indices.Length+"　"+name);
            using(var hash=new SHA256CryptoServiceProvider()){
                byte[] header=new byte[]{1,(byte)(mod.dll?1:0),(byte)(mod.pck?1:0)};
                hash.TransformBlock(header,0,header.Length,header,0);
                foreach(var f in core){
                    using(var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan)){
                        if(stream.Length!=f.Length)throw new IOException("文件已更新，请重新扫描。");
                        var size=BitConverter.GetBytes(stream.Length);
                        hash.TransformBlock(size,0,size.Length,size,0);
                        int length;
                        while((length=stream.Read(buffer,0,buffer.Length))>0)hash.TransformBlock(buffer,0,length,buffer,0);
                    }
                }
                hash.TransformFinalBlock(new byte[0],0,0);
                output.Add(Hex(hash.Hash));
            }
        }
        return output.ToArray();
    }
}
