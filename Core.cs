using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

[assembly: AssemblyVersion("1.3.3.0")]
[assembly: AssemblyFileVersion("1.3.3.0")]
[assembly: AssemblyTitle("PuckLabs")]
[assembly: AssemblyProduct("PuckLabs")]
[assembly: AssemblyInformationalVersion("1.3.3")]
[assembly: AssemblyDescription("Launcher indipendente per Windows x64")]
namespace Rink {
public class Card {
 public string Name="GPU non rilevata", Id="", Vendor="", Arch="Compatibile", Cpu="CPU non rilevata";
 public int LogicalProcessors=Environment.ProcessorCount;
 public int VRAM,RAM,W=1920,H=1080,Hz,AF=-1;
 public bool AVX,Known;
 public bool Radeon { get {return Vendor=="1002";} }
 public bool RTX { get {return Vendor=="10de" && Regex.IsMatch(Name,@"\bRTX\b",RegexOptions.IgnoreCase);} }
 public int Gen {get {var m=Regex.Match(Name,@"(?i)RTX\s*(20|30|40|50)\d\d(?:Ti|Super)?\b");return RTX&&m.Success?Int32.Parse(m.Groups[1].Value):0;}}
 public bool Fsr4 {get {return Radeon && Regex.IsMatch(Arch,@"^RDNA [234]$");}}
 public bool Hags {get {try{return Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers","HwSchMode",null))=="2";}catch{return false;}}}
 public static Card Parse(string s) {
  Card c=new Card();
  foreach(string l in s.Split('\n')) {
   var f=l.Trim().Split('|');
   if(f[0]=="SYS" && f.Length>=7){c.Cpu=f[1].Trim().Replace("(R)","").Replace("(TM)","");c.RAM=int.Parse(f[2]);c.W=int.Parse(f[3]);c.H=int.Parse(f[4]);c.Hz=int.Parse(f[5]);c.AVX=f[6]=="1";c.Known=true;}
   if(f[0]=="GPU"&&f.Length>=5&&(!c.Id.Any()||int.Parse(f[3])>c.VRAM)){c.Name=f[1];c.Vendor=f[2];c.VRAM=int.Parse(f[3]);c.Id=f[4];}
  }
  if(c.Radeon) {
   c.Arch="Radeon";
   var m=Regex.Match(c.Name,@"(?i)\bRX\s*([679])\d{3}(?:XT[X]?|M|S|GRE)?\b");
   if(m.Success)c.Arch="RDNA "+(m.Groups[1].Value=="9"?4:m.Groups[1].Value=="7"?3:2);
  }else if(c.RTX)c.Arch=c.Gen>0?"RTX "+c.Gen:"RTX";
  else if(c.Vendor=="8086")c.Arch="Intel";
  return c;
 }
 public static Card Detect() {return Parse(Probe(""));}
 public static string Probe(string args) {
  string exe=Path.Combine(Core.Here,"Hardware.exe");
  if(!File.Exists(exe)||Core.Hash(exe)!=Core.Resource("hw.sha").Trim())throw new Exception("Hardware.exe mancante o modificato. Ripristina la cartella del launcher.");
  var si=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=Core.Here};
  using(var p=Process.Start(si)){
   var result=p.StandardOutput.ReadToEndAsync();
   if(!p.WaitForExit(17000)){try{p.Kill();}catch{}throw new Exception("Rilevamento scaduto. Riprova dalla scheda Sistema.");}
   string data=result.GetAwaiter().GetResult().Trim();
   if(data.Length==0)throw new Exception("Nessuna risposta dal rilevamento hardware.");
   return data;
  }
 }
 public string Key {get{return Vendor+"-"+Id+"-"+W+"x"+H;}}
 public string Memory(int mb){return mb>0?Math.Round(mb/1024.0)+" GB":"n.d.";}
 public bool Fast {get{return VRAM>=11264&&RAM>=22528;}}
 public string Driver {get{return Radeon?"https://www.amd.com/en/support/download/drivers.html":Vendor=="10de"?"https://www.nvidia.com/en-us/drivers/":"https://www.intel.com/content/www/us/en/download-center/home.html";}}
}
public class RemoteInfo {
 public string When="",Size="",Rate="",Codec="",Bitrate="",Pending="";
 public bool Ended;
 public string ClientSize="",ClientRate="",NextSize="",NextRate="";
 static readonly Regex ClientMode=new Regex(@"Display mode for client .*? requested to \[(\d{3,5}x\d{3,5})x(\d{1,3})\]");
 public bool RequestedUHD {get{return ClientSize=="3840x2160"&&ClientRate=="60";}}
 public bool MatchedUHD {get{return !Ended&&When!=""&&Size=="3840x2160"&&Rate=="60"&&RequestedUHD;}}
 public string Request {get{return ClientSize==""?"Richiesta client non disponibile":"Moonlight   "+ClientSize.Replace("x"," × ")+" @ "+ClientRate+" FPS";}}
 static string Field(string line,string label){
  int i=line.IndexOf(label+" [",StringComparison.Ordinal);if(i<0)return "";
  i+=label.Length+2;int j=line.IndexOf(']',i);
  if(j<i||j-i>25)return "";var val=line.Substring(i,j-i);return Regex.IsMatch(val,@"^[a-zA-Z0-9_x.]+$")?val:"";
 }
 public void Line(string line) {
  if(line.Contains("Display mode for client")){
   var m=ClientMode.Match(line);NextSize=m.Success?m.Groups[1].Value:"";NextRate=m.Success?m.Groups[2].Value:"";
  }
  if(line.Contains("Client Requested bitrate is ["))Pending=Field(line,"Client Requested bitrate is").Replace("kbps","");
  if(line.Contains("New streaming session started [")){
   Size=Rate=Codec="";Bitrate=Pending;Pending="";Ended=false;
   ClientSize=NextSize;ClientRate=NextRate;NextSize=NextRate="";
   When=Regex.IsMatch(line,@"^\[\d{4}-\d\d-\d\d \d\d:\d\d:\d\d")?line.Substring(1,19):"APOLLO";
  }
  if(When==""||Ended)return;
  if(line.Contains("CLIENT DISCONNECTED")||line.Contains("active sessions: 0]")){Ended=true;return;}
  if(line.Contains("Desktop resolution ["))Size=Field(line,"Desktop resolution");
  if(line.Contains("Requested frame rate ["))Rate=Field(line,"Requested frame rate").Replace("fps","");
  if(line.Contains("Creating encoder ["))Codec=Field(line,"Creating encoder").ToUpperInvariant().Replace("_"," ");
 }
 public string Description {get{
  if(When=="")return "Nessuna sessione rilevata";
  return (Size==""?"Risoluzione n.d.":Size.Replace("x"," × "))+"    ·    "+(Rate==""?"FPS n.d.":Rate+" FPS")+(Bitrate==""?"":"    ·    "+Bitrate+" kb/s")+(Codec==""?"":"    ·    "+Codec);
 }}
 public string DirectBlock(Card card){
  if(When==""||Ended)return "Collega Moonlight ad Apollo prima dell’avvio diretto.";
  if(ClientSize=="")return "Formato richiesto da Moonlight non disponibile. Controlla Streaming.";
  if(!RequestedUHD)return "Moonlight deve richiedere 3840 × 2160 e 60 FPS.";
  if(Size!="3840x2160"||Rate!="60")return "Apollo non sta acquisendo il desktop 4K a 60 FPS.";
  if(card.W!=3840||card.H!=2160||card.Hz<59)return "Verifica che il desktop principale sia 3840 × 2160 ad almeno 60 Hz.";
  return "";
 }
 public static RemoteInfo Read(){
  var report=new RemoteInfo();
  try{
   string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Apollo\config\sunshine.log");
   if(!File.Exists(file))return report;
   using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var sr=new StreamReader(input)){
    if(input.Length>2097152)input.Seek(-2097152,SeekOrigin.End);
    string row;while((row=sr.ReadLine())!=null)report.Line(row);
   }
  }catch{return new RemoteInfo();}
  return report;
 }
}
public enum CommandPolicy { Standard, SeparateCores, SingleWait, ShortBatches }
public class Setup {
 public int Height=1080,Fps=60,Sharp=0,Gen=0,Quality=0;
 public bool Full=true, Auto=true, Exact=false, TemporaryUhd=false, Fifo=false;
 public string Upscale="Nativo",Game="";
 // Faceoff caps its pipeline prebuild phase at 120 s. This is a budget, not a delay.
 public const int DefaultPrebuild=120;
 public int ScalePct=0,PrebuildSeconds=DefaultPrebuild;
 internal bool StandardPrebuild {get{return PrebuildSeconds==(Duy?60:DefaultPrebuild);}}
 public bool GameScale,SeparateReadback;
 // null follows the hardware profile. Preserve a manual off setting across launches.
 public bool? ParallelCopies;
 public bool? EarlyReadback;
 // Keep the command experiments mutually exclusive and process-local.
 public CommandPolicy Commands;
 public bool CanTuneCommands(Card card){
  return !Duy&&MatchesPlayNow()&&SeparateReadback&&MatchReadback(card)&&TestedCpu(card)&&
   card.LogicalProcessors==32&&CopyWorkers(card)==2&&!UseEarlyReadback(card);
 }
 public CommandPolicy ActiveCommands(Card card){
  if(!CanTuneCommands(card))return CommandPolicy.Standard;
  switch(Commands){
   case CommandPolicy.SeparateCores:
   case CommandPolicy.SingleWait:
   case CommandPolicy.ShortBatches:return Commands;
   default:return CommandPolicy.Standard;
  }
 }
 public bool UseCommandCores(Card card){return ActiveCommands(card)==CommandPolicy.SeparateCores;}
 static bool TestedCpu(Card card){
  return Regex.IsMatch(card.Cpu??"",@"\bi9[- ]14900KF?\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 public bool UseEarlyReadback(Card card){
  if(!CanScheduleReads(card))return false;
  return EarlyReadback??(TestedCpu(card)&&TrackCareer()&&ScalePct==0);
 }
 public bool CanScheduleReads(Card card){
  return !Duy&&MatchReadback(card)&&(TrackCareer()||MatchesPlayNow()&&SeparateReadback);
 }
 public bool CanShareCopies(Card card){return AllowsGameScale()&&OffersReplay4K(card);}
 public int CopyWorkers(Card card){
  if(!CanShareCopies(card))return 0;
  bool automatic=SeparateReadback&&MatchReadback(card)&&TestedCpu(card);
  return (ParallelCopies??automatic)?2:0;
 }
 // Keep the new queue selection local to the tested Radeon model.
 // Cards without a validated run retain the original presentation policy.
 public static bool MatchReadback(Card c){
  return OffersReplay4K(c)&&Regex.IsMatch(c.Name??"", @"\bRX\s*7900\s*XT\b", RegexOptions.IgnoreCase);
 }
 public string GameScaleLabel(){return SeparateReadback?"Scala del gioco · GPU":"Scala del gioco";}
 public bool AllowsGameScale(){return Height==2160&&CanUnlock()&&!UnlockScenes;}
 public void SetQuality(int value,bool separateReadback=false){
  if(value<0||value>3||value==3&&!AllowsGameScale())throw new ArgumentOutOfRangeException("value");
  GameScale=value==3;SeparateReadback=GameScale&&separateReadback;
  Quality=GameScale?0:value;ScalePct=0;
 }
 public static Setup MatchProfile(Card card,string game,bool auto){
  var next=IceProfile(card,game,auto,false);
  if(!OffersReplay4K(card)||!next.AllowsGameScale())throw new InvalidOperationException("Profilo non disponibile.");
  next.SetQuality(3,MatchReadback(card));next.DeferLateFlip=true;next.Check(card);
  return next;
 }
 public static Setup StreamProfile(Card card,Setup slot,bool direct){
  // Apollo supplies the display. Honour a saved 4K match profile in
  // slot 3 without applying that slot's local window or desktop mode.
  bool match=slot.GameScale&&slot.AllowsGameScale()&&OffersReplay4K(card);
  var stream=match?slot.Copy():Preset(card,3);
  // The startup budget does not change rendering or career save tracking.
  if(!slot.Duy)stream.PrebuildSeconds=slot.PrebuildSeconds;
  stream.Game=slot.Game;stream.Auto=!direct&&slot.Auto;
  stream.TemporaryUhd=false;stream.Full=true;stream.Exact=false;
  if(direct)stream.Fifo=card.Radeon;
  // Direct launches normalize the slot twice. Preserve a career override
  // and do not opt a generic slot into the career policy by enabling FIFO.
  if(!match&&slot.TrackCareer()){
   // The Apollo launcher and direct play must use the same fixed scale.
   // Losing FIFO here also turns off the saved GPU read timing.
   if(OffersReplay4K(card)){stream.Fifo=slot.Fifo;stream.ScalePct=slot.ScalePct;}
   if(MatchReadback(card))stream.EarlyReadback=slot.EarlyReadback;
  }else if(!match&&direct&&MatchReadback(card))stream.EarlyReadback=false;
  stream.Check(card);return stream;
 }
 public bool NeedsDisplayWarning(Card card){
  return !TemporaryUhd&&!CanShowUhd60(card)&&(MatchesIce(true)||MatchesCareer()||GameScale&&Full);
 }
 public bool MatchesPlayNow(){
  return GameScale&&AllowsGameScale()&&Sharp==IceSharp&&DeferLateFlip;
 }
 public bool DeferLateFlip=false,UnlockScenes=false;
 public const int IceSharp=15;
 public void LocalUhd(Card c){
  Fifo=c.Radeon;
  if(Height==2160&&Upscale=="FSR 2"&&c.Radeon&&c.Fast&&c.VRAM>=15360)Sharp=IceSharp;
 }
 public static bool OffersReplay4K(Card c){return c.Radeon&&c.Fast&&c.VRAM>=15360;}
 public static Setup IceProfile(Card card,string game,bool auto,bool replay){
  var next=Preset(card,3);
  next.Game=game;next.Auto=auto;next.LocalUhd(card);
  next.TemporaryUhd=DesktopMode.Suitable(card)&&DesktopMode.OffersUhd(card);
  if(replay&&OffersReplay4K(card)){
   next.Quality=1;
   next.UnlockScenes=true;
  }
  next.Check(card);
  return next;
 }
 // Career and replay use different presentation paths. Never inherit
 // a forced rate or custom scale when switching out of Replay.
 public const int CareerLightScale=60;
 public static Setup CareerProfile(Card card,string game,bool auto,bool lighter=false){
  var next=IceProfile(card,game,auto,false);
  next.Sharp=0;
  if(lighter){
   if(!OffersReplay4K(card))throw new InvalidOperationException("Profilo non disponibile.");
   next.ScalePct=CareerLightScale;
  }
  next.Check(card);
  return next;
 }
 // A 1:1 window changes presentation, not the career save check.
 public bool MatchesCareer(){return Full&&!Exact&&TrackCareer();}
 public bool TrackCareer(){
  return !GameScale&&CanUnlock()&&Height==2160&&Quality==0&&(ScalePct==0||ScalePct==CareerLightScale)&&Sharp==0&&!UnlockScenes&&!DeferLateFlip;
 }
 public bool CanShowUhd60(Card c){
  return c.Known&&c.Hz>=59&&Full&&Height==2160&&((c.W>=3840&&c.H>=2160)||TemporaryUhd);
 }
 public bool MatchesIce(bool replay){
  return !GameScale&&CanUnlock()&&Height==2160&&Full&&!Exact&&Quality==(replay?1:0)&&ScalePct==0&&Sharp==IceSharp&&UnlockScenes==replay&&!DeferLateFlip;
 }
 public bool CanUnlock(){return Upscale=="FSR 2"&&Fps==60&&Fifo&&Gen==0;}
 public bool ReplayUhd(){return Height==2160&&UnlockScenes;}
 public void MatchReplayTiming(){if(ReplayUhd())DeferLateFlip=false;if(!AllowsGameScale())GameScale=SeparateReadback=false;}
 public void SetFrameTarget(int fps,bool fifo,bool replay){
  Fps=fps;Fifo=fifo;UnlockScenes=replay;
  MatchReplayTiming();
 }
 public int MaxPct{get{return Height==2160?67:100;}}
 public Setup Copy(){return (Setup)MemberwiseClone();}
 public void SetHeight(int value,Card card){
  Height=value;MatchReplayTiming();if(value!=2160)TemporaryUhd=false;
  if(value==2160&&Upscale=="Nativo"){SetUpscale(card.RTX?"DLSS":"FSR 2");Quality=0;}
  if(ScalePct>MaxPct)ScalePct=MaxPct;
 }
 // "FSR 2" is a legacy profile identifier. Faceoff leaves this
 // upscaling path to the game. Do not claim a particular SDK in the UI.
 public string UpscaleLabel(){return Upscale=="FSR 2"?"FSR":Upscale;}
 public bool SupportsFifo(){return Upscale=="FSR 2"||Upscale=="XeSS";}
 public void SetUpscale(string value){
  if(Duy&&value!="FSR 4")PrebuildSeconds=DefaultPrebuild;
  Upscale=value;if(!AllowsGameScale())GameScale=SeparateReadback=false;
  if(value!="DLSS")Gen=0;
  if(!SupportsFifo())Fifo=false;
  if(!CanUnlock())UnlockScenes=false;
  if(value=="Nativo"||Duy)ScalePct=0;
  if(Duy){DeferLateFlip=false;PrebuildSeconds=60;}
 }
 public static Setup Preset(Card c,int n) {
  Setup p=new Setup();
  p.Height=n==2?1440:n==3?2160:1080;
  if(n==1||(n==0&&c.Fast&&c.H<1440)||n==2&&c.VRAM>=15360){return p;}
  if(n==0){p.Height=c.Fast&&c.H>=2160&&c.VRAM>=15360?2160:c.Fast&&c.H>=1440?1440:1080;}
  p.Upscale=c.RTX?"DLSS":"FSR 2";
  p.Quality=n==0&&c.VRAM<=8192?2:0;
  return p;
 }
 public static Setup FinishTrial(Card c,Setup current){
  var trial=Preset(c,1);
  trial.Game=current.Game;trial.Auto=current.Auto;
  trial.Full=false;trial.DeferLateFlip=true;trial.Check(c);
  return trial;
 }
 public static Setup ForDisplay(Card c){
  if(c.W>=3840&&c.H>=2160&&c.Fast&&c.VRAM>=15360)return Preset(c,3);
  if(c.W>=2560&&c.H>=1440&&c.Fast)return Preset(c,2);
  if(c.Fast)return Preset(c,1);
  return Preset(c,0);
 }
 public bool Duy {get {return Upscale=="FSR 4";}}
 public string Engine {get{return Duy?"duy64 290":Core.FaceoffName;}}
 public int Width {get {return Height*16/9;}}
 public double Ratio {get{
  if(GameScale)return 0; // No fixed internal dimensions are known.
  if(Upscale=="Nativo")return 1;
  double ratio=ScalePct>0?ScalePct/100.0:Quality==0?2.0/3:Quality==1?0.588235294:0.5;
  return Height==2160?Math.Min(2.0/3,ratio):ratio;
 }}
 public double Scale {get{return Math.Min(1,Ratio*Height/(Height==1080?1080.0:1440.0));}}
 public int InternalH {get{return (int)Math.Round(Scale*(Height==1080?1080:1440));}}
 public int InternalW {get{return (int)Math.Round(Width*Ratio);}}
 public string Size {get{return Width+" × "+Height;}}
 public string Detail {get{return (GameScale?"Scala del gioco":InternalW+" × "+InternalH)+"  →  "+Size;}}
 public void Check(Card c) {
  if(!new[]{1080,1440,2160}.Contains(Height)||!new[]{60,120,144}.Contains(Fps)||Quality<0||Quality>2||Sharp<0||Sharp>100)throw new Exception("Profilo non valido. Scegli Consigliato.");
  if(!new[]{"Nativo","FSR 2","FSR 4","XeSS","DLSS"}.Contains(Upscale))throw new Exception("Tecnologia non disponibile.");
  if(SeparateReadback&&(!GameScale||!MatchReadback(c)))throw new Exception("Coda GPU non disponibile con questo profilo.");
  if(GameScale&&(!AllowsGameScale()||ScalePct!=0||Quality!=0))throw new Exception("Scala del gioco non disponibile con questo profilo.");
  if(ScalePct!=0&&(ScalePct<50||ScalePct>MaxPct||Upscale=="Nativo"||Duy))throw new Exception("Scala personalizzata fuori intervallo.");
  if((ReplayUhd()&&DeferLateFlip)||!new[]{15,30,60,DefaultPrebuild}.Contains(PrebuildSeconds)||Duy&&(PrebuildSeconds!=60||DeferLateFlip))throw new Exception("Opzioni di presentazione non valide per questa build.");
  if(Fifo&&(Fps!=60||!SupportsFifo()||Gen>0))throw new Exception("La sincronizzazione FIFO è disponibile a 60 FPS con FSR o XeSS.");
  if(UnlockScenes&&!CanUnlock())throw new Exception("Le scene sbloccate richiedono FSR e FIFO a 60 FPS.");
  if(TemporaryUhd&&(!Full||Height!=2160||Exact))throw new Exception("Il desktop 4K temporaneo richiede il profilo 4K a schermo intero.");
  if(Upscale=="Nativo"&&Height==2160)throw new Exception("Per il 4K scegli un upscaler. Il rendering interno arriva a 1440p.");
  if(Duy&&!c.Fsr4)throw new Exception("FSR 4 richiede una Radeon supportata e driver compatibili.");
  if(Upscale=="DLSS"&&!c.RTX)throw new Exception("DLSS richiede una scheda RTX.");
  if(Gen<0||Gen>3||Gen>0&&(Upscale!="DLSS"||c.Gen<40||c.Gen<50&&Gen>1))throw new Exception("Generazione DLSS non disponibile con questo profilo.");
 }
 // A desktop fallback applies only to the copy used by the current launch.
 public Setup ForLaunch(bool desktopFallback){
  var launch=Copy();
  if(desktopFallback)launch.TemporaryUhd=false;
  return launch;
 }
 public Dictionary<string,string> Env(Card c) {
  Check(c);
  var js=new JavaScriptSerializer();
  var cfg=js.Deserialize<Config>(Core.Resource(Duy?"duy.json":"official.json"));
  var e=cfg.emu.env;
  foreach(string key in e.Keys)if(!Regex.IsMatch(key,@"^(KYTY|SDL)_[A-Z0-9_]+$"))throw new Exception("Opzione non riconosciuta.");
  e["KYTY_PIPELINE_PREBUILD_MS"]=(PrebuildSeconds*1000).ToString(CultureInfo.InvariantCulture);
  e["KYTY_READBACK_QUEUE"]=SeparateReadback?"1":"0";
  if(UseEarlyReadback(c)){
   e["KYTY_READBACK_QUEUE"]="1";
   e["KYTY_EARLY_SUBMIT_WRITERS"]="1";
  }
  var policy=ActiveCommands(c);
  if(policy==CommandPolicy.SeparateCores)e["KYTY_GUEST_OFF_CP_CORES"]="1";
  // With tracing off rc17 still acquires the completion semaphore once.
  // Frame timings, queue waits and crash events use independent counters.
  if(policy==CommandPolicy.SingleWait||policy==CommandPolicy.ShortBatches)e["KYTY_HOP_TRACE_MS"]="0";
  // rc17 checks elapsed recording time after complete work packets.
  // Leave the draw limit, readback policy and synchronization intact.
  if(policy==CommandPolicy.ShortBatches)e["KYTY_SUBMIT_SPLIT_US"]="1500";
  int workers=CopyWorkers(c);
  if(workers>0)e["KYTY_COPY_THREADS"]=workers.ToString(CultureInfo.InvariantCulture);
  if(!Duy&&DeferLateFlip)e["KYTY_LATE_FLIP_NOW"]="0";
  // This key is also in official.json. Unset it to leave scene transitions
  // to the game. A numeric scale, even 1.0, starts Faceoff's override.
  if(GameScale)e.Remove("KYTY_NHL_RES_SCALE");
  else e["KYTY_NHL_RES_SCALE"]=Scale.ToString("0.0000",CultureInfo.InvariantCulture);
  e["KYTY_OUTPUT_1080P"]=Height==1080?"1":"0";
  e["KYTY_FSR4"]=Duy?"1":"0";e["KYTY_XESS"]=Upscale=="XeSS"?"1":"0";
  e["KYTY_DLSS"]=Upscale=="DLSS"?"1":"0";
  e["KYTY_DLSSG"]=Gen>0?"1":"0";e["KYTY_DLSSG_FRAMES"]=Math.Max(1,Gen).ToString();
  // Faceoff matches the SDK preset to the dimensions it actually receives.
  e.Remove("KYTY_XESS_QUALITY");e.Remove("KYTY_DLSS_QUALITY");
  e["KYTY_FSR1"]=Sharp>0?"1":"0";
  e["KYTY_FSR_SHARPNESS"]=(Sharp/100.0).ToString("0.00",CultureInfo.InvariantCulture);
  e["KYTY_PLAY_VBLANK_HZ"]=Fps==60?"0":Fps.ToString();
  e["KYTY_MENU_VBLANK_HZ"]="0";
  // 0 presents every vblank. Absence honours the game's rate request.
  if(UnlockScenes)e["KYTY_FORCE_FLIP_RATE"]="0";else e.Remove("KYTY_FORCE_FLIP_RATE");
  if(!Full&&Exact)e["KYTY_WINDOW_MAXIMIZED"]="0";
  return e;
 }
 public string Args(){return "--game \""+Path.GetFullPath(Game).TrimEnd('\\')+"\" --screen-width "+Width+" --screen-height "+Height+" --user-name PuckLabs --redzone"+(Full?" --fullscreen":"")+(Fifo?" --present-mode Fifo":"");}
 public class Config {public Params emu {get;set;}}
 public class Params {public Dictionary<string,string> env {get;set;}}
}
// The launcher holds this capability only for the process it started.
// Never select a game by title, executable name or the foreground window.
public sealed class GameSession {
 const uint WM_CLOSE=0x0010;
 delegate bool Visit(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int size);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 readonly Process process;
 readonly object gate=new object();
 bool ended,requested;
 public GameSession(Process process){
  if(process==null)throw new ArgumentNullException("process");
  this.process=process;
 }
 public bool StopRequested {get{lock(gate)return requested;}}
 static bool Matches(IntPtr window,uint id){
  uint owner;
  if(GetWindowThreadProcessId(window,out owner)==0||owner!=id||!IsWindowVisible(window))return false;
  var name=new StringBuilder(64);
  return GetClassName(window,name,name.Capacity)>0&&name.ToString()=="SDL_app";
 }
 public bool RequestClose(){
  lock(gate){
   if(ended)return false;
   try{
    if(process.HasExited)return false;
    uint id=(uint)process.Id;
    IntPtr target=IntPtr.Zero;
    bool unique=EnumWindows((window,data)=>{
     if(!Matches(window,id))return true;
     if(target!=IntPtr.Zero)return false;
     target=window;return true;
    },IntPtr.Zero);
    if(!unique||target==IntPtr.Zero||process.HasExited||!Matches(target,id))return false;
    if(!PostMessage(target,WM_CLOSE,IntPtr.Zero,IntPtr.Zero))return false;
    requested=true;
    return true;
   }catch(InvalidOperationException){return false;}
    catch(System.ComponentModel.Win32Exception){return false;}
  }
 }
 internal bool End(){lock(gate){ended=true;return requested;}}
}

public static class Core {
 public const string FaceoffName="Faceoff 0.70.2";
 const string FaceoffBuild="rc17";
 const string FaceoffPrefix="builds/"+FaceoffBuild+"/";
 [StructLayout(LayoutKind.Sequential)] struct Physical {
  public uint Size,Load;
  public ulong Total,Available,CommitLimit,CommitFree,Virtual,VirtualFree,Extended;
 }
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Physical state);
 public static long FreeRamMB(){
  var state=new Physical();state.Size=(uint)Marshal.SizeOf(typeof(Physical));
  return GlobalMemoryStatusEx(ref state)?(long)(state.Available/1048576UL):-1;
 }
 public static long FreeCommitMB(){
  var state=new Physical();state.Size=(uint)Marshal.SizeOf(typeof(Physical));
  return GlobalMemoryStatusEx(ref state)?(long)(state.CommitFree/1048576UL):-1;
 }
 public static bool LimitedCommit(long availableMB){return availableMB>=0&&availableMB<28*1024;}
 public static bool LimitedMemory(long availableMB){return availableMB>=0&&availableMB<6144;}
 public static string FreeLabel(long availableMB){return availableMB<0?"":(availableMB/1024.0).ToString("0.0")+" GB disponibili";}

