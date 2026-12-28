using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Rink {
public sealed class BenchResult {
 public int Windows,Warm,Skipped,Slow,Soft,Paired,Uneven,WithLongFrame,Over50,Frames,Level;
 public double Seconds,Worst,Peak;
 public bool Format,Failed,Native1080,TrimUhd,SharedLoad,Rebuilding;
 public bool CanTune {get{return Enough&&!SharedLoad&&!Rebuilding;}}
 public bool? SceneWaits;
 public double[] Recent=new double[0];
 public double Fps {get{return Seconds>0?Frames/Seconds:0;}}
 public bool Enough {get{return Windows>=12&&Seconds>=60&&Format&&!Failed;}}
 public bool Sustained {get{
  if(Recent==null||Recent.Length<12)return false;
  var tail=Recent.Skip(Recent.Length-12).ToArray();
  return tail.Average()<59.0&&(tail.Count(v=>v<58)>=5||tail.Count(v=>v<59)>=8);
 }}
 public bool Low {get{return Enough&&(Sustained||(Fps<59.3&&(Slow*4>=Windows||Soft*3>=Windows))||
    (Paired*5>=Windows*4&&((Uneven*3>=Paired&&Fps<59.6)||(Uneven*2>=Paired&&Over50*2>=Paired))));}}
 // A mean of 60 can hide recurring two-frame gaps. Hold the current
 // quality when more than one in four timed intervals has such a gap.
 // A single burst does not justify reducing resolution.
 public bool Strong {get{return WithLongFrame*4<=Paired&&Enough&&!Low&&Seconds>=90&&Paired*5>=Windows*4&&Fps>=59.65&&Soft*10<=Windows&&Uneven*10<=Paired&&Over50*5<=Paired;}}
 public BenchResult Copy(){return (BenchResult)MemberwiseClone();}
}
public sealed class BenchRun {
 static readonly Regex Surface=new Regex(@"^NHL27PRESENT window=(\d+)x(\d+) source=(\d+)x(\d+) image=(\d+)x(\d+)");
 static readonly Regex Route=new Regex(@"^NHL27VIDEO: swapchain present mode \w+ .*? (\d+)x(\d+)\s*$");
 static readonly Regex Window=new Regex(@"^NHL27WHYSUM t=([\d.]+) win=([\d.]+) frames=(\d+) slow=\d+ rate=(\d+) mixed=(\d+) dt=(\d+)\b");
 static readonly Regex Times=new Regex(@"^NHL27FRAMETIME t=([\d.]+) .*?max=([\d.]+)ms .*?over34=(\d+).*?over50=(\d+)");
 static readonly Regex Hitch=new Regex(@"^NHL27HITCHWHY t=(\d+(?:\.\d+)?) dt=(\d+(?:\.\d+)?)ms rate=0(?:\s|$)");
 readonly ActionGaps gaps=new ActionGaps();
 int reportedLong,observedLong;
 readonly Queue<double> recent=new Queue<double>();
 readonly BenchResult data=new BenchResult();
 readonly Setup cfg;
 bool menu,format,change,pairedPlay,inPlay;
 // Require two consecutive load reports during measured action. The PC
 // and process percentages may have different CPU denominators, so this
 // is a conservative veto on tuning, never an attribution of a hitch.
 static readonly Regex Load=new Regex(@"\ANHL27LOAD t=([0-9]{1,10}) card=-?[0-9]{1,3} other=-?[0-9]{1,3} cpu=([0-9]{1,3}) pc=([0-9]{1,3}) cap=60\z");
 double busyAt=-1;
 bool Shared(string line){
  if(data.SharedLoad||!inPlay||change)return false;
  var m=Load.Match(line);
  if(!m.Success){busyAt=-1;return false;}
  double time=N(m,1),cpu=N(m,2),pc=N(m,3);
  if(pc>100||pc<50||pc-cpu<25){busyAt=-1;return false;}
  if(busyAt>=0&&time-busyAt>=4&&time-busyAt<=7){
   data.SharedLoad=true;
   return true;
  }
  busyAt=time;
  return false;
 }
 string seen="";
 double last=-1,stamp=-100,frame=-100,peak;
 int slow34,slow50;
 public BenchRun(Setup setup,int level){cfg=setup.Copy();data.Level=level;data.TrimUhd=level==0&&cfg.Height==2160&&cfg.ScalePct==64&&cfg.Upscale=="FSR 2";data.Native1080=level==5&&cfg.Height==1080&&cfg.Upscale=="Nativo";}
 public BenchResult Sample {get{return data.Copy();}}
 public void Invalidate(){data.Failed=true;}
 static double N(Match m,int index){double x;return Double.TryParse(m.Groups[index].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&!Double.IsInfinity(x)?x:-1;}
 void Pair(){
  if(stamp<0||frame<0||Math.Abs(stamp-frame)>1)return;
  if(pairedPlay&&gaps.HasActionTiming){
   data.Paired++;data.Peak=Math.Max(data.Peak,gaps.MixedTiming?gaps.Peak:Math.Max(peak,gaps.Peak));
   data.Over50=gaps.Record(gaps.MixedTiming?0:slow50);
   if(!gaps.MixedTiming&&slow34>0)reportedLong++;if(gaps.Count>0)observedLong++;
   data.WithLongFrame=Math.Max(reportedLong,observedLong);
   if(!gaps.MixedTiming&&slow34>=4)data.Uneven++;
  }
  stamp=frame=-100;
 }
 public bool Line(string line){return LoggedLine(line,null);}
 // SessionLog sets the outcome while holding its stream lock, before
 // delivering this exact line. Offline readers still check every line.
 internal bool LoggedLine(string line,SessionOutcome outcome){
  if(data.Failed)return false;
  try{
   if(outcome==null?SessionInfo.FaultLine(line):outcome.Failed){data.Failed=true;return true;}
   return Accept(line);
  }catch{data.Failed=true;return true;}
 }
 bool Accept(string line){
  // When the engine changes shader formats the old pipeline list can
  // survive without a single usable program. Keep timing this session,
  // but do not use first-run compilation stalls to tune the next one.
  if(line.StartsWith("Pipeline store:",StringComparison.Ordinal)&&SessionInfo.NeedsPipelineRebuild(line)){
   data.Rebuilding=true;
   return true;
  }
  if(!line.StartsWith("NHL27",StringComparison.Ordinal))return false;
  if(line.StartsWith("NHL27DLSS ",StringComparison.Ordinal)&&(line.Contains("status=failed")||line.Contains("status=rejected")||line.Contains("status=unsupported"))){
    data.Failed=true;return true;
  }
  Match m;
  if(line.StartsWith("NHL27LOAD ",StringComparison.Ordinal))return Shared(line);
  if(line.StartsWith("NHL27FLIPRATE:",StringComparison.Ordinal)){
   gaps.Flip(line);
   if(line.Contains("rate=0 -> 1")){menu=true;inPlay=false;busyAt=-1;}
  }
  else if(line.StartsWith("NHL27VIDEO:",StringComparison.Ordinal)&&(m=Route.Match(line)).Success){
   if(seen!=""&&seen!=m.Groups[1].Value+"x"+m.Groups[2].Value){change=true;format=false;}
  }else if(line.StartsWith("NHL27PRESENT ",StringComparison.Ordinal)&&(m=Surface.Match(line)).Success){
   string dims=m.Groups[1].Value+"x"+m.Groups[2].Value;
   bool ok=N(m,3)==cfg.Width&&N(m,4)==cfg.Height&&N(m,1)>=cfg.Width&&N(m,2)>=cfg.Height&&N(m,5)>=cfg.Width&&N(m,6)>=cfg.Height;
   if(cfg.Height==2160)ok=SessionInfo.IsUhdImage(line);
   if(seen==""?last>=0:seen!=dims||ok!=format)change=true;
   seen=dims;format=ok;
  }else if(line.StartsWith("NHL27HITCHWHY ",StringComparison.Ordinal)&&(m=Hitch.Match(line)).Success){
   gaps.Add(N(m,1),N(m,2));
  }else if(line.StartsWith("NHL27FRAMETIME ",StringComparison.Ordinal)&&(m=Times.Match(line)).Success){
   gaps.FrameBoundary();frame=N(m,1);peak=N(m,2);slow34=(int)N(m,3);slow50=(int)N(m,4);
   if(peak>=0&&slow34>=0&&slow50>=0&&slow50<=slow34&&slow34<2000)Pair();
   else frame=-100;
  }else if(line.StartsWith("NHL27WHYSUM ",StringComparison.Ordinal)&&(m=Window.Match(line)).Success){
   double t=N(m,1),ms=N(m,6);int frames=(int)N(m,3);
   if(t<0||t<=last)return false;
   gaps.Window(t,ms/1000.0);last=t;stamp=t;
   bool play=m.Groups[4].Value=="0";if(!play)menu=true;
   bool eligible=menu&&play&&m.Groups[5].Value=="0"&&ms>=4500&&ms<=5500&&
     Math.Abs(N(m,2)*1000-ms)<20&&frames>0&&frames*1000.0/ms<=66;
   pairedPlay=false;
   inPlay=eligible&&!change&&format&&data.Warm>=3;
   if(!inPlay)busyAt=-1;
   if(eligible&&!change&&format){
    data.Format=true;
    if(data.Warm<3)data.Warm++;
    else{
     double fps=1000.0*frames/ms;
     pairedPlay=true;data.Seconds+=ms/1000;data.Frames+=frames;data.Windows++;
     if(fps<58)data.Slow++;if(fps<59)data.Soft++;
     if(data.Worst==0||fps<data.Worst)data.Worst=fps;
     recent.Enqueue(fps);if(recent.Count>36)recent.Dequeue();data.Recent=recent.ToArray();
    }
   }else{
    data.Skipped++;
    if(eligible&&!format&&data.Windows>0)data.Failed=true;
   }
   change=false;Pair();return true;
  }
  return false;
 }
}
public sealed class BenchState {
 public int Version=1,Level,Good,Cooldown;
 public bool Enabled=true,Native1080,TrimUhd,TrimForCuts;
 public string Stamp="",Decision="";
 public BenchResult Last;
}
public sealed class BenchPlan {
 public readonly string FileName;
 public readonly Card Card;
 public readonly int Top;
 public BenchState State;
 public readonly bool CanNative;
 public static string Label(int level,bool native1080=false,bool trimUhd=false){
  if(level==0&&trimUhd)return "4K · 64%";
  if(level==5&&native1080)return "1080p · Nativo";
  return new[]{"4K · Qualità","4K · Bilanciata","4K · Prestazioni","1440p · Qualità","1440p · Prestazioni","1080p · Qualità","1080p · Prestazioni"}[level];
 }
 public static int Highest(Card c){return Highest(c,null);}
 static int Highest(Card c,bool? offersUhd){
  if(c.Fast&&(c.Radeon||c.RTX)&&(offersUhd??DesktopMode.OffersUhd(c)))return c.VRAM>=15360?0:1;
  if(c.W>=2560&&c.H>=1440&&c.VRAM>=8192&&c.RAM>=15360)return 3;
  return c.VRAM<6000?6:5;
 }
 // Slots are shared across refresh rates. A newer manual selection
 // must survive older per-refresh automatic benchmark results.
 static bool ManualTransfers(Setup p,Card card){
  return p.ParallelCopies.HasValue&&p.CanShareCopies(card)||p.EarlyReadback.HasValue&&p.CanScheduleReads(card);
 }
 public static bool PreferManual(Setup saved,Card card,DateTime savedAt,DateTime planAt){
  return (saved.GameScale||ManualTransfers(saved,card))&&savedAt>planAt;
 }
 public static string Identity(Card c,Setup p,int slot){return Identity(c,p,slot,Core.FaceoffName);}
 internal static string LegacyIdentity(Card c,Setup p,int slot){return Identity(c,p,slot,"Faceoff 0.70.1");}
 static string Identity(Card c,Setup p,int slot,string engine){
  var s=String.Join("|",new[]{Core.Here,c.Cpu,c.Name,c.Key,c.Hz.ToString(),(c.RAM/1024).ToString(),(c.VRAM/512).ToString(),slot.ToString(),engine,
   (p.Game??"").TrimEnd('\\').ToUpperInvariant()});
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").Substring(0,32);
 }
 public BenchPlan(Card c,Setup p,int slot,bool first,string storage=null,bool? offersUhd=null){
  Card=c;Top=Highest(c,offersUhd);
  // Keep the original quality ladder and serialized level numbers. A new
  // 1080p-only system can try native before dropping to quality upscaling.
  CanNative=Top==5&&c.Known&&c.W==1920&&c.H==1080&&c.Hz>=59&&c.VRAM>=15360&&c.RAM>=22528&&
    (c.RTX||(c.Radeon&&Regex.IsMatch(c.Name??"",@"\bRX\s*[79]\d{3}(?:XTX?|M|S|GRE)?\b",RegexOptions.IgnoreCase)));
  string folder=storage??Path.Combine(Core.User,"Benchmark");
  FileName=Path.Combine(folder,Identity(c,p,slot)+".json");
  State=new BenchState{Level=Top,Enabled=first,Native1080=CanNative};
  try{
   // Only a missing plan can inherit a choice from the previous engine.
   // A damaged, unreadable or linked current file must never revive an old plan.
   string source=FileName;
   try{File.GetAttributes(source);}
   catch(FileNotFoundException){source=Path.Combine(folder,LegacyIdentity(c,p,slot)+".json");}
   bool legacy=source!=FileName;
   var f=new FileInfo(source);
   if(f.Exists&&f.Length<=65536&&(f.Attributes&FileAttributes.ReparsePoint)==0){
    var js=new JavaScriptSerializer();
    string raw=File.ReadAllText(source);
    BenchState d;
    if(legacy){
     // BenchState defaults to enabled. Require an explicit, typed choice before importing.
     var fields=js.DeserializeObject(raw) as IDictionary<string,object>;
     object value;
     if(fields==null||!fields.TryGetValue("Version",out value)||!(value is int)||
        !fields.TryGetValue("Level",out value)||!(value is int)||
        !fields.TryGetValue("Enabled",out value)||!(value is bool))return;
     foreach(string field in new[]{"Native1080","TrimUhd","TrimForCuts"})
      if(fields.TryGetValue(field,out value)&&!(value is bool))return;
     d=js.ConvertToType<BenchState>(fields);
    }else d=js.Deserialize<BenchState>(raw);
    if(d!=null&&d.Version==1&&d.Level>=0&&d.Level<=6&&d.Good>=0&&d.Good<=2&&d.Cooldown>=0&&d.Cooldown<=3&&
       (d.Last==null||(d.Last.Level>=0&&d.Last.Level<=6&&d.Last.Recent!=null&&d.Last.Recent.Length<=36&&d.Last.Enough))){
     // A previous build may have cached QHD before recognising the
     // ultrawide UHD mode. Only reconsider an unmeasured, automatic default.
     if(Top<=1&&d.Level==3&&d.Enabled&&d.Last==null&&d.Cooldown==0&&d.Good==0&&
        String.IsNullOrEmpty(d.Decision)&&String.IsNullOrEmpty(d.Stamp)&&
        c.W>=3840&&c.H==1440&&c.Hz>=59)d.Level=Top;
     if(d.Level<Top||d.Level>=3&&d.Level<5&&!Qhd())d.Level=Top;
     d.Native1080=d.Native1080&&CanNative&&d.Level==5;
     d.TrimUhd=d.TrimUhd&&d.Level==0&&Top==0&&Card.Radeon;
     d.TrimForCuts=d.TrimForCuts&&d.TrimUhd;
     if(d.Enabled&&storage==null){
      var profile=Core.Profile(c,slot);
      if(!File.Exists(profile))profile+=".bak";
      if(File.Exists(profile)&&PreferManual(p,c,File.GetLastWriteTimeUtc(profile),f.LastWriteTimeUtc))d.Enabled=false;
     }
     // Do not mix measurements, promotion streaks or cooldowns across engines.
     // Commit always targets FileName, leaving the previous plan available for rollback.
     State=legacy?new BenchState{Enabled=d.Enabled,Level=d.Level,Native1080=d.Native1080,
       TrimUhd=d.TrimUhd,TrimForCuts=d.TrimForCuts}:d;
    }
   }
  }catch{}
 }
 bool Qhd(){return Card.W>=2560&&Card.H>=1440;}
 int Lower(int level){
  int next=Math.Min(6,level+1);
  if(!Qhd()&&next>=3&&next<=4)next=5;
  return next;
 }
 int Higher(int level){
  int next=level-1;if(!Qhd()&&next==4)next=2;return Math.Max(Top,next);
 }
 public Setup Target(Setup basis){
  int k=State.Level;
  if(State.Native1080&&CanNative&&k==5){
   var full=Setup.Preset(Card,1);
   full.Auto=basis.Auto;full.Game=basis.Game;full.Check(Card);return full;
  }
  Setup p=Setup.Preset(Card,k<=2?3:k<=4?2:4);
  p.SetUpscale(Card.RTX?"DLSS":"FSR 2");
  p.Quality=k<=2?k:(k==3||k==5?0:2);
  if(k==0&&State.TrimUhd)p.ScalePct=64;
  if(k<=2)p.LocalUhd(Card);else p.Fifo=Card.Radeon;
  p.TemporaryUhd=k<=2&&DesktopMode.Suitable(Card);
  p.Auto=basis.Auto;p.Game=basis.Game;p.Check(Card);return p;
 }
 public bool Matches(Setup p){
  if(!State.Enabled||ManualTransfers(p,Card))return false;
  var t=Target(p);
  return t.Height==p.Height&&t.Fps==p.Fps&&t.Quality==p.Quality&&t.Upscale==p.Upscale&&!p.GameScale&&p.ScalePct==t.ScalePct&&p.Sharp==t.Sharp&&!p.UnlockScenes&&
   t.Fifo==p.Fifo&&t.TemporaryUhd==p.TemporaryUhd&&p.Full&&!p.Exact&&p.Gen==0&&p.StandardPrebuild&&!p.DeferLateFlip;
 }
 void Commit(BenchState next){
  string parent=Path.GetDirectoryName(FileName);
  Directory.CreateDirectory(parent);
  string temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,new JavaScriptSerializer().Serialize(next),Encoding.UTF8);
   if(File.Exists(FileName))File.Replace(temp,FileName,null);else File.Move(temp,FileName);
   State=next;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public void Set(bool enabled,bool reset){
  var copy=reset?new BenchState{Level=Top,Native1080=CanNative}:new BenchState{Level=State.Level,Native1080=State.Native1080,TrimUhd=State.TrimUhd,TrimForCuts=State.TrimForCuts,Good=State.Good,Cooldown=State.Cooldown,Last=State.Last,Stamp=State.Stamp,Decision=State.Decision};
  copy.Enabled=enabled;Commit(copy);
 }
 public bool Finish(BenchResult r,int code){
  if(!State.Enabled||code!=0||r==null||!r.CanTune||r.Level!=State.Level||r.Native1080!=State.Native1080||r.TrimUhd!=State.TrimUhd)return false;
  var d=new BenchState{Level=State.Level,Native1080=State.Native1080,TrimUhd=State.TrimUhd,Last=r.Copy(),Stamp=DateTime.Now.ToString("dd/MM  HH:mm"),
   Cooldown=Math.Max(0,State.Cooldown-1),Good=0};
  // A short hitch at a cut is not gameplay time. Keep it out of the
  // ice average. Repeated long waits can try ONE 4K step, never a
  // downgrade to Balanced or 1440p on the basis of cuts alone.
  bool reviewed=r.SceneWaits.HasValue&&Card.Radeon&&d.Level==0&&r.Seconds>=90&&r.Paired*5>=r.Windows*4;
  if(r.Low){
   // Try 64% before Balanced for small recurring dips. Keep old saved
   // level IDs intact and never infer pressure from menu/replay rates.
   if(d.Native1080)d.Native1080=false;
   else if(Card.Radeon&&d.Level==0&&!d.TrimUhd&&r.Fps>=56&&
           (!r.Sustained||r.Recent.Skip(r.Recent.Length-12).Average()>=56))d.TrimUhd=true;
   else{d.TrimUhd=false;d.Level=Lower(d.Level);}
   if(r.Fps<48&&d.Level==1)d.Level=2;
   d.Cooldown=3;d.Decision=d.Level!=State.Level||d.Native1080!=State.Native1080||d.TrimUhd!=State.TrimUhd?"down":"floor";
  }else if(reviewed&&r.SceneWaits==true){
   d.TrimUhd=d.TrimForCuts=true;
   d.Decision=State.TrimUhd?"hold-cuts":"cuts";
   if(!State.TrimUhd)d.Cooldown=3;
  }else if(State.TrimForCuts&&!reviewed){
   d.TrimForCuts=true;d.Decision="no-cuts";
  }else{
   d.TrimForCuts=State.TrimForCuts;
   bool upgradeNative=CanNative&&State.Level==5&&!State.Native1080;
   if(r.Strong&&State.Cooldown==0&&(State.Level>Top||upgradeNative||d.TrimUhd))d.Good=State.Good+1;
   if(d.Good>=2){
    if(upgradeNative)d.Native1080=true;else if(d.TrimUhd)d.TrimUhd=false;else d.Level=Higher(d.Level);
    d.TrimForCuts=false;d.Good=0;d.Decision="up";
   }else d.Decision=r.Fps<59.3?"wait":"keep";
  }
  Commit(d);return true;
 }
}
}
