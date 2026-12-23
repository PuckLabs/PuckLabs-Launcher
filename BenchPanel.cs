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
  return "Profilo "+slot+"   ·   "+(auto.State.Enabled?"Auto   "+BenchPlan.Label(auto.State.Level,auto.State.Native1080,auto.State.TrimUhd):basis.Height+"p   "+basis.Upscale);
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
  if(enable&&changed&&!AutoNow&&!Confirm("Applicare il profilo automatico al posto delle modifiche grafiche non salvate?"))return;
  if(enable&&p.Duy&&!Confirm("Il benchmark usa Faceoff 0.60.1 con salvataggi separati da duy64. Passare a Faceoff?"))return;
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
  Tell(enable?"Benchmark attivo dal prossimo avvio   ·   Gioca una partita":"Modalità manuale   ·   Nessuna modifica automatica");
 }
 void BindBench(){
  On("BenchToggle",()=>ToggleBench(false));
  On("BenchReset",()=>ToggleBench(true));
  On("BenchDetail",()=>Go(0));
 }
 string Explain(BenchState state){
  switch(state.Decision){
   case "no-cuts":return "Pochi cambi di scena misurati. Resto al 64% in attesa di un confronto.";
   case "cuts":return "Scatti ripetuti nel passaggio a 30 FPS. Provo il 64% in 4K al prossimo avvio.";
   case "hold-cuts":return "Restano scatti nel passaggio a 30 FPS. Mantengo il 64% in 4K.";
   case "down":return "Cali ripetuti. Ho ridotto il carico per il prossimo avvio. Il nuovo profilo verrà misurato in partita.";
   case "up":return "Due sessioni stabili. Al prossimo avvio provo un livello di qualità superiore.";
   case "floor":return "Il profilo minimo fatica a raggiungere 60 FPS. Controlla la scheda Diagnosi e chiudi le altre applicazioni pesanti.";
   case "wait":return "Cali sporadici. Mantengo il profilo per un’altra misurazione.";
   case "keep":return state.Good==1?"Primo test stabile. Con altri 90 secondi stabili nella prossima partita potrò aumentare la qualità.":"Mantengo il profilo. Gli scatti isolati non fanno scendere la qualità.";
   default:return "Misuro almeno 60 s sul ghiaccio dopo il riscaldamento. In 4K su Radeon controllo a parte gli scatti nel passaggio a 30 FPS.";
  }
 }
 void RefreshBench(){
  if(!c.Known)return;
  BeginPlan(false);
  bool active=AutoNow;
  T("GraphicsMode").Text=active?"PROFILO GRAFICO    /    BENCHMARK AUTO 60 FPS":"PROFILO GRAFICO    /    MANUALE";
  var s=plan.State;
  var r=measured??s.Last;
  bool data=r!=null&&r.Windows>0;
  bool paired=data&&r.Paired>0;
  B("BenchToggle").Content=active?"Passa a manuale":s.Enabled?"Riprendi automatico":"Attiva automatico";
  B("BenchToggle").IsEnabled=!busy;B("BenchReset").IsEnabled=!busy;
  T("BenchState").Text=testing?"IN PARTITA    /    MISURAZIONE":active?"AUTOMATICO    /    PROSSIMO AVVIO":"MANUALE    /    BENCHMARK SOSPESO";
  T("BenchPlan").Text=active?BenchPlan.Label(s.Level,s.Native1080,s.TrimUhd)+(s.Native1080?"":"    /    "+p.Upscale)+(p.Fifo?"    /    FIFO":"")+"    /    60 FPS":"Impostazioni personalizzate";
  T("BenchMean").Text=data?r.Fps.ToString("0.00")+" FPS":"—";
  T("BenchDuration").Text=data?r.Seconds.ToString("0.0")+" s    ·    "+r.Frames.ToString("N0")+" fotogrammi":"Minimo 60 s di azione";
  T("BenchDips").Text=data?r.Slow+" / "+r.Windows:"—";
  T("BenchWorst").Text=data?"Peggior campione    "+r.Worst.ToString("0.0")+" FPS":"Finestre da circa 5 secondi";
  T("BenchHitch").ToolTip=paired&&r.WithLongFrame>0?"Campioni con intervalli oltre 34 ms    "+r.WithLongFrame+" / "+r.Paired:null;
  T("BenchHitch").Text=paired?r.Over50.ToString():"—";
  T("BenchPeak").Text=paired?"Picco    "+r.Peak.ToString("0.0")+" ms    ·    "+r.Paired+" campioni":"Dati dei tempi in attesa";
  T("BenchScope").Text=data?BenchPlan.Label(r.Level,r.Native1080,r.TrimUhd)+"    /    "+(testing?"Misura in corso":r.Enough?"Ultima misura":"Misura parziale"):"Andamento sul ghiaccio";
  T("BenchTime").Text=measured==null&&s.Last!=null?s.Stamp:testing?"Sessione attuale":"";
  T("BenchNote").Text=!active?"Le tue scelte restano attive. Attiva l’automatico per misurare il gioco e regolare la qualità. I profili manuali vengono conservati.":notice!=""?notice:testing?
   (r==null||!r.Format?"Aspetto una fase di gioco alla risoluzione richiesta. Menu, replay e cambi di scena sono esclusi.":r.Failed?"Sessione non valida. Il profilo rimane invariato.":r.Warm<3?"Riscaldamento    "+r.Warm+" / 3 campioni. Questi dati non incidono sul risultato.":!r.Enough?"Raccolta dati in corso. Gioca almeno un minuto effettivo dopo il riscaldamento.":"Campione sufficiente. Continuo fino alla chiusura del gioco e applico il risultato all’avvio successivo."):Explain(s);
  Get<Border>("BenchProgress").Width=data?705*Math.Min(1,r.Seconds/60):0;
  var graph=Get<Canvas>("BenchGraph");graph.Children.Clear();
  T("BenchEmpty").Visibility=data?Visibility.Collapsed:Visibility.Visible;
  T("BenchEmpty").Text=testing?"Aspetto i campioni di gioco":"In attesa della prima misurazione";
  if(!data)return;
  double dx=890.0/Math.Max(12,r.Recent.Length);
  for(int j=0;j<r.Recent.Length;j++){
   var v=r.Recent[j];var height=Math.Max(3,Math.Min(81,(v-30)*2.7));
   var rect=new Rectangle{Width=dx-4,Height=height,Fill=ColorOf(v>=58?"#67E4C6":"#FFB568"),RadiusX=2,RadiusY=2,Opacity=.9,ToolTip="Campione "+(r.Windows-r.Recent.Length+j+1)+"    ·    "+v.ToString("0.00")+" FPS"};
   Canvas.SetLeft(rect,2+dx*j);Canvas.SetBottom(rect,0);graph.Children.Add(rect);
  }
 }
 void BenchDone(BenchRun run,int code,bool? sceneWaits=null){
  if(run==null)return;
  testing=false;
  var r=run.Sample;r.SceneWaits=sceneWaits;measured=r;
  if(code!=0||r.Failed){notice="Sessione interrotta o dati non affidabili. Il profilo resta invariato.";return;}
  if(!r.Enough){
   notice=!r.Format?"Nessun tratto di gioco nel formato richiesto. Verifica risoluzione e schermo in Diagnosi.":"Campione troppo breve. Alla prossima partita misuro di nuovo, senza modificare il profilo.";return;
  }
  if(plan.Finish(r,code)){
   p=plan.Target(p);selected=-1;
   measured=null;notice="";
  }
 }
}
}