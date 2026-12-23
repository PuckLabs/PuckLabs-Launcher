using System;
using System.IO;
using System.Linq;
using System.Text;
using Rink;

class Audit {
 static int Main(string[] args){
  try{
   Console.OutputEncoding=new UTF8Encoding(false);
   if(args.Length==2&&args[0]=="preflight"){
    var check=Preflight.Run(Path.GetFullPath(args[1]));
    Console.WriteLine(check.Summary);
    foreach(var item in check.Problems.Skip(4))Console.WriteLine(item);
    return !check.Ready?1:check.ArenaCandidate?2:0;
   }
   if(args.Length>=2&&args[0]=="cas22"){
    var result=Cas22Repair.Find(args.Skip(1).Select(Path.GetFullPath),Path.Combine(Core.User,"Recuperi","CAS22"),Console.WriteLine,System.Threading.CancellationToken.None);
    Console.WriteLine(result.Summary);
    Console.WriteLine("{0} installazioni, {1} risorse ricostruite, {2} byte confermati.",result.Examined,result.Rebuilt,result.VerifiedBytes);
    Console.WriteLine(result.ReportPath);return result.Ready?0:2;
   }
   if((args.Length>=2&&args[0]=="pkg-check")||(args.Length>=3&&args[0]=="pkg-install")){
    if(Core.Busy())throw new IOException("Chiudi il motore prima di importare un pacchetto.");
    using(var cancel=new System.Threading.CancellationTokenSource()){
     ConsoleCancelEventHandler handler=(sender,e)=>{e.Cancel=true;cancel.Cancel();};
     Console.CancelKeyPress+=handler;
     try{
      var job=new PkgImport(Path.GetFullPath(args[1]),Path.Combine(Core.User,"Strumenti"),true,args.Skip(args[0]=="pkg-check"?2:3).Select(Path.GetFullPath).ToArray());
      try{job.Inspect(Path.GetTempPath(),Console.WriteLine,cancel.Token);}
      finally{if(job.Recovery22!=null)Console.WriteLine(job.Recovery22.ReportPath);}
      Console.WriteLine("Campione valido. {0} file. Spazio richiesto {1}.",job.Count,PkgImport.Size(job.Required));
      if(args[0]=="pkg-install")Console.WriteLine(job.Install(Path.GetFullPath(args[2]),Console.WriteLine,cancel.Token));
      return 0;
     }finally{Console.CancelKeyPress-=handler;}
    }
   }
   if(args.Length==2&&args[0]=="scan"){
    string game=Path.GetFullPath(args[1]);
    if(!Core.ValidGame(game))throw new IOException("Cartella non riconosciuta. Serve PPSA34063 01.003.001.");
    var report=ArchiveReport.Scan(game,null);
    Console.WriteLine(report.Summary);
    Console.WriteLine(report.Balance);
    Console.WriteLine("Intervalli {0}/{1} | byte esaminati {2} | confermati {3} | margine {4}",report.Scanned,report.Total,report.Examined,report.Recovered,report.BoundaryBytes);
    foreach(var item in report.Details.OrderByDescending(x=>x.Pending)){
     Console.WriteLine("{0}\t{1}\t{2}/{3}\t{4}",item.Path,item.Available?item.Pending.ToString():"?",item.Matches,item.Checked,item.Zeros);
    }
    return !report.Complete?1:report.Pending>0?2:0;
   }
   if((args.Length==3||args.Length==4)&&args[0]=="recover"){
    if(Core.Busy())throw new IOException("Chiudi l'emulatore prima di recuperare le risorse.");
    string result=Recovery.Build(Path.GetFullPath(args[1]),args.Length==4?Path.GetFullPath(args[3]):null,Path.GetFullPath(args[2]),Console.WriteLine);
    Console.WriteLine(result);return 0;
   }
   Console.WriteLine("PuckLabs Audit "+ReleaseFeed.Current+"\n  preflight <gioco>\n  cas22 <gioco> [seconda-copia]\n  pkg-check <file.pkg> [gioco]\n  pkg-install <file.pkg> <cartella> [gioco]\n  scan <gioco>\n  recover <gioco> <nuova-cartella> [seconda-copia]");return args.Length==0?0:1;
  }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
 }
}
