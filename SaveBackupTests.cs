using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Rink {
 public static class SaveBackupTests {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
  static extern bool CreateHardLink(string link,string target,IntPtr security);
  static bool Rejected(Action action){
   try{action();return false;}catch(IOException){return true;}
  }
  public static void Run(Action<bool,string> check,string storage){
   int tries=0,checks=0;
   SaveBackup.CommitSnapshot(()=>{if(++tries<3)throw new IOException("locked",unchecked((int)0x80070005));},()=>checks++);
   check(tries==3&&checks==2,"verify the entire snapshot again after a blocked rename");
   tries=0;
   check(Rejected(()=>SaveBackup.CommitSnapshot(()=>{tries++;throw new IOException("sharing",unchecked((int)0x80070020));},()=>{throw new IOException("snapshot changed");}))&&tries==1,"stop if a snapshot changed during the delay");
   tries=0;
   check(Rejected(()=>SaveBackup.CommitSnapshot(()=>{tries++;throw new IOException("exists",unchecked((int)0x800700b7));},()=>{}))&&tries==1,"never retry a destination collision");
   string home=Path.Combine(storage,"sb-"+Guid.NewGuid().ToString("N").Substring(0,12));
   string run=Path.Combine(home,"r"),save=Path.Combine(run,"_SaveData"),root=Path.Combine(save,"PPSA34063");
   string auto=Path.Combine(home,"a"),manual=Path.Combine(home,"m");
   Func<string> backup=()=>SaveBackup.BeforePlay(run,auto);
   if(Directory.Exists(home)||File.Exists(home))throw new IOException();
   Directory.CreateDirectory(home);
   try{
    check(backup()=="empty"&&!Directory.Exists(run)&&!Directory.Exists(auto),"no writes when saves do not exist");
    string slot=Directory.CreateDirectory(Path.Combine(root,"BeAPro0")).FullName;
    check(backup()=="empty"&&!Directory.Exists(auto),"ignore empty directories");
    var data=Path.Combine(slot,"DATA");var index=Path.Combine(slot,"INDEX");
    File.WriteAllText(data,"save1");File.WriteAllText(index,"layout");
    File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(slot,"sce_sys")).FullName,"param.bin"),"meta");
    File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root,"Profile0")).FullName,"DATA"),"prefs");
    File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root,"BeAGM0")).FullName,"DATA"),"franchise");
    File.WriteAllText(Path.Combine(save,"other"),"manual only");
    check(backup()=="created","initial save backup");
    string first=Directory.GetDirectories(auto).Single();
    string copy=Path.Combine(first,"_SaveData","PPSA34063","BeAPro0","DATA");
    check(File.ReadAllText(copy)=="save1"&&Directory.GetFiles(first,"*",SearchOption.AllDirectories).Length==5,"auto preserves complete title only");
    File.SetLastWriteTimeUtc(data,DateTime.UtcNow.AddMinutes(-20));
    check(backup()=="current"&&Directory.GetDirectories(auto).Length==1,"verify and reuse identical backup");
    var old=File.GetLastWriteTimeUtc(data);
    File.WriteAllText(data,"save2");File.SetLastWriteTimeUtc(data,old);
    check(backup()=="created"&&Directory.GetDirectories(auto).Length==2&&File.ReadAllText(copy)=="save1","detect same-time changes without overwriting");
    File.WriteAllText(data,"save1");
    check(backup()=="current"&&Directory.GetDirectories(auto).Length==2,"return to existing content");
    File.WriteAllText(copy,"wrong");
    check(backup()=="failed"&&File.ReadAllText(copy)=="wrong"&&File.ReadAllText(data)=="save1","never trust or repair an altered snapshot");
    File.WriteAllText(data,"save3");
    using(File.Open(index,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
     check(backup()=="failed"&&Directory.GetDirectories(auto).Length==2,"locked file never publishes a partial copy");
    string alias=Path.Combine(slot,"alias");
    if(CreateHardLink(alias,data,IntPtr.Zero)){
     check(backup()=="failed"&&Rejected(()=>SaveBackup.Manual(save,manual))&&!Directory.Exists(manual),"reject hard links");
     File.Delete(alias);
    }
    check(SaveBackup.BeforePlay(run,Path.Combine(root,"nested"))=="failed"&&Rejected(()=>SaveBackup.Manual(save,Path.Combine(save,"nested"))),"reject nested destinations");
    check(SaveBackup.BeforePlay(run,"not-rooted")=="failed","require absolute backup directory");
    string limit=Path.Combine(auto,"budget");
    using(var file=new FileStream(limit,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.SetLength(256L*1024*1024);
    check(backup()=="skipped"&&Directory.GetDirectories(auto).Length==2&&File.Exists(limit),"respect aggregate storage limit without eviction");
    check(SaveBackup.Manual(save,manual)==6&&File.ReadAllText(Path.Combine(manual,"PPSA34063","BeAPro0","DATA"))=="save3","manual copy matches legacy layout");
    check(Rejected(()=>SaveBackup.Manual(save,manual))&&File.ReadAllText(Path.Combine(manual,"other"))=="manual only","manual destinations cannot be merged");
   }finally{if(Directory.Exists(home))Directory.Delete(home,true);}
  }
 }
}
