using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Rink {
 internal static class InstallBundle {
  // Keep the entry point last. Never enumerate or replace user files.
  static readonly string[] Names={"Hardware.exe","PuckLabs.Audit.exe","README.md","NOTICE.md","SHA256SUMS.txt","PuckLabs.exe"};
  const string BadPath="Percorso non valido.";
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool CreateDirectory(string path,IntPtr security);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern SafeFileHandle CreateFile(string path,uint access,FileShare share,IntPtr security,
                                         FileMode mode,uint flags,IntPtr template);

  static void Require(bool ok){if(!ok)throw new IOException(BadPath);}
  static string Local(string raw){
   Require(Regex.IsMatch(raw??"",@"^[A-Za-z]:[\\/]")&&raw.IndexOf(':',2)<0);
   string path=Path.GetFullPath(raw).TrimEnd('\\');
   Require(path.Length>3&&Regex.IsMatch(path,@"^[A-Za-z]:\\"));
   var type=new DriveInfo(Path.GetPathRoot(path)).DriveType;
   Require(type==DriveType.Fixed||type==DriveType.Removable||type==DriveType.Ram);
   return path;
  }
  static bool RegularFile(string path){
   try{
    Require((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==0);
    return true;
   }catch(FileNotFoundException){return false;}
  }
  // Retain every ancestor through the entire replacement and rollback, not
  // just while checking each manifest. Never follow a junction to its target.
  static SafeFileHandle Hold(string directory){
   const uint backupSemantics=0x02000000,openReparsePoint=0x00200000;
   var handle=CreateFile(directory,0,FileShare.Read,IntPtr.Zero,FileMode.Open,backupSemantics|openReparsePoint,IntPtr.Zero);
   try{
    Require(!handle.IsInvalid);
    Require((File.GetAttributes(directory)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==FileAttributes.Directory);
    return handle;
   }catch{handle.Dispose();throw;}
  }
  static void Restore(string target,string old,int attempted,string previous,Exception original){
   var problems=new List<Exception>{original};
   // ReplaceFile may save the original before failing to move the new file.
   // Check the attempted operation too, including a missing target. Copy each
   // backup first so even a partial recovery retains all original bytes.
   for(int i=attempted;i>=0;i--){
    try{
     string backup=Path.Combine(old,Names[i]);
     if(!RegularFile(backup))continue;
     string dest=Path.Combine(target,Names[i]);
     string copy=Path.Combine(old,"restore-"+i+".tmp");
     Require(!RegularFile(copy));
     File.Copy(backup,copy,false);
     Require(RegularFile(copy));
     if(RegularFile(dest))File.Replace(copy,dest,null);
     else File.Move(copy,dest);
    }catch(Exception e){problems.Add(e);}
   }
   try{UpdatePackage.Verify(target,previous);}catch(Exception e){problems.Add(e);}
   if(problems.Count>1)throw new AggregateException("Ripristino incompleto. Conserva la cartella old.",problems);
  }
  static void Replace(string target,string source,string old,string previous,string next){
   int attempted=-1;
   try{
    for(int i=0;i<Names.Length;i++){
     string incoming=Path.Combine(source,Names[i]),dest=Path.Combine(target,Names[i]),backup=Path.Combine(old,Names[i]);
     Require(RegularFile(incoming)&&RegularFile(dest)&&!RegularFile(backup));
     attempted=i;
     File.Replace(incoming,dest,backup);
     Require(RegularFile(backup)&&RegularFile(dest));
    }
    UpdatePackage.Verify(target,next);
   }catch(Exception original){
    Restore(target,old,attempted,previous,original);
    throw;
   }
  }
  internal static void Apply(string target,string source,string previous,string next){
   target=Local(target);source=Local(source);
   string work=Path.GetDirectoryName(source);
   Require(String.Equals(Path.GetDirectoryName(work),target,StringComparison.OrdinalIgnoreCase)&&
           Regex.IsMatch(Path.GetFileName(work),@"\A\.pucklabs-[0-9A-Fa-f]{32}\z")&&
           !String.Equals(Path.GetFileName(source),"old",StringComparison.OrdinalIgnoreCase));
   string old=Path.Combine(work,"old");
   var handles=new List<SafeFileHandle>();
   try{
    string path=Path.GetPathRoot(source);
    foreach(string part in source.Substring(path.Length).Split('\\')){
     path=Path.Combine(path,part);
     handles.Add(Hold(path));
    }
    UpdatePackage.Verify(target,previous);
    UpdatePackage.Verify(source,next);
    if(!CreateDirectory(old,IntPtr.Zero))throw new IOException("La cartella di aggiornamento esiste già.");
    using(Hold(old)){
     Replace(target,source,old,previous,next);
     // New version verified. A locked backup must not turn a successful
     // installation into a reported failure or trigger another rollback.
     foreach(string name in Names){
      string file=Path.Combine(old,name);
      try{if(RegularFile(file))File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
    try{Directory.Delete(old,false);}catch(IOException){}catch(UnauthorizedAccessException){}
   }finally{foreach(var handle in handles)handle.Dispose();}
  }
 }
}
