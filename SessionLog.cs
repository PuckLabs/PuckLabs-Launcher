using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Rink {
 public sealed class SessionOutcome {
  public string FileName="";
  public bool LogIncomplete,EngineFault;
  public bool Failed {get{return LogIncomplete||EngineFault;}}
 }
 // Serialize both output streams. A write failure must not stop pipe draining
 // or keep the process owner from waiting and restoring the original display.
 public sealed class SessionLog : IDisposable {
  readonly TextWriter writer;
  readonly SessionOutcome result;
  readonly Action<string> observe,fps;
  readonly object gate=new object();
  string last="";
  public SessionLog(TextWriter writer,SessionOutcome result,Action<string> observe=null,Action<string> fps=null){
   this.writer=writer;this.result=result;this.observe=observe;this.fps=fps;
  }
  public void Record(string line){
   if(line==null)return;
   lock(gate){
    bool tick=line.StartsWith("NHL27FPS t=",StringComparison.Ordinal);
    bool fault=SessionInfo.FaultLine(line);
    if(fault)result.EngineFault=true;
    if(!result.LogIncomplete){
     try{
      writer.WriteLine(line);
      if(tick||fault||line.StartsWith("Launcher "))writer.Flush();
     }catch(IOException){result.LogIncomplete=true;}
      catch(UnauthorizedAccessException){result.LogIncomplete=true;}
      catch(ObjectDisposedException){result.LogIncomplete=true;}
    }
    if(observe!=null)observe(line);
    if(tick&&fps!=null){
     var m=Regex.Match(line,@"fps=([0-9.]+)");
     if(m.Success&&m.Groups[1].Value!=last){last=m.Groups[1].Value;fps(last);}
    }
   }
  }
  public void Dispose(){
   lock(gate){
    try{writer.Dispose();}
    catch(IOException){result.LogIncomplete=true;}
    catch(UnauthorizedAccessException){result.LogIncomplete=true;}
   }
  }
 }
}
