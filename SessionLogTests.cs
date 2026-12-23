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
  }
 }
}
