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
  return s.Height+"p · "+s.Upscale+" · "+Pct(s.Ratio)+" · "+s.Fps+(s.UnlockScenes?" FIFO + Replay":s.Fifo?" FIFO":" FPS")+" · RCAS "+s.Sharp+"%";
 }
 void CompareView(){
  bool ok=held!=null&&heldDevice==c.Key;
  if(!ok){held=null;heldIsA=true;}
  B("CSwap").IsEnabled=ok;B("CClear").IsEnabled=ok;
  B("CHold").Content=ok?"Aggiorna A":"Memorizza A";
  T("CActive").Text=(ok?(heldIsA?"B    ":"A    "):"Ora    ")+Side(p);
  T("CCompare").Text=ok?(heldIsA?"A    ":"B    ")+Side(held):"Nessuna configurazione di confronto";
  string help="Memorizza A, cambia i valori e scambia A e B. Solo la configurazione attiva viene salvata con Salva.";
  if(ok){
   double changes=(p.InternalW*(double)p.InternalH)/(held.InternalW*(double)held.InternalH)-1;
   var d=new List<string>();
   if(p.PrebuildSeconds!=held.PrebuildSeconds)d.Add("pipeline");
   if(p.DeferLateFlip!=held.DeferLateFlip)d.Add("ritardi");
   if(p.TemporaryUhd!=held.TemporaryUhd||p.Full!=held.Full||p.Exact!=held.Exact)d.Add("schermo");
   if(p.Gen!=held.Gen)d.Add("generazione");
   help="Pixel interni rispetto a "+(heldIsA?"A":"B")+"    "+(changes*100).ToString("+0.#;-0.#;0")+"%";
   help+=d.Count>0?"\nAltre differenze    "+String.Join(", ",d)+".":"\nIl confronto resta in memoria fino alla chiusura.";
  }
  T("CChanges").Text=help;
  if(ok)T("CCompare").ToolTip=held.Detail+"    ·    "+held.PrebuildSeconds+" s    ·    "+(held.DeferLateFlip?"Recupero differito":"Recupero standard");
  else T("CCompare").ToolTip=null;
 }
 void SliderLabels(){
  string ratio=Pct(p.Ratio);
  T("CScaleVal").Text=ratio+(p.ScalePct>0?"   ·   Custom":p.Upscale=="Nativo"?"   ·   Nativo":p.Quality==0?"   ·   Qualità":p.Quality==1?"   ·   Bilanciata":"   ·   Prestazioni");
  T("CSharpVal").Text=p.Sharp==0?"Off":p.Sharp+"%";
  T("CRoute").Text=p.Detail;
  Get<Border>("CBar").Width=345*p.Ratio*p.Ratio;
  T("CPixels").Text=Pct(p.Ratio*p.Ratio);
  T("CEngine").Text=p.Engine+"    /    "+p.Upscale+"    /    "+p.Fps+" FPS"+(p.UnlockScenes?" FIFO + Replay":p.Fifo?" FIFO":"");
  T("CFrame").Text="Tempo obiettivo per fotogramma    "+(1000.0/p.Fps).ToString("0.00")+" ms";
  T("CNote").Text=p.TemporaryUhd?"Desktop 4K solo in partita. Il client Moonlight mantiene la risoluzione richiesta.":(p.Width>c.W||p.Height>c.H)?"Schermo attuale limitato a "+Fit()+". Controlla la modalità Schermo.":"Valori teorici. Verifica gli FPS misurati in Diagnosi.";
  T("Route").Text=p.Detail;T("Budget").Text="Scala interna    "+ratio;
  Get<Border>("VBar").Width=300*p.Ratio;
  T("Val3").Text=p.Upscale=="Nativo"?"100%   ·   Nativo":p.ScalePct>0?"Custom   ·   "+ratio:new[]{"Qualità","Bilanciata","Prestazioni"}[p.Quality]+"   ·   "+ratio;
  T("SharpVal").Text=T("CSharpVal").Text;
  B("Profile").Content="Profilo "+profile+(changed?"   •":"")+"    ▾";
  CompareView();
 }
 void Adjust(int kind,double value){
  if(sliders||rendering||busy)return;
  sliders=true;
  try{
   if(kind==0){
    if(p.Upscale=="Nativo"||p.Duy)return;
    p.ScalePct=Math.Min(p.MaxPct,Math.Max(50,(int)Math.Round(value)));
   }else{
    p.Sharp=Math.Min(100,Math.Max(0,(int)Math.Round(value)));
    Get<Slider>("Sharp").Value=p.Sharp;Get<Slider>("CSharp").Value=p.Sharp;
   }
   changed=true;selected=-1;
   for(int i=0;i<5;i++)Paint(B("P"+i),false);
   if(!T("Summary").Text.Contains(UiLanguage.Tr("Modifiche non salvate")))T("Summary").Text+="   •   Modifiche non salvate";
   DrawIce();SliderLabels();
   if(page==0)Hint(4);RefreshBench();
  }finally{sliders=false;}
 }
 void DrawCustom(){
  bool native=p.Upscale=="Nativo";
  var s=Get<Slider>("CScale");s.Maximum=p.MaxPct;s.Value=Math.Round(p.Ratio*100);
  s.IsEnabled=!native&&!p.Duy;
  T("CScaleHelp").Text=native?"Per regolare la scala scegli un upscaler, per esempio FSR 2.":p.Duy?"Per FSR 4 scegli uno dei tre livelli in Grafica.":p.Height==2160?"50–66,7% dell’uscita 4K. Il motore arriva a 2560 × 1440 interni.":"50–100% dell’uscita. Una scala più alta aumenta i pixel da calcolare.";
  Get<Slider>("CSharp").Value=p.Sharp;
  B("CResolution").Content=p.Size+"    ▾";
  B("CUpscale").Content=p.Upscale+"    ▾";
  B("CScreen").Content=T("Val7").Text+"    ▾";
  B("CTarget").Content=T("Val5").Text+"    ▾";
  B("CPre").IsEnabled=!p.Duy;B("CLate").IsEnabled=!p.Duy&&!p.ReplayUhd();
  B("CPre").Content=p.Duy?"Default duy64":"Fino a "+p.PrebuildSeconds+" secondi    ▾";
  B("CLate").Content=p.Duy?"Default duy64":p.DeferLateFlip?"Attendi il ciclo    ▾":"Appena pronti    ▾";
  T("CTip").Text=p.ReplayUhd()?"In 4K Replay uso il recupero standard. Attendere il ciclo può rallentare molto il gioco.":p.Duy?"La build sperimentale usa la preparazione standard.":p.DeferLateFlip?"Il recupero differito è sperimentale. Controlla le pause nella stessa arena.":p.PrebuildSeconds<60?"Una preparazione più breve può spostare alcune pause in partita.":"La preparazione finisce appena la cache è pronta. Il limite è di 60 secondi.";
  SliderLabels();
 }
 void BindCustom(){
  On("CResolution",()=>Pick(1,"CResolution"));On("CUpscale",()=>Pick(2,"CUpscale"));
  On("CTarget",()=>Pick(5,"CTarget"));On("CScreen",()=>Pick(7,"CScreen"));
  Get<Slider>("CScale").ValueChanged+=(o,e)=>Adjust(0,e.NewValue);
  Get<Slider>("CSharp").ValueChanged+=(o,e)=>Adjust(1,e.NewValue);
  On("CDefault",()=>{p.ScalePct=0;p.Quality=0;p.Sharp=0;p.UnlockScenes=false;p.DeferLateFlip=false;p.PrebuildSeconds=60;Alter();});
  On("CPre",()=>Pop(B("CPre"),new[]{"15 secondi","30 secondi","60 secondi   ·   Standard"},i=>{p.PrebuildSeconds=new[]{15,30,60}[i];Alter();},Array.IndexOf(new[]{15,30,60},p.PrebuildSeconds)));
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