 public static readonly string Here=AppDomain.CurrentDomain.BaseDirectory;
 public static readonly string Output=Path.GetFullPath(Path.Combine(Here,".."));
 #if SELF_TEST
 public static readonly string User=Path.Combine(Environment.CurrentDirectory,"Sandbox-tests",Guid.NewGuid().ToString("N"));
 #else
 public static readonly string User=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PuckLabs");
 #endif
 // Optional paths for a local workstation. Only local directories are accepted.
 static string Location(string key,string fallback){
  try{
   var f=new FileInfo(Path.Combine(Here,"PuckLabs.local.ini"));
   if(!f.Exists||f.Length>16384||(f.Attributes&FileAttributes.ReparsePoint)!=0)return fallback;
   foreach(var line in File.ReadAllLines(f.FullName)){
    if(!line.StartsWith(key+"=",StringComparison.OrdinalIgnoreCase))continue;
    string value=line.Substring(key.Length+1).Trim();
    if(!Regex.IsMatch(value,@"^[A-Za-z]:[\\/]")||value.IndexOf(':',2)!=-1)continue;
    var path=Path.GetFullPath(value).TrimEnd('\\');
    if(path.Length>3&&new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Network&&Directory.Exists(path))return path;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}
  return fallback;
 }
 public static readonly string Standard=Location("Game",Path.Combine(Here,"Gioco"));
 public static readonly string Trial=Location("LegacyTrial",Path.Combine(Here,"ProvaCAS","Gioco"));
 public static readonly string Fragments=Location("Fragments","");
 static readonly string EngineFaceoff=Location("Faceoff",Path.Combine(Here,@"Motori\Faceoff"));
 static readonly string EngineDuy=Location("Duy",Path.Combine(Here,@"Motori\duy290"));
 public static string Resource(string name){using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))using(var reader=new StreamReader(input))return reader.ReadToEnd();}
 // The desktop Framework stream overload reads in 4 KiB chunks. Use a
 // larger block for files, keeping the same provider and reading to EOF
 // on the caller's open handle. Small files keep the smaller allocation.
 internal static byte[] FileDigest(Stream input){
  const int block=64*1024;
  using(var hash=SHA256.Create()){
   if(input.CanSeek&&input.Length-input.Position<block)return hash.ComputeHash(input);
   byte[] buffer=new byte[block];
   int count;
   while((count=input.Read(buffer,0,buffer.Length))>0)
    hash.TransformBlock(buffer,0,count,null,0);
   hash.TransformFinalBlock(buffer,0,0);
   return hash.Hash;
  }
 }
 public static string Hash(string path){
  using(var f=File.OpenRead(path))return BitConverter.ToString(FileDigest(f)).Replace("-","").ToLowerInvariant();
 }
 public static IEnumerable<string> GameLocations(){
  return new[]{Standard,Path.Combine(Here,"app0"),Path.Combine(Output,"Arena 1.6","Gioco"),Path.Combine(Output,"Arena 1.5","Gioco"),Path.Combine(Output,"Gioco"),Trial,Location("Donor","")};
 }
 public static string DefaultGame(){
  var explicitGame=Location("Game","");
  if(ValidGame(explicitGame))return explicitGame;
  var remembered=GameFolder.Recall();
  return remembered!=""?remembered:GameLocations().FirstOrDefault(ValidGame)??"";
 }
 public static bool Offers4k(Card c){return c.Fast&&c.VRAM>=15360&&(c.Radeon||c.RTX)&&DesktopMode.OffersUhd(c);}
 public static Setup ProfileSetup(Card c,int i){
  var d=Setup.Preset(c,i==3?3:i==2?2:0);
  d.Game=DefaultGame();d.Auto=true;
  if(i==3){
   d.LocalUhd(c);
   d.TemporaryUhd=DesktopMode.Suitable(c)&&DesktopMode.OffersUhd(c);
  }
  return d;
 }
 // Check the selected root and known installation layouts only. Never unpack a dropped file.
 public static string ResolveGame(string selection,out string error) {
  error="Scegli una cartella locale o il file eboot.bin.";
  if(String.IsNullOrWhiteSpace(selection)||!Regex.IsMatch(selection,@"^[A-Za-z]:[\\/]"))return "";
  try{
   string path=Path.GetFullPath(selection);
   if(!Directory.Exists(path)){
    string ext=Path.GetExtension(path).ToLowerInvariant();
    if(ext==".pkg"){error="Seleziona Importa PKG e scegli un file .pkg esistente.";return "";}
    if(ext==".zip"||ext==".rar"||ext==".7z"){error="Estrai prima l’archivio e seleziona la cartella con eboot.bin.";return "";}
    if(!String.Equals(Path.GetFileName(path),"eboot.bin",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return "";
    path=Path.GetDirectoryName(path);
   }
   if(ValidGame(path))return path;
   if(File.Exists(Path.Combine(path,"eboot.bin"))){
    error="File di avvio incompleti o versione diversa. Serve PPSA34063 01.003.001.";return "";
   }
   var copies=new[]{ "app0","Gioco",@"Arena 1.6\Gioco",@"Arena 1.5\Gioco" }
    .Select(name=>Path.Combine(path,name)).Where(ValidGame).ToArray();
   if(copies.Length==1)return copies[0];
   if(copies.Length>1){error="Più copie trovate. Scegli la cartella esatta o il suo eboot.bin.";return "";}
   error=Directory.EnumerateFiles(path,"*.pkg",SearchOption.TopDirectoryOnly).Any()?
    "Rilevato un pacchetto. Scegli Importa PKG e seleziona il file principale.":
    "eboot.bin non trovato. Scegli la cartella che contiene Data, Patch e sce_sys.";
  }catch(IOException){error="Lettura non riuscita. Controlla il percorso della cartella.";}
   catch(UnauthorizedAccessException){error="Accesso negato. Scegli una cartella locale accessibile.";}
   catch(ArgumentException){}catch(NotSupportedException){}
  return "";
 }
 public static bool ValidGame(string folder){return ValidGame(folder,false);}
 internal static bool ValidGame(string folder,bool forCleanup) {
  try {
   if(String.IsNullOrWhiteSpace(folder)||folder.Contains("\"")||!Path.IsPathRooted(folder)||folder.StartsWith(@"\\")||!Directory.Exists(folder))return false;
   foreach(string n in new[]{"eboot.bin",@"sce_sys\param.json",@"Data\initfs_Ps5",@"Patch\initfs_Ps5",@"Patch\Ps5\contentsb.toc"})if(!File.Exists(Path.Combine(folder,n))||new FileInfo(Path.Combine(folder,n)).Length==0)return false;
   var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(folder,@"sce_sys\param.json")));
   // The Faceoff patch reader uses appVersion instead of contentVersion
   // when it is a string. A mismatch would abort an otherwise valid launch.
   object app;
   if(forCleanup&&d.TryGetValue("appVersion",out app)&&app is string&&(string)app!="01.003.001")return false;
   return (string)d["titleId"]=="PPSA34063"&&(string)d["contentVersion"]=="01.003.001";
  }catch{return false;}
 }
 public static bool IsStandard(string folder){return String.Equals(folder,Standard,StringComparison.OrdinalIgnoreCase);}
 public static bool TrialGame(string folder){try{return !String.IsNullOrEmpty(folder)&&Path.IsPathRooted(folder)&&String.Equals(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar),Trial,StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 public static void CheckTrial(string folder){
  if(!TrialGame(folder))return;
  string dir=Path.Combine(folder,@"Patch\Ps5\superbundlelayout\nhl_installpackage_05");
  if(Hash(Path.Combine(dir,"cas_06.cas"))!="138dbd190a54b7bffcec4b6832cf2fdea578ff60bbc3c59e777763a589277f4c"||
   Hash(Path.Combine(dir,"cas_35.cas"))!=Arena35.Compatible)
   throw new IOException("La copia sperimentale è cambiata. Seleziona la copia principale in Sistema.");
 }
 public static string Run(Setup p) {
  if(TrialGame(p.Game))return Path.Combine(User,"Partite",p.Duy?"ProvaCAS-duy290":"ProvaCAS-Faceoff");
  return Path.Combine(User,"Partite",p.Duy?"duy290":"Faceoff");
 }
 static string Instance(){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Here.ToUpperInvariant()))).Replace("-","").Substring(0,16);}
 public static string Profile(Card c,int i){return Path.Combine(User,"Profili",Instance(),c.Key+"-"+i+".json");}
 public static string LastFile(Card c){return Path.Combine(User,"Profili",Instance(),c.Key+"-ultimo.txt");}
 public static int Last(Card c){
  try{int i;if(Int32.TryParse(File.ReadAllText(LastFile(c)),out i)&&i>=1&&i<=3&&File.Exists(Profile(c,i)))return i;}catch{}
  return Offers4k(c)?3:1;
 }
 public static void Save(Card c,Setup p,int i) {
  p.Check(c);string f=Profile(c,i);Directory.CreateDirectory(Path.GetDirectoryName(f));
  string temp=f+"."+Guid.NewGuid().ToString("N");File.WriteAllText(temp,new JavaScriptSerializer().Serialize(p),Encoding.UTF8);
  if(File.Exists(f))File.Replace(temp,f,f+".bak");else File.Move(temp,f);
  File.WriteAllText(LastFile(c),i.ToString(),Encoding.ASCII);
  GameFolder.Remember(p.Game);
 }
 internal static Setup DecodeProfile(string json){
  var js=new JavaScriptSerializer();
  var p=js.Deserialize<Setup>(json);
  // 60 was the default on Faceoff 0.60.1 and 0.70.1. Preserve shorter custom budgets
  // and explicit 60 s choices made with the new launcher.
  if(!p.Duy&&p.PrebuildSeconds==60){
   object engine;
   if(js.Deserialize<Dictionary<string,object>>(json).TryGetValue("Engine",out engine)&&
      ((engine as string)=="Faceoff 0.60.1"||(engine as string)=="Faceoff 0.70.1"))p.PrebuildSeconds=Setup.DefaultPrebuild;
  }
  return p;
 }
 static Setup TrySettings(string path,Card c){
  try{
   if(!File.Exists(path)||new FileInfo(path).Length>262144)return null;
   var result=DecodeProfile(File.ReadAllText(path));
   result.MatchReplayTiming();
   if(c!=null)result.Check(c);
   return result;
  }catch{return null;}
 }
 public static Setup Read(Card c,int i){
  string file=Profile(c,i);var saved=TrySettings(file,c)??TrySettings(file+".bak",c);
  if(saved!=null){
   if(!ValidGame(saved.Game))saved.Game=DefaultGame();
   return saved;
  }
  return ProfileSetup(c,i);
 }
 public static string AutomaticBackups(Setup p){
  return Path.Combine(User,"Backup","Automatici",TrialGame(p.Game)?"ProvaCAS-Faceoff":"Faceoff");
 }
 public static string LabDir(Setup p){
  string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NHL27PC","USB-1.5","Partite");
  string folder=p.Duy?"ProvaCAS-duy290":"ProvaCAS-Faceoff";
  return Path.Combine(legacy,folder);
 }
 public static FileInfo[] LogFiles(string dir){
  if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return new FileInfo[0];
  try{return new DirectoryInfo(dir).EnumerateFiles("*.log").Where(x=>!x.Name.EndsWith("-err.log",StringComparison.OrdinalIgnoreCase)&&x.Length>0&&(x.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(x=>x.LastWriteTimeUtc).Take(20).ToArray();}
  catch(IOException){return new FileInfo[0];}catch(UnauthorizedAccessException){return new FileInfo[0];}
 }
 public static bool? SceneWaits(string path){
  try{
   if(String.IsNullOrEmpty(path)||!File.Exists(path)||new FileInfo(path).Length>12*1024*1024)return null;
   bool partial;
   return ParseLog(path,out partial).SceneReview;
  }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
 }
 public static SessionInfo ParseLog(string path,out bool large) {
  var info=new SessionInfo();
  using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var sr=new StreamReader(s)){
   large=s.Length>12*1024*1024;
   if(large){
    for(int i=0;i<1500&&!sr.EndOfStream;i++){var line=sr.ReadLine();if(line!=null&&(line.StartsWith("Launcher desktop=")||line.StartsWith("Launcher engine=")||line.StartsWith("Launcher profile=")||line.StartsWith("Launcher presentation=")||line.StartsWith("Launcher resolution_scale=")||line.StartsWith("Launcher career_scale=")||line.StartsWith("Launcher save_backup=")||SessionInfo.CleanupLine(line)||SessionInfo.ReadbackLine(line)||SessionInfo.FaultLine(line)||line.StartsWith("NHL27RES: applied scale ")||line.StartsWith("NHL27FSR version=1 status=")||line.StartsWith("NHL27PRESENT window=")||line.StartsWith("NHL27VIDEO: swapchain present mode")||line.StartsWith("NHL27FLIPRATE:")||line.StartsWith("Pipeline store:")||line.StartsWith("NHL27FSR4 status=")||line.StartsWith("NHL27XESS status=")||line.StartsWith("NHL27DLSS status=")))info.Line(line);}
    info.Truncated=true;info.FrameSize="";info.WindowSize="";info.SourceSize="";info.Route="";sr.DiscardBufferedData();s.Seek(-12*1024*1024,SeekOrigin.End);sr.ReadLine();
   }
   string row;while((row=sr.ReadLine())!=null)info.Line(row);
  }
  AttachTimings(info,path);
  return info;
 }
 public static void AttachTimings(SessionInfo info,string log){
  try{
   var dir=new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(log)));
   if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return;
   foreach(var f in dir.EnumerateFiles("*-stat.json").Take(32)){
    try{
     if(f.Length>32768||f.Length<40||(f.Attributes&FileAttributes.ReparsePoint)!=0)continue;
     var js=new JavaScriptSerializer{MaxJsonLength=32768,RecursionLimit=10};
     var r=js.Deserialize<SessionInfo.Measure>(File.ReadAllText(f.FullName));
     if(r==null||r.log!=Path.GetFileName(log)||r.warnings==null||r.warnings.Length!=0||r.results==null)continue;
     var q=r.results.sessione;
     if(q!=null&&q.Valid&&(info.Shown==null||q.action_s>info.Shown.action_s)){info.Shown=q;info.TimingSource=f.Name;}
    }catch(Exception){continue;}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static bool Busy(){var processes=Process.GetProcessesByName("kyty_emulator");foreach(var process in processes)process.Dispose();return processes.Length>0;}
 public static string Required(Setup p,string name) {
  if(name=="libxess.dll"&&p.Upscale!="XeSS")return null;
  if(name=="nvngx_dlss.dll"&&p.Upscale!="DLSS")return null;
  if((name.StartsWith("sl.")||name=="nvngx_dlssg.dll")&&p.Gen==0)return null;
  if(name=="nvngx.dll_dlssnr.dll")return null;
  return name;
 }
 public static Dictionary<string,string> Files(Setup p) {
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(string s in Resource(p.Duy?"duy.tsv":"hashes.tsv").Split('\n')){
   if(String.IsNullOrWhiteSpace(s))continue;
   var parts=s.Trim().Split('\t');var name=parts[1];if(!p.Duy){if(!name.StartsWith(FaceoffPrefix,StringComparison.Ordinal))continue;name=name.Substring(FaceoffPrefix.Length);}
   if(Required(p,name)!=null)map.Add(name,parts[0]);
  }
  if(!map.ContainsKey("kyty_emulator.exe")||!map.ContainsKey("cfgGlobal.json"))
   throw new InvalidDataException("Incomplete engine manifest.");
  return map;
 }
 public static string Pack(Setup p){return p.Duy?"duy290":FaceoffBuild+(p.Upscale=="XeSS"?"-xess":p.Upscale=="DLSS"?(p.Gen>0?"-dlssg":"-dlss"):"");}
 public static string Cache(Setup p){return Path.Combine(User,"Builds",Pack(p));}
 public static string[] Paths(Setup p){
  if(p.Duy)return new[]{EngineDuy,Path.Combine(Output,"KytyPS5 NHL 290"),Cache(p)};
  var bundle=Path.Combine(FaceoffName,"builds",FaceoffBuild);
  var list=new List<string>{EngineFaceoff,Path.Combine(Here,bundle),Path.Combine(Output,bundle),Cache(p)};
  if(ValidGame(p.Game)){
   var parent=Directory.GetParent(p.Game);
   if(parent!=null){
    list.Add(Path.Combine(parent.FullName,bundle));
    if(parent.Parent!=null&&(parent.Name=="Arena 1.5"||parent.Name=="Arena 1.6"))list.Add(Path.Combine(parent.Parent.FullName,bundle));
   }
  }
  return list.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static bool Good(string dir,Setup p,bool full) {
  try{
   if(!Directory.Exists(dir))return false;
   foreach(var f in Files(p)) {
    string path=Path.Combine(dir,f.Key);
    if(!File.Exists(path))return false;
    // A configured rc16 directory also contains all the right filenames.
    // Avoid reporting the old engine as ready. Full checks still hash every file.
    if(!p.Duy&&f.Key=="kyty_emulator.exe"&&new FileInfo(path).Length!=33450496)return false;
    if(full){string h=Hash(path);if(h!=f.Value&&!(f.Key=="cfgGlobal.json"&&h==(p.Duy?"749c239e3cd92ae90ac254655909e461192a80c6c4cdefb64e61d9a08cdd6878":"d521fbfc1d5a8647bf8fdafdeb771157ccd8017a0a9318e3e880fafb201d7317")))return false;}
   }
   return true;
  }catch{return false;}
 }
 public static string Find(Setup p,bool full){return Paths(p).FirstOrDefault(d=>Good(d,p,full));}
 public static string ZipHash(Setup p){return p.Duy?"ed2f9e2aac3b264066ac24b8b1e4b4aacad3cee95167d6dbc5a610984a0a7ede":"002ffe709b6b0423cf1563bcf40ee8bd24372ab085035f0039b29ffd52ac3024";}
 public static long ZipBytes(Setup p){return p.Duy?190810415:127944187;}
 public static string Url(Setup p){return p.Duy?"https://github.com/duy64/KytyPS5-nhl/releases/download/KytyPS5-2026-12-13-main-290/KytyPS5-2026-12-13-main-290-Windows-x64.zip":"https://github.com/MatusRiedl/nhl27-pc-faceoff/releases/download/v0.70.2/Faceoff-v0.70.2.zip";}
 public static void Extract(string zip,Setup p,string dest) {
  if(new FileInfo(zip).Length!=ZipBytes(p)||Hash(zip)!=ZipHash(p))throw new Exception("Pacchetto con dimensione o SHA-256 errati. Nessun avvio.");
  Directory.CreateDirectory(dest);
  using(var ar=ZipFile.OpenRead(zip)){
   var map=Files(p);
   if(!p.Duy)foreach(string s in Resource("hashes.tsv").Split('\n')){
    if(String.IsNullOrWhiteSpace(s))continue;
    var parts=s.Trim().Split('\t');if(!parts[1].StartsWith("builds/"))map.Add("documentazione/"+parts[1],parts[0]);
   }
   foreach(var f in map) {
    var extra=f.Key.StartsWith("documentazione/");var name=extra?f.Key.Substring("documentazione/".Length):f.Key;
    var entry=ar.GetEntry(extra||p.Duy?name:FaceoffPrefix+name);
    if(entry==null||entry.Length>100000000)throw new IOException("Elemento assente o non valido: "+name);
    var file=Path.GetFullPath(Path.Combine(dest,extra?"documentazione":"",name));
    if(!file.StartsWith(Path.GetFullPath(dest)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Percorso non valido.");
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    using(var s=entry.Open())using(var w=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){s.CopyTo(w);}
    if(Hash(file)!=f.Value)throw new IOException("Controllo fallito: "+name);
   }
  }
  if(!Good(dest,p,true))throw new IOException("Estrazione incompleta.");
 }
 public static string Prepare(Setup p,Action<string> progress) {
  progress("Controllo dei file di "+p.Engine+"…");
  string dir=Find(p,true); if(dir!=null)return dir;

  string dest=Cache(p);string parent=Path.GetDirectoryName(dest);Directory.CreateDirectory(parent);
  string id=Guid.NewGuid().ToString("N");string temp=Path.Combine(parent,id+".zip");string partial=Path.Combine(parent,id);
  string saved=Path.Combine(parent,ZipHash(p)+".zip");
  if(File.Exists(saved)&&new FileInfo(saved).Length==ZipBytes(p)&&Hash(saved)==ZipHash(p)){
   progress("Pacchetto già verificato sul PC. Preparo "+p.UpscaleLabel()+"…");
   Extract(saved,p,partial);return Promote(partial,dest,id);
  }
  if(!p.Auto)throw new Exception("Motore assente o modificato. Attiva il download automatico nella scheda Sistema.");
  if(new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace<ZipBytes(p)+550L*1024*1024)
   throw new IOException("Spazio insufficiente per il motore. Libera almeno 800 MB sul disco del profilo.");
  progress("Scarico "+p.Engine+" per "+p.UpscaleLabel()+" da GitHub…");
  try{
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   var req=(HttpWebRequest)WebRequest.Create(Url(p));req.UserAgent="PuckLabs/"+ReleaseFeed.Current;req.Timeout=60000;req.ReadWriteTimeout=60000;
   using(var resp=(HttpWebResponse)req.GetResponse()){
    string host=resp.ResponseUri.Host.ToLowerInvariant();
    if(resp.ResponseUri.Scheme!="https"||(host!="github.com"&&!host.EndsWith(".githubusercontent.com")))throw new IOException("Origine del pacchetto non valida.");
    long total=ZipBytes(p);if(resp.ContentLength>=0&&resp.ContentLength!=total)throw new IOException("Dimensione della release inattesa.");
    using(var s=resp.GetResponseStream()) using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     byte[] buffer=new byte[262144];int n;long sent=0,last=-1;
     while((n=s.Read(buffer,0,buffer.Length))>0){sent+=n;if(sent>total)throw new IOException("Dimensione non valida.");
      fs.Write(buffer,0,n);long pc=sent*100/total;if(pc!=last){last=pc;progress("Download "+p.Engine+" da GitHub   "+pc+"%");}}
    }
   }
   progress("Verifica SHA-256 ed estrazione dei componenti…");Extract(temp,p,partial);
   if(!File.Exists(saved))File.Move(temp,saved);
   else if(Hash(saved)!=ZipHash(p))File.Replace(temp,saved,saved+".old-"+id);
   return Promote(partial,dest,id);
  }catch(WebException e){
   throw new IOException("Download interrotto per "+p.Engine+" ("+e.Status+"). Riprova in Sistema o usa una cartella Motori verificata.");
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static string Promote(string partial,string dest,string id){
  string previous=dest+"-precedente-"+id;
  bool replace=Directory.Exists(dest);
  if(replace)Directory.Move(dest,previous);
  try{Directory.Move(partial,dest);return dest;}
  catch{if(replace&&!Directory.Exists(dest))Directory.Move(previous,dest);throw;}
 }
 public static string RuntimeMissing() {
  var names=new[]{"vcruntime140.dll","vcruntime140_1.dll","msvcp140.dll","msvcp140_atomic_wait.dll","msvcp140_codecvt_ids.dll"};
  return String.Join(", ",names.Where(n=>!File.Exists(Path.Combine(Environment.SystemDirectory,n))));
 }
 public static void CopyCache(string src,string run) {
  string dest=Path.Combine(run,"_PipelineCache");
  if(Directory.Exists(dest)||!Directory.Exists(src)||!Directory.Exists(run))return;
  if((File.GetAttributes(src)&FileAttributes.ReparsePoint)!=0||(File.GetAttributes(run)&FileAttributes.ReparsePoint)!=0)return;
  string[] names={"PPSA34063.bin","PPSA34063.s6a1eb2ce08ea.pipelines","PPSA34063.s6a1eb2ce08ea.programs","PPSA34063.shaders"};
  var hashes=new Dictionary<string,string>();
  foreach(string n in names){
   var f=new FileInfo(Path.Combine(src,n));
   if(!f.Exists||f.Length<4096||f.Length>536870912||(f.Attributes&FileAttributes.ReparsePoint)!=0)return;
   hashes[n]=Hash(f.FullName);
  }
  string stage=Path.Combine(run,"cache-4k-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  foreach(string n in names){
   string file=Path.Combine(stage,n);File.Copy(Path.Combine(src,n),file,false);
   if(Hash(file)!=hashes[n])throw new IOException("Cache non verificata.");
  }
  foreach(string n in names)if(Hash(Path.Combine(src,n))!=hashes[n])throw new IOException("Cache in aggiornamento.");
  Directory.Move(stage,dest);
 }
 #if SELF_TEST
 public static string LabOption="";
 #endif
 public static void ValidatePc(Card c){
  if(!c.Known||String.IsNullOrEmpty(c.Id))throw new Exception("Nessuna GPU rilevata. Verifica il driver e riprova da Sistema.");
  if(!c.AVX)throw new Exception("Non è stato rilevato il supporto AVX2.");
  if(RuntimeMissing()!="")throw new Exception("Mancano i runtime Microsoft Visual C++ x64. Vedi Sistema.");
  if(!File.Exists(Path.Combine(Environment.SystemDirectory,"vulkan-1.dll")))throw new Exception("Runtime Vulkan assente. Controlla il driver video.");
 }
 public static ProcessStartInfo Plan(Card c,Setup p,string dir,string run) {
  if(!ValidGame(p.Game))throw new Exception("Seleziona la cartella di NHL 27 con eboot.bin e versione 01.003.001.");
  ValidatePc(c);
  var si=new ProcessStartInfo(Path.Combine(dir,"kyty_emulator.exe"),p.Args()){WorkingDirectory=run,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(string key in si.EnvironmentVariables.Keys.Cast<string>().ToList())if(key.StartsWith("KYTY_",StringComparison.OrdinalIgnoreCase))si.EnvironmentVariables.Remove(key);
  foreach(var kv in p.Env(c))si.EnvironmentVariables[kv.Key]=kv.Value;
  #if SELF_TEST
  if(LabOption=="traccia"||LabOption=="compat")si.EnvironmentVariables["KYTY_DBG_TRACE_GAMEFILES"]="1";

  if(LabOption=="coda")si.EnvironmentVariables["KYTY_READBACK_QUEUE"]="1";
  #endif
  return si;
 }
 public static int Start(Card c,Setup p,string probe,Action<string> state,Action<string> fps,Action<string> observe=null,SessionOutcome result=null,Action<GameSession> started=null,bool useCleanup=true) {
  if(Busy())throw new Exception("NHL è già aperto. Chiudilo prima di cambiare profilo.");
  p.Check(c);ValidatePc(c);if(!ValidGame(p.Game))throw new Exception("Seleziona prima la cartella di gioco nella scheda Sistema.");
  var preflight=Preflight.Run(p.Game,false);
  if(!preflight.Ready)throw new IOException(preflight.Summary);
  if(TrialGame(p.Game)){state("Controllo SHA-256 dei due archivi di prova…");CheckTrial(p.Game);}
  var dir=Prepare(p,state);
  if(probe!=null)throw new InvalidOperationException("Profilo di collaudo non disponibile.");
  var run=Run(p);
  Directory.CreateDirectory(run);
  var si=Plan(c,p,dir,run);
  using(var cleanup=useCleanup?RenderCleanup.Attach(p,si):null){
  var name=Path.Combine(run,"nhl-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Process.GetCurrentProcess().Id);
  File.WriteAllText(name+".json",new JavaScriptSerializer().Serialize(new{config=p,cpu=c.Cpu,gpu=c.Name,engine=p.Engine,dir=dir,env=si.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("KYTY_")||k.StartsWith("SDL_")).ToDictionary(k=>k,k=>si.EnvironmentVariables[k]),windowMaximized=si.EnvironmentVariables["KYTY_WINDOW_MAXIMIZED"],args=si.Arguments}),Encoding.UTF8);
  DesktopMode desktop=null;
  try{
  if(result==null)result=new SessionOutcome();
  result.FileName=name+".log";
  using(var l=new SessionLog(new StreamWriter(result.FileName,false,new UTF8Encoding(false)),result,observe,fps,p.Duy?null:state,"In esecuzione  ·  "+p.Engine+"  ·  "+p.UpscaleLabel()))
  using(var pr=new Process()){pr.StartInfo=si;
   DataReceivedEventHandler record=(sender,args)=>{if(cleanup!=null)cleanup.Observe(args.Data);l.Record(args.Data);};
   pr.OutputDataReceived+=record;pr.ErrorDataReceived+=record;
   CareerSnapshot before=null;
   using(var mutex=new Mutex(false,@"Local\FaceoffNHL27UsbStart")){
    bool hold=false;try{
     try{hold=mutex.WaitOne(0);}catch(AbandonedMutexException){hold=true;}
     if(!hold||Busy())throw new Exception("Altra sessione in corso.");
     if(!p.Duy){
      state("Controllo dei salvataggi…");
      before=CareerSnapshot.Capture(run);
      result.Backup=SaveBackup.BeforePlay(run,AutomaticBackups(p));
      l.Record("Launcher save_backup="+result.Backup);
     }
     if(p.TemporaryUhd){state("Apertura del desktop 4K temporaneo…");desktop=DesktopMode.Begin(c);}
     var shown=p.TemporaryUhd?Card.Detect():c;l.Record("Launcher desktop="+shown.W+"x"+shown.H+" hz="+shown.Hz);
     l.Record("Launcher engine="+p.Engine);
     if(!p.Duy)l.Record("Launcher renderer_cleanup="+(!useCleanup?"off":cleanup.Enabled?"requested":"unavailable"));
     l.Record(SessionInfo.ProfileLine(p));
     if(!p.Duy)l.Record(SessionInfo.PresentationLine(p));
     if(p.GameScale)l.Record("Launcher resolution_scale=game");
     if(p.CanShareCopies(c))l.Record("Launcher copy_helpers="+p.CopyWorkers(c));
     if(p.TrackCareer())l.Record("Launcher career_scale="+(p.ScalePct==Setup.CareerLightScale?"60":"quality"));
     pr.Start();pr.BeginOutputReadLine();pr.BeginErrorReadLine();
    }finally{if(hold)mutex.ReleaseMutex();}
   }
   var session=new GameSession(pr);
   try{
    if(started!=null)started(session);
    if(p.Duy)state("In esecuzione  ·  "+p.Engine+"  ·  "+p.UpscaleLabel());
    pr.WaitForExit();
   }finally{
    if(session.End())l.Record("Launcher stop=requested");
   }
   int code=pr.ExitCode;
   if(before!=null){
    var after=CareerSnapshot.Capture(run);
    if(before.Count>0||after.Count>0||p.TrackCareer())l.Record(SessionInfo.CareerLine(before,after));
   }
   l.Record("Launcher exit=0x"+unchecked((uint)code).ToString("X8"));
   return code;
  }
  }finally{if(desktop!=null)desktop.Dispose();}
  }
 }
}
}
