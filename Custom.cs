using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Rink {
partial class Launcher {
 Setup held;
 string heldDevice="";
 string compared="";
 bool heldIsA=true;
 bool sliders;
 static string Pct(double x){return (100*x).ToString("0.#")+"%";}
 static string Side(Setup s){
  return s.Height+"p · "+s.UpscaleLabel()+" · "+(s.GameScale?(s.SeparateReadback?"Auto GPU":"Auto"):Pct(s.Ratio))+" · "+s.Fps+(s.UnlockScenes?" FIFO + Replay":s.Fifo?" FIFO":" FPS")+" · RCAS "+s.Sharp+"%";
 }
 void CompareView(){
  bool ok=held!=null&&heldDevice==c.Key;
  if(!ok){held=null;heldIsA=true;}
  B("CSwap").IsEnabled=ok;B("CClear").IsEnabled=ok;
  B("CHold").Content=ok?"Aggiorna A":"Memorizza A";
  T("CActive").Text=(ok?(heldIsA?"B    ":"A    "):"Ora    ")+Side(p);
  T("CCompare").Text=ok?(heldIsA?"A    ":"B    ")+Side(held):"Nessun confronto attivo";
  string help="Premi «Memorizza A», cambia i valori e usa «Scambia A / B». Puoi salvare solo il profilo attivo.";
  if(ok){
   bool fixedScale=!p.GameScale&&!held.GameScale;
   double changes=fixedScale?(p.InternalW*(double)p.InternalH)/(held.InternalW*(double)held.InternalH)-1:0;
   var d=new List<string>();
   if(p.PrebuildSeconds!=held.PrebuildSeconds)d.Add("pipeline");
   if(p.CopyWorkers(c)!=held.CopyWorkers(c))d.Add("copie immagini");
   if(p.UseEarlyReadback(c)!=held.UseEarlyReadback(c))d.Add("letture GPU");
   if(p.ActiveCommands(c)!=held.ActiveCommands(c))d.Add("comandi grafici");
   if(p.DeferLateFlip!=held.DeferLateFlip)d.Add("ritardi");
   if(p.TemporaryUhd!=held.TemporaryUhd||p.Full!=held.Full||p.Exact!=held.Exact)d.Add("schermo");
   if(p.Gen!=held.Gen)d.Add("generazione");
   help=!fixedScale?"Scala del gioco. Pixel interni variabili.":"Pixel interni rispetto a "+(heldIsA?"A":"B")+"    "+(changes*100).ToString("+0.#;-0.#;0")+"%";
   help+=d.Count>0?"\nAltre differenze    "+String.Join(", ",d)+".":"\nIl confronto si azzera quando chiudi PuckLabs.";
  }
  T("CChanges").Text=help;
  if(ok)T("CCompare").ToolTip=held.Detail+"    ·    "+held.PrebuildSeconds+" s    ·    "+(held.DeferLateFlip?"Recupero differito":"Recupero standard");
  else T("CCompare").ToolTip=null;
 }
 void SliderLabels(){
  string ratio=p.GameScale?"Auto":Pct(p.Ratio);
  T("CScaleVal").Text=p.GameScale?p.GameScaleLabel():ratio+(p.ScalePct>0?"   ·   Custom":p.Upscale=="Nativo"?"   ·   Nativo":p.Quality==0?"   ·   Qualità":p.Quality==1?"   ·   Bilanciata":"   ·   Prestazioni");
  T("CSharpVal").Text=p.Sharp==0?"Off":p.Sharp+"%";
  T("CRoute").Text=p.Detail;
  Get<Border>("CBar").Width=345*p.Ratio*p.Ratio;
  T("CPixels").Text=p.GameScale?"—":Pct(p.Ratio*p.Ratio);
  T("CEngine").Text=p.Engine+"    /    "+p.UpscaleLabel()+"    /    "+p.Fps+" FPS"+(p.UnlockScenes?" FIFO + Replay":p.Fifo?" FIFO":"");
  T("CFrame").Text="Obiettivo per fotogramma    "+(1000.0/p.Fps).ToString("0.00")+" ms";
  T("CNote").Text=p.TemporaryUhd?"Desktop in 4K durante la partita. La risoluzione di Moonlight resta invariata.":(p.Width>c.W||p.Height>c.H)?"Il desktop mostra al massimo "+Fit()+". Controlla la voce Schermo.":"Per vedere gli FPS della partita apri Diagnosi.";
  T("Route").Text=p.Detail;T("Budget").Text="Scala interna    "+ratio;
  Get<Border>("VBar").Width=300*p.Ratio;
  T("Val3").Text=p.GameScale?p.GameScaleLabel():p.Upscale=="Nativo"?"100%   ·   Nativo":p.ScalePct>0?"Custom   ·   "+ratio:new[]{"Qualità","Bilanciata","Prestazioni"}[p.Quality]+"   ·   "+ratio;
  T("SharpVal").Text=T("CSharpVal").Text;
  B("Profile").Content="Profilo "+profile+(changed?"   •":"")+"    ▾";
  CompareView();
 }
 void Adjust(int kind,double value){
  if(sliders||rendering||busy)return;
  sliders=true;
  try{
   if(kind==0){
    if(p.Upscale=="Nativo"||p.Duy||p.GameScale)return;
    p.ScalePct=Math.Min(p.MaxPct,Math.Max(50,(int)Math.Round(value)));
   }else{
    p.Sharp=Math.Min(100,Math.Max(0,(int)Math.Round(value)));
    Get<Slider>("Sharp").Value=p.Sharp;Get<Slider>("CSharp").Value=p.Sharp;
   }
   changed=true;selected=-1;
   for(int i=0;i<5;i++)Paint(B("P"+i),false);
   if(!T("Summary").Text.Contains(UiLanguage.Tr("Modifiche non salvate")))T("Summary").Text+="   •   Modifiche non salvate";
   DrawIce();RefreshReadControls();SliderLabels();
   if(page==0)Hint(4);RefreshBench();
  }finally{sliders=false;}
 }
 void DrawCustom(){
  bool native=p.Upscale=="Nativo";
  var s=Get<Slider>("CScale");s.Maximum=p.MaxPct;s.Value=Math.Round(p.Ratio*100);
  s.IsEnabled=!native&&!p.Duy&&!p.GameScale;
  T("CScaleHelp").Text=p.GameScale?"Per impostare una scala fissa, scegli Qualità in Grafica.":native?"Per cambiare la scala, attiva un upscaler come FSR.":p.Duy?"Con FSR 4 scegli la qualità in Grafica.":p.Height==2160?"In 4K la scala va dal 50 al 66,7%, fino a 2560 × 1440 interni.":"Dal 50 al 100%. Più dettaglio richiede più lavoro alla GPU.";
  Get<Slider>("CSharp").Value=p.Sharp;
  B("CResolution").Content=p.Size+"    ▾";
  B("CUpscale").Content=p.UpscaleLabel()+"    ▾";
  B("CScreen").Content=T("Val7").Text+"    ▾";
  B("CTarget").Content=T("Val5").Text+"    ▾";
  B("CPre").IsEnabled=!p.Duy;B("CLate").IsEnabled=!p.Duy&&!p.ReplayUhd();
  B("CCopies").Visibility=p.CanShareCopies(c)?Visibility.Visible:Visibility.Collapsed;
  B("CCopies").Content=(p.ParallelCopies.HasValue?(p.ParallelCopies.Value?"Immagini   ·   +2 thread":"Immagini   ·   Standard"):
   p.CopyWorkers(c)>0?"Immagini   ·   Auto (+2 thread)":"Immagini   ·   Auto (standard)")+"    ▾";
  B("CPre").Content=p.Duy?"Default duy64":"Fino a "+p.PrebuildSeconds+" secondi    ▾";
  B("CLate").Content=p.Duy?"Default duy64":p.DeferLateFlip?"Attendi il ciclo    ▾":"Appena pronti    ▾";
  RefreshReadControls();
  SliderLabels();
 }
 void RefreshReadControls(){
  bool commands=p.CanTuneCommands(c);
  T("CSpeedLabel").Visibility=commands?Visibility.Collapsed:Visibility.Visible;
  B("CCommand").Visibility=commands?Visibility.Visible:Visibility.Collapsed;
  B("CCommand").Content=(p.Commands==CommandPolicy.SeparateCores?"Comandi   ·   Core separati":
   p.Commands==CommandPolicy.ShortBatches?"Comandi   ·   Invii brevi":
   p.Commands==CommandPolicy.SingleWait?"Comandi   ·   Attesa singola":"Comandi   ·   Standard")+"    ▾";
  B("CReads").Visibility=p.CanScheduleReads(c)?Visibility.Visible:Visibility.Collapsed;
  B("CReads").Content=(!p.EarlyReadback.HasValue?"Letture GPU   ·   Auto":
   p.EarlyReadback.Value?"Letture GPU   ·   Anticipo":"Letture GPU   ·   Standard")+"    ▾";
  T("CTip").Text=p.UseEarlyReadback(c)?"Invio anticipato attivo. Per confrontare i cambi di scena, scegli Letture GPU standard.":p.SeparateReadback?"Coda GPU separata. Per disattivarla, scegli Scala del gioco in Grafica.":p.ReplayUhd()?"In 4K Replay i fotogrammi in ritardo compaiono appena pronti.":p.Duy?"duy64 usa i tempi di preparazione predefiniti.":p.DeferLateFlip?"«Attendi il ciclo» è sperimentale. Se il gioco rallenta, scegli «Appena pronti».":p.PrebuildSeconds<Setup.DefaultPrebuild?"Per preparare più pipeline all’avvio, scegli 120 secondi.":"Il gioco parte appena termina la preparazione delle pipeline note.";
 }
 void BindCustom(){
  On("CResolution",()=>Pick(1,"CResolution"));On("CUpscale",()=>Pick(2,"CUpscale"));
  On("CTarget",()=>Pick(5,"CTarget"));On("CScreen",()=>Pick(7,"CScreen"));
  Get<Slider>("CScale").ValueChanged+=(o,e)=>Adjust(0,e.NewValue);
  Get<Slider>("CSharp").ValueChanged+=(o,e)=>Adjust(1,e.NewValue);
  On("CCopies",()=>Pop(B("CCopies"),new[]{"Automatico","Standard   ·   Un solo thread","2 thread aggiuntivi"},i=>{
   p.ParallelCopies=i==0?(bool?)null:i==2;Alter();
  },!p.ParallelCopies.HasValue?0:p.ParallelCopies.Value?2:1));
  On("CCommand",()=>Pop(B("CCommand"),new[]{"Standard","Core separati","Attesa singola","Invii brevi"},i=>{
   p.Commands=(CommandPolicy)i;Alter();
  },Enum.IsDefined(typeof(CommandPolicy),p.Commands)?(int)p.Commands:(int)CommandPolicy.Standard));
  On("CReads",()=>Pop(B("CReads"),new[]{"Automatico","Letture GPU standard","Invio anticipato"},i=>{
   p.EarlyReadback=i==0?(bool?)null:i==2;Alter();
  },!p.EarlyReadback.HasValue?0:p.EarlyReadback.Value?2:1));
  On("CDefault",()=>{p.EarlyReadback=null;p.ParallelCopies=null;p.Commands=CommandPolicy.Standard;p.SetQuality(0);p.Sharp=0;p.UnlockScenes=false;p.DeferLateFlip=false;p.PrebuildSeconds=p.Duy?60:Setup.DefaultPrebuild;Alter();});
  On("CPre",()=>Pop(B("CPre"),new[]{"15 secondi","30 secondi","60 secondi","120 secondi   ·   Standard"},i=>{p.PrebuildSeconds=new[]{15,30,60,Setup.DefaultPrebuild}[i];Alter();},Array.IndexOf(new[]{15,30,60,Setup.DefaultPrebuild},p.PrebuildSeconds)));
  On("CLate",()=>Pop(B("CLate"),new[]{"Appena pronti   ·   Standard","Attendi il ciclo   ·   Prova"},i=>{p.DeferLateFlip=i==1;Alter();},p.DeferLateFlip?1:0));
  On("CHold",()=>{held=p.Copy();heldDevice=c.Key;heldIsA=true;CompareView();});
  On("CClear",()=>{held=null;CompareView();});
  On("CSwap",()=>{
   if(held==null||heldDevice!=c.Key)return;
   var other=held.Copy();other.Auto=p.Auto;other.Game=p.Game;other.Check(c);
   held=p.Copy();p=other;heldIsA=!heldIsA;chosenLog="";Alter();
  });
  On("CompareCas",()=>CompareCas());
 }
 static List<KeyValuePair<string,long>> NewMatches(ArchiveReport active,ArchiveReport candidate){
  return candidate.Confirmed.Where(x=>!active.Confirmed.ContainsKey(x.Key)).ToList();
 }
 async void CompareCas(){
  if(busy||!Core.ValidGame(p.Game))return;
  if(Core.Busy()){Tell("Chiudi NHL prima di confrontare le copie.",true);return;}
  var dialog=new OpenFileDialog{Title=UiLanguage.Tr("Scegli eboot.bin della seconda copia estratta"),Filter="NHL 27|eboot.bin",CheckFileExists=true};
  if(dialog.ShowDialog(w)!=true)return;
  var second=Path.GetDirectoryName(dialog.FileName);
  if(!Core.ValidGame(second)){Tell("Serve una seconda copia PPSA34063 versione 01.003.001.",true);return;}
  string first=p.Game;
  if(String.Equals(Path.GetFullPath(first).TrimEnd('\\'),Path.GetFullPath(second).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){
   Tell("Seleziona una cartella diversa da quella attiva.",true);return;
  }
  Lock(true);int version=++generation;
  try{
   lastArchive=null;lastFolder=compared="";
   Func<string,string,ArchiveReport> scan=(folder,tag)=>ArchiveReport.Scan(folder,(i,n)=>Post(()=>{if(generation==version)Tell(tag+"    ·    "+i+" / "+n+" CAS");}));
   var active=await Task.Run(()=>scan(first,"Copia attiva"));
   var candidate=await Task.Run(()=>scan(second,"Seconda copia"));
   var extra=NewMatches(active,candidate);
   string result="Seconda copia    ·    "+extra.Count+" risorse confermate solo qui    ·    "+extra.Sum(x=>x.Value).ToString("N0")+" byte nelle aree sospette";
   if(active.Unavailable>0||candidate.Unavailable>0)result+="    ·    Lettura incompleta";
   compared=result+"\r\n"+String.Join("\r\n",extra.Select(x=>x.Key+"    "+x.Value+" byte"))+
    "\r\n\r\nCopia attiva\r\n"+active.Detail+"\r\n\r\nSeconda copia\r\n"+candidate.Detail;
   lastFolder=first;lastArchive=active;Draw();
   Tell(result,active.Unavailable>0||candidate.Unavailable>0);
   T("GameState").Text=result+"    ·    Copia esito per i dettagli";
  }catch(Exception e){Draw();Error(e);}finally{++generation;Lock(false);}
 }
}
}
