using System;
using System.IO;
using Rink;

static class SceneTests {
 static SessionInfo Log(int count,bool replay=false){
  var s=new SessionInfo();
  s.Line("Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0");
  s.Line("NHL27PRESENT window=3840x2160 source=3840x2160 image=3840x2160+0+0 mode=keep-aspect-fills");
  s.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 2 s (flips at rate "+(replay?"0":"1")+")");
  s.Line("NHL27HITCHWHY t=4.0 dt=300ms rate=1 chg=310 g_read=100");
  for(int i=1;i<=19;i++)
   s.Line("NHL27WHYSUM t="+(i*5)+" win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  for(int i=0;i<count;i++){
   string l="NHL27HITCHWHY t="+(100+4*i)+".14 dt=212.7ms rate=1 chg=283 g_read=0.3+18.7+133.5/469/57.3 q_wait=0.0+26.0+0.0/5/21.7";
   s.Line(l);s.Line(l);
  }
  s.Line("Launcher exit=0x00000000");
  return s;
 }
 public static void Run(Action<bool,string> check,string storage){
  var card=Card.Parse("SYS|i9|32508|3840|2160|120|1\nGPU|AMD Radeon RX 7900 XT|1002|20420|744c");
  var q=Setup.CareerProfile(card,storage,false);
  var light=Setup.CareerProfile(card,storage,false,true);
  check(q.MatchesCareer()&&light.MatchesCareer()&&!light.MatchesIce(false)&&!light.MatchesIce(true),"separate career variants");
  check(q.InternalW==2560&&q.InternalH==1440&&light.InternalW==2304&&light.InternalH==1296&&
   (long)light.InternalW*light.InternalH*100==(long)q.InternalW*q.InternalH*81,"19 percent fewer input pixels");
  var a=q.Env(card);var b=light.Env(card);
  check(q.Args()==light.Args()&&a.Count==b.Count&&b["KYTY_NHL_RES_SCALE"]=="0.9000","identical 4K output");
  foreach(var pair in a)if(pair.Key!="KYTY_NHL_RES_SCALE"&&b[pair.Key]!=pair.Value)throw new Exception("extra career change "+pair.Key);
  check(!b.ContainsKey("KYTY_FORCE_FLIP_RATE")&&!b.ContainsKey("KYTY_LATE_FLIP_NOW")&&b["KYTY_READBACK_QUEUE"]=="0"&&
   b["KYTY_FSR1"]=="0"&&!light.Auto&&light.Gen==0&&light.Upscale=="FSR 2"&&light.Fifo,"preserve career timing and user settings");
  var s=Log(2);
  check(s.ToScene.Over100==2&&s.ToIce.Over50==0&&s.ToScene.WaitBursts==2&&!s.RepeatedSceneWaits,"warmup and duplicate suppression");
  s.Line("NHL27HITCHWHY t=104.28 dt=102ms rate=1 chg=423 q_wait=38");
  s.Line("NHL27HITCHWHY t=107.25 dt=101ms rate=1 chg=160 d_pipe=91 g_read=80");
  s.Line("NHL27HITCHWHY t=111.18 dt=180ms rate=1 chg=1001 g_read=65");
  s.Line("NHL27HITCHWHY t=115.30 dt=150ms rate=0 chg=480 q_wait=35");
  s.Line("NHL27HITCHWHY t=117.20 dt=100ms rate=1 chg=200 g_read=100");
  check(!s.RepeatedSceneWaits&&s.ToScene.WaitBursts==2&&s.ToScene.Over50==5&&s.ToIce.Over100==1,"one burst per cut, exclude compile, late and reverse");
  s.Line("NHL27HITCHWHY t=120.0 dt=171ms rate=1 chg=92 q_wait=30");
  check(s.RepeatedSceneWaits&&s.ToScene.WaitBursts==3&&s.ToScene.PeakAge==283&&s.ToScene.PeakTime==100.14,"distinct slow entries");
  check(s.ChangeOver50==s.ToScene.Over50+s.ToIce.Over50&&s.ChangeOver100==s.ToScene.Over100+s.ToIce.Over100,"direction totals");
  s.Line("NHL27WHYSUM t=130.00 win=5.00 frames=150 slow=0 rate=1 mixed=0 dt=5000");
  s.Line("NHL27WHYSUM t=135.00 win=5.00 frames=149 slow=0 rate=1 mixed=0 dt=5000");
  check(s.SceneMinWindows==2&&s.SceneBelow30==1,"exactly thirty passes");
  check(s.OfferLight(q,card)&&!s.OfferLight(light,card),"offer only to heavier profile");
  var lower=q.Copy();lower.Quality=1;
  check(!s.OfferLight(lower,card),"do not increase rendering load");
  s.Line("NHL27RES: applied scale 0.8824");
  check(!s.OfferLight(q,card),"previous run had lower scale");
  check(Log(0).SceneReview==null&&Core.SceneWaits(null)==null,"no timed changes");
  s.Line("Launcher career_scale=60");
  check(s.CareerScale=="60%"&&s.SessionSummary.Contains("60%"),"log requested scale");
  s.Line("Launcher exit=0xC0000005");
  check(!s.RepeatedSceneWaits&&!Log(4,true).RepeatedSceneWaits,"exclude crash and unlocked replay");
  var partial=Log(4);partial.Truncated=true;
  check(!partial.RepeatedSceneWaits,"no cut decision on partial logs");
  var root=Path.Combine(storage,"cuts");
  var plan=new BenchPlan(card,q,1,true,root,true);
  var r=new BenchResult{Format=true,Level=0,Windows=20,Paired=20,Seconds=100,Frames=6000,SceneWaits=true};
  check(!plan.Matches(q)&&!plan.Matches(light),"manual career never follows Auto");
  check(!plan.Finish(r,1)&&!plan.State.TrimUhd,"ignore error exit");
  r.Paired=12;
  check(plan.Finish(r,0)&&!plan.State.TrimUhd,"ignore poor coverage");
  r.Paired=20;
  check(plan.Finish(r,0)&&plan.State.TrimUhd&&plan.State.Decision=="cuts"&&plan.Target(q).ScalePct==64,"one automatic UHD step");
  r.TrimUhd=true;
  for(int i=0;i<5;i++)check(plan.Finish(r,0)&&plan.State.Level==0&&plan.State.TrimUhd&&plan.State.Decision=="hold-cuts","cuts alone preserve 4K");
  plan=new BenchPlan(card,q,1,false,root,true);
  check(plan.State.TrimForCuts,"remember scene trim");
  r.SceneWaits=null;
  check(plan.Finish(r,0)&&plan.Finish(r,0)&&plan.State.TrimUhd&&plan.State.Good==0,"missing logs cannot demonstrate recovery");
  var clean=Log(0);
  for(int j=1;j<=3;j++){
   var stamp=(100+5*j).ToString();
   clean.Line("NHL27WHYSUM t="+stamp+" win=5.00 frames=180 slow=0 rate=1 mixed=1 dt=5000");
   clean.Line("NHL27FRAMETIME t="+stamp+" frames=180 max=33.3ms over50=0");
  }
  check(clean.SceneReview==false,"three paired changes");
  r.SceneWaits=clean.SceneReview;
  check(plan.Finish(r,0)&&plan.Finish(r,0)&&!plan.State.TrimUhd&&!plan.State.TrimForCuts,"recover quality on stable sessions");
  var nv=Card.Parse("SYS|i9|32508|3840|2160|120|1\nGPU|NVIDIA GeForce RTX 5080|10de|16384|1234");
  var nvPlan=new BenchPlan(nv,q,1,true,root,true);
  r.SceneWaits=true;r.TrimUhd=false;
  check(nvPlan.Finish(r,0)&&!nvPlan.State.TrimUhd,"leave DLSS alone");
  bool refused=false;
  try{Setup.CareerProfile(nv,storage,false,true);}catch(InvalidOperationException){refused=true;}
  check(refused,"hide reduced preset outside supported Radeon configs");
 }
}
