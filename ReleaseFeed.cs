using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Rink {
 public sealed class UpdateRelease {
  public readonly string Version,Url,Hash;
  public readonly long Size;
  internal UpdateRelease(string version,string url,string hash,long size){
   Version=version;Url=url;Hash=hash;Size=size;
  }
 }

 // Discovery and verified download only. No installation or process launch.
 public static class ReleaseFeed {
  const string Api="https://api.github.com/repos/PuckLabs/PuckLabs-Launcher/releases?per_page=30";
  const string Downloads="https://github.com/PuckLabs/PuckLabs-Launcher/releases/download/";
  const int MaxFeed=2*1024*1024,MinZip=64*1024,MaxZip=16*1024*1024;
  const string Part=@"(0|[1-9][0-9]{0,8})";
  static readonly Regex Semver=new Regex(@"\A"+Part+@"\."+Part+@"\."+Part+@"(?:-rc\."+Part+@")?\z");
  static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
  public static string Current {
   get{
    var attr=(AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
     typeof(ReleaseFeed).Assembly,typeof(AssemblyInformationalVersionAttribute));
    return attr.InformationalVersion;
   }
  }
  public static string Display {
   get{return Current.EndsWith(".0",StringComparison.Ordinal)&&!Current.Contains("-")?Current.Substring(0,Current.Length-2):Current;}
  }
  static void Require(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
  // The fourth component compares RC numbers numerically. A final version
  // follows all RCs with the same major, minor and patch.
  static Version Order(string value){
   var m=Semver.Match(value??"");
   if(!m.Success)return null;
   return new Version(int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture),
                      int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture),
                      int.Parse(m.Groups[3].Value,CultureInfo.InvariantCulture),
                      m.Groups[4].Success?int.Parse(m.Groups[4].Value,CultureInfo.InvariantCulture):int.MaxValue);
  }
  static string Name(string version){return "PuckLabs-"+version+"-win-x64.zip";}
  static string Address(string version){return Downloads+"v"+version+"/"+Name(version);}
  static object Field(IDictionary<string,object> record,string key){
   object v;
   if(record==null||!record.TryGetValue(key,out v))throw new InvalidDataException("Missing release field: "+key);
   return v;
  }
  static bool Flag(IDictionary<string,object> record,string key){
   object value=Field(record,key);
   Require(value is bool,"Invalid release flag: "+key);
   return (bool)value;
  }
  static UpdateRelease Asset(IDictionary<string,object> release,string version){
   var assets=Field(release,"assets") as IList;
   Require(assets!=null&&assets.Count<=100,"Invalid release asset list.");
   UpdateRelease result=null;
   foreach(object item in assets){
    var row=item as IDictionary<string,object>;
    string name=Field(row,"name") as string;
    if(!String.Equals(name,Name(version),StringComparison.OrdinalIgnoreCase))continue;
    Require(name==Name(version)&&result==null,"Ambiguous Windows archive.");
    Require(!row.ContainsKey("state")||row["state"] as string=="uploaded","Archive is not ready.");
    string url=Field(row,"browser_download_url") as string;
    Require(url==Address(version),"Unexpected archive URL.");
    string digest=Field(row,"digest") as string;
    Require(digest!=null&&Regex.IsMatch(digest,@"\Asha256:[0-9a-fA-F]{64}\z"),"Invalid release digest.");
    object raw=Field(row,"size");
    Require(raw is int||raw is long,"Invalid release size.");
    long size=Convert.ToInt64(raw,CultureInfo.InvariantCulture);
    Require(size>=MinZip&&size<=MaxZip,"Unexpected release size.");
    result=new UpdateRelease(version,url,digest.Substring(7).ToLowerInvariant(),size);
   }
   Require(result!=null,"Missing Windows archive.");
   return result;
  }
  public static UpdateRelease Select(string json,string current){
   var installed=Order(current);
   Require(installed!=null,"Invalid installed version.");
   Require(!String.IsNullOrEmpty(json)&&json.Length<=MaxFeed,"Invalid release feed size.");
   IList releases;
   try{
    var js=new JavaScriptSerializer{MaxJsonLength=MaxFeed,RecursionLimit=20};
    releases=js.DeserializeObject(json) as IList;
   }catch(ArgumentException e){throw new InvalidDataException("Malformed release feed.",e);}
   catch(InvalidOperationException e){throw new InvalidDataException("Invalid release feed.",e);}
   Require(releases!=null&&releases.Count<=30,"Invalid release list.");
   Version highest=installed;
   var versions=new HashSet<Version>();
   IDictionary<string,object> best=null;
   string version=null;
   foreach(object item in releases){
    var row=item as IDictionary<string,object>;
    if(Flag(row,"draft"))continue;
    string tag=Field(row,"tag_name") as string;
    if(String.IsNullOrEmpty(tag)||tag[0]!='v')continue;
    var candidate=Order(tag.Substring(1));
    if(candidate==null||candidate<=installed)continue;
    bool rc=candidate.Revision!=int.MaxValue;
    if(rc&&installed.Revision==int.MaxValue)continue;
    Require(Flag(row,"prerelease")==rc,"Release channel does not match the tag.");
    Require(versions.Add(candidate),"Duplicate release version.");
    if(candidate<highest)continue;
    best=row;version=tag.Substring(1);highest=candidate;
   }
   // Never silently downgrade when the newest eligible release is incomplete.
   return best==null?null:Asset(best,version);
  }

  static byte[] Read(Stream source,int limit,int expected){
   var buffer=new byte[32768];
   using(var output=new MemoryStream(expected>0?expected:buffer.Length)){
    int n;
    while((n=source.Read(buffer,0,buffer.Length))>0){
     Require(output.Length+n<=limit,"Release response too large.");
     output.Write(buffer,0,n);
    }
    Require(expected<0||output.Length==expected,"Incomplete release archive.");
    return output.ToArray();
   }
  }
  static byte[] Request(Uri uri,int expected){
   bool api=expected<0;
   int limit=api?MaxFeed:expected;
   for(int step=0;step<2;step++){
    var req=(HttpWebRequest)WebRequest.Create(uri);
    req.UserAgent="PuckLabs/"+Current;
    req.Accept=api?"application/vnd.github+json":"application/octet-stream";
    req.UseDefaultCredentials=false;req.AllowAutoRedirect=false;
    req.AutomaticDecompression=DecompressionMethods.None;
    req.Timeout=req.ReadWriteTimeout=api?10000:30000;
    req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
    using(var timer=new Timer(_=>req.Abort(),null,api?15000:60000,Timeout.Infinite))
    using(var resp=(HttpWebResponse)req.GetResponse()){
     int status=(int)resp.StatusCode;
     if(!api&&step==0&&(status==301||status==302||status==303||status==307||status==308)){
      Uri next;
      Require(Uri.TryCreate(resp.Headers["Location"],UriKind.Absolute,out next)&&
       next.Scheme==Uri.UriSchemeHttps&&next.IsDefaultPort&&next.UserInfo.Length==0&&next.Fragment.Length==0&&
       next.IdnHost=="release-assets.githubusercontent.com","Unexpected release redirect.");
      uri=next;
      continue;
     }
     Require(status==200&&(resp.ContentLength<0||(api?resp.ContentLength<=limit:resp.ContentLength==expected)),
      "Unexpected release response.");
     using(var stream=resp.GetResponseStream())return Read(stream,limit,expected);
    }
   }
   throw new IOException("Unexpected release redirect.");
  }
  static readonly object NetworkGate=new object();
  static byte[] Fetch(string address,int expected){
   lock(NetworkGate){
    // Older Framework defaults can omit TLS 1.2. Leave OS defaults intact.
    var previous=ServicePointManager.SecurityProtocol;
    bool legacy=(int)previous!=0&&(previous&SecurityProtocolType.Tls12)==0;
    if(legacy)ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
    try{return Request(new Uri(address),expected);}
    finally{
     if(legacy&&ServicePointManager.SecurityProtocol==SecurityProtocolType.Tls12)
      ServicePointManager.SecurityProtocol=previous;
    }
   }
  }
  public static UpdateRelease Latest(){return Select(Utf8.GetString(Fetch(Api,-1)),Current);}

  static string Destination(string path){
   Require(!String.IsNullOrEmpty(path)&&path.Length<260&&Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")&&
    path.IndexOf(':',2)<0&&path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase),"Expected a local ZIP path.");
   var drive=new DriveInfo(path.Substring(0,2)+"\\");
   Require(drive.DriveType==DriveType.Fixed||drive.DriveType==DriveType.Removable||drive.DriveType==DriveType.Ram,
    "Expected a local drive.");
   string full=Path.GetFullPath(path);
   string parent=drive.RootDirectory.FullName;
   Require(full.StartsWith(parent,StringComparison.OrdinalIgnoreCase),"Invalid archive path.");
   string[] parts=full.Substring(parent.Length).Split('\\');
   for(int i=0;i<parts.Length;i++){
    Require(!Regex.IsMatch(parts[i],@"\A(?:CON|NUL|AUX|PRN|COM[1-9]|LPT[1-9])(?:\.|\z)",
     RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),"Invalid local path component.");
    if(i==parts.Length-1)break;
    parent=Path.Combine(parent,parts[i]);
    var type=File.GetAttributes(parent)&(FileAttributes.Directory|FileAttributes.ReparsePoint);
    Require(type==FileAttributes.Directory,"Invalid archive directory.");
   }
   Require(!File.Exists(full)&&!Directory.Exists(full),"Archive destination already exists.");
   return full;
  }
  public static void Download(UpdateRelease release,string newZipPath){
   Require(release!=null&&Order(release.Version)!=null&&release.Url==Address(release.Version)&&
    release.Size>=MinZip&&release.Size<=MaxZip&&Regex.IsMatch(release.Hash??"",@"\A[0-9a-f]{64}\z"),
    "Invalid release metadata.");
   string path=Destination(newZipPath);
   byte[] zip=Fetch(release.Url,(int)release.Size);
   using(var sha=SHA256.Create()){
    var hash=BitConverter.ToString(sha.ComputeHash(zip)).Replace("-","").ToLowerInvariant();
    Require(hash==release.Hash,"Archive SHA-256 mismatch.");
   }
   Require(zip[0]==80&&zip[1]==75&&zip[2]==3&&zip[3]==4,"Invalid ZIP signature.");
   bool created=false;
   try{
    using(var file=new FileStream(Destination(path),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created=true;
     file.Write(zip,0,zip.Length);
    }
   }catch{
    if(created)File.Delete(path);
    throw;
   }
  }
 }
}
