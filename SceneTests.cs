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
 // The flip clock is deliberately unrelated to the frame clock.
 static SessionInfo CoverageLog(string replace=null,string with=""){
  string log=@"Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0
NHL27FLIPRATE: handle=1 rate=0 -> 1 at 1001.1 s flips=60 (flips at rate 1)
NHL27WHYSUM t=5 win=5 frames=180 slow=0 rate=1 mixed=1 dt=5000
NHL27FLIPRATE: handle=1 rate=1 -> 0 at 1006.1 s flips=210 (flips at rate 0)
NHL27WHYSUM t=10 win=5 frames=260 slow=0 rate=0 mixed=1 dt=5000
NHL27WHYSUM t=15 win=5 frames=300 slow=0 rate=0 mixed=0 dt=5000
NHL27FLIPRATE: handle=1 rate=0 -> 1 at 1019.8 s flips=1020 (flips at rate 1)
NHL27HITCHWHY t=20.00 dt=160ms rate=1 chg=210
NHL27WHYSUM t=20 win=5 frames=290 slow=1 rate=1 mixed=1 dt=5000
NHL27HITCHWHY t=20.21 dt=140ms rate=1 chg=421
NHL27FLIPRATE: handle=1 rate=1 -> 0 at 1021.0 s flips=1050 (flips at rate 0)
NHL27HITCHWHY t=22.00 dt=210ms rate=0 chg=1001
NHL27WHYSUM t=25 win=5 frames=240 slow=2 rate=0 mixed=1 dt=5000
NHL27FLIPRATE: handle=1 rate=0 -> 1 at 1026.0 s flips=1330 (flips at rate 1)
NHL27WHYSUM t=30 win=5 frames=180 slow=0 rate=1 mixed=1 dt=5000
NHL27WHYSUM t=35 win=5 frames=150 slow=0 rate=1 mixed=0 dt=5000
Launcher exit=0x00000000";
  if(replace!=null)log=log.Replace(replace,with);
  var info=new SessionInfo();
  foreach(string line in log.Split('\n'))info.Line(line.TrimEnd('\r'));
  return info;
 }
 // Include the initial menu and return to play. Those mixed reports
 // alone must not qualify as two observed entries after play started.
 static SessionInfo RecoveryLog(int entries,bool slow=false,bool complete=true,int entryMs=0,int returnMs=0){
  var s=new SessionInfo();
  s.Line("Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0");
  s.Line("NHL27PRESENT window=3840x2160 source=3840x2160 image=3840x2160+0+0 mode=keep-aspect-fills");
  s.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 2.0 s flips=60 (flips at rate 1)");
  s.Line("NHL27WHYSUM t=5 win=5.00 frames=160 slow=0 rate=1 mixed=1 dt=5000");
  s.Line("NHL27FRAMETIME t=5 frames=160 max=33.3ms over50=0");
  s.Line("NHL27FLIPRATE: handle=1 rate=1 -> 0 at 9.0 s flips=230 (flips at rate 0)");
  s.Line("NHL27WHYSUM t=10 win=5.00 frames=160 slow=0 rate=0 mixed=1 dt=5000");
  s.Line("NHL27FRAMETIME t=10 frames=160 max=33.3ms over50=0");
  for(int t=15;t<=110;t+=5){
   s.Line("NHL27WHYSUM t="+t+" win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
   s.Line("NHL27FRAMETIME t="+t+" frames=300 max=16.7ms over50=0");
  }
  for(int i=0;i<entries;i++){
   int t=115+i*10;
   s.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at "+(t-4)+".0 s flips="+(6295+i*450)+" (flips at rate 1)");
   int entry=slow?170:i==0?entryMs:0;
   if(entry>0)s.Line("NHL27HITCHWHY t="+(t-4)+".20 dt="+entry+"ms rate=1 chg=200 q_wait=90");
   s.Line("NHL27WHYSUM t="+t+" win=5.00 frames=180 slow="+(entry>0?1:0)+" rate=1 mixed=1 dt=5000");
   s.Line("NHL27FRAMETIME t="+t+" frames=180 "+(entry>0?"max="+entry+"ms over50=1":"max=33.3ms over50=0"));
   if(i+1<entries){
    s.Line("NHL27FLIPRATE: handle=1 rate=1 -> 0 at "+(t+1)+".0 s flips="+(6445+i*450)+" (flips at rate 0)");
    int back=i==0?returnMs:0;
    if(back>0)s.Line("NHL27HITCHWHY t="+(t+1)+".20 dt="+back+"ms rate=0 chg=200 q_wait=90");
    s.Line("NHL27WHYSUM t="+(t+5)+" win=5.00 frames=270 slow="+(back>0?1:0)+" rate=0 mixed=1 dt=5000");
    s.Line("NHL27FRAMETIME t="+(t+5)+" frames=270 "+(back>0?"max="+back+"ms over50=1":"max=33.3ms over50=0"));
   }else if(complete)s.Line("NHL27WHYSUM t="+(t+5)+" win=5.00 frames=150 slow=0 rate=1 mixed=0 dt=5000");
  }
  s.Line("Launcher exit=0x00000000");
  return s;
 }
 static void CheckCoverage(Action<bool,string> check){
  var s=CoverageLog();
  check(s.ToScene.ObservedChanges==2&&s.ToIce.ObservedChanges==1&&s.ToScene.LongChanges==1&&
   s.ExcessPerChange(s.ToScene)==50&&s.ExcessPerChange(s.ToIce)==0,"include clean changes, sum late frames across windows, ignore age over 1000 ms");
  var edge=CoverageLog("chg=1001","chg=1000");
  check(edge.ExcessPerChange(edge.ToIce)==110,"include age exactly 1000 ms on return");
  check(s.ToScene.ChangesAt150==1&&s.ToIce.ChangesAt150==0&&edge.ToIce.ChangesAt150==1,
   "separate 150 ms changes by direction and exclude frames after the first second");
  check(CoverageLog("dt=160ms","dt=149.9ms").ToScene.ChangesAt150==0&&
   CoverageLog("dt=160ms","dt=150ms").ToScene.ChangesAt150==1&&
   CoverageLog("dt=140ms","dt=151ms").ToScene.ChangesAt150==1,
   "include the 150 ms boundary without double counting across windows");
  s.Truncated=true;
  check(!s.ExcessPerChange(s.ToScene).HasValue&&s.ToScene.Excess100==100,"partial data retains raw totals only");
  foreach(var bad in new[]{CoverageLog("60 FPS","120 FPS"),CoverageLog("FG=0","FG=1"),CoverageLog("chg=421","chg=bad"),
   CoverageLog("chg=421","chg=120"),CoverageLog("1019.8","1001.0"),CoverageLog("slow=2","slow=1"),
   CoverageLog("NHL27FLIPRATE: handle=1 rate=1 -> 0 at 1021","missing"),CoverageLog("NHL27WHYSUM t=35","missing"),
   CoverageLog("Launcher profile","missing"),CoverageLog("Launcher exit","missing"),CoverageLog("0x00000000","0xC0000005"),
   CoverageLog("Launcher exit","NHL27FLIPRATE: handle=1 rate=0\nLauncher exit"),
   CoverageLog("Launcher exit","NHL27ENV KYTY_FORCE_FLIP_RATE=0\nLauncher exit"),
   CoverageLog("Launcher exit","NHL27ENV KYTY_MENU_VBLANK_HZ=60\nLauncher exit")})
   check(!bad.ExcessPerChange(bad.ToScene).HasValue&&!bad.ExcessPerChange(bad.ToIce).HasValue,"require complete, consistent rate telemetry");
  s=CoverageLog();s.Resizes++;
  check(!s.ExcessPerChange(s.ToScene).HasValue,"hide per-change cost after resize");
  const string row="Cambi osservati   2   ·   Cambi ≥ 150 ms   1\nEccesso medio oltre 100 ms per cambio   50.00 ms";
  check(UiLanguage.Translate(row,"EN").Contains("Mean excess above 100 ms per transition")&&
   UiLanguage.Translate(row,"DE").Contains("Mittlere Überschreitung von 100 ms pro Wechsel"),"localized average per change");
  check(UiLanguage.Translate(row,"EN").Contains("Transitions ≥ 150 ms")&&
   UiLanguage.Translate(row,"DE").Contains("Wechsel ≥ 150 ms"),"localized count at 150 ms");
 }
 public static void Run(Action<bool,string> check,string storage){
  CheckCoverage(check);
  var card=Card.Parse("SYS|i9|32508|3840|2160|120|1\nGPU|AMD Radeon RX 7900 XT|1002|20420|744c");
  var q=Setup.CareerProfile(card,storage,false);
  var light=Setup.CareerProfile(card,storage,false,true);
  check(q.MatchesCareer()&&light.MatchesCareer()&&!light.MatchesIce(false)&&!light.MatchesIce(true),"separate career variants");
  check(q.InternalW==2560&&q.InternalH==1440&&light.InternalW==2304&&light.InternalH==1296&&
   (long)light.InternalW*light.InternalH*100==(long)q.InternalW*q.InternalH*81,"19 percent fewer input pixels");
  var a=q.Env(card);var b=light.Env(card);
  check(b["KYTY_LAZY_SHARED_WRITES_RATES"]=="all","keep official Faceoff write policy");
  var temp=light.Copy();temp.TemporaryUhd=true;
  check(!temp.ForLaunch(true).TemporaryUhd&&temp.TemporaryUhd&&temp.ForLaunch(false).TemporaryUhd,"one desktop fallback");
  var trial=Log(4);trial.Line("Launcher save_backup=created");
  check(trial.SceneReview==true&&trial.BackupState=="created"&&!trial.HasFault,"a verified backup leaves the benchmark unchanged");
  check(q.Args()==light.Args()&&a.Count==b.Count&&b["KYTY_NHL_RES_SCALE"]=="0.9000","identical 4K output");
  foreach(var pair in a)if(pair.Key!="KYTY_NHL_RES_SCALE"&&b[pair.Key]!=pair.Value)throw new Exception("extra career change "+pair.Key);
  check(!b.ContainsKey("KYTY_FORCE_FLIP_RATE")&&!b.ContainsKey("KYTY_LATE_FLIP_NOW")&&b["KYTY_READBACK_QUEUE"]=="0"&&
   b["KYTY_FSR1"]=="0"&&!light.Auto&&light.Gen==0&&light.Upscale=="FSR 2"&&light.Fifo,"preserve career timing and user settings");
  var stalls=new SessionInfo();
  stalls.Line("NHL27HITCHWHY t=5 dt=4500ms rate=1 d_pipe=4400");
  stalls.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 6.6 s (flips at rate 1)");
  stalls.Line("NHL27HITCHWHY t=8 dt=999.9ms rate=1 d_pipe=950");
  stalls.Line("NHL27HITCHWHY t=9 dt=1000ms rate=0 d_pipe=909");
  stalls.Line("NHL27HITCHWHY t=10 dt=12345ms rate=1 d_pipe=11000");
  check(stalls.StallSummary==""&&stalls.Stalls.Count==0,"exclude startup, short, action and invalid times");
  for(int n=0;n<2;n++)stalls.Line("NHL27HITCHWHY t=176.80 dt=4900.4ms rate=1 d_pipe=4447.6+0.0+0.0/62/983.7");
  check(stalls.Stalls.Count==1&&!stalls.StallSummary.Contains("Prima del primo")&&stalls.Stalls.PipelineAtPeak==4447.6,"no duplicate or unproven early classification");
  stalls.Line("NHL27WHYSUM t=211.20 win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
  stalls.Line("NHL27HITCHWHY t=216 dt=1000ms rate=1 d_pipe=2");
  stalls.Line("NHL27HITCHWHY t=225 dt=3000ms rate=1 d_pipe=1200+300+0/2/1199");
  stalls.Line("NHL27PIPESTORE prebuilt=1705 used=1285 rebuilt=0 first_use=85 stored=85");
  stalls.Line("NHL27PIPESTORE prebuilt=1705 used=1285 rebuilt=0 first_use=85 stored=100");
  check(stalls.Stalls.Count==3&&stalls.Stalls.LongPipeline==2&&stalls.Stalls.Early==1&&stalls.Stalls.PeakEnd==176.8&&stalls.Stalls.Peak==4900.4&&stalls.Stalls.Total==8900.4,"include threshold, separate early, count pipe and preserve peak");
  check(stalls.CachedThisRun==85&&stalls.StallSummary.Contains("Prima del primo")&&stalls.StallSummary.Contains("85")&&stalls.ChangeOver50==0&&!stalls.RepeatedSceneWaits,"new pipeline counters are cumulative, no impact on scale");
  stalls.Truncated=true;
  check(!stalls.StallSummary.Contains("Prima del primo"),"no early classification for partial data");
  stalls.Line("NHL27HITCHWHY t=244.01 dt=5000.9ms rate=1");
  check(stalls.Stalls.PeakPipelineText=="—"&&stalls.Stalls.LongPipeline==2,"absent pipeline measurement is unknown");
  foreach(string key in new[]{"d_cwait","d_compile","g_compile"}){
   var compiled=Log(2);
   compiled.Line("NHL27HITCHWHY t=205.99 dt=416.9ms rate=1 chg=400 d_pipe=9.7+0.0+0.0/30/2.1 "+key+"=217.7+0.0+0.0/11/169.7 q_wait=0.0+113.3+0.0/3/91.0");
   check(compiled.ToScene.WaitBursts==2&&!compiled.RepeatedSceneWaits&&compiled.ToScene.ChangesAt150==3&&
    compiled.ChangePeak==416.9&&compiled.PipeMs==9.7,"keep measured pause without tuning on compilation "+key);
   compiled.Line("NHL27HITCHWHY t=212.33 dt=152ms rate=1 chg=210 d_cwait=25 g_compile=19 d_compile=22 d_pipe=15 g_read=62");
   check(compiled.RepeatedSceneWaits&&compiled.ToScene.WaitBursts==3,"do not add overlapping counters "+key);
  }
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
  var one=RecoveryLog(1,true);
  check(one.TransitionPairs==3&&one.ToScene.ObservedChanges==1&&one.ExcessPerChange(one.ToScene)==70&&
   one.SceneReview==null,"the initial menu and return to play cannot establish scene recovery");
  check(RecoveryLog(2).SceneReview==null&&RecoveryLog(3,false,false).SceneReview==null,
   "require three observed scene entries and coverage of the final change");
  check(RecoveryLog(3,true).SceneReview==true,"retain the conservative hold after repeated scene waits");
  foreach(var late in new[]{RecoveryLog(3,entryMs:150),RecoveryLog(3,returnMs:151)}){
   check(late.ExcessPerChange(late.ToScene).HasValue&&late.ExcessPerChange(late.ToIce).HasValue&&
    late.SceneReview==null&&!late.RepeatedSceneWaits,"one 150 ms transition neither trims nor restores 4K scale");
   r.SceneWaits=late.SceneReview;
   check(plan.Finish(r,0)&&plan.State.TrimForCuts&&plan.State.Good==0,"keep the previous trim after an isolated pause");
  }
  check(RecoveryLog(3,entryMs:149,returnMs:149).SceneReview==false,"sub-threshold isolated changes allow recovery");
  var clean=RecoveryLog(3);
  check(clean.ToScene.ObservedChanges==3&&clean.SceneReview==false,"three verified scene entries");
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
