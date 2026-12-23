using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
namespace Rink {
public class SessionInfo {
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
 public bool HasFault {get{return DeviceLost||FatalError||BrokenResource||AccessViolation||Issue!=""||(ExitCode!=""&&ExitCode!="0x00000000");}}
 bool seenLoadingSite,seenLoadingSize;
 public bool RepeatedLoadingFault { get {return AccessViolation&&seenLoadingSite&&seenLoadingSize;} }
 public double Applied=-1,RCAS=-1;
 public string Filters{get{
  var a=Applied>=0?"Scala motore "+Applied.ToString("0.####"):"";
  if(RCAS>=0)a+=(a==""?"":"   ·   ")+"RCAS "+(100*RCAS).ToString("0.#")+"%";
  return a;
 }}
 static readonly Regex ScaleRx=new Regex(@"^NHL27RES: applied scale (\d+(?:\.\d+)?)\b");
 static readonly Regex RCASRx=new Regex(@"^NHL27FSR version=1 status=RCAS .+ sharpness=(\d+(?:\.\d+)?)\b");
 public string Desktop="",DesktopHz="";
 // Export only known tokens and dimensions. Never copy free text or session JSON.
 static readonly Regex ProfileRx=new Regex(@"\ALauncher profile=(Faceoff|duy64) (1080|1440|2160)p (Nativo|FSR 2|FSR 4|DLSS|XeSS) (60|120|144) FPS FIFO=(True|False) FG=([0-3])\z");
 public string ProfileUsed {get;private set;}
 public static string ProfileLine(Setup p){
  return "Launcher profile="+(p.Duy?"duy64":"Faceoff")+" "+p.Height+"p "+p.Upscale+" "+p.Fps+" FPS FIFO="+p.Fifo+" FG="+p.Gen;
 }
 static string SizeLabel(string text){return Regex.IsMatch(text??"",@"\A\d{3,5}x\d{3,5}\z")?text:"—";}
 public string SessionSummary {get{
  string mode=Mode=="Fifo"||Mode=="FifoRelaxed"||Mode=="FifoLatestReady"||Mode=="Mailbox"||Mode=="Immediate"?Mode:"—";
  return "Profilo all’avvio   "+(ProfileUsed??"n.d.")+
   "\r\nDesktop all’avvio   "+SizeLabel(Desktop)+" @ "+DesktopHz+" Hz   Sorgente "+SizeLabel(SourceSize)+"   Immagine "+SizeLabel(FrameSize)+"   Finestra "+SizeLabel(WindowSize)+"   "+mode+
   (XessPresented&&XessFormat!=null?"\r\n"+XessFormat:"")+
   "\r\nScala motore "+(Applied>0?Applied.ToString("0.####"):"—")+"   FPS interni "+(Seconds>0?(Frames/Seconds).ToString("0.00"):"—")+"   Azione "+Seconds.ToString("0.0")+" s";
 }}
 static readonly Regex DisplayRx=new Regex(@"^Launcher desktop=(\d{3,5}x\d{3,5}) hz=(\d{1,4})$");
 public string FrameSize="",SourceSize="",WindowSize="",Mode="";
 public int UHDWindows,SmallWindows,UnknownWindows;
 public double UHDFrames,UHDSeconds;
 bool changeInWindow;
 public bool CenteredUhd {get; private set;}
 internal static bool IsCenteredUhd(string line){return WideUhd.IsMatch(line);}
 static readonly Regex Swap=new Regex(@"^NHL27VIDEO: swapchain present mode (\w+) .*? (\d+x\d+)$");
 public double LastFps,Seconds,Frames,Total,Peak,ActionPeak,Compile,MaxVram,Used,Budget,Deficit,PipeMs,HitchMs,HitchTime;
 public int Stored=-1,Already,Built,Failed;
 public string Status="",Route="",InitialRoute="",Issue="",Provider="",Generation="",ExitCode="";
 bool seenMenu;
 double windowTime=-100,frameTime=-100,frameMax;
 int late;
 bool action,transition;
 public int TransitionPairs,TransitionOver50;
 public double TransitionPeak;
 public string XessFormat {get; private set;}
 public bool XessPresented {get; private set;}
 static readonly Regex XessCreated=new Regex(@"^NHL27XESS status=created provider=[0-9.]{1,16} render=(\d{3,5}x\d{3,5}) display=(\d{3,5}x\d{3,5}) quality=(UltraQualityPlus|UltraQuality|Quality|Balanced|Performance|UltraPerformance|AA)(?:\s|$)");
 static readonly Regex WideUhd=new Regex(@"^NHL27PRESENT window=7680x2160 source=3840x2160 image=3840x2160\+1920\+0 mode=keep-aspect-bars(?:\s|$)");
 static readonly Regex Present=new Regex(@"^NHL27PRESENT window=(\d+x\d+) source=(\d+x\d+) image=(\d+x\d+)");
 static readonly Regex Upscaling=new Regex(@"^NHL27(FSR4|XESS|DLSS) status=(failed|presented|created|dispatched|unsupported|rejected)");
 static readonly Regex Source=new Regex(@" provider=(.{1,120}?) render=\d+x\d+ display=");
 static readonly Regex FG=new Regex(@"^NHL27FG: stats .*?\bmulti=(\d+)");
 static readonly Regex Rate=new Regex(@"^NHL27WHYSUM t=([\d.]+) win=([\d.]+) frames=(\d+) slow=\d+ rate=(\d+) mixed=(\d+)");
 static readonly Regex Tick=new Regex(@"^NHL27FPS t=\d+ frame=\d+ fps=([\d.]+)");
 static readonly Regex PeakRx=new Regex(@"^NHL27FRAMETIME t=([\d.]+) .*?max=([\d.]+)ms .*?over50=(\d+)");
 static readonly Regex Pipeline=new Regex(@"^NHL27PIPEFIRST .*? ms=([\d.]+)");
 static readonly Regex Hitch=new Regex(@"^NHL27HITCHWHY t=([\d.]+) dt=([\d.]+)ms .*? d_pipe=([\d.]+)");
 static readonly Regex Memory=new Regex(@"^NHL27MEM t=[\d.]+ vram_used_mb=(\d+) budget_mb=(\d+)");
 static readonly Regex Cache=new Regex(@"^Pipeline store: (\d+) stored; built (\d+) in .*?; (\d+) were built already, \d+ without their programs, (\d+) failed");
 static double Number(Group g){double v;return double.TryParse(g.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsInfinity(v)?v:0;}
 void Pair(){
  // WHYSUM and FRAMETIME describe the same five seconds but may arrive in either order.
  if(windowTime<0||frameTime<0||Math.Abs(windowTime-frameTime)>1)return;
  if(action){Paired++;ActionPeak=Math.Max(ActionPeak,frameMax);ActionOver50+=late;}
  if(pending!=null){pending.Peak=frameMax;pending.Over50=late;pending=null;}
  if(transition){TransitionPairs++;TransitionPeak=Math.Max(TransitionPeak,frameMax);TransitionOver50+=late;}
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
   session.DeviceLost|=lost;
   session.FatalError|=fatal;
   session.BrokenResource|=broken;
   session.AccessViolation|=access;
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
  ReadFault(line,this);
  if(ProfileUsed==null&&ProfileRx.IsMatch(line))ProfileUsed=line.Substring("Launcher profile=".Length);
  if(line.IndexOf("000000000020d044",StringComparison.OrdinalIgnoreCase)>=0)seenLoadingSize=true;
  Match m;
  if(!line.StartsWith("NHL27",StringComparison.Ordinal)){
   if((m=DisplayRx.Match(line)).Success){Desktop=m.Groups[1].Value;DesktopHz=m.Groups[2].Value;}else if(line.StartsWith("Pipeline store:")&&(m=Cache.Match(line)).Success){
    Stored=(int)Number(m.Groups[1]);Built=(int)Number(m.Groups[2]);Already=(int)Number(m.Groups[3]);Failed=(int)Number(m.Groups[4]);
   }
   return;
  }
  if((m=ScaleRx.Match(line)).Success)Applied=Number(m.Groups[1]);
  else if((m=RCASRx.Match(line)).Success)RCAS=Number(m.Groups[1]);
  else if(line.StartsWith("NHL27FLIPRATE:")&&line.Contains("rate=0 -> 1"))seenMenu=true;
  else if((m=Rate.Match(line)).Success){
   windowTime=Number(m.Groups[1]);bool play=m.Groups[4].Value=="0",mixed=m.Groups[5].Value!="0";
   if(!play)seenMenu=true;
   transition=seenMenu&&mixed&&Number(m.Groups[2])>0;
   action=seenMenu&&play&&!mixed&&Number(m.Groups[2])>0;
   pending=null;
   if(action){
    double span=Number(m.Groups[2]);double count=Number(m.Groups[3]);
    Seconds+=span;Frames+=count;Turns++;
    // Use full action intervals, including stalls. Keep the time of each
    // interval so bench time is not presented as continuous play.
    pending=new ActionSample{End=windowTime,Duration=span,Fps=count/span};
    RecentAction.Enqueue(pending);if(RecentAction.Count>60)RecentAction.Dequeue();
    if(changeInWindow||FrameSize=="")UnknownWindows++;
    else if(FrameSize=="3840x2160"&&SourceSize=="3840x2160"&&(WindowSize=="3840x2160"||CenteredUhd)){UHDWindows++;UHDSeconds+=Number(m.Groups[2]);UHDFrames+=Number(m.Groups[3]);}
    else SmallWindows++;
   }
   else if(mixed)Mixed++;else if(!seenMenu)Startup++;else Other++;
   changeInWindow=false;Pair();
  }else if((m=Tick.Match(line)).Success){
   LastFps=Number(m.Groups[1]);Total+=LastFps;Samples++;Recent.Enqueue(LastFps);if(Recent.Count>60)Recent.Dequeue();
  }else if((m=PeakRx.Match(line)).Success){
   frameTime=Number(m.Groups[1]);frameMax=Number(m.Groups[2]);late=(int)Number(m.Groups[3]);
   Peak=Math.Max(Peak,frameMax);Over50+=late;Pair();
  }else if((m=Memory.Match(line)).Success){
   double budget=Number(m.Groups[2]);if(budget<=0)return;
   Used=Number(m.Groups[1]);Budget=budget;MaxVram=Math.Max(MaxVram,Used);MemSamples++;
   if(Used>Budget){Deficits++;Deficit=Math.Max(Deficit,Used-Budget);}
  }else if((m=Hitch.Match(line)).Success){
   if(Number(m.Groups[3])>PipeMs){PipeMs=Number(m.Groups[3]);HitchMs=Number(m.Groups[2]);HitchTime=Number(m.Groups[1]);}
  }else if((m=Pipeline.Match(line)).Success)Compile=Math.Max(Compile,Number(m.Groups[1]));
  else if((m=Swap.Match(line)).Success){
   Mode=m.Groups[1].Value;
   if(WindowSize!=""&&WindowSize!=m.Groups[2].Value){changeInWindow=true;CenteredUhd=false;FrameSize="";SourceSize="";}
   WindowSize=m.Groups[2].Value;
  }
  else if((m=Present.Match(line)).Success){
   string next="Sorgente "+m.Groups[2].Value+"  →  immagine "+m.Groups[3].Value+" nella finestra "+m.Groups[1].Value;
   bool wide=IsCenteredUhd(line);
   if(InitialRoute=="")InitialRoute=next;else if(Route!=next||CenteredUhd!=wide){Resizes++;changeInWindow=true;}
   CenteredUhd=wide;
   WindowSize=m.Groups[1].Value;SourceSize=m.Groups[2].Value;FrameSize=m.Groups[3].Value;
   Route=next;Reduced=m.Groups[2].Value!=m.Groups[3].Value;
  }else if((m=Upscaling.Match(line)).Success){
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
   else if((m=FG.Match(line)).Success&&Number(m.Groups[1])>0&&Generation=="")Generation="DLSS FG ha presentato più fotogrammi.";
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
