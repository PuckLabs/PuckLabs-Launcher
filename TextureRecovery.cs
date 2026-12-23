using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Rink {
// The manifest holds offsets and fingerprints only. No texture content is embedded.
// Each candidate uses an existing descriptor of the same class and fields
// present in a readable bundle header from the supplied local game.
public static class TextureRecovery {
 static string Hex(byte[] value,int offset,int size){
  return BitConverter.ToString(value,offset,size).Replace("-","").ToLowerInvariant();
 }
 static string Digest(byte[] bytes){
  using(var sha=SHA1.Create())return Hex(sha.ComputeHash(bytes),0,20);
 }
 static byte[] Read(string root,string relative,long offset,int size){
  if(offset<0||size<=0||size>1048576||(!relative.StartsWith("Patch/")&&!relative.StartsWith("Data/"))||
     relative.Contains("..")||relative.Contains(":")||relative.Contains("\\"))throw new InvalidDataException("Riferimento CAS invalido.");
  using(var input=File.OpenRead(Path.Combine(root,relative))){
   if(offset>input.Length-size)throw new EndOfStreamException();
   input.Position=offset;var data=new byte[size];int pos=0;
   while(pos<size){
    int n=input.Read(data,pos,size-pos);if(n==0)throw new EndOfStreamException();
    pos+=n;
   }
   return data;
  }
 }
 static byte[] FromLocal(string game,string[] row){
  if(row.Length!=15)throw new InvalidDataException("Indice texture non valido.");
  var header=Read(game,row[5],long.Parse(row[6]),int.Parse(row[7]));
  int sha=int.Parse(row[8]),guid=int.Parse(row[9]),meta=int.Parse(row[10]);
  if(Hex(header,sha,20)!=row[11])return null;
  var body=Read(game,row[2],long.Parse(row[3]),192);
  if(Digest(body)!=row[4])return null;
  if(row[12]!="-"){
   var related=Read(game,row[12],long.Parse(row[13]),192);
   if(Digest(related)!=row[14])return null;
   Buffer.BlockCopy(related,34,body,34,4);
  }
  Buffer.BlockCopy(header,guid,body,48,16);
  Buffer.BlockCopy(header,meta,body,128,8);
  return Digest(body)==row[11]?body:null;
 }
 public static IEnumerable<Tuple<string,long,byte[]>> Items(string game){
  var expected=Core.Resource("cas-map.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)
   .Select(line=>line.Split('\t')).Where(r=>r[2]=="192"&&r[4]!="-").ToDictionary(r=>r[0]+"|"+r[1],r=>r[4]);
  foreach(var line in Core.Resource("textures.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
   var r=line.Split('\t');string digest;
   if(r.Length!=15||!expected.TryGetValue(r[0]+"|"+r[1],out digest)||digest!=r[11])throw new InvalidDataException("Riferimento non presente nel catalogo.");
   byte[] body;
   try{body=FromLocal(game,r);}
   catch(IOException){continue;}
   catch(UnauthorizedAccessException){continue;}
   if(body!=null)yield return Tuple.Create(r[0],long.Parse(r[1]),body);
  }
 }
}
}