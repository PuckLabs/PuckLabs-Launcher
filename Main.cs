using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace Rink {
partial class Launcher {
 Window w;
 Card c=new Card(); Setup p=new Setup();
 int profile=1,selected=0,page=0;
 bool rendering=false,busy=false,running=false,changed=false;
 int generation=0;
 GameSession activeGame;
 bool stopping;
 bool streamPreset,directRequested,checkOnLaunch;
 string chosenLog="";
 void Test1080(){
  if(busy||!c.Known)return;
  if(changed&&!Confirm("Sostituire le modifiche non salvate con il profilo di prova a 1080p?"))return;
  var safe=Setup.Preset(c,1);safe.Game=p.Game;safe.Auto=p.Auto;safe.Check(c);
  p=safe;selected=1;changed=true;chosenLog="";Go(0);Draw();
  Tell("Prova a 1080p e 60 FPS. Ripristina profilo per tornare indietro.");
 }
 int logVersion;
 const string Latest="Ultima sessione";
 static readonly string[] pages={"GraphicsPage","SystemPage","ControlsPage","SessionsPage","StreamPage","DiagPage","CustomPage","BenchmarkPage","HealthPage"};
 static readonly string[] tabs={"Graph","SystemTab","Keys","Logs","StreamTab","DiagTab","CustomTab","BenchTab","HealthTab"};
 static readonly string adrenalin=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"AMD\CNext\CNext\RadeonSoftware.exe");
 static Brush ColorOf(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 T Get<T>(string id)where T:FrameworkElement{return (T)w.FindName(id);}
 Button B(string id){return Get<Button>(id);}
 TextBlock T(string id){return Get<TextBlock>(id);}
 void On(string id,Action a){B(id).Click+=(sender,e)=>{try{a();}catch(Exception ex){Error(ex);}};}
 void Tell(string s,bool warning=false){
  T("Status").Text=s;T("Status").ToolTip=s;Get<System.Windows.Shapes.Ellipse>("Dot").Fill=ColorOf(warning?"#FFB568":"#80DAFF");
 }
 void Error(Exception err){Tell(err.GetBaseException().Message,true);}
 void Lock(bool b){
  busy=b;B("UpdateCheck").IsEnabled=!b&&!checkingUpdate;B("DiagSafe").IsEnabled=!b;Get<Grid>("HealthPage").IsEnabled=!b;B("BenchToggle").IsEnabled=!b;B("BenchReset").IsEnabled=!b;Get<Grid>("CustomPage").IsEnabled=!b;Get<Grid>("GraphicsPage").IsEnabled=!b;Get<Grid>("SystemPage").IsEnabled=!b;
  Get<StackPanel>("Profiles").IsEnabled=!b;B("LoadStream").IsEnabled=!b;B("FitStream").IsEnabled=!b;
  B("Backup").IsEnabled=!b&&B("Saves").IsEnabled&&!Core.Busy();
  RefreshPlay();
 }
 void RefreshPlay(){
  bool canStop=busy&&running&&activeGame!=null;
  var play=B("Play");
  play.IsEnabled=!busy||(canStop&&!stopping);
  play.Content=canStop?(stopping?"Chiusura…":"Stop Play"):busy?"Attendi…":"Start Play";
  play.ToolTip=canStop?"Chiudi il gioco dopo aver salvato.":busy?null:Core.ValidGame(p.Game)?"Avvia il gioco con il profilo selezionato.":"Scegli gioco";
  Get<FrameworkElement>("PlayArrow").Visibility=canStop?Visibility.Collapsed:Visibility.Visible;
  Get<FrameworkElement>("StopSquare").Visibility=canStop?Visibility.Visible:Visibility.Collapsed;
 }
 async void PlayClick(){
  if(!busy){Prepare(true);return;}
  var game=activeGame;
  int version=generation;
  if(!running||game==null||stopping)return;
  // The process may exit while the confirmation dialog is open.
  if(!Confirm("Chiudere il gioco? Attendi la fine del salvataggio prima di confermare. I progressi non salvati andranno persi."))return;
  if(version!=generation||game!=activeGame||stopping)return;
  if(!game.RequestClose()){
   Tell("Finestra del gioco non disponibile. Riprova tra poco.",true);
   return;
  }
  stopping=true;RefreshPlay();Tell("Chiusura del gioco in corso…");
  await Task.Delay(10000);
  if(version!=generation||game!=activeGame)return;
  stopping=false;RefreshPlay();
  Tell("Il gioco è ancora aperto. Controlla la finestra e riprova.",true);
 }
 void Post(Action a){w.Dispatcher.BeginInvoke(a);}
 void Paint(Button b,bool active,bool nav=false){
  b.Background=ColorOf(active?(nav?"#173B55":"#184566"):nav?"Transparent":"#112339");
  b.Foreground=ColorOf(active?"#9DE3FF":nav?"#B4CBE0":"#EBF0F7");
  b.BorderBrush=ColorOf(active?(nav?"#FF884E":"#80DAFF"):nav?"Transparent":"#2D4965");
 }
 void Go(int index){
  page=index;
  for(int i=0;i<pages.Length;i++){Get<Grid>(pages[i]).Visibility=i==index?Visibility.Visible:Visibility.Collapsed;Paint(B(tabs[i]),i==index,true);}
  if(index==1)ShowMemory();
  if(index==6&&c.Known&&!busy){rendering=true;try{DrawCustom();}finally{rendering=false;}}
  if(index==3||index==5)ReadLog();
  if(index==4)ShowStream();
  if(index==7)RefreshBench();
  if(index==8)ShowHealth();
 }
 void ShowMemory(){
  long mb=Core.FreeRamMB();
  long commit=Core.FreeCommitMB();T("FreeRam").ToolTip=commit<0?"Memoria impegnabile non disponibile":"Memoria impegnabile residua    "+GiB(commit)+"    ·    28 GB consigliati";
  T("FreeRam").Text=Core.FreeLabel(mb);T("FreeRam").Foreground=ColorOf(Core.LimitedMemory(mb)?"#FFB568":"#A5B5CA");
 }
 void ShowStream(){
  var report=RemoteInfo.Read();
  T("StreamTime").Text=report.When==""?"REGISTRO APOLLO":"ULTIMA RICHIESTA    /    "+report.When+(report.Ended?"    /    CONCLUSA":"");
  T("StreamOutput").Text=(report.When==""?"":"Apollo    ·    ")+report.Description;
  T("StreamClient").Text=report.Request;
  T("StreamClient").Foreground=ColorOf(report.RequestedUHD&&!report.Ended?"#80DAFF":"#FFB568");
  bool match=report.MatchedUHD;
  T("StreamOutput").Foreground=ColorOf(report.Size=="3840x2160"&&report.Rate=="60"&&!report.Ended?"#80DAFF":"#FFB568");
  T("StreamAdvice").Text=report.When==""?"Collega Moonlight ad Apollo e premi Aggiorna dati. Il registro deve essere leggibile nel percorso standard.":report.Ended?"La sessione è conclusa. Riconnetti Moonlight e aggiorna per verificare il nuovo formato.":report.ClientSize==""?"Manca la richiesta iniziale del client. Verifica le impostazioni del dispositivo.":match?"Il desktop e la richiesta del client corrispondono al 4K a 60 FPS. Controlla l’immagine di gioco in Diagnosi.":report.RequestedUHD?"Verifica il desktop virtuale di Apollo. Il client richiede già il 4K a 60 FPS.":"Per il 4K a 60 FPS modifica il formato in Moonlight prima della prossima connessione.";
 }
 void ChooseLog(){
  var official=Core.LogFiles(Core.Run(p));var trials=Core.LogFiles(Core.LabDir(p));
  var rows=official.Concat(trials).OrderByDescending(entry=>entry.LastWriteTimeUtc).ToArray();
  var labels=new List<string>{Latest};
  foreach(var entry in rows)labels.Add((trials.Contains(entry)?"USB":"Profilo")+"    ·    "+entry.LastWriteTime.ToString("dd/MM  HH:mm:ss")+"    ·    "+entry.Name);
  Pop(B(page==5?"DiagSelect":"PickLog"),labels.ToArray(),i=>{chosenLog=i==0?"":rows[i-1].FullName;ReadLog();},Array.FindIndex(rows,f=>f.FullName==chosenLog)+1);
 }
 SessionInfo chartInfo;
 bool allSamples;
 void Plot(SessionInfo info) {
  chartInfo=info;
  var grid=Get<UniformGrid>("SampleChart");grid.Children.Clear();
  bool play=!allSamples&&info.RecentAction.Count>0;
  var action=info.RecentAction.ToArray();
  var values=play?action.Select(x=>x.Fps).ToArray():info.Recent.ToArray();
  B("GraphMode").IsEnabled=action.Length>0&&info.Recent.Count>0;
  B("GraphMode").Content=play?"Azione   ▾":"Tutto   ▾";
  B("GraphMode").ToolTip=play?"Azione · circa 5 s per barra":action.Length>0?"Tutto · circa 1 s per barra":"In attesa di tratti di gioco completi.";
  double max=values.Length==0?60:values.Max();
  double scale=max<=63?60:max<=123?120:Math.Max(144,Math.Ceiling(max/30)*30);
  T("ChartMax").Text=scale.ToString("0");T("ChartMid").Text=(scale/2).ToString("0");
  T("NoChart").Visibility=values.Length==0?Visibility.Visible:Visibility.Collapsed;
  T("RecentTitle").Text=values.Length==0?"":play?"AZIONE   ·   FPS INTERNI":"ULTIMI "+values.Length+" CAMPIONI   ·   FPS INTERNI";
  T("LastSample").Text=values.Length==0?"":play?"Minimo nel grafico    "+values.Min().ToString("0.0")+" FPS":"Ultimo campione    "+info.LastFps.ToString("0.0")+" FPS";
  for(int j=values.Length;j<60;j++)grid.Children.Add(new Border());
  for(int i=0;i<values.Length;i++){
   double sample=values[i];
   string color=play?(sample<58||action[i].Over50>0?"#FFB568":sample<59?"#779FCA":"#67E5CB"):(sample>=55?"#67E5CB":sample>=28?"#779FCA":"#FFB568");
   var bar=new Border{Background=ColorOf(color),Height=Math.Max(2,Math.Min(55,55*sample/scale)),CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(1.3,0,1.3,0)};
   string note=sample.ToString("0.00")+" FPS";
   if(play){
    var x=action[i];
    note+="    ·    "+Math.Max(0,x.End-x.Duration).ToString("0.0")+" – "+x.End.ToString("0.0")+" s";
    if(x.Over50>=0)note+="\nMax   "+x.Peak.ToString("0.0")+" ms    ·    > 50 ms    "+x.Over50;
   }else note+="   ·   "+(i+1==values.Length?"ultimo campione":(values.Length-i-1)+" campioni prima della fine");
   bar.ToolTip=UiLanguage.Tr(note);grid.Children.Add(bar);
  }
 }
 void ReadLog(){
  int token=++logVersion;
  string dir=Core.Run(p);T("InfoFolder").Text=p.Engine+"    ·    "+dir;T("InfoFolder").ToolTip=dir;
  B("Folder").IsEnabled=Directory.Exists(dir);B("Saves").IsEnabled=Directory.Exists(Path.Combine(dir,"_SaveData"));B("Backup").IsEnabled=B("Saves").IsEnabled&&!busy&&!Core.Busy();
  var official=Core.LogFiles(dir);var trial=Core.LogFiles(Core.LabDir(p));
  var rows=official.Concat(trial).OrderByDescending(entry=>entry.LastWriteTimeUtc).ToArray();
  var f=rows.FirstOrDefault(x=>x.FullName==chosenLog);
  if(f==null){chosenLog="";f=rows.FirstOrDefault();}
  B("PickLog").IsEnabled=rows.Length>0;
  bool lab=f!=null&&trial.Contains(f);
  B("PickLog").Content=f==null?Latest+"    ▾":(lab?"USB":"Profilo")+"    ·    "+f.LastWriteTime.ToString("HH:mm")+"    ▾";
  T("LogInfo").ToolTip=null;
  if(f==null){
   ShowDiagnosis(null,"Ancora nessuna sessione");Plot(new SessionInfo());T("LogName").Text="Ancora nessuna sessione";T("LogStats").Text="—";T("LogInfo").Text="Dopo il primo avvio, apri questa scheda per verificare la risoluzione e la fluidità.";return;
  }
  T("LogName").Text=(lab?"USB    ·    ":"")+f.Name+"    ·    "+f.LastWriteTime.ToString("dd/MM  HH:mm");
  T("LogName").ToolTip=f.FullName;
  Action<SessionInfo,bool> render=(info,large)=>{
   if(token!=logVersion)return;
   ShowDiagnosis(info,(lab?"USB":"PROFILO")+"    /    "+f.LastWriteTime.ToString("dd/MM  HH:mm"));
   Plot(info);T("LogStats").Text=info.Report+(large?"  ·  parte finale":"");
   string change=info.Resizes==0?"":"\nCambio di formato. "+info.InitialRoute.Replace("Sorgente","Al primo campione, sorgente");
   T("LogInfo").Text=info.Detail+(info.Generation==""?"":"   ·   "+info.Generation)+change;
   T("LogInfo").ToolTip=info.Surface+"\n"+info.Detail+change+"\nLa media in azione considera gli intervalli a ritmo di gioco senza cambi di frequenza, con i rallentamenti. I menu e i replay possono usare 30 FPS.";
  };
  if(f.Length<1024*1024){
   try{bool large;var info=Core.ParseLog(f.FullName,out large);render(info,large);}
   catch(IOException){LogUnavailable();}
   catch(UnauthorizedAccessException){LogUnavailable();}
   return;
  }
  ShowDiagnosis(null,"Lettura in corso…");Plot(new SessionInfo());T("LogStats").Text="Lettura del registro…";T("LogInfo").Text="";
  Task.Run(()=>{try{bool large;var info=Core.ParseLog(f.FullName,out large);Post(()=>render(info,large));}
    catch(Exception e){Post(()=>{if(logVersion==token){LogUnavailable();Error(e);}});}});
 }
 void Pop(Button owner,string[] labels,Action<int> set,int current=-1){
  var m=new ContextMenu{PlacementTarget=owner,Placement=PlacementMode.Bottom,MinWidth=owner.ActualWidth,FontSize=14,Padding=new Thickness(5)};
  for(int i=0;i<labels.Length;i++){int j=i;var item=new MenuItem{Header=UiLanguage.Tr(labels[i]),IsCheckable=true,IsChecked=i==current,Padding=new Thickness(8,6,9,6)};item.Click+=(s,e)=>{try{set(j);}catch(Exception ex){Error(ex);}};m.Items.Add(item);}
  m.IsOpen=true;
 }
 void Preset(int i,bool stream=false) {
  string folder=p.Game;bool auto=p.Auto;
  p=Setup.Preset(c,i);p.Game=folder;p.Auto=auto;
  if(i==3&&!stream){
   p.TemporaryUhd=DesktopMode.Suitable(c)&&DesktopMode.OffersUhd(c);
   p.LocalUhd(c);
  }
  selected=i;changed=true;Draw();
 }
 bool CanArena(){
  return !busy&&c.Radeon&&c.Fast&&c.VRAM>=15360&&DesktopMode.OffersUhd(c)&&Core.ValidGame(Core.Trial)&&Core.ValidGame(Core.Standard);
 }
 void SelectCas(int i){
  if(busy)return;
  string next=i==0?Core.Standard:Core.Trial;
  if(!Core.ValidGame(next)){Tell("Cartella non disponibile.",true);return;}
  if(i==2){
   if(!CanArena()){Tell("Verifica lo schermo e la copia sperimentale in Sistema.",true);return;}
   Ice4K(true);Go(0);
   Tell("Prova arena   ·   CAS 06 + 35 incompleti   ·   Salvataggi separati   ·   Profilo non salvato",true);
   return;
  }
  bool resume=AutoNow;p.Game=next;chosenLog="";changed=true;BeginPlan(resume);Draw();
 }
 void Ice4K(bool trial=false,bool replay=false){
  if(busy||!Setup.OffersReplay4K(c))return;
  p=trial||replay?Setup.IceProfile(c,trial?Core.Trial:p.Game,p.Auto,replay):Setup.MatchProfile(c,p.Game,p.Auto);
  selected=-1;changed=true;chosenLog="";Draw();
  if(replay&&p.CanShowUhd60(c))Hint(5);
 }
 void PickCareer(){
  if(busy||!Setup.OffersReplay4K(c))return;
  Pop(B("Career4K"),new[]{"Qualità   ·   2560 × 1440","Carico ridotto   ·   2304 × 1296   ·   Prova"},
     i=>Career4K(i==1),p.MatchesCareer()?(p.ScalePct==Setup.CareerLightScale?1:0):-1);
 }
 void Career4K(bool lighter=false){
  if(busy||!Setup.OffersReplay4K(c))return;
  p=Setup.CareerProfile(c,p.Game,p.Auto,lighter);
  selected=-1;changed=true;chosenLog="";Draw();
 }
 void DrawIce(){
  bool available=Setup.OffersReplay4K(c);
  B("Career4K").Visibility=B("Replay4K").Visibility=B("Ice4K").Visibility=available?Visibility.Visible:Visibility.Collapsed;
  bool ready=available&&p.CanShowUhd60(c);
  Paint(B("Ice4K"),ready&&p.MatchesPlayNow());
  Paint(B("Career4K"),ready&&p.MatchesCareer());
  Paint(B("Replay4K"),ready&&p.MatchesIce(true));
 }
 void Alter(){if(rendering)return;changed=true;selected=-1;Draw();}
 string AfState(){return c.AF==2?"attivo a livello globale":c.AF==1?"spento a livello globale":c.AF==0?"non supportato":c.AF==-2?"rilevamento…":"stato non disponibile";}
 string helpAction;
 void Tip(string title,string text,string action="Controlla il sistema"){
  helpAction=action;T("HelpTitle").Text=title;T("Help").Text=text;B("HelpButton").Content=action;
 }
 void Hint(int which){
  if((which==0||which==5)&&p.Height==2160&&p.Full&&c.Hz<59){
   Tip("Frequenza dello schermo","Per visualizzare 60 FPS imposta almeno 60 Hz in Windows e ripeti il rilevamento in Sistema.");return;
  }
  if(which==6&&c.Radeon&&p.Fifo){Tip("FIFO e AFMF","Per provare AFMF, scegli 60 FPS senza FIFO e verifica l’indicatore in Adrenalin durante la partita.","Apri Adrenalin");return;}
  if(which==6&&c.Radeon){Tip("AMD Fluid Motion Frames","AFMF "+AfState()+". Usa schermo intero senza VSync. Verifica AFMF nel profilo di kyty_emulator.exe in Adrenalin.","Apri Adrenalin");return;}
  if(which==6&&c.RTX){Tip("DLSS Frame Generation","Servono DLSS, una RTX 40 o 50 e la pianificazione GPU di Windows (HAGS). Le modalità 3× e 4× richiedono una RTX 50.");return;}
  if((which==0||which==5)&&p.MatchesCareer()&&p.CanShowUhd60(c)){
   if(p.ScalePct==Setup.CareerLightScale){
    Tip("Carico ridotto in 4K","FSR al 60%. Dopo Finish Game, verifica il risultato della partita con Continue.","Vedi sessioni");return;
   }
   Tip("Be a Pro in 4K","Dopo Finish Game, verifica il risultato della partita con Continue.","Vedi sessioni");return;
  }
  if(which==5&&p.UnlockScenes){Tip("Replay e panchina","I replay a 60 FPS sono sperimentali. Il gioco può chiudersi a fine partita. Salva una copia in Sessioni prima della prova.","Vedi sessioni");return;}
  if(which==4){Tip("Nitidezza RCAS","Parti dal 10%. Se vedi aloni sulle linee della pista, riduci la nitidezza. Il filtro richiede un’uscita compatibile.");return;}
  if((which==5||which==0&&!p.TemporaryUhd&&!(p.Height==2160&&DesktopMode.Suitable(c)))&&p.Fifo){Tip("Sincronizzazione FIFO","FIFO sincronizza i fotogrammi con lo schermo. Se i comandi rispondono in ritardo, prova 60 FPS senza FIFO.","Vedi sessioni");return;}
  if(which==5){Tip("Ritmo dei fotogrammi","Per una cadenza regolare parti da 60 FPS. I menu possono restare a 30 FPS anche con un obiettivo più alto.");return;}
  if(p.TemporaryUhd&&(which==7||which==0)){Tip("Desktop 4K temporaneo",DesktopMode.DesktopWidth(c)==7680?"Il gioco occupa 3840 × 2160 al centro del desktop 7680 × 2160. Windows ripristina il formato iniziale dopo la partita. La risoluzione di Moonlight resta separata.":"Durante la partita Windows passa a 3840 × 2160 conservando gli Hz attuali. Alla chiusura il launcher ripristina lo schermo. Il client Moonlight mantiene la sua risoluzione.");return;}
  if(which==7||(!p.Full&&p.Exact)){Tip("Dimensioni della finestra","Finestra si adatta al desktop. In modalità 1:1 i bordi possono uscire dallo schermo. F11 passa a schermo intero.");return;}
  if(p.Duy){Tip("FSR 4   ·   Sperimentale","Usa il motore duy64 e le sue librerie AMD. Il driver sceglie la versione disponibile. Verifica l’attivazione nel log. Con questa build cambia anche la cartella dei salvataggi.","Vedi sessioni");return;}
  if(which==2&&p.Upscale=="XeSS"){Tip("Intel XeSS","In Obiettivo in partita puoi provare 60 FPS con o senza FIFO. Confronta la fluidità e la risposta dei comandi nella stessa arena.","Vedi sessioni");return;}
  if(which==2){Tip("Scelta dell’upscaler",c.Radeon?"FSR è integrato in NHL. XeSS usa il componente Intel. FSR 4 richiede la build AMD separata. Il rendering nativo evita di ingrandire un’immagine più piccola.":"Usa un solo upscaler alla volta. Se il risultato è sfocato prova Qualità o Nativo, se la risoluzione lo consente.");return;}
  if(p.Height==2160&&!p.TemporaryUhd&&DesktopMode.Suitable(c)){
   if(!DesktopMode.OffersUhd(c)){Tip("4K non disponibile a "+c.Hz+" Hz","L’uscita visibile è limitata a "+Fit()+". Per lo streaming avvia Moonlight in 4K a 60 FPS con il display virtuale di Apollo, poi ripeti il rilevamento.");return;}
   Tip("Il desktop limita il 4K","A schermo intero hai "+Fit()+" visibili. Prova il desktop 4K alla stessa frequenza del monitor solo durante la partita. Il client Moonlight mantiene la sua risoluzione.","Usa 4K temporaneo");return;}
  if(p.Height>c.H||p.Width>c.W){Tip("Risoluzione sullo schermo","Il desktop attuale mostra fino a "+Fit()+ " in formato 16:9. Per lo streaming 4K imposta 3840 × 2160 sia sul display virtuale di Apollo sia in Moonlight. Verifica le dimensioni in Sessioni.","Vedi sessioni");return;}
  if(p.Upscale=="Nativo"){Tip("Dettaglio sul ghiaccio","Il profilo usa "+p.InternalH+"p interni. Per ridurre i cali prova Fluidità. La prima visita a un’arena può avere pause mentre si preparano gli shader.","Vedi sessioni");return;}
  Tip("Qualità o prestazioni","Qualità mantiene i dettagli delle maglie. Se il gioco scatta, prova Bilanciata nella stessa arena dopo il primo caricamento.");
 }
 string Fit(){int fh=Math.Min(c.H,c.W*9/16);return (fh*16/9)+" × "+fh;}
 void Draw(){
  rendering=true;
  try{
   string dir=Core.Find(p,false);bool game=Core.ValidGame(p.Game);
   B("Profile").Content="Profilo "+profile+(changed?"   •":"")+"    ▾";
   for(int i=0;i<5;i++)Paint(B("P"+i),selected==i);
   T("Headline").Text=c.Name;
   T("GpuLine").Text=c.Arch+"    /    VRAM "+c.Memory(c.VRAM)+"    /    RAM "+c.Memory(c.RAM);
   T("Headline").MaxWidth=544;T("Headline").TextTrimming=TextTrimming.CharacterEllipsis;T("Headline").HorizontalAlignment=HorizontalAlignment.Left;
   T("Screen").Text=c.W+" × "+c.H+"    /    "+c.Hz+" Hz";
   DrawIce();
   T("Val1").Text=p.Size+(p.Height==2160?"   ·   4K":p.Height==1440?"   ·   QHD":"   ·   Full HD");
   T("Val2").Text=p.UpscaleLabel();
   T("Val3").Text=p.Upscale=="Nativo"?"100%   ·   Nativo":new[]{"Qualità   ·   67%","Bilanciata   ·   59%","Prestazioni   ·   50%"}[p.Quality];
   B("Opt3").IsEnabled=p.Upscale!="Nativo";
   T("Val5").Text=p.Fps+" FPS"+(p.UnlockScenes?"   ·   FIFO + Replay":p.Fifo?"   ·   FIFO":p.Fps>60?"   ·   Sperimentale":"");
   T("Val6").Text=c.Radeon?"AFMF   ·   "+AfState():c.Gen>=40?(p.Gen>0?"DLSS   ·   "+(p.Gen+1)+"×":"Disattivata"):"Non disponibile";
   B("Opt6").IsEnabled=c.Radeon||c.Gen>=40;
   T("Val7").Text=p.TemporaryUhd?"4K temporaneo":p.Full?"Intero senza bordi":p.Exact?"Finestra 1:1":"Finestra";
   Get<Slider>("Sharp").Value=p.Sharp;T("SharpVal").Text=p.Sharp==0?"Off":p.Sharp+"%";
   T("Engine").Text=p.Engine+"   /   "+p.UpscaleLabel()+"   /   "+p.Fps+" FPS";
   T("Route").Text=p.Detail;
   T("Budget").Text="Scala interna    "+Math.Round(100*p.Ratio)+"%";
   Get<Border>("VBar").Width=300*p.Ratio;
   T("BudgetNote").Text=p.TemporaryUhd?"Desktop 4K solo durante la partita":p.Full?"Area 16:9 del desktop   ·   "+Fit():p.Exact&&(p.Width>c.W||p.Height>c.H)?"Finestra più grande del desktop":"Limite del motore   ·   2560 × 1440 interni";
   string rt=Core.RuntimeMissing();bool vk=File.Exists(Path.Combine(Environment.SystemDirectory,"vulkan-1.dll"));
   T("Specifications").Text=c.Name+"   ·   "+c.Memory(c.VRAM)+"\n"+c.Cpu+"   ·   RAM "+c.Memory(c.RAM)+"\n"+T("Screen").Text+"   ·   AVX2 "+(c.AVX?"sì":"n.d.")+"\n"+(c.Radeon?"AMD AFMF "+AfState():c.RTX?"HAGS "+(c.Hags?"richiesto attivo in Windows":"da verificare"):"Profilo compatibilità");
   B("AMD").Visibility=c.Radeon?Visibility.Visible:Visibility.Collapsed;B("AMD").IsEnabled=File.Exists(adrenalin);
   T("Libraries").Text=p.Engine+"   ·   "+(dir==null?"da preparare":"file presenti")+"\n"+p.UpscaleLabel()+"   ·   Vulkan "+(vk?"presente":"assente")+"   ·   VC++ "+(rt==""?"presente":"assente")+"\n"+(p.Duy?"Librerie AMD FidelityFX per DirectX 12":"Componenti selezionati per "+c.Arch)+"\nArchivio se necessario   ·   "+Math.Round(Core.ZipBytes(p)/1000000.0)+" MB";
   Get<CheckBox>("Auto").IsChecked=p.Auto;
   T("GamePath").Text=String.IsNullOrEmpty(p.Game)?"Seleziona la tua cartella":p.Game;T("GamePath").ToolTip=p.Game;
   bool lab=game&&Core.TrialGame(p.Game);
   bool local=game&&Core.IsStandard(p.Game);
   B("SwitchCas").Visibility=Core.ValidGame(Core.Trial)&&Core.ValidGame(Core.Standard)?Visibility.Visible:Visibility.Collapsed;
   B("SwitchCas").Content=lab?"CAS 06 + 35   ▾":local?"Principale   ▾":"Copie locali   ▾";
   T("GameState").Text=lab?"Prova CAS 06 + 35    ·    Tre risorse recuperate e cinque intestazioni ricostruite. Dati incompleti e salvataggi separati.":local?"PPSA34063  ·  01.003.001  ·  Installazione locale. Verifica gli archivi nella scheda Integrità.":game?"PPSA34063  ·  01.003.001  ·  File di avvio presenti. Verifica parziale degli archivi.":"Scegli o trascina la cartella, eboot.bin o il PKG principale in chiaro.";
   UpdateCas(game);
   T("SavePath").Text="Sessioni    "+Core.Run(p);T("SavePath").ToolTip=Core.Run(p);
   T("Summary").Text=p.Engine+"   /   "+p.UpscaleLabel()+"   /   Uscita richiesta "+p.Size+"   /   "+p.Fps+" FPS"+(p.UnlockScenes?"   /   FIFO + Replay":p.Fifo?"   /   FIFO":p.Gen>0?"   /   DLSS FG "+(p.Gen+1)+"×":"")+(changed?"   •   Modifiche non salvate":"");
   T("Summary").ToolTip=T("Summary").Text;
   RefreshPlay();
   bool casWarning=lastArchive!=null&&lastFolder==p.Game&&lastArchive.Warning;
   bool warn=casWarning||!game||dir==null||!c.AVX||!vk||rt!=""||c.RAM<15360||p.Height>1080&&c.VRAM<9500||lab||p.Duy;
   Tell(!game?"Seleziona la cartella di gioco":!c.AVX?"AVX2 non rilevato":!vk||rt!=""?"Controlla i componenti in Sistema":dir==null?(p.Auto?"Download automatico al primo avvio   ·   "+p.Engine:"Prepara il motore in Sistema"):c.RAM<15360?"Memoria di sistema ridotta":p.Height>1080&&c.VRAM<9500?"Profilo impegnativo per la memoria video":p.Duy?"Profilo sperimentale   ·   Salvataggi separati":lab?"Prova CAS 06 + 35   ·   Salvataggi separati":casWarning?"Archivi da verificare   ·   Vedi Integrità":lastArchive!=null&&lastFolder==p.Game?"Controllo mirato completato":"Pronto per l’avvio   ·   Archivi da verificare",warn);
   DrawCustom();if(page==3||page==5)ReadLog();Hint(0);RefreshBench();if(page==8)ShowHealth();
  }finally{rendering=false;}
  RefreshLastGame();
 }
 void OpenAMD(){
  if(!c.Radeon||!File.Exists(adrenalin)){Go(1);Tell("Adrenalin non trovato. Controlla il driver AMD.",true);return;}
  Process.Start(new ProcessStartInfo(adrenalin){UseShellExecute=true});
 }
 void Pick(int n,string anchor=null){
  Button b=B(anchor??("Opt"+n));
  if(n==1){Pop(b,new[]{"1920 × 1080   Full HD","2560 × 1440   QHD","3840 × 2160   4K UHD"},i=>{p.SetHeight(new[]{1080,1440,2160}[i],c);Alter();},Array.IndexOf(new[]{1080,1440,2160},p.Height));}
  if(n==2){
   var list=new List<string>();if(p.Height<2160)list.Add("Nativo");list.Add("FSR 2");if(c.Fsr4)list.Add("FSR 4");list.Add("XeSS");if(c.RTX)list.Add("DLSS");
   Pop(b,list.Select(x=>x=="FSR 4"?"FSR 4   ·   duy64, sperimentale":x=="FSR 2"?"FSR   ·   Integrato":x).ToArray(),i=>{p.SetUpscale(list[i]);Alter();Hint(2);},list.IndexOf(p.Upscale));
  }
  if(n==3){
   var options=new List<string>{"Qualità   ·   67%","Bilanciata   ·   59%","Prestazioni   ·   50%"};
   if(p.AllowsGameScale()){
    options.Add("Scala del gioco");
    if(Setup.MatchReadback(c))options.Add("Scala del gioco · GPU");
   }
   Pop(b,options.ToArray(),i=>{p.SetQuality(Math.Min(i,3),i==4);Alter();},p.SeparateReadback?4:p.GameScale?3:p.ScalePct>0?-1:p.Quality);
  }
  if(n==5){
   var targets=new List<string>{"60 FPS","120 FPS   ·   Sperimentale","144 FPS   ·   Sperimentale"};
   if(p.SupportsFifo())targets.Insert(1,"60 FPS   ·   FIFO sincronizzato");
   if(p.Upscale=="FSR 2")targets.Insert(2,"60 FPS   ·   FIFO + Replay   ·   Test");
   Pop(b,targets.ToArray(),i=>{
    bool replay=i==2&&p.Upscale=="FSR 2";
    int fps=targets[i].StartsWith("120")?120:targets[i].StartsWith("144")?144:60;
    p.SetFrameTarget(fps,replay||(i==1&&p.SupportsFifo()),replay);
    Alter();Hint(5);
   },p.UnlockScenes?2:p.Fifo?1:targets.FindIndex(x=>x.StartsWith(p.Fps+" ")));
  }
  if(n==6){
   if(c.Radeon){Hint(6);Pop(b,new[]{"Verifica stato AFMF nel driver","Apri AMD Software","Imposta schermo intero"},i=>{if(i==0)CheckAmd(c);else if(i==1)OpenAMD();else {p.Full=true;p.Exact=false;Alter();Hint(6);}});}
   else if(c.Gen>=40)Pop(b,(new[]{"Disattivata","DLSS 2×","DLSS 3×","DLSS 4×"}).Take(c.Gen==50?4:2).ToArray(),i=>{p.Gen=i;if(i>0)p.SetUpscale("DLSS");Alter();Hint(6);},p.Gen);
  }
  if(n==7){
   var options=new List<string>{"Intero senza bordi","Finestra adattata","Finestra 1:1   ·   "+p.Size};
   if(p.Height==2160&&((DesktopMode.Suitable(c)&&DesktopMode.OffersUhd(c))||p.TemporaryUhd))options.Add("4K temporaneo   ·   "+(DesktopMode.DesktopWidth(c)==7680?"32:9   ·   ":"")+c.Hz+" Hz");
   Pop(b,options.ToArray(),i=>{p.TemporaryUhd=i==3;p.Full=i==0||i==3;p.Exact=i==2;Alter();Hint(7);},p.TemporaryUhd?3:p.Full?0:p.Exact?2:1);
  }
 }
 sealed class DialogOwner : System.Windows.Forms.IWin32Window {
  public IntPtr Handle {get; private set;}
  public DialogOwner(Window window){Handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;}
 }
 void SelectGamePath(string path){
  if(busy||running)return;
  string error;
  if(Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")&&String.Equals(Path.GetExtension(path),".pkg",StringComparison.OrdinalIgnoreCase)&&File.Exists(path)){BeginPackage(path);return;}
  string dir=Core.ResolveGame(path,out error);
  if(dir.Length==0){Tell(error,true);return;}
  bool resume=AutoNow;
  p.Game=dir;chosenLog="";changed=true;lastArchive=null;lastFolder="";
  BeginPlan(resume);Draw();
  if(page!=1&&page!=8)Go(8);
  Tell("Cartella selezionata   ·   Premi Salva per ricordarla");
 }
 void ChooseFolder(){
  using(var f=new System.Windows.Forms.FolderBrowserDialog()){
   f.Description=UiLanguage.Tr("Scegli la cartella estratta che contiene eboot.bin, Data, Patch e sce_sys.");
   f.ShowNewFolderButton=false;
   if(Directory.Exists(p.Game))f.SelectedPath=p.Game;
   if(f.ShowDialog(new DialogOwner(w))==System.Windows.Forms.DialogResult.OK)SelectGamePath(f.SelectedPath);
  }
 }
 void ChooseGame(){
  var f=new OpenFileDialog{Title=UiLanguage.Tr("Seleziona eboot.bin nella cartella estratta"),Filter=UiLanguage.Tr("File di avvio")+"|eboot.bin",CheckFileExists=true};
  if(Directory.Exists(p.Game))f.InitialDirectory=p.Game;
  if(f.ShowDialog(w)==true)SelectGamePath(f.FileName);
 }
 void DropSelection(IDataObject data){
  var paths=data.GetData(DataFormats.FileDrop) as string[];
  if(paths==null||paths.Length!=1){Tell("Trascina una cartella, eboot.bin o un singolo PKG.",true);return;}
  SelectGamePath(paths[0]);
 }
 void BindDrop(){
  w.AllowDrop=true;
  w.PreviewDragOver+=(sender,e)=>{
   e.Effects=!busy&&!running&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
   e.Handled=true;
  };
  w.PreviewDrop+=(sender,e)=>{
   e.Handled=true;e.Effects=DragDropEffects.None;
   if(busy||running||!e.Data.GetDataPresent(DataFormats.FileDrop))return;
   try{
    DropSelection(e.Data);
   }catch(Exception ex){Error(ex);}
  };
 }
 async void CheckAmd(Card card) {
  if(!card.Radeon||card.AF==-2)return;
  card.AF=-2;T("Val6").Text="AFMF   ·   "+AfState();int status=-1;
  try {var text=await Task.Run(()=>Card.Probe("--afmf"));if(!Int32.TryParse(text,out status))status=-1;}catch{}
  card.AF=status;
  if(card!=c||busy)return;
  T("Val6").Text="AFMF   ·   "+AfState();
  T("Specifications").Text=Regex.Replace(T("Specifications").Text,@"AMD AFMF [^\n]+","AMD AFMF "+AfState());
  if(T("HelpTitle").Text.StartsWith("AMD Fluid"))Hint(6);
 }
 async void Detect() {
  int version=++generation;Lock(true);Tell("Rilevamento di scheda video, memoria e schermo…");
  try{
   if(directRequested){
    Tell("In attesa del display di Apollo…");
    for(int attempt=0;attempt<10;attempt++){
     var r=await Task.Run(()=>RemoteInfo.Read());
     if(!r.Ended&&r.When!=""&&r.Size!=""&&r.Rate!="")break;
     await Task.Delay(750);
    }
   }
   var card=await Task.Run(()=>Card.Detect());
   if(generation!=version)return;
   bool same=card.Key==c.Key&&c.Known;c=card;
   if(!same){profile=streamPreset?3:Core.Last(c);Load();}
   if(streamPreset){streamPreset=false;p=Setup.StreamProfile(c,p,directRequested);selected=p.GameScale||p.MatchesCareer()?-1:3;changed=false;}
   Draw();ShowMemory();Lock(false);RefreshLastGame();if(!directRequested&&!Core.ValidGame(p.Game))Go(8);
   if(directRequested){
    directRequested=false;
    string reason=RemoteInfo.Read().DirectBlock(c);
    if(reason!=""){Go(4);Tell(reason,true);}
    else if(!Core.ValidGame(p.Game)){Go(1);Tell("Prima prepara il gioco e i componenti in Sistema.",true);}
    else if(Core.LimitedMemory(Core.FreeRamMB())||Core.LimitedCommit(Core.FreeCommitMB())){Go(1);Tell("Poca memoria disponibile. Controlla il sistema prima di giocare.",true);}
    else if(Core.Busy()){Go(3);Tell("NHL è già aperto.",true);}
    else {Prepare(true,true);return;}
   }
   if(c.Radeon)CheckAmd(c);
   if(checkOnLaunch){checkOnLaunch=false;StartupUpdate();}
  }catch(Exception e){Lock(false);Error(e);B("Play").IsEnabled=false;Go(1);}
 }
 void Load(){chosenLog="";p=Core.Read(c,profile);selected=File.Exists(Core.Profile(c,profile))?-1:profile==1?0:profile;changed=false;BeginPlan(!streamPreset,true);Draw();}
 void Select(int i){if(changed&&!Confirm("Ci sono modifiche non salvate. Passare all’altro profilo senza conservarle?"))return;profile=i;Load();}
 bool Confirm(string s){return MessageBox.Show(w,UiLanguage.Tr(s),"PuckLabs",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
 void Store(){
  bool automatic=AutoNow;
  if(automatic){
   var manual=Core.Read(c,profile);
   manual.Game=p.Game;manual.Auto=p.Auto;
   Core.Save(c,manual,profile);
   plan.Set(true,false);
  }else{
   if(plan!=null&&plan.State.Enabled)plan.Set(false,false);
   Core.Save(c,p,profile);
  }
  changed=false;Draw();Tell(automatic?"Automatico salvato   ·   Grafica manuale conservata":"Profilo "+profile+" salvato su questo PC");
 }
 async void Prepare(bool play,bool direct=false){
  if(busy)return;
  bool fallback=false;
  if(play&&!Core.ValidGame(p.Game)){Go(8);Pop(B("Play"),new[]{"Importa PKG…","Scegli cartella…","Scegli eboot.bin…"},i=>{if(i==0)ChoosePkg();else if(i==1)ChooseFolder();else ChooseGame();});return;}
  if(play&&Core.Busy()){Go(3);Tell("NHL è già aperto.",true);return;}
  if(play){
   long mb=Core.FreeRamMB();
   long commit=Core.FreeCommitMB();
   string warning=(Core.LimitedMemory(mb)?"RAM fisica residua    "+GiB(mb)+"\n":"")+(Core.LimitedCommit(commit)?"Memoria impegnabile residua    "+GiB(commit)+" (consigliati 28 GB)\n":"");
   if(warning!=""&&!Confirm(warning+"\nPer ridurre il rischio di blocchi, chiudi prima gli altri giochi. Vuoi avviare NHL comunque?"))return;
  }
  if(play&&!direct&&p.UnlockScenes){
   bool saves=Directory.Exists(Path.Combine(Core.Run(p),"_SaveData"));
   string question="Replay sperimentale. In Be a Pro il gioco si è chiuso dopo «Finish Game» senza salvare il risultato.";
   if(p.ReplayUhd()&&Setup.OffersReplay4K(c)){
    const string choices="Sì avvia con Replay. No prepara 4K Carriera senza avviare o salvare le impostazioni. Annulla torna al launcher.";
    var answer=MessageBox.Show(w,UiLanguage.Tr(question)+"\n\n"+UiLanguage.Tr(choices)+
     (saves?"\n"+UiLanguage.Tr("Per fare una copia prima di giocare, scegli Annulla e poi «Crea copia»."):""),
     "PuckLabs",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel);
    if(answer==MessageBoxResult.No){Career4K();Go(0);return;}
    if(answer!=MessageBoxResult.Yes){if(saves)Go(3);return;}
   }else{
    if(saves)question+="\n\nPer creare prima una copia della carriera scegli No e poi «Crea copia».";
    if(!Confirm(question+"\n\nAvviare comunque con i replay sbloccati?")){
     if(saves)Go(3);
     return;
    }
   }
  }
  if(play&&!direct&&p.NeedsDisplayWarning(c)){
   if(!Confirm("Il desktop attuale non permette di visualizzare il 4K a 60 FPS. Formato disponibile fino a "+Fit()+" @ "+c.Hz+" Hz. Avviare comunque con questo formato?"))return;
  }
  if(play&&p.TemporaryUhd&&!DesktopMode.OffersUhd(c)){
   if(direct||!Confirm("Il display non offre il 4K a "+c.Hz+" Hz. Avviare a schermo intero sul desktop attuale? Il profilo salvato resterà invariato.")){
    Go(1);Tell("4K temporaneo indisponibile. Rileva lo schermo in Sistema o scegli Intero senza bordi.",true);return;
   }
   fallback=true;
  }
  if(play&&!direct&&!fallback&&p.TemporaryUhd&&!Confirm((DesktopMode.DesktopWidth(c)==7680?"Usare il desktop 7680 × 2160 con il gioco centrato a 3840 × 2160 a ":"Passare a 3840 × 2160 a ")+c.Hz+" Hz mentre giochi? Lo schermo potrebbe oscurarsi per qualche secondo. Al termine il launcher ripristina il formato iniziale."))return;
  if(play&&!direct&&p.Exact&&!p.Full&&(p.Width>c.W||p.Height>c.H)&&!Confirm("La finestra supera il desktop e una parte sarà fuori schermo. Premi F11 per adattarla. Proseguire in modalità 1:1?"))return;
  if(play&&!direct&&p.Gen>0&&!c.Hags&&!Confirm("HAGS non risulta esplicitamente attivo. La generazione DLSS potrebbe non funzionare. Provare comunque?"))return;
  if(play&&!direct&&p.Duy&&!Confirm("FSR 4 usa duy64 290, una build sperimentale con salvataggi separati da Faceoff. Continuare con questa build?"))return;
  Lock(true);int version=++generation;
  try {
   var cfg=p.ForLaunch(fallback);var card=c;
   if(direct)cfg=Setup.StreamProfile(card,cfg,true);
   cfg.Check(card);
   Action<string> progress=s=>Post(()=>{
    if(version!=generation||stopping)return;
    Tell(s);
    if(s.StartsWith("In esecuzione")&&!running){
     running=true;chosenLog="";RefreshPlay();w.WindowState=WindowState.Minimized;
    }
   });
   if(!play){
    string location=await Task.Run(()=>Core.Prepare(cfg,progress));
    Draw();Tell("Verifica SHA-256 completata   ·   "+cfg.Engine);T("Status").ToolTip=location;
   }else{
    Tell("Verifica dei moduli e dei CAS…");
    var files=await Task.Run(()=>Preflight.Run(cfg.Game));
    if(!files.Ready){
     Go(8);T("HRepair").Text="File assenti, non leggibili o incompleti"+"   ("+files.Problems.Count+")\n"+files.Problems[0];
     T("HRepair").ToolTip=String.Join("\n",files.Problems);
     Tell("Avvio interrotto. Verifica la cartella di gioco.",true);
     if(!direct)MessageBox.Show(w,UiLanguage.Tr(files.Summary),"PuckLabs",MessageBoxButton.OK,MessageBoxImage.Warning);
     return;
    }
    if(files.ArenaCandidate){
     Go(8);Tell(files.Summary,true);
     if(direct)return;
     var choice=MessageBox.Show(w,UiLanguage.Tr("Questo CAS 35 contiene cinque intestazioni vuote. Potrebbe causare un arresto durante il caricamento dell’arena.")+"\n\n"+
       UiLanguage.Tr("Sì per preparare una copia di prova. No per giocare con i file attuali. Annulla per tornare a Integrità."),
       "PuckLabs",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel);
     if(choice==MessageBoxResult.Yes){Post(()=>RecoverFiles(false,true,true));return;}
     if(choice!=MessageBoxResult.No)return;
    }
    var run=!direct&&!fallback&&AutoNow?new BenchRun(cfg,plan.State.Level):null;
    testing=run!=null;measured=run==null?null:run.Sample;notice="";RefreshBench();
    var outcome=new SessionOutcome();
    Action<string> feed=null;
    if(run!=null)feed=line=>{
     if(run.LoggedLine(line,outcome)){
      var snap=run.Sample;
      Post(()=>{if(version==generation&&testing){measured=snap;if(page==7)RefreshBench();}});
     }
    };
    Action<GameSession> started=game=>Post(()=>{
     if(version==generation){activeGame=game;RefreshPlay();}
    });
    bool useCleanup=Get<CheckBox>("FinishFix").IsChecked==true;
    int code=await Task.Run(()=>Core.Start(card,cfg,null,progress,f=>Post(()=>{if(version==generation)T("FpsLive").Text=f+" FPS interni";}),feed,outcome,started,useCleanup));
    bool stopped=activeGame!=null&&activeGame.StopRequested;
    activeGame=null;stopping=false;RefreshPlay();
    if(code!=0||outcome.Failed){
     w.WindowState=WindowState.Normal;chosenLog=outcome.FileName;
     if(run!=null){run.Invalidate();BenchDone(run,code);}
     Draw();Go(5);
     string issue=outcome.FinishFault?"Errore di memoria all’uscita dalla partita.":outcome.LogIncomplete?"Registro incompleto. Verifica lo spazio libero.":code==0?"Errore nel registro del motore.":"Uscita 0x"+unchecked((uint)code).ToString("X8");
     Tell(issue+"   ·   Controlla Diagnosi",true);return;
    }
    if(direct){Post(()=>w.Close());return;}
    w.WindowState=WindowState.Normal;
    bool? sceneWaits=null;
    if(run!=null&&run.Sample.CanTune&&card.Radeon&&cfg.Height==2160&&cfg.Upscale=="FSR 2"&&plan.State.Level==0){
     // Read the closed file off the UI thread, never while rendering.
     sceneWaits=await Task.Run(()=>Core.SceneWaits(outcome.FileName));
    }
    BenchDone(run,code,sceneWaits);Draw();if(run!=null)Go(7);
    if(outcome.BackupWarning)Tell("Copia automatica non disponibile. Controlla i salvataggi in Sessioni.",true);
    else if(stopped)Tell("Gioco chiuso da PuckLabs.");
    else if(run!=null&&run.Sample.Rebuilding)Tell("Ricompilazione shader   ·   Profilo invariato");
    else if(run!=null&&run.Sample.SharedLoad)Tell("Carico CPU elevato   ·   Profilo invariato");
    else Tell(run==null?"Sessione terminata":run.Sample.Enough?"Benchmark completato   ·   "+run.Sample.Fps.ToString("0.00")+" FPS interni":"Benchmark incompleto   ·   Profilo invariato");
   }
  }catch(Exception ex){if(running)w.WindowState=WindowState.Normal;Error(ex);}
  finally{++generation;activeGame=null;stopping=false;running=false;testing=false;Lock(false);RefreshLastGame();if(page==7)RefreshBench();T("FpsLive").Text="";if(page==3||page==5)ReadLog();}
 }
 async void CopySaves() {
  if(busy)return;
  if(Core.Busy()){Tell("Attendi la chiusura del gioco prima della copia.",true);return;}
  var root=Path.Combine(Core.Run(p),"_SaveData");
  var dest=Path.Combine(Core.User,"Backup",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+(Core.TrialGame(p.Game)?"ProvaCAS-":"")+(p.Duy?"duy290":"Faceoff"));
  Lock(true);Tell("Copia e verifica dei salvataggi…");
  try {
   int total=await Task.Run(()=>{
    using(var gate=new Mutex(false,@"Local\FaceoffNHL27UsbStart")){
     bool hold=false;
     try{
      try{hold=gate.WaitOne(0);}catch(AbandonedMutexException){hold=true;}
      if(!hold||Core.Busy())throw new IOException("Attendi la chiusura del gioco prima della copia.");
      return SaveBackup.Manual(root,dest);
     }finally{if(hold)gate.ReleaseMutex();}
    }
   });
   Tell("Copia verificata   ·   "+total+" file   ·   "+dest);
  }catch(Exception e){Error(e);}finally{Lock(false);}
 }
 void ShowFolder(string path){if(Directory.Exists(path))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
 void OpenUrl(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
 void Bind(){
  BindUpdate();
  for(int z=0;z<tabs.Length;z++){int i=z;On(tabs[i],()=>Go(i));}
  for(int z=0;z<5;z++){int i=z;On("P"+i,()=>Preset(i));}
  foreach(var z in new[]{1,2,3,5,6,7}){int i=z;On("Opt"+i,()=>Pick(i));B("Opt"+i).MouseEnter+=(o,e)=>Hint(i);}
  BindLanguage();BindDrop();BindPackage();BindHealth();BindBench();BindCustom();Get<Slider>("Sharp").ValueChanged+=(o,e)=>Adjust(1,e.NewValue);
  Get<Slider>("Sharp").MouseEnter+=(o,e)=>Hint(4);
  On("Career4K",PickCareer);On("Ice4K",()=>Ice4K());On("Replay4K",()=>Ice4K(false,true));On("Restore",()=>Load());On("Save",()=>Store());
  On("Profile",()=>Pop(B("Profile"),new[]{ProfileLabel(1),ProfileLabel(2),ProfileLabel(3)},i=>Select(i+1),profile-1));
  On("HelpButton",()=>{var name=helpAction;if(name=="Usa 4K temporaneo"){p.TemporaryUhd=true;p.Full=true;p.Exact=false;Alter();Hint(7);}else if(name=="Apri Adrenalin")OpenAMD();else Go(name=="Vedi sessioni"?3:1);});
  On("Check",()=>Prepare(false));On("Play",PlayClick);On("Detect",()=>Detect());On("AMD",()=>OpenAMD());
  On("Drivers",()=>OpenUrl(c.Driver));On("VCRedist",()=>OpenUrl("https://learn.microsoft.com/it-it/cpp/windows/latest-supported-vc-redist"));
  On("FitStream",()=>FitDisplay());On("CheckStream",()=>ShowStream());On("StreamLog",()=>Go(3));
  On("LoadStream",()=>{p=Setup.StreamProfile(c,p,false);selected=p.GameScale||p.MatchesCareer()?-1:3;changed=true;Draw();Go(0);Tell("Profilo 4K a 60 FPS applicato al gioco. Salva per mantenerlo.");});
  On("CopyStream",()=>{Clipboard.SetText("\""+Path.Combine(Core.Here,"PuckLabs.exe")+"\" --apollo-4k");Tell("Comando copiato. In Apollo abilita il display virtuale.");});
  On("SwitchCas",()=>{
   var choices=new List<string>{"Principale   ·   Carriera abituale","Prova CAS 06 + 35   ·   Salvataggi separati"};
   if(CanArena())choices.Add("Prova arena 4K   ·   CAS 06 + 35   ·   60 FPS FIFO");
   Pop(B("SwitchCas"),choices.ToArray(),SelectCas,Core.TrialGame(p.Game)?1:0);
  });
  On("ScanCas",()=>ScanCas());
  On("CopyCas",()=>{if(lastArchive!=null&&lastFolder==p.Game){Clipboard.SetText(compared!=""?compared:lastArchive.Detail);Tell("Esito copiato con elenco degli intervalli verificati.");}});
  On("DirectStream",()=>{Clipboard.SetText("\""+Path.Combine(Core.Here,"PuckLabs.exe")+"\" --apollo-4k-play");Tell("Comando copiato. Avvio diretto solo con desktop e flusso 4K a 60 FPS.");});
  On("PickLog",()=>ChooseLog());
  On("GraphMode",()=>Pop(B("GraphMode"),new[]{"Azione · circa 5 s per barra","Tutto · circa 1 s per barra"},i=>{
   allSamples=i==1;if(chartInfo!=null)Plot(chartInfo);
  },allSamples?1:0));
  On("DiagSelect",()=>ChooseLog());On("DiagRefresh",()=>ReadLog());On("DiagLink",()=>{
   if(busy)return;
   int pageTarget=diagDestination;
   if(timingTrial!=null){
    if(!timingTrial.CanTryDeferred(p)){ReadLog();return;}
    if(changed&&!Confirm("Sostituire le modifiche non salvate con il profilo di prova a 1080p?"))return;
    var trial=Setup.FinishTrial(c,p);
    p=trial;timingTrial=null;Go(6);Alter();
    Tell("Prova attiva. Per tornare alle impostazioni salvate scegli Ripristina.");
    return;
   }
   if(offerLight||offerCareer){
    if(changed&&!Confirm("Sostituire le modifiche non salvate con il profilo Carriera?"))return;
    Career4K(offerLight);
   }
   Go(pageTarget);
  });
  On("DiagSafe",Test1080);On("CrashPreview",ShowCrashReport);On("DiagIssues",()=>OpenUrl(IssuesPage));
  On("OpenBackups",()=>{
   string path=Path.Combine(Core.User,"Backup");
   if(Directory.Exists(path))ShowFolder(path);
   else Tell("Nessuna copia disponibile.");
  });
  On("DiagCopy",()=>{Clipboard.SetText(diagnosis);Tell("Riepilogo copiato senza percorsi, account o registro grezzo.");});
  w.Activated+=(o,e)=>{if(page==3||page==5)ReadLog();else if(page==4)ShowStream();else if(page==1)ShowMemory();};
  On("Browse",ChooseGame);On("BrowseFolder",ChooseFolder);On("Refresh",()=>ReadLog());On("Backup",()=>CopySaves());
  On("Folder",()=>ShowFolder(Core.Run(p)));On("Saves",()=>ShowFolder(Path.Combine(Core.Run(p),"_SaveData")));
  Get<CheckBox>("Auto").Click+=(o,e)=>{if(!rendering){p.Auto=Get<CheckBox>("Auto").IsChecked==true;changed=true;Draw();}};
  w.Closing+=(o,e)=>{if(importing!=null){e.Cancel=true;if(pkgCancel!=null)pkgCancel.Cancel();else ClosePackage();return;}if(busy){e.Cancel=true;if(running)w.WindowState=WindowState.Minimized;else Tell("Attendi il completamento dell’operazione.",true);}
    else if(changed&&!Confirm("Chiudere senza salvare le modifiche al profilo?"))e.Cancel=true;};
 }
 public void Run(bool self,bool stream,bool direct){
  streamPreset=stream||direct;directRequested=direct;
  checkOnLaunch=!self&&!streamPreset;
  var app=new Application();
  w=(Window)XamlReader.Parse(Core.Resource("Main.xaml"));
  using(var icon=typeof(Launcher).Assembly.GetManifestResourceStream("PuckLabs.ico")){
   var frames=new System.Windows.Media.Imaging.IconBitmapDecoder(icon,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames;
   w.Icon=frames.OrderByDescending(x=>x.PixelWidth).First();
   Get<Image>("Brand").Source=w.Icon;
   if(self&&(frames.Count<8||!frames.Any(x=>x.PixelWidth==16)||!frames.Any(x=>x.PixelWidth==256)))throw new Exception("Application icon");
  }
  w.Title+=" "+ReleaseFeed.Display;
  T("VersionTag").Text=w.Title;
  w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-10);
  w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-10);
  Bind();Go(0);
  if(self){
   var lines=new List<string>();
   foreach(string gpu in new[]{"AMD Radeon RX 7900 XT|1002|20420","AMD Radeon RX 9070 XT|1002|16384","NVIDIA GeForce RTX 5080|10de|16384","Intel Arc B580|8086|12288"}){
    c=Card.Parse("SYS|i9|32508|1920|1080|240|1\nGPU|"+gpu+"|2450");p.Game=Core.DefaultGame();c.AF=2;
    if(Setup.MatchReadback(c)){c.Cpu="Intel Core i9-14900K";c.LogicalProcessors=32;}
    for(int z=0;z<5;z++){
     Preset(z);p.Check(c);
     foreach(var code in new[]{"IT","EN","DE"}){
      ChangeLanguage(code,false);
      if(w.Title!="PuckLabs "+ReleaseFeed.Display||T("VersionTag").Text!=w.Title)throw new Exception("Window version "+code);
      if(B("UpdateCheck").Content.ToString()!=UiLanguage.Tr("Controlla aggiornamenti")||Get<CheckBox>("AutoUpdate").Content.ToString()!=UiLanguage.Tr("Aggiorna automaticamente all’avvio"))throw new Exception("Update UI "+code);
      if(((StackPanel)B("UpdateCheck").Parent).Parent!=((Grid)B("Play").Parent).Parent)throw new Exception("Footer and controls "+code);
      var fix=Get<CheckBox>("FinishFix");
      if(fix.IsChecked!=true||fix.Content.ToString()!=UiLanguage.Tr("Correzione Finish Game"))throw new Exception("Finish setting "+code);
      if(z==0){
       using(var testProcess=Process.GetCurrentProcess()){
        if(!w.ShowInTaskbar||!B("Play").IsEnabled||B("Play").Content.ToString()!="Start Play")throw new Exception("Start Play "+code);
        Lock(true);
        if(B("Play").IsEnabled)throw new Exception("Double launch "+code);
        activeGame=new GameSession(testProcess);running=true;RefreshPlay();
        if(!B("Play").IsEnabled||B("Play").Content.ToString()!="Stop Play"||Get<FrameworkElement>("StopSquare").Visibility!=Visibility.Visible||Get<FrameworkElement>("PlayArrow").Visibility!=Visibility.Collapsed||B("Backup").IsEnabled)throw new Exception("Stop Play "+code);
        stopping=true;RefreshPlay();
        if(B("Play").IsEnabled||B("Play").Content.ToString()!=UiLanguage.Tr("Chiusura…"))throw new Exception("Pending close "+code);
        stopping=false;running=false;activeGame=null;Lock(false);
        if(!B("Play").IsEnabled||B("Play").Content.ToString()!="Start Play"||Get<FrameworkElement>("StopSquare").Visibility!=Visibility.Collapsed)throw new Exception("Restore Start Play "+code);
       }
      }
      if(B("Graph").Content.ToString()!=UiLanguage.Tr("Grafica")||!B("Language").Content.ToString().StartsWith(code))throw new Exception("UI "+code);
      if(z==3&&p.Fifo!=c.Radeon)throw new Exception("Local 4K sync");
      if(z==3){
       if(p.Upscale=="FSR 2"&&c.Radeon){
        p.SetFrameTarget(60,true,true);p.Check(c);Draw();
        if(!T("Val5").Text.Contains("Replay")||!B("CTarget").Content.ToString().Contains("Replay")||AutoNow)
         throw new Exception("Replay mode "+code);
        Ice4K(false,true);
        if(!p.MatchesIce(true)||B("Replay4K").Visibility!=Visibility.Visible||AutoNow)
         throw new Exception("UHD replay profile "+code);
        if(B("CLate").IsEnabled)throw new Exception("Unsafe deferred flip "+code);
        if(B("CReads").Visibility!=Visibility.Collapsed)throw new Exception("Replay must keep standard timing "+code);
        Career4K();
        // A hidden test window has no screen coordinates. Measure the
        // controls at their natural width inside the 614 px panel.
        var title=T("GraphicsTitle");
        if(!Convert.ToString(B("Career4K").ToolTip).Contains("Finish Game")||!Convert.ToString(B("Career4K").ToolTip).Contains("Continue"))throw new Exception("Career result tip "+code);
        var buttons=(StackPanel)B("Career4K").Parent;
        var panel=(Border)((Grid)title.Parent).Parent;
        var room=new Size(Double.PositiveInfinity,36);
        title.Measure(room);buttons.Measure(room);
        var inset=panel.Padding.Left+panel.Padding.Right+panel.BorderThickness.Left+panel.BorderThickness.Right;
        double width=((Grid)panel.Parent).ColumnDefinitions[0].Width.Value;
        if(title.DesiredSize.Width<=0||buttons.DesiredSize.Width<=0||title.DesiredSize.Width+buttons.DesiredSize.Width+inset+8>width)
         throw new Exception("UHD buttons overlap "+code+" "+title.DesiredSize.Width+" / "+buttons.DesiredSize.Width+" / "+width);
        if(!p.MatchesCareer()||p.MatchesIce(false)||p.MatchesIce(true)||AutoNow||B("Career4K").Visibility!=Visibility.Visible)throw new Exception("UHD Career "+code);
        if(p.CanScheduleReads(c)){
         Get<Slider>("CSharp").Value=1;
         if(B("CReads").Visibility==Visibility.Visible||p.UseEarlyReadback(c))throw new Exception("Stale career timing "+code);
         Get<Slider>("CSharp").Value=0;
         if(B("CReads").Visibility!=Visibility.Visible)throw new Exception("Missing career timing "+code);
        }
        Career4K(true);
        if(!p.MatchesCareer()||p.InternalW!=2304||p.InternalH!=1296||!T("Val3").Text.Contains("60")||AutoNow||!T("Route").Text.Contains("2304"))throw new Exception("UHD Career light "+code);
        Ice4K();
        if(!B("CLate").IsEnabled)throw new Exception("Standard late flip selection "+code);
        if((B("CReads").Visibility==Visibility.Visible)!=p.CanScheduleReads(c))throw new Exception("GPU reads visibility "+code);
        if(p.CanTuneCommands(c)){
         if(B("CCommand").Visibility!=Visibility.Visible||T("CSpeedLabel").Visibility!=Visibility.Collapsed)
          throw new Exception("CPU option overlap "+code);
         if(p.UseCommandCores(c))throw new Exception("Opt-in CPU mode "+code);
         p.Commands=CommandPolicy.SeparateCores;Draw();
         if(!p.UseCommandCores(c)||B("CCommand").Content.ToString().Contains("Standard"))throw new Exception("Separate CPU mode "+code);
         p.Commands=CommandPolicy.Standard;Draw();
         if(!B("CCommand").Content.ToString().Contains("Standard")||p.UseCommandCores(c))throw new Exception("Standard CPU mode "+code);
         p.Commands=CommandPolicy.SingleWait;Draw();
         if(B("CCommand").Content.ToString().Contains("Standard")||!p.Env(c).ContainsKey("KYTY_HOP_TRACE_MS"))throw new Exception("Single wait mode "+code);
         var singleLabel=B("CCommand").Content.ToString();
         p.Commands=CommandPolicy.ShortBatches;Draw();
         var shortLabel=B("CCommand").Content.ToString();
         if(shortLabel==singleLabel||shortLabel.Contains("Standard")||p.Env(c)["KYTY_SUBMIT_SPLIT_US"]!="1500")
          throw new Exception("Short batch mode "+code);
         p.Commands=CommandPolicy.Standard;Draw();
         if(p.Env(c).ContainsKey("KYTY_SUBMIT_SPLIT_US"))throw new Exception("Stale batch override "+code);
        }
        if(p.CanScheduleReads(c)){
         Get<Slider>("CSharp").Value=14;
         if(B("CReads").Visibility==Visibility.Visible||B("CCommand").Visibility==Visibility.Visible||T("CSpeedLabel").Visibility!=Visibility.Visible)throw new Exception("Stale match timing "+code);
         Get<Slider>("CSharp").Value=15;
         if(B("CReads").Visibility!=Visibility.Visible)throw new Exception("Missing match timing "+code);
         if(!B("CReads").Content.ToString().Contains("Auto"))throw new Exception("Automatic GPU reads "+code);
         p.EarlyReadback=false;Draw();
         if(!B("CReads").Content.ToString().Contains("Standard")||p.UseEarlyReadback(c))throw new Exception("Standard GPU reads "+code);
         p.EarlyReadback=true;Draw();
         if(!p.UseEarlyReadback(c)||B("CReads").Content.ToString().Contains("Standard"))throw new Exception("Early GPU reads "+code);
         p.EarlyReadback=null;Draw();
        }
        if(B("CCopies").Visibility!=Visibility.Visible||!B("CCopies").Content.ToString().Contains("Auto"))throw new Exception("Copy mode "+code);
        p.ParallelCopies=true;Draw();
        if(!B("CCopies").Content.ToString().Contains("2"))throw new Exception("Manual copies "+code);
        p.ParallelCopies=null;Draw();
        if(p.SeparateReadback!=(c.Arch=="RDNA 3")||p.SeparateReadback!=T("Val3").Text.Contains("GPU"))throw new Exception("Match queue "+code);
        if(T("Val2").Text!="FSR"||!p.MatchesPlayNow()||p.Env(c).ContainsKey("KYTY_NHL_RES_SCALE")||AutoNow||T("Route").Text.Contains("2560")||T("Val3").Text.Contains("%")||Get<Slider>("CScale").IsEnabled)
         throw new Exception("Match profile "+code);
        p.SetQuality(0);Draw();
        if(p.GameScale||!Get<Slider>("CScale").IsEnabled||!T("Route").Text.Contains("2560"))throw new Exception("Restore quality "+code);
        var sample=new SessionInfo();
        sample.Line("Launcher profile=Faceoff 2160p FSR 2 60 FPS FIFO=True FG=0");
        sample.Line("NHL27PRESENT window=3840x2160 source=3840x2160 image=3840x2160+0+0 mode=keep-aspect-fills");
        sample.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1 at 2 s (flips at rate 1)");
        for(int k=1;k<=19;k++)sample.Line("NHL27WHYSUM t="+(k*5)+" win=5.00 frames=300 slow=0 rate=0 mixed=0 dt=5000");
        for(int k=1;k<=3;k++)sample.Line("NHL27HITCHWHY t="+(k*3+100)+" dt=185ms rate=1 chg=210 q_wait=49");
        sample.Line("Launcher exit=0x00000000");
        ShowDiagnosis(sample,"QA");
        if(!offerLight||!diagnosis.Contains("185 ms")||diagDestination!=0)throw new Exception("Scene advice "+code);
        sample.Line("Launcher career_scale=60");
        ShowDiagnosis(sample,"QA");
        if(offerLight)throw new Exception("Repeated scene advice "+code);
       }
       var chart=new SessionInfo();
       chart.Line("NHL27FLIPRATE: handle=1 rate=0 -> 1");
       chart.Line("NHL27WHYSUM t=15.00 win=5.00 frames=282 slow=0 rate=0 mixed=0 dt=5000");
       chart.Line("NHL27FPS t=30 frame=900 fps=30.0");
       DrawLastGame(chart);
       if(Get<UniformGrid>("LastGameChart").Children.Count!=24||!T("LastGameFps").Text.Contains("56"))throw new Exception("Last game chart "+code);
       DrawLastGame(null);
       if(Get<UniformGrid>("LastGameChart").Children.Count!=0||T("LastGamePeak").Text!="—")throw new Exception("Last game reset "+code);
       allSamples=false;Plot(chart);
       if(!B("GraphMode").IsEnabled||!T("LastSample").Text.Contains("56")||Get<UniformGrid>("SampleChart").Children.Count!=60)throw new Exception("Action plot "+code);
       allSamples=true;Plot(chart);
       if(!T("LastSample").Text.Contains("30"))throw new Exception("Full plot "+code);
       allSamples=false;
       chart.Line("NHL27HITCHWHY t=16.10 dt=120.0ms rate=1 chg=350");
       chart.Line("NHL27WHYSUM t=20.00 win=5.00 frames=188 slow=0 rate=1 mixed=0 dt=5000");
       ShowDiagnosis(chart,"QA");
       if(!T("DSceneMin").Text.Contains("30")||!T("DSceneMin").ToolTip.ToString().Contains("37")||!T("DChange").Text.EndsWith("1")||!diagnosis.Contains("120 ms"))
        throw new Exception("Scene report "+code);
       chart.Line("NHL27COPY: helpers=2 alone n=9 MiB=128.0 ms=16.0 shared n=11 MiB=128.0 ms=8.0");
       ShowDiagnosis(chart,"QA");
       var copyTip=Convert.ToString(T("DCache").ToolTip);
       if(!copyTip.Contains("100 ms")||!diagnosis.Contains("100 ms"))throw new Exception("Pipeline summary "+code);
       if(!copyTip.Contains("ms/GiB")||!copyTip.Contains("128")||!copyTip.Contains("64"))throw new Exception("Image copy timings "+code);
       chart.Line("NHL27HITCHWHY t=28 dt=4900ms rate=1 d_pipe=4447");
       chart.Line("NHL27PIPESTORE prebuilt=1492 used=1007 rebuilt=0 first_use=223 stored=223");
       ShowDiagnosis(chart,"QA");
       if(!T("DHitch").Text.Contains("4900")||!Convert.ToString(T("DCache").ToolTip).Contains("4447")||!Convert.ToString(T("DCache").ToolTip).Contains("ms/GiB")||!diagnosis.Contains("4447 ms")||!diagnosis.Contains("223"))throw new Exception("Stall summary "+code);
       chart.Line("Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027");
       chart.Line("Launcher career=unchanged");
       chart.Line("Launcher exit=0x00000141");
       ShowDiagnosis(chart,"QA");
       if(B("CrashPreview").Visibility!=Visibility.Visible||crashJson==null||!crashJson.Contains("render-exit-27"))throw new Exception("Crash preview "+code);
       if(gpu.StartsWith("AMD Radeon RX 7900")){
        var view=ReportWindow(crashJson);
        var panel=(StackPanel)view.Content;
        if(((TextBox)panel.Children[2]).Text!=crashJson||!((TextBox)panel.Children[2]).IsReadOnly)throw new Exception("Report preview "+code);
        view.Close();
        if(WithPhase(crashJson,0)!=crashJson||!WithPhase(crashJson,1).Contains("play-now-finish")||
           !WithPhase(crashJson,2).Contains("play-now-quit")||!WithPhase(crashJson,3).Contains("career")||
           !WithPhase(crashJson,4).Contains("other"))throw new Exception("Report phase "+code);
        string link=null;
        var manual=CreateReportWindow(crashJson,url=>link=url);
        var preview=(StackPanel)manual.Content;
        if(link!=null||B("DiagIssues").Visibility!=Visibility.Collapsed)throw new Exception("Unrequested browser "+code);
        var issues=(Button)preview.Children[preview.Children.Count-1];
        issues.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(link!="https://github.com/PuckLabs/PuckLabs-Launcher/issues"||issues.Content.ToString()!=UiLanguage.Tr("Apri GitHub Issues"))
         throw new Exception("Manual issue link "+code);
        manual.Close();
       }
       if(offerCareer||!T("DAdvice").Text.Contains("Continue"))throw new Exception("Standard replay finish "+code);
       if(T("DTitle").ToolTip==null||diagDestination!=3||!T("DHeadline").Text.Contains("0xC0000005")||!diagnosis.Contains("Finish Game True"))throw new Exception("Finish fault "+code);
       chart.Line("Launcher save_backup=created");
       ShowDiagnosis(chart,"QA");
       if(offerCareer||diagDestination!=3||!T("DTitle").ToolTip.ToString().Contains(UiLanguage.Tr(chart.BackupNote)))throw new Exception("Show verified copy "+code);
       if(gpu.StartsWith("AMD Radeon RX 7900")){
        var state=p;bool wasChanged=changed;int wasSelected=selected;
        p=Setup.IceProfile(c,p.Game,p.Auto,false);
        var uhdExit=new SessionInfo();
        uhdExit.Line(SessionInfo.ProfileLine(p));uhdExit.Line(SessionInfo.PresentationLine(p));
        uhdExit.Line("Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027");
        ShowDiagnosis(uhdExit,"QA");
        if(timingTrial==null||!T("DAdvice").Text.Contains("1080p"))throw new Exception("UHD finish option "+code);
        changed=false;
        B("DiagLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(p.Height!=1080||p.Full||p.Fifo||!p.DeferLateFlip||p.Upscale!="Nativo"||!changed)throw new Exception("Finish fallback "+code);
        changed=false;
        p=Setup.Preset(c,1);
        var recovered=new SessionInfo();
        recovered.Line(SessionInfo.ProfileLine(p));recovered.Line(SessionInfo.PresentationLine(p));
        recovered.Line("Unhandled host exception: type=1 code=3221225477 pc=0x00000009300f4484 access=1 address=0x0000000000000027");
        ShowDiagnosis(recovered,"QA");
        if(timingTrial==null||diagDestination!=6||p.DeferLateFlip)throw new Exception("Finish timing suggestion "+code);
        B("DiagLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!p.DeferLateFlip||page!=6||!changed||p.Env(c)["KYTY_LATE_FLIP_NOW"]!="0")throw new Exception("Finish timing trial "+code);
        ShowDiagnosis(recovered,"QA");
        if(timingTrial!=null)throw new Exception("Repeated timing suggestion "+code);
        p=state;changed=wasChanged;selected=wasSelected;Draw();
       }
       ShowDiagnosis(null,"QA");
       if(timingTrial!=null||diagDestination!=3||offerCareer||offerLight||T("DTitle").ToolTip!=null)throw new Exception("Stale destination "+code);
       if(B("DiagIssues").Visibility!=Visibility.Visible||B("CrashPreview").Visibility!=Visibility.Collapsed||crashJson!=null)throw new Exception("Stale crash preview "+code);
       if(T("DCache").ToolTip!=null||diagnosis.Contains("4447 ms"))throw new Exception("Stale stall "+code);
       if(T("DSceneMin").Text!=""||T("DChange").Text!="")throw new Exception("Stale scene values "+code);
      }
      for(int i=0;i<tabs.Length;i++){Go(i);w.Measure(new Size(1260,772));w.Arrange(new Rect(0,0,1260,772));w.UpdateLayout();}
     }
     if(z==3){
      Preset(3,true);if(p.TemporaryUhd||p.Fifo)throw new Exception("Keep stream preset separate");
      Preset(3);
     }
     lines.Add(c.Arch+" "+z+" "+p.Detail+" "+p.UpscaleLabel()+" IT/EN/DE");
    }
   }
   File.WriteAllLines(Path.Combine(Environment.CurrentDirectory,"ui-test.txt"),lines);app.Shutdown();return;
  }
  w.Loaded+=(o,e)=>Detect();app.Run(w);
 }
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&args[0]=="--apply-release")return Updater.Install(args);
  if(args.Length==1&&(args[0]=="--updated"||args[0]=="--update-failed"))Updater.Finish();
  bool self=args.Length==1&&args[0]=="--controllo-ui";
  try{new Launcher().Run(self,args.Length==1&&args[0]=="--apollo-4k",args.Length==1&&args[0]=="--apollo-4k-play");return 0;}catch(Exception ex){
   if(self)File.WriteAllText(Path.Combine(Environment.CurrentDirectory,"ui-error.txt"),ex.ToString());
   else MessageBox.Show(UiLanguage.Tr(ex.GetBaseException().Message),"PuckLabs",MessageBoxButton.OK,MessageBoxImage.Error);
   return 1;
  }
 }
}
}
