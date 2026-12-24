using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Rink {
 partial class Launcher {
  bool startupUpdateHandled,checkingUpdate;
  int updatePreferenceVersion;
  static string UpdatePreference{get{return Path.Combine(Core.User,"aggiornamenti.txt");}}

  // Only an absent preference enables the default. An unreadable or damaged
  // preference must not silently turn automatic installation back on.
  internal static bool ReadAutoUpdate(){
   try{
    string path=UpdatePreference;
    if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
    using(var file=File.OpenRead(path))return file.Length==1&&file.ReadByte()=='1';
   }catch(FileNotFoundException){return true;}
    catch(DirectoryNotFoundException){return true;}
    catch(IOException){return false;}
    catch(UnauthorizedAccessException){return false;}
  }
  internal static void SaveAutoUpdate(bool enabled){
   Directory.CreateDirectory(Core.User);
   if((File.GetAttributes(Core.User)&FileAttributes.ReparsePoint)!=0)throw new IOException();
   string path=UpdatePreference,temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   bool created=false;
   try{
    using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created=true;file.WriteByte((byte)(enabled?'1':'0'));file.Flush(true);
    }
    if(File.Exists(path)){
     if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
     File.Replace(temp,path,null);
    }else File.Move(temp,path);
    created=false;
   }finally{if(created)File.Delete(temp);}
  }

  void BindUpdate(){
   var box=Get<CheckBox>("AutoUpdate");
   box.IsChecked=ReadAutoUpdate();
   box.Click+=(sender,e)=>{
    ++updatePreferenceVersion;
    try{
     bool enabled=box.IsChecked==true;
     SaveAutoUpdate(enabled);
     Tell(enabled?"Aggiornamenti automatici attivi.":"Aggiornamenti automatici disattivati.");
    }catch(Exception){
     box.IsChecked=ReadAutoUpdate();
     Tell("Impossibile salvare la preferenza di aggiornamento.",true);
    }
   };
   On("UpdateCheck",()=>CheckUpdates(false));
  }
  void StartupUpdate(){
   if(startupUpdateHandled)return;
   startupUpdateHandled=true;
   string[] args=Environment.GetCommandLineArgs();
   if(args.Length==2&&args[1]=="--updated"){
    Tell("PuckLabs aggiornato."+"    ·    "+ReleaseFeed.Display);return;
   }
   if(args.Length==2&&args[1]=="--update-failed"){
    Tell("Aggiornamento non riuscito. Riprova dal pulsante in basso a sinistra.",true);return;
   }
   if(args.Length==1&&Get<CheckBox>("AutoUpdate").IsChecked==true)CheckUpdates(true);
  }

  bool UpdateWindowOpen(){
   return w.IsLoaded&&!w.Dispatcher.HasShutdownStarted&&!w.Dispatcher.HasShutdownFinished;
  }
  bool CanUpdate(bool automatic){
   if(!UpdateWindowOpen()||busy||running||rendering||importing!=null||
      streamPreset||directRequested||!w.IsEnabled||ComponentDispatcher.IsThreadModal)return false;
   if(changed){
    if(!automatic)Tell("Salva il profilo prima di aggiornare PuckLabs.",true);
    return false;
   }
   if(Core.Busy()){
    if(!automatic)Tell("Chiudi il gioco prima di aggiornare PuckLabs.",true);
    return false;
   }
   return !automatic||(Get<CheckBox>("AutoUpdate").IsChecked==true&&ReadAutoUpdate());
  }

  // Keep the launcher usable during GitHub discovery. Recheck the UI state
  // before downloading so a stale response cannot interrupt another action.
  async void CheckUpdates(bool automatic){
   if(checkingUpdate)return;
   int ticket=generation,preference=updatePreferenceVersion;
   bool installing=false;
   checkingUpdate=true;
   try{
    if(!CanUpdate(automatic))return;
    B("UpdateCheck").IsEnabled=false;
    if(!automatic)Tell("Ricerca di aggiornamenti su GitHub…");
    var release=await Task.Run(()=>ReleaseFeed.Latest());
    if(ticket!=generation||(automatic&&preference!=updatePreferenceVersion)||!CanUpdate(automatic))return;
    if(release==null){
     if(!automatic)Tell("PuckLabs è già aggiornato."+"    ·    "+ReleaseFeed.Display);
     return;
    }
    installing=true;
    Lock(true);
    Get<Grid>("Body").IsEnabled=false;
    Get<StackPanel>("Menu").IsEnabled=false;
    Tell("Download e verifica. PuckLabs si riavvierà automaticamente."+"    ·    "+release.Version);
    await Task.Run(()=>Updater.Launch(release));
   }catch(Exception){
    if(UpdateWindowOpen()&&ticket==generation){
     if(installing)Tell("Aggiornamento non avviato. Riprova dal pulsante in basso a sinistra.",true);
     else if(!automatic&&!busy&&!running)Tell("Controllo non riuscito. Riprova più tardi.",true);
    }
    return;
   }finally{
    checkingUpdate=false;
    if(UpdateWindowOpen()){
     if(installing){
      Get<Grid>("Body").IsEnabled=true;
      Get<StackPanel>("Menu").IsEnabled=true;
      Lock(false);
     }
     B("UpdateCheck").IsEnabled=!busy;
    }
   }
   // The updater waits for this process to exit. Release the closing guard first.
   if(UpdateWindowOpen())w.Close();
  }
 }
}
