using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;
using System.Globalization;
using System.Windows.Threading;
namespace Rink {
partial class Launcher {
 BenchPlan plan;
 BenchResult measured;
 bool testing;
 string identity="",notice="";
 bool AutoNow {get{return plan!=null&&plan.Matches(p);}}
 string ProfileLabel(int slot){
  var basis=Core.Read(c,slot);
  var file=Core.Profile(c,slot);
  var auto=new BenchPlan(c,basis,slot,!File.Exists(file)&&!File.Exists(file+".bak"));
  return "Profilo "+slot+"   ·   "+(auto.State.Enabled?"Auto   "+BenchPlan.Label(auto.State.Level,auto.State.Native1080,auto.State.TrimUhd):basis.Height+"p   "+basis.UpscaleLabel());
 }
 void BeginPlan(bool apply,bool loadingSlot=false){
  if(!c.Known)return;
  string key=BenchPlan.Identity(c,p,profile);
  if(plan==null||key!=identity||apply){
   bool fresh=!File.Exists(Core.Profile(c,profile))&&!File.Exists(Core.Profile(c,profile)+".bak");
   // An explicit change of game folder carries Auto to an unseen folder.
   // Loading an existing manual slot still honours its saved settings.
   plan=new BenchPlan(c,p,profile,fresh||(apply&&!loadingSlot));
   identity=key;measured=null;testing=false;notice="";
   if(apply&&plan.State.Enabled){
    p=plan.Target(p);selected=-1;
   }
  }
 }
 void ToggleBench(bool reset){
  if(busy||plan==null)return;
  bool enable=reset||!AutoNow;
  if(enable&&changed&&!AutoNow&&!Confirm("Scartare le modifiche non salvate e passare al profilo automatico?"))return;
  if(enable&&p.Duy&&!Confirm("Il benchmark usa Faceoff 0.70.2 con salvataggi separati da duy64. Passare a Faceoff?"))return;
  if(enable&&p.Duy){
   var keep=p;p=Setup.Preset(c,1);p.Game=keep.Game;p.Auto=keep.Auto;BeginPlan(false);
  }
  plan.Set(enable,reset);
  measured=null;notice="";
  if(enable){p=plan.Target(p);selected=-1;}
  else {
   var manual=Core.Read(c,profile);
   manual.Game=p.Game;manual.Auto=p.Auto;
   p=manual;selected=-1;
  }
  var saved=Core.Read(c,profile);
  changed=saved.Game!=p.Game||saved.Auto!=p.Auto;
  Draw();
  Tell(enable?"Il benchmark partirà con la prossima partita.":"Modalità manuale attiva");
 }
 void BindBench(){
  On("BenchToggle",()=>ToggleBench(false));
  On("BenchReset",()=>ToggleBench(true));
  On("BenchDetail",()=>Go(0));
 }
 string Explain(BenchState state){
  switch(state.Decision){
   case "no-cuts":return "Fluidità nei cambi di scena da confermare. La scala resta al 64%.";
   case "cuts":return "Il gioco scatta quando passa a 30 FPS. Al prossimo avvio la scala in 4K scende al 64%.";
   case "hold-cuts":return "Il passaggio a 30 FPS scatta ancora. La scala resta al 64% in 4K.";
   case "down":return "Gli FPS sono calati più volte. La prossima partita userà un profilo più leggero.";
   case "up":return "Due sessioni stabili. La qualità salirà di un livello al prossimo avvio.";
   case "floor":return "Anche al minimo gli FPS calano. Controlla Diagnosi e chiudi le altre app pesanti.";
   case "wait":return "Cali occasionali. Il profilo resta invariato.";
   case "keep":return state.Good==1?"Primo test stabile. Per aumentare la qualità serve una seconda prova stabile di almeno 90 secondi.":"Qualità invariata. Un singolo scatto non basta per abbassarla.";
   default:return "Gioca almeno un minuto dopo il riscaldamento. Su Radeon in 4K il test valuta anche i passaggi a 30 FPS.";
  }
 }
 void RefreshBench(){
  if(!c.Known)return;
  BeginPlan(false);
  bool active=AutoNow;
  T("GraphicsMode").Text=active?"AUTOMATICO    ·    OBIETTIVO 60 FPS":"PROFILO MANUALE";
  var s=plan.State;
  var r=measured??s.Last;
  bool data=r!=null&&r.Windows>0;
  bool paired=data&&r.Paired>0;
  B("BenchToggle").Content=active?"Passa a manuale":s.Enabled?"Riprendi automatico":"Attiva automatico";
  B("BenchToggle").IsEnabled=!busy;B("BenchReset").IsEnabled=!busy;
  T("BenchState").Text=testing?"TEST IN CORSO":active?"PROFILO AL PROSSIMO AVVIO":"BENCHMARK IN PAUSA";
  T("BenchPlan").Text=active?BenchPlan.Label(s.Level,s.Native1080,s.TrimUhd)+(s.Native1080?"":"    /    "+p.UpscaleLabel())+(p.Fifo?"    /    FIFO":"")+"    /    60 FPS":"Impostazioni personalizzate";
  T("BenchMean").Text=data?r.Fps.ToString("0.00")+" FPS":"—";
  T("BenchDuration").Text=data?r.Seconds.ToString("0.0")+" s    ·    "+r.Frames.ToString("N0")+" fotogrammi":"Minimo 60 s di azione";
  T("BenchDips").Text=data?r.Slow+" / "+r.Windows:"—";
  T("BenchWorst").Text=data?"Peggior campione    "+r.Worst.ToString("0.0")+" FPS":"Circa 5 secondi per campione";
  T("BenchHitch").ToolTip=paired&&r.WithLongFrame>0?"Campioni con intervalli oltre 34 ms    "+r.WithLongFrame+" / "+r.Paired:null;
  T("BenchHitch").Text=paired?r.Over50.ToString():"—";
  T("BenchPeak").Text=paired?"Picco    "+r.Peak.ToString("0.0")+" ms    ·    "+r.Paired+" campioni":"In attesa dei tempi dei fotogrammi";
  T("BenchScope").Text=data?BenchPlan.Label(r.Level,r.Native1080,r.TrimUhd)+"    /    "+(testing?"Misura in corso":r.Enough?"Ultima misura":"Misura parziale"):"Andamento sul ghiaccio";
  T("BenchTime").Text=measured==null&&s.Last!=null?s.Stamp:testing?"Sessione attuale":"";
  T("BenchNote").Text=!active?"Attiva il profilo automatico per regolare la qualità in base agli FPS. I profili salvati restano disponibili.":notice!=""?notice:testing?
   (r==null||!r.Format?"La misura inizia sul ghiaccio alla risoluzione scelta. Menu e replay non contano per la media.":r.Failed?"Test non valido. Profilo invariato.":r.Rebuilding?RebuildNotice:r.SharedLoad?SharedLoadNotice:r.Warm<3?"Riscaldamento    "+r.Warm+" / 3 campioni esclusi dalla media.":!r.Enough?"Continua a giocare fino a completare un minuto sul ghiaccio.":"Dati sufficienti. Il test termina quando chiudi il gioco. Le modifiche valgono dal prossimo avvio."):Explain(s);
  Get<Border>("BenchProgress").Width=data?705*Math.Min(1,r.Seconds/60):0;
  var graph=Get<Canvas>("BenchGraph");graph.Children.Clear();
  T("BenchEmpty").Visibility=data?Visibility.Collapsed:Visibility.Visible;
  T("BenchEmpty").Text=testing?"In attesa dell’azione sul ghiaccio":"Nessuna misura disponibile";
  if(!data)return;
  double dx=890.0/Math.Max(12,r.Recent.Length);
  for(int j=0;j<r.Recent.Length;j++){
   var v=r.Recent[j];var height=Math.Max(3,Math.Min(81,(v-30)*2.7));
   var rect=new Rectangle{Width=dx-4,Height=height,Fill=ColorOf(v>=58?"#67E4C6":"#FFB568"),RadiusX=2,RadiusY=2,Opacity=.9,ToolTip="Campione "+(r.Windows-r.Recent.Length+j+1)+"    ·    "+v.ToString("0.00")+" FPS"};
   Canvas.SetLeft(rect,2+dx*j);Canvas.SetBottom(rect,0);graph.Children.Add(rect);
  }
 }
 const string RebuildNotice="Il motore sta ricompilando gli shader. Il profilo resta invariato fino alla prossima misurazione.";
 const string SharedLoadNotice="CPU impegnata anche da altre attività. Profilo invariato. Il benchmark riproverà alla prossima partita.";
 void BenchDone(BenchRun run,int code,bool? sceneWaits=null){
  if(run==null)return;
  testing=false;
  var r=run.Sample;r.SceneWaits=sceneWaits;measured=r;
  if(code!=0||r.Failed){notice="Test interrotto o dati incompleti. Profilo invariato.";return;}
  if(r.Rebuilding){notice=RebuildNotice;return;}
  if(r.SharedLoad){notice=SharedLoadNotice;return;}
  if(!r.Enough){
   notice=!r.Format?"Nessun dato alla risoluzione scelta. Controlla lo schermo in Diagnosi.":"Troppo poco tempo sul ghiaccio. Il test si ripete alla prossima partita con lo stesso profilo.";return;
  }
  if(plan.Finish(r,code)){
   p=plan.Target(p);selected=-1;
   measured=null;notice="";
  }
 }
}
}