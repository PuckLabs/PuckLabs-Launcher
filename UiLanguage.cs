using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Rink {
 // Keep internal values, command arguments, configuration and catalogue IDs invariant.
 public static class UiLanguage {
  static readonly Dictionary<string,string[]> words=new Dictionary<string,string[]>(StringComparer.Ordinal);
  static readonly Regex spaces=new Regex(@"\s+");
  static readonly Regex phrases;
  static readonly string[] codes={"IT","EN","DE"};
  public static string Current{get;private set;}
  public static int Count{get{return words.Count;}}
  static string Clean(string s){return spaces.Replace(s.Trim()," ");}
  static UiLanguage(){
   Current="IT";
   foreach(var row in Core.Resource("languages.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
    var a=row.Split('\t');
    if(a.Length!=3||a.Any(String.IsNullOrWhiteSpace))throw new InvalidDataException("languages.tsv");
    words.Add(Clean(a[0]),a);
   }
   var parts=words.Keys.Where(k=>k.Length>=2&&k.Any(Char.IsLetter))
      .OrderByDescending(k=>k.Length).Select(k=>Regex.Escape(k).Replace(@"\ ",@"[ \t]+"));
   // An explanation after a number, e.g. "1080. Per il 4K ...", may start with a period.
   phrases=new Regex(@"(?:(?<![\p{L}\p{N}_])|(?=\. ))(?:"+String.Join("|",parts)+@")(?![\p{L}\p{N}_])",RegexOptions.CultureInvariant);
  }
  public static string Tr(string it){return Translate(it,Current);}
  public static string Translate(string it,string code){
   int column=Array.IndexOf(codes,code);
   if(column<=0||String.IsNullOrWhiteSpace(it))return it;
   string[] row;
   if(words.TryGetValue(Clean(it),out row))return row[column];
   // Keep literal file names, URLs, paths and device IDs out of phrase matching.
   if(it.Length>4096||!it.Any(Char.IsLetter))return it;
   return String.Join("\n",it.Split('\n').Select(line=>{
    var s=line.TrimStart();
    if(Regex.IsMatch(s,@"^(?:[A-Za-z]:[\\/]|\\\\|https?://|[^\\/:*?""<>|]+\.(?:pkg|cas|bin|log|prx|zip)$)",RegexOptions.IgnoreCase))return line;
    int pos=line.IndexOf(@":\",StringComparison.Ordinal);
    if(pos<1)pos=line.Length;else pos--;
    string fragment=phrases.Replace(line.Substring(0,pos),m=>words[Clean(m.Value)][column]);
    if(column==1)fragment=Regex.Replace(fragment,@"\b[0-9]{1,3}(?:\.[0-9]{3})+(?= (?:bytes?|GB|MB|GiB)\b)",m=>m.Value.Replace('.',','));
    return fragment+line.Substring(pos);
   }));
  }
  static string Preference{get{return Path.Combine(Core.User,"lingua.txt");}}
  internal static void Load(){
   Current="IT";
   try{
    var file=new FileInfo(Preference);
    if(!file.Exists||file.Length>16||(file.Attributes&FileAttributes.ReparsePoint)!=0)return;
    string code=File.ReadAllText(file.FullName).Trim();
    if(codes.Contains(code))Current=code;
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  internal static void Select(string code,bool save){
   if(!codes.Contains(code))throw new ArgumentException("Language");
   if(save){
    Directory.CreateDirectory(Core.User);
    string temp=Preference+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
     using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      var bytes=Encoding.ASCII.GetBytes(code);f.Write(bytes,0,bytes.Length);
     }
     if(File.Exists(Preference)){
      if((File.GetAttributes(Preference)&FileAttributes.ReparsePoint)!=0)throw new IOException(Preference);
      File.Replace(temp,Preference,null);
     }else File.Move(temp,Preference);
    }finally{if(File.Exists(temp))File.Delete(temp);}
   }
   Current=code;
  }
 }

 partial class Launcher {
  // Retain the source text across runtime language changes, even for status
  // messages updated by background tasks. Keep the two-colour wordmark intact.
  sealed class Caption {
   readonly FrameworkElement view;
   readonly DependencyProperty prop;
   readonly DependencyPropertyDescriptor watch;
   string source;
   bool writing;
   public Caption(FrameworkElement element,DependencyProperty property){
    view=element;prop=property;
    watch=DependencyPropertyDescriptor.FromProperty(prop,view.GetType());
    watch.AddValueChanged(view,Changed);Changed(null,null);
   }
   void Changed(object sender,EventArgs args){
    if(writing)return;
    source=view.GetValue(prop) as string;
    Apply();
   }
   public void Apply(){
    if(source==null)return;
    string value=UiLanguage.Tr(source);
    if(value==view.GetValue(prop) as string)return;
    writing=true;
    try{view.SetValue(prop,value);view.InvalidateMeasure();}finally{writing=false;}
   }
   public void Stop(){watch.RemoveValueChanged(view,Changed);}
  }
  readonly List<Caption> captions=new List<Caption>();
  void WatchLabels(FrameworkElement el){
   if(el is TextBlock){
    var block=(TextBlock)el;
    if(block.Text!="PuckLabs")captions.Add(new Caption(el,TextBlock.TextProperty));
   }else if(el is Button||el is CheckBox)captions.Add(new Caption(el,ContentControl.ContentProperty));
   if(el is Control||el is TextBlock||el.ToolTip is string)captions.Add(new Caption(el,FrameworkElement.ToolTipProperty));
   if(!String.IsNullOrEmpty(AutomationProperties.GetName(el)))captions.Add(new Caption(el,AutomationProperties.NameProperty));
   if(el is TextBlock||el is ContentControl&&!(el is Window)&&!(((ContentControl)el).Content is FrameworkElement))return;
   foreach(var child in LogicalTreeHelper.GetChildren(el).OfType<FrameworkElement>().ToArray())WatchLabels(child);
  }
  void ChangeLanguage(string code,bool save){
   UiLanguage.Select(code,save);
   foreach(var part in captions)part.Apply();
   if(page==8)ShowHealth();
   w.InvalidateMeasure();RefreshLastGame();
  }
  void BindLanguage(){
   UiLanguage.Load();
   WatchLabels(w);
   var codes=new[]{"IT","EN","DE"};
   On("Language",()=>Pop(B("Language"),new[]{"Italiano","English","Deutsch"},i=>ChangeLanguage(codes[i],true),Array.IndexOf(codes,UiLanguage.Current)));
   w.Closed+=(sender,e)=>{foreach(var part in captions)part.Stop();};
  }
 }
}
