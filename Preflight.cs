using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Rink {
 // A structural check before boot. No game content, machine paths or raw errors in the output.
 public sealed class Preflight {
  public const int CommonArchives=252;
  public readonly List<string> Problems=new List<string>();
  public bool ArenaCandidate {get;private set;}
  public bool Ready {get{return Problems.Count==0;}}
  public string Summary {get{
   return Ready?(ArenaCandidate?"CAS 35 riconosciuto. Disponibile una prova separata.":"Moduli e dimensioni dei CAS verificati."):
    "File assenti, non leggibili o incompleti"+"   ("+Problems.Count+")\n"+String.Join("\n",Problems.Take(4))+(Problems.Count>4?"\n…":"");
  }}
  static readonly string[] Modules={"eboot.bin","Engine.Render.Core2.PlatformPs5.prx","sce_module/libc.prx","sce_module/libSceNpCppWebApi.prx"};
  internal static IEnumerable<string> Boot {get{return Modules;}}
  internal static void CheckModule(string file){
   var header=new byte[6];
   using(var f=File.OpenRead(file)){
    if(f.Read(header,0,6)!=6||!header.SequenceEqual(new byte[]{127,69,76,70,2,1}))
     throw new IOException("Modulo non riconosciuto. "+Path.GetFileName(file));
   }
  }
  static Dictionary<string,long> ReadSizes(){
   var sizes=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
   foreach(string line in Core.Resource("archive-sizes.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
    var a=line.Split('\t');long n;
    if(a.Length!=2||!Regex.IsMatch(a[0],@"\A(?:Data|Patch)/Ps5/superbundlelayout/nhl_installpackage_0[0-7]/cas_\d{2,3}\.cas\z")||
       !Int64.TryParse(a[1],NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<=0)throw new InvalidDataException("archive-sizes.tsv");
    sizes.Add(a[0],n);
   }
   if(sizes.Count!=CommonArchives)throw new InvalidDataException("archive-sizes.tsv");
   return sizes;
  }
  static readonly Lazy<Dictionary<string,long>> Sizes=new Lazy<Dictionary<string,long>>(ReadSizes);
  public static Preflight Run(string root,bool checkArena=true){
   if(!Core.ValidGame(root))throw new IOException("Scegli una copia di NHL 27 versione 01.003.001.");
   var result=new Preflight();
   foreach(string name in Modules){
    try{CheckModule(Path.Combine(root,name));}
    catch(IOException){result.Problems.Add(name);}catch(UnauthorizedAccessException){result.Problems.Add(name);}
   }
   foreach(var f in Sizes.Value){
    try{
     var file=new FileInfo(Path.Combine(root,f.Key));
     if(!file.Exists||file.Length<f.Value)result.Problems.Add(f.Key);
    }catch(IOException){result.Problems.Add(f.Key);}catch(UnauthorizedAccessException){result.Problems.Add(f.Key);}
   }
   result.ArenaCandidate=checkArena&&result.Ready&&Arena35.Recognized(root);
   return result;
  }
 }
}
