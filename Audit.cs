using System;
using System.IO;
using System.Linq;
using System.Text;
using Rink;

class Audit {
 // Translate shared launcher messages without changing the saved UI language.
 static string English(string message){
  if(message=="Verifica delle risorse locali…")return "Checking local resources…";
  return UiLanguage.Translate(message,"EN");
 }
 static void Progress(string message){
  const string prefix="Estrazione    ";
  Console.WriteLine(message.StartsWith(prefix,StringComparison.Ordinal)?"Extracting    "+message.Substring(prefix.Length):English(message));
 }
 static string SessionText(SessionInfo info){
  return English(info.SessionSummary
   .Replace("Desktop all’avvio","Desktop at launch").Replace("   Immagine ","   Image ").Replace("   Finestra ","   Window ")
   .Replace("Attendi il ciclo","Wait for the next refresh").Replace("Appena pronti","Show as soon as ready")
   .Replace("Recuperi immediati registrati","Immediate recoveries recorded").Replace("   Azione ","   Gameplay "));
 }
 static int Main(string[] args){
  try{
   Console.OutputEncoding=new UTF8Encoding(false);
   if(args.Length==2&&args[0]=="scenes"){
    bool partial;
    var info=Core.ParseLog(Path.GetFullPath(args[1]),out partial);
    Console.WriteLine("Reading an existing log without starting the game.");
    Console.WriteLine(SessionText(info));
    Console.WriteLine("4K gameplay intervals {0}/{1} | Lowest 5 s scene average (FPS) {2} | Below 30 FPS {3}/{4}",
      info.UHDWindows,info.Turns,info.SceneMinWindows>0?info.SceneMinFps.ToString("0.00"):"n/a",info.SceneBelow30,info.SceneMinWindows);
    Console.WriteLine("Distinct slow transitions > 50 ms {0} | > 100 ms {1}",info.SlowChanges,info.LongChanges);
    if(info.SoloCopies.Count>0)Console.WriteLine("Single-threaded copies {0} | {1:F1} ms/GiB",info.SoloCopies.Count,info.SoloCopies.MsPerGiB);
    if(info.SharedCopies.Count>0)Console.WriteLine("Parallel copies {0} | {1:F1} ms/GiB",info.SharedCopies.Count,info.SharedCopies.MsPerGiB);
    Console.WriteLine("Frame intervals during transitions > 50 ms {0} | > 100 ms {1} | Longest frame interval {2}",info.ChangeOver50,info.ChangeOver100,info.ChangeOver50>0?info.ChangePeak.ToString("0.0")+" ms":"n/a");
    if(info.CutSummary!="")Console.WriteLine(info.CutSummary);
    foreach(var direction in new[]{info.ToScene,info.ToIce}){
     var mean=info.ExcessPerChange(direction);
     if(mean.HasValue)Console.WriteLine("{0} | Observed transitions {1} | Transitions >= 150 ms {2} | Mean excess above 100 ms per transition {3:F2} ms",
      direction==info.ToScene?"To scene":"To gameplay",direction.ObservedChanges,direction.ChangesAt150,mean.Value);
     if(direction.Over50==0)continue;
     Console.WriteLine("{0} | Distinct transitions > 100 ms {1} | Cumulative time above 100 ms {2:F1} ms",
      direction==info.ToScene?"To scene":"To gameplay",direction.LongChanges,direction.Excess100);
     if(direction.PeakReadRequests>0)Console.WriteLine("Peak interval | Memory requests {0} | Total time waiting for the draw thread across requests {1:F1} ms",
      direction.PeakReadRequests,direction.PeakReadHop);
    }
    if(info.CleanupNote!="")Console.WriteLine(English(info.CleanupNote));
    if(info.ReadbackNote!="")Console.WriteLine(English(info.ReadbackNote));
    if(info.PipelineSummary!="")Console.WriteLine(English(info.PipelineSummary));
    if(info.Stalls.Count>0)Console.WriteLine(English(info.StallSummary));
    if(info.FinishFault)Console.WriteLine("This access violation (0xC0000005) has occurred at the end of a game. The signature does not identify the game mode.");
    Console.WriteLine("Long waits when switching to 30 FPS {0} | 4K test threshold {1}",info.ToScene.WaitBursts,info.RepeatedSceneWaits?"met":"not met");
    if(partial||info.HasFault||info.ExitCode!="0x00000000"||info.Turns==0){
     Console.WriteLine("The log is incomplete, ends abnormally or contains no gameplay.");return 2;
    }
    return 0;
   }
   if(args.Length==2&&args[0]=="preflight"){
    var check=Preflight.Run(Path.GetFullPath(args[1]));
    Console.WriteLine(English(check.Summary));
    foreach(var item in check.Problems.Skip(4))Console.WriteLine(item);
    return !check.Ready?1:check.ArenaCandidate?2:0;
   }
   if(args.Length>=2&&args[0]=="cas22"){
    var result=Cas22Repair.Find(args.Skip(1).Select(Path.GetFullPath),Path.Combine(Core.User,"Recuperi","CAS22"),Progress,System.Threading.CancellationToken.None);
    Console.WriteLine(English(result.Summary));
    Console.WriteLine("Installations checked {0} | Resources rebuilt {1} | Bytes verified {2}",result.Examined,result.Rebuilt,result.VerifiedBytes);
    Console.WriteLine(result.ReportPath);return result.Ready?0:2;
   }
   if((args.Length>=2&&args[0]=="pkg-check")||(args.Length>=3&&args[0]=="pkg-install")){
    if(Core.Busy())throw new IOException("Close the emulator before importing a package.");
    using(var cancel=new System.Threading.CancellationTokenSource()){
     ConsoleCancelEventHandler handler=(sender,e)=>{e.Cancel=true;cancel.Cancel();};
     Console.CancelKeyPress+=handler;
     try{
      var job=new PkgImport(Path.GetFullPath(args[1]),Path.Combine(Core.User,"Strumenti"),true,args.Skip(args[0]=="pkg-check"?2:3).Select(Path.GetFullPath).ToArray());
      try{job.Inspect(Path.GetTempPath(),Progress,cancel.Token);}
      finally{if(job.Recovery22!=null)Console.WriteLine(job.Recovery22.ReportPath);}
      Console.WriteLine("Sample passed verification. Files {0} | Required space {1}",job.Count,PkgImport.Size(job.Required));
      if(args[0]=="pkg-install")Console.WriteLine(job.Install(Path.GetFullPath(args[2]),Progress,cancel.Token));
      return 0;
     }finally{Console.CancelKeyPress-=handler;}
    }
   }
   if(args.Length==2&&args[0]=="scan"){
    string game=Path.GetFullPath(args[1]);
    if(!Core.ValidGame(game))throw new IOException("Unrecognized game folder. Expected PPSA34063 version 01.003.001.");
    var report=ArchiveReport.Scan(game,null);
    Console.WriteLine(English(report.Summary));
    if(report.Complete)Console.WriteLine("Unverified bytes {0} | Zero {1} | Nonzero {2}",report.Pending,report.UnconfirmedZero,report.Pending-report.UnconfirmedZero);
    else Console.WriteLine("The scan is incomplete. The number of unverified bytes is unknown.");
    Console.WriteLine("Ranges {0}/{1} | Bytes examined {2} | Verified {3} | Verified at the boundary {4}",report.Scanned,report.Total,report.Examined,report.Recovered,report.BoundaryBytes);
    if(report.Complete)Console.WriteLine("Checksum mismatches {0} | Affected bytes in mapped ranges {1} | Ranges without a checksum {2} | Unmapped bytes {3}",
     report.Mismatches,report.MismatchBytes,report.Unknown,report.UnmappedBytes);
    foreach(var item in report.Details.OrderByDescending(x=>x.Pending)){
     Console.WriteLine("{0}\t{1}\t{2}/{3}\t{4}",item.Path,item.Available?item.Pending.ToString():"?",item.Matches,item.Checked,item.Zeros);
    }
    return !report.Complete?1:report.Pending>0?2:0;
   }
   if((args.Length==3||args.Length==4)&&args[0]=="recover"){
    if(Core.Busy())throw new IOException("Close the emulator before recovering resources.");
    string result=Recovery.Build(Path.GetFullPath(args[1]),args.Length==4?Path.GetFullPath(args[3]):null,Path.GetFullPath(args[2]),Progress);
    Console.WriteLine(result.Replace(" risorse recuperate"," resources recovered").Replace(" CAS copiati"," CAS archives copied"));return 0;
   }
   Console.WriteLine("PuckLabs Audit "+ReleaseFeed.Current+"\n  scenes <session.log>\n  preflight <game-folder>\n  cas22 <game-folder> [second-copy]\n  pkg-check <file.pkg> [game-folder]\n  pkg-install <file.pkg> <destination> [game-folder]\n  scan <game-folder>\n  recover <game-folder> <new-folder> [second-copy]");return args.Length==0?0:1;
  }catch(Exception e){
   // A recovery error can append the cause after a literal path.
   string text=e.Message;
   if(e.InnerException!=null&&text.EndsWith(". "+e.InnerException.Message,StringComparison.Ordinal))
    text=text.Substring(0,text.Length-e.InnerException.Message.Length)+English(e.InnerException.Message);
   Console.Error.WriteLine(English(text));return 1;
  }
 }
}
