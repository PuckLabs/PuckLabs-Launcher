using System;
using System.Runtime.InteropServices;
namespace Rink {
public sealed class DesktopMode : IDisposable {
 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
 struct Display {
  public int Size;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Desc;
  public int Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string ID;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
 }
 [StructLayout(LayoutKind.Explicit,Size=220)]
 struct Mode {
  [FieldOffset(68)] public short Size;
  [FieldOffset(72)] public int Fields;
  [FieldOffset(76)] public int X;
  [FieldOffset(80)] public int Y;
  [FieldOffset(168)] public int Bits;
  [FieldOffset(172)] public int W;
  [FieldOffset(176)] public int H;
  [FieldOffset(184)] public int Hz;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string name,int index,ref Display dev,int flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string name,int index,ref Mode mode);

 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string name,ref Mode mode,IntPtr hwnd,int flags,IntPtr param);
 static bool Same(Mode a,Mode b){return a.W==b.W&&a.H==b.H&&a.Hz==b.Hz;}
 static int Change(string d,Mode m,int flags){
  m.Fields=0x40000|0x80000|0x100000|0x400000;
  return ChangeDisplaySettingsEx(d,ref m,IntPtr.Zero,flags,IntPtr.Zero);
 }
 string device,adapterId,adapterKey;
 bool ScanOriginal(out Mode state){
  state=new Mode{Size=220};
  var dev=new Display();dev.Size=Marshal.SizeOf(dev);
  for(int n=0;EnumDisplayDevices(null,n,ref dev,0);n++){
   if((dev.Flags&5)==5&&dev.Name==device&&dev.ID==adapterId&&dev.Key==adapterKey)
    return EnumDisplaySettings(device,-1,ref state);
  }
  return false;
 }
 Mode WaitForOriginal(){
  Mode state;
  for(int attempt=0;attempt<24;attempt++){
   if(ScanOriginal(out state))return state;
   System.Threading.Thread.Sleep(250);
  }
  throw new InvalidOperationException("Il display iniziale non è disponibile. Verifica lo schermo in Windows. Gli altri display sono rimasti invariati.");
 }
 Mode original,requested;
 bool changed;
 static Mode Current(string name){var mode=new Mode{Size=220};if(!EnumDisplaySettings(name,-1,ref mode))throw new InvalidOperationException("Impossibile rilevare il display principale.");return mode;}
 public static bool Suitable(Card c){return c.Known&&c.Hz>=59&&(c.W<3840||c.H<2160);}
 // The active desktop may be wider than the 16:9 picture. Prefer 3840
 // when the driver exposes both modes. Keep the current frequency and bpp.
 public static int PreferWidth(int best,int w,int h,int hz,int bits,int currentHz){
  if(h!=2160||bits!=32||hz!=currentHz||hz<59)return best;
  if(w==3840||w==7680&&best==0)return w;
  return best;
 }
 static Mode SelectMode(string name,int currentHz){
  var candidate=new Mode{Size=220};var best=new Mode();
  for(int j=0;EnumDisplaySettings(name,j,ref candidate);j++){
   int width=PreferWidth(best.W,candidate.W,candidate.H,candidate.Hz,candidate.Bits,currentHz);
   if(width!=best.W&&Change(name,candidate,2)==0)best=candidate;
   if(best.W==3840)break;
  }
  return best;
 }
 public static int DesktopWidth(Card c){
  if(!c.Known||c.Hz<59)return 0;
  if(c.W>=3840&&c.H>=2160)return c.W;
  try{
   var d=new Display();d.Size=Marshal.SizeOf(d);
   for(int i=0;EnumDisplayDevices(null,i,ref d,0);i++)
    if((d.Flags&5)==5)return SelectMode(d.Name,c.Hz).W;
  }catch{}
  return 0;
 }
 public static bool OffersUhd(Card c){return DesktopWidth(c)>0;}
 public static DesktopMode Begin(Card card){
  var d=new DesktopMode();var dev=new Display();dev.Size=Marshal.SizeOf(dev);
  for(int n=0;EnumDisplayDevices(null,n,ref dev,0);n++){
   if((dev.Flags&5)!=5)continue;
   d.device=dev.Name;d.adapterId=dev.ID;d.adapterKey=dev.Key;d.original=Current(dev.Name);
   if(d.original.W>=3840&&d.original.H>=2160)return d;
   if(!Suitable(card)||d.original.Hz!=card.Hz||d.original.W!=card.W||d.original.H!=card.H||d.original.Bits!=32)throw new InvalidOperationException("Lo schermo è cambiato. Premi Rileva di nuovo in Sistema.");
   var m=SelectMode(dev.Name,d.original.Hz);
   if(m.W!=0&&Change(dev.Name,m,2)==0&&Change(dev.Name,d.original,2)==0){
    d.requested=m;
    try{
     if(Change(dev.Name,m,4)!=0)break;
     d.changed=true;
     System.Threading.Thread.Sleep(1250);
     if(!Same(Current(dev.Name),m))throw new InvalidOperationException("Il display non mantiene il formato 4K. Controlla il profilo di Apollo.");
     return d;
    }catch{d.Dispose();throw;}
   }
   break;
  }
  throw new InvalidOperationException("4K alla frequenza attuale non disponibile. Scegli Intero senza bordi o Adatta al display.");
 }
 public void Dispose(){
  if(!changed)return;
  var now=WaitForOriginal();
  // Another application or a display hotplug can supersede the requested mode.
  if(!Same(now,requested)){changed=false;return;}
  for(int i=0;i<2;i++){
   if(!ScanOriginal(out now)||!Same(now,requested))break;
   Change(device,original,4);
   System.Threading.Thread.Sleep(800);
   now=WaitForOriginal();
   if(Same(now,original)){changed=false;return;}
  }
  throw new InvalidOperationException("Controlla il ripristino dello schermo in Windows. Formato iniziale "+original.W+" × "+original.H+" a "+original.Hz+" Hz.");
 }
}
}