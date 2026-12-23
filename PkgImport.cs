using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace Rink {
 // Only plain FIH packages. Extraction is delegated to the pinned, unmodified upstream CLI.
 public sealed class PkgImport {
  public const string InstallName="PuckLabs-PPSA34063-01.003.001";
  const string Sample="Patch/Ps5/superbundlelayout/nhl_installpackage_05/cas_22.cas";
  const long GiB=1073741824L;
  static readonly string[] Boot={"eboot.bin","Engine.Render.Core2.PlatformPs5.prx","sce_module/libc.prx","sce_module/libSceNpCppWebApi.prx"};
  static readonly string[] ProbePaths={"Data/initfs_Ps5","Patch/initfs_Ps5","Patch/Ps5/contentsb.toc",Sample};
  readonly Dictionary<string,long> files=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
  public int Count {get{return files.Count;}}
  public long Bytes {get;private set;}
  public long Required {get{return checked(Bytes+2*GiB);}}
  public string Package {get;private set;}
  public string Installed {get;private set;}
  public ArchiveReport Report {get;private set;}
  readonly string tools;
  readonly bool online;
  long length;
  DateTime changed;
  bool probed;
  sealed class CompressedBlockException : IOException {
   public CompressedBlockException(string message):base(message){}
  }
  public Cas22Repair Recovery22 {get;private set;}
  readonly string[] installations;
  public PkgImport(string path,string cache,bool allowDownload,params string[] installed){
   Check(!String.IsNullOrEmpty(path)&&Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")&&
    String.Equals(Path.GetExtension(path),".pkg",StringComparison.OrdinalIgnoreCase),"Scegli un file .pkg locale.");
   Package=Path.GetFullPath(path);tools=cache;online=allowDownload;
   var folder=Path.GetDirectoryName(Package);
   installations=installed.Concat(Core.GameLocations()).Concat(new[]{folder,Path.Combine(folder,"app0"),
    Path.Combine(folder,"Gioco"),Path.Combine(folder,InstallName)}).ToArray();
  }
  static void Check(bool ok,string message){if(!ok)throw new IOException(message);}
  public static string Size(long bytes){return (bytes/(double)GiB).ToString("N2",CultureInfo.GetCultureInfo(UiLanguage.Current=="EN"?"en-US":"it-IT"))+" GiB";}
  static void PlainPath(string path){
   var root=Path.GetPathRoot(path);
   Check(Regex.IsMatch(root,@"^[A-Za-z]:\\$")&&new DriveInfo(root).DriveType!=DriveType.Network,"Usa una cartella su disco locale.");
   for(string dir=path;!String.IsNullOrEmpty(dir);dir=Path.GetDirectoryName(dir))
    Check((File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0,"Scegli un percorso locale senza collegamenti o cartelle virtuali.");
  }
  public static long Free(string parent){
   try {return new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace;}catch{return 0;}
  }
  public string Target(string parent){return Path.Combine(parent,InstallName);}
  public string Problem(string parent){
   try{
    if(!Directory.Exists(parent))return "Scegli una cartella di destinazione locale.";
    PlainPath(parent);
    var drive=new DriveInfo(Path.GetPathRoot(parent));
    if(drive.DriveFormat=="FAT32")return "Scegli un’unità NTFS o exFAT.";
    if(Target(parent).Length>133)return "Scegli un percorso più corto per l’estrazione.";
    if(Directory.Exists(Target(parent))||File.Exists(Target(parent)))return "Questa installazione esiste già. Scegli un’altra cartella o aprila da Sistema.";
    var free=Free(parent);
    if(free<Required)return "Spazio insufficiente. Mancano "+Size(Required-free)+" su "+drive.Name+".";
    return "";
   }catch(Exception e){return e.Message;}
  }
  static string Quote(string s){
   Check(s.IndexOf('"')<0&&!s.EndsWith("\\"),"Percorso PKG non valido.");
   return "\""+s+"\"";
  }
  static bool SafeRelative(string s){
   return s.Length<=160&&s.Split('/').All(t=>Regex.IsMatch(t,@"^[A-Za-z0-9_][A-Za-z0-9_. -]*$")&&
    !t.EndsWith(".")&&!t.EndsWith(" ")&&!Regex.IsMatch(t,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase));
  }
  void Parse(string listing){
   Check(Regex.IsMatch(listing,@"(?m)^content ID +[A-Z]{2}\d{4}-PPSA34063_00-[A-Z0-9_]+\r?$")&&
    Regex.IsMatch(listing,@"(?m)^outer PFS +[^\r\n]*seed PPRPLAIN-NOAUTH!\r?$"),"Serve un PKG FIH in chiaro del titolo PPSA34063.");
   var count=Regex.Match(listing,@"(?m)^files +(\d+) under uroot,");
   Check(count.Success,"Indice del PKG non riconosciuto.");
   files.Clear();Bytes=0;
   foreach(string line in listing.Split('\n')){
    var m=Regex.Match(line.TrimEnd('\r'),@"^ *(\d+)  (.+)$");
    if(!m.Success)continue;
    var name=m.Groups[2].Value;
    long size;
    Check(SafeRelative(name)&&!files.ContainsKey(name),"Percorso non valido o duplicato nel PKG.");
    Check(Int64.TryParse(m.Groups[1].Value,out size)&&size>=0&&size<=64*GiB,"Dimensione del file non valida.");
    files.Add(name,size);Bytes=checked(Bytes+size);
   }
   Check(files.Count.ToString(CultureInfo.InvariantCulture)==count.Groups[1].Value&&files.Count<=10000&&Bytes<1024*GiB,"Indice incompleto o dimensioni non previste.");
   foreach(var f in Boot.Concat(ProbePaths))Check(files.ContainsKey(f)&&files[f]>0,"Nel PKG manca "+f+". Serve il pacchetto completo con la patch.");
   Check(ProbePaths.Concat(Boot).Sum(f=>files[f])<GiB,"Dimensione del campione non compatibile.");
  }
  FileStream Open(bool initial){
   PlainPath(Package);
   var stream=File.Open(Package,FileMode.Open,FileAccess.Read,FileShare.Read);
   try{
    var magic=new byte[4];
    Check(stream.Read(magic,0,4)==4,"Il pacchetto è vuoto o troncato.");
    if(magic.SequenceEqual(new byte[]{127,76,73,72}))throw new IOException("Pacchetto LIH non supportato. Seleziona il PKG principale FIH già in chiaro.");
    Check(magic.SequenceEqual(new byte[]{127,70,73,72}),"Formato non supportato. Sono ammessi solo pacchetti FIH in chiaro.");
    var stamp=File.GetLastWriteTimeUtc(Package);
    if(initial){length=stream.Length;changed=stamp;}
    else Check(stream.Length==length&&changed==stamp,"Il PKG è cambiato dopo il controllo. Selezionalo di nuovo.");
    return stream;
   }catch{stream.Dispose();throw;}
  }
  string Run(string exe,string output,bool sample,Action<string> progress,CancellationToken cancel,bool omitCas=false){
   var args=Quote(Package)+(output==null?" --list":" "+Quote(output)+" --jobs 2");
   if(sample||omitCas){
    var selected=sample?(IEnumerable<string>)ProbePaths:files.Keys;
    foreach(string path in selected){
     if(omitCas&&String.Equals(path,Sample,StringComparison.OrdinalIgnoreCase))continue;
     args+=" --only "+Quote(path);
    }
    Check(args.Length+exe.Length<32000,"Troppi percorsi nel pacchetto.");
   }
   var start=new ProcessStartInfo(exe,args){
    WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
    RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
   };
   start.EnvironmentVariables["NO_COLOR"]="1";
   var log=new StringBuilder();var errors=new StringBuilder();
   using(var proc=new Process{StartInfo=start}){
    proc.OutputDataReceived+=(sender,e)=>{
     string line=e.Data;if(line==null)return;
     if(log.Length<2*1024*1024)log.AppendLine(line);
     if(output!=null&&!sample&&line.StartsWith("  app0/  ")&&line.Contains(" / ")&&line.Length<140&&progress!=null)
      progress("Estrazione    "+line.Substring(9).Trim());
    };
    proc.ErrorDataReceived+=(sender,e)=>{if(e.Data!=null&&errors.Length<4096)errors.AppendLine(e.Data);};
    cancel.ThrowIfCancellationRequested();
    Check(proc.Start(),"Impossibile avviare il lettore PKG.");
    try{
     proc.BeginOutputReadLine();proc.BeginErrorReadLine();
     while(!proc.WaitForExit(150))cancel.ThrowIfCancellationRequested();
     proc.WaitForExit();cancel.ThrowIfCancellationRequested();
     if(proc.ExitCode!=0){
      string detail=errors.ToString();
      if(detail.IndexOf("Kraken",StringComparison.OrdinalIgnoreCase)>=0)
       throw new CompressedBlockException("Dati compressi del PKG illeggibili. Verifica la copia di origine.");
      if(detail.IndexOf("encrypted",StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("Dati protetti non supportati. Usa un pacchetto già in chiaro.");
      var reason=detail.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).LastOrDefault()??"";
      throw new IOException("Estrazione PKG interrotta ("+proc.ExitCode+"). "+reason.Substring(0,Math.Min(185,reason.Length)));
     }
    }finally{
     if(!proc.HasExited){try{proc.Kill();}catch(InvalidOperationException){}proc.WaitForExit();}
    }
   }
   return log.ToString();
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool CreateDirectory(string path,IntPtr security);
  static void ClearOwned(string root,string current){
   Check(current==root||current.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase),"Pulizia temporanea sospesa.");
   Check((File.GetAttributes(current)&FileAttributes.ReparsePoint)==0,"Cartella temporanea non ordinaria.");
   foreach(string item in Directory.GetFileSystemEntries(current)){
    var attrs=File.GetAttributes(item);
    Check((attrs&FileAttributes.ReparsePoint)==0,"Elemento temporaneo non ordinario.");
    if((attrs&FileAttributes.Directory)!=0)ClearOwned(root,item);else File.Delete(item);
   }
   Directory.Delete(current,false);
  }
  void WithStage(string parent,Action<string> action){
   parent=Path.GetFullPath(parent);PlainPath(parent);
   string name=".pucklabs-"+Guid.NewGuid().ToString("N");
   string stage=Path.Combine(parent,name);
   Check(stage.Length<=160&&CreateDirectory(stage,IntPtr.Zero),"Non riesco a creare la cartella temporanea. Scegli un percorso breve e scrivibile.");
   try{action(stage);}
   finally{
    try{PlainPath(stage);ClearOwned(stage,stage);}
    catch(Exception e){throw new IOException((Installed==null?"Importazione sospesa.":"Installazione completata.")+" Controlla la cartella temporanea "+stage+". "+e.Message);}
   }
  }
  static void Notify(Action<string> update,string label){if(update!=null)update(label);}
  static void CheckVersion(string app){
   string meta=Path.Combine(app,@"sce_sys\param.json");
   Check(File.Exists(meta)&&new FileInfo(meta).Length<1048576,"Metadati del PKG non disponibili.");
   var v=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(meta));
   Check(v!=null&&v.ContainsKey("titleId")&&v.ContainsKey("contentVersion")&&
    (string)v["titleId"]=="PPSA34063"&&(string)v["contentVersion"]=="01.003.001",
    "Versione non compatibile. Serve PPSA34063 01.003.001.");
  }
  static void CheckModule(string file){
   var header=new byte[6];
   using(var f=File.OpenRead(file)){
    Check(f.Read(header,0,6)==6&&header.SequenceEqual(new byte[]{127,69,76,70,2,1}),"Modulo non riconosciuto. "+Path.GetFileName(file));
   }
  }
  string Validate(string stage,bool sample,CancellationToken cancel,bool omitCas=false){
   var app=Path.Combine(stage,"app0");
   PlainPath(app);CheckVersion(app);
   foreach(string path in Boot){
    cancel.ThrowIfCancellationRequested();
    string src=Path.Combine(stage,"source",path),dst=Path.Combine(app,path);
    PlainPath(src);CheckModule(src);
    if(sample)continue;
    var dir=Path.GetDirectoryName(dst);
    Directory.CreateDirectory(dir);PlainPath(dir);
    if(File.Exists(dst)){
     PlainPath(dst);
     Check(path=="Engine.Render.Core2.PlatformPs5.prx","Modulo duplicato imprevisto.");
     File.Replace(src,dst,null);
    }else File.Move(src,dst);
    CheckModule(dst);
   }
   foreach(string name in sample?(IEnumerable<string>)ProbePaths:files.Keys){
    if(Boot.Contains(name,StringComparer.OrdinalIgnoreCase)||omitCas&&String.Equals(name,Sample,StringComparison.OrdinalIgnoreCase))continue;
    cancel.ThrowIfCancellationRequested();
    string file=Path.Combine(app,name);
    Check(File.Exists(file)&&new FileInfo(file).Length==files[name],"File assente o incompleto. "+name);
   }
   if(!sample)Check(Core.ValidGame(app),"Installazione incompleta. Nessun cambio di profilo.");
   return app;
  }
  public void Inspect(string scratch,Action<string> progress,CancellationToken cancel){
   probed=false;Recovery22=null;cancel.ThrowIfCancellationRequested();
   using(Open(true)){
    string exe=PkgTool.Ensure(tools,online,progress,cancel);
    using(File.OpenRead(exe)){
     Notify(progress,"Lettura dell’indice del pacchetto…");
     Parse(Run(exe,null,false,null,cancel));
     cancel.ThrowIfCancellationRequested();
     if(scratch.Length>110&&tools.Length<=110&&Free(tools)>=2*GiB)scratch=tools;
     Check(Free(scratch)>=2*GiB,"Servono 2 GiB liberi sull’unità temporanea per controllare il PKG.");
     Notify(progress,"Verifica dei file di avvio e del CAS 22…");
     try{
      WithStage(scratch,dir=>{
       Run(exe,dir,true,null,cancel);
       Validate(dir,true,cancel);
      });
     }catch(CompressedBlockException){
      // A failure in a boot file must not be mistaken for damage to the CAS.
      if(files[Sample]!=Cas22Repair.Length)throw;
      Notify(progress,"Controllo dei file di avvio senza CAS 22…");
      WithStage(scratch,dir=>{
       Run(exe,dir,true,null,cancel,true);
       Validate(dir,true,cancel,true);
      });
      Recovery22=Cas22Repair.Find(installations,Path.Combine(Core.User,"Recuperi","CAS22"),progress,cancel);
      if(!Recovery22.Ready)throw new IOException(Recovery22.Summary+"\nIl PKG resta invariato. Serve una copia migliore del CAS 22.");
     }
     cancel.ThrowIfCancellationRequested();probed=true;
    }
   }
  }
  public string Install(string parent,Action<string> progress,CancellationToken cancel){
   Check(probed&&Installed==null,"Controlla il PKG prima dell’estrazione.");
   cancel.ThrowIfCancellationRequested();
   string problem=Problem(parent);Check(problem=="",problem);
   using(Open(false)){
    var exe=PkgTool.Ensure(tools,online,progress,cancel);
    using(File.OpenRead(exe)){
     var before=new Dictionary<string,long>(files,StringComparer.OrdinalIgnoreCase);
     Parse(Run(exe,null,false,null,cancel));
     Check(files.Count==before.Count&&before.All(p=>files.ContainsKey(p.Key)&&files[p.Key]==p.Value),"Indice del PKG cambiato.");
     WithStage(parent,dir=>{
      Notify(progress,"Estrazione dei dati e dei moduli…");
      Run(exe,dir,false,progress,cancel,Recovery22!=null);
      if(Recovery22!=null){
       Notify(progress,"Inserimento e verifica del CAS 22 locale…");
       Recovery22.Supply(Path.Combine(dir,"app0"),cancel);
      }
      Notify(progress,"Controllo dei file estratti…");
      string app=Validate(dir,false,cancel);
      var scan=ArchiveReport.Scan(app,(n,total)=>{cancel.ThrowIfCancellationRequested();Notify(progress,"Verifica CAS    "+n+" / "+total);});
      Check(scan.Complete&&scan.Checked==837&&scan.Mismatches==0,"Verifica finale non superata. "+scan.Summary);
      Check(scan.Empty==0&&scan.Partial==0,"Intervalli vuoti o con lunghe sequenze di zeri. "+scan.Summary);
      cancel.ThrowIfCancellationRequested();
      string final=Target(parent);
      Check(!File.Exists(final)&&!Directory.Exists(final),"La destinazione è già occupata.");
      PlainPath(parent);PlainPath(app);
      Directory.Move(app,final);
      Installed=final;Report=scan;
     });
    }
   }
   return Installed;
  }
 }
}
