using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
namespace Rink {
// The five-second reports may straddle a cut. Keep an independent lower
// bound from stamped gameplay stalls, using the same logic in both views.
internal sealed class ActionGaps {
 readonly List<KeyValuePair<double,double>> events=new List<KeyValuePair<double,double>>();
 int reported,observed;
 // FRAMETIME and WHYSUM use independent five-second windows. A cut
 // inside the former can land just outside the latter. Keep the action
 // FPS and use only time-stamped action gaps for such a pair.
 bool changed;
 public bool MixedTiming {get;private set;}
 public bool HasActionTiming {get{return !MixedTiming||Count>0;}}
 public void Flip(string line){
  if(line.StartsWith("NHL27FLIPRATE: handle=1 rate=",StringComparison.Ordinal)&&line.Contains(" -> "))changed=true;
 }
 public void FrameBoundary(){MixedTiming=changed;changed=false;}
 double previous=-1;
 public double Peak {get;private set;}
 public int Count {get;private set;}
 public void Add(double end,double duration){
  // At most 110 distinct gaps over 50 ms can fit in a 5.5 s sample.
  if(duration>50&&duration<=5500&&end>previous&&events.Count<110&&
     (events.Count==0||end>events[events.Count-1].Key))
   events.Add(new KeyValuePair<double,double>(end,duration));
 }
 public void Window(double end,double seconds){
  // Timestamps are rounded to 10 ms. Ignore gaps across the boundary.
  double start=Math.Max(previous,end-seconds);
  Count=0;Peak=0;
  foreach(var h in events)if(h.Key<=end&&h.Key-h.Value/1000.0>=start+0.011){
   Count++;Peak=Math.Max(Peak,h.Value);
  }
  events.Clear();previous=end;
 }
 public int Record(int late){
  // The totals overlap. Adding both would count the same stall twice.
  reported+=late;observed+=Count;return Math.Max(reported,observed);
 }
}
public class SessionInfo {
 readonly ActionGaps gaps=new ActionGaps();
 public class Timing {
  public double action_s{get;set;} public double fps{get;set;} public double p99_ms{get;set;}
  public double max_ms{get;set;} public int dropped{get;set;} public int over50{get;set;} public int displayed{get;set;}
  public bool Valid{get{return action_s>=5&&action_s<=86400&&fps>0&&fps<1500&&Math.Abs(displayed/action_s-fps)<0.2&&dropped>=0&&over50>=0&&over50<=displayed&&p99_ms>0&&max_ms>=p99_ms&&max_ms<=action_s*1000;}}
 }
 public class Groups{public Timing sessione{get;set;}}
 public class Measure{public string log{get;set;} public string[] warnings{get;set;} public Groups results{get;set;}}
 public Timing Shown;
 public string TimingSource="";
 public int Samples,Turns,Over50,Paired,ActionOver50,MemSamples,Deficits,Resizes,Startup,Mixed,Other;
 public sealed class ActionSample {
  public double End,Duration,Fps,Peak;
  public int Over50=-1;
 }
 public readonly Queue<ActionSample> RecentAction=new Queue<ActionSample>();
 ActionSample pending;
 public readonly Queue<double> Recent=new Queue<double>();
 public bool Truncated,Reduced,BrokenResource,AccessViolation;
 public bool DeviceLost {get;private set;}
 public bool FatalError {get;private set;}
 bool hostException;
 // A nonzero process exit invalidates a benchmark, but does not prove a crash.
 public bool HasCrashEvidence {get{return hostException||DeviceLost||FatalError||BrokenResource||AccessViolation;}}
 public bool HasFault {get{return HasCrashEvidence||Issue!=""||(ExitCode!=""&&ExitCode!="0x00000000");}}
 const string FinishSignature="Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027";
 public static bool IsFinishFault(string line){return line==FinishSignature;}
 bool seenLoadingSite,seenLoadingSize,seenFinishSite;
 public bool FinishFault { get {return AccessViolation&&seenFinishSite;} }
 // Faceoff writes the guest context and build before the host exception.
 // Keep only the two validated tokens belonging to that exception.
 static readonly Regex JobRx=new Regex(@"\Athread: (Job[0-9]{1,2})\z");
 static readonly Regex BuildRx=new Regex(@"\ASource build ([0-9a-fA-F]{7})\z");
 bool inGuestContext;
 string traceJob,traceBuild,finishSuffix,finishJob,finishBuild;
 string capturedEngine;
 public bool GameScale {get;private set;}
 public string PresentationTiming {get;private set;}
 public long LatePresents {get;private set;}
 static readonly Regex LateCountRx=new Regex(@"\ANHL27LATEFLIP: n=([0-9]{1,6})\z");
 // The complete UHD run also failed with deferred presentation. Offer the tested 1080p profile only.
 public bool CanTryDeferred(Setup current){
  if(current==null||!FinishFault||DeviceLost||BrokenResource||FatalError||PresentationTiming==null||
     ScenesUnlocked||current.UnlockScenes||current.Fps!=60||current.Gen!=0||current.Duy)return false;
  if(!((current.Height==1080&&current.Upscale=="Nativo"&&!current.DeferLateFlip&&PresentationTiming=="standard")||
     (current.Height==2160&&current.Upscale=="FSR 2"&&current.Fifo)))return false;
  return ProfileUsed!=null&&"Launcher profile="+ProfileUsed==ProfileLine(current);
 }
 public static string PresentationLine(Setup setup){
  return "Launcher presentation="+(setup.DeferLateFlip?"deferred":"standard");
 }
 // In Faceoff 0.70.1 bit zero identifies EarlySubmitWriters. Do not
 // infer that the renderer accepted a flag just from its launch arguments.
 static readonly Regex ReadMask=new Regex(@"\ANHL27ENV mask=0x[0-9A-Fa-f]{15}([0-9A-Fa-f]) cpus=\d+\z");
 const string CpuSetPrefix="Experiments: threads without a CPU of their own avoid CPUs ";
 // Require the stage and command bits as well as a successful CPU-set
 // operation. A request alone says nothing about Windows' response.
 const string CpuSetClear="Experiments: default CPU sets cleared";
 static readonly Regex CpuMask=new Regex(@"\ANHL27ENV mask=0x[0-9A-Fa-f]{3}[13579bBdDfF][4567c-fC-F][0-9A-Fa-f]{11} cpus=32\z");
 static readonly Regex CpuSets=new Regex(@"\AExperiments: threads without a CPU of their own avoid CPUs 0x0*[fF][fF]0 \(24 CPU sets, ok\)\z");
 bool commandRequested,commandMask,commandSets,singleWait,shortBatches;
 bool earlyRequested,queueRequested;
 bool? earlyMask;
 public static bool ReadbackLine(string s){
  return s=="NHL27ENV KYTY_SUBMIT_SPLIT_US=1500"||s=="NHL27ENV KYTY_HOP_TRACE_MS=0"||s=="NHL27ENV KYTY_GUEST_OFF_CP_CORES=1"||s==CpuSetClear||s.StartsWith(CpuSetPrefix,StringComparison.Ordinal)||
   s=="NHL27ENV KYTY_EARLY_SUBMIT_WRITERS=1"||s=="NHL27ENV KYTY_READBACK_QUEUE=1"||
   s.StartsWith("NHL27ENV mask=",StringComparison.Ordinal);
 }
 public string ReadbackNote {get{
  if(singleWait&&shortBatches)return "Comandi   ·   Invii brevi richiesti";
  if(singleWait)return "Comandi   ·   Attesa singola richiesta";
  if(commandRequested)return commandMask&&commandSets?"Core CPU   ·   Comandi grafici separati":"Core CPU   ·   Separazione non confermata";
  if(!earlyRequested)return "";
  return earlyMask==true&&queueRequested?"Letture GPU   ·   Invio anticipato attivo":"Letture GPU   ·   Invio anticipato non confermato";
 }}
 void ReadPresentation(string line){
  if(line==CpuSetClear||line.StartsWith(CpuSetPrefix,StringComparison.Ordinal))commandSets=CpuSets.IsMatch(line);
  else if(line=="NHL27ENV KYTY_HOP_TRACE_MS=0")singleWait=true;
  else if(line=="NHL27ENV KYTY_SUBMIT_SPLIT_US=1500")shortBatches=true;
  else if(line=="NHL27ENV KYTY_GUEST_OFF_CP_CORES=1")commandRequested=true;
  else if(line=="NHL27ENV KYTY_EARLY_SUBMIT_WRITERS=1")earlyRequested=true;
  else if(line=="NHL27ENV KYTY_READBACK_QUEUE=1")queueRequested=true;
  else if(line.StartsWith("NHL27ENV mask=",StringComparison.Ordinal)){
   commandMask=CpuMask.IsMatch(line);
   var bits=ReadMask.Match(line);
   earlyMask=bits.Success&&"13579bdfBDF".Contains(bits.Groups[1].Value);
  }
  if(line=="Launcher presentation=deferred"||line=="NHL27ENV KYTY_LATE_FLIP_NOW=0"){
   PresentationTiming="deferred";return;
  }
  if(line=="Launcher presentation=standard"&&PresentationTiming==null)PresentationTiming="standard";
  if(line.StartsWith("NHL27LATEFLIP: n=",StringComparison.Ordinal)){
   var m=LateCountRx.Match(line);
   if(m.Success){
    int n=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);
    LatePresents+=n;
    if(n>0&&PresentationTiming==null)PresentationTiming="standard";
   }
  }
 }
 // Explicit allowlist. Never serialize SessionInfo, raw log text, paths or machine identifiers.
 public string CrashJson(){
  if(!HasCrashEvidence)return null;
  string kind=FinishFault?"render-exit-27":DeviceLost?"vulkan-device-lost":RepeatedLoadingFault?"arena-load":
    AccessViolation?"access-violation":BrokenResource?"resource":FatalError?"fatal":"host-exception";
  var fields=new Dictionary<string,string>{
   {"schema","1"},{"reporter",ReleaseFeed.Current},{"kind",kind},
   {"exit",Regex.IsMatch(ExitCode??"",@"\A0x[0-9a-fA-F]{8}\z")?"0x"+ExitCode.Substring(2).ToUpperInvariant():"unknown"},
   {"engine",capturedEngine??"unknown"},{"profile",ProfileUsed??"unknown"},
   {"image",Regex.IsMatch(FrameSize??"",@"\A[0-9]{3,5}x[0-9]{3,5}\z")?FrameSize:"unknown"},
   {"partial",Truncated?"yes":"no"},{"job",FinishFault&&finishJob!=null?finishJob:"unknown"},
   {"build",FinishFault&&finishBuild!=null?finishBuild.ToLowerInvariant():"unknown"}
  };
  if(PresentationTiming!=null)fields.Add("timing",PresentationTiming);
  if(GameScale)fields.Add("resolutionScale","game");
  if(Turns>0)fields.Add("actionUhd",UHDWindows==Turns?"all":UHDWindows>0?"partial":UnknownWindows==Turns?"unknown":"none");
  return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(fields)
    .Replace("{","{\r\n  ").Replace(",",",\r\n  ").Replace(":",": ").Replace("}","\r\n}");
 }
 public string FinishDetail {get{return FinishFault?
  "Firma nota   Engine.Render.Core2.PlatformPs5.prx   0xC0000005   0x27"+finishSuffix:null;}}
 void ReadTrace(string line,bool host){
  if(host){
   if(finishSuffix==null&&IsFinishFault(line)){
    finishJob=traceJob;finishBuild=traceBuild;
    finishSuffix=(traceJob==null?"":"   "+traceJob)+(traceBuild==null?"":"   Source build "+traceBuild);
   }
   inGuestContext=false;traceJob=traceBuild=null;
  }else if(line.StartsWith("---",StringComparison.Ordinal)){
   inGuestContext=line=="--- Guest fault context ---";
   if(inGuestContext)traceJob=null;
   if(line=="--- Build ---")traceBuild=null;
  }else if(inGuestContext&&line.StartsWith("thread:",StringComparison.Ordinal)){
   var m=JobRx.Match(line);traceJob=m.Success?m.Groups[1].Value:null;
  }else if(line.StartsWith("Source build ",StringComparison.Ordinal)){
   var m=BuildRx.Match(line);traceBuild=m.Success?m.Groups[1].Value:null;
  }
 }
 public bool RepeatedLoadingFault { get {return AccessViolation&&!FinishFault&&seenLoadingSite&&seenLoadingSize;} }
 public double Applied=-1,RCAS=-1;
 public string Filters{get{
  var a=Applied>=0?"Scala motore "+Applied.ToString("0.####"):GameScale?"Scala del gioco":"";
  if(RCAS>=0)a+=(a==""?"":"   ·   ")+"RCAS "+(100*RCAS).ToString("0.#")+"%";
  return a;
 }}
 static readonly Regex ScaleRx=new Regex(@"^NHL27RES: applied scale (\d+(?:\.\d+)?)\b");
 static readonly Regex RCASRx=new Regex(@"^NHL27FSR version=1 status=RCAS .+ sharpness=(\d+(?:\.\d+)?)\b");
 public string Desktop="",DesktopHz="";
 // Export only known tokens and dimensions. Never copy free text or session JSON.
 static readonly Regex ProfileRx=new Regex(@"\ALauncher profile=(Faceoff|duy64) (1080|1440|2160)p (Nativo|FSR 2|FSR 4|DLSS|XeSS) (60|120|144) FPS FIFO=(True|False) FG=([0-3])\z");
 public string ProfileUsed {get;private set;}
 public string CareerStatus {get;private set;}
 // A requested plan is not proof of a match. Require both messages from Faceoff.
 bool cleanupMatched;
 public string CleanupStatus {get;private set;}
 public string CleanupNote {get{
  switch(CleanupStatus){
   case "active":return "Correzione Finish Game applicata";
   case "off":return "Correzione Finish Game disattivata";
   case "unavailable":return "Correzione Finish Game non disponibile";
   case "failed":return "Errore nella correzione Finish Game";
   case "pending":return "Correzione Finish Game non confermata";
   default:return "";
  }
 }}
 public static bool CleanupLine(string line){
  return line.StartsWith("Launcher renderer_cleanup=",StringComparison.Ordinal)||
    line.StartsWith("Game cheat",StringComparison.Ordinal)||
    line.StartsWith("Successfully applied cheat:",StringComparison.Ordinal);
 }
 void ReadCleanup(string line){
  if(line=="Launcher renderer_cleanup=off")CleanupStatus="off";
  else if(line=="Launcher renderer_cleanup=unavailable")CleanupStatus="unavailable";
  else if(line=="Launcher renderer_cleanup=requested"||line=="Game cheat: waiting for the matching module"){
   if(CleanupStatus==null)CleanupStatus="pending";
  }else if(line.StartsWith("Game cheat: matched ",StringComparison.Ordinal)){
   cleanupMatched=line=="Game cheat: matched "+RenderCleanup.Module+" with source base 0x0";
   if(!cleanupMatched)CleanupStatus="failed";
   else if(CleanupStatus==null)CleanupStatus="pending";
  }else if(line.StartsWith("Game cheat error:",StringComparison.Ordinal))CleanupStatus="failed";
  else if(line=="Successfully applied cheat: "+RenderCleanup.Label&&cleanupMatched&&CleanupStatus=="pending")CleanupStatus="active";
 }
 public string BackupState {get;private set;}
 public string BackupNote {get{
  switch(BackupState){
   case "created":return "Copia dei salvataggi creata prima della partita.";
   case "current":return "Copia dei salvataggi già aggiornata e verificata.";
   case "empty":return "Nessun salvataggio prima della partita.";
   case "skipped":return "Limite delle copie automatiche raggiunto. Crea una copia in Sessioni.";
   case "failed":return "Copia automatica non riuscita. Controlla i salvataggi in Sessioni.";
   default:return "";
  }
 }}
 public static string CareerLine(CareerSnapshot before,CareerSnapshot after){
  // A new autosave slot during loading cannot confirm the match result.
  if(before!=null&&after!=null&&before.Reliable&&after.Reliable&&before.Count==0&&after.Count>0)
   return "Launcher career=created";
  string state=after==null||!after.Covers(before)?"unknown":after.ChangedSince(before).Length>0?"changed":"unchanged";
  return "Launcher career="+state;
 }
 public string CareerNote {get{
  if(CareerStatus=="created")return "Nuova carriera rilevata. Verifica il risultato con Continue.";
  if(CareerStatus=="changed")return "Una carriera esistente è cambiata. Verifica il risultato con Continue.";
  if(CareerStatus=="unchanged")return "Nessuna modifica alle carriere già presenti. Controlla il risultato con Continue.";
  if(CareerStatus=="unknown")return "Confronto della carriera non disponibile. Controlla con Continue.";
  return "";
 }}
 public static string ProfileLine(Setup p){
  return "Launcher profile="+(p.Duy?"duy64":"Faceoff")+" "+p.Height+"p "+p.Upscale+" "+p.Fps+" FPS FIFO="+p.Fifo+" FG="+p.Gen;
 }
 static string SizeLabel(string text){return Regex.IsMatch(text??"",@"\A\d{3,5}x\d{3,5}\z")?text:"—";}
 public string SessionSummary {get{
  string mode=Mode=="Fifo"||Mode=="FifoRelaxed"||Mode=="FifoLatestReady"||Mode=="Mailbox"||Mode=="Immediate"?Mode:"—";
  return "Profilo all’avvio   "+(ProfileUsed??"n.d.").Replace(" FSR 2 "," FSR ")+
   "\r\nDesktop all’avvio   "+SizeLabel(Desktop)+" @ "+DesktopHz+" Hz   Sorgente "+SizeLabel(SourceSize)+"   Immagine "+SizeLabel(FrameSize)+"   Finestra "+SizeLabel(WindowSize)+"   "+mode+
   (PresentationTiming==null?"":"\r\nFotogrammi in ritardo   "+(PresentationTiming=="deferred"?"Attendi il ciclo":"Appena pronti")+"   Recuperi immediati registrati   "+LatePresents)+
   (BackupNote==""?"":"\r\n"+BackupNote)+
   (CareerScale==null?"":"\r\nBe a Pro   ·   Scala richiesta   "+CareerScale)+
   (CareerNote==""?"":"\r\nBe a Pro   "+CareerNote)+
   (SceneSummary==""?"":"\r\n"+SceneSummary)+
   (Filters==""?"":"\r\n"+Filters)+
   (XessPresented&&XessFormat!=null?"\r\n"+XessFormat:"")+
   "\r\nScala motore "+(Applied>0?Applied.ToString("0.####"):"—")+"   FPS interni "+(Seconds>0?(Frames/Seconds).ToString("0.00"):"—")+"   Azione "+Seconds.ToString("0.0")+" s";
 }}
 static readonly Regex DisplayRx=new Regex(@"^Launcher desktop=(\d{3,5}x\d{3,5}) hz=(\d{1,4})$");
 public string FrameSize="",SourceSize="",WindowSize="",Mode="";
 public int UHDWindows,SmallWindows,UnknownWindows;
 public double UHDFrames,UHDSeconds;
 bool changeInWindow;
 public bool CenteredUhd {get; private set;}
 public bool ScenesUnlocked {get; private set;}
 public double SceneSeconds,SceneFrames;
 public string SceneSummary {get{
  return SceneSeconds>0?"Menu, panchina e replay   ·   "+(SceneFrames/SceneSeconds).ToString("0.0")+" FPS   ·   "+
   SceneSeconds.ToString("0.0")+" s"+(ScenesUnlocked?"   ·   FIFO + Replay":""):"";
 }}
 // Use the same present rectangle for the benchmark and recorded sessions.
 // A 2160p source alone also occurs on a 1080p or 1440p desktop.
 static readonly Regex FullUhd=new Regex(@"\ANHL27PRESENT window=3840x2160 source=3840x2160 image=3840x2160\+0\+0 mode=(?:keep-aspect-fills|stretch)(?:\s|$)");
 static readonly Regex BarsUhd=new Regex(@"\ANHL27PRESENT window=([0-9]{4,5})x([0-9]{4,5}) source=3840x2160 image=3840x2160\+([0-9]{1,5})\+([0-9]{1,5}) mode=keep-aspect-bars(?:\s|$)");
 internal static bool IsUhdImage(string line){
  if(FullUhd.IsMatch(line))return true;
  Match m=BarsUhd.Match(line);
  if(!m.Success)return false;
  int dx=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)-3840;
  int dy=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture)-2160;
  return ((dx>0&&dy==0)||(dx==0&&dy>0))&&
   dx/2==int.Parse(m.Groups[3].Value,CultureInfo.InvariantCulture)&&
   dy/2==int.Parse(m.Groups[4].Value,CultureInfo.InvariantCulture);
 }
 bool uhdImage;
 static readonly Regex Swap=new Regex(@"^NHL27VIDEO: swapchain present mode (\w+) .*? (\d+x\d+)$");
 public double LastFps,Seconds,Frames,Total,Peak,ActionPeak,Compile,MaxVram,Used,Budget,Deficit,PipeMs,HitchMs,HitchTime;
 public int Stored=-1,Already,Built,Failed,MissingPrograms,PastLimit;
 public bool StopRequested {get;private set;}
 public bool StoppedNormally {get{return StopRequested&&ExitCode=="0x00000000"&&!HasFault&&!Truncated;}}
 public string Status="",Route="",InitialRoute="",Issue="",Provider="",Generation="",ExitCode="";
 bool seenMenu;
 double windowTime=-100,frameTime=-100,frameMax;
 int late;
 bool action,transition;
 public int TransitionPairs,TransitionOver50;
 public double TransitionPeak;
 // Requested rate 1 includes menus, the bench and replays, even when
 // presentation is unlocked. Do not label every such window as bench time.
 public int SceneMinWindows,SceneBelow30,ChangeOver50,ChangeOver100;
 public sealed class CutStats {
  public int Over50,Over100,WaitBursts;
  public int ObservedChanges {get;internal set;}
  public int SlowChanges {get;private set;}
  public int LongChanges {get;private set;}
  public int ChangesAt150 {get;private set;}
  public double Peak,PeakTime,PeakAge;
  // Sum only the part of each interval that exceeds 100 ms. Unlike the
  // maximum this distinguishes a single late frame from repeated pauses.
  public double Excess100 {get;private set;}
  public double PeakReadHop {get;private set;}
  public int PeakReadRequests {get;private set;}
  double currentStart=-10;
  bool currentLong,current150;
  double lastBurst=-10;
  internal void Add(double end,double ms,double age,double compilation,double read,double queue,double readHop,int readCount){
   // The engine rounds t to 10 ms and chg to 1 ms. Several reports
   // for the same rate change can differ by up to 11 ms after subtraction.
   double start=end-age/1000;
   if(start>currentStart+0.012){
    currentStart=start;SlowChanges++;currentLong=current150=false;
   }
   Over50++;
   if(ms>Peak){
    Peak=ms;PeakTime=end;PeakAge=age;
    PeakReadHop=readHop;PeakReadRequests=readCount;
   }
   if(ms<=100)return;
   Over100++;Excess100+=ms-100;
   if(!currentLong){LongChanges++;currentLong=true;}
   // Count each direction change once, including a frame exactly on the threshold.
   if(ms>=150&&!current150){ChangesAt150++;current150=true;}
   // Keep the conservative one-second separation for automatic advice.
   if(start-lastBurst>=1&&compilation<=25&&(read>25||queue>25)){
    lastBurst=start;WaitBursts++;
   }
  }
  public string Summary(string direction){
   return direction+"   > 50 ms   "+Over50+"   ·   > 100 ms   "+Over100+
    (Over50==0?"":"   ·   "+Peak.ToString("0.#")+" ms @ "+PeakTime.ToString("0.00")+" s   (+"+PeakAge.ToString("0")+" ms)");
  }
 }
 public readonly CutStats ToScene=new CutStats(),ToIce=new CutStats();
 // Count every requested change, even if it produced no HITCHWHY line.
 // FLIPRATE's clock has a different origin. Check its order only, and use
 // chg plus the WHYSUM boundaries to delimit the last observed change.
 sealed class CutCoverage {
  static readonly Regex FlipRx=new Regex(@"\ANHL27FLIPRATE: handle=1 rate=([01]) -> ([01]) at ([0-9]{1,10}(?:\.[0-9])?) s flips=([0-9]{1,12}) \(flips at rate ([01])\)\z");
  string rate="0";
  double flipTime=-1,flipCount=-1,lastEnd=-1,lastWindow=-1;
  double earliest=-1,latest=-1,stamp=-1;
  int slow;
  bool changed,requested,normalPlay,normalMenu,noGeneration;
  public bool Invalid;
  public bool Complete(string profile){
   // Without chg, use the next summary as an upper bound on the change.
   // Demand a further full second of verified frame coverage.
   if(Invalid||requested||latest<0||lastWindow-latest<1.011)return false;
   return profile==null?normalPlay&&normalMenu&&noGeneration:
    profile.Contains(" 60 FPS ")&&profile.EndsWith(" FG=0",StringComparison.Ordinal);
  }
  public void Environment(string line){
   if(line=="NHL27ENV KYTY_PLAY_VBLANK_HZ=0")normalPlay=true;
   else if(line=="NHL27ENV KYTY_MENU_VBLANK_HZ=0")normalMenu=true;
   else if(line=="NHL27ENV KYTY_DLSSG=0")noGeneration=true;
   else if(line.StartsWith("NHL27ENV KYTY_PLAY_VBLANK_HZ=",StringComparison.Ordinal)||
           line.StartsWith("NHL27ENV KYTY_MENU_VBLANK_HZ=",StringComparison.Ordinal)||
           line.StartsWith("NHL27ENV KYTY_DLSSG=",StringComparison.Ordinal)||
           line.StartsWith("NHL27ENV KYTY_FORCE_FLIP_RATE=",StringComparison.Ordinal))Invalid=true;
  }
  public void Flip(string line,SessionInfo info){
   // Optional verbose requests are followed by a full record on a change.
   if(Invalid)return;
   if(line=="NHL27FLIPRATE: handle=1 rate=0"||line=="NHL27FLIPRATE: handle=1 rate=1"){
    requested|=!line.EndsWith(rate,StringComparison.Ordinal);return;
   }
   requested=false;
   var m=FlipRx.Match(line);
   if(!m.Success||m.Groups[1].Value!=rate||m.Groups[2].Value==rate||m.Groups[2].Value!=m.Groups[5].Value||
      Number(m.Groups[3])<flipTime||Number(m.Groups[4])<flipCount){Invalid=true;return;}
   rate=m.Groups[2].Value;flipTime=Number(m.Groups[3]);flipCount=Number(m.Groups[4]);
   earliest=lastEnd;latest=stamp=-1;changed=true;
   if(info.firstPlayEnd>=0)(rate=="1"?info.ToScene:info.ToIce).ObservedChanges++;
  }
  public void Hitch(string line,Match m,double ms){
   if(Invalid)return;
   double end=Number(m.Groups[1]);
   if(m.Groups[3].Value!=rate||ms<=0||end<=lastEnd||ms>(end-lastEnd+0.011)*1000){Invalid=true;return;}
   lastEnd=end;slow++;
   if(!m.Groups[4].Success){
    // chg is omitted after five seconds, never during the scored second.
    if(line.Contains(" chg=")||(flipTime>=0&&end-earliest<4.989))Invalid=true;
    return;
   }
   double age=Number(m.Groups[4]),start=end-age/1000;
   if(flipTime<0||age>5000||start<earliest-0.011||(latest>=0&&start>latest+0.011)||
      (stamp>=0&&Math.Abs(start-stamp)>0.012)){Invalid=true;return;}
   if(stamp<0)stamp=latest=start;
  }
  public void Window(Match m,double end,double span){
   if(Invalid)return;
   // The engine emits all slow frames before the matching summary.
   double ms=Number(m.Groups[6]),frames=Number(m.Groups[3]);
   if(ms<4500||end<lastEnd||end<=lastWindow||Math.Abs(span*1000-ms)>=20||
      (lastWindow>=0&&Math.Abs(end-lastWindow-ms/1000)>0.020)||
      m.Groups[4].Value!=rate||(!changed&&m.Groups[5].Value=="1")||
      frames<=0||frames<slow||Number(m.Groups["slow"])!=slow){Invalid=true;return;}
   if(changed&&latest<0)latest=end;
   lastWindow=lastEnd=end;slow=0;changed=false;
  }
 }
 readonly CutCoverage cuts=new CutCoverage();
 public double? ExcessPerChange(CutStats direction){
  if(!cuts.Complete(ProfileUsed)||Truncated||HasFault||ExitCode!="0x00000000"||ScenesUnlocked||Resizes!=0||
     (direction!=ToScene&&direction!=ToIce)||direction.ObservedChanges==0)return null;
  return direction.Excess100/direction.ObservedChanges;
 }
 public int SlowChanges {get{return ToScene.SlowChanges+ToIce.SlowChanges;}}
 public int LongChanges {get{return ToScene.LongChanges+ToIce.LongChanges;}}
 // Faceoff reports interval totals for transfers of at least 2 MiB.
 // Preserve separate totals if a diagnostic run alternates paths.
 public sealed class ImageTransfers {
  public long Count {get;private set;}
  public double MiB {get;private set;}
  public double Milliseconds {get;private set;}
  public double MsPerGiB {get{return MiB>0?Milliseconds*1024/MiB:0;}}
  internal void Add(int count,double mib,double ms){
   if(count<=0||mib<2*count||ms<=0)return;
   Count+=count;MiB+=mib;Milliseconds+=ms;
  }
 }
 public readonly ImageTransfers SoloCopies=new ImageTransfers(),SharedCopies=new ImageTransfers();
 static readonly Regex CopyLine=new Regex(@"^NHL27COPY: helpers=([0-6]) alone n=(\d{1,7}) MiB=(\d{1,9}(?:\.\d{1,3})?) ms=(\d{1,9}(?:\.\d{1,3})?) shared n=(\d{1,7}) MiB=(\d{1,9}(?:\.\d{1,3})?) ms=(\d{1,9}(?:\.\d{1,3})?)$");
 void ReadCopies(string line){
  var m=CopyLine.Match(line);
  if(!m.Success)return;
  SoloCopies.Add((int)Number(m.Groups[2]),Number(m.Groups[3]),Number(m.Groups[4]));
  if(m.Groups[1].Value!="0")SharedCopies.Add((int)Number(m.Groups[5]),Number(m.Groups[6]),Number(m.Groups[7]));
 }
 public string CutSummary {get{return ChangeOver50==0?"":ToScene.Summary("→ 30 FPS")+"\r\n"+ToIce.Summary(ProfileUsed!=null&&ProfileUsed.Contains(" 60 FPS ")?"→ 60 FPS":"→ rate 0");}}
 public bool? SceneReview {get{
  if(Truncated||HasFault||GameScale||ExitCode!="0x00000000"||ScenesUnlocked||Reduced||Resizes!=0||Deficits!=0||
     ProfileUsed!="Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0"||
     UHDWindows!=Turns||UHDWindows<18||UHDSeconds<90)return null;
  if(ToScene.WaitBursts>=3)return true;
  // One hitch cannot trigger a reduction. It also cannot prove that
  // a previous reduction is safe to undo, in either direction.
  if(ToScene.ChangesAt150>0||ToIce.ChangesAt150>0)return null;
  // Mixed reports can include the initial menu and returns to the ice.
  // Only a complete trace with three entries after play can show recovery.
  if(TransitionPairs<3||ToScene.ObservedChanges<3||!ExcessPerChange(ToScene).HasValue)return null;
  return false;
 }}
 public bool RepeatedSceneWaits {get{return SceneReview==true;}}
 public bool OfferLight(Setup current,Card card){
  return RepeatedSceneWaits&&Setup.OffersReplay4K(card)&&current.Height==2160&&current.Upscale=="FSR 2"&&
   current.Ratio>Setup.CareerLightScale/100.0&&CareerScale!="60%"&&(Applied<0||Applied>0.9001);
 }
 public string CareerScale {get;private set;}
 public int ShortSamples,ShortBelow30;
 public double ShortMin,ShortMinTime;
 double lastShort=-1;
 // FPS ticks are sampled approximately once a second by the engine.
 // Keep transitions and menus here, independent of the clean 5 s windows.
 void ShortWindow(double t,double fps){
  if(firstPlayEnd<0||t<firstPlayEnd+1||t<=lastShort||fps<0||fps>159)return;
  lastShort=t;
  if(ShortSamples++==0||fps<ShortMin){ShortMin=fps;ShortMinTime=t;}
  if(fps<30)ShortBelow30++;
 }
 public double SceneMinFps,ChangePeak;
 // A multi-second stall can precede the first shift. Keep it separate
 // from the cut and action filters, and never infer a specific cutscene.
 public sealed class SceneStalls {
  public int Count,Early,LongPipeline;
  public double Total,Peak,PeakEnd,PipelineAtPeak;
  public string PeakPipelineText {get{return PipelineAtPeak>=0?PipelineAtPeak.ToString("0.#")+" ms":"—";}}
  double lastEnd=-1;
  internal void Add(double end,double ms,double pipeline,bool early){
   if(ms<1000||end<=lastEnd||end*1000+11<ms)return;
   lastEnd=end;
   Count++;Total+=ms;
   if(early)Early++;
   if(pipeline>=1000)LongPipeline++;
   if(ms>Peak){Peak=ms;PeakEnd=end;PipelineAtPeak=pipeline;}
  }
 }
 public readonly SceneStalls Stalls=new SceneStalls();
 // Include brief compilation stalls and both requested frame rates. These
 // are overlapping timings reported by the renderer, not elapsed play time.
 public int PipelinePauses {get;private set;}
 public int EarlyPipelinePauses {get;private set;}
 public double PipelinePauseMs {get;private set;}
 double lastPipelinePause=-1;
 bool timedHitch;
 public double FirstUsePeakAfterPlay {get;private set;}
 public string PipelineSummary {get{
  if(!timedHitch||Truncated||firstPlayEnd<0)return "";
  return "Intervalli con pipeline oltre 100 ms   "+PipelinePauses+
   (PipelinePauses==0?"":"   ·   "+PipelinePauseMs.ToString("0.#")+" ms\nPrima del primo tratto di azione   "+EarlyPipelinePauses)+
   (FirstUsePeakAfterPlay<=100?"":"\nPrimo uso più lento dopo l’inizio della partita   "+FirstUsePeakAfterPlay.ToString("0.#")+" ms"+
    (CachedThisRun<0||Stalls.Count!=0?"":"\nNuove pipeline memorizzate    "+CachedThisRun));
 }}
 public int CachedThisRun=-1;
 static readonly Regex StoreProgress=new Regex(@"^NHL27PIPESTORE prebuilt=\d{1,8} used=\d{1,8} rebuilt=\d{1,8} first_use=(\d{1,8}) stored=(\d{1,8})(?:\s|$)");
 public string StallSummary { get {
  if(Stalls.Count==0)return "";
  return "Pause ≥ 1 s a 30 FPS richiesti    "+Stalls.Count+"    ·    "+(Stalls.Total/1000).ToString("0.00")+" s"+
    (!Truncated&&firstPlayEnd>=0?"\nPrima del primo tratto di azione    "+Stalls.Early:"")+
    "\nPicco    "+Stalls.Peak.ToString("0.#")+" ms @ "+Stalls.PeakEnd.ToString("0.00")+" s"+
    "\nPipeline durante il picco    "+Stalls.PeakPipelineText+
    "\nPause con almeno 1 s di pipeline    "+Stalls.LongPipeline+
    (CachedThisRun<0?"":"\nNuove pipeline memorizzate    "+CachedThisRun);
 }}
 bool menuBeforePlay;
 double firstPlayEnd=-1,lastTimedWindow=-1,lastChangeHitch=-1;
 public sealed class HitchCounts {
  public int Pipeline,Reads,Queue;
  public bool Any {get{return Pipeline>0||Reads>0||Queue>0;}}
 }
 public readonly HitchCounts PlayHitches=new HitchCounts(),SceneHitches=new HitchCounts(),ChangeHitches=new HitchCounts();
 public string XessFormat {get; private set;}
 public bool XessPresented {get; private set;}
 static readonly Regex XessCreated=new Regex(@"^NHL27XESS status=created provider=[0-9.]{1,16} render=(\d{3,5}x\d{3,5}) display=(\d{3,5}x\d{3,5}) quality=(UltraQualityPlus|UltraQuality|Quality|Balanced|Performance|UltraPerformance|AA)(?:\s|$)");
 static readonly Regex Present=new Regex(@"^NHL27PRESENT window=(\d+x\d+) source=(\d+x\d+) image=(\d+x\d+)");
 static readonly Regex Upscaling=new Regex(@"^NHL27(FSR4|XESS|DLSS) status=(failed|presented|created|dispatched|unsupported|rejected)");
 static readonly Regex Source=new Regex(@" provider=(.{1,120}?) render=\d+x\d+ display=");
 static readonly Regex FG=new Regex(@"^NHL27FG: stats .*?\bmulti=(\d+)");
 static readonly Regex Rate=new Regex(@"^NHL27WHYSUM t=([0-9]{1,10}(?:\.[0-9]{1,3})?) win=([0-9]{1,6}(?:\.[0-9]{1,3})?) frames=([0-9]{1,8}) slow=(?<slow>[0-9]{1,8}) rate=([012]) mixed=([01])(?: dt=([0-9]{1,8}))?(?:\s|$)");
 static readonly Regex Tick=new Regex(@"^NHL27FPS t=([0-9]{1,10}) frame=[0-9]{1,12} fps=([0-9]{1,3}(?:\.[0-9]{1,3})?)(?:\s|$)");
 static readonly Regex PeakRx=new Regex(@"^NHL27FRAMETIME t=([\d.]+) .*?max=([\d.]+)ms .*?over50=(\d+)");
 static readonly Regex Pipeline=new Regex(@"^NHL27PIPEFIRST .*? ms=([0-9]{1,8}(?:\.[0-9]{1,4})?)(?:\s|$)");
 static readonly Regex Hitch=new Regex(@"^NHL27HITCHWHY t=([0-9]{1,10}(?:\.[0-9]{1,3})?) dt=([0-9]{1,9}(?:\.[0-9]{1,3})?)ms(?: rate=([012])(?: chg=([0-9]{1,4}))?)?(?:\s|$)");
 void SceneWindow(Match m){
  if(!m.Groups[6].Success||m.Groups[5].Value!="0"||changeInWindow)return;
  double end=Number(m.Groups[1]),win=Number(m.Groups[2]),count=Number(m.Groups[3]),ms=Number(m.Groups[6]);
  // Use dt in milliseconds. The two-decimal win is only a cross-check.
  // Gameplay can run at 120/144. The scene override only targets 60.
  int ceiling=m.Groups[4].Value=="0"?159:66;
  if(end<=lastTimedWindow||ms<4500||ms>5500||Math.Abs(win*1000-ms)>=20||
     end*1000+10<ms||count<=0||count*1000>ms*ceiling)return;
  lastTimedWindow=end;
  if(m.Groups[4].Value=="0"){
   if(menuBeforePlay&&firstPlayEnd<0)firstPlayEnd=end;
  }else if(m.Groups[4].Value=="1"){
   menuBeforePlay=true;
   if(firstPlayEnd<0||end-ms/1000.0<firstPlayEnd-0.011)return;
   double fps=count*1000.0/ms;
   if(fps<30)SceneBelow30++;
   if(SceneMinWindows++==0||fps<SceneMinFps)SceneMinFps=fps;
  }
 }
 // A timing is a scalar or a+b+c/count/peak. Count each category at most
 // once per frame. The categories can overlap, so they are never added.
 static readonly Regex WaitField=new Regex(@" (d_pipe|g_read|q_wait|d_cwait|d_compile|g_compile)=(\d+(?:\.\d+)?)(?:\+(\d+(?:\.\d+)?)\+(\d+(?:\.\d+)?)/(\d+)/\d+(?:\.\d+)?)?(?= |$)");
 void ReadHitch(string line,Match header){
  double dt=Number(header.Groups[2]);
  cuts.Hitch(line,header,dt);
  if(dt<=50&&line.IndexOf(" d_pipe=",StringComparison.Ordinal)<0)return;
  double pipe=0,compile=0,read=0,queue=0,readHop=0;int readCount=0;bool hasPipe=false;
  foreach(Match field in WaitField.Matches(line)){
   double ms=Number(field.Groups[2])+Number(field.Groups[3])+Number(field.Groups[4]);
   if(double.IsInfinity(ms))continue;
   switch(field.Groups[1].Value){
    case "d_pipe":pipe=ms;hasPipe=true;break;
    // Compilation and waiting on a worker can overlap. A long wait in
    // either category excludes this frame from the scale decision only.
    case "d_cwait":case "d_compile":case "g_compile":compile=Math.Max(compile,ms);break;
    case "g_read":
     read=ms;
     // g_read includes writes. Only the third subfield is the time
     // waiting for work on the draw thread. Do not add queue time to it.
     if(!int.TryParse(field.Groups[5].Value,NumberStyles.None,CultureInfo.InvariantCulture,out readCount))readCount=0;
     readHop=readCount>0?Number(field.Groups[4]):0;
     break;
    case "q_wait":queue=ms;break;
   }
  }
  if(pipe>PipeMs){PipeMs=pipe;HitchMs=dt;HitchTime=Number(header.Groups[1]);}
  // HITCHWHY reports the requested rate even with the flip override.
  // Unlike the five-second action samples, this includes transitions.
  if(dt<=50)return;
  string rate=header.Groups[3].Value;
  var counts=rate=="1"?SceneHitches:rate=="0"&&seenMenu?PlayHitches:null;
  if(counts==null)return;
  double end=Number(header.Groups[1]);
  if(seenMenu&&end*1000+11>=dt){
   timedHitch=true;
   if(dt>100&&pipe>100&&end>lastPipelinePause){
    lastPipelinePause=end;PipelinePauses++;PipelinePauseMs+=pipe;
    if(firstPlayEnd<0)EarlyPipelinePauses++;
   }
  }
  if(rate=="1"&&seenMenu)Stalls.Add(end,dt,hasPipe?pipe:-1,firstPlayEnd<0);
  if(rate=="0")gaps.Add(end,dt);
  // chg is the age in ms of the last requested-rate change at the
  // end of the gap. A frame can start before that change. Count the
  // first second only, without comparing the two log clock origins.
  if(firstPlayEnd>=0&&header.Groups[4].Success&&end>lastChangeHitch&&
     end>lastTimedWindow&&dt<=(end-firstPlayEnd+0.011)*1000){
   double age=Number(header.Groups[4]);
   if(age<=1000&&end-age/1000.0>=firstPlayEnd-0.011){
    lastChangeHitch=end;ChangeOver50++;
    if(dt>100)ChangeOver100++;
    ChangePeak=Math.Max(ChangePeak,dt);
    (rate=="1"?ToScene:ToIce).Add(end,dt,age,Math.Max(pipe,compile),read,queue,readHop,readCount);
    CountWaits(ChangeHitches,pipe,read,queue);
   }
  }
  CountWaits(counts,pipe,read,queue);
 }
 static void CountWaits(HitchCounts counts,double pipe,double read,double queue){
  if(pipe>25)counts.Pipeline++;
  if(read>25)counts.Reads++;
  if(queue>25)counts.Queue++;
 }
 static readonly Regex Memory=new Regex(@"^NHL27MEM t=[\d.]+ vram_used_mb=(\d+) budget_mb=(\d+)");
 static readonly Regex Cache=new Regex(@"^Pipeline store: (\d+) stored; built (\d+) in .*?; (\d+) were built already, (?<missing>\d+) without their programs, (\d+) failed(?:, (?<limit>\d+) past the time limit)?");
 internal const string EmptyPipelineStore="Pipeline store: 0 pipelines stored, none built at start-up";
 // Keep raw counters for older logs. Startup status and automatic tuning
 // require a complete report whose categories account for every entry.
 static readonly Regex StartupStore=new Regex(@"^Pipeline store: ([0-9]{1,8}) stored; built ([0-9]{1,8}) in [0-9.]{1,12}s after [0-9.]{1,12}s for the programs(?: \(not all compiled\))?; ([0-9]{1,8}) were built already, ([0-9]{1,8}) without their programs, ([0-9]{1,8}) failed, ([0-9]{1,8}) past the time limit, [0-9]{1,5} threads$");
 internal static bool PipelineCounts(string line,out int total,out int done,out int missing){
  total=done=missing=0;
  if(line.Length>=320)return false;
  var m=StartupStore.Match(line);
  if(!m.Success)return false;
  total=int.Parse(m.Groups[1].Value);
  done=int.Parse(m.Groups[2].Value)+int.Parse(m.Groups[3].Value);
  missing=int.Parse(m.Groups[4].Value);
  return total>0&&done+missing+int.Parse(m.Groups[5].Value)+int.Parse(m.Groups[6].Value)==total;
 }
 internal static bool NeedsPipelineRebuild(string line){
  int total,done,missing;
  return PipelineCounts(line,out total,out done,out missing)&&done==0;
 }
 static double Number(Group g){double v;return double.TryParse(g.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsInfinity(v)?v:0;}
 void Pair(){
  // The frame report may arrive on either side of the timing summary.
  if(windowTime<0||frameTime<0||Math.Abs(windowTime-frameTime)>1)return;
  if(action&&gaps.HasActionTiming){
   double actionMax=gaps.MixedTiming?gaps.Peak:Math.Max(frameMax,gaps.Peak);
   int actionLate=gaps.MixedTiming?0:late;
   Paired++;ActionPeak=Math.Max(ActionPeak,actionMax);
   ActionOver50=gaps.Record(actionLate);
   if(pending!=null){pending.Peak=actionMax;pending.Over50=Math.Max(actionLate,gaps.Count);}
  }
  pending=null;
  // A rate change can cross the boundary between the two reports.
  // Keep both frame peaks, but count recovery evidence only in the mixed summary.
  if(transition)TransitionPairs++;
  if(transition||action&&gaps.MixedTiming){
   TransitionPeak=Math.Max(TransitionPeak,frameMax);
   TransitionOver50+=late;
  }
  windowTime=frameTime=-100;
 }
 static readonly Regex ExitRx=new Regex(@"^Launcher exit=0[xX]([0-9A-Fa-f]{8})\s*$");
 static readonly Regex AccessRx=new Regex(@"\bcode\s*[:=]\s*(?:0xC0000005|C0000005|3221225477|-1073741819)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex FatalRx=new Regex(@"\bfatal(?:\s+error\b|\s*:)|\[fatal\]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 // Live monitoring and log replay use the same markers. A successful process
 // exit does not clear an error already reported by the engine.
 public static bool FaultLine(string line){return ReadFault(line,null);}
 static bool ReadFault(string line,SessionInfo session){
  if(String.IsNullOrEmpty(line))return false;
  const StringComparison ci=StringComparison.OrdinalIgnoreCase;
  string exit="";
  if(line.StartsWith("Launcher exit=",StringComparison.Ordinal)){
   var m=ExitRx.Match(line);
   if(m.Success)exit="0x"+m.Groups[1].Value.ToUpperInvariant();
  }
  bool host=line.IndexOf("Unhandled host exception:",ci)>=0;
  bool access=exit=="0xC0000005"||((host||line.IndexOf("exception code",ci)>=0)&&AccessRx.IsMatch(line));
  bool broken=line.IndexOf("broken data",ci)>=0||line.IndexOf("696f507075786966 202928737265746e 65746e756f636e65 6b6f726220646572",ci)>=0;
  bool lost=line.IndexOf("VK_ERROR_DEVICE_LOST",ci)>=0||line.IndexOf("vk::DeviceLostError",ci)>=0;
  bool fatal=line.IndexOf("fatal",ci)>=0&&FatalRx.IsMatch(line);
  if(session!=null){
   if(exit!="")session.ExitCode=exit;
   session.hostException|=host;
   session.DeviceLost|=lost;
   session.FatalError|=fatal;
   session.BrokenResource|=broken;
   session.AccessViolation|=access;
   if(access&&host&&IsFinishFault(line))session.seenFinishSite=true;
   if(host||line[0]=='-'||line[0]=='t'||line[0]=='S')session.ReadTrace(line,host);
   if(access&&host&&line.IndexOf("pc=0x00000009200042cb access=1 address=0x00000010241d0000",ci)>=0)session.seenLoadingSite=true;
   if(lost)session.Issue="Vulkan ha perso il dispositivo.";
   else if(access&&!session.DeviceLost)session.Issue="Accesso alla memoria non valido    ·    0xC0000005";
   else if(session.Issue==""){
    if(broken)session.Issue="Risorsa danneggiata";
    else if(fatal)session.Issue="Errore fatale del motore.";
    else if(host)session.Issue="Eccezione nel processo. Conserva il registro.";
   }
  }
  return host||access||broken||lost||fatal||(exit!=""&&exit!="0x00000000");
 }
 public void Line(string line){
  if(String.IsNullOrEmpty(line))return;
  if((line[0]=='L'||line[0]=='G'||line[0]=='S')&&CleanupLine(line)){ReadCleanup(line);return;}
  if(line.StartsWith("NHL27COPY: helpers=",StringComparison.Ordinal)){ReadCopies(line);return;}
  if(line=="Launcher stop=requested")StopRequested=true;
  ReadFault(line,this);
  if(line[0]=='L'||line==CpuSetClear||line.StartsWith(CpuSetPrefix,StringComparison.Ordinal)||line.StartsWith("NHL27ENV ",StringComparison.Ordinal)||line.StartsWith("NHL27LATEFLIP:",StringComparison.Ordinal))ReadPresentation(line);
  if(line=="Launcher save_backup=created"||line=="Launcher save_backup=current"||line=="Launcher save_backup=empty"||
     line=="Launcher save_backup=skipped"||line=="Launcher save_backup=failed")BackupState=line.Substring("Launcher save_backup=".Length);
  if(line=="Launcher career=created"||line=="Launcher career=changed"||line=="Launcher career=unchanged"||line=="Launcher career=unknown")
   CareerStatus=line.Substring("Launcher career=".Length);
  if(line=="Launcher career_scale=60")CareerScale="60%";
  if(line=="Launcher career_scale=quality")CareerScale="66.7%";
  if(capturedEngine==null&&(line=="Launcher engine="+Core.FaceoffName||line=="Launcher engine=Faceoff 0.70.1"||line=="Launcher engine=Faceoff 0.60.1"||line=="Launcher engine=duy64 290"))
   capturedEngine=line.Substring("Launcher engine=".Length);
  if(line=="Launcher resolution_scale=game")GameScale=true;
  if(line.StartsWith("Launcher profile=",StringComparison.Ordinal)){
   if(ProfileUsed==null&&ProfileRx.IsMatch(line))ProfileUsed=line.Substring("Launcher profile=".Length);
   else cuts.Invalid=true;
  }
  if(line.StartsWith("NHL27ENV KYTY_",StringComparison.Ordinal))cuts.Environment(line);
  if(line.IndexOf("000000000020d044",StringComparison.OrdinalIgnoreCase)>=0)seenLoadingSize=true;
  Match m;
  if(!line.StartsWith("NHL27",StringComparison.Ordinal)){
   if(line.StartsWith("Launcher desktop=",StringComparison.Ordinal)&&(m=DisplayRx.Match(line)).Success){Desktop=m.Groups[1].Value;DesktopHz=m.Groups[2].Value;}
   else if(line==EmptyPipelineStore)Stored=Built=Already=MissingPrograms=Failed=PastLimit=0;
   else if(line.StartsWith("Pipeline store:",StringComparison.Ordinal)&&(m=Cache.Match(line)).Success){
    Stored=(int)Number(m.Groups[1]);Built=(int)Number(m.Groups[2]);Already=(int)Number(m.Groups[3]);Failed=(int)Number(m.Groups[4]);
    MissingPrograms=(int)Number(m.Groups["missing"]);PastLimit=(int)Number(m.Groups["limit"]);
   }
   return;
  }
  // Most lines are unrelated to these anchored patterns. Keep fault checks
  // above the fast paths and invalidate malformed timing records below.
  if(line.StartsWith("NHL27RES: applied scale ",StringComparison.Ordinal)&&(m=ScaleRx.Match(line)).Success)Applied=Number(m.Groups[1]);
  else if(line.StartsWith("NHL27FSR version=1 status=RCAS ",StringComparison.Ordinal)&&(m=RCASRx.Match(line)).Success)RCAS=Number(m.Groups[1]);
  else if(line.StartsWith("NHL27FSR version=1 status=fallback"))RCAS=-1;
  else if(line.StartsWith("NHL27FLIPRATE",StringComparison.Ordinal)){
   cuts.Flip(line,this);gaps.Flip(line);
   if(!line.StartsWith("NHL27FLIPRATE:")||!line.Contains("rate=0 -> 1"))return;
   seenMenu=true;ScenesUnlocked|=line.Contains("(flips at rate 0)");
   if(line=="NHL27FLIPRATE: handle=1 rate=0 -> 1"||line.StartsWith("NHL27FLIPRATE: handle=1 rate=0 -> 1 ",StringComparison.Ordinal))menuBeforePlay=true;
  }
  else if(line.StartsWith("NHL27WHYSUM t=",StringComparison.Ordinal)&&(m=Rate.Match(line)).Success){
   double end=Number(m.Groups[1]),duration=Number(m.Groups[2]);
   cuts.Window(m,end,duration);
   if(end<=windowTime||duration<=0)return;
   // win is rounded to hundredths of a second. Prefer the matching
   // millisecond clock without dropping long windows containing stalls.
   if(m.Groups[6].Success){
    double ms=Number(m.Groups[6]);
    if(ms<=0||Math.Abs(duration*1000-ms)>=20)return;
    duration=ms/1000.0;
   }
   SceneWindow(m);
   windowTime=end;gaps.Window(windowTime,duration);
   bool play=m.Groups[4].Value=="0",mixed=m.Groups[5].Value!="0";
   if(!play)seenMenu=true;
   transition=seenMenu&&mixed;
   action=seenMenu&&play&&!mixed;
   pending=null;
   if(action){
    double span=duration,count=Number(m.Groups[3]);
    Seconds+=span;Frames+=count;Turns++;
    // Use full action intervals, including stalls. Keep the time of each
    // interval so bench time is not presented as continuous play.
    pending=new ActionSample{End=windowTime,Duration=span,Fps=count/span};
    RecentAction.Enqueue(pending);if(RecentAction.Count>60)RecentAction.Dequeue();
    if(changeInWindow||FrameSize=="")UnknownWindows++;
    else if(uhdImage){UHDWindows++;UHDSeconds+=span;UHDFrames+=count;}
    else SmallWindows++;
   }
   else if(mixed)Mixed++;else if(!seenMenu)Startup++;else{
    Other++;
    double span=duration,count=Number(m.Groups[3]);
    if(m.Groups[4].Value=="1"&&span>=4.5&&span<=5.5&&count>0&&count<=66*span){
     SceneSeconds+=span;SceneFrames+=count;
    }
   }
   changeInWindow=false;Pair();
  }else if(line.StartsWith("NHL27FPS t=",StringComparison.Ordinal)&&(m=Tick.Match(line)).Success){
   LastFps=Number(m.Groups[2]);ShortWindow(Number(m.Groups[1]),LastFps);Total+=LastFps;Samples++;Recent.Enqueue(LastFps);if(Recent.Count>60)Recent.Dequeue();
  }else if(line.StartsWith("NHL27FRAMETIME t=",StringComparison.Ordinal)&&(m=PeakRx.Match(line)).Success){
   gaps.FrameBoundary();frameTime=Number(m.Groups[1]);frameMax=Number(m.Groups[2]);late=(int)Number(m.Groups[3]);
   Peak=Math.Max(Peak,frameMax);Over50+=late;Pair();
  }else if(line.StartsWith("NHL27MEM t=",StringComparison.Ordinal)&&(m=Memory.Match(line)).Success){
   double budget=Number(m.Groups[2]);if(budget<=0)return;
   Used=Number(m.Groups[1]);Budget=budget;MaxVram=Math.Max(MaxVram,Used);MemSamples++;
   if(Used>Budget){Deficits++;Deficit=Math.Max(Deficit,Used-Budget);}
  }else if(line.StartsWith("NHL27HITCHWHY t=",StringComparison.Ordinal)&&(m=Hitch.Match(line)).Success){
   ReadHitch(line,m);
  }else if(line.StartsWith("NHL27HITCHWHY",StringComparison.Ordinal)||line.StartsWith("NHL27WHYSUM",StringComparison.Ordinal)){
   cuts.Invalid=true;
  }else if(line.StartsWith("NHL27PIPEFIRST ",StringComparison.Ordinal)&&(m=Pipeline.Match(line)).Success){
   double ms=Number(m.Groups[1]);
   Compile=Math.Max(Compile,ms);
   // First-use events carry no frame timestamp. Never infer a specific
   // menu or add their durations to the overlapping per-frame counters.
   if(firstPlayEnd>=0)FirstUsePeakAfterPlay=Math.Max(FirstUsePeakAfterPlay,ms);
  }
  else if(line.StartsWith("NHL27PIPESTORE ",StringComparison.Ordinal)&&(m=StoreProgress.Match(line)).Success){
   int stored=(int)Number(m.Groups[2]);
   if(stored<=Number(m.Groups[1]))CachedThisRun=Math.Max(CachedThisRun,stored);
  }
  else if(line.StartsWith("NHL27VIDEO: swapchain present mode ",StringComparison.Ordinal)&&(m=Swap.Match(line)).Success){
   Mode=m.Groups[1].Value;
   if(WindowSize!=""&&WindowSize!=m.Groups[2].Value){cuts.Invalid=true;changeInWindow=true;uhdImage=CenteredUhd=false;FrameSize="";SourceSize="";}
   WindowSize=m.Groups[2].Value;
  }
  else if(line.StartsWith("NHL27PRESENT window=",StringComparison.Ordinal)&&(m=Present.Match(line)).Success){
   string next="Sorgente "+m.Groups[2].Value+"  →  immagine "+m.Groups[3].Value+" nella finestra "+m.Groups[1].Value;
   bool uhd=IsUhdImage(line);
   if(InitialRoute==""){
    InitialRoute=next;
    if(windowTime>=0)changeInWindow=true;
   }else if(Route!=next||uhdImage!=uhd){Resizes++;changeInWindow=true;}
   uhdImage=uhd;CenteredUhd=uhd&&m.Groups[1].Value!="3840x2160";
   WindowSize=m.Groups[1].Value;SourceSize=m.Groups[2].Value;FrameSize=m.Groups[3].Value;
   Route=next;Reduced=m.Groups[2].Value!=m.Groups[3].Value;
  }else if((line.StartsWith("NHL27FSR4 status=",StringComparison.Ordinal)||
            line.StartsWith("NHL27XESS status=",StringComparison.Ordinal)||
            line.StartsWith("NHL27DLSS status=",StringComparison.Ordinal))&&(m=Upscaling.Match(line)).Success){
   string name=m.Groups[1].Value.Replace("XESS","XeSS").Replace("FSR4","FSR"),status=m.Groups[2].Value;
   if(name=="XeSS"){
    if(status=="created"){
     XessPresented=false;
     var info=XessCreated.Match(line);
     XessFormat=info.Success?"XeSS "+info.Groups[3].Value+"   "+info.Groups[1].Value+" → "+info.Groups[2].Value:null;
    }else if(status=="presented")XessPresented=true;
    else if(status!="dispatched")XessPresented=false;
   }
   if(name=="FSR"&&status=="created"){var src=Source.Match(line);Provider=src.Success?src.Groups[1].Value:"";}
   if(status=="presented")Status=name+" ha presentato fotogrammi."+(name=="FSR"&&Provider!=""?" Provider "+Provider+".":"");
   else if(status=="failed"||status=="rejected"||status=="unsupported")Status=name+" non riuscito. Controlla il registro.";
   else if(Status==""||status=="created")Status=name+" inizializzato, uscita da confermare.";
  }else if(line.StartsWith("NHL27FG:")){
   if(line.Contains("frame generation off for this session"))Generation="Generazione disattivata.";
   else if(line.StartsWith("NHL27FG: stats ",StringComparison.Ordinal)&&(m=FG.Match(line)).Success&&Number(m.Groups[1])>0&&Generation=="")Generation="DLSS FG ha presentato più fotogrammi.";
  }
 }
 public string Surface {get{
  if(Turns==0)return HasFault?"Uscita prima di rilevare azione":"In attesa di azione";
  if(UHDWindows==0)return UnknownWindows==Turns?"Formato non rilevato":"Nessun tratto 4K confermato";
  return (UHDWindows==Turns?"":"Parziale    ·    ")+UHDSeconds.ToString("0.#")+" s con immagine 4K    ·    "+(UHDFrames/UHDSeconds).ToString("0.00")+" FPS interni";
 }}
 public string Report {get{return Seconds>0?(Frames/Seconds).ToString("0.0")+" FPS interni   ·   "+Seconds.ToString("0")+" s a ritmo di gioco":Samples>0?(Total/Samples).ToString("0.0")+" FPS interni   ·   "+Samples+" campioni, inclusi i menu":"Dati FPS non disponibili";}}
 public string Detail { get {
  string a=Issue!=""?Issue:Status!=""?Status:Filters!=""?Filters:Compile>=100?"Compilazione massima "+Compile.ToString("0")+" ms. Mantieni la cache.":"Dati interni, senza fotogrammi generati dal driver.";
  return (Route==""?"":Route+"\n")+a+(Peak>0?"   ·   "+Over50+" intervalli oltre 50 ms, caricamenti inclusi.":"");
 }}
}
}
