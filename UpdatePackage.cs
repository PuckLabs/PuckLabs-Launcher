using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Rink {
 public static class UpdatePackage {
  const int MiB=1024*1024, MaxSize=16*MiB;
  const string Manifest="SHA256SUMS.txt";
  const string Invalid="Pacchetto di aggiornamento non valido.";
  const string BadPath="Percorso non valido.";
  const string BadHash="Pacchetto con dimensione o SHA-256 errati. Nessun avvio.";
  const string BadVersion="Versione del launcher non valida.";
  static readonly string[] Names={"PuckLabs.exe","Hardware.exe","PuckLabs.Audit.exe","README.md","NOTICE.md",Manifest};

  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool CreateDirectory(string path,IntPtr security);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern SafeFileHandle CreateFile(string path,uint access,FileShare share,IntPtr security,
                                         FileMode mode,uint flags,IntPtr template);

  static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
  static string Local(string raw){
   Require(!String.IsNullOrWhiteSpace(raw)&&Regex.IsMatch(raw,@"^[A-Za-z]:[\\/]")&&raw.IndexOf(':',2)<0,BadPath);
   string path=Path.GetFullPath(raw).TrimEnd('\\');
   Require(path.Length>3&&Regex.IsMatch(path,@"^[A-Za-z]:\\"),BadPath);
   var type=new DriveInfo(Path.GetPathRoot(path)).DriveType;
   Require(type==DriveType.Fixed||type==DriveType.Removable||type==DriveType.Ram,"Usa una cartella su disco locale.");
   return path;
  }
  static void Ordinary(string path,bool directory){
   var flags=File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory);
   Require(flags==(directory?FileAttributes.Directory:0),BadPath);
  }
  // Hold each directory against renaming while accessing descendants. Open
  // the link itself, then reject it before advancing to the next component.
  sealed class FolderLease:IDisposable {
   readonly List<SafeFileHandle> locks=new List<SafeFileHandle>();
   public FolderLease(string folder){
    try{
     string path=Path.GetPathRoot(folder);
     foreach(string part in folder.Substring(path.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
      path=Path.Combine(path,part);
      const uint backupSemantics=0x02000000,openReparsePoint=0x00200000;
      var handle=CreateFile(path,0,FileShare.Read,IntPtr.Zero,FileMode.Open,backupSemantics|openReparsePoint,IntPtr.Zero);
      locks.Add(handle);
      Require(!handle.IsInvalid,BadPath);
      Ordinary(path,true);
     }
    }catch{Dispose();throw;}
   }
   public void Dispose(){foreach(var handle in locks)handle.Dispose();}
  }
  static int Limit(string name){
   return name==Manifest?4096:name.EndsWith(".md",StringComparison.Ordinal)?MiB:8*MiB;
  }
  static string Hash(Stream stream){
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
  }
  static Dictionary<string,string> ReadManifest(string folder){
   string path=Path.Combine(folder,Manifest);
   Ordinary(path,false);
   var map=new Dictionary<string,string>(StringComparer.Ordinal);
   using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    Require(input.Length>0&&input.Length<=Limit(Manifest),Invalid);
    using(var reader=new StreamReader(input,Encoding.ASCII,false)){
     string line;
     while((line=reader.ReadLine())!=null){
      Require(line.Length>66&&Regex.IsMatch(line,@"\A[0-9A-Fa-f]{64}  "),Invalid);
      string name=line.Substring(66);
      Require(name!=Manifest&&Array.IndexOf(Names,name)>=0&&!map.ContainsKey(name),Invalid);
      map.Add(name,line.Substring(0,64));
     }
    }
   }
   Require(map.Count==Names.Length-1,Invalid);
   return map;
  }
  public static void Verify(string folder,string version){
   folder=Local(folder);
   Require(!String.IsNullOrWhiteSpace(version),BadVersion);
   if(version.StartsWith("v",StringComparison.Ordinal))version=version.Substring(1);
   Require(!String.IsNullOrWhiteSpace(version),BadVersion);
   using(new FolderLease(folder)){
    var map=ReadManifest(folder);
    long total=0;
    foreach(var item in map){
     string path=Path.Combine(folder,item.Key);
     Ordinary(path,false);
     using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
      Require(input.Length>0&&input.Length<=Limit(item.Key),Invalid);
      total+=input.Length;
      Require(total<=MaxSize&&String.Equals(Hash(input),item.Value,StringComparison.OrdinalIgnoreCase),BadHash);
      if(item.Key=="PuckLabs.exe")Require(FileVersionInfo.GetVersionInfo(path).ProductVersion==version,BadVersion);
     }
    }
   }
  }
  static void Write(ZipArchiveEntry entry,string path){
   using(var src=entry.Open())
   using(var dest=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    var buffer=new byte[32768];
    long left=entry.Length;
    while(left>0){
     int read=src.Read(buffer,0,(int)Math.Min(left,buffer.Length));
     Require(read>0,Invalid);
     dest.Write(buffer,0,read);
     left-=read;
    }
    Require(src.ReadByte()==-1,Invalid);
   }
  }
  static void Unpack(ZipArchive archive,string folder){
   Require(archive.Entries.Count==Names.Length,Invalid);
   var seen=new HashSet<string>(StringComparer.Ordinal);
   long total=0;
   foreach(var entry in archive.Entries){
    string name=entry.FullName;
    Require(Array.IndexOf(Names,name)>=0&&seen.Add(name),Invalid);
    int type=(entry.ExternalAttributes>>16)&0xf000;
    Require((type==0||type==0x8000)&&(entry.ExternalAttributes&0x410)==0,Invalid);
    Require(entry.Length>0&&entry.Length<=Limit(name),Invalid);
    total+=entry.Length;
    Require(total<=MaxSize,Invalid);
   }
   foreach(var entry in archive.Entries)Write(entry,Path.Combine(folder,entry.FullName));
  }
  public static void Extract(string zip,string folder,string version,string expectedHash){
   zip=Local(zip);folder=Local(folder);
   string parent=Path.GetDirectoryName(folder);
   Require(expectedHash!=null&&Regex.IsMatch(expectedHash,@"\A[0-9A-Fa-f]{64}\z"),BadHash);
   using(new FolderLease(Path.GetDirectoryName(zip)))
   using(new FolderLease(parent)){
    Require(!Directory.Exists(folder)&&!File.Exists(folder),"La cartella di aggiornamento esiste già.");
    Ordinary(zip,false);
    using(var input=File.Open(zip,FileMode.Open,FileAccess.Read,FileShare.Read)){
     Require(input.Length>0&&input.Length<=MaxSize&&String.Equals(Hash(input),expectedHash,StringComparison.OrdinalIgnoreCase),BadHash);
     input.Position=0;
     string stage=Path.Combine(parent,".pl-"+Guid.NewGuid().ToString("N"));
     if(!CreateDirectory(stage,IntPtr.Zero))throw new IOException(BadPath);
     try{
      using(new FolderLease(stage)){
       using(var archive=new ZipArchive(input,ZipArchiveMode.Read,true))Unpack(archive,stage);
       Verify(stage,version);
      }
      Directory.Move(stage,folder);
     }catch{
      // Only remove the six owned files. Never recursively delete a tree.
      try{
       using(new FolderLease(stage)){
        foreach(string name in Names){
         string file=Path.Combine(stage,name);
         if(File.Exists(file)){Ordinary(file,false);File.Delete(file);}
        }
       }
       Directory.Delete(stage,false);
      }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
      throw;
     }
    }
   }
  }
 }
}
