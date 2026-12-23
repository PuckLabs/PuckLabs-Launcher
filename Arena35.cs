using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Rink {
 // Compatibility experiment only. No asset hash is available for this region.
 // Never write to the source file, an existing destination or a shared CAS.
 public static class Arena35 {
  public const string Relative="Patch/Ps5/superbundlelayout/nhl_installpackage_05/cas_35.cas";
  public const string Original="2bf5ad75066822440e62a90aafdf2df630274d5e378913f749e93abf0df8f657";
  public const string Compatible="1d947219827bf14038e607932c0390504af6351d1e8530b673f5e39edac00c30";
  const long Length=267583488,First=219411210,Stride=262152;
  static byte[] Header(Stream file,int index){
   file.Position=First+index*Stride;
   var b=new byte[8];
   if(file.Read(b,0,b.Length)!=b.Length)throw new EndOfStreamException();
   return b;
  }
  static string Digest(Stream file){
   file.Position=0;
   using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(file)).Replace("-","").ToLowerInvariant();
  }
  static bool Eligible(Stream file){
   if(file.Length!=Length)return false;
   for(int i=0;i<5;i++)if(Header(file,i).Any(x=>x!=0))return false;
   byte[] h=Header(file,5);
   return h.Any(x=>x!=0)&&h.SequenceEqual(Header(file,6))&&h.SequenceEqual(Header(file,7))&&Digest(file)==Original;
  }
  public static bool Recognized(string root){
   try{using(var input=File.OpenRead(Path.Combine(root,Relative)))return Eligible(input);}
   catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }
  internal static void CopyToStage(string original,string target){
   const string problem="Controllo CAS 35 non riuscito. La copia originale resta invariata.";
   using(var input=File.OpenRead(original)){
    if(!Eligible(input))throw new InvalidDataException(problem);
    var h=Header(input,5);
    input.Position=0;
    using(var dest=new FileStream(target,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
     input.CopyTo(dest);
     for(int i=0;i<5;i++){dest.Position=First+i*Stride;dest.Write(h,0,h.Length);}
     dest.Flush(true);
     if(dest.Length!=Length||Digest(dest)!=Compatible)throw new InvalidDataException(problem);
    }
   }
  }
 }
}
