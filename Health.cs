using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Rink {
partial class Launcher {
 bool recoverySelected;
 string recoveryFolder="",recoveryGame="",recoveryResult="";
 static string RecoveryHome {get{return Path.Combine(Core.User,"Recuperi");}}
 static string Bytes(long n){return n>=1000000?(n/1000000d).ToString("N2")+" MB":n.ToString("N0")+" B";}
 static TextBlock RowLabel(string text,double left, string color){
  return new TextBlock{Text=UiLanguage.Tr(text),Foreground=ColorOf(color),FontSize=13,Margin=new Thickness(left,0,0,0),VerticalAlignment=VerticalAlignment.Center};
 }
 void ShowHealth(){
  bool game=Core.ValidGame(p.Game);
  var report=game&&lastFolder==p.Game?lastArchive:null;
  bool known=report!=null;
  bool valid=known&&report.Complete;
  B("Recover").IsEnabled=game;
  B("OpenRecovery").IsEnabled=Directory.Exists(RecoveryHome)||Directory.Exists(recoveryFolder);
  B("ScanCas").IsEnabled=B("CompareCas").IsEnabled=game;
  B("CopyCas").IsEnabled=known;
  T("HFiles").Text=known?(report.Files-report.Unavailable)+" / "+report.Files:"—";
  T("HFilesNote").Text=known?report.Scanned+" / "+report.Total+" intervalli esaminati":"32 archivi in 4 pacchetti";
  T("HKnown").Text=known?report.Matches+" / "+report.Checked:"—";
  T("HKnownNote").Text=known?Bytes(report.Recovered)+" nelle aree esaminate":"837 impronte disponibili";
  T("HPending").Text=valid?Bytes(report.Pending):"—";
  T("HPendingNote").Text=valid?report.Mismatches+" risorse con impronta diversa":known?"Controllo incompleto":"Da misurare sulla copia attiva";
  T("HFoot").Text=known?"Controllo mirato dei CAS    ·    La barra più lunga indica il residuo maggiore. Gli zeri da soli non dimostrano un danno.":"PPSA34063    /    01.003.001    ·    Nessun dato di gioco viene inviato online.";
  T("HEmpty").Text=game?"Verifica i file di questa installazione":"Scegli una copia del gioco";
  T("HHelp").Text=game?"Premi Verifica CAS per esaminare le 62 zone note in sola lettura.":"Trascina il PKG principale in chiaro, la cartella estratta oppure eboot.bin.";
  B("PkgHealth").Visibility=game?Visibility.Visible:Visibility.Collapsed;
  Get<StackPanel>("PickActions").Visibility=game?Visibility.Collapsed:Visibility.Visible;
  Get<StackPanel>("EmptyHealth").Visibility=known?Visibility.Collapsed:Visibility.Visible;
  T("HRepair").ToolTip=null;
  T("HRepair").Text=recoveryGame==p.Game&&recoveryResult.Length>0?recoveryResult+"\n"+(recoverySelected?"Copia corretta selezionata. Premi Salva per usarla ai prossimi avvii.":"Apri i risultati per il rapporto. La copia attiva è rimasta invariata."):
    "Usa i dati locali o una seconda installazione. Salvo solo i CAS modificati con risorse verificate. Gli originali rimangono intatti.";
  var panel=Get<StackPanel>("HealthRows");panel.Children.Clear();
  if(!known)return;
  long max=Math.Max(1L,report.Details.Max(v=>v.Pending));
  foreach(var item in report.Details.OrderBy(v=>v.Available).ThenByDescending(v=>v.Pending)){
   var parts=item.Path.Split('/');
   string name="Pacchetto "+parts[parts.Length-2].Split('_').Last()+"    /    CAS "+Path.GetFileNameWithoutExtension(item.Path).Split('_').Last();
   var row=new Grid{Height=30,ToolTip=item.Path+"\n"+UiLanguage.Tr(item.Available?item.Pending.ToString("N0")+" byte da verificare    ·    "+item.Zeros.ToString("N0")+" a zero":"Lettura incompleta")};
   row.Children.Add(RowLabel(name,0,"#E1E9F3"));
   row.Children.Add(new Border{Height=7,Width=422,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(3),Margin=new Thickness(192,0,0,0),Background=ColorOf("#263B49")});
   if(item.Available&&item.Pending>0)row.Children.Add(new Border{Height=7,Width=Math.Max(3,422d*item.Pending/max),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(192,0,0,0),CornerRadius=new CornerRadius(3),Background=ColorOf("#FFB568")});
   row.Children.Add(RowLabel(item.Available?Bytes(item.Pending):"Illeggibile",648,item.Available?"#E2E9F1":"#FFA283"));
   row.Children.Add(RowLabel(item.Checked>0?item.Matches+" / "+item.Checked:"Senza impronta",788,item.Matches>0?"#67F2D2":"#A1B0C6"));
   panel.Children.Add(row);
  }
 }
 void BindHealth(){
  On("PickHealth",ChooseGame);On("PickFolder",ChooseFolder);
  On("OpenHealth",()=>Go(8));
  On("OpenRecovery",()=>ShowFolder(Directory.Exists(recoveryFolder)?recoveryFolder:RecoveryHome));
  On("Recover",()=>Pop(B("Recover"),new[]{"Crea e seleziona copia corretta • NTFS","Salva i soli archivi corretti","Usa anche una seconda copia…"},i=>RecoverFiles(i==2,i==0)));
 }
 async void RecoverFiles(bool second,bool compose,bool arena=false){
  if(busy||!Core.ValidGame(p.Game))return;
  if(Core.Busy()){Tell("Chiudi NHL prima di iniziare il recupero.",true);return;}
  string game=p.Game,donor=null;
  if(second){
   var dialog=new OpenFileDialog{Title=UiLanguage.Tr("Scegli eboot.bin di un’altra copia"),Filter="NHL 27|eboot.bin",CheckFileExists=true};
   if(dialog.ShowDialog(w)!=true)return;
   donor=Path.GetDirectoryName(dialog.FileName);
   if(!Core.ValidGame(donor)){Tell("Serve un’altra installazione nella versione 01.003.001.",true);return;}
  }
  string home=RecoveryHome;
  if(compose){
   var root=Directory.GetParent(game);
   if(root==null){Tell("Percorso di gioco non valido.",true);return;}
   if((root.Name=="Arena 1.6"||root.Name=="Arena 1.5")&&root.Parent!=null)root=root.Parent;
   home=root.FullName;
  }
  string text=compose?"Creo e seleziono una copia separata sullo stesso disco NTFS in "+home+".\nI CAS invariati saranno condivisi. Non modificarli a mano. I salvataggi del launcher restano gli stessi.":"Salvo copie separate dei soli CAS corretti in "+home+". L’installazione attiva resta invariata.";
  if(compose&&!arena){
   Lock(true);try{arena=await Task.Run(()=>Arena35.Recognized(game));}finally{Lock(false);}
  }
  if(arena)text+="\n\n"+"Prova CAS 35 nella nuova copia. Ricostruisco cinque intestazioni. Il contenuto mancante resta irrecuperato.";
  if(arena){
   try{
    if(new DriveInfo(Path.GetPathRoot(home)).AvailableFreeSpace<8L*1024*1024*1024){
     Tell("Spazio insufficiente per la copia di prova."+"   ·   8 GiB",true);return;
    }
   }catch(Exception e){Error(e);return;}
  }
  if(!Confirm(text+"\n\nServono diversi GB liberi. Il recupero può essere parziale. Continuare?"))return;
  Lock(true);int version=++generation;
  try{
   Directory.CreateDirectory(home);
   string output=Path.Combine(home,"PuckLabs-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
   var answer=await Task.Run(()=>Recovery.Build(game,donor,output,s=>Post(()=>{if(generation==version)Tell(s);})));
   recoverySelected=false;recoveryFolder=output;recoveryGame=game;recoveryResult=answer;
   if(compose){
    string playable=await Task.Run(()=>Playable.Compose(game,output,s=>Post(()=>{if(generation==version)Tell(s);}),arena));
    if(Directory.Exists(playable)&&Core.ValidGame(playable)){
     var report=await Task.Run(()=>ArchiveReport.Scan(playable,null));
     bool resume=AutoNow;p.Game=playable;chosenLog="";changed=true;BeginPlan(resume);
     lastFolder=playable;lastArchive=report;compared="";recoveryGame=playable;
     recoverySelected=true;recoveryResult=answer+(arena?"   ·   "+"CAS 35 sperimentale":"");
     Draw();
     Tell("Copia separata verificata   ·   "+report.Summary,report.Warning);return;
    }
    answer=playable;
   }
   ShowHealth();Tell(answer);
  }catch(Exception e){ShowHealth();Tell(e.Message,true);}
  finally{++generation;Lock(false);}
 }
}
}
