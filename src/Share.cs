using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Security.Cryptography;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Portable, length-bounded, versioned share codes. No file paths, account, private notes or PC identifiers.
static class Share {
    const int Max=768*1024,Limit=3000;
    const string Prefix="ST2-";
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    static readonly Regex ID=new Regex(@"\A[1-9][0-9]{0,19}\z");
    static string Sum(byte[] raw,int n){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","").Substring(0,n);
    }
    static string Str(Map m,string k){
        object x;return m!=null&&m.TryGetValue(k,out x)?x as string??"":"";
    }
    static string Check(string text,int length){
        if(text.Length>length||text.Any(Char.IsControl))throw new InvalidDataException("分享项目含无效字符或长度超出限制。");
        return text;
    }
    static byte[] Pack(Map p,bool name){
        object entry;object[] rows=p!=null&&p.TryGetValue("items",out entry)?entry as object[]:null;
        if(rows==null||rows.Length>Limit||!p.ContainsKey("enabled")||!(p["enabled"] is bool))throw new InvalidDataException("播放集内容不完整或项目过多。");
        using(var mem=new MemoryStream())using(var w=new BinaryWriter(mem,Utf8)){
            w.Write((byte)1);
            if(name)w.Write(Check(Str(p,"name"),48));
            w.Write(Check(Str(p,"game"),96));w.Write((bool)p["enabled"]);w.Write((ushort)rows.Length);
            foreach(Map m in rows){
                string ws=Str(m,"workshop"),source=Str(m,"source"),id=Check(Str(m,"id"),512);
                ulong number=0;
                if(String.IsNullOrWhiteSpace(id)||
                    (source=="steam_workshop"?(!ID.IsMatch(ws)||!UInt64.TryParse(ws,NumberStyles.None,CultureInfo.InvariantCulture,out number)||number==0||number==UInt64.MaxValue):(source!="mods_directory"||ws!="")))
                    throw new InvalidDataException("无效的播放集来源或 MOD ID。");
                w.Write(id);w.Write(Check(Str(m,"version"),192));
                // Small workshop IDs consume four bytes. Keep support for future 64-bit IDs.
                if(number>=UInt32.MaxValue){w.Write(UInt32.MaxValue);w.Write(number);}else w.Write((uint)number);
                if(mem.Length>Max)throw new InvalidDataException("分享码过长，请改用 JSON 文件。");
            }
            w.Flush();return mem.ToArray();
        }
    }
    static string Field(BinaryReader r,int max){
        // Bound the string size before allocating for untrusted share codes.
        int length=0;
        for(int i=0;i<4;i++){
            byte c=r.ReadByte();length|=(c&127)<<(7*i);
            if((c&128)==0){
                if(length>max*4||r.BaseStream.Length-r.BaseStream.Position<length)throw new InvalidDataException();
                return Check(Utf8.GetString(r.ReadBytes(length)),max);
            }
        }
        throw new InvalidDataException();
    }
    public static string Fingerprint(Map p){
        string sum=Sum(Pack(p,false),12);return sum.Substring(0,4)+"-"+sum.Substring(4,4)+"-"+sum.Substring(8);
    }
    // Keep the v1 payload and list fingerprint byte-for-byte compatible. v1 readers
    // stop at its checksum. Display names in the optional suffix never select an item.
    const string NamesMark=".N1-";
    static string Compress(byte[] raw){
        using(var ms=new MemoryStream()){
            using(var stream=new DeflateStream(ms,CompressionLevel.Optimal,true))stream.Write(raw,0,raw.Length);
            return Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('/','_').Replace('+','-');
        }
    }
    static byte[] Expand(string text){
        string data=text.Replace('_','/').Replace('-','+');
        byte[] compressed=Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'='));
        using(var ms=new MemoryStream(compressed))using(var stream=new DeflateStream(ms,CompressionMode.Decompress))
        using(var output=new MemoryStream()){
            byte[] b=new byte[8192];int size;
            while((size=stream.Read(b,0,b.Length))!=0){
                if(output.Length+size>Max)throw new InvalidDataException();
                output.Write(b,0,size);
            }
            return output.ToArray();
        }
    }
    static byte[] Names(object[] rows,string binding){
        bool any=false;
        using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms,Utf8)){
            w.Write(binding);
            foreach(Map m in rows){
                string title=Str(m,"title").Trim();
                if(title==Str(m,"id")||title.Length>192||title.Any(Char.IsControl))title="";
                w.Write(title);any|=title.Length>0;
                if(ms.Length>Max)return null;
            }
            w.Flush();return any?ms.ToArray():null;
        }
    }
    public static Map Encode(Map p){
        byte[] raw=Pack(p,true);
        string binding=Sum(raw,12),code=Prefix+Compress(raw)+"."+binding;
        var names=Names((object[])p["items"],binding);
        if(names!=null){
            string suffix=NamesMark+Compress(names)+"."+Sum(names,12);
            if(code.Length+suffix.Length<1500000)code+=suffix;
        }
        // Check the same decoder used by a friend, not merely the compressed buffer.
        if(!Pack(Decode(code),true).SequenceEqual(raw))
            throw new InvalidDataException("联机码自检未通过，请改用 JSON 文件。");
        return new Map{{"code",code},{"fingerprint",Fingerprint(p)}};
    }
    public static Map Decode(string input){
        if(input!=null&&input.Length<=100&&Regex.IsMatch(input.Trim(),@"\A[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}\z"))
            throw new InvalidDataException("这是列表校验码，只能用于比对。请让好友点击“复制联机码”，粘贴完整的 ST2- 联机码。");
        try{
            if(String.IsNullOrWhiteSpace(input)||input.Length>Max*2)throw new InvalidDataException();
            string token=Regex.Replace(input,@"[\s\u200b\u200c\u200d\ufeff]","");
            int start=token.IndexOf(Prefix,StringComparison.OrdinalIgnoreCase);
            int end=start<0?-1:token.IndexOf('.',start);
            if(start<0||end<start+6||end+13>token.Length)throw new InvalidDataException();
            byte[] raw=Expand(token.Substring(start+4,end-start-4));
            string binding=Sum(raw,12);
            if(!binding.Equals(token.Substring(end+1,12),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            using(var ms=new MemoryStream(raw))using(var reader=new BinaryReader(ms,Utf8)){
                if(reader.ReadByte()!=1)throw new InvalidDataException();
                var p=new Map{{"format","spire2/1"},{"name",Field(reader,48)},{"game",Field(reader,96)}};
                int on=reader.ReadByte(),n=reader.ReadUInt16();
                if(on>1||n>Limit)throw new InvalidDataException();
                p["enabled"]=on==1;
                object[] items=new object[n];
                HashSet<string> check=new HashSet<string>(StringComparer.Ordinal);
                for(int i=0;i<n;i++){
                    string id=Field(reader,512),version=Field(reader,192);ulong ws=reader.ReadUInt32();
                    if(ws==UInt32.MaxValue){
                        ws=reader.ReadUInt64();
                        if(ws<UInt32.MaxValue||ws==UInt64.MaxValue)throw new InvalidDataException();
                    }
                    string key=ws+"\0"+id;
                    if(String.IsNullOrWhiteSpace(id)||!check.Add(key))throw new InvalidDataException();
                    items[i]=new Map{{"id",id},{"version",version},{"source",ws==0?"mods_directory":"steam_workshop"},{"workshop",ws==0?"":ws.ToString(CultureInfo.InvariantCulture)}};
                }
                if(ms.Position!=ms.Length)throw new InvalidDataException();
                int tail=end+13;
                if(token.IndexOf(NamesMark,tail,StringComparison.Ordinal)==tail){
                    int at=tail+NamesMark.Length,stop=token.IndexOf('.',at);
                    if(stop<=at||stop+13>token.Length)throw new InvalidDataException();
                    byte[] names=Expand(token.Substring(at,stop-at));
                    if(!Sum(names,12).Equals(token.Substring(stop+1,12),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                    using(var data=new MemoryStream(names))using(var r=new BinaryReader(data,Utf8)){
                        if(Field(r,12)!=binding)throw new InvalidDataException();
                        foreach(Map m in items){
                            string title=Field(r,192);
                            if(!String.IsNullOrWhiteSpace(title))m["title"]=title;
                        }
                        if(data.Position!=data.Length)throw new InvalidDataException();
                    }
                }
                p["items"]=items;
                return p;
            }
        }catch(Exception){throw new InvalidDataException("联机码不完整、已损坏或格式不支持。请从 ST2- 开头复制至末尾校验值，也可导入 JSON 文件。");}
    }
}
