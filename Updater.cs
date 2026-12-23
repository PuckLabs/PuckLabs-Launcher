using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Rink {
 internal static class Updater {
  const string Exe="PuckLabs.exe",Zip="release.zip",Ticket="PUCKLABS_CLEANUP";
  const string Pattern=@"\A\.pucklabs-[0-9a-f]{32}\z";
  static readonly string Here=Path.GetFullPath(Core.Here).TrimEnd('\\');
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool CreateDirectory(string path,IntPtr security);
  static void Require(bool ok){if(!ok)throw new InvalidDataException("Aggiornamento non riuscito.");}
  static string App(string folder){return Path.Combine(folder,Exe);}
  static void Regular(string path,bool directory){
   Require((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==
           (directory?FileAttributes.Directory:0));
  }
  static ProcessStartInfo Command(string folder,string args){
   return new ProcessStartInfo(App(folder),args){UseShellExecute=false,WorkingDirectory=folder};
  }
  static void Remove(string dir,string name){
   try{
    Regular(dir,true);
    string file=Path.Combine(dir,name);
    if(File.Exists(file)){Regular(file,false);File.Delete(file);}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  static void Empty(string dir){
   try{Regular(dir,true);Directory.Delete(dir,false);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  // Start a copy of the running launcher, never an installer from a release.
  internal static void Launch(UpdateRelease release){
   Require(!Core.Busy()&&String.Equals(Assembly.GetExecutingAssembly().Location,App(Here),StringComparison.OrdinalIgnoreCase));
   UpdatePackage.Verify(Here,ReleaseFeed.Current);
   string work=Path.Combine(Here,".pucklabs-"+Guid.NewGuid().ToString("N"));
   Require(CreateDirectory(work,IntPtr.Zero));
   try{
    ReleaseFeed.Download(release,Path.Combine(work,Zip));
    Regular(work,true);
    File.Copy(App(Here),App(work),false);
    Regular(App(work),false);
    Require(Core.Hash(App(work))==Core.Hash(App(Here))&&!Core.Busy());
    string id=Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
    using(var child=Process.Start(Command(work,"--apply-release "+id)))Require(child!=null);
   }catch{
    Remove(work,Zip);Remove(work,Exe);Empty(work);throw;
   }
  }
  static bool ParentClosed(int pid){
   try{using(var parent=Process.GetProcessById(pid))return parent.WaitForExit(20000);}
   catch(ArgumentException){return true;}
  }
  static void SmokeTest(string source,string work){
   var info=Command(source,"--controllo-ui");
   info.WorkingDirectory=work;
   using(var test=Process.Start(info)){
    Require(test!=null&&test.WaitForExit(60000)&&test.ExitCode==0);
   }
   string report=Path.Combine(work,"ui-test.txt");
   Regular(report,false);
   Require(File.ReadAllLines(report).Length==20);
   Remove(work,"ui-test.txt");
  }
  // No caller-supplied paths or digests. The helper is eligible only inside
  // a fresh staging directory next to a byte-identical installed launcher.
  internal static int Install(string[] args){
   try{
    int pid;
    if(args.Length!=2||!int.TryParse(args[1],out pid)||pid<=0)return 2;
    string name=Path.GetFileName(Here);
    if(!Regex.IsMatch(name,Pattern)||!ParentClosed(pid))return 2;
    string target=Path.GetDirectoryName(Here);
    string source=Path.Combine(Here,"new"),zip=Path.Combine(Here,Zip);
    Regular(Here,true);Regular(App(Here),false);
    string helperHash=Core.Hash(App(Here));
    bool owner;
    using(var gate=new Mutex(true,@"Local\PuckLabs.ApplyRelease",out owner)){
     if(!owner)return 3;
     try{
      UpdatePackage.Verify(target,ReleaseFeed.Current);
      Require(helperHash==Core.Hash(App(target)));
      bool done=false;
      try{
       Require(!Core.Busy());
       var release=ReleaseFeed.Latest();
       Require(release!=null);
       UpdatePackage.Extract(zip,source,release.Version,release.Hash);
       SmokeTest(source,Here);
       Require(!Core.Busy());
       InstallBundle.Apply(target,source,ReleaseFeed.Current,release.Version);
       done=true;
       Empty(source);
      }catch{
       // Never restart a partially restored or unverified bundle.
       UpdatePackage.Verify(target,ReleaseFeed.Current);
       Require(helperHash==Core.Hash(App(target)));
      }
      Remove(Here,Zip);
      var start=Command(target,done?"--updated":"--update-failed");
      start.EnvironmentVariables[Ticket]=name+"|"+helperHash;
      using(var app=Process.Start(start))Require(app!=null);
      return done?0:1;
     }finally{gate.ReleaseMutex();}
    }
   }catch{return 4;}
  }
  // Only the old helper is still locked until its process exits. Never
  // remove a directory tree, a failed rollback or any other local files.
  internal static void Finish(){
   string token=Environment.GetEnvironmentVariable(Ticket);
   Environment.SetEnvironmentVariable(Ticket,null);
   if(String.IsNullOrEmpty(token))return;
   var parts=token.Split('|');
   if(parts.Length!=2||!Regex.IsMatch(parts[0],Pattern)||!Regex.IsMatch(parts[1],@"\A[0-9a-f]{64}\z"))return;
   Task.Run(()=>{
    string work=Path.Combine(Here,parts[0]);
    for(int i=0;i<60;i++){
     try{
      Regular(Here,true);Regular(work,true);Regular(App(work),false);
      if(Core.Hash(App(work))!=parts[1])return;
      File.Delete(App(work));Empty(work);return;
     }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){return;}
     Thread.Sleep(150);
    }
   });
  }
 }
}
