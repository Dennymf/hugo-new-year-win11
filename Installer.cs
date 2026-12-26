using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace HugoPatch {
internal static class Installer {
    public const long DiscSize=462200928;
    public const string DiscHash="f81bc2526259cca224404aca22e45324ec0a2e923c072f24da1eb1774d6d9fbb";
    public const string Launcher="Кузя.exe";
    public static Stream Asset(string name) {
        var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if(stream==null)throw new InvalidDataException("В патчере отсутствует компонент "+name);
        return stream;
    }
    static string Hex(byte[] value) {
        return BitConverter.ToString(value).Replace("-","").ToLowerInvariant();
    }
    static string Hash(Stream stream) {
        using(var sha=SHA256.Create())return Hex(sha.ComputeHash(stream));
    }
    public static void CheckImage(FileStream image,Action<int,string> report,CancellationToken cancel) {
        if(image.Length!=DiscSize)throw new InvalidDataException("Размер не совпал. Нужен полный образ HUGO-New Year.img (462 200 928 байт).");
        using(var sha=SHA256.Create()){
            byte[] buf=new byte[2*1024*1024];
            int n, prev=-1;
            image.Position=0;
            while((n=image.Read(buf,0,buf.Length))>0){
                cancel.ThrowIfCancellationRequested();
                sha.TransformBlock(buf,0,n,buf,0);
                int progress=(int)(image.Position*31/DiscSize);
                if(progress!=prev)report(prev=progress,"Проверяем образ диска…");
            }
            sha.TransformFinalBlock(buf,0,0);
            if(Hex(sha.Hash)!=DiscHash)throw new InvalidDataException("Контрольная сумма SHA-256 не совпала. Проверьте целостность образа и издание игры.");
        }
    }
    // Raw Mode 1 sectors, only 2048 bytes out of each 2352 contain file data.
    static void CopySectors(Stream disc,int start,int remaining,Stream output,Action<int> progress,CancellationToken cancel){
        byte[] raw=new byte[2352*256], buf=new byte[2048*256];
        disc.Position=(long)start*2352;
        int written=0;
        while(remaining>0){
            cancel.ThrowIfCancellationRequested();
            int bytes=Math.Min(buf.Length,remaining);
            int count=(bytes+2047)/2048;
            for(int p=0;p<count*2352;){
                int read=disc.Read(raw,p,count*2352-p);
                if(read==0)throw new EndOfStreamException("Не удалось прочитать образ целиком.");
                p+=read;
            }
            for(int i=0;i<count;i++)Buffer.BlockCopy(raw,i*2352+16,buf,i*2048,2048);
            output.Write(buf,0,bytes);
            written+=bytes; remaining-=bytes;
            progress(written);
        }
    }
    static void Replace(byte[] data,int offset,string from,string to){
        byte[] old=Encoding.ASCII.GetBytes(from), patched=Encoding.ASCII.GetBytes(to);
        if(old.Length!=patched.Length)throw new InvalidOperationException();
        for(int i=0;i<old.Length;i++)if(data[offset+i]!=old[i])throw new InvalidDataException("Неожиданная версия движка.");
        Buffer.BlockCopy(patched,0,data,offset,patched.Length);
    }
    static byte[] Adapt(string name,byte[] data){
        switch(name.ToLowerInvariant()){
            case "corew32dll.dll": Replace(data,405292,"USER32.dll","GameXY.dll");break;
            case "gfxdirx.dll": Replace(data,59416,"USER32.dll","GameXY.dll");break;
            case "jul99.exe":
                Replace(data,205314,"ADVAPI32.dll","GameXY.dll\0\0");
                // Stop the Panic life counter at zero, even on a second simultaneous miss.
                byte[] guard={0x79,0x01,0x40,0x83,0x8e,0xf8,1,0,0,0xff};
                Buffer.BlockCopy(guard,0,data,0x219bc,guard.Length);
                break;
            case "filesystem.cnf":
                return Encoding.ASCII.GetBytes("2 = .;\r\n3 = resource1.res;\r\n#end\r\n10 = resource2.res;\r\n11 = .;\r\n");
        }
        return data;
    }
    static Dictionary<string,string> Reference(){
        var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        using(var input=new StreamReader(Asset("files"))){
            string line;
            while((line=input.ReadLine())!=null)if(line.Length>65)files.Add(line.Substring(65),line.Substring(0,64));
        }
        if(files.Count!=22)throw new InvalidDataException("Повреждён список файлов.");
        return files;
    }
    static void Extract(FileStream image,string game,Action<int,string> report,CancellationToken cancel){
        var files=Reference();
        // This release has a single InstallShield cabinet with length-prefixed raw DEFLATE blocks.
        byte[] cab=new byte[20528473];
        using(var ms=new MemoryStream(cab,true))
            CopySectors(image,8719,cab.Length,ms,delegate(int n){},cancel);
        Func<int,int> u32=i=>BitConverter.ToInt32(cab,i);
        int desc=u32(12), table=desc+u32(desc+12), dirs=u32(desc+28), count=u32(desc+40);
        var extracted=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<count;i++){
            int p=table+u32(table+4*(dirs+i)), at=table+u32(p);
            string name=Encoding.ASCII.GetString(cab,at,Array.IndexOf(cab,(byte)0,at)-at);
            if(String.Equals(name,"IsUninst.exe",StringComparison.OrdinalIgnoreCase))continue;
            if(!files.ContainsKey(name)||!extracted.Add(name)||Path.GetFileName(name)!=name)
                throw new InvalidDataException("Неизвестный файл внутри образа.");
            int size=u32(p+10), length=u32(p+14), pos=u32(p+38), end=pos+length;
            report(33+i*20/count,"Извлекаем "+name);
            cancel.ThrowIfCancellationRequested();
            byte[] data=new byte[size];
            using(var output=new MemoryStream(data,true)){
                if((cab[p+8]&4)==0)output.Write(cab,pos,length);
                else while(pos<end){
                    cancel.ThrowIfCancellationRequested();
                    int chunk=BitConverter.ToUInt16(cab,pos);pos+=2;
                    if(chunk==0||pos+chunk>end)throw new InvalidDataException(name);
                    using(var packed=new MemoryStream(cab,pos,chunk,false))
                    using(var decode=new DeflateStream(packed,CompressionMode.Decompress))
                        decode.CopyTo(output,32768);
                    pos+=chunk;
                }
                if(output.Position!=size)throw new InvalidDataException("Ошибка распаковки файла "+name);
            }
            using(var dst=new FileStream(Path.Combine(game,name),FileMode.CreateNew,FileAccess.Write)){
                data=Adapt(name,data);
                dst.Write(data,0,data.Length);
            }
        }
        int last=0;
        using(var res=new FileStream(Path.Combine(game,"resource2.res"),FileMode.CreateNew,FileAccess.Write))
            CopySectors(image,22307,356331520,res,n=>{
                int now=54+(int)((long)n*31/356331520);
                if(now!=last)report(last=now,"Копируем графику и звук…");
            },cancel);
        report(86,"Сверяем файлы игры…");
        foreach(var file in files){
            cancel.ThrowIfCancellationRequested();
            using(var input=File.OpenRead(Path.Combine(game,file.Key)))
                if(Hash(input)!=file.Value)throw new InvalidDataException("Ошибка проверки файла "+file.Key);
        }
    }
    static void WriteAsset(string id,string path){
        using(var input=Asset(id))
        using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
        using(var origin=Asset(id))
        using(var result=File.OpenRead(path))
            if(Hash(origin)!=Hash(result))throw new IOException("Ошибка записи "+Path.GetFileName(path));
    }
    public static string Destination(string path){
        if(String.IsNullOrWhiteSpace(path))throw new IOException("Укажите папку для установки.");
        string dest=Path.GetFullPath(path.Trim()).TrimEnd('\\','/');
        if(dest.Length>200 || dest.Length<3 || dest.EndsWith(".") || !Path.IsPathRooted(dest) || Path.GetDirectoryName(dest)==null)
            throw new IOException("Выберите короткий путь к новой папке, например C:\\Games\\HugoNY.");
        if(Directory.Exists(dest)||File.Exists(dest))
            throw new IOException("Эта папка уже существует. Выберите новое имя, чтобы сохранить прежние файлы.");
        return dest;
    }
    public static string Install(string source,string target,Action<int,string> report,CancellationToken cancel){
        string dest=Destination(target);
        using(var image=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,1024*128)){
            CheckImage(image,report,cancel);
            string parent=Path.GetDirectoryName(dest);
            string root=Path.GetPathRoot(dest);
            if(root.Length==3 && new DriveInfo(root).AvailableFreeSpace<410000000)
                throw new IOException("Недостаточно места. Освободите хотя бы 400 МБ.");
            Directory.CreateDirectory(parent);
            string stage=Path.Combine(parent,".HugoNY-"+Guid.NewGuid().ToString("N"));
            string game=Path.Combine(stage,"Game");
            Directory.CreateDirectory(stage);
            bool published=false;
            try {
                Directory.CreateDirectory(game);
                Extract(image,game,report,cancel);
                report(96,"Добавляем исправления для Windows 11…");
                WriteAsset("compat",Path.Combine(game,"GameXY.dll"));
                WriteAsset("draw",Path.Combine(game,"ddraw.dll"));
                WriteAsset("settings",Path.Combine(game,"ddraw.ini"));
                WriteAsset("license",Path.Combine(stage,"cnc-ddraw-LICENSE.txt"));
                WriteAsset("guide",Path.Combine(stage,"Как играть.txt"));
                WriteAsset("launcher",Path.Combine(stage,Launcher));
                cancel.ThrowIfCancellationRequested();
                Directory.Move(stage,dest);
                published=true;
                return dest;
            } finally {
                if(!published && Directory.Exists(stage)){
                    // Only clean the fresh staging area. Never recurse into unknown subfolders.
                    if(Directory.Exists(game)){
                        foreach(string item in Directory.GetFiles(game))File.Delete(item);
                        Directory.Delete(game);
                    }
                    foreach(string item in Directory.GetFiles(stage))File.Delete(item);
                    Directory.Delete(stage);
                }
            }
        }
    }
    public static string Shortcut(string dest){
        string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(!Directory.Exists(desktop))throw new IOException("Рабочий стол недоступен.");
        string name=Path.Combine(desktop,"Кузя - Новый год");
        string path=name+".lnk";
        for(int i=2;File.Exists(path)||Directory.Exists(path);i++)path=name+" ("+i+").lnk";
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        dynamic shortcut=shell.CreateShortcut(path);
        shortcut.TargetPath=Path.Combine(dest,Launcher);
        shortcut.WorkingDirectory=dest;
        shortcut.IconLocation=Path.Combine(dest,@"Game\jul99.ico")+",0";
        shortcut.Save();
        if(!File.Exists(path))throw new IOException("Не удалось создать ярлык.");
        return path;
    }
}
}
