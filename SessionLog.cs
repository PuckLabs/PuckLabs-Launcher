using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Rink {
 public sealed class SessionOutcome {
  public string FileName="";
  public bool LogIncomplete,EngineFault,FinishFault;
  public string Backup="";
  public bool BackupWarning{get{return Backup=="skipped"||Backup=="failed";}}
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
  Action<string> startup;
  readonly string running;
  bool warming,reported;
  string ready="";
  public SessionLog(TextWriter writer,SessionOutcome result,Action<string> observe=null,Action<string> fps=null,Action<string> startup=null,string running="In esecuzione"){
   this.startup=startup;this.running=running;
   this.writer=writer;this.result=result;this.observe=observe;this.fps=fps;
  }
  public void Record(string line){
   if(line==null)return;
   lock(gate){
    bool tick=line.StartsWith("NHL27FPS t=",StringComparison.Ordinal);
    bool fault=SessionInfo.FaultLine(line);
    if(fault)result.EngineFault=true;
    if(fault&&SessionInfo.IsFinishFault(line))result.FinishFault=true;
    if(!result.LogIncomplete){
     try{
      writer.WriteLine(line);
      if(tick||fault||line.StartsWith("Launcher "))writer.Flush();
     }catch(IOException){result.LogIncomplete=true;}
      catch(UnauthorizedAccessException){result.LogIncomplete=true;}
      catch(ObjectDisposedException){result.LogIncomplete=true;}
    }
    if(startup!=null){
     if(fault||line.StartsWith("Launcher exit=",StringComparison.Ordinal))startup=null;
     else StartupLine(line,tick);
    }
    if(observe!=null)observe(line);
    if(tick&&fps!=null)PublishFps(line);
   }
  }
  // Faceoff emits milestones, not incremental totals. A shader program
  // is not a pipeline. Use only the counts in each completed phase.
  void StartupLine(string line,bool tick){
   if(tick||line.StartsWith("NHL27STARTTIME shader start-up end t=",StringComparison.Ordinal)||
      line.StartsWith("NHL27STARTTIME game load end, shaders ready t=",StringComparison.Ordinal)||
      line.StartsWith("NHL27STARTTIME first flip of the game t=",StringComparison.Ordinal)){
    var publish=startup;startup=null;
    publish(running+ready);
    return;
   }
   if(!warming&&line.StartsWith("NHL27STARTTIME shader start-up begin t=",StringComparison.Ordinal)){
    warming=true;
    startup("Preparazione shader…");
   }else if(!reported&&warming&&ready==""&&line.StartsWith("Shader warm-up: ",StringComparison.Ordinal)&&line.Length<192){
    var m=Regex.Match(line,@"^Shader warm-up: ([0-9]{1,8}) programs, [0-9]{1,8} graphics and [0-9]{1,8} compute pipelines in [0-9.]{1,12}s$");
    if(m.Success){
     reported=true;
     startup((m.Groups[1].Value=="0"?"":"Programmi shader  ·  "+m.Groups[1].Value+"  ·  ")+"Preparazione pipeline…");
    }
   }else if(ready==""&&line.StartsWith("Pipeline store: ",StringComparison.Ordinal)&&line.Length<320){
    if(line=="Pipeline store: 0 pipelines stored, none built at start-up"){
     ready="  ·  Cache pipeline vuota";
     return;
    }
    var m=Regex.Match(line,@"^Pipeline store: ([0-9]{1,8}) stored; built ([0-9]{1,8}) in [0-9.]{1,12}s after [0-9.]{1,12}s for the programs(?: \(not all compiled\))?; ([0-9]{1,8}) were built already, ([0-9]{1,8}) without their programs, ([0-9]{1,8}) failed, ([0-9]{1,8}) past the time limit, [0-9]{1,5} threads$");
    if(!m.Success)return;
    int total=int.Parse(m.Groups[1].Value),done=int.Parse(m.Groups[2].Value)+int.Parse(m.Groups[3].Value);
    int missing=int.Parse(m.Groups[4].Value);
    int left=missing+int.Parse(m.Groups[5].Value)+int.Parse(m.Groups[6].Value);
    if(total==0||done+left!=total)return;
    // A migrated store can have no usable records even after a successful
    // shader warm-up. Its counts cover only previously stored pipelines.
    if(done==0)ready=missing>0?"  ·  Cache pipeline in ricostruzione":"  ·  Preparazione pipeline non riuscita";
    else ready=(left==0?"  ·  Pipeline pronte":"  ·  Pipeline preparate in parte")+"  ·  "+done+" / "+total;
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
