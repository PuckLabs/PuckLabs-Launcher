using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Rink {
 partial class Launcher {
  PkgImport importing;
  CancellationTokenSource pkgCancel;
  string pkgParent="";
  bool pkgReady,pkgFailed;

  void ChoosePkg(){
   if(busy||running)return;
   var f=new OpenFileDialog{Title=UiLanguage.Tr("Scegli il pacchetto principale in chiaro"),Filter=UiLanguage.Tr("Pacchetto di gioco")+" (*.pkg)|*.pkg",CheckFileExists=true,Multiselect=false};
   if(f.ShowDialog(w)==true)BeginPackage(f.FileName);
  }
  void BindPackage(){
   On("PkgReport",()=>{if(importing!=null&&importing.Recovery22!=null)ShowFolder(Path.GetDirectoryName(importing.Recovery22.ReportPath));});
   On("PkgHealth",ChoosePkg);On("PkgFirst",ChoosePkg);On("PkgSystem",ChoosePkg);
   On("PkgDestination",()=>{
    if(pkgCancel!=null)return;
    if(pkgFailed&&importing.Recovery22!=null){
     using(var donor=new System.Windows.Forms.FolderBrowserDialog()){
      donor.Description=UiLanguage.Tr("Scegli un’altra cartella con eboot.bin per cercare le risorse mancanti.");donor.ShowNewFolderButton=false;
      if(donor.ShowDialog(new DialogOwner(w))!=System.Windows.Forms.DialogResult.OK)return;
      string error;var root=Core.ResolveGame(donor.SelectedPath,out error);
      if(root==""){T("PkgMessage").Text=error;return;}
      string path=importing.Package;ClosePackage();BeginPackage(path,root);return;
     }
    }
    if(!pkgReady)return;
    using(var f=new System.Windows.Forms.FolderBrowserDialog()){
     f.Description=UiLanguage.Tr("Scegli dove creare la nuova installazione. Verrà creata una sottocartella dedicata.");
     f.ShowNewFolderButton=true;
     if(Directory.Exists(pkgParent))f.SelectedPath=pkgParent;
     if(f.ShowDialog(new DialogOwner(w))==System.Windows.Forms.DialogResult.OK){pkgParent=f.SelectedPath;PackageSpace();}
    }
   });
   On("PkgImport",()=>{
    if(pkgFailed&&pkgCancel==null){ClosePackage();ChooseFolder();return;}
    if(pkgReady&&pkgCancel==null)ExtractPackage();
   });
   On("PkgStop",()=>{
    if(pkgCancel==null){ClosePackage();return;}
    B("PkgStop").IsEnabled=false;pkgCancel.Cancel();
    T("PkgMessage").Text="Annullamento e pulizia dei file temporanei…";
   });
  }
  void PackageDetails(){
   bool ready=importing!=null&&importing.Count>0;
   T("PkgRequired").Text=ready?PkgImport.Size(importing.Required):"Da calcolare";
   T("PkgCount").Text=ready?importing.Count+" file nell’indice · margine 2 GiB":"Indice da verificare";
   T("PkgFree").Text=PkgImport.Size(PkgImport.Free(pkgParent));
   T("PkgDrive").Text="Disponibili su "+Path.GetPathRoot(pkgParent);
   var destination=Path.Combine(pkgParent,PkgImport.InstallName);
   T("PkgPath").Text=destination;T("PkgPath").ToolTip=destination;
  }
  void PackageSpace(){
   PackageDetails();
   string issue=importing.Problem(pkgParent);
   if(importing.Recovery22!=null)B("PkgReport").Visibility=Visibility.Visible;
   bool ok=issue=="";
   B("PkgImport").IsEnabled=ok;B("PkgDestination").IsEnabled=true;
   T("PkgPhase").Text=ok?"Pronto per l’estrazione":"Controlla la destinazione";
   string message=ok?"Dopo l’estrazione verifico gli archivi, salvo il percorso e preparo il motore. Il gioco si avvia solo con Start Play.":issue+" Scegli una cartella diversa.";
   T("PkgMessage").Text=(importing.Recovery22==null?"":importing.Recovery22.Summary+"\n")+message;
   T("PkgMessage").Foreground=ColorOf(ok?"#C9D6E4":"#FFB568");
  }
  void PackageBusy(string text){
   B("PkgReport").Visibility=Visibility.Collapsed;B("PkgDestination").Content="Cambia cartella";
   pkgReady=false;pkgFailed=false;B("PkgImport").Content="Estrai e configura";B("PkgImport").IsEnabled=false;B("PkgDestination").IsEnabled=false;
   T("PkgPhase").Text=text;T("PkgMessage").Foreground=ColorOf("#C9D6E4");
   T("PkgMessage").Text="Preparazione…";
   B("PkgStop").Content="Annulla";B("PkgStop").IsEnabled=true;
   Get<ProgressBar>("PkgProgress").IsIndeterminate=true;
  }
  void PackageIdle(){
   if(pkgCancel!=null){pkgCancel.Dispose();pkgCancel=null;}
   B("PkgStop").Content="Chiudi";B("PkgStop").IsEnabled=true;
   Get<ProgressBar>("PkgProgress").IsIndeterminate=false;
  }
  void PackageFailure(Exception error){
   PackageIdle();PackageDetails();pkgReady=false;
   pkgFailed=!(error is OperationCanceledException);
   if(pkgFailed){B("PkgImport").Content="Usa cartella estratta";B("PkgImport").IsEnabled=true;}
   if(pkgFailed&&importing.Recovery22!=null){
    B("PkgReport").Visibility=Visibility.Visible;
    B("PkgDestination").IsEnabled=true;B("PkgDestination").Content="Confronta altra copia";
    recoveryFolder=Path.GetDirectoryName(importing.Recovery22.ReportPath);
   }
   string phase=error is OperationCanceledException?"Importazione annullata":"Importazione interrotta";
   T("PkgPhase").Text=phase;
   string why=error is OperationCanceledException?"Il profilo e il pacchetto sono rimasti invariati.":error.Message;
   T("PkgMessage").Text=why;T("PkgMessage").ToolTip=why;T("PkgMessage").Foreground=ColorOf("#FFB568");
   Tell(phase+"    ·    Installazione attiva invariata",true);
  }
  void ClosePackage(){
   if(pkgCancel!=null)return;
   Get<Grid>("PkgLayer").Visibility=Visibility.Collapsed;
   Get<StackPanel>("Menu").IsEnabled=true;
   pkgReady=false;importing=null;Lock(false);Draw();
  }
  Action<string> PackageProgress(CancellationTokenSource handle){
   return msg=>Post(()=>{
    if(handle!=pkgCancel||handle.IsCancellationRequested)return;
    T("PkgMessage").Text=msg;
    if(msg.StartsWith("Verifica dei file di avvio"))PackageDetails();
   });
  }
  async void BeginPackage(string path,string donor=null){
   if(busy||running)return;
   if(Core.Busy()){Tell("Chiudi il motore prima di importare un pacchetto.",true);return;}
   if(changed&&!Confirm("Al termine dell’importazione salverò anche le modifiche al profilo attivo. Continuare?"))return;
   PkgImport job;
   try{job=new PkgImport(path,Path.Combine(Core.User,"Strumenti"),p.Auto,p.Game,donor,Core.Read(c,1).Game,Core.Read(c,2).Game,Core.Read(c,3).Game);}catch(Exception ex){Error(ex);return;}
   pkgParent=Path.GetDirectoryName(job.Package);
   importing=job;
   Lock(true);++generation;Get<StackPanel>("Menu").IsEnabled=false;
   Get<Grid>("PkgLayer").Visibility=Visibility.Visible;
   T("PkgName").Text=Path.GetFileName(job.Package);T("PkgName").ToolTip=job.Package;
   T("PkgMessage").ToolTip=null;
   PackageBusy("Controllo del pacchetto");PackageDetails();B("PkgStop").Focus();
   var handle=pkgCancel=new CancellationTokenSource();
   try{
    var status=PackageProgress(handle);
    string scratch=Path.GetTempPath();
    if(PkgImport.Free(scratch)<2147483648L&&PkgImport.Free(pkgParent)>=2147483648L)scratch=pkgParent;
    await Task.Run(()=>job.Inspect(scratch,status,handle.Token));
    handle.Token.ThrowIfCancellationRequested();
    PackageIdle();pkgReady=true;PackageSpace();
   }catch(Exception e){PackageFailure(e);}
  }
  async void ExtractPackage(){
   if(Core.Busy()){T("PkgMessage").Text="Chiudi il motore prima dell’estrazione.";return;}
   if(importing.Problem(pkgParent)!=""){PackageSpace();return;}
   PackageBusy("Estrazione e verifica");
   var job=importing;var handle=pkgCancel=new CancellationTokenSource();
   string target;
   try{
    var status=PackageProgress(handle);
    target=await Task.Run(()=>job.Install(pkgParent,status,handle.Token));
   }catch(Exception e){PackageFailure(e);return;}
   PackageIdle();ClosePackage();
   try{
    SelectGamePath(target);
    if(p.Game!=target)throw new IOException("Estrazione completata. Seleziona la nuova cartella in Sistema.");
    lastFolder=target;lastArchive=job.Report;
    Store();Go(8);Prepare(false);
   }catch(Exception e){Tell("Copia estratta. "+e.Message,true);}
  }
 }
}
