using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Rink {
 // A changed career is evidence of a write. Only reopening the game can
 // confirm which result was saved. Profile0 and newly created slots can
 // change just by entering the mode, before the first face-off.
 public sealed class CareerSnapshot {
  const int MiB=1024*1024;
  readonly Dictionary<string,string> slots=new Dictionary<string,string>(StringComparer.Ordinal);
  public int Count {get{return slots.Count;}}
  public bool Reliable {get;private set;}
  CareerSnapshot(){}

  public bool Covers(CareerSnapshot before){
   return Reliable&&before!=null&&before.Reliable&&before.Count>0&&before.slots.Keys.All(slots.ContainsKey);
  }
  public string[] ChangedSince(CareerSnapshot before){
   if(!Reliable||before==null||!before.Reliable)return new string[0];
   return slots.Keys.Where(k=>before.slots.ContainsKey(k)&&slots[k]!=before.slots[k])
                    .OrderBy(k=>k,StringComparer.Ordinal).ToArray();
  }
  static void Require(bool ok){if(!ok)throw new InvalidDataException();}
  static void Ordinary(string path,bool directory){
   var flags=File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Device);
   Require(flags==(directory?FileAttributes.Directory:0));
  }
  static CareerSnapshot Scan(string runDir){
   Require(!String.IsNullOrEmpty(runDir)&&runDir.Length<=240&&Regex.IsMatch(runDir,@"^[A-Za-z]:[\\/]")&&runDir.IndexOf(':',2)<0);
   var root=new DirectoryInfo(Path.Combine(runDir,"_SaveData","PPSA34063"));
   Require(new DriveInfo(root.Root.FullName).DriveType!=DriveType.Network);
   var chain=new Stack<string>();
   for(var d=root;d!=null;d=d.Parent)chain.Push(d.FullName);
   foreach(string path in chain)Ordinary(path,true);
   var result=new CareerSnapshot();
   int entries=0;
   long budget=128*MiB;
   foreach(var slot in root.EnumerateDirectories()){
    Require(++entries<=256);
    if(!Regex.IsMatch(slot.Name,@"\ABeAPro[0-9]{1,3}\z"))continue;
    Require(result.Count<32);
    Ordinary(slot.FullName,true);
    result.slots.Add(slot.Name,ReadSlot(slot,ref budget));
   }
   return result;
  }
  public static CareerSnapshot Capture(string runDir){
   try{
    // Let the game keep write access. Discard the whole comparison if the
    // directory or any logical payload changes during the two reads.
    var first=Scan(runDir);
    var second=Scan(runDir);
    if(first.Count==second.Count&&first.slots.All(pair=>second.slots.Contains(pair))){
     first.Reliable=true;
     return first;
    }
   }catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
    catch(ArgumentException){}catch(NotSupportedException){}catch(System.Security.SecurityException){}
    catch(CryptographicException){}
   return new CareerSnapshot();
  }

  struct Extent {public long Start,End;}
  // INDEX contains 48-byte headers followed by 32-byte extents. Header
  // order and physical offsets can change even when a career is unchanged.
  static List<Extent> ParseIndex(byte[] index,string slot,long length){
   var names=new HashSet<string>(StringComparer.Ordinal){slot,"__SaveLoadFileInfo","__SaveloadVer","__SaveLoadMetaData"};
   var all=new List<Extent>();
   var career=new List<Extent>();
   int pos=0;
   while(pos<index.Length){
    Require(index.Length-pos>=48);
    string name=Encoding.ASCII.GetString(index,pos,32).TrimEnd('\0');
    Require(names.Remove(name));
    long count=BitConverter.ToInt64(index,pos+32),size=BitConverter.ToInt64(index,pos+40);
    pos+=48;
    Require(count>0&&count<=(index.Length-pos)/32&&size>0&&size<=length);
    for(int i=0;i<count;i++,pos+=32){
     var part=new Extent{Start=BitConverter.ToInt64(index,pos),End=BitConverter.ToInt64(index,pos+8)};
     Require(part.Start>=0&&part.Start<part.End&&part.End<=length);
     size-=part.End-part.Start;
     all.Add(part);
     if(name==slot)career.Add(part);
    }
    Require(size==0);
   }
   Require(names.Count==0);
   long end=0;
   foreach(var part in all.OrderBy(e=>e.Start)){Require(part.Start>=end);end=part.End;}
   return career;
  }
  static FileStream Open(DirectoryInfo slot,string name){
   string path=Path.Combine(slot.FullName,name);
   Ordinary(path,false);
   return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
  }
  static string ReadSlot(DirectoryInfo slot,ref long budget){
   using(var reader=new BinaryReader(Open(slot,"INDEX")))
   using(var data=Open(slot,"DATA"))
   using(var hash=SHA256.Create()){
    long length=data.Length,size=reader.BaseStream.Length;
    Require(size>=320&&size<=65536&&length>0&&length<=16*MiB&&length<=budget);
    budget-=length;
    byte[] index=reader.ReadBytes((int)size);
    Require(index.Length==size);
    var buffer=new byte[65536];
    foreach(var part in ParseIndex(index,slot.Name,length)){
     data.Position=part.Start;
     while(data.Position<part.End){
      int n=data.Read(buffer,0,(int)Math.Min(part.End-data.Position,buffer.Length));
      Require(n>0);
      hash.TransformBlock(buffer,0,n,buffer,0);
     }
    }
    hash.TransformFinalBlock(buffer,0,0);
    Require(data.Length==length&&reader.BaseStream.Length==size);
    return Convert.ToBase64String(hash.Hash);
   }
  }
 }
}
