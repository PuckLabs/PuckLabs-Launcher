using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PuckLabs.Tests")]

namespace Rink {
// Faceoff's game-patch reader checks the title, version, process and original
// window in guest memory. Build that window locally for one known renderer.
// Nothing is written to app0. This plan has no effect on a successful lookup.
public sealed class RenderCleanup : IDisposable {
 internal const string Module="Engine.Render.Core2.PlatformPs5.prx";
 internal const string Label="PuckLabs renderer cleanup v1";
 const string ModuleHash="604b534607fa5cdf1b38e637f5b574bf2bb2a5c334b76f2bb44a8b918cbd5859";
 const int ModuleBytes=3960608;
 // Guest RVAs. The file's text segment starts at file offset 0x4000.
 // The success branch enters the release block at 0xf4484. The empty
 // bucket and exhausted chain have their own 12-byte path immediately
 // before that block. Continue with the next resource flag on a miss,
 // leaving all real releases, the reference count and final teardown alone.
 internal const int Anchor=0xf4460,Missing=0xf4478,Next=0xf45dd,Width=44;
 FileStream plan;
 string ownedPath;
 public bool Enabled {get{return plan!=null;}}
 RenderCleanup(){}
 static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","").ToLowerInvariant();}
 internal static string Describe(byte[] original){
  if(original==null||original.Length!=Width)throw new ArgumentException("Unexpected renderer window");
  var fixedWindow=(byte[])original.Clone();
  int pos=Missing-Anchor;
  fixedWindow[pos]=0xe9;
  Buffer.BlockCopy(BitConverter.GetBytes(Next-(Missing+5)),0,fixedWindow,pos+1,4);
  var edit=new {offset=Anchor.ToString("x"),off=Hex(original),on=Hex(fixedWindow)};
  return new JavaScriptSerializer().Serialize(new {
   id="PPSA34063",version="01.003.001",process="eboot.bin",
   mods=new[]{new {name=Label,enabled=true,memory=new[]{edit}}}
  });
 }
 static byte[] VerifiedWindow(string game){
  var f=new FileInfo(Path.Combine(game,Module));
  if(!f.Exists||f.Length!=ModuleBytes||(f.Attributes&FileAttributes.ReparsePoint)!=0)return null;
  using(var input=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read))
  using(var hash=SHA256.Create()){
   if(input.Length!=ModuleBytes||Hex(hash.ComputeHash(input))!=ModuleHash)return null;
   input.Position=0x4000+Anchor;
   var window=new byte[Width];
   int count=0;
   while(count<Width){
    int n=input.Read(window,count,Width-count);
    if(n==0)return null;
    count+=n;
   }
   return window;
  }
 }
 public static RenderCleanup Attach(Setup p,ProcessStartInfo si){
  var fix=new RenderCleanup();
  if(p.Duy||!Core.ValidGame(p.Game,true)||!String.Equals(Path.GetFileName(si.FileName),"kyty_emulator.exe",StringComparison.OrdinalIgnoreCase)
    ||si.Arguments.IndexOf("--game-patch",StringComparison.OrdinalIgnoreCase)>=0||si.Arguments.IndexOf("--network",StringComparison.OrdinalIgnoreCase)>=0)return fix;
  try{
   var window=VerifiedWindow(p.Game);
   if(window==null)return fix;
   fix.Open(si,window);
  }catch(IOException){fix.Dispose();}catch(UnauthorizedAccessException){fix.Dispose();}
  return fix;
 }
 void Open(ProcessStartInfo si,byte[] window){
  var dir=new DirectoryInfo(si.WorkingDirectory);
  if(!dir.Exists||(dir.Attributes&FileAttributes.ReparsePoint)!=0)return;
  var name="pucklabs-render-"+Guid.NewGuid().ToString("N")+".json";
  var bytes=Encoding.UTF8.GetBytes(Describe(window));
  string path=Path.Combine(dir.FullName,name);
  using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  {ownedPath=path;output.Write(bytes,0,bytes.Length);}
  plan=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(plan.Length!=bytes.Length)throw new IOException();
  foreach(byte b in bytes)if(plan.ReadByte()!=b)throw new IOException();
  si.Arguments+=" --game-patch "+name;
 }
 internal void Observe(string line){
  // The engine has already parsed the entire plan at either milestone.
  // Remove it early, even if the launcher is killed later during play.
  if(line=="Game cheat: waiting for the matching module"||line=="Successfully applied cheat: "+Label)Dispose();
 }
 public void Dispose(){
  var name=System.Threading.Interlocked.Exchange(ref ownedPath,null);
  if(name==null)return;
  var f=plan;
  plan=null;
  try{if(f!=null)f.Dispose();}finally{
   try{File.Delete(name);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
}
