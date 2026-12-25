using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Rink {
 // A snapshot is published only after both the copy and a second read
 // of the source agree. Never merge into a save directory or an old copy.
 public static class SaveBackup {
  const string Title="PPSA34063", Invalid="Verifica salvataggio fallita.";
  const long MaxBytes=256L*1024*1024;
  const int MaxEntries=8192;
  sealed class Limit:Exception {}
  sealed class Budget {
   public long Bytes=MaxBytes;
   public int Entries=MaxEntries;
   public void Use(long size){if(--Entries<0||size<0||(Bytes-=size)<0)throw new Limit();}
  }
  static void Require(bool ok){if(!ok)throw new IOException(Invalid);}
  static string Local(string raw){
   Require(!String.IsNullOrWhiteSpace(raw)&&raw.Length>3&&raw[1]==':'&&(raw[2]=='\\'||raw[2]=='/')&&raw.IndexOf(':',2)<0);
   string path=Path.GetFullPath(raw).TrimEnd('\\');
   Require(path.Length>3&&path[1]==':');
   var drive=new DriveInfo(Path.GetPathRoot(path)).DriveType;
   Require(drive==DriveType.Fixed||drive==DriveType.Removable||drive==DriveType.Ram);
   return path;
  }
  [StructLayout(LayoutKind.Sequential)] struct FileInfoNative {
   public uint Attributes,CreatedLow,CreatedHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
  static extern SafeFileHandle CreateFile(string path,uint access,FileShare share,IntPtr security,FileMode mode,uint flags,IntPtr template);
  [DllImport("kernel32.dll")] static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileInfoNative info);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool CreateDirectory(string path,IntPtr security);
  // Open the entry itself. Reject both reparse points and multiply linked files.
  static SafeFileHandle Open(string path,bool directory){
   var h=CreateFile(path,directory?0u:0x80000000u,directory?FileShare.ReadWrite:FileShare.Read,IntPtr.Zero,
       FileMode.Open,directory?0x02200000u:0x00200000u,IntPtr.Zero);
   try{
    FileInfoNative info;
    Require(!h.IsInvalid);
    Require(GetFileInformationByHandle(h,out info));
    var flags=(FileAttributes)info.Attributes&(FileAttributes.Directory|FileAttributes.Device|FileAttributes.ReparsePoint);
    Require(directory?flags==FileAttributes.Directory:flags==0&&info.Links==1);
    return h;
   }catch{h.Dispose();throw;}
  }
  // Hold each ancestor against renaming. Never create missing source folders.
  sealed class Chain:IDisposable {
   readonly Stack<SafeFileHandle> locks=new Stack<SafeFileHandle>();
   public bool Enter(string path,bool create){
    string dir=Path.GetPathRoot(path);
    foreach(var part in path.Substring(dir.Length).Split('\\')){
     dir=Path.Combine(dir,part);
     try{File.GetAttributes(dir);}
     catch(FileNotFoundException){if(!create)return false;Require(CreateDirectory(dir,IntPtr.Zero));}
     catch(DirectoryNotFoundException){if(!create)return false;Require(CreateDirectory(dir,IntPtr.Zero));}
     locks.Push(Open(dir,true));
    }
    return true;
   }
   public void Dispose(){while(locks.Count>0)locks.Pop().Dispose();}
  }
  static string Hex(byte[] hash){return BitConverter.ToString(hash).Replace("-","");}
  sealed class Tree:SortedDictionary<string,string> {
   public int Files;
   public Tree():base(StringComparer.Ordinal){}
   public string Key(){
    var text=new StringBuilder();
    foreach(var row in this)text.Append(row.Key).Append('\0').Append(row.Value).Append('\n');
    using(var sha=SHA256.Create())return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Substring(0,24);
   }
  }
  // With no manifest, count occupied space only. Never hash old snapshots
  // on every launch. The matching content address is always reverified.
  static void Scan(string dir,string prefix,Tree tree,Budget budget,int depth=0){
   Require(depth<=24);
   foreach(var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
    Require((entry.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Device))==0);
    Require(entry.Name==entry.Name.TrimEnd(' ','.'));
    string name=prefix+entry.Name;
    if((entry.Attributes&FileAttributes.Directory)!=0){
     if(budget!=null)budget.Use(0);
     if(tree!=null)tree.Add(name+"\\","");
     using(Open(entry.FullName,true))Scan(entry.FullName,name+"\\",tree,budget,depth+1);
    }else{
     if(tree==null){budget.Use(((FileInfo)entry).Length);continue;}
     using(var handle=Open(entry.FullName,false))
     using(var input=new FileStream(handle,FileAccess.Read))
     using(var sha=SHA256.Create()){
      if(budget!=null)budget.Use(input.Length);
      tree.Add(name,Hex(sha.ComputeHash(input)));tree.Files++;
     }
    }
   }
  }
  static void Verify(string path,Tree expected,bool automatic){
   var actual=new Tree();
   Scan(path,"",actual,automatic?new Budget():null);
   Require(actual.SequenceEqual(expected));
  }
  static void Make(string path,Stack<string> dirs){
   using(var parent=new Chain()){
    Require(parent.Enter(Path.GetDirectoryName(path),false)&&CreateDirectory(path,IntPtr.Zero));
    dirs.Push(path);
   }
  }
  // Windows may briefly hold a new file open after it has been checked.
  // Retry only the final rename, with a fresh verification on each attempt.
  internal static void CommitSnapshot(Action rename,Action recheck){
   for(int attempt=0;;attempt++){
    try{rename();return;}
    catch(IOException e){
     if(attempt>=3||(e.HResult!=unchecked((int)0x80070005)&&e.HResult!=unchecked((int)0x80070020)))throw;
    }
    System.Threading.Thread.Sleep(60<<attempt);
    recheck();
   }
  }
  static void Publish(string root,string dest,Tree tree,bool automatic){
   string temp=Path.Combine(Path.GetDirectoryName(dest),".tmp-"+Guid.NewGuid().ToString("N"));
   var dirs=new Stack<string>();var files=new List<string>();
   var remaining=new Budget();
   try{
    Make(temp,dirs);
    string target=temp;
    using(var locks=new Chain()){
     Require(locks.Enter(temp,false));
     if(automatic){
      target=Path.Combine(target,"_SaveData");Make(target,dirs);
      target=Path.Combine(target,Title);Make(target,dirs);
     }
     foreach(var row in tree){
      string path=Path.Combine(target,row.Key.TrimEnd('\\'));
      if(row.Value==""){Make(path,dirs);continue;}
      using(var parents=new Chain()){
       string src=Path.Combine(root,row.Key);
       Require(parents.Enter(Path.GetDirectoryName(src),false)&&parents.Enter(Path.GetDirectoryName(path),false));
       using(var h=Open(src,false))
       using(var input=new FileStream(h,FileAccess.Read))
       using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
        files.Add(path);
        if(automatic)remaining.Use(input.Length);
        input.CopyTo(output);output.Flush(true);
       }
      }
     }
     Require(locks.Enter(target,false));
     Verify(target,tree,automatic);
     Verify(root,tree,automatic);
    }
    CommitSnapshot(()=>Directory.Move(temp,dest),()=>{
     Require(!Directory.Exists(dest)&&!File.Exists(dest));
     using(var locks=new Chain()){
      Require(locks.Enter(target,false));
      Verify(target,tree,automatic);
      Verify(root,tree,automatic);
     }
    });
   }catch{
    // Only the named files created by this invocation, never an old copy.
    foreach(var path in files.Concat(dirs))try{
     using(var parent=new Chain()){
      if(!parent.Enter(Path.GetDirectoryName(path),false))continue;
      if(dirs.Contains(path))Directory.Delete(path,false);
      else File.Delete(path);
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
    throw;
   }
  }
  static void Separate(string a,string b){
   Require(!(a+"\\").StartsWith(b+"\\",StringComparison.OrdinalIgnoreCase)&&!(b+"\\").StartsWith(a+"\\",StringComparison.OrdinalIgnoreCase));
  }
  public static string BeforePlay(string run,string backupRoot){
   try{
    string source=Path.Combine(Local(run),"_SaveData",Title);
    backupRoot=Local(backupRoot);Separate(Path.GetDirectoryName(source),backupRoot);
    using(var locks=new Chain()){
     if(!locks.Enter(source,false))return "empty";
     var tree=new Tree();var budget=new Budget();
     Scan(source,"",tree,budget);
     if(tree.Files==0)return "empty";
     Require(locks.Enter(backupRoot,true));
     string dest=Path.Combine(backupRoot,"Auto-"+tree.Key());
     string saved=Path.Combine(dest,"_SaveData",Title);
     if(locks.Enter(saved,false)){
      Verify(saved,tree,true);Verify(source,tree,true);return "current";
     }
     Require(!Directory.Exists(dest)&&!File.Exists(dest));
     budget.Use(0);budget.Use(0);budget.Use(0);
     Scan(backupRoot,"",null,budget);
     Publish(source,dest,tree,true);
     return "created";
    }
   }catch(Limit){return "skipped";}
    catch(Exception){return "failed";}
  }
  public static int Manual(string root,string dest){
   root=Local(root);dest=Local(dest);Separate(root,dest);
   using(var locks=new Chain()){
    Require(locks.Enter(root,false));
    var tree=new Tree();Scan(root,"",tree,null);
    Require(tree.Files!=0&&locks.Enter(Path.GetDirectoryName(dest),true));
    if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("Copia già presente.");
    Publish(root,dest,tree,false);
    return tree.Files;
   }
  }
 }
}
