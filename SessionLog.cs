using System;
using System.IO;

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
    if(tick&&fps!=null)PublishFps(line);
   }
  }
  // Match the first fps=([0-9.]+) exactly as before. Most ticks repeat
  // the previous value, so only allocate a string when the display changes.
  void PublishFps(string line){
   int pos=0;
   while((pos=line.IndexOf("fps=",pos,StringComparison.Ordinal))>=0){
    int start=pos+4;
    pos=start;
    while(pos<line.Length&&((line[pos]>='0'&&line[pos]<='9')||line[pos]=='.'))pos++;
    int length=pos-start;
    if(length==0)continue;
    if(last.Length!=length||String.CompareOrdinal(line,start,last,0,length)!=0){
     last=line.Substring(start,length);
     fps(last);
    }
    return;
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
