using System;
using System.IO;
using System.Linq;
using Rink;

class Online {
 static void Need(bool b,string error){if(!b)throw new IOException(error);}
 public static int Main(string[] args){
  try{
   Need(Core.User.StartsWith(Path.Combine(Environment.CurrentDirectory,"Sandbox-tests")),"restricted test workspace");
   int count=0;
   Action<string> progress=s=>{
    if(s.StartsWith("Scarico ",StringComparison.Ordinal))Console.WriteLine("Downloading engine archive "+(++count));
   };
   foreach(string mode in new[]{"FSR 2","DLSS","XeSS","DLSS Frame Generation","FSR 4"}){
    bool nvidia=mode.StartsWith("DLSS");
    var c=Card.Parse("SYS|i9|32508|3840|2160|120|1\nGPU|"+(nvidia?"NVIDIA RTX 5080|10de|16384|2C02":"AMD Radeon RX 9070 XT|1002|16384|7550"));
    var p=Core.ProfileSetup(c,3);
    Need(p.Auto,"auto not enabled");
    p.SetUpscale(nvidia?"DLSS":mode);p.Fifo=mode=="FSR 2";p.Gen=mode.Contains("Generation")?1:0;
    p.Check(c);
    string dir=Core.Prepare(p,progress);
    Need(dir.StartsWith(Core.User)&&Core.Good(dir,p,true),"verified engine");
    Need(File.Exists(Path.Combine(dir,"nvngx_dlss.dll"))==nvidia,"DLSS selection");
    Need(File.Exists(Path.Combine(dir,"libxess.dll"))==(mode=="XeSS"),"XeSS selection");
    Need(File.Exists(Path.Combine(dir,"sl.dlss_g.dll"))==(p.Gen>0),"DLSSG selection");
    Need(File.Exists(Path.Combine(dir,"amd_fidelityfx_upscaler_dx12.dll"))==p.Duy,"FSR4 selection");
    p.Auto=false;
    Need(Core.Prepare(p,progress)==dir,"offline cache");
    Console.WriteLine("OK "+(mode=="FSR 2"?p.UpscaleLabel():mode)+" files="+Core.Files(p).Count+" verified");
   }
   Need(count==2,"each public archive must be fetched only once");
   Console.WriteLine("OK two downloads, five profiles. No emulator process launched.");
   return 0;
  }catch(Exception ex){Console.Error.WriteLine("Engine download check failed ("+ex.GetType().Name+"). "+ex.Message);return 1;}
 }
}