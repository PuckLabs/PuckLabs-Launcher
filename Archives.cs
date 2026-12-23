using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
namespace Rink {
public sealed class ArchiveReport {
 public sealed class FileStatus {
  public string Path;public long Examined,Verified,Pending,Zeros;public int Matches,Checked;public bool Available;
 }
 public readonly List<FileStatus> Details=new List<FileStatus>();
 public int Files,BlankFiles,Unavailable,Scanned,Empty,Partial,Total;
 public long Zeros,Examined,Recovered;
 public int Matches, Mismatches, Checked, Unknown;
 public long MismatchBytes, UnknownBytes, UnmappedBytes;
 public readonly Dictionary<string,long> Confirmed=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
 const int Expected=837;
 long Accounted;
 public long HeaderBytes,UnindexedBytes,TailBytes,UnconfirmedZero,BoundaryBytes;
 public bool Complete {get{return Unavailable==0&&Scanned==Total&&Checked==Expected;}}
 public long Pending {get{return Examined-Recovered-BoundaryBytes;}}
 public string Balance {get{
   if(!Complete)return "Controllo incompleto. Residuo non calcolabile.";
   return Pending+" byte da verificare, di cui "+UnconfirmedZero+" a zero e "+(Pending-UnconfirmedZero)+" diversi da zero. "+(BoundaryBytes==1?"Un byte valido al margine.":"Nessun byte escluso al margine.");
 }}
 // The first zero of the healthy package block 11709 belongs to CAS 08. Count it
 // only when all 4096 bytes of the reference window match on the selected copy.
 const string EdgeFile="Patch/Ps5/superbundlelayout/nhl_installpackage_00/cas_08.cas";
 const long Edge=190982733;
 internal static bool VerifiedEdge(FileStream file){
  if(file.Length<Edge+4096)return false;
  file.Position=Edge;
  byte[] v=new byte[4096];int offset=0;
  while(offset<v.Length){int n=file.Read(v,offset,v.Length-offset);if(n<=0)return false;offset+=n;}
  using(var sha=SHA256.Create()){
   return v[0]==0&&BitConverter.ToString(sha.ComputeHash(v)).Replace("-","").ToLowerInvariant()=="3cb637e65aa9c902c4050bd1a825ac432e6e275e8e6cdd66f5fd1ff83fd47d46";
  }
 }
 // Check that every byte in the original ranges has exactly one classification.
 void CompleteMap(string[][] ranges,string[][] map){
  var extra=Core.Resource("cas-extra.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(v=>v.Split('\t')).ToArray();
  if(extra.Length!=2044||extra.Any(x=>x.Length!=4))throw new InvalidDataException("Mappa CAS supplementare incompleta.");
  var byFile=map.ToLookup(x=>x[0]);var added=extra.ToLookup(x=>x[0]);
  int used=0;
  foreach(var g in ranges.GroupBy(x=>x[0])){
   long previous=-1;
   var pieces=byFile[g.Key].Select(x=>Tuple.Create(Int64.Parse(x[1]),checked(Int64.Parse(x[1])+Int64.Parse(x[2])),"M"))
     .Concat(added[g.Key].Select(x=>Tuple.Create(Int64.Parse(x[1]),Int64.Parse(x[2]),x[3]))).OrderBy(x=>x.Item1).ToList();
   foreach(var area in g.OrderBy(r=>Int64.Parse(r[1]))){
    long lo=Int64.Parse(area[1]),hi=Int64.Parse(area[2]),cursor=lo;
    if(lo<0||lo<previous||hi<=lo)throw new InvalidDataException("Intervalli CAS errati.");
    foreach(var item in pieces){
     long a=Math.Max(lo,item.Item1),b=Math.Min(hi,item.Item2);
     if(a>=b)continue;
     if(a!=cursor)throw new InvalidDataException("Sovrapposizione o lacuna nella mappa CAS.");
     cursor=b;
     if(item.Item3=="M")continue;
     if(a!=item.Item1||b!=item.Item2)throw new InvalidDataException("Limite errato nella mappa CAS.");
     if(item.Item3=="H")HeaderBytes+=b-a;
     else if(item.Item3=="R")UnindexedBytes+=b-a;
     else if(item.Item3=="T")TailBytes+=b-a;
     else throw new InvalidDataException("Categoria CAS sconosciuta.");
     used++;
    }
    if(cursor!=hi)throw new InvalidDataException("Copertura CAS insufficiente.");
    previous=hi;
   }
  }
  if(used!=extra.Length||HeaderBytes+UnindexedBytes+TailBytes!=UnmappedBytes)throw new InvalidDataException("Riepilogo CAS incoerente.");
 }
 public readonly List<string> Lines=new List<string>();
 public bool Warning {get{return Unavailable>0||BlankFiles>0||Mismatches>0||Checked!=Expected;}}
 public string Summary {get{
  return Matches+"/"+Expected+" impronte valide · "+(Complete?Pending.ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("it-IT"))+" byte da verificare":Unavailable+" CAS illeggibili o parziali")+" · "+BlankFiles+"/"+Files+" CAS con zeri";
 }}
 public string Detail { get {
  return "PPSA34063  /  01.003.001  /  Controllo mirato dei CAS\r\n"+Summary+
   "\r\n"+Scanned+"/"+Total+" intervalli letti, "+Examined+" byte. "+Empty+" intervalli vuoti, "+Partial+" con almeno 512 KiB consecutivi di zeri.\r\n"+
   Checked+"/"+Expected+" confronti completati, "+Mismatches+" difformi ("+MismatchBytes+" byte nelle zone sospette), "+(Expected-Checked)+" non eseguiti.\r\n"+
   Recovered+" byte confermati dalle impronte. "+Balance+"\r\n"+
   Unknown+" blocchi senza impronta ("+UnknownBytes+" byte lordi nelle zone sospette). I controlli sul margine del CAS 08 riguardano questo gruppo.\r\n"+
   "Mappa supplementare della versione di riferimento. Intestazioni "+HeaderBytes+" byte, risorse prive di impronta "+UnindexedBytes+" byte, code "+TailBytes+" byte.\r\n"+
   "Il confronto del margine usa 4096 byte del blocco sano 11709. Solo il primo byte ricade nelle aree esaminate.\r\n"+
   "SHA-1 confrontato sull'intera risorsa. I byte confermati contano solo la porzione delle zone sospette. "+
   "Una differenza non localizza il danno. Gli zeri sono indizi. Il controllo non certifica l'intero gioco e non modifica i file.\r\n"+
   "Archivio\tInizio\tFine esclusa\tEsito\tZeri consecutivi massimi\tByte in zona sospetta\tSHA-1 atteso\tSHA-1 letto\tByte da confermare\tZeri da confermare\r\n"+String.Join("\r\n",Lines);
 }}
 // Hash each complete resource. Only its intersection with the suspect ranges counts.
 bool ConfirmChunk(FileStream file,string[] row,byte[] buffer){
  long start=Int64.Parse(row[1]),size=Int64.Parse(row[2]),missing=Int64.Parse(row[3]);
  string expected=row[4],prefix=row[0]+"\t"+start+"\t"+(start+size)+"\t";
  if(start+size>file.Length){Lines.Add(prefix+"Dimensione insufficiente\t-\t"+missing+"\t"+expected+"\t-");return false;}
  if(expected=="-"){Lines.Add(prefix+"Impronta assente\t-\t"+missing+"\t-\t-");return true;}
  string actual;
  using(var sha=SHA1.Create()){
   file.Position=start;
   long remaining=size;
   while(remaining>0){
    int n=file.Read(buffer,0,(int)Math.Min(remaining,buffer.Length));
    if(n<=0)throw new EndOfStreamException();
    sha.TransformBlock(buffer,0,n,buffer,0);
    remaining-=n;
   }
   sha.TransformFinalBlock(buffer,0,0);
   actual=BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
  }
  Checked++;
  bool match=String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase);
  if(match){Confirmed.Add(row[0]+"|"+row[1],missing);Matches++;Recovered+=missing;}
  else{Mismatches++;MismatchBytes+=missing;}
  Lines.Add(prefix+(match?"SHA-1 corrispondente":"SHA-1 diverso")+"\t-\t"+missing+"\t"+expected+"\t"+actual);
  return true;
 }
 // A complete read of the known problem areas, never an assertion of whole-game integrity.
 public static ArchiveReport Scan(string root,Action<int,int> progress){
  if(!Core.ValidGame(root))throw new IOException("Scegli una copia di NHL 27 versione 01.003.001.");
  var ranges=Core.Resource("ranges.txt").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(v=>v.Split('|')).ToArray();
  var groups=ranges.GroupBy(r=>r[0],StringComparer.OrdinalIgnoreCase).ToArray();
  var result=new ArchiveReport{Total=ranges.Length,Files=groups.Length};
  var map=Core.Resource("cas-map.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(v=>v.Split('\t')).ToArray();
  if(map.Length!=1038||map.Any(x=>x.Length!=5)||map.Count(x=>x[4]!="-")!=Expected)throw new InvalidDataException("Mappa delle risorse CAS incompleta.");
  var resources=map.ToLookup(x=>x[0],StringComparer.OrdinalIgnoreCase);
  result.UnmappedBytes=ranges.Sum(x=>Int64.Parse(x[2])-Int64.Parse(x[1]));
  foreach(var g in groups){
   long last=0;
   foreach(var row in resources[g.Key]){
    long start=Int64.Parse(row[1]),size=Int64.Parse(row[2]),missing=Int64.Parse(row[3]);
    long end=checked(start+size);
    if(start<last||size<=0||missing<=0||missing>size||
       missing!=g.Sum(x=>Math.Max(0L,Math.Min(end,Int64.Parse(x[2]))-Math.Max(start,Int64.Parse(x[1]))))||
       (row[4]!="-"&&(row[4].Length!=40||!row[4].All(Uri.IsHexDigit))))throw new InvalidDataException("Voce CAS incoerente in "+g.Key);
    if(row[4]=="-"){result.Unknown++;result.UnknownBytes+=missing;}
    result.UnmappedBytes-=missing;
    last=end;
   }
  }
  if(groups.Sum(g=>resources[g.Key].Count())!=map.Length||result.UnmappedBytes<0)throw new InvalidDataException("Mappa CAS incompatibile con gli intervalli.");
  result.CompleteMap(ranges,map);
  var buffer=new byte[262144];int current=0;
  foreach(var group in groups){
   long startBytes=result.Examined,startAccounted=result.Accounted,startZero=result.UnconfirmedZero;
   int startMatches=result.Matches,startChecked=result.Checked;
   bool blank=false,bad=false;
   string path=Path.Combine(root,group.Key.Replace('/',Path.DirectorySeparatorChar));
   try{
    using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.RandomAccess)){
     foreach(var row in resources[group.Key])if(!result.ConfirmChunk(file,row,buffer))bad=true;
     var verified=resources[group.Key].Where(r=>result.Confirmed.ContainsKey(r[0]+"|"+r[1])).Select(r=>Tuple.Create(Int64.Parse(r[1]),Int64.Parse(r[1])+Int64.Parse(r[2]))).ToList();
     if(group.Key==EdgeFile&&group.Any(x=>Int64.Parse(x[1])<=Edge&&Int64.Parse(x[2])>Edge)&&!verified.Any(x=>x.Item1<=Edge&&x.Item2>Edge)&&VerifiedEdge(file)){
      verified.Add(Tuple.Create(Edge,Edge+1));result.BoundaryBytes=1;
     }
     foreach(var row in group){
      long lo=Int64.Parse(row[1]),hi=Int64.Parse(row[2]),span=hi-lo;
      if(lo<0||span<=0||hi>file.Length){bad=true;result.Lines.Add(group.Key+"\t"+lo+"\t"+hi+"\tDimensione insufficiente\t-");continue;}
      file.Position=lo;
      var hits=verified.Where(x=>x.Item1<hi&&x.Item2>lo).OrderBy(x=>x.Item1).ToArray();
      long run=0,longest=0,zeros=0,seen=0,pos=lo;int k=0;
      while(pos<hi){
       while(k<hits.Length&&hits[k].Item2<=pos)k++;
       bool matched=k<hits.Length&&hits[k].Item1<=pos;
       long end=k>=hits.Length?hi:Math.Min(hi,matched?hits[k].Item2:hits[k].Item1);
       int got=file.Read(buffer,0,(int)Math.Min(end-pos,buffer.Length));if(got<=0)throw new EndOfStreamException();
       int zero=0;
       for(int i=0;i<got;i++){
        if(buffer[i]==0){run++;zero++;}else{if(run>longest)longest=run;run=0;}
       }
       if(matched)seen+=got;else zeros+=zero;
       pos+=got;
      }
      result.UnconfirmedZero+=zeros;result.Accounted+=seen;
      longest=Math.Max(longest,run);
      string state="Contiene dati, integrità da verificare";
      if(longest==span){result.Empty++;blank=true;result.Zeros+=span;state="Solo zeri";}
      else if(longest>=524288){result.Partial++;blank=true;state="Lunga zona a zero";}
      result.Examined+=span;result.Scanned++;
      result.Lines.Add(group.Key+"\t"+lo+"\t"+hi+"\t"+state+"\t"+longest+"\t"+span+"\t-\t-\t"+(span-seen)+"\t"+zeros);
     }
    }
   }catch(IOException ex){bad=true;result.Lines.Add(group.Key+"\t-\t-\tAssente o non leggibile ("+ex.GetType().Name+")\t-");}
    catch(UnauthorizedAccessException){bad=true;result.Lines.Add(group.Key+"\t-\t-\tAccesso negato\t-");}
    catch(CryptographicException){bad=true;result.Lines.Add(group.Key+"\t-\t-\tErrore durante il confronto SHA-1\t-");}
   if(bad)result.Unavailable++;if(blank)result.BlankFiles++;
   var item=new FileStatus{Path=group.Key,Examined=result.Examined-startBytes,Verified=result.Accounted-startAccounted,Zeros=result.UnconfirmedZero-startZero,
    Matches=result.Matches-startMatches,Checked=result.Checked-startChecked,Available=!bad};
   item.Pending=item.Examined-item.Verified;
   result.Details.Add(item);
   current++;if(progress!=null)progress(current,result.Files);
  }
  if(result.Complete&&(result.Accounted!=result.Recovered+result.BoundaryBytes||result.UnconfirmedZero>result.Pending||result.Examined!=result.Recovered+result.MismatchBytes+result.UnknownBytes+result.UnmappedBytes))throw new InvalidDataException("Ripartizione CAS non valida.");
  return result;
 }
}
}