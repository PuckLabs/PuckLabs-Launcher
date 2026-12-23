using System;
using System.IO;
using System.Linq;
using System.Text;
using Rink;

class Audit {
 static int Main(string[] args){
  try{
   Console.OutputEncoding=new UTF8Encoding(false);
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
   Console.WriteLine("PuckLabs Audit 1.0.0-rc.1\n  scan <gioco>\n  recover <gioco> <nuova-cartella> [seconda-copia]");return args.Length==0?0:1;
  }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
 }
}