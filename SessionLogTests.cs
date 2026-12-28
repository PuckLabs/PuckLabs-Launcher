using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Rink {
 public static class SessionLogTests {
  sealed class Sink:StringWriter {
   public int Flushes;
   public override void Flush(){Flushes++;base.Flush();}
  }
  static void LiveBenchmark(Action<bool,string> check){
   var sequence=new List<string>{
    "Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0",
    "NHL27PRESENT window=3840x2160 source=3840x2160 image=3840x2160+0+0 mode=keep-aspect-fills",
    "NHL27FLIPRATE: handle=1 rate=0 -> 1",
    "NHL27FPS t=1 frame=60 fps=60.0",
    "NHL27FRAMETIME t=5 frames=150 max=33.4ms over34=0 over50=0",
    "NHL27WHYSUM t=5 win=5.0 frames=150 slow=0 rate=1 mixed=0 dt=5000"
   };
   for(int i=2;i<=7;i++){
    if(i==7)sequence.Add("NHL27HITCHWHY t=32.45 dt=152.6ms rate=0");
    sequence.Add("NHL27WHYSUM t="+(5*i)+" win=5.0 frames=300 slow=0 rate=0 mixed=0 dt=5000");
    sequence.Add("NHL27FRAMETIME t="+(5*i)+" frames=300 max=16.8ms over34=0 over50=0");
   }
   foreach(string last in new[]{"Launcher exit=0x00000000","NHL27FPS t=36 fps=60 VK_ERROR_DEVICE_LOST",
    "NHL27DLSS status=rejected","Launcher exit=0xC0000005","Unhandled host exception: code=0xC0000005"}){
    var state=new SessionOutcome();
    var cfg=new Setup{Height=2160};
    var live=new BenchRun(cfg,0);var replay=new BenchRun(cfg,0);
    var actual=new List<bool>();var expected=new List<bool>();
    using(var log=new SessionLog(TextWriter.Null,state,s=>actual.Add(live.LoggedLine(s,state)))){
     foreach(var line in sequence.Concat(new[]{last})){log.Record(line);expected.Add(replay.Line(line));}
    }
    var json=new System.Web.Script.Serialization.JavaScriptSerializer();
    check(actual.SequenceEqual(expected)&&json.Serialize(live.Sample)==json.Serialize(replay.Sample)&&
     live.Sample.Windows==3&&live.Sample.Over50==1&&live.Sample.Failed!=(last=="Launcher exit=0x00000000"),
     "live benchmark matches replay including embedded faults and long frames: "+last);
   }
  }
  public static void Run(Action<bool,string> check){
   LiveBenchmark(check);
   var sink=new Sink();
   var state=new SessionOutcome();
   var seen=new List<string>();
   var values=new List<string>();
   string[] lines={
    "Launcher profile=Faceoff",
    "NHL27FPS t=1 frame=60 fps=60.0",
    "NHL27HITCHWHY t=1.1 fps=1",
    "NHL27FPS t=2 frame=120 fps=60.0 extra",
    "NHL27FPS t=3 frame=150 fps=30.0",
    "NHL27FPS t=4 frame=180 fps=bad fps=30.1",
    "NHL27FPS t=5 frame=210 fps=",
    "NHL27FPS t=6 frame=240 fps=30",
    "NHL27FPS t=7 frame=270 fps=30.0 fps=0",
    "NHL27FPS t=8 frame=330 fps=60.0",
    "NHL27FPS t=9 frame=390 fps=60.0 VK_ERROR_DEVICE_LOST",
    "Launcher exit=0x00000000"
   };
   using(var log=new SessionLog(sink,state,seen.Add,values.Add)){
    log.Record(null);
    foreach(var line in lines)log.Record(line);
   }
   check(values.SequenceEqual(new[]{"60.0","30.0","30.1","30","30.0","60.0"}),"publish changes only and preserve FPS spelling");
   check(seen.SequenceEqual(lines),"deliver raw ticks, including repeats, to benchmark");
   check(sink.ToString()==string.Join(sink.NewLine,lines)+sink.NewLine,"preserve session output order");
   check(sink.Flushes==11,"flush every FPS tick and launcher message once");
   check(state.EngineFault&&!state.LogIncomplete,"detect errors even on duplicate FPS ticks");
   // Real Faceoff startup. Never use CS compile announcements as a count
   // of completed pipelines; repeats and unrelated shader work are normal.
   const string begin="NHL27STARTTIME shader start-up begin t=637 ms";
   const string warm="Shader warm-up: 688 programs, 82 graphics and 371 compute pipelines in 5.4s";
   const string store="Pipeline store: 1932 stored; built 1492 in 0.2s after 0.0s for the programs; 440 were built already, 0 without their programs, 0 failed, 0 past the time limit, 10 threads";
   const string end="NHL27STARTTIME shader start-up end t=6242 ms";
   const string ready="In esecuzione  ·  Faceoff  ·  FSR 2";
   var progress=new List<string>();
   var ticks=new List<string>();
   using(var log=new SessionLog(TextWriter.Null,new SessionOutcome(),null,ticks.Add,progress.Add,ready)){
    log.Record("NHL27FPSLIMIT: play=0 menu=0 Hz");
    log.Record("NHL27PIPE compiling CS 0x1234");
    check(progress.Count==0,"ignore pre-start noise");
    log.Record(begin);log.Record(begin);log.Record("Shader warm-up: no records yet; recording during play");
    check(progress.SequenceEqual(new[]{"Preparazione shader…"}),"announce warm-up once");
    log.Record(warm);log.Record(warm);log.Record(store);log.Record(end);
    log.Record("NHL27STARTTIME game load end, shaders ready t=7730 ms (waited 0 ms for the shader start-up)");
    log.Record(lines[1]);log.Record(begin);log.Record(end);
   }
   check(progress.Count==3&&progress.Last()==ready+"  ·  Pipeline pronte  ·  1932 / 1932"&&
    (progress[1]=="Programmi shader  ·  688  ·  Preparazione pipeline…"),"use real totals, deduplicate progress and restore game state");
   check(ticks.SequenceEqual(new[]{"60.0"}),"first tick still reaches live counter");
   progress.Clear();
   using(var log=new SessionLog(TextWriter.Null,new SessionOutcome(),null,null,progress.Add,ready)){
    log.Record(begin);
    log.Record(store.Replace("1932","1935").Replace("0 failed","2 failed").Replace("0 past","1 past").Replace("programs;","programs (not all compiled);"));
    log.Record(lines[1]);log.Record(end);
   }
   check(progress.Count==2&&progress.Last()==ready+"  ·  Pipeline preparate in parte  ·  1932 / 1935","failures and timeouts excluded from ready count");
   string noBuild=store.Replace("1492 in","0 in").Replace("440 were","0 were");
   foreach(var prepState in new[]{
    new[]{noBuild.Replace("0 without","1932 without"),"Cache pipeline in ricostruzione"},
    new[]{noBuild.Replace("0 failed","1932 failed"),"Preparazione pipeline non riuscita"},
    new[]{noBuild.Replace("1932 stored","2940 stored").Replace("built 0 in","built 606 in").Replace("0 without","2334 without"),"Pipeline preparate in parte  ·  606 / 2940"},
    new[]{"Pipeline store: 0 pipelines stored, none built at start-up","Cache pipeline vuota"}
   }){
    progress.Clear();
    using(var log=new SessionLog(TextWriter.Null,new SessionOutcome(),null,null,progress.Add,ready)){
     log.Record(begin);log.Record(prepState[0]);log.Record(end);
    }
    check(progress.Count==2&&progress.Last()==ready+"  ·  "+prepState[1],"pipeline status: "+prepState[1]);
   }
   progress.Clear();
   using(var log=new SessionLog(TextWriter.Null,new SessionOutcome(),null,null,progress.Add,ready)){
    log.Record(store.Replace("1932","102"));
    log.Record(store.Replace("1492","2147483648"));
    log.Record("Pipeline store: 3 pipelines stored, none built at start-up");
    log.Record(lines[1]);log.Record(lines[1]);log.Record(begin);
   }
   check(progress.SequenceEqual(new[]{ready}),"first tick fallback, unknown startup formats and implausible counts");
   const string signature="Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027";
   const string exit="Launcher exit=0x00000141";
   var finish=new SessionOutcome();
   progress.Clear();
   using(var log=new SessionLog(TextWriter.Null,finish,null,null,progress.Add,ready)){
    log.Record(begin);log.Record(signature);log.Record(exit);log.Record(lines[1]);
   }
   check(finish.FinishFault&&finish.EngineFault&&finish.Failed&&progress.Count==1,"finish signature survives exit code, never announce running after a startup fault");
   foreach(string other in new[]{exit,signature.Replace("4484","4485"),signature.Replace("0027","0007"),"trace "+signature}){
    var different=new SessionOutcome();
    using(var log=new SessionLog(TextWriter.Null,different))log.Record(other);
    check(different.EngineFault&&!different.FinishFault,"do not infer a finish fault from a different exception or exit 321 alone");
   }
  }
 }
}
