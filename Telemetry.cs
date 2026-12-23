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
 public readonly Queue<double> Recent=new Queue<double>();
 public bool Truncated,Reduced,BrokenResource,AccessViolation;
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
 static readonly Regex DisplayRx=new Regex(@"^Launcher desktop=(\d{3,5}x\d{3,5}) hz=(\d{1,4})$");
 public string FrameSize="",SourceSize="",WindowSize="",Mode="";
 public int UHDWindows,SmallWindows,UnknownWindows;
 public double UHDFrames,UHDSeconds;
 bool changeInWindow;
 static readonly Regex Swap=new Regex(@"^NHL27VIDEO: swapchain present mode (\w+) .*? (\d+x\d+)$");
 public double LastFps,Seconds,Frames,Total,Peak,ActionPeak,Compile,MaxVram,Used,Budget,Deficit,PipeMs,HitchMs,HitchTime;
 public int Stored=-1,Already,Built,Failed;
 public string Status="",Route="",InitialRoute="",Issue="",Provider="",Generation="",ExitCode="";
 bool seenMenu;
 double windowTime=-100,frameTime=-100,frameMax;
 int late;
 bool action;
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
  windowTime=frameTime=-100;
 }
 public void Line(string line){
  if(line.IndexOf("broken data",StringComparison.OrdinalIgnoreCase)>=0||line.Contains("696f507075786966 202928737265746e 65746e756f636e65 6b6f726220646572"))BrokenResource=true;
  if(line.Contains("Unhandled host exception:")&&line.Contains("code=3221225477")){
   AccessViolation=true;
   seenLoadingSite|=line.IndexOf("pc=0x00000009200042cb access=1 address=0x00000010241d0000",StringComparison.OrdinalIgnoreCase)>=0;
  }
  if(line.IndexOf("000000000020d044",StringComparison.OrdinalIgnoreCase)>=0)seenLoadingSize=true;
  if(line.Contains("VK_ERROR_DEVICE_LOST"))Issue="Vulkan ha perso il dispositivo.";
  else if(line.Contains("Unhandled host exception:")&&Issue=="")Issue="Eccezione nel processo. Conserva il registro.";
  Match m;
  if(!line.StartsWith("NHL27",StringComparison.Ordinal)){
   if((m=DisplayRx.Match(line)).Success){Desktop=m.Groups[1].Value;DesktopHz=m.Groups[2].Value;}else if(line.StartsWith("Pipeline store:")&&(m=Cache.Match(line)).Success){
    Stored=(int)Number(m.Groups[1]);Built=(int)Number(m.Groups[2]);Already=(int)Number(m.Groups[3]);Failed=(int)Number(m.Groups[4]);
   }else if(Regex.IsMatch(line,@"^Launcher exit=0x[0-9A-F]{8}$"))ExitCode=line.Substring(14);
   return;
  }
  if((m=ScaleRx.Match(line)).Success)Applied=Number(m.Groups[1]);
  else if((m=RCASRx.Match(line)).Success)RCAS=Number(m.Groups[1]);
  else if(line.StartsWith("NHL27FLIPRATE:")&&line.Contains("rate=0 -> 1"))seenMenu=true;
  else if((m=Rate.Match(line)).Success){
   windowTime=Number(m.Groups[1]);bool play=m.Groups[4].Value=="0",mixed=m.Groups[5].Value!="0";
   if(!play)seenMenu=true;
   action=seenMenu&&play&&!mixed&&Number(m.Groups[2])>0;
   if(action){
    Seconds+=Number(m.Groups[2]);Frames+=Number(m.Groups[3]);Turns++;
    if(changeInWindow||FrameSize=="")UnknownWindows++;
    else if(FrameSize=="3840x2160"&&SourceSize=="3840x2160"&&WindowSize=="3840x2160"){UHDWindows++;UHDSeconds+=Number(m.Groups[2]);UHDFrames+=Number(m.Groups[3]);}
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
   if(WindowSize!=""&&WindowSize!=m.Groups[2].Value){changeInWindow=true;FrameSize="";SourceSize="";}
   WindowSize=m.Groups[2].Value;
  }
  else if((m=Present.Match(line)).Success){
   string next="Sorgente "+m.Groups[2].Value+"  →  immagine "+m.Groups[3].Value+" nella finestra "+m.Groups[1].Value;
   if(InitialRoute=="")InitialRoute=next;else if(Route!=next){Resizes++;changeInWindow=true;}
   WindowSize=m.Groups[1].Value;SourceSize=m.Groups[2].Value;FrameSize=m.Groups[3].Value;
   Route=next;Reduced=m.Groups[2].Value!=m.Groups[3].Value;
  }else if((m=Upscaling.Match(line)).Success){
   string name=m.Groups[1].Value.Replace("XESS","XeSS").Replace("FSR4","FSR"),status=m.Groups[2].Value;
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
  if(Turns==0)return Issue!=""?"Uscita prima di rilevare azione":"In attesa di azione";
  if(UHDWindows==0)return UnknownWindows==Turns?"Formato non rilevato":"Nessun tratto 4K confermato";
  return (UHDWindows==Turns?"":"Parziale    ·    ")+UHDSeconds.ToString("0.#")+" s su superficie 4K    ·    "+(UHDFrames/UHDSeconds).ToString("0.00")+" FPS interni";
 }}
 public string Report {get{return Seconds>0?(Frames/Seconds).ToString("0.0")+" FPS interni   ·   "+Seconds.ToString("0")+" s a ritmo di gioco":Samples>0?(Total/Samples).ToString("0.0")+" FPS interni   ·   "+Samples+" campioni, inclusi i menu":"Dati FPS non disponibili";}}
 public string Detail { get {
  string a=Issue!=""?Issue:Status!=""?Status:Filters!=""?Filters:Compile>=100?"Compilazione massima "+Compile.ToString("0")+" ms. Mantieni la cache.":"Dati interni, senza fotogrammi generati dal driver.";
  return (Route==""?"":Route+"\n")+a+(Peak>0?"   ·   "+Over50+" intervalli oltre 50 ms, caricamenti inclusi.":"");
 }}
}
}