using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Rink {
 // A fallback for a new display, profile or launcher directory. Never import
 // graphics settings, download preferences, or a trial with separate saves.
 public static class GameFolder {
  const string Marker="ultimo-gioco.txt";
  static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
  static readonly string[] Required={
   "eboot.bin",@"sce_sys\param.json",@"Data\initfs_Ps5",@"Patch\initfs_Ps5",@"Patch\Ps5\contentsb.toc"
  };

  static bool Unavailable(Exception e){
   return e is IOException||e is UnauthorizedAccessException||e is ArgumentException||
    e is NotSupportedException||e is System.Security.SecurityException||
    e is InvalidOperationException||e is FormatException;
  }
  static bool Ordinary(string path,bool directory){
   var type=File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint);
   return type==(directory?FileAttributes.Directory:0);
  }
  // Check each parent before descending. Even a drive-letter path can point
  // at a network share or traverse a junction.
  static string Local(string raw,bool create){
   if(String.IsNullOrWhiteSpace(raw)||raw.Length>240||!Regex.IsMatch(raw,@"^[A-Za-z]:[\\/]")||
      raw.IndexOf(':',2)>=0||raw.IndexOfAny(Path.GetInvalidPathChars())>=0)return "";
   var drive=new DriveInfo(raw.Substring(0,2)+"\\").DriveType;
   if(drive!=DriveType.Fixed&&drive!=DriveType.Removable&&drive!=DriveType.Ram)return "";
   string path=Path.GetFullPath(raw).TrimEnd('\\');
   if(path.Length<=3||!Regex.IsMatch(path,@"^[A-Za-z]:\\"))return "";
   string current=Path.GetPathRoot(path);
   foreach(string part in path.Substring(current.Length).Split('\\')){
    current=Path.Combine(current,part);
    try{if(!Ordinary(current,true))return "";continue;}
    catch(FileNotFoundException){if(!create)return "";}
    catch(DirectoryNotFoundException){if(!create)return "";}
    Directory.CreateDirectory(current);
    if(!Ordinary(current,true))return "";
   }
   return path;
  }
  static string Validated(string path){
   try{
    string root=Local(path,false);
    if(root==""||Core.TrialGame(root)||root.EndsWith(@"\ProvaCAS\Gioco",StringComparison.OrdinalIgnoreCase))return "";
    foreach(string folder in new[]{"sce_sys","Data","Patch",@"Patch\Ps5"})
     if(!Ordinary(Path.Combine(root,folder),true))return "";
    foreach(string item in Required)if(!Ordinary(Path.Combine(root,item),false))return "";
    if(new FileInfo(Path.Combine(root,@"sce_sys\param.json")).Length>1048576)return "";
    return Core.ValidGame(root)?root:"";
   }catch(Exception e){if(!Unavailable(e))throw;return "";}
  }
  static string ReadSmall(string file,long max){
   if(!Ordinary(file,false))return "";
   using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
    if(input.Length==0||input.Length>max)return "";
    using(var reader=new StreamReader(input,Utf8))return reader.ReadToEnd();
   }
  }
  // Read only the previous launcher's known profile layout. An ambiguous
  // selection or an unexpectedly large tree requires manual selection.
  static string Previous(string home){
   string profiles=Path.Combine(home,"Profili"),found="";
   if(!Ordinary(profiles,true))return "";
   var js=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=10};
   int dirs=0,entries=0;
   foreach(string dir in Directory.EnumerateFileSystemEntries(profiles)){
    if(++dirs>16)return "";
    if(!Regex.IsMatch(Path.GetFileName(dir),@"^[A-Fa-f0-9]{16}$")||!Ordinary(dir,true))continue;
    foreach(string file in Directory.EnumerateFileSystemEntries(dir)){
     if(++entries>128)return "";
     if(!Regex.IsMatch(Path.GetFileName(file),@"^[A-Fa-f0-9]{4,8}-[A-Fa-f0-9]{4,8}-\d{3,5}x\d{3,5}-[123]\.json$"))continue;
     string text=ReadSmall(file,262144);
     if(text=="")continue;
     var record=js.Deserialize<Dictionary<string,object>>(text);
     object value;
     if(record==null||!record.TryGetValue("Game",out value))continue;
     string path=Validated(value as string);
     if(path=="")continue;
     if(found!=""&&!String.Equals(found,path,StringComparison.OrdinalIgnoreCase))return "";
     found=path;
    }
   }
   return found;
  }
  public static string Recall(string storage=null){
   try{
    string home=Local(storage??Core.User,false);
    if(home=="")return "";
    string text;
    try{text=ReadSmall(Path.Combine(home,Marker),1024);}
    catch(FileNotFoundException){return Previous(home);}
    return Validated(text.TrimEnd('\r','\n'));
   }catch(Exception e){if(!Unavailable(e))throw;return "";}
  }
  public static void Remember(string path,string storage=null){
   try{
    string game=Validated(path);
    if(game=="")return;
    string home=Local(storage??Core.User,true);
    if(home=="")return;
    string dest=Path.Combine(home,Marker),temp=Path.Combine(home,Guid.NewGuid().ToString("N")+".tmp");
    bool created=false;
    try{
     using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      created=true;
      byte[] bytes=Utf8.GetBytes(game);
      stream.Write(bytes,0,bytes.Length);
     }
     bool exists;
     try{if(!Ordinary(dest,false))return;exists=true;}
     catch(FileNotFoundException){exists=false;}
     if(exists)File.Replace(temp,dest,null);else File.Move(temp,dest);
    }finally{if(created&&File.Exists(temp))File.Delete(temp);}
   }catch(Exception e){if(!Unavailable(e))throw;}
  }
 }
}
