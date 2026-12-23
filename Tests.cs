using System;
using System.IO;
using System.Linq;
using Rink;
class TestBench{
 static int n;
 static void Check(bool v,string what){if(!v)throw new Exception(what);n++;}
 public static BenchResult Replay(string file,Setup p){
  var run=new BenchRun(p,0);
  foreach(string line in File.ReadLines(file))run.Line(line);
  var r=run.Sample;
  Console.WriteLine("{0}: {1} x {2:0.000}s, frames={3} mean={4:F3} worst={5:F3} pairs={6} >50ms={7} peak={8:0.0}ms, low={9} strong={10} failed={11}",Path.GetFileName(file),r.Windows,r.Seconds,r.Frames,r.Fps,r.Worst,r.Paired,r.Over50,r.Peak,r.Low,r.Strong,r.Failed);
  return r;
 }
 static string screen(int w,int h){string d=w+"x"+h;return "NHL27PRESENT window="+d+" source="+d+" image="+d+"+0+0 mode=keep-aspect-fills";}
 static void Send(BenchRun r,int i,int count,int rate=0,int mix=0,int bad=0) {
  string a="NHL27WHYSUM t="+(i*5)+".00 win=5.00 frames="+count+" slow=0 rate="+rate+" mixed="+mix+" dt=5000 rest=0";
  string b="NHL27FRAMETIME t="+(i*5)+" frames="+count+" avg_fps=59.9 max="+(bad>0?"74.3":"17.8")+"ms over20=9 over34="+bad+" over50="+(bad>0?1:0)+" over40=0";
  if(i%2==0)r.Line(b);r.Line(a);if(i%2==1)r.Line(b);
  r.Line(a);
 }
 static BenchRun Scenario(BenchPlan plan,Setup p,int count,int len=18,int glitch=0,bool correct=true){
  var m=plan.Target(p);var r=new BenchRun(m,plan.State.Level);
  r.Line(screen(correct?m.Width:960,correct?m.Height:540));
  for(int i=1;i<=5;i++)Send(r,i,260);
  for(int i=6;i<=13;i++)Send(r,i,150,1);
  for(int i=14;i<=16;i++)Send(r,i,201,0,1);
  for(int i=17;i<=19;i++)Send(r,i,132);
  for(int i=20;i<20+len;i++)Send(r,i,glitch==1&&i==22?181:count,0,0,glitch==2?7:0);
  return r;
 }
 static Card GPU(string gpu,string size="3840|2160|120",int ram=32508){
  return Card.Parse("SYS|i9|"+ram+"|"+size+"|1\nGPU|"+gpu);
 }
 public static int Main(string[] args){
  try{
   string storage=Path.Combine(Environment.CurrentDirectory,"bench-"+Guid.NewGuid().ToString("N"));
   var c=GPU("AMD Radeon RX 7900 XT|1002|20420|744c");
   var p=Setup.Preset(c,3);p.Game=Core.DefaultGame();p.Auto=false;
   var plan=new BenchPlan(c,p,3,true,storage);p=plan.Target(p);
   Check(plan.Matches(p)&&p.Fifo&&p.Upscale=="FSR 2"&&plan.State.Level==0&&!p.Auto&&p.Gen==0&&p.Fps==60&&p.Height==2160,"AMD start");
   var sample=args.Length>=2?Replay(args[0],p):Scenario(plan,p,300,170).Sample;
   Check(sample.Enough&&sample.Windows>=165&&sample.Paired>=160&&sample.Fps>59.6&&!sample.Low,"replay");
   Check(plan.Finish(sample,0)&&plan.State.Level==0,"keep");
   var file=File.ReadAllText(plan.FileName);
   var reload=new BenchPlan(c,p,3,false,storage);
   Check(reload.State.Enabled&&reload.State.Last.Frames==sample.Frames&&reload.State.Last.Recent.Length==36,"persistence");
   var crash=args.Length>=2?Replay(args[1],p):Scenario(plan,p,270).Sample;
   Check(!plan.Finish(crash,1),"crash");
   var wrong=Scenario(plan,p,210,25,0,false).Sample;
   Check(!wrong.Enough&&wrong.Windows==0&&!plan.Finish(wrong,0),"wrong res");
   var shortRun=Scenario(plan,p,250,11).Sample;
   Check(shortRun.Windows==11&&!shortRun.Enough&&!plan.Finish(shortRun,0),"short");
   var enough=Scenario(plan,p,300,12).Sample;
   Check(enough.Windows==12&&enough.Warm==3&&enough.Paired==12&&enough.Fps==60&&enough.Enough&&enough.Skipped==16,"filter");
   Check(!plan.Finish(enough,9),"bad exit");
   foreach(string reason in new[]{"Unhandled host exception: crash","VK_ERROR_DEVICE_LOST","NHL27DLSS status=failed","Broken data","NHL27DLSS status=unsupported"}){
    var broken=Scenario(plan,p,210);broken.Line(reason);
    Check(broken.Sample.Failed&&!plan.Finish(broken.Sample,0),reason);
   }
   Check(file==File.ReadAllText(plan.FileName),"unchanged");
   var longGame=Scenario(plan,p,300,144);for(int i=164;i<188;i++)Send(longGame,i,215);
   Check(longGame.Sample.Low&&longGame.Sample.Sustained,"late sustained drops");
   var missing=Scenario(plan,p,300,23).Sample;missing.Paired=0;
   Check(!missing.Strong,"no upgrade without pacing data");
   var single=Scenario(plan,p,300,12,1).Sample;
   Check(single.Fps<59.3&&single.Slow==1&&!single.Low&&plan.Finish(single,0)&&plan.State.Level==0,"single stutter");
   var spiky=Scenario(plan,p,297,18,2).Sample;
   Check(spiky.Low&&spiky.Uneven==18&&spiky.Over50==18&&spiky.Paired==18,"pacing");
   var slow=Scenario(plan,p,266).Sample;
   Check(slow.Low&&plan.Finish(slow,0)&&plan.State.Level==1,"down");
   plan=new BenchPlan(c,p,3,true,storage);
   Check(plan.State.Level==1&&plan.Target(p).Quality==1&&!plan.Matches(p)&&!plan.Finish(slow,0),"persist and reject stale");
   for(int i=0;i<5;i++){
    Check(plan.Finish(Scenario(plan,p,300).Sample,0),"recovery");// 3 cooldown + 2 good
    Check(plan.State.Level==(i==4?0:1),"cooldown");
   }
   for(int i=1;i<=7;i++){Check(plan.Finish(Scenario(plan,p,266).Sample,0)&&plan.State.Level==Math.Min(i,6),"ladder "+i);Check(plan.Matches(plan.Target(p)),"next");}
   Check(plan.State.Decision=="floor","floor");
   plan.Set(false,false);Check(!plan.Matches(plan.Target(p))&&!plan.Finish(Scenario(plan,p,280).Sample,0),"manual");
   plan.Set(true,true);Check(plan.State.Level==0&&plan.State.Last==null&&plan.Matches(p),"reset");
   var custom=p.Copy();custom.Sharp=10;Check(!plan.Matches(custom),"custom suspended");
   Check(!new BenchPlan(c,p,2,false,storage).State.Enabled,"slot independent");
   foreach(string spec in new[]{"NVIDIA GeForce RTX 4070|10de|12288|2786","NVIDIA GeForce RTX 5080|10de|16384|2C02","AMD Radeon RX 9070 XT|1002|16384|7550","Intel Arc B580|8086|12288|2450","AMD Radeon RX 6600|1002|8192|73ff","NVIDIA GTX 1650|10de|4096|1f82"}){
    var card=GPU(spec);var b=new BenchPlan(card,p,1,true,storage);var set=b.Target(p);
    Console.WriteLine("{0}: {1}, {2}, {3}, FIFO={4}",card.Name,BenchPlan.Label(b.State.Level),set.Detail,set.Upscale,set.Fifo);
    Check(set.Height==(card.Fast&&(card.RTX||card.Radeon)?2160:card.VRAM>=8192?1440:1080),"gpu");
    Check(set.Upscale==(card.RTX?"DLSS":"FSR 2")&&b.Matches(set)&&set.Fifo==card.Radeon&&set.Fps==60,"GPU params");
   }
   Check(BenchPlan.Highest(GPU("AMD Radeon RX 7900 XT|1002|20420|744c","3840|2160|30"))>=3,"30Hz");
   Check(BenchPlan.Highest(GPU("AMD Radeon RX 7900 XT|1002|20420|744c","3840|2160|60",16384))>=3,"16GB RAM");
   var catalog=Core.Resource("cas-map.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('\t')).ToArray();
   Check(catalog.Length==1038&&catalog.Count(x=>x[4]!="-")==837,"resource manifest");
   Check(Core.Resource("ranges.txt").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Length==62,"ranges");
   var absent=Path.Combine(storage,"absent");
   Check(!Core.ValidGame(absent),"unrecognised game");
   Check(!TextureRecovery.Items(absent).Any()&&!EbxRecovery.Items(absent).Any()&&!CrowdRecovery.Items(absent).Any()&&!MeshRecovery.Items(absent).Any()&&!ImageRecovery.Items(absent).Any(),"missing donors");
   string skeleton=Path.Combine(storage,"fake-install");
   foreach(string relative in new[]{"eboot.bin",@"sce_sys\param.json",@"Data\initfs_Ps5",@"Patch\initfs_Ps5",@"Patch\Ps5\contentsb.toc"}){
    string fixture=Path.Combine(skeleton,relative);Directory.CreateDirectory(Path.GetDirectoryName(fixture));
    File.WriteAllText(fixture,relative.EndsWith(".json")?"{\"titleId\":\"PPSA34063\",\"contentVersion\":\"01.003.001\"}":"synthetic fixture");
   }
   Check(Core.ValidGame(skeleton),"valid structure");
   string why;
   Check(Core.ResolveGame(skeleton,out why)==skeleton,"select root");
   Check(Core.ResolveGame(Path.Combine(skeleton,"eboot.bin"),out why)==skeleton,"select boot");
   Check(Core.ResolveGame(Path.Combine(skeleton,"wrong.bin"),out why)==""&&why.Contains("eboot"),"wrong boot file");
   Check(Core.ResolveGame(Path.Combine(storage,"GAME.PKG"),out why)==""&&why.Contains("PKG"),"pkg");
   Check(Core.ResolveGame(Path.Combine(storage,"game.zip"),out why)==""&&why.Contains("Estrai"),"archive");
   Check(Core.ResolveGame(@"\\server\share",out why)=="","network path rejected");
   Check(Core.ResolveGame("app0",out why)=="","relative path rejected");
   var multi=Path.Combine(storage,"root with spaces");Directory.CreateDirectory(multi);
   File.WriteAllText(Path.Combine(multi,"game.pkg"),"fixture");
   Check(Core.ResolveGame(multi,out why)==""&&why.Contains("PKG"),"pkg directory");
   foreach(string sub in new[]{"Gioco","app0"}){
    string copy=Path.Combine(multi,sub);
    foreach(string f in Directory.GetFiles(skeleton,"*",SearchOption.AllDirectories)){
     string to=Path.Combine(copy,f.Substring(skeleton.Length+1));
     Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(f,to);
    }
    if(sub=="Gioco")Check(Core.ResolveGame(multi,out why)==copy,"single nested copy");
    else Check(Core.ResolveGame(multi,out why)==""&&why.Contains("Più copie"),"ambiguous copies");
   }
   string invalid=Path.Combine(multi,"app0");File.WriteAllText(Path.Combine(invalid,@"sce_sys\param.json"),"{}");
   Check(Core.ResolveGame(invalid,out why)==""&&why.Contains("versione"),"mismatched version");
   var pkgRoot=Path.Combine(storage,"pkg");Directory.CreateDirectory(pkgRoot);
   var local=Path.Combine(pkgRoot,"game.pkg");var cache=Path.Combine(pkgRoot,"tools");
   var stop=System.Threading.CancellationToken.None;
   var importer=new PkgImport(local,cache,false);
   Check(importer.Target(pkgRoot)==Path.Combine(pkgRoot,PkgImport.InstallName),"installation target");
   Check(importer.Problem(absent)!="","missing output");
   Directory.CreateDirectory(importer.Target(pkgRoot));
   Check(importer.Problem(pkgRoot)!="","existing target");
   bool blocked=false;
   try{importer.Install(pkgRoot,null,stop);}catch(IOException){blocked=true;}
   Check(blocked&&importer.Installed==null,"no unverified installation");
   foreach(string invalidPath in new[]{"game.pkg",@"\\server\game.pkg",Path.Combine(pkgRoot,"game.zip")}){
    blocked=false;
    try{new PkgImport(invalidPath,cache,false);}catch(IOException){blocked=true;}
    Check(blocked,"non-local or wrong extension");
   }
   foreach(string magic in new[]{"","abc","\u007fLIH","\u007fCNT","PK12"}){
    File.WriteAllBytes(local,System.Text.Encoding.ASCII.GetBytes(magic));blocked=false;
    try{importer.Inspect(pkgRoot,null,stop);}catch(IOException e){blocked=magic!="\u007fLIH"||e.Message.Contains("LIH");}
    Check(blocked&&!Directory.Exists(cache)&&File.ReadAllText(local)==magic&&importer.Installed==null,"early format refusal");
   }
   File.WriteAllBytes(local,new byte[]{127,70,73,72});
   blocked=false;
   try{importer.Inspect(pkgRoot,null,new System.Threading.CancellationToken(true));}catch(OperationCanceledException){blocked=true;}
   Check(blocked&&!Directory.Exists(cache),"cancel before download");
   blocked=false;
   try{importer.Inspect(pkgRoot,null,stop);}catch(FileNotFoundException e){blocked=e.Message.Contains("offline");}
   Check(blocked&&importer.Installed==null,"offline tool required");
   string zip=Path.Combine(cache,"pkg-to-anyps5-v0.2.5-windows-x86_64.zip");
   File.WriteAllBytes(zip,new byte[300883]);blocked=false;
   try{PkgTool.Ensure(cache,false,null,stop);}catch(InvalidDataException){blocked=true;}catch(IOException){blocked=true;}
   Check(blocked&&Directory.GetDirectories(cache).Length==0,"wrong package reader digest");
   var report=ArchiveReport.Scan(skeleton,null);
   Check(!report.Complete&&report.Unavailable==32&&report.Details.Count==32,"absent CAS");
   bool rejected=false;
   try{Recovery.Build(absent,null,Path.Combine(storage,"recovered"),null);}catch(Exception){rejected=true;}
   Check(rejected&&!Directory.Exists(Path.Combine(storage,"recovered")),"missing game");
   foreach(string config in new[]{"textures.tsv","ebx.tsv","crowd.tsv","mesh.tsv"}){
    var rows=Core.Resource(config).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('\t')).ToArray();
    Check(rows.Length==(config=="crowd.tsv"?165:config=="mesh.tsv"?2:180)&&rows.All(r=>catalog.Any(a=>a[0]==r[0]&&a[1]==r[1]&&a[4]==(config=="textures.tsv"?r[11]:r[3]))),"recovery sources");
   }
   Check(UiLanguage.Count>=850,"language coverage");
   Check(UiLanguage.Translate("Grafica","EN")=="Graphics"&&UiLanguage.Translate("Grafica","DE")=="Grafik","navigation");
   Check(UiLanguage.Translate("Importa PKG","EN")=="Import PKG"&&UiLanguage.Translate("Importa PKG","DE")=="PKG importieren","pkg page");
   Check(UiLanguage.Translate("▶    Gioca","DE").Contains("Spielen"),"play label");
   Check(UiLanguage.Translate("Profilo 3    ▾","EN").Contains("Profile 3"),"dynamic label");
   Check(UiLanguage.Translate("IT ▾","IT")=="IT ▾"&&UiLanguage.Translate("Grafica","XX")=="Grafica","language fallback");
   Check(UiLanguage.Translate(@"C:\Grafica\Sistema\Gioca.pkg","DE")==@"C:\Grafica\Sistema\Gioca.pkg","literal path");
   Check(UiLanguage.Translate("CAS 22    ·    44 / 65 risorse verificate    ·    21 da recuperare    ·    14 senza impronta","DE").Contains("21 fehlen"),"CAS count");
   Check(UiLanguage.Translate("https://example.org/Grafica","DE")=="https://example.org/Grafica","literal URL");
   var parts=Path.Combine(storage,"CAS22");
   var missingCas=Cas22Repair.Find(new[]{absent,null,"",absent},parts,null,stop);
   Check(!missingCas.Ready&&missingCas.Known==0&&missingCas.Examined==0&&missingCas.VerifiedBytes==0,"no local source");
   Check(missingCas.UnknownBytes==8151359&&File.Exists(missingCas.ReportPath),"known boundaries");
   var fields=File.ReadAllLines(missingCas.ReportPath).Skip(1).Select(a=>a.Split('\t')).ToArray();
   Check(fields.Length==79&&fields.All(r=>r.Length==8)&&fields.Select(r=>r[0]).Distinct().Count()==79,"report shape");
   Check(fields.Count(r=>r[3]=="unindexed")==14&&fields.Count(r=>r[3]=="missing")==65,"unknown hashes");
   Check(fields.Where(r=>r[3]=="missing").Sum(r=>int.Parse(r[2]))==26189505,"mapped bytes");
   var first=fields.First(r=>r[3]=="missing");
   string bad=Path.Combine(parts,first[7]+".part");
   File.WriteAllBytes(bad,new byte[int.Parse(first[1])]);
   var damaged=Cas22Repair.Find(new string[0],parts,null,stop);
   Check(!damaged.Ready&&damaged.Known==0&&damaged.ReportPath!=missingCas.ReportPath&&File.Exists(missingCas.ReportPath),"reject bad cache, keep prior report");
   File.WriteAllBytes(bad,new byte[]{1,2});
   Check(Cas22Repair.Find(new string[0],parts,null,stop).Known==0,"reject short cache");
   blocked=false;
   try{Cas22Repair.Find(new string[0],parts,null,new System.Threading.CancellationToken(true));}catch(OperationCanceledException){blocked=true;}
   Check(blocked&&Directory.GetFiles(parts,"*.tsv").Length==3,"cancel recovery without publication");
   Console.WriteLine("OK "+n+" checks");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
