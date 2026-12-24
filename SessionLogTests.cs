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
  public static void Run(Action<bool,string> check){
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
   check(progress.Count>=2&&progress.Count<=3&&progress.Last()==ready+"  ·  Pipeline pronte  ·  1932 / 1932"&&
    (progress.Count!=3||progress[1]=="Shader pronti  ·  688  ·  Preparazione pipeline…"),"use real totals, deduplicate progress and restore game state");
   check(ticks.SequenceEqual(new[]{"60.0"}),"first tick still reaches live counter");
   progress.Clear();
   using(var log=new SessionLog(TextWriter.Null,new SessionOutcome(),null,null,progress.Add,ready)){
    log.Record(begin);
    log.Record(store.Replace("1932","1935").Replace("0 failed","2 failed").Replace("0 past","1 past").Replace("programs;","programs (not all compiled);"));
    log.Record(lines[1]);log.Record(end);
   }
   check(progress.Count==2&&progress.Last()==ready+"  ·  Pipeline pronte  ·  1932 / 1935","failures and timeouts excluded from ready count");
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
