using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Rink {
 public static class CareerTests {
  static void Entry(BinaryWriter writer,string name,params int[] ranges){
   var label=new byte[32];
   Encoding.ASCII.GetBytes(name).CopyTo(label,0);
   writer.Write(label);
   writer.Write((long)ranges.Length/2);
   long length=0;
   for(int i=0;i<ranges.Length;i+=2)length+=ranges[i+1]-ranges[i];
   writer.Write(length);
   for(int i=0;i<ranges.Length;i+=2){
    writer.Write((long)ranges[i]);writer.Write((long)ranges[i+1]);
    writer.Write(new byte[16]);
   }
  }
  static byte[] Index(string name,bool split){
   using(var stream=new MemoryStream())
   using(var writer=new BinaryWriter(stream)){
    if(split)Entry(writer,name,0,2,5,7);
    else Entry(writer,name,0,4);
    int start=split?2:4;
    Entry(writer,"__SaveLoadFileInfo",start,start+1);
    Entry(writer,"__SaveloadVer",start+1,start+2);
    Entry(writer,"__SaveLoadMetaData",start+2,start+3);
    return stream.ToArray();
   }
  }
  static string MakeSlot(string dir,string name){
   string path=Directory.CreateDirectory(Path.Combine(dir,name)).FullName;
   File.WriteAllBytes(Path.Combine(path,"INDEX"),Index(name,false));
   File.WriteAllBytes(Path.Combine(path,"DATA"),new byte[]{1,2,3,4,0,0,0});
   return path;
  }
  public static void Run(Action<bool,string> check){
   string run=Path.Combine(Path.GetTempPath(),"career-"+Guid.NewGuid().ToString("N"));
   try{
    Func<CareerSnapshot> capture=()=>CareerSnapshot.Capture(run);
    var missing=capture();
    check(!missing.Reliable&&missing.Count==0&&!Directory.Exists(run),"missing career is read only");
    string root=Directory.CreateDirectory(Path.Combine(run,"_SaveData","PPSA34063")).FullName;
    MakeSlot(root,"Profile0");MakeSlot(root,"BeAGM0");MakeSlot(root,"BeAPro1-old");
    var empty=capture();
    check(empty.Count==0,"ignore unrelated and backup saves");
    string slot=MakeSlot(root,"BeAPro12");
    string data=Path.Combine(slot,"DATA"),index=Path.Combine(slot,"INDEX");
    var before=capture();
    check(SessionInfo.CareerLine(empty,before)=="Launcher career=created"&&SessionInfo.CareerLine(missing,before)=="Launcher career=unknown","separate a new career from unavailable data");
    check(before.Reliable&&before.Count==1,"recognize numbered career");
    MakeSlot(root,"BeAPro14");
    var created=capture();
    check(created.Count==2&&!created.ChangedSince(before).Any(),"pre-game autosave alone is insufficient");
    File.WriteAllBytes(data,new byte[]{1,2,9,8,7,3,4});
    File.WriteAllBytes(index,Index("BeAPro12",true));
    var moved=capture();
    check(moved.Reliable&&!moved.ChangedSince(before).Any(),"ignore layout and metadata changes");
    var time=File.GetLastWriteTimeUtc(data);
    File.WriteAllBytes(data,new byte[]{1,2,9,8,7,3,5});
    File.SetLastWriteTimeUtc(data,time);
    var after=capture();
    check(after.ChangedSince(before).SequenceEqual(new[]{"BeAPro12"}),"detect changed second extent at identical length and timestamp");
    check(!after.ChangedSince(null).Any()&&!after.ChangedSince(missing).Any(),"no reliable baseline");
    using(File.Open(data,FileMode.Open,FileAccess.Read,FileShare.None))
     check(!capture().Reliable,"busy career is unavailable");
    Action<byte[],string> reject=(bytes,why)=>{
     File.WriteAllBytes(index,bytes);
     var bad=capture();
     check(!bad.Reliable&&bad.Count==0&&!bad.ChangedSince(before).Any()&&!after.ChangedSince(bad).Any(),why);
    };
    reject(Index("BeAPro13",false),"wrong slot record");
    reject(Index("BeAPro12",true).Take(350).ToArray(),"truncated career index");
    reject(new byte[65537],"oversized career index");
    foreach(var field in new[]{32,40,48,56}){
     var broken=Index("BeAPro12",false);
     BitConverter.GetBytes(long.MaxValue).CopyTo(broken,field);
     reject(broken,"unbounded index field "+field);
    }
    var overlap=Index("BeAPro12",true);
    BitConverter.GetBytes(4L).CopyTo(overlap,80);
    BitConverter.GetBytes(6L).CopyTo(overlap,88);
    reject(overlap,"overlapping career extents");
    File.WriteAllBytes(index,Index("BeAPro12",true));
    File.WriteAllBytes(data,new byte[6]);
    check(!capture().Reliable,"truncated career payload");
   }finally{
    if(Directory.Exists(run))Directory.Delete(run,true);
   }
  }
 }
}
