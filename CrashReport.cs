using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Rink {
 partial class Launcher {
  string crashJson;
  Window ReportWindow(string text){
   var dialog=new Window{Title="PuckLabs  ·  "+UiLanguage.Tr("Report crash"),Icon=w.Icon,
    FontFamily=w.FontFamily,FontSize=14,Background=ColorOf("#091421"),Foreground=ColorOf("#EFF7FF"),
    Width=586,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    ShowInTaskbar=false};
   var body=new StackPanel{Margin=new Thickness(22)};
   dialog.Content=body;
   body.Children.Add(new TextBlock{Text=UiLanguage.Tr("Report crash"),FontSize=21,FontWeight=FontWeights.Bold});
   body.Children.Add(new TextBlock{Text=UiLanguage.Tr("Solo i dati visibili qui sotto. Nessun invio automatico."),
    Foreground=ColorOf("#B6CDE2"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,14)});
   body.Children.Add(new TextBox{Text=text,IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=13,
    Background=ColorOf("#0F2034"),Foreground=ColorOf("#D3E5F8"),BorderBrush=ColorOf("#365879"),
    Padding=new Thickness(12),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=280});
   var result=new TextBlock{Foreground=ColorOf("#80DAFF"),Margin=new Thickness(0,8,0,8)};
   body.Children.Add(result);
   var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   body.Children.Add(row);
   var copy=new Button{Content=UiLanguage.Tr("Copia report"),Style=(Style)w.FindResource(typeof(Button))};
   var save=new Button{Content=UiLanguage.Tr("Salva JSON"),Style=(Style)w.FindResource("accent"),Margin=new Thickness(8,0,8,0)};
   var close=new Button{IsCancel=true,Content=UiLanguage.Tr("Chiudi"),Style=(Style)w.FindResource(typeof(Button))};
   row.Children.Add(copy);row.Children.Add(save);row.Children.Add(close);
   Action failed=()=>result.Text=UiLanguage.Tr("Impossibile salvare o copiare il report.");
   copy.Click+=(o,e)=>{
    try{Clipboard.SetText(text);result.Text=UiLanguage.Tr("Report copiato.");}
    catch(System.Runtime.InteropServices.ExternalException){failed();}
   };
   save.Click+=(o,e)=>{
    try{
     var picker=new SaveFileDialog{FileName="PuckLabs-crash.json",Filter="JSON (*.json)|*.json",
      DefaultExt=".json",AddExtension=true,OverwritePrompt=true,Title=UiLanguage.Tr("Salva JSON")};
     if(picker.ShowDialog(dialog)!=true)return;
     if(!String.Equals(Path.GetExtension(picker.FileName),".json",StringComparison.OrdinalIgnoreCase)){failed();return;}
     File.WriteAllText(picker.FileName,text,new UTF8Encoding(false));
     result.Text=UiLanguage.Tr("Report salvato.");
    }catch(IOException){failed();}catch(UnauthorizedAccessException){failed();}
   };
   return dialog;
  }
  void ShowCrashReport(){
   if(String.IsNullOrEmpty(crashJson))return;
   var dialog=ReportWindow(crashJson);dialog.Owner=w;
   dialog.ShowDialog();
  }
 }
}
