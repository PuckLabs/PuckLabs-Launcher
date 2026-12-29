using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
namespace Rink {
partial class Launcher {
 void LogUnavailable(){
  ShowDiagnosis(null,"Registro non disponibile");T("LogStats").Text="Registro non disponibile";
  T("LogInfo").Text="Scegli un altro registro o premi Aggiorna.";Plot(new SessionInfo());
 }
 async void FitDisplay(){
  if(busy)return;
  Lock(true);Tell("Verifica del display attivo…");
  try{
   var card=await Task.Run(()=>Card.Detect());
   var preset=Setup.ForDisplay(card);preset.Auto=p.Auto;preset.Game=p.Game;
   c=card;p=preset;selected=-1;changed=true;Go(0);Draw();ShowMemory();
   Tell("Adattato al desktop   ·   "+p.Size+"   ·   "+p.UpscaleLabel()+"   ·   60 FPS in partita");
   if(c.Radeon)CheckAmd(c);
  }catch(Exception e){Error(e);}finally{Lock(false);}
 }
 string lastFolder="";
 ArchiveReport lastArchive;
 void UpdateCas(bool game){
  bool valid=game&&lastArchive!=null&&lastFolder==p.Game;
  B("CompareCas").IsEnabled=game;B("ScanCas").IsEnabled=game;B("CopyCas").IsEnabled=valid;
  if(valid)T("GameState").Text=lastArchive.Summary+"    ·    Test mirato";
  T("GameState").ToolTip=valid?lastArchive.Balance:null;
  T("GameState").Foreground=ColorOf(valid&&lastArchive.Warning?"#FFB568":"#A1B0C6");
 }
 async void ScanCas(){
  if(busy)return;
  if(Core.Busy()){Tell("Chiudi NHL prima di verificare gli archivi.",true);return;}
  string root=p.Game;int version=++generation;
  Lock(true);Tell("Verifica mirata in sola lettura…");
  try{
   lastArchive=null;lastFolder=compared="";ShowHealth();T("HEmpty").Text="Lettura degli archivi in corso…";T("HHelp").Text="Controllo le risorse e i dati ai margini degli intervalli.";
   var report=await Task.Run(()=>ArchiveReport.Scan(root,(i,n)=>Post(()=>{if(version==generation){Tell("Verifica degli archivi CAS    "+i+" / "+n);T("HFiles").Text=i+" / "+n;}})));
   lastFolder=root;lastArchive=report;Draw();
   Tell(report.Warning?"Archivi da controllare. Usa Copia esito per vedere i dettagli.":"Controlli disponibili superati. Rimangono zone senza riferimento.",report.Warning);
  }catch(Exception e){Draw();Error(e);}
  finally{++generation;Lock(false);}
 }
 string diagnosis="";
 int diagDestination=3;
 bool offerCareer,offerLight;
 SessionInfo timingTrial;
 static string Ms(double n){return n.ToString("0.#")+" ms";}
 static string GiB(double mb){return (mb/1024).ToString("0.0")+" GB";}
 static string HitchRow(int fps,SessionInfo.HitchCounts count){
  return "Richiesti "+fps+" FPS   ·   "+WaitRow(count);
 }
 static string WaitRow(SessionInfo.HitchCounts count){
  return "Pipeline "+count.Pipeline+"   Letture "+count.Reads+"   Coda "+count.Queue;
 }
 void ShowDiagnosis(SessionInfo data,string label){
  bool usable=data!=null;
  var a=data??new SessionInfo();
  B("DiagSelect").Content=B("PickLog").Content;B("DiagSelect").IsEnabled=B("PickLog").IsEnabled;
  B("DiagCopy").IsEnabled=usable;
  crashJson=usable?a.CrashJson():null;
  B("CrashPreview").Visibility=crashJson==null?Visibility.Collapsed:Visibility.Visible;
  B("DiagIssues").Visibility=crashJson==null?Visibility.Visible:Visibility.Collapsed;
  string career=a.CareerStatus=="created"?"Nuova carriera":a.CareerStatus=="changed"?"Carriera modificata":a.CareerStatus=="unchanged"?"Carriera invariata":a.CareerStatus=="unknown"?"Carriera da verificare":"";
  var notes=String.Join("\n",new[]{a.CareerNote,a.BackupNote,a.CleanupNote,a.ReadbackNote}.Where(x=>x!=""));
  T("DTitle").ToolTip=notes==""?null:notes;
  T("DTitle").Text=label+(a.Truncated?"    /    PARTE FINALE":"")+(career==""?"":"    /    "+career);
  T("DRate").Text=a.Seconds>0?(a.Frames/a.Seconds).ToString("0.00")+" FPS":"—";
  T("DRateHint").Text=a.Seconds>0?a.Seconds.ToString("0.0")+" s    ·    "+(int)a.Frames+" fotogrammi interni":"Nessun tratto di gioco identificato";
  T("DLate").Text=a.Paired>0?a.ActionOver50.ToString():"—";
  T("DLate").Foreground=ColorOf(a.ActionPeak>100?"#FFB568":"#F3F6FB");
  T("DLateHint").Text=a.Paired>0?"Picco "+Ms(a.ActionPeak)+"    ·    "+a.Paired+"/"+a.Turns+" campioni":"Dati di gioco da abbinare";
  T("DRam").Text=a.MemSamples>0?GiB(a.MaxVram)+" di picco":"—";
  T("DRamHint").Text=a.MemSamples>0?"Ultimo dato    "+GiB(a.Used)+" su "+GiB(a.Budget):"Consumo video non disponibile";
  T("DRam").Foreground=ColorOf(a.Used>a.Budget?"#FFB568":"#F3F6FB");
  T("DAggregate").Text=a.Peak>0?(a.Truncated?"Nella parte finale, ":"Con avvio, menu e regia, ")+a.Over50+" > 50 ms.\nPicco    "+Ms(a.Peak):"Il registro non riporta i tempi tra i fotogrammi.";
  if(a.SceneSummary!=""){
   T("DAggregate").Text=T("DAggregate").Text.Replace("\nPicco","   ·   Picco")+"\n"+a.SceneSummary;
  }
  const string minHelp="Minimo interno su finestre di circa 5 s dopo la prima fase di gioco. Include panchina, replay e menu a 30 FPS richiesti. Esclude i cambi di frequenza.";
  const string changeHelp="Intervalli oltre 50 ms nel primo secondo dopo un cambio di frequenza richiesto dal gioco. Il conteggio parte dopo la prima fase di gioco e richiede i tempi del motore.";
  string lowest=a.SceneMinWindows>0?"Min. scene 5 s   "+a.SceneMinFps.ToString("0.0")+" FPS":"";
  string changes=a.SlowChanges>0?"Cambi > 50 ms   "+a.SlowChanges:"";
  string timing="Cambi > 100 ms   "+a.LongChanges+"   ·   Picco   "+Ms(a.ChangePeak)+
   "\nIntervalli > 50 ms   "+a.ChangeOver50+"   ·   > 100 ms   "+a.ChangeOver100;
  if(a.CutSummary!="")timing+="\n"+a.CutSummary;
  var worst=a.ToScene.Peak>=a.ToIce.Peak?a.ToScene:a.ToIce;
  if(worst.PeakReadRequests>0)timing+="\nAl picco   ·   Accessi alla memoria   "+worst.PeakReadRequests+
   "   ·   Attesa cumulata per il thread grafico   "+Ms(worst.PeakReadHop);
  if(a.LongChanges>0)timing+="\nTempo cumulato oltre 100 ms   "+Ms(a.ToScene.Excess100+a.ToIce.Excess100);
  foreach(var direction in new[]{a.ToScene,a.ToIce}){
   var mean=a.ExcessPerChange(direction);
   if(!mean.HasValue)continue;
   if(changes==""){changes="Cambi > 50 ms   0";timing="";}
   timing+=(timing==""?"":"\n")+(direction==a.ToScene?"→ 30 FPS":"→ 60 FPS")+"   ·   Cambi osservati   "+direction.ObservedChanges+
    "   ·   Cambi ≥ 150 ms   "+direction.ChangesAt150+
    "\nEccesso medio oltre 100 ms per cambio   "+mean.Value.ToString("0.00")+" ms";
  }
  if(a.ChangeHitches.Any)timing+="\n"+WaitRow(a.ChangeHitches)+"\nOgni voce conta le attese oltre 25 ms. Lo stesso scatto può comparire in più voci.";
  const string shortHelp="Campioni interni di circa 1 s dopo la prima fase di gioco, inclusi cambi, menu e replay. Il minimo su un secondo mobile sullo schermo può essere più basso.";
  string shortMin=a.ShortSamples>0?"Min. 1 s   "+a.ShortMin.ToString("0.#")+" FPS":"";
  string shortLine=shortMin+"   @ "+a.ShortMinTime.ToString("0")+" s   ·   < 30 FPS   "+a.ShortBelow30+" / "+a.ShortSamples;
  string minDetail=lowest==""?"":lowest+"   /   "+a.SceneMinWindows+" campioni   ·   < 30 FPS   "+a.SceneBelow30+"\n"+minHelp;
  T("DSceneMin").Text=shortMin!=""?shortMin:lowest;
  T("DSceneMin").ToolTip=shortMin!=""?shortLine+"\n"+shortHelp+(minDetail==""?"":"\n\n"+minDetail):minDetail==""?null:minDetail;
  T("DSceneMin").Foreground=ColorOf((a.ShortBelow30>0||a.ChangeOver100>0||a.SceneMinWindows>0&&a.SceneMinFps<30)?"#FFB568":"#67F2D2");
  string copies="";
  if(a.SoloCopies.Count>0)copies="Copie singole   "+a.SoloCopies.Count+"   ·   "+a.SoloCopies.MsPerGiB.ToString("0.0")+" ms/GiB";
  if(a.SharedCopies.Count>0)copies+=(copies==""?"":"\n")+"Copie parallele   "+a.SharedCopies.Count+"   ·   "+a.SharedCopies.MsPerGiB.ToString("0.0")+" ms/GiB";
  T("DChange").Text=changes;
  T("DChange").ToolTip=changes==""?null:changeHelp+"\n"+timing;
  T("DChange").Foreground=ColorOf(a.ChangeOver100>0?"#FFB568":"#C6D5E4");
  T("DVideo").Text=a.MemSamples==0?"Nessun dato sul budget video.":a.Deficits==0?"Consumo entro il budget video in tutti i "+a.MemSamples+" campioni.":"Budget video superato in "+a.Deficits+" campioni su "+a.MemSamples+".\nEccesso massimo di "+a.Deficit.ToString("0")+" MB"+(a.Used<=a.Budget?". Ultimo dato nella norma.":".");
  T("DFormat").Text=a.Surface;
  T("DFormat").Foreground=ColorOf(a.UHDWindows==a.Turns&&a.Turns>0?"#67F2D2":"#C6D5E4");
  T("DFormat").ToolTip="Conta le fasi stabili con sorgente e immagine 3840 × 2160, anche al centro di un desktop 7680 × 2160. La risoluzione fisica del pannello può essere diversa.";
  T("DOutput").Text=a.FrameSize==""?"Formato non disponibile":"Ultima immagine    "+a.FrameSize+(a.Mode!=""?"   ·   "+a.Mode:"")+(a.Resizes>0?"   ·   "+a.Resizes+" cambi":"");
  if(a.Desktop!="")T("DOutput").Text="Avvio    "+a.Desktop+" @ "+a.DesktopHz+" Hz    ·    Immagine    "+(a.FrameSize==""?"—":a.FrameSize)+(a.Mode==""?"":"    ·    "+(a.Mode=="Fifo"?"FIFO":a.Mode));
  T("DOutput").ToolTip=a.Route+"   "+a.Mode+"\n"+a.Filters+(a.SceneSummary==""?"":"\n"+a.SceneSummary);
  T("DOutput").Foreground=ColorOf(a.Reduced?"#FFBD7A":"#C6D5E4");
  T("DVideo").Foreground=ColorOf(a.Deficits>0?"#FFBD7A":"#A1B0C6");
  T("DCache").Text=a.Stored>=0?a.Stored+" pipeline in cache all’avvio. "+a.Already+" già pronte,\n"+a.Built+" preparate durante l’avvio e "+a.Failed+" errori.":"Il registro non indica quante pipeline erano disponibili all’avvio.";
  string detail=a.PipeMs>0?"Pausa a "+a.HitchTime.ToString("0.0")+" s    ·    "+Ms(a.HitchMs)+"\nPipeline    "+Ms(a.PipeMs):a.Compile>0?"La compilazione più lunga ha richiesto "+Ms(a.Compile)+".":"Nessuna durata associabile alle pipeline.";
  if(a.Filters!=""&&a.PipeMs==0&&a.Compile<100)detail="Valori letti dal motore\n"+a.Filters;
  if(a.XessPresented&&a.XessFormat!=null){
   T("DOutput").ToolTip=a.XessFormat+"\n"+T("DOutput").ToolTip;
   if(a.PipeMs==0&&a.Compile<100)detail="Valori letti dal motore\n"+a.XessFormat;
  }
  string hitches=String.Join("\n",new[]{
   a.PlayHitches.Any?HitchRow(60,a.PlayHitches):null,
   a.SceneHitches.Any?HitchRow(30,a.SceneHitches):null
  }.Where(row=>row!=null));
  const string explanation="Scatti oltre 50 ms per frequenza richiesta, inclusi i cambi di scena.\nOgni voce conta le attese oltre 25 ms. Lo stesso scatto può comparire in più voci.";
  string stalls=a.StallSummary;
  const string stallNote="Le pause possono includere menu e filmati. Il registro non identifica la scena. I tempi delle pipeline possono sovrapporsi.";
  if(stalls!=""){
   detail+="\n\n"+stalls+"\n"+stallNote;
   if(a.Stalls.LongPipeline>0&&a.FirstUsePeakAfterPlay<=100)detail+="\nConserva la cache e confronta la stessa introduzione al prossimo avvio.";
  }
  string pipeline=a.PipelineSummary;
  if(a.FirstUsePeakAfterPlay>100&&pipeline!="")
   pipeline+="\nConserva la cache e confronta la stessa scena al prossimo avvio.";
  else if(a.EarlyPipelinePauses>0&&pipeline!=""&&a.Stalls.LongPipeline==0)
   pipeline+="\nConserva la cache e confronta la stessa introduzione al prossimo avvio.";
  string prep=a.MissingPrograms+a.PastLimit>0?"Pipeline senza programma compatibile    "+a.MissingPrograms+"\nPipeline oltre il limite di tempo    "+a.PastLimit:"";
  string cacheTip=String.Join("\n\n",new[]{prep,pipeline,copies,stalls==""?"":detail}.Where(s=>s!=""));
  T("DCache").ToolTip=cacheTip==""?null:cacheTip;
  T("DHitch").Text=stalls==""?(hitches==""?detail:hitches):
   "Pause ≥ 1 s a 30 FPS richiesti    "+a.Stalls.Count+"\nPicco    "+Ms(a.Stalls.Peak)+"    ·    Pipeline    "+a.Stalls.PeakPipelineText;
  T("DHitch").ToolTip=hitches==""?(stalls==""?null:detail):explanation+"\n"+hitches+"\n"+detail;
  if(a.TransitionPairs>0)T("DAggregate").ToolTip="Cambi di frequenza    ·    "+a.TransitionOver50+" > 50 ms    ·    "+Ms(a.TransitionPeak)+" max";
  else T("DAggregate").ToolTip=null;
  string heading="Come leggere questi dati",note="La media usa i tratti a ritmo di gioco dopo l’avvio. Esclude i cambi di frequenza. Gli FPS visualizzati dal PC e quelli ricevuti da Moonlight si misurano separatamente.";
  diagDestination=3;offerCareer=offerLight=false;timingTrial=null;
  if(!usable){heading=label;note="Scegli una sessione o avvia NHL. I dati compaiono quando il motore registra i primi campioni.";}
  else if(a.HasFault){
   heading=a.Issue!=""?a.Issue:"Uscita con codice "+a.ExitCode;
   note="Conserva il registro della sessione e confronta l’orario con gli eventi di Windows. Il codice da solo non identifica la causa.";
   if(!a.HasCrashEvidence)note="Il processo è terminato senza un errore esplicito del motore. Il codice di uscita da solo non indica un crash.";
   if(a.BrokenResource&&!a.AccessViolation&&!a.DeviceLost){
    note="Verifica gli archivi in Integrità e riprova la stessa arena.";diagDestination=8;
   }
   if(a.AccessViolation&&!a.DeviceLost){
    heading="Accesso alla memoria non valido    ·    0xC0000005";
    note=a.BrokenResource?"Il registro segnala dati danneggiati in una risorsa non identificata. Controlla gli archivi CAS in Integrità e riprova la stessa arena.":"Il gioco si è chiuso con un errore di accesso alla memoria. Verifica gli archivi CAS e riprova la stessa scena. Questo errore da solo non dimostra un guasto della GPU.";
    if(a.RepeatedLoadingFault){
     heading="Errore già osservato al caricamento dell’arena";
     note="Accesso alla memoria non valido (0xC0000005). Controlla gli archivi in Integrità. La causa esatta è da confermare.";
    }
    diagDestination=8;
    if(a.FinishFault){
     heading="Uscita dalla partita    ·    0xC0000005";
     offerCareer=Setup.OffersReplay4K(c)&&!p.Duy&&a.ScenesUnlocked;
     note=offerCareer?"Prova i replay standard. In Be a Pro controlla il risultato con Continue.":
       "Errore di lettura nel motore grafico durante il ritorno al menu. In carriera, verifica il risultato con Continue.";
     if(!offerCareer&&c.Known&&a.CanTryDeferred(p)){
      timingTrial=a;
      note="Errore di lettura 0x27. Prova 1080p in finestra con «Attendi il ciclo». Il profilo salvato resta invariato.";
     }
     if(a.BackupNote!="")note+="\n"+a.BackupNote;
     diagDestination=timingTrial!=null?6:offerCareer?0:3;
    }
   }
  }else if(a.Deficits>0){
   heading=a.Used>a.Budget?"Il budget video risulta ancora superato":"La memoria video è tornata entro il budget";
   note="Prima di riprovare il 4K, chiudi gli altri giochi. Se il problema si ripete con NHL da solo, confronta il profilo 1440p. Un superamento isolato non dimostra un guasto della scheda video.";
  }else if(a.Reduced){
   heading="L’ultima immagine è stata ridimensionata";
   note=a.Route+". Per il 4K remoto verifica il display virtuale e il formato richiesto da Moonlight.";diagDestination=4;
  }else if(a.UHDWindows>0&&a.FrameSize=="3840x2160"&&a.Desktop!=""&&a.Desktop!="3840x2160"&&!(a.Desktop==a.WindowSize&&a.CenteredUhd)){
   heading="Verifica lo schermo usato in partita";
   note="Desktop all’avvio di "+a.Desktop+" pixel. L’immagine del gioco è 3840 × 2160. Il formato del desktop può cambiare durante la partita. Per lo streaming controlla sia la risoluzione di Apollo sia le statistiche di Moonlight.";diagDestination=4;
  }else if(a.PipeMs>=250){
   heading="Attività delle pipeline durante una pausa";
   note="Conserva la cache e ripeti la stessa partita a parità di impostazioni. Confronta gli intervalli oltre 50 ms durante il gioco.";
  }
  if(diagDestination!=4&&a.Shown!=null&&a.Issue==""&&a.ExitCode=="0x00000000"&&!a.AccessViolation){
   var pm=a.Shown;
   heading="PresentMon    ·    "+pm.fps.ToString("0.00")+" FPS visualizzati sul PC    ·    "+pm.action_s.ToString("0.0")+" s di azione";
   note="Oltre 50 ms    "+pm.over50+"    ·    P99    "+Ms(pm.p99_ms)+"    ·    Picco    "+Ms(pm.max_ms)+"    ·    Fotogrammi scartati    "+pm.dropped+"\nMisura locale più lunga associata al registro. Le statistiche del client si leggono in Moonlight.";
   diagDestination=3;
  }
  if(diagDestination!=4&&a.Shown==null&&a.OfferLight(p,c)){
   offerLight=true;diagDestination=0;
   heading="Scatti ripetuti nel passaggio a 30 FPS";
   note="Prova 2304 × 1296 interni con FSR in 4K. Il pulsante prepara le impostazioni. Passa su Cambi > 50 ms per i dettagli.";
  }
  if(!a.HasFault&&(a.BackupState=="skipped"||a.BackupState=="failed")){
   heading="Copia dei salvataggi non disponibile";note=a.BackupNote;diagDestination=3;
   offerLight=offerCareer=false;
  }
  if(a.StoppedNormally&&heading=="Come leggere questi dati")heading="Gioco chiuso da PuckLabs.";
  T("DHeadline").ToolTip=a.TimingSource==""?null:a.TimingSource;
  T("DHeadline").Text=heading;T("DAdvice").Text=note;
  B("DiagLink").Content=timingTrial!=null?"Prova 1080p":offerLight?"Prova al 60%":offerCareer?"Prova 4K Carriera":diagDestination==0?"Apri grafica":diagDestination==8?"Apri integrità":diagDestination==4?"Apri streaming":diagDestination==1?"Apri sistema":"Vedi sessioni";
  T("DRate").ToolTip="Media interna dopo il primo menu. Esclude avvio, menu e transizioni. Gli FPS ricevuti sul client vanno misurati in Moonlight.";
  T("DLate").ToolTip="Tempi a ritmo di gioco. Le finestre di circa 5 s sono abbinate entro 1 s. Il conteggio può essere parziale.";
  T("DRam").ToolTip="Il budget video è la memoria disponibile per NHL e varia con il carico degli altri programmi.";
  // Export only normalized metrics. Free text from a log can contain personal paths.
  var check=lastFolder==p.Game&&lastArchive!=null?lastArchive.Summary:"non esaminati";
  string code=System.Text.RegularExpressions.Regex.IsMatch(a.ExitCode??"",@"^0x[0-9A-Fa-f]{8}$")?a.ExitCode:"n.d.";
  diagnosis=String.Join("\r\n",new[]{
   "PuckLabs "+ReleaseFeed.Display+"   /   NHL 27   /   PPSA34063 01.003.001",
   "PC attuale   "+c.Cpu+"   "+c.Name+"   "+c.VRAM+" MiB VRAM   "+c.RAM+" MiB RAM   AVX2 "+c.AVX,
   "Desktop attuale   "+c.W+"x"+c.H+" @ "+c.Hz+" Hz",
   "Profilo selezionato adesso   "+p.Engine+"   "+p.Height+"p   "+p.UpscaleLabel()+"   "+p.Fps+" FPS   FIFO "+p.Fifo,
   a.SessionSummary+(hitches==""?"":"\r\n"+(explanation+"\n"+hitches).Replace("\n","\r\n")),
   "CAS della copia selezionata   "+check,
   "Registro   "+(label.StartsWith("USB")?"USB precedente":"PuckLabs")+"   Uscita "+code+"   Stop Play "+a.StopRequested+"   Lettura troncata "+a.Truncated,
   "Access violation "+a.AccessViolation+"   Firma caricamento arena "+a.RepeatedLoadingFault+"   Firma Finish Game "+a.FinishFault+"   Risorsa danneggiata "+a.BrokenResource,
   a.FinishDetail,
   a.CleanupNote==""?null:a.CleanupNote,
   a.ReadbackNote==""?null:a.ReadbackNote,
   "Perdita dispositivo Vulkan "+a.DeviceLost+"   Errore fatale "+a.FatalError+"   Eccessi VRAM "+a.Deficits+"   Picco VRAM "+a.MaxVram+" MiB",
   stalls==""?null:stalls.Replace("\n","\r\n")+"\r\n"+stallNote,
   shortMin==""?null:shortLine+"\r\n"+shortHelp,
   lowest==""?null:minDetail.Replace("\n","\r\n"),
   pipeline==""?null:pipeline.Replace("\n","\r\n"),
   copies==""?null:copies.Replace("\n","\r\n"),
   changes==""?null:changes+"   /   "+timing+"\r\n"+changeHelp,
   "Cambi di frequenza   "+a.TransitionPairs+"   > 50 ms   "+a.TransitionOver50+"   Max   "+Ms(a.TransitionPeak),
   "Campioni azione "+a.Turns+"   In UHD "+a.UHDWindows+"   Picco "+Ms(a.ActionPeak)+"   Errori pipeline "+a.Failed,
   "Errori da specificare a parte   arena, squadre, modalità e momento del crash."
  }.Where(row=>row!=null));
 }
}
}
