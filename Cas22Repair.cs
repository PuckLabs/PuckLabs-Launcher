using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Rink {
 // The three spans outside the two known damaged ranges are identical on the
 // reference installations. This is a layout check, not a full-file checksum.
 public sealed class Cas22Repair {
  public const string Relative="Patch/Ps5/superbundlelayout/nhl_installpackage_05/cas_22.cas";
  public const long Length=268316672;
  const string Outside="33cca9379e025beddec22c06ed695345fd5151700a1326406c535b4f8044cd99";
  static readonly long[] Bounds={0,11272192,23592960,209715200,231735296,Length};
  sealed class Entry {
   public long At; public int Size,Missing; public string Digest;
   public byte[] Data; public string Source;
   public long End {get{return At+Size;}}
  }
  readonly List<Entry> rows=new List<Entry>();
  readonly Dictionary<long,Entry> byOffset=new Dictionary<long,Entry>();
  string basis,baseHash;
  int bestBaseMatches=-1;
  public int Examined{get;private set;}
  public int Original{get;private set;}
  public int Known{get{return rows.Count(e=>e.Data!=null);}}
  public int Rebuilt{get{return rows.Count(e=>e.Source=="rebuilt");}}
  public int VerifiedBytes{get{return rows.Where(e=>e.Data!=null).Sum(e=>e.Missing);}}
  public int UnknownBytes{get{return 34340864-rows.Where(e=>e.Digest!="-").Sum(e=>e.Missing);}}
  public bool HasBase{get{return basis!=null;}}
  public bool Ready{get{return Known==65&&HasBase;}}
  public string ReportPath{get;private set;}
  public string Summary{get{
   return "CAS 22    ·    "+Known+" / 65 "+(Known==65?"risorse verificate":"risorse verificate    ·    "+(65-Known)+" da recuperare")+
    "    ·    14 senza impronta"+(!HasBase?"\nServe una base valida per i dati senza impronta.":"");
  }}
  static void Require(bool good,string message){if(!good)throw new InvalidDataException(message);}
  static string Hex(byte[] a){return BitConverter.ToString(a).Replace("-","").ToLowerInvariant();}
  static string Id(byte[] b){using(var h=SHA1.Create())return Hex(h.ComputeHash(b));}
  public Cas22Repair(){
   long previous=0;
   foreach(string raw in Core.Resource("cas-map.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
    var a=raw.Split('\t');if(a[0]!=Relative)continue;
    var e=new Entry{At=long.Parse(a[1]),Size=int.Parse(a[2]),Missing=int.Parse(a[3]),Digest=a[4]};
    int overlap=0;
    for(int i=1;i<=3;i+=2)overlap+=checked((int)Math.Max(0,Math.Min(e.End,Bounds[i+1])-Math.Max(e.At,Bounds[i])));
    Require(e.At>=previous&&e.End<=Length&&e.Size>0&&e.Size<8*1024*1024&&overlap==e.Missing&&e.Missing>0&&
      (e.Digest=="-"||Regex.IsMatch(e.Digest,"^[0-9a-f]{40}$")),"Indice CAS 22 non valido.");
    previous=e.End;rows.Add(e);byOffset.Add(e.At,e);
   }
   Require(rows.Count==79&&rows.Count(e=>e.Digest!="-")==65&&UnknownBytes==8151359,"Mappa CAS 22 incompleta.");
  }
  static byte[] Read(FileStream f,long at,int n){
   var bytes=new byte[n];f.Position=at;
   int pos=0;while(pos<n){int got=f.Read(bytes,pos,n-pos);if(got<=0)throw new EndOfStreamException();pos+=got;}
   return bytes;
  }
  // Reject empty pages in the areas that have no catalog fingerprint. Never
  // synthesize these bytes or take gaps from two unrelated files.
  bool NoBlankGaps(FileStream f,CancellationToken cancel){
   for(int i=1;i<=3;i+=2){
    long cursor=Bounds[i];
    foreach(var e in rows.Where(x=>x.Digest!="-"&&x.At<Bounds[i+1]&&x.End>Bounds[i])){
     if(e.At>cursor&&!NonBlank(f,cursor,e.At,cancel))return false;
     cursor=Math.Max(cursor,e.End);
    }
    if(cursor<Bounds[i+1]&&!NonBlank(f,cursor,Bounds[i+1],cancel))return false;
   }
   return true;
  }
  static bool NonBlank(FileStream f,long start,long end,CancellationToken cancel){
   int zeros=0;
   for(long pos=start;pos<end;){
    cancel.ThrowIfCancellationRequested();
    var b=Read(f,pos,(int)Math.Min(end-pos,262144));
    foreach(var v in b){zeros=v==0?zeros+1:0;if(zeros>=4096)return false;}
    pos+=b.Length;
   }
   return end-start<32||zeros!=end-start;
  }
  static string Fingerprint(FileStream f,CancellationToken cancel,out string full){
   using(var stable=SHA256.Create())using(var all=SHA256.Create()){
    f.Position=0;var buf=new byte[1048576];
    for(int i=0;i<5;i++){
     while(f.Position<Bounds[i+1]){
      cancel.ThrowIfCancellationRequested();
      int n=f.Read(buf,0,(int)Math.Min(Bounds[i+1]-f.Position,buf.Length));if(n==0)throw new EndOfStreamException();
      if((i%2)==0)stable.TransformBlock(buf,0,n,buf,0);
      all.TransformBlock(buf,0,n,buf,0);
     }
    }
    all.TransformFinalBlock(buf,0,0);stable.TransformFinalBlock(buf,0,0);
    full=Hex(all.Hash);return Hex(stable.Hash);
   }
  }
  static bool Allowed(string path){
   return !String.IsNullOrEmpty(path)&&Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")&&path.IndexOf(':',2)<0&&
    new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Network;
  }
  void FromArchive(string game,CancellationToken cancel){
   string path=Path.Combine(game,Relative);
   if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
   using(var f=File.OpenRead(path)){
    // A donor can provide complete, independently verified resources even when
    // its layout or unindexed spans make it unsuitable as the copy source.
    long length=f.Length;
    string digest=null;
    bool usable=length==Length&&NoBlankGaps(f,cancel)&&Fingerprint(f,cancel,out digest)==Outside;
    int valid=0;
    foreach(var e in rows){
     cancel.ThrowIfCancellationRequested();
     if(e.Digest=="-"||e.End>length)continue;
     var b=Read(f,e.At,e.Size);
     if(Id(b)!=e.Digest)continue;
     valid++;
     if(e.Data==null||(usable&&e.Source=="donor-only")){
      e.Source=usable?"installed":"donor-only";e.Data=b;
     }
    }
    if(Examined++==0)Original=valid;
    if(usable&&valid>bestBaseMatches){bestBaseMatches=valid;basis=path;baseHash=digest;}
   }
  }
  void Derive(string game,CancellationToken cancel){
   var local=TextureRecovery.Items(game).Concat(EbxRecovery.Items(game)).Concat(CrowdRecovery.Items(game)).Concat(MeshRecovery.Items(game)).Concat(ExtraCrowd.Items(game));
   foreach(var tuple in local){
    cancel.ThrowIfCancellationRequested();
    if(tuple.Item1!=Relative)continue;
    Entry e;
    if(!byOffset.TryGetValue(tuple.Item2,out e)||e.Data!=null||tuple.Item3.Length!=e.Size||e.Digest=="-")continue;
    if(Id(tuple.Item3)==e.Digest){e.Source="rebuilt";e.Data=tuple.Item3;}
   }
  }
  static string Folder(string path){
   Require(Allowed(path),"Scegli una cartella locale per i recuperi.");
   string full=Path.GetFullPath(path);
   string dir=Path.GetPathRoot(full);
   foreach(string part in full.Substring(dir.Length).Split('\\')){
    if(part=="")continue;
    dir=Path.Combine(dir,part);
    if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
    Require((File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0,"Collegamento non ammesso nella cache CAS.");
   }
   return full;
  }
  internal static byte[] Cached(int size,string digest){
   string dir=Path.Combine(Core.User,"Recuperi","CAS22");
   if(!Directory.Exists(dir))return null;
   try{
    string path=Path.Combine(Folder(dir),digest+".part");
    var f=new FileInfo(path);
    if(!f.Exists||f.Length!=size||(f.Attributes&FileAttributes.ReparsePoint)!=0)return null;
    using(var input=File.OpenRead(path)){
     if(input.Length!=size)return null;
     byte[] bytes=Read(input,0,size);
     return Id(bytes)==digest?bytes:null;
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
   return null;
  }
  void Cache(string root,CancellationToken cancel){
   string dir=Folder(root);
   foreach(var e in rows.Where(x=>x.Digest!="-")){
    cancel.ThrowIfCancellationRequested();
    string path=Path.Combine(dir,e.Digest+".part");
    bool replace=false;
    if(File.Exists(path)){
     var f=new FileInfo(path);
     if((f.Attributes&FileAttributes.ReparsePoint)!=0)continue;
     if(f.Length==e.Size){
      using(var input=File.OpenRead(path)){
       byte[] b=Read(input,0,e.Size);
       if(Id(b)==e.Digest){
        if(e.Data==null){e.Data=b;e.Source="cache";}
        continue;
       }
      }
     }
     replace=true;
    }
    if(e.Data!=null){
     // Never open an existing cache entry for writing. Publish only verified
     // data from an independent, complete file, even after an interrupted run.
     string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{
      using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))output.Write(e.Data,0,e.Size);
      Require(Id(File.ReadAllBytes(temp))==e.Digest,"Risorsa CAS 22 non confermata.");
      if(replace)File.Replace(temp,path,null);else File.Move(temp,path);
     }finally{if(File.Exists(temp))File.Delete(temp);}
    }
   }
   var report=new StringBuilder("offset\tbytes\taffected_bytes\tstatus\ttype\titem\tdimensions\tsha1\n");
   var info=Core.Resource("cas22.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
    .Select(x=>x.Split('\t')).ToDictionary(x=>long.Parse(x[0]));
   foreach(var e in rows){
    var meta=info[e.At];
    report.AppendLine(String.Join("\t",e.At,e.Size,e.Missing,e.Source??(e.Digest=="-"?"unindexed":"missing"),meta[1],meta[2],meta[3],e.Digest));
   }
   var filename=Path.Combine(dir,"CAS22-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".tsv");
   using(var text=new StreamWriter(new FileStream(filename,FileMode.CreateNew,FileAccess.Write,FileShare.None),Encoding.UTF8))text.Write(report.ToString());
   ReportPath=filename;
  }
  public static Cas22Repair Find(IEnumerable<string> roots,string cache,Action<string> progress,CancellationToken cancel){
   var result=new Cas22Repair();
   var games=new List<string>();
   foreach(string root in roots.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
    cancel.ThrowIfCancellationRequested();
    try{
     if(!Allowed(root)||!Core.ValidGame(root))continue;
     if(progress!=null)progress("Confronto del CAS 22 con le installazioni locali…");
     games.Add(root);result.FromArchive(root,cancel);
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   foreach(var g in games){
    if(result.Known==65)break;
    cancel.ThrowIfCancellationRequested();
    if(progress!=null)progress("Ricostruzione delle risorse dal gioco installato…");
    result.Derive(g,cancel);
   }
   cancel.ThrowIfCancellationRequested();
   if(cache!=null)result.Cache(cache,cancel);
   return result;
  }
  // Materialize only to a new file, inside the importer's own isolated stage.
  internal void Supply(string app,CancellationToken cancel){
   Require(Ready,"CAS 22 incompleto. Importazione sospesa.");
   string target=Path.Combine(app,Relative);
   Folder(Path.GetDirectoryName(target));
   using(var input=File.OpenRead(basis)){
    string digest;
    Require(input.Length==Length&&Fingerprint(input,cancel,out digest)==Outside&&digest==baseHash,"Il CAS 22 locale è cambiato.");
    input.Position=0;
    using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
     var buf=new byte[1048576];
     for(int n;(n=input.Read(buf,0,buf.Length))>0;){
      cancel.ThrowIfCancellationRequested();output.Write(buf,0,n);
     }
     foreach(var e in rows.Where(x=>x.Data!=null)){
      foreach(int i in new[]{1,3}){
       long a=Math.Max(e.At,Bounds[i]),z=Math.Min(e.End,Bounds[i+1]);
       if(z<=a)continue;
       output.Position=a;output.Write(e.Data,(int)(a-e.At),(int)(z-a));
      }
     }
     output.Flush(true);
     Require(output.Length==Length&&Fingerprint(output,cancel,out digest)==Outside&&NoBlankGaps(output,cancel),"Controllo del CAS 22 fallito.");
     foreach(var e in rows.Where(x=>x.Data!=null)){
      cancel.ThrowIfCancellationRequested();
      Require(Id(Read(output,e.At,e.Size))==e.Digest,"Risorsa CAS 22 non confermata.");
     }
    }
   }
  }
 }
}
