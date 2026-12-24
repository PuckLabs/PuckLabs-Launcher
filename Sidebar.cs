using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Rink {
partial class Launcher {
 // Cache the task as well as the result so consecutive redraws share an in-flight read.
 readonly Dictionary<string,Task<SessionInfo>> lastGames=new Dictionary<string,Task<SessionInfo>>(StringComparer.OrdinalIgnoreCase);
 string lastGameFolder="",lastGameShown="";
 int lastGameVersion;

 static string LastGameKey(FileInfo file){
  return file.FullName+"|"+file.LastWriteTimeUtc.Ticks+"|"+file.Length;
 }
 static SessionInfo ReadLastGame(FileInfo file){
  try{
   bool partial;
   var info=Core.ParseLog(file.FullName,out partial);
   var after=new FileInfo(file.FullName);
   if(!after.Exists||after.Length!=file.Length||after.LastWriteTimeUtc!=file.LastWriteTimeUtc)return null;
   info.Truncated|=partial;
   return info;
  }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
   catch(FormatException){return null;}catch(OverflowException){return null;}
 }
 bool LastGameCurrent(int version,string folder,int slot){
  return w.IsLoaded&&!w.Dispatcher.HasShutdownStarted&&!busy&&version==lastGameVersion&&profile==slot&&Core.Run(p)==folder;
 }
 async void RefreshLastGame(){
  if(!w.IsLoaded||busy)return;
  string folder=Core.Run(p);
  int version=++lastGameVersion,slot=profile;
  if(folder!=lastGameFolder){lastGameFolder=folder;lastGameShown="";DrawLastGame(null);}
  try{
   var logs=await Task.Run(()=>Core.LogFiles(folder));
   if(!LastGameCurrent(version,folder,slot))return;
   // Keep the other engines' entries when switching profiles.
   var current=new HashSet<string>(logs.Select(LastGameKey),StringComparer.OrdinalIgnoreCase);
   foreach(string old in lastGames.Keys.Where(k=>k.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&!current.Contains(k)).ToArray())
    lastGames.Remove(old);
   foreach(var file in logs){
    string key=LastGameKey(file);
    Task<SessionInfo> read;
    if(!lastGames.TryGetValue(key,out read))lastGames[key]=read=Task.Run(()=>ReadLastGame(file));
    var info=await read;
    if(!LastGameCurrent(version,folder,slot))return;
    if(info==null){lastGames.Remove(key);continue;}
    if(info.Seconds<=0||info.RecentAction.Count==0)continue;
    string shown=key+"|"+UiLanguage.Current;
    if(lastGameShown==shown)return;
    DrawLastGame(info);
    T("LastGameTime").Text=file.LastWriteTime.ToString("HH:mm",CultureInfo.InvariantCulture)+(info.Truncated?"*":"");
    lastGameShown=shown;
    return;
   }
  }catch(Exception){/* Optional statistics must never block the launcher. */}
  if(LastGameCurrent(version,folder,slot)){lastGameShown="";DrawLastGame(null);}
 }
 void DrawLastGame(SessionInfo info){
  var chart=Get<UniformGrid>("LastGameChart");
  chart.Children.Clear();
  T("LastGameTime").Text=T("LastGameFps").Text=T("LastGamePeak").Text="—";
  chart.ToolTip=T("LastGameTime").ToolTip=info!=null&&info.Truncated?UiLanguage.Tr("Misura parziale"):null;
  if(info==null||info.Seconds<=0||info.RecentAction.Count==0)return;
  var culture=CultureInfo.GetCultureInfo(UiLanguage.Current=="EN"?"en-US":UiLanguage.Current=="DE"?"de-DE":"it-IT");
  double average=info.Frames/info.Seconds;
  if(average>=0&&!Double.IsInfinity(average))T("LastGameFps").Text=average.ToString("0.0",culture)+" FPS";
  if(info.MemSamples>0&&info.MaxVram>0&&!Double.IsInfinity(info.MaxVram))
   T("LastGamePeak").Text="VRAM · "+(info.MaxVram/1024).ToString("0.0",culture)+" GiB";
  var values=info.RecentAction.Skip(Math.Max(0,info.RecentAction.Count-24)).Select(x=>x.Fps).Where(v=>v>=0&&!Double.IsInfinity(v)).ToArray();
  double scale=Math.Max(60,values.DefaultIfEmpty().Max());
  for(int i=values.Length;i<24;i++)chart.Children.Add(new Border());
  var normal=ColorOf("#70C6F0");var slow=ColorOf("#FF9056");
  foreach(double fps in values)chart.Children.Add(new Border{
   Background=fps>=55?normal:slow,Height=27*(fps/scale),VerticalAlignment=VerticalAlignment.Bottom,
   Margin=new Thickness(1,0,1,0),CornerRadius=new CornerRadius(1),ToolTip=fps.ToString("0.0",culture)+" FPS"
  });
 }
}
}
