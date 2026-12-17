using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;


// This type is compiled only into the offline release desk. The public client cannot sign.
static class PublisherKeys {
    static readonly byte[] Context=Encoding.UTF8.GetBytes("SpireModDesk Windows publisher RSA v1");
    internal static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SpireModDeskPublisher");}}
    static string Vault {get{return Path.Combine(Root,"signing-key.dpapi");}}
    public static bool Installed {get{return File.Exists(Vault);}}
    static void EnsureDirectory(){
        Directory.CreateDirectory(Root);
        for(var dir=new DirectoryInfo(Root);dir!=null;dir=dir.Parent)
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("发版密钥目录不能使用链接。");
    }
    static void Store(RSA key){
        EnsureDirectory();
        if(File.Exists(Vault))throw new IOException("本机已保存发布密钥。为保护现有版本的更新通道，未覆盖密钥。");
        byte[] raw=Encoding.UTF8.GetBytes(key.ToXmlString(true));
        try{
            byte[] data=ProtectedData.Protect(raw,Context,DataProtectionScope.CurrentUser);
            using(var f=new FileStream(Vault,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(data,0,data.Length);f.Flush(true);
            }
        }finally{Array.Clear(raw,0,raw.Length);}
    }
    static RSACryptoServiceProvider NewKey(){
        return new RSACryptoServiceProvider(3072,new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey});
    }
    public static RSACryptoServiceProvider Open(){
        EnsureDirectory();
        var info=new FileInfo(Vault);
        if(!info.Exists||(info.Attributes&FileAttributes.ReparsePoint)!=0||info.Length>32768)
            throw new InvalidOperationException("当前 Windows 用户没有发版密钥。请在原电脑使用，或从加密的 .spirekey 备份恢复。");
        byte[] xml=ProtectedData.Unprotect(File.ReadAllBytes(Vault),Context,DataProtectionScope.CurrentUser);
        var key=NewKey();
        try{key.FromXmlString(Encoding.UTF8.GetString(xml));if(key.PublicOnly||key.KeySize!=3072)throw new CryptographicException();return key;}
        catch{key.Dispose();throw;}finally{Array.Clear(xml,0,xml.Length);}
    }
    public static RSACryptoServiceProvider OpenMatching(string expected){
        var key=Open();
        if(key.ToXmlString(false)==expected.Trim())return key;
        key.Dispose();
        throw new InvalidOperationException("发布密钥与这条更新通道的公钥不一致。");
    }
    // Export is invoked only by the author using a password entered into a native password control.
    const int Iterations=350000;
    static readonly byte[] Header=Encoding.ASCII.GetBytes("SMD-Key1");
    static byte[] RandomBytes(int length){
        using(var rng=RandomNumberGenerator.Create()){var b=new byte[length];rng.GetBytes(b);return b;}
    }
    static byte[] Derive(string password,byte[] salt){
        if(password==null||password.Length<14||password.Length>300||String.IsNullOrWhiteSpace(password))throw new ArgumentException("请使用 14 至 300 个字符的独立备份口令。");
        using(var hash=new Rfc2898DeriveBytes(password,salt,Iterations,HashAlgorithmName.SHA256))return hash.GetBytes(64);
    }
    public static void Backup(string dest,string password,string expected){
        using(var signer=OpenMatching(expected))
        using(var aes=Aes.Create()){
            byte[] salt=RandomBytes(32),keys=Derive(password,salt);
            byte[] xml=UpdateFormat.Utf8.GetBytes(signer.ToXmlString(true));
            try{
                aes.Key=keys.Take(32).ToArray();aes.GenerateIV();
                byte[] enc;
                using(var cipher=aes.CreateEncryptor())enc=cipher.TransformFinalBlock(xml,0,xml.Length);
                byte[] container=Header.Concat(salt).Concat(aes.IV).Concat(enc).ToArray();
                using(var hash=new HMACSHA256(keys.Skip(32).ToArray())){
                    var bytes=container.Concat(hash.ComputeHash(container)).ToArray();
                    using(var f=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
                }
            }finally{Array.Clear(keys,0,keys.Length);Array.Clear(xml,0,xml.Length);}
        }
    }
    public static void Restore(string source,string password,string expected){
        if(Installed)throw new InvalidOperationException("本机已有发布密钥，未覆盖。");
        byte[] data=UpdateFormat.FileData(source,65536);
        if(data.Length<120||!data.Take(8).SequenceEqual(Header))throw new InvalidDataException("请选择 .spirekey 备份。");
        byte[] keys=Derive(password,data.Skip(8).Take(32).ToArray());
        try{
            using(var hash=new HMACSHA256(keys.Skip(32).ToArray())){
                byte[] tag=hash.ComputeHash(data,0,data.Length-32);
                int mismatch=0;
                for(int i=0;i<32;i++)mismatch|=tag[i]^data[data.Length-32+i];
                if(mismatch!=0)throw new CryptographicException("口令不正确或备份已损坏。");
            }
            using(var aes=Aes.Create())
            using(var key=NewKey()){
                aes.Key=keys.Take(32).ToArray();aes.IV=data.Skip(40).Take(16).ToArray();
                byte[] xml;
                using(var cipher=aes.CreateDecryptor())xml=cipher.TransformFinalBlock(data,56,data.Length-88);
                try{
                    key.FromXmlString(UpdateFormat.Utf8.GetString(xml));
                    if(key.PublicOnly||key.KeySize!=3072||key.ToXmlString(false)!=expected.Trim())throw new CryptographicException("此备份与当前发布通道不匹配。");
                    Store(key);
                }finally{Array.Clear(xml,0,xml.Length);}
            }
        }finally{Array.Clear(keys,0,keys.Length);}
    }
#if INITIAL_KEY
    // Run only on a new publisher's own machine, before compiling the first public build.
    public static int Main(string[] args){
        if(args.Length!=1)return 2;
        string file=Path.GetFullPath(args[0]);
        if(!Installed){
            if(File.Exists(file))throw new InvalidOperationException("已有公钥。请先找回对应的作者密钥。");
            using(var key=NewKey()){Store(key);}
        }
        using(var key=Open()){
           string xml=key.ToXmlString(false);
           if(File.Exists(file)){
              if(File.ReadAllText(file).Trim()!=xml)throw new InvalidOperationException("本机已有另一条通道，已停止。");
           }else File.WriteAllText(file,xml,new UTF8Encoding(false));
           Console.WriteLine("Using protected user signing key; public key size = "+key.KeySize);
        }
        return 0;
    }
#endif
}
