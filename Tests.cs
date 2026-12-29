using System;
using System.IO;
using System.Linq;
using Rink;
class TestBench{
 static int n;
 sealed class FullDisk : StringWriter {
  public int attempts;
  public override void WriteLine(string line){attempts++;throw new IOException("full");}
  protected override void Dispose(bool disposing){throw new IOException("full");}
 }
 static void Check(bool v,string what){if(!v)throw new Exception(what);n++;}
 public static BenchResult Replay(string file,Setup p){
  var run=new BenchRun(p,0);
  foreach(string line in File.ReadLines(file))run.Line(line);
  var r=run.Sample;
  Console.WriteLine("{0}: {1} x {2:0.000}s, frames={3} mean={4:F3} worst={5:F3} pairs={6} >50ms={7} peak={8:0.0}ms, low={9} strong={10} failed={11}",Path.GetFileName(file),r.Windows,r.Seconds,r.Frames,r.Fps,r.Worst,r.Paired,r.Over50,r.Peak,r.Low,r.Strong,r.Failed);
  return r;
 }
 static string screen(int w,int h){string d=w+"x"+h;return "NHL27PRESENT window="+d+" source="+d+" image="+d+"+0+0 mode=keep-aspect-fills";}
 static void Send(BenchRun r,int i,int count,int rate=0,int mix=0,int bad=0) {
  string a="NHL27WHYSUM t="+(i*5)+".00 win=5.00 frames="+count+" slow=0 rate="+rate+" mixed="+mix+" dt=5000 rest=0";
  string b="NHL27FRAMETIME t="+(i*5)+" frames="+count+" avg_fps=59.9 max="+(bad>0?"74.3":"17.8")+"ms over20=9 over34="+bad+" over50="+(bad>0?1:0)+" over40=0";
  if(i%2==0)r.Line(b);r.Line(a);if(i%2==1)r.Line(b);
  r.Line(a);
 }
 static BenchRun Scenario(BenchPlan plan,Setup p,int count,int len=18,int glitch=0,bool correct=true){
  var m=plan.Target(p);var r=new BenchRun(m,plan.State.Level);
  r.Line(screen(correct?m.Width:960,correct?m.Height:540));
  for(int i=1;i<=5;i++)Send(r,i,260);
  for(int i=6;i<=13;i++)Send(r,i,150,1);
  for(int i=14;i<=16;i++)Send(r,i,201,0,1);
  for(int i=17;i<=19;i++)Send(r,i,132);
  for(int i=20;i<20+len;i++)Send(r,i,glitch==1&&i==22?181:count,0,0,glitch==2?7:0);
  return r;
 }
 static Card GPU(string gpu,string size="3840|2160|120",int ram=32508){
  return Card.Parse("SYS|i9|"+ram+"|"+size+"|1\nGPU|"+gpu);
 }
 static void TimingBoundaryTests(){
  foreach(bool frameFirst in new[]{false,true}){
   var info=new SessionInfo();
   var run=new BenchRun(new Setup{Height=2160},0);
   Action<string> line=s=>{info.Line(s);run.Line(s);};
   line(screen(3840,2160));
   line("NHL27FLIPRATE: handle=1 rate=0 -> 1");
   line("NHL27WHYSUM t=5 win=5.00 frames=150 slow=0 rate=1 mixed=1 dt=5000");
   line("NHL27FLIPRATE: handle=1 rate=1 -> 0");
   for(int t=10;t<=20;t+=5){
    line("NHL27WHYSUM t="+t+" win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
    line("NHL27FRAMETIME t="+t+" frames=300 avg_fps=60.0 max=16.8ms over20=0 over34=0 over50=0");
   }
   const string play="NHL27WHYSUM t=25 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000";
   if(!frameFirst)line(play);
   line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 20.0 s flips=1234 (flips at rate 1)");
   line("NHL27HITCHWHY t=25.17 dt=50.1ms rate=1 chg=113");
   line("NHL27FRAMETIME t=25 frames=273 avg_fps=54.2 max=50.1ms over20=28 over34=1 over50=1");
   if(frameFirst)line(play);
   Check(run.Sample.Windows==1&&run.Sample.Fps==60&&run.Sample.Paired==0&&run.Sample.Over50==0&&
    run.Sample.WithLongFrame==0&&run.Sample.Peak==0,"a replay starts inside the pacing report only");
   Check(info.Turns==4&&info.Paired==2&&info.ActionOver50==0&&info.ActionPeak==16.8&&
    info.RecentAction.Last().Over50==-1&&info.TransitionOver50==1&&info.Peak==50.1,
    "preserve raw and mixed frame data without a replay peak on the ice");
   line("NHL27FLIPRATE: handle=1 rate=1 -> 0");
   line("NHL27WHYSUM t=30 win=5.00 frames=192 slow=1 rate=0 mixed=1 dt=5000");
   line("NHL27FRAMETIME t=30 frames=192 avg_fps=38.4 max=33.5ms over20=120 over34=0 over50=0");
   Check(info.TransitionPairs==1&&info.TransitionOver50==1&&info.TransitionPeak==50.1,
    "a boundary frame preserves its peak without counting an extra recovery window");
   line("NHL27HITCHWHY t=32.50 dt=71.2ms rate=0");
   line("NHL27WHYSUM t=35 win=5.00 frames=296 slow=1 rate=0 mixed=0 dt=5000");
   line("NHL27FLIPRATE: handle=1 rate=0 -> 1");
   line("NHL27HITCHWHY t=35.36 dt=200.4ms rate=1 chg=230");
   line("NHL27FRAMETIME t=35 frames=283 avg_fps=56.6 max=200.4ms over20=18 over34=5 over50=2");
   Check(run.Sample.Peak==71.2&&run.Sample.Over50==1&&run.Sample.WithLongFrame==1&&
    run.Sample.Uneven==0&&info.ActionPeak==71.2&&info.ActionOver50==1&&info.RecentAction.Last().Over50==1,
    "retain stamped action stalls when the frame report extends into a scene");
  }
 }
 static void WideTests(){
  int wide=DesktopMode.PreferWidth(0,7680,2160,240,32,240);
  Check(wide==7680,"32:9 desktop at unchanged refresh");
  Check(DesktopMode.PreferWidth(wide,3840,2160,240,32,240)==3840&&DesktopMode.PreferWidth(3840,7680,2160,240,32,240)==3840,"prefer standard UHD in either order");
  Check(DesktopMode.PreferWidth(0,7680,2160,120,32,240)==0&&DesktopMode.PreferWidth(0,7680,2160,240,16,240)==0,"keep Hz and color depth");
  Check(DesktopMode.PreferWidth(0,5120,1440,240,32,240)==0&&DesktopMode.PreferWidth(0,7680,2160,30,32,30)==0,"exclude 1440p and 30 Hz");
  const string image="NHL27PRESENT window=7680x2160 source=3840x2160 image=3840x2160+1920+0 mode=keep-aspect-bars";
  const string tick="NHL27WHYSUM t=10.00 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000";
  var s=new SessionInfo();
  s.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");s.Line(image);s.Line(tick);
  Check(s.UHDWindows==1&&s.UHDFrames==300&&s.UHDSeconds==5,"centered 4K on 32:9");
  s.Line(image.Replace("+1920+","+1800+"));s.Line(tick.Replace("10.00","15.00"));s.Line(tick.Replace("10.00","20.00"));
  Check(s.UnknownWindows==1&&s.SmallWindows==1&&s.UHDWindows==1,"wrong offset and boundary are not confirmed");
  s.Line(image);s.Line(tick.Replace("10.00","25.00"));s.Line(tick.Replace("10.00","30.00"));
  Check(s.UHDWindows==2&&s.UnknownWindows==2&&s.Resizes==2,"recovered centered picture");
  s.Line("NHL27VIDEO: swapchain present mode Fifo extra 5120x1440");s.Line(tick.Replace("10.00","35.00"));s.Line(tick.Replace("10.00","40.00"));
  Check(s.UHDWindows==2&&s.UnknownWindows==4,"forget stale image after swapchain change");
  foreach(string centered in new[]{image.Replace("7680","5120").Replace("1920+0","640+0"),image.Replace("7680x2160","3840x2400").Replace("1920+0","0+120")}){
   var test=new BenchRun(new Setup{Height=2160},0);test.Line(centered);Send(test,1,150,1);
   for(int i=2;i<=18;i++)Send(test,i,300);
   var section=new SessionInfo();section.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");section.Line(centered);section.Line(tick);
   Check(test.Sample.Enough&&section.CenteredUhd&&section.UHDWindows==1,"4K centered on "+centered);
  }
  var delayed=new SessionInfo();
  delayed.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");delayed.Line(tick);delayed.Line(screen(3840,2160));
  delayed.Line(tick.Replace("10.00","15.00"));delayed.Line(tick.Replace("10.00","20.00").Replace("dt=5000","dt=4400"));
  Check(delayed.Turns==2&&delayed.UnknownWindows==2&&delayed.UHDWindows==0,"exclude late first surface and conflicting durations");
  delayed.Line("NHL27WHYSUM t=26.15 win=6.15 frames=160 slow=1 rate=0 mixed=0 dt=6150");
  Check(delayed.UHDWindows==1&&delayed.UHDSeconds==6.15&&delayed.UHDFrames==160,"preserve long 4K stalls");
  var uhd=new SessionInfo();
  uhd.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");uhd.Line(screen(3840,2160));
  var precise=tick.Replace("dt=5000","dt=5003");
  uhd.Line(precise);uhd.Line(precise);uhd.Line(tick.Replace("10.00","8.00"));
  Check(uhd.UHDWindows==1&&uhd.Turns==1&&Math.Abs(uhd.UHDSeconds-5.003)<0.00001,"unique 4K samples timed in milliseconds");
  uhd.Line("Unhandled host exception: type=3");
  Check(uhd.CrashJson().Contains("\"actionUhd\": \"all\""),"4K measured in action");
  var wrong=screen(3840,2160).Replace("+0+0","+120+0");
  uhd.Line(wrong);uhd.Line(tick.Replace("10.00","15.00"));uhd.Line(tick.Replace("10.00","20.00"));
  Check(uhd.UHDWindows==1&&uhd.UnknownWindows==1&&uhd.SmallWindows==1&&uhd.CrashJson().Contains("\"partial\""),"offset changed despite unchanged dimensions");
  foreach(string surface in new[]{wrong,screen(3840,2160).Replace("image=3840x2160","image=3840x21600"),screen(3840,2160).Replace("image=3840x2160","image=1920x1080"),screen(3840,2160).Replace("window=3840x2160","window=5120x2160")}){
   var test=new BenchRun(new Setup{Height=2160},0);test.Line(surface);Send(test,1,150,1);
   for(int i=2;i<=18;i++)Send(test,i,300);
   Check(!test.Sample.Format&&!test.Sample.Enough,"do not tune 4K from a mismatched surface "+surface);
  }
  var xe=new SessionInfo();
  const string created="NHL27XESS status=created provider=2.0.2 render=2560x1440 display=3840x2160 quality=UltraQuality";
  xe.Line(created);xe.Line("NHL27XESS status=dispatched count=1");
  Check(!xe.XessPresented&&!xe.SessionSummary.Contains("UltraQuality"),"no inferred XeSS from startup");
  xe.Line("NHL27XESS status=presented count=1");
  Check(xe.XessPresented&&xe.SessionSummary.Contains("XeSS UltraQuality   2560x1440 → 3840x2160"),"actual XeSS SDK preset");
  xe.Line("NHL27XESS status=failed");
  Check(!xe.XessPresented&&!xe.SessionSummary.Contains("UltraQuality"),"XeSS failure clears active state");
  xe.Line(created.Replace("UltraQuality","private"));xe.Line("NHL27XESS status=presented count=1");
  Check(xe.XessFormat==null&&!xe.SessionSummary.Contains("private"),"do not export arbitrary provider text");
  xe.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");
  xe.Line("NHL27FRAMETIME t=10 frames=300 avg_fps=59.9 max=101.2ms over20=9 over34=3 over50=2");
  xe.Line(tick.Replace("mixed=0","mixed=1"));
  Check(xe.TransitionPairs==1&&xe.TransitionOver50==2&&xe.TransitionPeak==101.2&&xe.Paired==0&&xe.ActionOver50==0,"separate transition spikes");
  Check(xe.RecentAction.Count==0,"transitions do not appear in action plot");
  for(int j=1;j<=62;j++){
   xe.Line(tick.Replace("10.00",(j*5+10)+".00").Replace("300",j==62?"222":"300"));
   xe.Line("NHL27FRAMETIME t="+(j*5+10)+" frames=300 avg_fps=59.9 max=65.5ms over20=9 over34=3 over50=1");
  }
  xe.Line(tick.Replace("rate=0","rate=1").Replace("10.00","325.00"));
  Check(xe.RecentAction.Count==60&&xe.RecentAction.Peek().End==25&&xe.RecentAction.Last().Fps==44.4,"bounded action chart preserves dips and excludes bench");
  Check(xe.RecentAction.Last().Over50==1&&xe.RecentAction.Last().Peak==65.5,"pair timings for action bars");
  var run=new BenchRun(new Setup{Height=2160},0);
  run.Line(image);Send(run,1,150,1);
  for(int i=2;i<=5;i++)Send(run,i,300);
  Check(s.CenteredUhd==false&&run.Sample.Windows==1&&run.Sample.Paired==1,"benchmark accepts centered 32:9");
  run.Line(image.Replace("+1920+","+0+"));Send(run,6,300);
  Check(run.Sample.Failed&&run.Sample.Windows==1,"reject changed alignment during benchmark");
  foreach(string invalid in new[]{image.Replace("keep-aspect-bars","stretch"),image.Replace("image=3840x2160","image=2560x1440"),image.Replace("source=3840x2160","source=2560x1440"),image.Replace("1920+0","1920+1")}){
   var other=new SessionInfo();other.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");other.Line(invalid);other.Line(tick);
   Check(other.UHDWindows==0&&other.SmallWindows==1,"exclude altered widescreen format "+invalid);
  }
 }
 static void FinishTraceTests(string signature){
  const string header="--- Guest fault context ---";
  const string known="Firma nota   Engine.Render.Core2.PlatformPs5.prx   0xC0000005   0x27";
  foreach(var pair in new[]{new[]{"Job0","1420892"},new[]{"Job8","da21fa3"},new[]{"Job12","F034ABC"}}){
   var s=new SessionInfo();
   s.Line(header);s.Line("thread: "+pair[0]);s.Line("--- Host writes near guest pointers ---");
   s.Line("--- Build ---");s.Line("Source build "+pair[1]);s.Line("--- Error ---");
   Check(!s.FinishFault&&s.FinishDetail==null,"trace alone is not a finish fault");
   s.Line(signature);s.Line("Launcher exit=0x00000141");
   Check(s.FinishDetail==known+"   "+pair[0]+"   Source build "+pair[1],"validated finish trace");
  }
  foreach(string line in new[]{"thread: Job","thread: Job123","thread: Job９","thread: Job1 extra","thread: Job8\n",
    "Source build a12def","Source build 12345678","Source build 123g567","Source build da21fa3\n","Source build da21fa3 private"}){
   var s=new SessionInfo();s.Line(header);s.Line(line);s.Line(signature);
   Check(s.FinishFault&&s.FinishDetail==known,"ignore malformed finish trace token");
  }
  var build=new SessionInfo();build.Line("thread: Job1");build.Line(header);build.Line("--- Build ---");
  build.Line("thread: Job2");build.Line("Source build da21fa3");build.Line(signature);
  Check(build.FinishDetail==known+"   Source build da21fa3","ignore jobs outside guest context");
  var job=new SessionInfo();job.Line(header);job.Line("thread: Job0");job.Line(signature);job.Line("Source build 1420892");
  Check(job.FinishDetail==known+"   Job0","do not attach later build");
  var other=new SessionInfo();other.Line(header);other.Line("thread: Job8");other.Line("Source build 1420892");
  other.Line(signature.Replace("0027","0028"));other.Line("Launcher exit=0x00000141");
  Check(other.FinishDetail==null,"no module for another fault");
  other.Line(signature);Check(other.FinishDetail==known,"do not reuse tokens from another fault");
 }
 static void CleanupTests(string game,string storage){
  var sample=Enumerable.Range(1,44).Select(i=>(byte)i).ToArray();
  var js=new System.Web.Script.Serialization.JavaScriptSerializer();
  var plan=js.Deserialize<CleanupPlan>(RenderCleanup.Describe(sample));
  Check(plan.id=="PPSA34063"&&plan.process=="eboot.bin"&&plan.version=="01.003.001"&&plan.mods.Length==1&&plan.mods[0].enabled,"renderer plan for the supported offline build");
  Check(plan.mods[0].name=="PuckLabs renderer cleanup v1"&&plan.mods[0].memory.Length==1,"one renderer edit");
  var window=plan.mods[0].memory[0];
  var before=BitConverter.ToString(sample).Replace("-","").ToLowerInvariant();
  Check(window.offset=="f4460"&&window.off==before&&window.on.Length==before.Length,"match the local instruction window");
  var bytes=Enumerable.Range(0,44).Select(i=>Convert.ToByte(window.on.Substring(i*2,2),16)).ToArray();
  Check(Enumerable.Range(0,44).All(i=>i>=24&&i<29||bytes[i]==sample[i]),"preserve successful lookup and release");
  Check(bytes[24]==0xe9&&0xf4478+5+BitConverter.ToInt32(bytes,25)==0xf45dd,"a missing node continues with the next flag, outside the release and count update");
  bool refused=false;
  try{RenderCleanup.Describe(new byte[43]);}catch(ArgumentException){refused=true;}
  Check(refused,"reject incomplete match window");
  var profile=new Setup{Game=game};
  var start=new System.Diagnostics.ProcessStartInfo("kyty_emulator.exe","--game test"){WorkingDirectory=storage};
  var param=Path.Combine(game,@"sce_sys\param.json");
  var saved=File.ReadAllBytes(param);
  try{
   Check(Core.ValidGame(game,true),"content version only");
   foreach(object value in new object[]{"01.003.001","01.000.000","",null,42}){
    File.WriteAllText(param,js.Serialize(new {titleId="PPSA34063",contentVersion="01.003.001",appVersion=value}));
    bool matches=!(value is string)||(string)value=="01.003.001";
    Check(Core.ValidGame(game)&&Core.ValidGame(game,true)==matches,"honor Faceoff APP_VER without blocking a normal launch");
   }
  }finally{File.WriteAllBytes(param,saved);}
  var file=Path.Combine(game,RenderCleanup.Module);
  using(var setup=RenderCleanup.Attach(profile,start))Check(!setup.Enabled,"no renderer on incomplete installs");
  using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write))stream.SetLength(3960608);
  try{
   using(var setup=RenderCleanup.Attach(profile,start))
    Check(!setup.Enabled&&start.Arguments=="--game test"&&!Directory.EnumerateFiles(storage,"pucklabs-render-*").Any(),"reject unknown same-sized renderer without writing a plan");
  }finally{File.Delete(file);}
  const string match="Game cheat: matched Engine.Render.Core2.PlatformPs5.prx with source base 0x0";
  const string active="Successfully applied cheat: PuckLabs renderer cleanup v1";
  var info=new SessionInfo();
  info.Line("Launcher renderer_cleanup=requested");info.Line(active);
  Check(info.CleanupStatus=="pending","a request and a label alone do not prove application");
  info.Line(match);info.Line(active+" extra");
  Check(info.CleanupStatus=="pending","require the exact fix label");
  info.Line(active);
  Check(info.CleanupStatus=="active"&&!info.HasFault,"confirm the matched module before reporting success");
  foreach(string bad in new[]{match.Replace("Core2","Other"),match+"1","Game cheat error: failed"}){
   info=new SessionInfo();info.Line(bad);info.Line(active);
   Check(info.CleanupStatus=="failed","unconfirmed renderer is not an active fix");
  }
  foreach(string mode in new[]{"unavailable","off"}){
   info=new SessionInfo();info.Line("Launcher renderer_cleanup="+mode);
   Check(info.CleanupStatus==mode&&info.CleanupNote!=""&&!info.HasFault,"record standard launch without reporting a crash");
  }
 }
 public class CleanupPlan {public string id{get;set;}public string process{get;set;}public string version{get;set;}public CleanupMod[] mods{get;set;}}
 public class CleanupMod {public string name{get;set;}public bool enabled{get;set;}public CleanupWindow[] memory{get;set;}}
 public class CleanupWindow {public string offset{get;set;}public string on{get;set;}public string off{get;set;}}
 static void SceneTelemetryTests(){
  var pipelines=new SessionInfo();
  pipelines.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 2 s (flips at rate 1)");
  pipelines.Line("NHL27HITCHWHY t=2.50 dt=220ms rate=1 d_pipe=100");
  pipelines.Line("NHL27HITCHWHY t=2.70 dt=150ms rate=1 d_pipe=127");
  pipelines.Line("NHL27HITCHWHY t=2.70 dt=150ms rate=1 d_pipe=127");
  pipelines.Line("NHL27HITCHWHY t=4.10 dt=1200ms rate=0 d_pipe=1111");
  Check(pipelines.PipelineSummary==""&&pipelines.EarlyPipelinePauses==2,"no total until gameplay and no duplicates at the same timestamp");
  pipelines.Line("NHL27WHYSUM t=15 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  pipelines.Line("NHL27HITCHWHY t=16 dt=150ms rate=0 d_pipe=100+1+1/4/12");
  pipelines.Line("NHL27HITCHWHY t=17 dt=180ms rate=1 d_pipe=100x");
  Check(pipelines.PipelinePauses==3&&pipelines.EarlyPipelinePauses==2&&pipelines.PipelinePauseMs==1340&&
   pipelines.PipelineSummary.Contains("1340 ms"),"pipeline pauses above 100 ms by session and before first play");
  var postGame=new SessionInfo();
  postGame.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 2 s (flips at rate 1)");
  postGame.Line("NHL27PIPEFIRST kind=graphics ms=995.0 ids=10,20");
  postGame.Line("NHL27WHYSUM t=15 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  postGame.Line("NHL27PIPEFIRST kind=graphics ms=912.3 ids=1324,2028 new_programs=1");
  postGame.Line("NHL27PIPEFIRST kind=graphics ms=1999x");
  postGame.Line("NHL27HITCHWHY t=1239.80 dt=950.0ms rate=1 d_pipe=913.0+0.0+0.0/4/912.3");
  postGame.Line("NHL27PIPESTORE prebuilt=1833 used=1229 rebuilt=0 first_use=6 stored=6");
  Check(postGame.Compile==995&&postGame.FirstUsePeakAfterPlay==912.3&&postGame.PipelinePauseMs==913&&
   postGame.HitchMs==950&&postGame.PipelinePauses==1&&postGame.EarlyPipelinePauses==0&&postGame.Stalls.Count==0&&
   postGame.PipelineSummary.Contains("Nuove pipeline memorizzate    6"),"separate a subsecond post-game first use from startup and frame times");
  pipelines.Truncated=true;
  Check(pipelines.PipelineSummary=="","no misleading totals for partial logs");
  var allocation=new SessionInfo();
  const string accepted="Experiments: threads without a CPU of their own avoid CPUs 0xff0 (24 CPU sets, ok)";
  Check(SessionInfo.ReadbackLine(accepted),"retain Windows CPU sets in long logs");
  allocation.Line(accepted);
  allocation.Line("NHL27ENV mask=0x046d483f755ffdf4 cpus=32");
  Check(allocation.ReadbackNote=="","never infer CPU scheduling from a mask alone");
  allocation.Line("NHL27ENV KYTY_GUEST_OFF_CP_CORES=1");
  Check(allocation.ReadbackNote.EndsWith("separati"),"confirm scheduling with the matching mask and CPU sets");
  foreach(string mask in new[]{"046c483f755ffdf4","046d083f755ffdf4","ff0"}){
   allocation.Line("NHL27ENV mask=0x"+mask+" cpus=32");
   Check(allocation.ReadbackNote.EndsWith("non confermata"),"require both CPU flags "+mask);
  }
  allocation.Line("NHL27ENV mask=0x046d483f755ffdf4 cpus=32");
  foreach(string failure in new[]{accepted.Replace("ok","failed"),accepted.Replace("24","28"),accepted.Replace("0xff0","0x0"),accepted.Replace("0xff0","0xcc0"),"Experiments: default CPU sets cleared"}){
   allocation.Line(accepted);
   allocation.Line(failure);
   Check(allocation.ReadbackNote.EndsWith("non confermata"),"do not advertise a failed or partial CPU-set change");
  }
  var schedule=new SessionInfo();
  schedule.Line("NHL27ENV KYTY_READBACK_QUEUE=1");
  schedule.Line("NHL27ENV mask=0x046c483f755ffdf4 cpus=32");
  Check(schedule.ReadbackNote=="","standard queue settings do not imply early submission");
  schedule.Line("NHL27ENV KYTY_EARLY_SUBMIT_WRITERS=1");
  Check(schedule.ReadbackNote.Contains("non confermato"),"require the active experiment bit");
  schedule.Line("NHL27ENV mask=0x046c483f755ffdf5 cpus=32");
  Check(schedule.ReadbackNote.EndsWith("attivo"),"confirm early submission from Faceoff log");
  schedule.Line("NHL27ENV mask=0x555 cpus=32");
  Check(schedule.ReadbackNote.Contains("non confermato"),"reject incomplete engine mask");
  var transfers=new SessionInfo();
  transfers.Line("NHL27COPY: helpers=0 alone n=24 MiB=128.0 ms=16.0 shared n=1 MiB=4.0 ms=1.0");
  transfers.Line("NHL27COPY: helpers=2 alone n=32 MiB=128.0 ms=16.0 shared n=11 MiB=64.0 ms=4.0");
  transfers.Line("NHL27COPY: helpers=2 alone n=0 MiB=0.0 ms=0.0 shared n=13 MiB=64.0 ms=5.0");
  transfers.Line("NHL27COPY: helpers=3 alone n=99 MiB=1.0 ms=99.0 shared n=0 MiB=9.0 ms=5");
  transfers.Line("NHL27COPY: helpers=2 alone n=4 MiB=100.0 ms=15 shared n=4 MiB=200.0 ms=NaN");
  Check(transfers.SoloCopies.Count==56&&transfers.SoloCopies.MsPerGiB==128,"aggregate bytes before normalising serial copy cost");
  Check(transfers.SharedCopies.Count==24&&transfers.SharedCopies.MsPerGiB==72,"parallel copy totals exclude invalid records and disabled workers");
  var cuts=new SessionInfo();
  cuts.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 2 s (flips at rate 1)");
  cuts.Line("NHL27WHYSUM t=15 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  cuts.Line("NHL27HITCHWHY t=25.09 dt=77ms rate=1 chg=93");
  cuts.Line("NHL27HITCHWHY t=25.22 dt=125ms rate=1 chg=215");
  cuts.Line("NHL27HITCHWHY t=25.36 dt=143ms rate=1 chg=361");
  cuts.Line("NHL27HITCHWHY t=25.53 dt=89ms rate=0 chg=62");
  cuts.Line("NHL27HITCHWHY t=25.80 dt=180ms rate=1 chg=98");
  Check(cuts.SlowChanges==3&&cuts.LongChanges==2&&cuts.ChangeOver50==5&&cuts.ChangeOver100==3,"count a slow rate change once even with rounded timestamps and repeated late frames");
  Check(cuts.ToScene.LongChanges==2&&cuts.ToIce.SlowChanges==1&&cuts.ToIce.LongChanges==0,"keep both directions distinct");
  Check(cuts.ToScene.Excess100==148&&cuts.ToIce.Excess100==0,"measure only the portion of each interval above 100 ms");
  string burst="NHL27HITCHWHY t=26.53 dt=237.2ms rate=1 chg=392 g_read=0.4+0.0+133.8/624/7.0 q_wait=0.0+19.0+0.0/5/18.1";
  cuts.Line(burst);cuts.Line(burst);
  Check(cuts.ToScene.PeakReadRequests==624&&cuts.ToScene.PeakReadHop==133.8&&Math.Abs(cuts.ToScene.Excess100-285.2)<0.001,"one representative frame, without duplicating queue waits or the event");
  cuts.Line("NHL27HITCHWHY t=27.55 dt=101.2ms rate=1 chg=43 g_read=0.0+28.0+0.0/1/28.0");
  Check(cuts.ToScene.PeakReadRequests==624&&cuts.ToIce.PeakReadRequests==0,"retain only the peak frame per direction");
  cuts.Line("NHL27HITCHWHY t=29.18 dt=301.2ms rate=1 chg=58 g_read=120.0");
  Check(cuts.ToScene.PeakReadRequests==0&&cuts.ToScene.PeakReadHop==0,"no speculative costs on incomplete or older data");
  var s=new SessionInfo();
  s.Line("NHL27WHYSUM t=5.00 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  s.Line("NHL27WHYSUM t=10.00 win=5.00 frames=125 slow=0 rate=1 mixed=0 dt=5000");
  s.Line("NHL27WHYSUM t=15.00 win=5.00 frames=267 slow=0 rate=0 mixed=1 dt=5000");
  s.Line("NHL27WHYSUM t=20.00 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=4800");
  s.Line("NHL27HITCHWHY t=20.41 dt=233.1ms rate=1 chg=101");
  Check(s.SceneMinWindows==0&&s.ChangeOver50==0&&s.ChangePeak==0,"wait for a complete action interval after startup");
  s.Line("NHL27WHYSUM t=25.00 win=5.00 frames=297 slow=0 rate=0 mixed=0 dt=5000");
  foreach(string suffix in new[]{""," chg=-1"," chg=1001"," chg=12bad"," chg=10.1"," chg=12345678901234567890"})
   s.Line("NHL27HITCHWHY t=26.10 dt=112.2ms rate=1"+suffix);
  s.Line("NHL27HITCHWHY t=26.15 dt=50ms rate=1 chg=0");
  Check(s.ChangeOver50==0,"ignore bad change ages, gaps outside one second and exact 50 ms");
  s.Line("NHL27HITCHWHY t=26.25 dt=100ms rate=1 chg=1000 g_read=0.0+0.0+33.1/3/33.1 q_wait=0.0+44.9+0.0/3/32.3 d_pipe=25");
  s.Line("NHL27HITCHWHY t=26.40 dt=100.1ms rate=0 chg=0");
  s.Line("NHL27HITCHWHY t=26.40 dt=100.1ms rate=0 chg=0");
  s.Line("NHL27HITCHWHY t=26.38 dt=240.1ms rate=0 chg=130");
  Check(s.ChangeHitches.Reads==1&&s.ChangeHitches.Queue==1&&s.ChangeHitches.Pipeline==0,"readback and queue can overlap, exclude exact 25 ms");
  Check(s.ChangeOver50==2&&s.ChangeOver100==1&&s.ChangePeak==100.1,"rate changes in both directions, strict thresholds and distinct timestamps");
  s.Line("NHL27WHYSUM t=30.00 win=5.00 frames=299 slow=0 rate=1 mixed=0 dt=5000");
  s.Line("NHL27WHYSUM t=35.00 win=5.00 frames=3300 slow=0 rate=1 mixed=0 dt=5000");
  s.Line("NHL27WHYSUM t=40.00 win=5.00 frames=30 slow=0 rate=1 mixed=1 dt=5000");
  s.Line("NHL27WHYSUM t=45.00 win=5.00 frames=183 slow=0 rate=1 mixed=0 dt=5001");
  s.Line("NHL27WHYSUM t=45.00 win=5.00 frames=1 slow=0 rate=1 mixed=0 dt=5001");
  s.Line("NHL27WHYSUM t=50.00 win=5.00 frames=120 slow=0 rate=1 mixed=0 dt=5001x");
  s.Line("NHL27FPS t=25 frame=800 fps=7.0");
  s.Line("NHL27FPS t=52 frame=1600 fps=30.0");
  s.Line("NHL27FPS t=53 frame=1630 fps=29.9");
  s.Line("NHL27FPS t=53 frame=1630 fps=28.0");
  s.Line("NHL27FPS t=55 frame=1691 fps=0.1oops");
  s.Line("NHL27FPS t=56 frame=1751 fps=60.0");
  Check(s.ShortSamples==3&&s.ShortBelow30==1&&s.ShortMin==29.9&&s.ShortMinTime==53&&s.LastFps==60,"short samples include transitions, exclude boot and duplicate or corrupt ticks");
  var fast=new SessionInfo();
  fast.Line("NHL27WHYSUM t=5 win=5.00 frames=150 slow=0 rate=1 mixed=0 dt=5000");
  fast.Line("NHL27WHYSUM t=10 win=5.00 frames=720 slow=0 rate=0 mixed=0 dt=5000");
  fast.Line("NHL27HITCHWHY t=10.30 dt=101ms rate=1 chg=205");
  fast.Line("NHL27WHYSUM t=15 win=5.00 frames=150 slow=0 rate=1 mixed=0 dt=5000");
  Check(fast.ChangeOver50==1&&fast.SceneMinWindows==1&&fast.SceneMinFps==30,"gameplay above 66 FPS enables scene timing");
  Check(s.SceneMinWindows==2&&Math.Abs(s.SceneMinFps-183000.0/5001)<0.00001,"minimum of complete rate 1 intervals uses exact milliseconds");
 }
 static void IceTests(Card c,Setup p,BenchPlan plan,string storage){
  SceneTelemetryTests();
  var replay=Setup.IceProfile(c,p.Game,false,true);
  var standard=Setup.IceProfile(c,p.Game,true,false);
  var match=Setup.MatchProfile(c,p.Game,true);
  Check(match.Upscale=="FSR 2"&&match.UpscaleLabel()=="FSR"&&SessionInfo.ProfileLine(match).Contains(" FSR 2 "),"preserve the saved Faceoff identifier independently of the visible label");
  var matchEnv=match.Env(c);
  DateTime earlier=new DateTime(2026,1,1,12,30,0,DateTimeKind.Utc),later=earlier.AddMinutes(2);
  Check(BenchPlan.PreferManual(match,c,later,earlier)&&!BenchPlan.PreferManual(match,c,earlier,later)&&!BenchPlan.PreferManual(standard,c,later,earlier),"preserve the latest manual match across refresh rates and allow re-enabling auto");
  foreach(var manualSetup in new[]{Setup.CareerProfile(c,p.Game,false),Setup.CareerProfile(c,p.Game,false,true),replay}){
   Check(BenchPlan.PreferManual(manualSetup,c,later,earlier)&&!BenchPlan.PreferManual(manualSetup,c,earlier,later)&&
    !BenchPlan.PreferManual(manualSetup,c,later,later),"honour a newer manual career or replay preset across refresh rates");
  }
  var manualBudget=standard.Copy();
  foreach(int seconds in new[]{15,30,60,120}){
   manualBudget.PrebuildSeconds=seconds;
   Check(BenchPlan.PreferManual(manualBudget,c,later,earlier)==(seconds!=120)&&
    !BenchPlan.PreferManual(manualBudget,c,earlier,later),"preserve the latest custom pipeline budget "+seconds);
  }
  Check(match.MatchesPlayNow()&&!match.MatchesCareer()&&!match.MatchesIce(true)&&!match.MatchesIce(false)&&!plan.Matches(match),"match scale isolated from fixed presets");
  Check(match.Height==2160&&match.Upscale=="FSR 2"&&match.Fifo&&match.Fps==60&&match.Full&&match.Sharp==15&&match.Gen==0&&match.Auto&&match.Game==p.Game,"4K match output");
  Check(!matchEnv.ContainsKey("KYTY_NHL_RES_SCALE")&&!matchEnv.ContainsKey("KYTY_FORCE_FLIP_RATE")&&matchEnv["KYTY_LATE_FLIP_NOW"]=="0"&&matchEnv["KYTY_OUTPUT_1080P"]=="0","no scale polling or replay override");
  Check(standard.Env(c).All(k=>k.Key=="KYTY_NHL_RES_SCALE"||k.Key=="KYTY_READBACK_QUEUE"||matchEnv[k.Key]==k.Value)&&standard.Env(c).Count==matchEnv.Count,"preserve the rest of the 4K preset");
  Check(match.StandardPrebuild&&matchEnv["KYTY_PIPELINE_PREBUILD_MS"]=="120000"&&matchEnv["KYTY_SHADER_PREGEN"]=="1","prepare known shaders and pipelines before play");
  var budget=match.Copy();
  var budgetJson=new System.Web.Script.Serialization.JavaScriptSerializer();
  foreach(int seconds in new[]{15,30,60,120}){
   budget.PrebuildSeconds=seconds;
   string pref=budgetJson.Serialize(budget);
   var restored=Core.DecodeProfile(pref);
   Check(restored.PrebuildSeconds==seconds&&restored.Env(c)["KYTY_PIPELINE_PREBUILD_MS"]==(1000*seconds).ToString(),"persist startup pipeline budget "+seconds);
   foreach(string oldEngine in new[]{"Faceoff 0.60.1","Faceoff 0.70.1"}){
    var oldBudget=Core.DecodeProfile(pref.Replace(Core.FaceoffName,oldEngine));
    Check(oldBudget.PrebuildSeconds==(seconds==60?120:seconds),"migrate only the previous default "+seconds+" on "+oldEngine);
   }
  }
  budget.SetUpscale("FSR 4");
  Check(budget.StandardPrebuild&&budget.PrebuildSeconds==60,"keep the alternate engine budget");
  budget.SetUpscale("FSR 2");
  Check(budget.StandardPrebuild&&budget.PrebuildSeconds==120,"restore Faceoff preparation on engine switch");
  Check(match.SeparateReadback&&matchEnv["KYTY_READBACK_QUEUE"]=="1"&&matchEnv["KYTY_FSR2_CAPTURE"]=="0"&&matchEnv["KYTY_FSR3_CAPTURE"]=="0","use the alternate queue without active shader probes");
  var tested=GPU("AMD Radeon RX 7900 XT|1002|20420|744c");
  tested.Cpu="Intel Core i9-14900K";
  tested.LogicalProcessors=32;
  var accelerated=Setup.MatchProfile(tested,p.Game,true);
  var tuned=accelerated.Env(tested);
  Check(!accelerated.TrackCareer(),"do not label a match as career");
  Check(!accelerated.UseEarlyReadback(tested)&&!tuned.ContainsKey("KYTY_EARLY_SUBMIT_WRITERS")&&
   !tuned.ContainsKey("KYTY_READBACK_WINDOW_KIB")&&tuned["KYTY_READBACK_QUEUE"]=="1",
   "keep the original GPU submission timing in automatic Match mode");
  var earlyCareer=Setup.CareerProfile(tested,p.Game,false);
  var earlyMatch=accelerated.Copy();
  earlyMatch.Commands=CommandPolicy.Standard; // Isolate submission timing from CPU scheduling.
  foreach(bool? choice in new bool?[]{null,false,true}){
   var slot=earlyCareer.Copy();slot.EarlyReadback=choice;
   var directOnce=Setup.StreamProfile(tested,slot,true);
   var directTwice=Setup.StreamProfile(tested,directOnce,true);
   Check(directTwice.EarlyReadback==choice&&directTwice.UseEarlyReadback(tested)==(choice??true)&&
    directOnce.UseEarlyReadback(tested)==directTwice.UseEarlyReadback(tested)&&slot.EarlyReadback==choice,
    "preserve explicit career timing through both direct Apollo setup passes");
  }
  var lightSlot=Setup.CareerProfile(tested,p.Game,false,true);
  foreach(int seconds in new[]{15,30,60,120}){
   var savedLight=lightSlot.Copy();savedLight.PrebuildSeconds=seconds;
   var currentLight=Setup.StreamProfile(tested,Setup.StreamProfile(tested,savedLight,true),true);
   Check(currentLight.PrebuildSeconds==seconds&&currentLight.TrackCareer()&&currentLight.InternalW==2304,
    "startup budget preserves light career tracking during streaming "+seconds);
   var savedMatch=accelerated.Copy();savedMatch.PrebuildSeconds=seconds;
   Check(savedMatch.CanTuneCommands(tested)&&savedMatch.MatchesPlayNow(),"startup budget leaves match commands available "+seconds);
   var oldLight=Core.DecodeProfile(budgetJson.Serialize(savedLight).Replace(Core.FaceoffName,"Faceoff 0.60.1"));
   Check(Setup.StreamProfile(tested,oldLight,true).InternalW==2304&&oldLight.PrebuildSeconds==(seconds==60?120:seconds),
    "preserve legacy career scale when upgrading from 0.60.1 "+seconds);
  }
  foreach(bool lightScale in new[]{false,true})foreach(bool? timing in new bool?[]{null,false,true}){
   var fixedSource=Setup.CareerProfile(tested,p.Game,true,lightScale);
   fixedSource.EarlyReadback=timing;
   var preview=Setup.StreamProfile(tested,fixedSource,false);
   var directPlay=Setup.StreamProfile(tested,fixedSource,true);
   Check(preview.MatchesCareer()&&preview.Auto&&!directPlay.Auto&&preview.InternalW==fixedSource.InternalW&&
    preview.InternalH==fixedSource.InternalH&&preview.EarlyReadback==timing&&preview.UseEarlyReadback(tested)==fixedSource.UseEarlyReadback(tested)&&
    preview.Env(tested).OrderBy(k=>k.Key).SequenceEqual(directPlay.Env(tested).OrderBy(k=>k.Key)),
    "Apollo launcher and direct play preserve the same GPU timing and scale "+lightScale+" "+timing);
  }
  var lightDirect=Setup.StreamProfile(tested,Setup.StreamProfile(tested,lightSlot,true),true);
  Check(lightDirect.InternalW==2304&&lightDirect.InternalH==1296&&!lightDirect.UseEarlyReadback(tested)&&
   lightDirect.Env(tested)["KYTY_READBACK_QUEUE"]=="0","Apollo keeps the light career render load and timing");
  var otherRadeon=GPU("AMD Radeon RX 7900 XTX|1002|24576|744c");
  var otherLight=Setup.StreamProfile(otherRadeon,Setup.CareerProfile(otherRadeon,p.Game,false,true),true);
  Check(otherLight.InternalW==2304&&!otherLight.Env(otherRadeon).ContainsKey("KYTY_EARLY_SUBMIT_WRITERS"),
   "preserve the lower stream resolution independently of GPU readback support");
  var genericStream=Setup.StreamProfile(tested,Setup.Preset(tested,3),true);
  Check(!genericStream.UseEarlyReadback(tested)&&!Setup.StreamProfile(tested,genericStream,true).UseEarlyReadback(tested),
   "enabling FIFO for streaming alone does not request early submission");
  foreach(var sample in new[]{earlyCareer,earlyMatch}){
   sample.EarlyReadback=false;
   var normal=sample.Env(tested);
   Check(!normal.ContainsKey("KYTY_EARLY_SUBMIT_WRITERS"),"standard readback disables the override");
   sample.EarlyReadback=true;
   var early=sample.Env(tested);
   Check(early["KYTY_EARLY_SUBMIT_WRITERS"]=="1"&&early["KYTY_READBACK_QUEUE"]=="1"&&
    early.Count==normal.Count+1&&normal.All(k=>k.Key=="KYTY_READBACK_QUEUE"||early[k.Key]==k.Value),"do not change resolution, rate, pipelines or sharpening");
   var restore=new System.Web.Script.Serialization.JavaScriptSerializer();
   var round=restore.Deserialize<Setup>(restore.Serialize(sample));
   Check(round.EarlyReadback==true&&round.UseEarlyReadback(tested),"persist GPU scheduling for the selected setup");
   round.Full=false;round.TemporaryUhd=false;round.Exact=true;
   Check(round.Env(tested)["KYTY_EARLY_SUBMIT_WRITERS"]=="1","same scheduling for a 1:1 window");
   Check(!sample.CanScheduleReads(GPU("AMD Radeon RX 7900 XTX|1002|24576|744c")),"exclude other models sharing a chip ID");
   round.SetHeight(1080,tested);
   Check(!round.Env(tested).ContainsKey("KYTY_EARLY_SUBMIT_WRITERS"),"leave HD profiles unaffected");
  }
  earlyMatch.SetQuality(3);
  Check(!earlyMatch.CanScheduleReads(tested)&&earlyMatch.Env(tested)["KYTY_READBACK_QUEUE"]=="0","honor the regular in-game scale queue");
  earlyCareer.UnlockScenes=true;
  Check(!earlyCareer.CanScheduleReads(tested),"leave unlocked replay mode unaffected");
  foreach(bool light in new[]{false,true}){
   var fixedCareer=Setup.CareerProfile(tested,p.Game,false,light);
   var fixedEnv=fixedCareer.Env(tested);
   Check(fixedCareer.TrackCareer()&&fixedCareer.MatchesCareer()&&fixedEnv["KYTY_LAZY_SHARED_WRITES_RATES"]=="all"&&
    !fixedEnv.ContainsKey("KYTY_LAZY_SHARED_WRITES_HOLD_MS")&&fixedEnv["KYTY_READBACK_QUEUE"]==(light?"0":"1")&&
    fixedEnv.ContainsKey("KYTY_EARLY_SUBMIT_WRITERS")==!light&&!fixedEnv.ContainsKey("KYTY_COPY_THREADS"),
    "auto readback for the tested Quality profile only");
   var revert=fixedCareer.Copy();revert.EarlyReadback=false;
   var oldPolicy=revert.Env(tested);
   Check(!oldPolicy.ContainsKey("KYTY_EARLY_SUBMIT_WRITERS")&&oldPolicy["KYTY_READBACK_QUEUE"]=="0"&&
    BenchPlan.PreferManual(revert,tested,later,earlier)&&!BenchPlan.PreferManual(revert,tested,earlier,later),
    "preserve a manual fallback across reload and refresh changes");
   fixedCareer.Full=false;fixedCareer.TemporaryUhd=false;fixedCareer.Exact=true;
   fixedEnv["KYTY_WINDOW_MAXIMIZED"]="0";
   Check(fixedCareer.TrackCareer()&&!fixedCareer.MatchesCareer()&&fixedCareer.Env(tested).OrderBy(k=>k.Key).SequenceEqual(fixedEnv.OrderBy(k=>k.Key)),"keep career checks in a 1:1 test window");
   fixedCareer.SetHeight(1080,tested);
   Check(!fixedCareer.TrackCareer(),"a resized profile clears the 4K career label");
  }
  Check(accelerated.CopyWorkers(tested)==2&&tuned["KYTY_COPY_THREADS"]=="2","parallel large image copies on the tested 4K system");
  Check(!tuned.ContainsKey("KYTY_COPY_AB")&&!tuned.ContainsKey("KYTY_URGENT_DIRECT")&&!tuned.ContainsKey("KYTY_FORCE_FLIP_RATE"),"never ship alternating diagnostics or unlocked replays in the match preset");
  Check(!tuned.ContainsKey("KYTY_SUBMIT_SPLIT_DRAWS")&&!tuned.ContainsKey("KYTY_SUBMIT_SPLIT_US")&&!tuned.ContainsKey("KYTY_LAZY_SHARED_WRITES_HOLD_MS"),"keep experimental cut timing out of Match");
  var streamCopies=Setup.StreamProfile(tested,accelerated,true);
  Check(streamCopies.CopyWorkers(tested)==2&&!streamCopies.TemporaryUhd&&streamCopies.Env(tested)["KYTY_COPY_THREADS"]=="2","preserve parallel copies for Apollo");
  foreach(string cpu in new[]{"i9-14900KF","Intel Core i9-14900K","i9 14900K"}){tested.Cpu=cpu;Check(accelerated.CopyWorkers(tested)==2,"validated processor family "+cpu);}
  foreach(string cpu in new[]{"i9-14900HX","i9-14900KS","i9-14900","i5-12400",""}){tested.Cpu=cpu;Check(accelerated.CopyWorkers(tested)==0,"keep defaults on other processors "+cpu);}
  tested.Cpu="Intel Core i9-14900K";
  var automaticReads=Setup.CareerProfile(tested,p.Game,false);
  foreach(string processor in new[]{"i9-14900K","Core i9-14900KF","Core i9-14900HX","i9-14900KS",""}){
   tested.Cpu=processor;
   Check(automaticReads.UseEarlyReadback(tested)==(processor=="i9-14900K"||processor=="Core i9-14900KF"),"only the tested desktop CPU family uses automatic scheduling");
  }
  tested.Cpu="Intel Core i9-14900K";
  const string commandKey="KYTY_GUEST_OFF_CP_CORES";
  var separate=accelerated.Copy();separate.Commands=CommandPolicy.SeparateCores;
  var dedicated=separate.Env(tested);
  Check(!tuned.ContainsKey(commandKey)&&!streamCopies.Env(tested).ContainsKey(commandKey)&&
   dedicated[commandKey]=="1"&&Setup.StreamProfile(tested,separate,true).Env(tested)[commandKey]=="1"&&
   !tuned.ContainsKey("KYTY_DIRECT_GPU_READS")&&tuned["KYTY_PERF_STATS"]=="0",
   "scope CPU scheduling to 4K Match without experimental mapped reads");
  var classic=accelerated.Copy();classic.Commands=CommandPolicy.Standard;
  Check(BenchPlan.PreferManual(classic,tested,later,earlier),"preserve the manual CPU preference across benchmark results");
  var baseline=classic.Env(tested);
  var quieter=accelerated.Copy();quieter.Commands=CommandPolicy.SingleWait;
  var quietEnv=quieter.Env(tested);
  const string traceKey="KYTY_HOP_TRACE_MS";
  var trace=new SessionInfo();
  trace.Line("NHL27ENV KYTY_HOP_TRACE_MS=0");
  Check(trace.ReadbackNote.Contains("Attesa singola"),"show the requested single wait in diagnostics");
  Check(!baseline.ContainsKey(traceKey)&&!dedicated.ContainsKey(traceKey)&&quietEnv[traceKey]=="0"&&
   quietEnv.Count==baseline.Count+1&&baseline.All(k=>quietEnv[k.Key]==k.Value)&&
   !quietEnv.ContainsKey(commandKey),"remove only the hop trace, retain frame diagnostics");
  Check(accelerated.ActiveCommands(tested)==CommandPolicy.Standard&&
   Setup.StreamProfile(tested,quieter,true).ActiveCommands(tested)==CommandPolicy.SingleWait,"default and explicit command policies");
  const string splitKey="KYTY_SUBMIT_SPLIT_US";
  var shortBatches=accelerated.Copy();shortBatches.Commands=CommandPolicy.ShortBatches;
  var batch=shortBatches.Env(tested);
  Check(batch[splitKey]=="1500"&&batch.Count==quietEnv.Count+1&&quietEnv.All(k=>batch[k.Key]==k.Value)&&
   !batch.ContainsKey("KYTY_SUBMIT_SPLIT_DRAWS")&&!dedicated.ContainsKey(splitKey),"split only elapsed recording time");
  Check(Setup.StreamProfile(tested,shortBatches,true).Env(tested)[splitKey]=="1500","keep short batches for streaming");
  var shortTrace=new SessionInfo();
  shortTrace.Line("NHL27ENV KYTY_SUBMIT_SPLIT_US=1500");
  Check(shortTrace.ReadbackNote==""&&SessionInfo.ReadbackLine("NHL27ENV KYTY_SUBMIT_SPLIT_US=1500"),"a split alone is not the launcher profile");
  shortTrace.Line("NHL27ENV KYTY_HOP_TRACE_MS=0");
  Check(shortTrace.ReadbackNote.Contains("Invii brevi"),"report a requested setting, not a measured submission interval");
  foreach(Action<Setup> change in new Action<Setup>[] {x=>x.EarlyReadback=true,x=>x.ParallelCopies=false,x=>x.Sharp=14,x=>x.SeparateReadback=false}){
   var other=shortBatches.Copy();change(other);
   Check(!other.Env(tested).ContainsKey(splitKey)&&!other.Env(tested).ContainsKey(traceKey),"restore both overrides outside Match");
  }
  var invalidPolicy=accelerated.Copy();invalidPolicy.Commands=(CommandPolicy)99;
  Check(invalidPolicy.ActiveCommands(tested)==CommandPolicy.Standard,"fall back safely on unknown profile settings");
  Check(!baseline.ContainsKey(commandKey)&&dedicated.Count==baseline.Count+1&&baseline.All(k=>k.Value==dedicated[k.Key]),
   "restore the previous profile with one switch, including the two image copy workers");
  var savedCore=new System.Web.Script.Serialization.JavaScriptSerializer();
  Check(savedCore.Deserialize<Setup>(savedCore.Serialize(shortBatches)).ActiveCommands(tested)==CommandPolicy.ShortBatches&&
   (int)CommandPolicy.SingleWait==2&&(int)CommandPolicy.SeparateCores==1,"preserve saved command IDs");
  Check(savedCore.Deserialize<Setup>(savedCore.Serialize(classic)).Commands==CommandPolicy.Standard&&
   !Setup.StreamProfile(tested,classic,true).Env(tested).ContainsKey(commandKey),"preserve the manual CPU choice on reload and direct streaming");
  foreach(string cpu in new[]{"i9-14900KF","Intel Core i9-14900K","i9-14900HX","i9-14900KS",""}){
   tested.Cpu=cpu;
   Check(separate.UseCommandCores(tested)==(cpu=="i9-14900KF"||cpu=="Intel Core i9-14900K"),"CPU allowlist "+cpu);
  }
  tested.Cpu="Intel Core i9-14900K";
  tested.LogicalProcessors=24;
  Check(!separate.Env(tested).ContainsKey(commandKey),"skip alternate topologies");
  tested.LogicalProcessors=32;
  var untuned=accelerated.Copy();untuned.Commands=CommandPolicy.SeparateCores;
  untuned.EarlyReadback=true;
  Check(!untuned.Env(tested).ContainsKey(commandKey),"avoid combining other scheduling experiments");
  untuned.EarlyReadback=null;untuned.Sharp=14;
  Check(!untuned.Env(tested).ContainsKey(commandKey)&&!automaticReads.Env(tested).ContainsKey(commandKey),
   "leave edited graphics settings and Career alone");
  untuned.Sharp=15;untuned.SeparateReadback=false;
  Check(!untuned.Env(tested).ContainsKey(commandKey),"require the tested queue");
  var otherModel=GPU("AMD Radeon RX 7900 XTX|1002|24400|744c");
  otherModel.Cpu=tested.Cpu;otherModel.LogicalProcessors=32;
  Check(!separate.UseCommandCores(otherModel),"do not infer the XT from the PCI ID");
  var single=separate.Copy();single.ParallelCopies=false;
  var original=single.Env(tested);
  quieter.SetHeight(1080,tested);
  Check(!quieter.Env(tested).ContainsKey(traceKey),"do not suppress tracing outside the target profile");
  Check(!original.ContainsKey("KYTY_COPY_THREADS")&&original.All(k=>k.Value==baseline[k.Key])&&baseline.Count==original.Count+1,"single thread also returns to standard CPU placement");
  var copiesJson=new System.Web.Script.Serialization.JavaScriptSerializer();
  Check(copiesJson.Deserialize<Setup>(copiesJson.Serialize(single)).ParallelCopies==false,"manual off survives a restart");
  var explicitMode=Setup.CareerProfile(tested,p.Game,false);
  Check(explicitMode.CopyWorkers(tested)==0,"preserve the fixed-scale career presets");
  foreach(bool manual in new[]{true,false}){
   explicitMode.ParallelCopies=manual;
   Check(BenchPlan.PreferManual(explicitMode,tested,later,earlier)&&!BenchPlan.PreferManual(explicitMode,tested,earlier,later),"preserve the latest fixed profile with an explicit copy mode across display refresh rates");
  }
  explicitMode.ParallelCopies=true;
  Check(explicitMode.CopyWorkers(tested)==2,"manual parallel copies in career");
  explicitMode.SetFrameTarget(60,true,true);
  Check(!explicitMode.Env(tested).ContainsKey("KYTY_COPY_THREADS"),"no override in experimental replay mode");
  explicitMode.SetFrameTarget(60,true,false);explicitMode.SetHeight(1080,tested);
  Check(!explicitMode.Env(tested).ContainsKey("KYTY_COPY_THREADS")&&!BenchPlan.PreferManual(explicitMode,tested,later,earlier),"no override outside 4K");
  var compatible=match.Copy();compatible.SetQuality(3);
  var compatibleEnv=compatible.Env(c);
  Check(!compatible.SeparateReadback&&compatible.GameScale&&compatibleEnv["KYTY_READBACK_QUEUE"]=="0"&&compatibleEnv.Count==matchEnv.Count&&matchEnv.All(k=>k.Key=="KYTY_READBACK_QUEUE"||compatibleEnv[k.Key]==k.Value),"one switch restores the first two 4K match runs");
  foreach(string model in new[]{"7900 XTX","7900 GRE","9070 XT"}){
   var other=GPU("AMD Radeon RX "+model+"|1002|20420|744c");
   Check(!Setup.MatchReadback(other)&&Setup.MatchProfile(other,p.Game,true).Env(other)["KYTY_READBACK_QUEUE"]=="0","retain standard queue on "+model);
  }
  var serialized=new System.Web.Script.Serialization.JavaScriptSerializer();
  var saved=serialized.Deserialize<Setup>(serialized.Serialize(match));
  Check(saved.MatchesPlayNow()&&saved.SeparateReadback&&!saved.Env(c).ContainsKey("KYTY_NHL_RES_SCALE")&&saved.Detail.Contains("3840")&&!saved.Detail.Contains("2560"),"persist game scaling without fixed dimensions");
  saved.SetQuality(1);
  Check(!saved.GameScale&&!saved.SeparateReadback&&saved.Env(c)["KYTY_READBACK_QUEUE"]=="0"&&saved.Env(c)["KYTY_NHL_RES_SCALE"]=="0.8824","manual scaling restored");
  saved=match.Copy();saved.SetHeight(1440,c);
  Check(!saved.GameScale&&saved.Env(c).ContainsKey("KYTY_NHL_RES_SCALE"),"clear game scaling outside 4K");
  saved=match.Copy();saved.SetFrameTarget(120,false,false);
  Check(!saved.GameScale&&saved.Env(c)["KYTY_NHL_RES_SCALE"]=="1.0000","120 Hz uses the selected fixed resolution");
  bool refused=false;
  try{saved.SetQuality(3);}catch(ArgumentOutOfRangeException){refused=true;}
  Check(refused&&!saved.GameScale&&saved.Quality==0,"reject unsupported game scaling without changing profile");
  saved=match.Copy();saved.SetUpscale("XeSS");
  Check(!saved.GameScale&&saved.Env(c).ContainsKey("KYTY_NHL_RES_SCALE"),"restore fixed XeSS preset");
  saved=match.Copy();saved.SetFrameTarget(60,true,true);
  Check(!saved.GameScale&&!saved.DeferLateFlip&&saved.Env(c)["KYTY_FORCE_FLIP_RATE"]=="0","replay timing independent of match preset");
  var scaleInfo=new SessionInfo();scaleInfo.Line("Launcher resolution_scale=game extra");
  Check(!scaleInfo.GameScale,"reject appended configuration data");
  scaleInfo.Line("Launcher resolution_scale=game");scaleInfo.Line("Unhandled host exception: type=3");
  Check(scaleInfo.GameScale&&scaleInfo.CrashJson().Contains("\"resolutionScale\": \"game\""),"redacted game scale in report");
  Directory.CreateDirectory(storage);
  var longLog=Path.Combine(storage,"long-uhd.log");
  using(var log=new StreamWriter(longLog)){
   log.WriteLine(SessionInfo.ProfileLine(match));log.WriteLine(SessionInfo.PresentationLine(match));
   log.WriteLine("Launcher resolution_scale=game");log.WriteLine(screen(3840,2160));
   log.WriteLine("Launcher renderer_cleanup=requested");
   log.WriteLine("Game cheat: matched Engine.Render.Core2.PlatformPs5.prx with source base 0x0");
   log.WriteLine("Successfully applied cheat: PuckLabs renderer cleanup v1");
   string filler=new string('x',4095);
   for(int i=0;i<3200;i++)log.WriteLine(filler);
   log.WriteLine("NHL27FLIPRATE: handle=1 rate=0 -> 1");
   log.WriteLine("NHL27WHYSUM t=600 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  }
  bool large;
  var logTail=Core.ParseLog(longLog,out large);
  Check(logTail.CleanupStatus=="active","keep both renderer markers across a log gap");
  Check(large&&logTail.Truncated&&logTail.GameScale&&logTail.PresentationTiming=="deferred"&&logTail.UnknownWindows==1&&logTail.UHDWindows==0,"keep scaling and timing across a log gap but discard stale presentation");
  var opts=replay.Env(c);
  Check(replay.MatchesIce(true)&&!standard.MatchesIce(true)&&standard.MatchesIce(false)&&!replay.MatchesIce(false),"separate UHD buttons");
  Check(!replay.Auto&&replay.Game==p.Game&&replay.TemporaryUhd==standard.TemporaryUhd&&replay.InternalW==2259&&replay.InternalH==1271,"balanced UHD replay dimensions and user options");
  Check(opts["KYTY_NHL_RES_SCALE"]=="0.8824"&&opts["KYTY_FORCE_FLIP_RATE"]=="0"&&opts["KYTY_FSR_SHARPNESS"]=="0.15"&&opts["KYTY_DLSSG"]=="0"&&opts["KYTY_READBACK_QUEUE"]=="0"&&!plan.Matches(replay),"replay GPU settings and opt-in");
  var career=Setup.CareerProfile(c,replay.Game,replay.Auto);
  var careerEnv=career.Env(c);
  Check(career.MatchesCareer()&&!standard.MatchesCareer()&&!replay.MatchesCareer()&&!career.MatchesIce(false),"career button is distinct");
  Check(career.Game==replay.Game&&career.Auto==replay.Auto&&career.TemporaryUhd==standard.TemporaryUhd,"career retains game and download options");
  career.Game=storage;
  Check(career.InternalW==2560&&career.InternalH==1440&&career.Height==2160&&career.Args().Contains("--present-mode Fifo"),"career output and input");
  Check(careerEnv["KYTY_NHL_RES_SCALE"]=="1.0000"&&careerEnv["KYTY_FSR1"]=="0"&&careerEnv["KYTY_FSR_SHARPNESS"]=="0.00","career render and sharpening");
  Check(!careerEnv.ContainsKey("KYTY_FORCE_FLIP_RATE")&&!careerEnv.ContainsKey("KYTY_LATE_FLIP_NOW")&&careerEnv["KYTY_READBACK_QUEUE"]=="0","career frame timing");
  Check(SessionInfo.CareerLine(null,null)=="Launcher career=unknown","career reading unavailable");
  var careerInfo=new SessionInfo();
  Check(careerInfo.CareerNote=="","legacy log has no career comparison");
  careerInfo.Line("Launcher career=changed malicious");
  Check(careerInfo.CareerNote=="","ignore malformed career signal");
  foreach(string status in new[]{"created","changed","unchanged","unknown"}){
   careerInfo.Line("Launcher career="+status);
   Check(careerInfo.CareerStatus==status&&careerInfo.CareerNote.Contains("Continue")&&careerInfo.SessionSummary.Contains(careerInfo.CareerNote),"qualified career comparison "+status);
  }
  var late=replay.Copy();
  late.DeferLateFlip=true;
  bool badTiming=false;try{late.Env(c);}catch(Exception){badTiming=true;}
  Check(badTiming,"reject conflicting replay timing");
  late.MatchReplayTiming();
  Check(!late.DeferLateFlip&&!late.Env(c).ContainsKey("KYTY_LATE_FLIP_NOW")&&late.MatchesIce(true),"restore standard late flip for UHD Replay");
  late.SetHeight(1440,c);late.DeferLateFlip=true;late.MatchReplayTiming();
  Check(late.DeferLateFlip,"preserve lower resolution trials");
  late.SetHeight(2160,c);
  Check(!late.DeferLateFlip&&late.UnlockScenes,"clear late flip on resolution change");
  var otherTiming=standard.Copy();otherTiming.DeferLateFlip=true;otherTiming.MatchReplayTiming();
  var faultTrial=new SessionInfo();faultTrial.Line(SessionInfo.ProfileLine(standard));
  faultTrial.Line("Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027");
  Check(!faultTrial.CanTryDeferred(standard),"no timing recommendation for unconfirmed timing");
  faultTrial.Line("NHL27LATEFLIP: n=31");
  Check(faultTrial.CanTryDeferred(standard)&&faultTrial.CanTryDeferred(otherTiming)&&!faultTrial.CanTryDeferred(replay),"offer native trial only for non-replay profiles");
  var safeFinish=Setup.FinishTrial(c,otherTiming);
  Check(safeFinish.Height==1080&&safeFinish.Upscale=="Nativo"&&safeFinish.Fps==60&&safeFinish.DeferLateFlip&&!safeFinish.Full&&!safeFinish.Fifo&&safeFinish.Sharp==0&&!safeFinish.TemporaryUhd&&!safeFinish.UnlockScenes,"use the exact windowed profile that returned to Play Now");
  Check(safeFinish.Game==otherTiming.Game&&safeFinish.Auto==otherTiming.Auto&&otherTiming.Height==2160&&otherTiming.Fifo&&otherTiming.Full,"finish trial preserves saved profile and location");
  faultTrial.Line("Launcher presentation=deferred");
  Check(faultTrial.CanTryDeferred(otherTiming),"UHD failure with deferred timing still offers native trial");
  var baseEnv=standard.Env(c);var trialEnv=otherTiming.Env(c);
  Check(trialEnv.Count==baseEnv.Count+1&&baseEnv.All(v=>trialEnv[v.Key]==v.Value),"preserve the rest of the profile");
  var nativeTrial=Setup.Preset(c,1);
  Check(!faultTrial.CanTryDeferred(nativeTrial),"do not mix native and UHD sessions");
  faultTrial.Line("VK_ERROR_DEVICE_LOST");
  Check(!faultTrial.CanTryDeferred(standard),"do not recommend frame timing for a lost device");
  Check(otherTiming.Env(c)["KYTY_LATE_FLIP_NOW"]=="0","leave standard experimental setting alone");
  var display=new Card{Known=true,W=1920,H=1080,Hz=60};
  var unsupported=match.Copy();unsupported.TemporaryUhd=false;
  Check(unsupported.NeedsDisplayWarning(display),"warn before reducing Play Now image to 1080p");
  unsupported.Full=false;unsupported.Exact=true;
  Check(!unsupported.NeedsDisplayWarning(display)&&!unsupported.CanShowUhd60(display),"exact test window not a confirmed UHD desktop");
  var stream=Setup.StreamProfile(c,unsupported,true);
  Check(stream.MatchesPlayNow()&&stream.SeparateReadback&&!stream.Env(c).ContainsKey("KYTY_NHL_RES_SCALE")&&stream.Full&&!stream.Exact&&!stream.TemporaryUhd&&!stream.Auto&&stream.Game==match.Game&&unsupported.Exact&&unsupported.Auto,"direct Apollo launch preserves game scaling without altering the local slot");
  Check(Setup.StreamProfile(c,match,false).Auto&&!Setup.StreamProfile(c,standard,false).Fifo&&Setup.StreamProfile(c,standard,true).Fifo,"keep existing stream settings for fixed profiles");
  var checkScreen=replay.Copy();checkScreen.TemporaryUhd=false;
  Check(!checkScreen.CanShowUhd60(display),"do not mark downsampled output as UHD");
  checkScreen.TemporaryUhd=true;
  Check(checkScreen.CanShowUhd60(display),"temporary desktop requested");
  display.Hz=30;Check(!checkScreen.CanShowUhd60(display),"low refresh even with temporary desktop");
  checkScreen.TemporaryUhd=false;display.W=7680;display.H=2160;
  Check(!checkScreen.CanShowUhd60(display),"low refresh even on UHD");
  display.Hz=240;Check(checkScreen.CanShowUhd60(display),"usable centered UHD output");
  replay.ScalePct=64;Check(!replay.MatchesIce(true),"custom scaling clears preset");
  var small=Card.Parse("SYS|i9|32508|1920|1080|240|1\nGPU|AMD Radeon RX 7800 XT|1002|12288|2450");
  Check(!Setup.OffersReplay4K(small)&&!Setup.IceProfile(small,p.Game,true,true).UnlockScenes,"replay preset guard");
  var q=p.Copy();var env=q.Env(c);
  Check(Core.ProfileSetup(c,3).Sharp==Setup.IceSharp&&Core.ProfileSetup(c,1).Sharp==0,"local UHD profile, manual slot defaults");
  Check(q.Sharp==15&&env["KYTY_FSR1"]=="1"&&env["KYTY_FSR_SHARPNESS"]=="0.15"&&q.InternalH==1440&&q.InternalW==2560,"UHD local sharpening");
  Check(!env.ContainsKey("KYTY_FORCE_FLIP_RATE")&&!q.UnlockScenes,"original timing by default");
  q.UnlockScenes=true;
  env=q.Env(c);
  Check(env["KYTY_FORCE_FLIP_RATE"]=="0"&&env["KYTY_MENU_VBLANK_HZ"]=="0"&&env["KYTY_PLAY_VBLANK_HZ"]=="0"&&env["KYTY_DLSSG"]=="0"&&!plan.Matches(q),"scene test separate from auto timing");
  var js=new System.Web.Script.Serialization.JavaScriptSerializer();
  Check(js.Deserialize<Setup>(js.Serialize(q)).UnlockScenes&&!js.Deserialize<Setup>("{}").UnlockScenes,"scene preference and legacy profile");
  foreach(string mode in new[]{"XeSS","DLSS","Nativo","FSR 4"}){
   var other=q.Copy();other.SetUpscale(mode);Check(!other.UnlockScenes,"clear scenes "+mode);
  }
  for(int i=0;i<3;i++){
   var invalid=q.Copy();
   if(i==0)invalid.Fifo=false;else if(i==1)invalid.Fps=120;else invalid.Upscale="XeSS";
   bool rejected=false;try{invalid.Check(c);}catch{rejected=true;}
   Check(rejected,"unsupported scene timing "+i);
  }
  var s=new SessionInfo();
  s.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 5.0 s flips=1 (flips at rate 0)");
  s.Line("NHL27HITCHWHY t=6.00 dt=51.0ms rate=1 d_pipe=33.0+0.0+0.0/2/21.0 g_read=0.0+20.0+6.0/2/20.0 q_wait=0.0+25.0+0.0/1/25.0");
  s.Line("NHL27HITCHWHY t=8.00 dt=50.0ms rate=1 d_pipe=43.0");
  s.Line("NHL27HITCHWHY t=9.00 dt=55.0ms rate=0 q_wait=0.0+32.0+0.0/1/32.0");
  Check(s.SceneHitches.Pipeline==1&&s.SceneHitches.Reads==1&&s.SceneHitches.Queue==0&&s.PlayHitches.Queue==1&&s.PipeMs==43,"GPU waits by requested rate");
  s.Line("NHL27WHYSUM t=10.00 win=5.00 frames=224 slow=0 rate=1 mixed=0 dt=5000");
  s.Line("NHL27WHYSUM t=15.00 win=5.00 frames=300 slow=0 rate=1 mixed=1 dt=5000");
  Check(s.Turns==0&&s.SceneFrames==224&&s.SceneSeconds==5&&s.ScenesUnlocked&&s.SceneSummary.Contains("FIFO + Replay"),"live scene cadence excludes transitions");
  s.Line("NHL27FSR version=1 status=RCAS 3840x2160 -> 3840x2160 sharpness=0.15");
  Check(s.Filters.Contains("15%"),"RCAS confirmed");s.Line("NHL27FSR version=1 status=fallback (HDR, format or aspect)");
  Check(s.RCAS<0,"RCAS no longer active");
  s.Line("NHL27HITCHWHY t=15.12 dt=101.5ms rate=0 chg=155");
  s.Line("NHL27WHYSUM t=20.00 win=5.00 frames=267 slow=0 rate=0 mixed=0 dt=5000");
  s.Line("NHL27FRAMETIME t=20 frames=267 avg_fps=53.4 max=37.4ms over20=3 over34=1 over50=0");
  Check(s.ActionPeak==101.5&&s.ActionOver50==1&&s.RecentAction.Peek().Over50==1,"same lost peak in session graph");
  var gap=Scenario(plan,p,300,0);Send(gap,20,190,0,1);
  for(int j=0;j<2;j++)gap.Line("NHL27HITCHWHY t=100.12 dt=101.5ms rate=0 chg=155");
  gap.Line("NHL27HITCHWHY t=101.25 dt=203.0ms rate=1");
  Send(gap,21,267);
  Check(gap.Sample.Peak==101.5&&gap.Sample.Over50==1&&gap.Sample.WithLongFrame==1,"lost hitch after mixed window");
  gap.Line("NHL27HITCHWHY t=105.05 dt=181.5ms rate=0");
  Send(gap,22,300,0,0,1);
  Check(gap.Sample.Over50==1&&gap.Sample.Peak==101.5,"no overlap or double count");
  var folder=Path.Combine(storage,"trim");
  var moved=p.Copy();moved.Game=Path.Combine(folder,"second");
  var auto=new BenchPlan(c,moved,1,true,folder);
  Check(auto.Matches(moved)&&auto.State.Last==null,"new folder keeps Auto without carrying telemetry");
  auto.Set(false,false);
  Check(!new BenchPlan(c,moved,1,true,folder).State.Enabled,"known folder restores manual choice");
  var b=new BenchPlan(c,p,1,true,folder);
  var dip=Scenario(b,p,289).Sample;
  Check(b.Finish(dip,0)&&b.State.TrimUhd&&b.State.Level==0&&b.State.Decision=="down","mild recurring drops");
  b=new BenchPlan(c,p,1,false,folder);
  var m=b.Target(p);
  Check(m.ScalePct==64&&m.Height==2160&&m.InternalH==1382&&b.Matches(m)&&!b.Matches(p)&&!b.Finish(dip,0),"trim persisted and stale results discarded");
  b.Set(false,false);b.Set(true,false);Check(b.State.TrimUhd,"resume trimmed");
  for(int i=0;i<5;i++)Check(b.Finish(Scenario(b,p,300).Sample,0)&&b.State.TrimUhd==(i<4),"return from 64% "+i);
  Check(b.Matches(p)&&b.State.Decision=="up","full detail restored");
  Check(b.Finish(dip,0)&&b.Finish(Scenario(b,m,288).Sample,0)&&!b.State.TrimUhd&&b.State.Level==1&&b.Target(p).ScalePct==0,"persistent drops to balanced");
  b.Set(true,true);var tail=Scenario(b,p,300,144);for(int i=164;i<176;i++)Send(tail,i,220);
  Check(b.Finish(tail.Sample,0)&&b.State.Level==1&&!b.State.TrimUhd,"severe late slowdown bypasses 64%");
 }
 static void XessFifoTests(Card card,Setup source,BenchPlan plan){
  var x=source.Copy();x.Game=Path.Combine(Environment.CurrentDirectory,"local game");x.SetUpscale("XeSS");
  Check(x.Fifo&&x.SupportsFifo()&&!plan.Matches(x),"manual XeSS retains FIFO, separate from automatic FSR 2");
  var js=new System.Web.Script.Serialization.JavaScriptSerializer();
  var saved=js.Deserialize<Setup>(js.Serialize(x));
  saved.Check(card);
  Check(saved.Fifo&&saved.Fps==60&&saved.Upscale=="XeSS"&&saved.Height==2160,"XeSS FIFO profile round trip");
  var env=saved.Env(card);
  Check(saved.Args().EndsWith(" --present-mode Fifo")&&env["KYTY_XESS"]=="1"&&env["KYTY_DLSS"]=="0"&&
        env["KYTY_DLSSG"]=="0"&&env["KYTY_FSR4"]=="0"&&Core.Pack(saved)=="rc17-xess"&&Core.Files(saved).ContainsKey("libxess.dll"),"Faceoff XeSS FIFO launch");
  var report=new SessionInfo();
  report.Line(SessionInfo.ProfileLine(saved));
  Check(report.SessionSummary.Contains("Faceoff 2160p XeSS 60 FPS FIFO=True"),"XeSS FIFO diagnostics");
  x.Fifo=false;x.SetUpscale("FSR 2");x.SetUpscale("XeSS");x.Check(card);
  Check(!x.Fifo&&!x.Args().Contains("--present-mode"),"old XeSS profile stays unsynchronized");
  x.Fifo=true;x.SetUpscale("FSR 2");x.Check(card);
  Check(x.Fifo&&x.Env(card)["KYTY_XESS"]=="0","FIFO survives return to FSR 2");
  foreach(string mode in new[]{"Nativo","FSR 4","DLSS"}){
   x=saved.Copy();x.SetUpscale(mode);
   Check(!x.Fifo&&!x.SupportsFifo(),"FIFO cleared for "+mode);
  }
  foreach(int fps in new[]{120,144}){
   x=saved.Copy();x.Fps=fps;
   bool rejected=false;
   try{x.Check(card);}catch(Exception e){
    rejected=e.Message.Contains("XeSS")&&UiLanguage.Translate(e.Message,"EN").StartsWith("FIFO sync")&&UiLanguage.Translate(e.Message,"DE").StartsWith("FIFO-Synchronisierung");
   }
   Check(rejected,"translated rejection of XeSS FIFO at "+fps);
   x.Fifo=false;x.Check(card);
  }
 }
 static void InstallTests(string root){
  string target=Path.Combine(root,"installed");
  string current=ReleaseFeed.Current;
  Action<string,string> bundle=(folder,label)=>{
   Directory.CreateDirectory(folder);
   string[] files={"PuckLabs.exe","Hardware.exe","PuckLabs.Audit.exe","README.md","NOTICE.md"};
   foreach(string item in files){
    string file=Path.Combine(folder,item);
    if(item=="PuckLabs.exe")File.Copy(typeof(ReleaseFeed).Assembly.Location,file);
    else File.WriteAllText(file,label+" "+item);
   }
   File.WriteAllLines(Path.Combine(folder,"SHA256SUMS.txt"),
    files.Select(item=>Core.Hash(Path.Combine(folder,item))+"  "+item),System.Text.Encoding.ASCII);
  };
  bundle(target,"old");
  string keep=Path.Combine(target,"PuckLabs.local.ini"),notice=Path.Combine(target,"NOTICE.md");
  File.WriteAllText(keep,"untouched");
  foreach(bool locked in new[]{true,false}){
   string work=Path.Combine(target,".pucklabs-"+Guid.NewGuid().ToString("N"));
   string incoming=Path.Combine(work,"new");
   bundle(incoming,"new");
   bool failed=false;
   using(var handle=locked?File.Open(Path.Combine(target,"PuckLabs.exe"),FileMode.Open,FileAccess.Read,FileShare.Read):null){
    try{InstallBundle.Apply(target,incoming,current,current);}
    catch(IOException){failed=true;}
   }
   Check(failed==locked,"replacement result");
   UpdatePackage.Verify(target,current);
   Check(File.ReadAllText(notice)==(locked?"old":"new")+" NOTICE.md","bundle rollback or commit");
   Check(File.Exists(Path.Combine(work,"old","NOTICE.md"))==locked,"backup retained only after failure");
   Check(File.ReadAllText(keep)=="untouched","unrelated configuration preserved");
  }
 }
 sealed class ShortInput : MemoryStream {
  readonly int failAt;
  public ShortInput(byte[] data,int failAt=-1):base(data,false){this.failAt=failAt;}
  public override int Read(byte[] buffer,int offset,int count){
   if(failAt>=0&&Position>=failAt)throw new IOException("read failed");
   return base.Read(buffer,offset,Math.Min(3017,count));
  }
 }
 static void DigestTests(){
  var random=new Random(31);
  foreach(int size in new[]{0,1,4095,4096,4097,65535,65536,65537,131072,131093}){
   var bytes=new byte[size+3];random.NextBytes(bytes);
   using(var expected=System.Security.Cryptography.SHA256.Create())
   using(var input=new ShortInput(bytes)){
    input.Position=3;
    Check(Core.FileDigest(input).SequenceEqual(expected.ComputeHash(bytes,3,size))&&input.Position==bytes.Length,
     "whole stream from current offset with short reads, "+size);
   }
  }
  using(var input=new ShortInput(new byte[131072],65536)){
   bool failed=false;
   try{Core.FileDigest(input);}catch(IOException){failed=true;}
   Check(failed&&input.CanRead,"propagate read failure and keep caller's handle open");
  }
 }
 public static int Main(string[] args){
  try{
   DigestTests();
   string storage=Path.Combine(Environment.CurrentDirectory,"bench-"+Guid.NewGuid().ToString("N"));
   var c=GPU("AMD Radeon RX 7900 XT|1002|20420|744c");
   var p=Setup.Preset(c,3);p.Game=Core.DefaultGame();p.Auto=false;
   foreach(string renderer in new[]{"Nativo","FSR 4"}){
    var namedProfile=new Setup{Game=Path.Combine(storage,"local game"),Upscale=renderer};
    string cmd=namedProfile.Args();
    Check(cmd.Contains(" --user-name PuckLabs ")&&!cmd.Contains("--user-id"),"local display name only "+renderer);
    Check(cmd.StartsWith("--game \""+namedProfile.Game+"\" "),"preserve game argument "+renderer);
   }
   var plan=new BenchPlan(c,p,3,true,storage);p=plan.Target(p);
   const string emptyCache="Pipeline store: 2319 stored; built 0 in 0.0s after 0.0s for the programs; 0 were built already, 2319 without their programs, 0 failed, 0 past the time limit, 1 threads";
   var cacheStats=new SessionInfo();
   cacheStats.Line(emptyCache.Replace("2319 without","2314 without").Replace("0 failed","2 failed").Replace("0 past","3 past"));
   Check(cacheStats.Stored==2319&&cacheStats.MissingPrograms==2314&&cacheStats.PastLimit==3&&cacheStats.Failed==2,"separate incompatible programs from prebuild timeouts and failures");
   cacheStats.Line("Pipeline store: 0 pipelines stored, none built at start-up");
   Check(cacheStats.Stored==0&&cacheStats.Built==0&&cacheStats.Already==0&&cacheStats.MissingPrograms==0&&cacheStats.PastLimit==0&&cacheStats.Failed==0,"report an explicitly empty store instead of missing telemetry");
   var mixedStore=emptyCache.Replace("2319 stored","3545 stored").Replace("0 past","1226 past").Replace("programs;","programs (not all compiled);");
   var mixedCold=Scenario(plan,p,260);
   Check(mixedCold.Line(mixedStore)&&mixedCold.Sample.Rebuilding&&mixedCold.Sample.Enough&&!mixedCold.Sample.CanTune&&
    !plan.Finish(mixedCold.Sample,0)&&plan.State.Last==null,"skip tuning when incompatible programs and timeouts leave no usable pipelines");
   Check(SessionInfo.NeedsPipelineRebuild(mixedStore.Replace("1226 past","1224 past").Replace("0 failed","2 failed"))&&
    !SessionInfo.NeedsPipelineRebuild(mixedStore.Replace("1226 past","1225 past"))&&
    !SessionInfo.NeedsPipelineRebuild(mixedStore.Replace("1226 past","1225 past").Replace("0 were","1 were")),
    "require a complete startup report with zero usable pipelines before suspending tuning");
   var cold=Scenario(plan,p,260);
   Check(cold.Line(emptyCache)&&cold.Sample.Rebuilding&&cold.Sample.Enough&&cold.Sample.Low&&!cold.Sample.CanTune&&
    !plan.Finish(cold.Sample,0)&&plan.State.Last==null,"shader rebuild preserves slow samples without reducing quality");
   var fastCold=Scenario(plan,p,300);
   fastCold.Line(emptyCache);
   Check(fastCold.Sample.Strong&&!plan.Finish(fastCold.Sample,0),"shader rebuild cannot promote a profile");
   var warmCache=Scenario(plan,p,300);
   warmCache.Line(emptyCache.Replace("2319 without","0 without").Replace("built 0 in","built 2319 in"));
   Check(!warmCache.Sample.Rebuilding&&warmCache.Sample.CanTune&&!SessionInfo.NeedsPipelineRebuild(emptyCache.Replace("2319","0"))&&
    !SessionInfo.NeedsPipelineRebuild(emptyCache.Replace("2319 without","15 without")),"allow normal tuning for warm, empty and partial caches");
   var cacheCount=new SessionInfo();
   cacheCount.Line(emptyCache.Replace("2319 without","3 without").Replace("0 failed","6 failed"));
   Check(cacheCount.Failed==6&&cacheCount.Stored==2319&&cacheCount.Built==0,"cache misses are separate from failed pipelines");
   var busy=Scenario(plan,p,260);
   Func<int,string> load=t=>"NHL27LOAD t="+t+" card=0 other=0 cpu=27 pc=57 cap=60";
   busy.Line(load(185));busy.Line(load(185));busy.Line(load(198));
   Check(!busy.Sample.SharedLoad,"a spike, duplicate or missing sample cannot veto tuning");
   busy.Line("NHL27LOAD t=203 card=0 other=0 cpu=-1 pc=65 cap=60");
   busy.Line(load(208));busy.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");busy.Line(load(213));
   Check(!busy.Sample.SharedLoad,"ignore unknown load and menus");
   Send(busy,44,260);
   busy.Line(load(220));busy.Line("NHL27LOAD t=225 card=0 other=0 cpu=38 pc=50 cap=60");busy.Line(load(230));
   Check(!busy.Sample.SharedLoad,"a normal sample resets the load check");
   Check(busy.Line(load(235))&&busy.Sample.SharedLoad&&busy.Sample.Low&&busy.Sample.Enough&&!busy.Sample.Failed&&
    !plan.Finish(busy.Sample,0)&&plan.State.Last==null,"preserve the measured slowdown without lowering the profile");
   var fastBusy=Scenario(plan,p,300);
   fastBusy.Line(load(185));fastBusy.Line(load(190));
   Check(fastBusy.Sample.Strong&&!plan.Finish(fastBusy.Sample,0),"do not raise quality on a contested run either");
   Check(plan.Matches(p)&&p.Fifo&&p.Upscale=="FSR 2"&&plan.State.Level==0&&!p.Auto&&p.Gen==0&&p.Fps==60&&p.Height==2160,"AMD start");
   WideTests();TimingBoundaryTests();
   var ultra=GPU("AMD Radeon RX 7900 XT|1002|20420|744c","5120|1440|240");
   Func<bool,BenchPlan> warmStart=offered=>new BenchPlan(ultra,p,2,true,storage,offered);
   var prev=warmStart(false);prev.Set(true,true);
   var ready=warmStart(true);
   Check(prev.State.Level==3&&ready.State.Level==0&&ready.Target(p).TemporaryUhd&&ready.Target(p).Fifo,"re-evaluate unmeasured ultrawide auto preset");
   prev.Set(false,false);Check(!warmStart(true).State.Enabled&&warmStart(true).State.Level==3,"manual ultrawide retained");
   prev.Set(true,true);
   Check(prev.Finish(Scenario(prev,p,300).Sample,0)&&warmStart(true).State.Level==3,"respect measured ultrawide quality");
   Check(warmStart(false).State.Level==3,"no virtual UHD if unsupported");
   IceTests(c,p,plan,storage);
   XessFifoTests(c,p,plan);
   var sample=args.Length>=2?Replay(args[0],p):Scenario(plan,p,300,170).Sample;
   Check(sample.Enough&&sample.Windows>=165&&sample.Paired>=160&&sample.Fps>59.6&&!sample.Low,"replay");
   Check(plan.Finish(sample,0)&&plan.State.Level==0,"keep");
   var file=File.ReadAllText(plan.FileName);
   var reload=new BenchPlan(c,p,3,false,storage);
   Check(reload.State.Enabled&&reload.State.Last.Frames==sample.Frames&&reload.State.Last.Recent.Length==36,"persistence");
   {
    string area=Directory.CreateDirectory(Path.Combine(storage,"engine-upgrade")).FullName;
    string oldPath=Path.Combine(area,BenchPlan.LegacyIdentity(c,p,3)+".json");
    var jsUpgrade=new System.Web.Script.Serialization.JavaScriptSerializer();
    var previousState=new BenchState{Enabled=true,Level=0,TrimUhd=true,TrimForCuts=true,Good=1,Cooldown=2,Last=sample,Stamp="old",Decision="cuts"};
    string oldData=jsUpgrade.Serialize(previousState);File.WriteAllText(oldPath,oldData);
    var migrated=new BenchPlan(c,p,3,false,area,true);var ms=migrated.State;
    Check(ms.Enabled&&ms.Level==0&&ms.TrimUhd&&ms.TrimForCuts&&ms.Last==null&&ms.Good==0&&ms.Cooldown==0&&ms.Stamp==""&&ms.Decision==""&&!File.Exists(migrated.FileName),"inherit Auto and UHD settings without old engine timings or writes");
    migrated.Set(false,false);
    Check(!new BenchPlan(c,p,3,true,area,true).State.Enabled&&File.ReadAllText(oldPath)==oldData,"new plan wins and old file stays intact");
    File.WriteAllText(migrated.FileName,"{");
    Check(!new BenchPlan(c,p,3,false,area,true).State.Enabled,"bad current plan cannot resurrect the previous Auto choice");
    var priorFhd=GPU("AMD Radeon RX 7900 XT|1002|20420|744c","1920|1080|60");
    var oldFhd=Path.Combine(area,BenchPlan.LegacyIdentity(priorFhd,p,2)+".json");
    File.WriteAllText(oldFhd,jsUpgrade.Serialize(new BenchState{Enabled=false,Level=5,Native1080=true}));
    var manualFhd=new BenchPlan(priorFhd,p,2,true,area,false).State;
    Check(!manualFhd.Enabled&&manualFhd.Native1080&&manualFhd.Level==5,"inherit manual native FHD");
    File.WriteAllText(oldFhd,"{}");
    Check(!new BenchPlan(priorFhd,p,2,false,area,false).State.Enabled,"skip invalid legacy benchmark");
   }
   var crash=args.Length>=2?Replay(args[1],p):Scenario(plan,p,270).Sample;
   Check(!plan.Finish(crash,1),"crash");
   var wrong=Scenario(plan,p,210,25,0,false).Sample;
   Check(!wrong.Enough&&wrong.Windows==0&&!plan.Finish(wrong,0),"wrong res");
   var shortRun=Scenario(plan,p,250,11).Sample;
   Check(shortRun.Windows==11&&!shortRun.Enough&&!plan.Finish(shortRun,0),"short");
   var enough=Scenario(plan,p,300,12).Sample;
   Check(enough.Windows==12&&enough.Warm==3&&enough.Paired==12&&enough.Fps==60&&enough.Enough&&enough.Skipped==16,"filter");
   Check(!plan.Finish(enough,9),"bad exit");
   foreach(string reason in new[]{"Unhandled host exception: crash","VK_ERROR_DEVICE_LOST","NHL27DLSS status=failed","Broken data","NHL27DLSS status=unsupported"}){
    var broken=Scenario(plan,p,210);broken.Line(reason);
    Check(broken.Sample.Failed&&!plan.Finish(broken.Sample,0),reason);
   }
   Check(file==File.ReadAllText(plan.FileName),"unchanged");
   var longGame=Scenario(plan,p,300,144);for(int i=164;i<188;i++)Send(longGame,i,215);
   Check(longGame.Sample.Low&&longGame.Sample.Sustained,"late sustained drops");
   var missing=Scenario(plan,p,300,23).Sample;missing.Paired=0;
   Check(!missing.Strong,"no upgrade without pacing data");
   var single=Scenario(plan,p,300,12,1).Sample;
   Check(single.Fps<59.3&&single.Slow==1&&!single.Low&&plan.Finish(single,0)&&plan.State.Level==0,"single stutter");
   var spiky=Scenario(plan,p,297,18,2).Sample;
   Check(spiky.Low&&spiky.Uneven==18&&spiky.Over50==18&&spiky.Paired==18,"pacing");
   var uneven=Scenario(plan,p,300,18,2).Sample;
   Check(uneven.Fps==60&&uneven.Paired==18&&uneven.Low&&!uneven.Strong,"uneven pacing at target");
   var occasional=Scenario(plan,p,300,18).Sample;
   occasional.Uneven=1;occasional.Over50=1;
   Check(!occasional.Low&&occasional.Strong,"isolated spike at target");
   var repeated=Scenario(plan,p,300,0);
   for(int i=20;i<38;i++){
    repeated.Line("NHL27WHYSUM t="+(i*5)+".00 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
    repeated.Line("NHL27FRAMETIME t="+(i*5)+" frames=300 avg_fps=60.0 max=37.5ms over20=2 over34=1 over50=0");
   }
   Check(repeated.Sample.Fps==60&&repeated.Sample.WithLongFrame==18&&!repeated.Sample.Low&&!repeated.Sample.Strong,"do not upgrade through repeated two-frame gaps");
   var rare=repeated.Sample;rare.WithLongFrame=4;
   Check(rare.Strong,"occasional two-frame gaps do not block upgrade");
   rare.WithLongFrame=5;Check(!rare.Strong&&!rare.Low,"hold steady above 25 percent");
   uneven.Paired=12;uneven.Uneven=12;
   Check(!uneven.Low,"reject poor pacing coverage");
   var invalidRun=Scenario(plan,p,300);invalidRun.Invalidate();
   Check(!invalidRun.Sample.Enough&&!plan.Finish(invalidRun.Sample,0),"incomplete log invalidates test");
   foreach(string reason in new[]{"Launcher exit=0xc0000005","Unhandled host exception: code=3221225477","exception code: 0xC0000005","Fatal error: device","broken data","VK_ERROR_DEVICE_LOST","vk::DeviceLostError","Launcher exit=0x80000003"}){
    var session=new SessionInfo();session.Line(reason);
    Check(session.HasFault&&SessionInfo.FaultLine(reason),"detect "+reason);
    var testRun=Scenario(plan,p,300);testRun.Line(reason);
    Check(testRun.Sample.Failed,"benchmark stops "+reason);
   }
   var exit=new SessionInfo();exit.Line("Launcher exit=0xc0000005");
   Check(exit.AccessViolation&&!exit.DeviceLost&&exit.ExitCode=="0xC0000005","exit only");
   const string finishLine="Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027";
   FinishTraceTests(finishLine);
   foreach(var code in new[]{"0x00000001","0x00000141","0xFFFFFFFF","0xC000013A"}){
    var interrupted=new SessionInfo();
    interrupted.Line("Launcher exit="+code);
    Check(interrupted.HasFault&&!interrupted.HasCrashEvidence&&interrupted.CrashJson()==null,"unverified exit stays out of crash reports "+code);
    interrupted.Line("Unhandled host exception: type=3");
    Check(interrupted.CrashJson().Contains("host-exception")&&!interrupted.FinishFault,"explicit host exception retained "+code);
   }
   Check(exit.HasCrashEvidence&&exit.CrashJson().Contains("access-violation"),"specific NTSTATUS retained");
   var redacted=new SessionInfo();
   Check(redacted.CrashJson()==null,"no report from an empty session");
   redacted.Line("NHL27FPS t=28838 frame=926333 fps=30.0");
   redacted.Line("Launcher career=unknown");
   redacted.Line("Launcher exit=0x00000000");
   Check(redacted.CrashJson()==null,"normal exit is not a crash");
   redacted.Line("Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0");
   var previousEngine=new SessionInfo();
   previousEngine.Line("Launcher engine=Faceoff 0.70.1");
   previousEngine.Line("VK_ERROR_DEVICE_LOST");
   Check(previousEngine.CrashJson().Contains("Faceoff 0.70.1"),"keep the recorded engine for earlier sessions");
   redacted.Line("Launcher engine=Faceoff 0.70.2");
   redacted.Line("--- Guest fault context ---");redacted.Line("thread: Job8");
   redacted.Line("--- Build ---");redacted.Line("Source build 1420892");redacted.Line(finishLine);
   redacted.Line("Launcher exit=0x00000141");
   redacted.Provider=redacted.Route=redacted.Issue=redacted.FrameSize="private-value";
   var jsonText=redacted.CrashJson();
   var mapReport=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,string>>(jsonText);
   Check(mapReport.Count==10&&mapReport["kind"]=="render-exit-27"&&mapReport["engine"]=="Faceoff 0.70.2"&&mapReport["exit"]=="0x00000141"&&mapReport["job"]=="Job8"&&mapReport["build"]=="1420892","typed crash fields");
   Check(!jsonText.Contains("private-value")&&mapReport["image"]=="unknown"&&mapReport["profile"].Contains("FSR 2"),"no free text in exported data");
   var timing=new SessionInfo();timing.Line(finishLine);
   timing.Line("NHL27LATEFLIP: n=1234 private-value");
   timing.Line("Launcher presentation=private-value");
   Check(timing.PresentationTiming==null&&!timing.CrashJson().Contains("timing"),"unknown timing remains unspecified");
   timing.Line("NHL27LATEFLIP: n=12");timing.Line("NHL27LATEFLIP: n=9");
   Check(timing.LatePresents==21&&timing.CrashJson().Contains("standard"),"old log confirms immediate recoveries");
   timing=new SessionInfo();timing.Line(finishLine);timing.Line("NHL27ENV KYTY_LATE_FLIP_NOW=0");
   Check(timing.PresentationTiming=="deferred"&&timing.CrashJson().Contains("deferred"),"deferred presentation recorded");
   var mode=p.Copy();mode.DeferLateFlip=true;Check(SessionInfo.PresentationLine(mode)=="Launcher presentation=deferred","record deferred option");
   mode.DeferLateFlip=false;timing=new SessionInfo();timing.Line(SessionInfo.PresentationLine(mode));
   Check(timing.PresentationTiming=="standard"&&timing.LatePresents==0&&timing.CrashJson()==null,"configured mode does not imply fault or late frame");
   var tampered=new SessionInfo();
   tampered.Line("Launcher engine=Faceoff 0.70.2 private-value");tampered.Line("Launcher profile=private-value");
   tampered.Line("thread: Job2 private-value");tampered.Line("Source build private-value");tampered.Line(finishLine);
   Check(!tampered.CrashJson().Contains("private-value"),"reject untrusted report strings");
   var finishFault=new SessionInfo();finishFault.Line(finishLine);finishFault.Line("Launcher exit=0x00000141");
   Check(finishFault.HasFault&&finishFault.AccessViolation&&finishFault.FinishFault&&!finishFault.RepeatedLoadingFault&&!finishFault.DeviceLost,"finish signature survives launcher exit without inferring the mode");
   foreach(string near in new[]{finishLine.Replace("type=1","type=2"),finishLine.Replace("3221225477","0xC0000005"),
     finishLine.Replace("300f4484","300f4485"),finishLine.Replace("access=1","access=0"),finishLine.Replace("0027","0028"),
     finishLine+"0","prefix "+finishLine,"Launcher exit=0xC0000005"}){
    var unrelated=new SessionInfo();unrelated.Line(near);
    Check(unrelated.AccessViolation&&!unrelated.FinishFault,"unrelated access violation "+near);
   }
   var arenaFault=new SessionInfo();
   arenaFault.Line("Unhandled host exception: type=1 code=3221225477 pc=0x00000009200042cb access=1 address=0x00000010241d0000");
   arenaFault.Line("size=000000000020d044");
   Check(arenaFault.RepeatedLoadingFault&&!arenaFault.FinishFault,"arena load signature is distinct");
   arenaFault.Line(finishLine);
   Check(arenaFault.FinishFault&&!arenaFault.RepeatedLoadingFault,"suppress arena advice after a finish fault");
   var mixedError=new SessionInfo();mixedError.Line("Broken data");mixedError.Line("Fatal error: allocation");mixedError.Line("Launcher exit=0x00000000");
   Check(mixedError.BrokenResource&&mixedError.FatalError&&mixedError.HasFault&&mixedError.ExitCode=="0x00000000","zero exit preserves faults");
   var clean=new SessionInfo();clean.Line("Launcher exit=0x00000000");
   Check(!clean.HasFault&&!SessionInfo.FaultLine("fatalities=0")&&!SessionInfo.FaultLine("Launcher exit=0x00000000"),"normal exit");
   clean.Line(@"Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0 C:\private");
   clean.Line(@"NHL27VIDEO: swapchain present mode PRIVATE extra 3840x2160");
   Check(!clean.SessionSummary.Contains("PRIVATE")&&!clean.SessionSummary.Contains("private")&&clean.ProfileUsed==null,"filter free text");
   clean.Line(SessionInfo.ProfileLine(p));clean.Line("Launcher desktop=5120x1440 hz=240");clean.Line(screen(3840,2160));
   Check(clean.ProfileUsed.Contains("Faceoff 2160p FSR 2 60 FPS FIFO=True")&&clean.SessionSummary.Contains("Faceoff 2160p FSR 60 FPS FIFO=True")&&clean.SessionSummary.Contains("5120x1440")&&clean.SessionSummary.Contains("3840x2160"),"actual historical profile");
   var outcome=new SessionOutcome();var disk=new FullDisk();int drained=0;
   using(var trace=new SessionLog(disk,outcome,line=>drained++)){
    trace.Record(null);trace.Record("one");trace.Record("two");trace.Record("Fatal error: memory");trace.Record("Launcher exit=0x00000000");
   }
   Check(outcome.EngineFault&&outcome.LogIncomplete&&drained==4&&disk.attempts==1,"disk full while draining");
   var slow=Scenario(plan,p,266).Sample;
   Check(slow.Low&&plan.Finish(slow,0)&&plan.State.Level==1,"down");
   plan=new BenchPlan(c,p,3,true,storage);
   Check(plan.State.Level==1&&plan.Target(p).Quality==1&&!plan.Matches(p)&&!plan.Finish(slow,0),"persist and reject stale");
   for(int i=0;i<5;i++){
    Check(plan.Finish(Scenario(plan,p,300).Sample,0),"recovery");// 3 cooldown + 2 good
    Check(plan.State.Level==(i==4?0:1),"cooldown");
   }
   for(int i=1;i<=7;i++){Check(plan.Finish(Scenario(plan,p,266).Sample,0)&&plan.State.Level==Math.Min(i,6),"ladder "+i);Check(plan.Matches(plan.Target(p)),"next");}
   Check(plan.State.Decision=="floor","floor");
   plan.Set(false,false);Check(!plan.Matches(plan.Target(p))&&!plan.Finish(Scenario(plan,p,280).Sample,0),"manual");
   plan.Set(true,true);Check(plan.State.Level==0&&plan.State.Last==null&&plan.Matches(p),"reset");
   var custom=p.Copy();custom.Sharp=10;Check(!plan.Matches(custom),"custom suspended");
   Check(!new BenchPlan(c,p,2,false,storage).State.Enabled,"slot independent");
   foreach(string spec in new[]{"NVIDIA GeForce RTX 4070|10de|12288|2786","NVIDIA GeForce RTX 5080|10de|16384|2C02","AMD Radeon RX 9070 XT|1002|16384|7550","Intel Arc B580|8086|12288|2450","AMD Radeon RX 6600|1002|8192|73ff","NVIDIA GTX 1650|10de|4096|1f82"}){
    var card=GPU(spec);var b=new BenchPlan(card,p,1,true,storage);var set=b.Target(p);
    Console.WriteLine("{0}: {1}, {2}, {3}, FIFO={4}",card.Name,UiLanguage.Translate(BenchPlan.Label(b.State.Level),"EN"),set.Detail,UiLanguage.Translate(set.UpscaleLabel(),"EN"),set.Fifo);
    Check(set.Height==(card.Fast&&(card.RTX||card.Radeon)?2160:card.VRAM>=8192?1440:1080),"gpu");
    Check(set.Upscale==(card.RTX?"DLSS":"FSR 2")&&b.Matches(set)&&set.Fifo==card.Radeon&&set.Fps==60,"GPU params");
   }
   Check(BenchPlan.Highest(GPU("AMD Radeon RX 7900 XT|1002|20420|744c","3840|2160|30"))>=3,"30Hz");
   Check(BenchPlan.Highest(GPU("AMD Radeon RX 7900 XT|1002|20420|744c","3840|2160|60",16384))>=3,"16GB RAM");
   var catalog=Core.Resource("cas-map.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('\t')).ToArray();
   Check(catalog.Length==1038&&catalog.Count(x=>x[4]!="-")==837,"resource manifest");
   Check(Core.Resource("ranges.txt").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Length==62,"ranges");
   var absent=Path.Combine(storage,"absent");
   Check(!Core.ValidGame(absent),"unrecognised game");
   Check(!TextureRecovery.Items(absent).Any()&&!EbxRecovery.Items(absent).Any()&&!CrowdRecovery.Items(absent).Any()&&!MeshRecovery.Items(absent).Any()&&!ImageRecovery.Items(absent).Any(),"missing donors");
   string skeleton=Path.Combine(storage,"fake-install");
   foreach(string relative in new[]{"eboot.bin",@"sce_sys\param.json",@"Data\initfs_Ps5",@"Patch\initfs_Ps5",@"Patch\Ps5\contentsb.toc"}){
    string fixture=Path.Combine(skeleton,relative);Directory.CreateDirectory(Path.GetDirectoryName(fixture));
    File.WriteAllText(fixture,relative.EndsWith(".json")?"{\"titleId\":\"PPSA34063\",\"contentVersion\":\"01.003.001\"}":"synthetic fixture");
   }
   Check(Core.ValidGame(skeleton),"valid structure");
   CleanupTests(skeleton,storage);
   string why;
   Check(Core.ResolveGame(skeleton,out why)==skeleton,"select root");
   Check(Core.ResolveGame(Path.Combine(skeleton,"eboot.bin"),out why)==skeleton,"select boot");
   Check(Core.ResolveGame(Path.Combine(skeleton,"wrong.bin"),out why)==""&&why.Contains("eboot"),"wrong boot file");
   Check(Core.ResolveGame(Path.Combine(storage,"GAME.PKG"),out why)==""&&why.Contains("PKG"),"pkg");
   Check(Core.ResolveGame(Path.Combine(storage,"game.zip"),out why)==""&&why.Contains("Estrai"),"archive");
   Check(Core.ResolveGame(@"\\server\share",out why)=="","network path rejected");
   Check(Core.ResolveGame("app0",out why)=="","relative path rejected");
   var partial=Preflight.Run(skeleton);
   Check(!partial.Ready&&partial.Problems.Count==256&&!partial.ArenaCandidate,"4 invalid modules, 252 missing archives");
   Check(!partial.Summary.Contains(skeleton)&&partial.Problems.Contains(Arena35.Relative),"no private path in preflight");
   var missingNames=partial.Problems.Where(x=>x.EndsWith(".cas")).ToArray();
   Check(missingNames.Length==252&&catalog.All(r=>missingNames.Contains(r[0])),"all 32 scanned archives covered");
   string home=Path.Combine(storage,"new-launcher");
   Check(GameFolder.Recall(home)=="","fresh setup");
   GameFolder.Remember(skeleton,home);
   Check(GameFolder.Recall(home)==skeleton,"folder remembered across displays");
   GameFolder.Remember(@"\\server\share",home);GameFolder.Remember("app0",home);GameFolder.Remember(absent,home);
   Check(GameFolder.Recall(home)==skeleton,"invalid path cannot overwrite valid selection");
   var multi=Path.Combine(storage,"root with spaces");Directory.CreateDirectory(multi);
   File.WriteAllText(Path.Combine(multi,"game.pkg"),"fixture");
   Check(Core.ResolveGame(multi,out why)==""&&why.Contains("PKG"),"pkg directory");
   foreach(string sub in new[]{"Gioco","app0"}){
    string copy=Path.Combine(multi,sub);
    foreach(string f in Directory.GetFiles(skeleton,"*",SearchOption.AllDirectories)){
     string to=Path.Combine(copy,f.Substring(skeleton.Length+1));
     Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(f,to);
    }
    if(sub=="Gioco")Check(Core.ResolveGame(multi,out why)==copy,"single nested copy");
    else Check(Core.ResolveGame(multi,out why)==""&&why.Contains("Più copie"),"ambiguous copies");
   }
   string legacyHome=Path.Combine(storage,"previous"),copyRoot=Path.Combine(multi,"Gioco");
   string oldDir=Path.Combine(legacyHome,"Profili","0123456789ABCDEF");Directory.CreateDirectory(oldDir);
   File.WriteAllText(Path.Combine(oldDir,"1002-744c-1920x1080-1.json"),"{\"Game\":\""+skeleton.Replace("\\","\\\\")+"\"}");
   Check(GameFolder.Recall(legacyHome)==skeleton&&!File.Exists(Path.Combine(legacyHome,"ultimo-gioco.txt")),"read-only legacy migration");
   File.WriteAllText(Path.Combine(oldDir,"1002-744c-3840x2160-3.json"),"{\"Game\":\""+copyRoot.Replace("\\","\\\\")+"\"}");
   Check(GameFolder.Recall(legacyHome)=="","no guessing between two games");
   GameFolder.Remember(copyRoot,home);
   Check(GameFolder.Recall(home)==copyRoot,"replace marker atomically");
   var smallArchive=Path.Combine(copyRoot,Arena35.Relative);
   Directory.CreateDirectory(Path.GetDirectoryName(smallArchive));File.WriteAllBytes(smallArchive,new byte[16]);
   Check(!Arena35.Recognized(copyRoot)&&Preflight.Run(copyRoot).Problems.Contains(Arena35.Relative),"short CAS35 never eligible");
   foreach(string relative in new[]{"eboot.bin","Engine.Render.Core2.PlatformPs5.prx","sce_module/libc.prx","sce_module/libSceNpCppWebApi.prx"}){
    string f=Path.Combine(copyRoot,relative);Directory.CreateDirectory(Path.GetDirectoryName(f));File.WriteAllBytes(f,new byte[]{127,69,76,70,2,1});
   }
   Check(Preflight.Run(copyRoot).Problems.Count==252,"recognize x64 ELF prefix");
   File.WriteAllText(Path.Combine(home,"ultimo-gioco.txt"),new string('x',1025));
   Check(GameFolder.Recall(home)=="","ignore oversized marker");
   var empty22=Path.Combine(copyRoot,Cas22Repair.Relative);
   File.WriteAllBytes(empty22,new byte[256]);
   var donor=Cas22Repair.Find(new[]{copyRoot},null,null,System.Threading.CancellationToken.None);
   Check(!donor.HasBase&&!donor.Ready&&donor.Known==0&&donor.Examined==1,"truncated donor not usable as base");
   Check(UiLanguage.Translate("CAS 35 sperimentale","EN")=="Experimental CAS 35"&&UiLanguage.Translate("Errore fatale del motore.","DE")=="Schwerwiegender Engine-Fehler.","diagnostics translations");
   string invalid=Path.Combine(multi,"app0");File.WriteAllText(Path.Combine(invalid,@"sce_sys\param.json"),"{}");
   Check(Core.ResolveGame(invalid,out why)==""&&why.Contains("versione"),"mismatched version");
   var pkgRoot=Path.Combine(storage,"pkg");Directory.CreateDirectory(pkgRoot);
   var local=Path.Combine(pkgRoot,"game.pkg");var cache=Path.Combine(pkgRoot,"tools");
   var stop=System.Threading.CancellationToken.None;
   var importer=new PkgImport(local,cache,false);
   Check(importer.Target(pkgRoot)==Path.Combine(pkgRoot,PkgImport.InstallName),"installation target");
   Check(importer.Problem(absent)!="","missing output");
   Directory.CreateDirectory(importer.Target(pkgRoot));
   Check(importer.Problem(pkgRoot)!="","existing target");
   bool blocked=false;
   try{importer.Install(pkgRoot,null,stop);}catch(IOException){blocked=true;}
   Check(blocked&&importer.Installed==null,"no unverified installation");
   foreach(string invalidPath in new[]{"game.pkg",@"\\server\game.pkg",Path.Combine(pkgRoot,"game.zip")}){
    blocked=false;
    try{new PkgImport(invalidPath,cache,false);}catch(IOException){blocked=true;}
    Check(blocked,"non-local or wrong extension");
   }
   foreach(string magic in new[]{"","abc","\u007fLIH","\u007fCNT","PK12"}){
    File.WriteAllBytes(local,System.Text.Encoding.ASCII.GetBytes(magic));blocked=false;
    try{importer.Inspect(pkgRoot,null,stop);}catch(IOException e){blocked=magic!="\u007fLIH"||e.Message.Contains("LIH");}
    Check(blocked&&!Directory.Exists(cache)&&File.ReadAllText(local)==magic&&importer.Installed==null,"early format refusal");
   }
   File.WriteAllBytes(local,new byte[]{127,70,73,72});
   blocked=false;
   try{importer.Inspect(pkgRoot,null,new System.Threading.CancellationToken(true));}catch(OperationCanceledException){blocked=true;}
   Check(blocked&&!Directory.Exists(cache),"cancel before download");
   blocked=false;
   try{importer.Inspect(pkgRoot,null,stop);}catch(FileNotFoundException e){blocked=e.Message.Contains("offline");}
   Check(blocked&&importer.Installed==null,"offline tool required");
   string zip=Path.Combine(cache,"pkg-to-anyps5-v0.2.5-windows-x86_64.zip");
   File.WriteAllBytes(zip,new byte[300883]);blocked=false;
   try{PkgTool.Ensure(cache,false,null,stop);}catch(InvalidDataException){blocked=true;}catch(IOException){blocked=true;}
   Check(blocked&&Directory.GetDirectories(cache).Length==0,"wrong package reader digest");
   var report=ArchiveReport.Scan(skeleton,null);
   Check(!report.Complete&&report.Unavailable==32&&report.Details.Count==32,"absent CAS");
   bool rejected=false;
   try{Recovery.Build(absent,null,Path.Combine(storage,"recovered"),null);}catch(Exception){rejected=true;}
   Check(rejected&&!Directory.Exists(Path.Combine(storage,"recovered")),"missing game");
   foreach(string config in new[]{"textures.tsv","ebx.tsv","crowd.tsv","mesh.tsv"}){
    var rows=Core.Resource(config).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('\t')).ToArray();
    Check(rows.Length==(config=="crowd.tsv"?165:config=="mesh.tsv"?2:180)&&rows.All(r=>catalog.Any(a=>a[0]==r[0]&&a[1]==r[1]&&a[4]==(config=="textures.tsv"?r[11]:r[3]))),"recovery sources");
   }
   Check(UiLanguage.Count>=850,"language coverage");
   Check(UiLanguage.Translate("Grafica","EN")=="Graphics"&&UiLanguage.Translate("Grafica","DE")=="Grafik","navigation");
   Check(UiLanguage.Translate("Importa PKG","EN")=="Import PKG"&&UiLanguage.Translate("Importa PKG","DE")=="PKG importieren","pkg page");
   Check(!UiLanguage.Translate("1920x1080. Per il 4K remoto verifica il display virtuale e il formato richiesto da Moonlight.","DE").Contains("verifica"),"translated note after dimensions");
   Check(UiLanguage.Translate("Chiusura…","DE")=="Beenden…"&&UiLanguage.Translate("Gioco chiuso da PuckLabs.","EN")=="Game closed by PuckLabs.","close labels");
   var closedGame=new SessionInfo();
   closedGame.Line("Launcher stop=requested");
   Check(closedGame.StopRequested&&!closedGame.StoppedNormally,"request is not a successful exit");
   closedGame.Line("Launcher exit=0x00000000");
   Check(closedGame.StoppedNormally&&!closedGame.HasFault,"clean manual exit");
   closedGame.Truncated=true;
   Check(!closedGame.StoppedNormally,"a partial log cannot certify a clean exit");
   var failedClose=new SessionInfo();
   failedClose.Line("VK_ERROR_DEVICE_LOST");
   failedClose.Line("Launcher stop=requested");
   failedClose.Line("Launcher exit=0x00000000");
   Check(failedClose.HasFault&&!failedClose.StoppedNormally,"stop must preserve GPU failures");
   var exitFault=new SessionInfo();
   exitFault.Line("Launcher stop=requested");
   exitFault.Line("Launcher exit=0xC0000005");
   Check(exitFault.HasFault&&exitFault.AccessViolation&&!exitFault.StoppedNormally,"stop must preserve access violations");
   Check(UiLanguage.Translate("Profilo 3    ▾","EN").Contains("Profile 3"),"dynamic label");
   Check(UiLanguage.Translate("IT ▾","IT")=="IT ▾"&&UiLanguage.Translate("Grafica","XX")=="Grafica","language fallback");
   Check(UiLanguage.Translate(@"C:\Grafica\Sistema\Gioca.pkg","DE")==@"C:\Grafica\Sistema\Gioca.pkg","literal path");
   Check(UiLanguage.Translate("CAS 22    ·    44 / 65 risorse verificate    ·    21 da recuperare    ·    14 senza impronta","DE").Contains("21 fehlen"),"CAS count");
   Check(UiLanguage.Translate("https://example.org/Grafica","DE")=="https://example.org/Grafica","literal URL");
   var parts=Path.Combine(storage,"CAS22");
   var missingCas=Cas22Repair.Find(new[]{absent,null,"",absent},parts,null,stop);
   Check(!missingCas.Ready&&missingCas.Known==0&&missingCas.Examined==0&&missingCas.VerifiedBytes==0,"no local source");
   Check(missingCas.UnknownBytes==8151359&&File.Exists(missingCas.ReportPath),"known boundaries");
   var fields=File.ReadAllLines(missingCas.ReportPath).Skip(1).Select(a=>a.Split('\t')).ToArray();
   Check(fields.Length==79&&fields.All(r=>r.Length==8)&&fields.Select(r=>r[0]).Distinct().Count()==79,"report shape");
   Check(fields.Count(r=>r[3]=="unindexed")==14&&fields.Count(r=>r[3]=="missing")==65,"unknown hashes");
   Check(fields.Where(r=>r[3]=="missing").Sum(r=>int.Parse(r[2]))==26189505,"mapped bytes");
   var first=fields.First(r=>r[3]=="missing");
   string bad=Path.Combine(parts,first[7]+".part");
   File.WriteAllBytes(bad,new byte[int.Parse(first[1])]);
   var damaged=Cas22Repair.Find(new string[0],parts,null,stop);
   Check(!damaged.Ready&&damaged.Known==0&&damaged.ReportPath!=missingCas.ReportPath&&File.Exists(missingCas.ReportPath),"reject bad cache, keep prior report");
   File.WriteAllBytes(bad,new byte[]{1,2});
   Check(Cas22Repair.Find(new string[0],parts,null,stop).Known==0,"reject short cache");
   blocked=false;
   try{Cas22Repair.Find(new string[0],parts,null,new System.Threading.CancellationToken(true));}catch(OperationCanceledException){blocked=true;}
   Check(blocked&&Directory.GetFiles(parts,"*.tsv").Length==3,"cancel recovery without publication");
   // Simulate the monitor modes as well as the GPU. Never query the host display here.
   {
    const string rx7="AMD Radeon RX 7900 XT|1002|20420|744c";
    const string rx9="AMD Radeon RX 9070 XT|1002|16384|7550";
    const string rtx="NVIDIA GeForce RTX 5080|10de|16384|2C02";
    const string fhd="1920|1080|60";
    var source1080=new Setup{Game=skeleton,Auto=false,Height=1440,Sharp=23};
    string lab1080=Path.Combine(storage,"native1080");
    Directory.CreateDirectory(lab1080);
    foreach(string model1080 in new[]{rx7,rx9,rtx}){
     var gpu1080=GPU(model1080,fhd);
     var auto1080=new BenchPlan(gpu1080,source1080,1,true,lab1080,false);
     var native=auto1080.Target(source1080);
     Check(auto1080.Top==5&&auto1080.State.Level==5&&auto1080.State.Native1080&&auto1080.Matches(native),"native FHD start "+model1080);
     Check(native.Upscale=="Nativo"&&native.InternalW==1920&&native.InternalH==1080&&native.Height==1080&&native.Fps==60&&native.Full&&!native.TemporaryUhd&&!native.Fifo&&native.Gen==0,"native FHD presentation");
     Check(native.Game==skeleton&&!native.Auto&&native.Sharp==0&&source1080.Sharp==23&&source1080.Height==1440,"native FHD base preserved");
     var env1080=native.Env(gpu1080);
     Check(env1080["KYTY_NHL_RES_SCALE"]=="1.0000"&&env1080["KYTY_OUTPUT_1080P"]=="1"&&env1080["KYTY_FSR1"]=="0"&&env1080["KYTY_XESS"]=="0"&&env1080["KYTY_DLSS"]=="0"&&env1080["KYTY_DLSSG"]=="0"&&Core.Pack(native)=="rc17","native FHD env");
     var stable1080=Scenario(auto1080,native,300).Sample;
     Check(stable1080.Native1080&&stable1080.Strong&&auto1080.Finish(stable1080,0)&&auto1080.State.Native1080&&auto1080.State.Good==0,"native FHD ceiling");
     string saved1080=File.ReadAllText(auto1080.FileName);
     var low1080=Scenario(auto1080,native,266).Sample;
     Check(low1080.Native1080&&low1080.Low&&!auto1080.Finish(low1080,1)&&!auto1080.Finish(Scenario(auto1080,native,266,11).Sample,0)&&File.ReadAllText(auto1080.FileName)==saved1080,"native FHD crash and short run ignored");
     Check(auto1080.Finish(Scenario(auto1080,native,300,12,1).Sample,0)&&auto1080.State.Native1080,"native FHD isolated stutter");
     Check(auto1080.Finish(low1080,0)&&auto1080.State.Level==5&&!auto1080.State.Native1080&&auto1080.State.Decision=="down"&&auto1080.State.Cooldown==3,"native FHD to quality");
     auto1080=new BenchPlan(gpu1080,source1080,1,false,lab1080,false);
     var quality1080=auto1080.Target(source1080);
     Check(auto1080.State.Enabled&&!auto1080.State.Native1080&&auto1080.State.Last!=null&&auto1080.State.Last.Native1080&&auto1080.State.Last.Level==5,"native FHD history after restart");
     Check(auto1080.Matches(quality1080)&&!auto1080.Matches(native)&&quality1080.Upscale==(gpu1080.RTX?"DLSS":"FSR 2")&&quality1080.Fifo==gpu1080.Radeon&&quality1080.InternalW==1280&&quality1080.InternalH==720&&quality1080.Height==1080&&quality1080.Quality==0,"native FHD quality fallback");
     Check(Core.Pack(quality1080)==(gpu1080.RTX?"rc17-dlss":"rc17")&&quality1080.Env(gpu1080)["KYTY_NHL_RES_SCALE"]=="0.6667","native FHD fallback pack and scale");
     Check(!auto1080.Finish(low1080,0),"native FHD stale native sample at level 5");
     var staleQuality=Scenario(auto1080,quality1080,300).Sample;
     Check(!staleQuality.Native1080,"native FHD quality measurement");
     for(int round1080=0;round1080<5;round1080++){
      Check(auto1080.Finish(Scenario(auto1080,source1080,300).Sample,0)&&auto1080.State.Level==5&&auto1080.State.Native1080==(round1080==4),"native FHD cooldown and promotion "+round1080);
     }
     auto1080=new BenchPlan(gpu1080,source1080,1,false,lab1080,false);
     Check(auto1080.Matches(native)&&!auto1080.State.Last.Native1080&&!auto1080.Finish(staleQuality,0),"native FHD promotion persists and rejects stale quality");
     Check(auto1080.Finish(low1080,0)&&auto1080.Finish(Scenario(auto1080,source1080,266).Sample,0)&&auto1080.State.Level==6&&!auto1080.State.Native1080&&auto1080.Target(source1080).Quality==2,"native FHD to performance");
     auto1080.Set(true,true);
     Check(auto1080.State.Native1080&&auto1080.State.Last==null&&auto1080.Matches(native),"native FHD reset");
     auto1080.Set(false,false);
     auto1080=new BenchPlan(gpu1080,source1080,1,true,lab1080,false);
     Check(!auto1080.State.Enabled&&!auto1080.Matches(native)&&!auto1080.Finish(low1080,0),"native FHD manual mode persists");
    }
    // Real v1 shape, without either Native1080 field. A read must not rewrite this file.
    var oldCard=GPU(rx7,fhd);
    var oldPlan=new BenchPlan(oldCard,source1080,2,false,lab1080,false);
    string v1State="{\"Version\":1,\"Enabled\":true,\"Level\":5,\"Good\":0,\"Cooldown\":0,\"Stamp\":\"v1\",\"Last\":{\"Level\":5,\"Windows\":12,\"Seconds\":60,\"Frames\":3600,\"Format\":true,\"Recent\":[60]}}";
    File.WriteAllText(oldPlan.FileName,v1State);
    oldPlan=new BenchPlan(oldCard,source1080,2,false,lab1080,false);
    Check(oldPlan.State.Enabled&&!oldPlan.State.Native1080&&oldPlan.State.Level==5&&oldPlan.State.Stamp=="v1"&&oldPlan.State.Last!=null&&!oldPlan.State.Last.Native1080&&oldPlan.Target(source1080).Upscale=="FSR 2"&&File.ReadAllText(oldPlan.FileName)==v1State,"native FHD v1 stays on quality");
    Check(oldPlan.Finish(Scenario(oldPlan,source1080,300).Sample,0)&&!oldPlan.State.Native1080&&oldPlan.State.Good==1,"native FHD v1 first good");
    oldPlan=new BenchPlan(oldCard,source1080,2,false,lab1080,false);
    Check(oldPlan.Finish(Scenario(oldPlan,source1080,300).Sample,0)&&oldPlan.State.Native1080&&oldPlan.State.Decision=="up","native FHD v1 second good after restart");
    File.WriteAllText(oldPlan.FileName,"{\"Version\":1,\"Enabled\":false,\"Level\":6,\"Good\":0,\"Cooldown\":2}");
    oldPlan=new BenchPlan(oldCard,source1080,2,true,lab1080,false);
    Check(!oldPlan.State.Enabled&&oldPlan.State.Level==6&&!oldPlan.State.Native1080&&oldPlan.State.Cooldown==2,"native FHD v1 manual performance unchanged");
    foreach(var excluded1080 in new[]{GPU(rx7,"1920|1080|58"),GPU(rx7,"1600|900|60"),GPU(rx7,"2560|1080|60"),GPU(rx7,fhd,22527),
      GPU("NVIDIA GeForce RTX 4080|10de|15359|2704",fhd),GPU("AMD Radeon RX 6900 XT|1002|16384|73bf",fhd),GPU("Intel Arc A770|8086|16384|56a0",fhd)}){
     var lower1080=new BenchPlan(excluded1080,source1080,3,true,lab1080,false);
     Check(lower1080.Top==5&&!lower1080.State.Native1080&&lower1080.Target(source1080).Upscale!="Nativo","native FHD ineligible "+excluded1080.Name);
    }
    var edge1080=GPU("NVIDIA GeForce RTX 4080|10de|15360|2704","1920|1080|59",22528);
    Check(new BenchPlan(edge1080,source1080,3,true,lab1080,false).State.Native1080,"native FHD minimum thresholds");
    var uhd1080=new BenchPlan(oldCard,source1080,3,true,lab1080,true);
    Check(uhd1080.Top==0&&!uhd1080.State.Native1080&&uhd1080.Target(source1080).TemporaryUhd&&uhd1080.Target(source1080).Height==2160,"native FHD temporary UHD takes priority");
    var qhd1080=new BenchPlan(GPU(rx7,"2560|1440|60"),source1080,3,true,lab1080,false);
    Check(qhd1080.Top==3&&qhd1080.Target(source1080).Height==1440&&!qhd1080.State.Native1080,"native FHD QHD unchanged");
    foreach(var higher1080 in new[]{uhd1080,qhd1080}){
     for(int step1080=0;step1080<3;step1080++){
      Check(higher1080.Finish(Scenario(higher1080,source1080,266).Sample,0)&&!higher1080.State.Native1080,"native FHD higher ladder unchanged");
      if(higher1080.State.Level==5)break;
     }
     Check(higher1080.State.Level==5&&higher1080.Target(source1080).Upscale=="FSR 2","native FHD higher ladder keeps quality step");
    }
   }
   {
    // Synthetic public GitHub responses. Neither selection nor rejection uses the network.
    const string releaseBase="https://github.com/PuckLabs/PuckLabs-Launcher/releases/download/";
    string feedHash=new string('a',64);
    Func<string,string> feedRow=releaseVersion=>{
     string archiveName="PuckLabs-"+releaseVersion+"-win-x64.zip";
     return "{\"id\":4294967300,\"tag_name\":\"v"+releaseVersion+"\",\"draft\":false,\"prerelease\":"+
      (releaseVersion.Contains("-rc.")?"true":"false")+",\"assets\":[{\"name\":\""+archiveName+".sha256\"},"+
      "{\"id\":4294967301,\"name\":\""+archiveName+"\",\"state\":\"uploaded\",\"size\":336305,"+
      "\"digest\":\"sha256:"+feedHash.ToUpperInvariant()+"\",\"browser_download_url\":\""+releaseBase+
      "v"+releaseVersion+"/"+archiveName+"\"}]}";
    };
    string rc10=feedRow("1.0.0-rc.10"),rc9=feedRow("1.0.0-rc.9"),stable=feedRow("1.0.0");
    string draft=feedRow("9.0.0").Replace("\"draft\":false","\"draft\":true");
    string publicFeed="["+draft+","+rc10+","+feedRow("2.0.0-beta.1")+","+rc9+"]";
    var offer=ReleaseFeed.Select(publicFeed,"1.0.0-rc.8");
    Check(offer!=null&&offer.Version=="1.0.0-rc.10"&&offer.Hash==feedHash&&offer.Size==336305&&
     offer.Url==releaseBase+"v1.0.0-rc.10/PuckLabs-1.0.0-rc.10-win-x64.zip","public GitHub IDs and exact asset");
    Check(ReleaseFeed.Select(publicFeed,"1.0.0-rc.9").Version=="1.0.0-rc.10","RC 10 follows RC 9");
    Check(ReleaseFeed.Select(publicFeed,"1.0.0-rc.10")==null,"same or older RC ignored");
    Check(ReleaseFeed.Select("["+stable+","+rc10+"]","1.0.0-rc.9").Version=="1.0.0","final supersedes same-version RC");
    var engineProfile=new Setup{Upscale="FSR 2"};
    var rc17=Core.Files(engineProfile);
    Check(engineProfile.Engine=="Faceoff 0.70.2"&&Core.Pack(engineProfile)=="rc17"&&rc17.Count==15&&
     rc17["kyty_emulator.exe"]=="93c87d08cea29973ef9964fecf9462c9dd69bf5b1eb52ccc7d8f3f06b60d8899"&&rc17.ContainsKey("cfgGlobal.json"),"current engine and required payload");
    Check(Core.ZipBytes(engineProfile)==127944187&&Core.Url(engineProfile).EndsWith("/v0.70.2/Faceoff-v0.70.2.zip")&&
     Core.ZipHash(engineProfile)=="002ffe709b6b0423cf1563bcf40ee8bd24372ab085035f0039b29ffd52ac3024","pinned archive identity");
    Check(ReleaseFeed.Current=="1.3.3"&&ReleaseFeed.Display==ReleaseFeed.Current,"stable patch release");
    Check(ReleaseFeed.Select("["+feedRow(ReleaseFeed.Current)+"]","1.3.1-rc.2").Version==ReleaseFeed.Current,"stable patch supersedes preview");
    Check(ReleaseFeed.Select("["+feedRow("1.3.1-rc.2")+"]","1.3.0")==null,"stable users skip preview builds");
    var stableFeed="["+feedRow("1.3.0")+","+feedRow("1.2.0")+","+feedRow(ReleaseFeed.Current)+","+feedRow("1.2.2")+","+feedRow("1.2.1")+","+feedRow("1.1.0")+"]";
    // Keep upgrade paths independent of feed ordering and missing intermediate tags.
    var previewClients=Enumerable.Range(1,10).Select(sequence=>"1.0.0-rc."+sequence);
    var maintenanceClients=Enumerable.Range(0,10).Select(sequence=>"1.1."+sequence);
    foreach(string old in previewClients.Concat(maintenanceClients).Concat(new[]{"1.2.0","1.2.1","1.2.2","1.3.0","1.3.1-rc.1","1.3.1-rc.2","1.3.1","1.3.2"}))
     Check(ReleaseFeed.Select(stableFeed,old).Version==ReleaseFeed.Current,"direct update from "+old);
    Check(ReleaseFeed.Select(stableFeed,ReleaseFeed.Current)==null,"no stable update loop");
    Check(ReleaseFeed.Select("["+feedRow("1.3.2")+","+feedRow("1.3.0")+"]",ReleaseFeed.Current)==null,"never roll back to the previous release");
    Check(ReleaseFeed.Select("["+feedRow("1.2.0")+"]",ReleaseFeed.Current)==null,"no rollback while testing locally");
    Check(ReleaseFeed.Select("["+feedRow("1.1.0")+"]",previewClients.Last()).Version=="1.1.0","first stable upgrade from preview");
    Check(ReleaseFeed.Select("["+feedRow("1.1.0")+","+feedRow("1.2.0-rc.1")+"]","1.1.0")==null,"stay stable after upgrade");
    var patchVersion=maintenanceClients.ElementAt(1);
    Check(ReleaseFeed.Select("["+feedRow(patchVersion)+"]","1.1.0").Version==patchVersion,"maintenance update ordering");
    string mixedFeed="["+feedRow("2.0.0-rc.1")+","+feedRow("1.1.0")+","+stable+"]";
    Check(ReleaseFeed.Select(mixedFeed,"1.0.0").Version=="1.1.0","stable channel skips future RC");
    Check(ReleaseFeed.Select(mixedFeed,"1.1.0")==null,"stable channel ignores RC-only update");
    Check(ReleaseFeed.Select(mixedFeed,"1.0.0-rc.9").Version=="2.0.0-rc.1","RC channel follows highest eligible version");
    Check(ReleaseFeed.Select("["+draft+","+feedRow("1.0.0-rc.011")+","+feedRow("4.0.0-beta.2")+"]","1.0.0-rc.9")==null,"skip drafts and invalid tags");
    foreach(string malformed in new[]{
     rc10.Replace("https://","http://"),rc10.Replace("github.com/","github.com.invalid/"),
     rc10.Replace("/PuckLabs/","/AnotherOwner/"),rc10.Replace("/PuckLabs-Launcher/","/Other/"),
     rc10.Replace("/download/v1.0.0-rc.10/","/download/v1.0.0-rc.9/"),
     rc10.Replace("win-x64.zip\"}","win-x64.zip?other=1\"}"),
     rc10.Replace("sha256:","sha1:"),rc10.Replace(feedHash.ToUpperInvariant(),"FFFF"),
     rc10.Replace("-win-x64.zip","-win-arm64.zip"),rc10.Replace("uploaded","starter"),
     rc10.Replace("336305","1"),rc10.Replace("336305","999999999"),
     rc10.Replace("\"prerelease\":true","\"prerelease\":false"),rc10+","+rc10}){
     bool refused=false;
     try{ReleaseFeed.Select("["+rc9+","+malformed+"]","1.0.0-rc.8");}
     catch(InvalidDataException){refused=true;}
     Check(refused,"reject invalid release metadata without falling back to an older RC");
    }

    // Six inert entries per archive to exercise validation beyond the entry count.
    string updateHome=Path.Combine(storage,"updates");
    Directory.CreateDirectory(updateHome);
    InstallTests(updateHome);
    string marker=Path.Combine(updateHome,"outside.md");
    File.WriteAllText(marker,"keep");
    string[] packageNames={"PuckLabs.exe","Hardware.exe","PuckLabs.Audit.exe","README.md","NOTICE.md"};
    string badManifest=String.Join("\n",packageNames.Select(entryName=>new string('0',64)+"  "+entryName));
    foreach(string kind in new[]{"traversal","duplicate","broken","outer-hash","inner-hash","existing"}){
     string fixtureZip=Path.Combine(updateHome,kind+".zip"),targetDir=Path.Combine(updateHome,kind);
     if(kind=="broken")File.WriteAllText(fixtureZip,"invalid ZIP");
     else using(var fixtureArchive=System.IO.Compression.ZipFile.Open(fixtureZip,System.IO.Compression.ZipArchiveMode.Create)){
      foreach(string entryName in packageNames.Concat(new[]{"SHA256SUMS.txt"})){
       string actual=entryName;
       if(entryName=="README.md"&&kind=="traversal")actual="../outside.md";
       if(entryName=="README.md"&&kind=="duplicate")actual="Hardware.exe";
       using(var writer=new StreamWriter(fixtureArchive.CreateEntry(actual).Open(),System.Text.Encoding.ASCII))
        writer.Write(entryName=="SHA256SUMS.txt"?badManifest:"fixture");
      }
     }
     string existing=Path.Combine(targetDir,"PuckLabs.exe");
     if(kind=="existing"){Directory.CreateDirectory(targetDir);File.WriteAllText(existing,"previous");}
     string actualHash=Core.Hash(fixtureZip);
     string failure="";
     try{UpdatePackage.Extract(fixtureZip,targetDir,"1.0.0-rc.10",kind=="outer-hash"?new string('0',64):actualHash);}
     catch(InvalidDataException err){failure=err.Message;}
     Check(failure!=""&&(!kind.EndsWith("-hash")||failure.Contains("SHA-256")),"reject update ZIP "+kind);
     Check(kind=="existing"?File.ReadAllText(existing)=="previous"&&Directory.GetFileSystemEntries(targetDir).Length==1:
      !Directory.Exists(targetDir)&&!File.Exists(targetDir),"no update overwrite or publication "+kind);
     Check(Core.Hash(fixtureZip)==actualHash&&File.ReadAllText(marker)=="keep"&&
      Directory.GetFileSystemEntries(updateHome,".pl-*").Length==0,"update remains contained and removes staging "+kind);
    }
   }
   CareerTests.Run(Check);
   SaveBackupTests.Run(Check,storage);
   SessionLogTests.Run(Check);
   SceneTests.Run(Check,storage);
   Console.WriteLine("OK "+n+" checks");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
