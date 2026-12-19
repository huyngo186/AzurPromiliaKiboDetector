using System;using System.IO;using System.Linq;using System.Text;using System.Net;using System.Text.RegularExpressions;using System.Security.Cryptography;using System.Collections.Generic;using System.IO.Compression;using System.Web.Script.Serialization;using System.Diagnostics;
namespace AzLua {
 public class CatalogEntry {public string id,name,version,author,description,repository,url,sha256;public string[] tags;public bool installed,updateAvailable;public string installedVersion;public string Readme{get{return "https://github.com/horizon8964/"+repository+"#readme";}}}
 public class CatalogDocument {public int schema;public CatalogEntry[] mods;}
 public class CatalogResult {public bool ok=true;public string source,message;public CatalogEntry[] mods;}
 public class ModCatalog {
  const string Index="https://raw.githubusercontent.com/horizon8964/AzurLua/main/catalog/mods.json";
  readonly string root;readonly Func<Uri,int,byte[]> fetch;readonly Func<Store,ModUpdateRuntime> updateRuntime;static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=262144};
  public ModCatalog(string runtime):this(runtime,Network){}
  internal ModCatalog(string runtime,Func<Uri,int,byte[]> transport):this(runtime,transport,null){}
  internal ModCatalog(string runtime,Func<Uri,int,byte[]> transport,Func<Store,ModUpdateRuntime> hooks){root=Path.GetFullPath(runtime);fetch=transport;updateRuntime=hooks;}
  static bool AllowedHost(Uri u){return u.Scheme=="https"&&(u.Host=="github.com"||u.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase));}
  static byte[] Network(Uri uri,int limit){
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;var clock=Stopwatch.StartNew();
   for(int redirects=0;redirects<6;redirects++){
    if(!AllowedHost(uri))throw new Exception("Unsupported download host.");var request=(HttpWebRequest)WebRequest.Create(uri);request.UserAgent="AzurLua-ModCatalog/0.2.17";request.Timeout=15000;request.ReadWriteTimeout=15000;request.AllowAutoRedirect=false;
    HttpWebResponse received;try{received=(HttpWebResponse)request.GetResponse();}catch(WebException e){if(e.Response!=null)e.Response.Close();throw new Exception("下载请求失败："+uri.Host+uri.AbsolutePath+" · "+e.Message);}
    using(var response=received){
     int status=(int)response.StatusCode;if(status>=300&&status<400){uri=new Uri(uri,response.Headers["Location"]);continue;}
     if(response.ContentLength>limit)throw new Exception("Download exceeds size limit.");using(var input=response.GetResponseStream())using(var output=new MemoryStream()){var buffer=new byte[16384];int count;while((count=input.Read(buffer,0,buffer.Length))>0){if(output.Length+count>limit||clock.Elapsed.TotalSeconds>45)throw new Exception("Download exceeded size/time limit.");output.Write(buffer,0,count);}return output.ToArray();}
    }
   }throw new Exception("Too many download redirects.");
  }
  public static CatalogDocument Validate(string text){
   if(text.Length>262144)throw new Exception("Catalog is too large.");var doc=Json.Deserialize<CatalogDocument>(text);if(doc==null||doc.schema!=1||doc.mods==null||doc.mods.Length>128)throw new Exception("Unsupported mod catalog.");var ids=new HashSet<string>();
   foreach(var e in doc.mods){if(e==null||!Regex.IsMatch(e.id??"",@"^[a-z0-9][a-z0-9._-]{0,95}$")||!ids.Add(e.id)||!Regex.IsMatch(e.repository??"",@"^AzurLua-[A-Za-z0-9-]+$")||!Regex.IsMatch(e.version??"",@"^\d+\.\d+\.\d+(?:[-+][A-Za-z0-9._-]+)?$")||!Regex.IsMatch(e.sha256??"",@"^[a-f0-9]{64}$"))throw new Exception("Invalid mod catalog entry.");
    string expected="https://github.com/horizon8964/"+e.repository+"/releases/download/v"+e.version+"/"+e.id+"-"+e.version+".zip";if(e.url!=expected)throw new Exception("Unexpected mod release URL.");if(String.IsNullOrWhiteSpace(e.name)||e.name.Length>160||(e.author??"").Length>96||(e.description??"").Length>2000||e.tags==null||e.tags.Length>12||e.tags.Any(t=>t==null||t.Length>40))throw new Exception("Invalid catalog text.");
   }return doc;
  }
  string Local(string relative){return Store.Local(root,relative);}
  public CatalogResult Get(bool refresh){
   CatalogDocument document=null;string source="bundled",message="";string cache=Local("catalog-cache.json");
   if(refresh){try{string raw=Encoding.UTF8.GetString(fetch(new Uri(Index),262144));document=Validate(raw);Store.Write(cache,raw,new UTF8Encoding(false));source="online";}catch(Exception e){message="联网失败，显示本地目录："+e.Message;}}
   if(document==null&&File.Exists(cache)){try{document=Validate(File.ReadAllText(cache,Encoding.UTF8));source="cached";}catch{}}
   if(document==null)document=Validate(File.ReadAllText(Local("catalog/mods.json"),Encoding.UTF8));
   var installed=new Store(root).Scan(new List<string>()).ToDictionary(m=>m.Id);
   foreach(var e in document.mods){Mod mod;e.installed=installed.TryGetValue(e.id,out mod);e.installedVersion=e.installed?mod.Version:null;e.updateAvailable=e.installed&&ModVersions.Newer(e.version,e.installedVersion);}
   return new CatalogResult{source=source,message=message,mods=document.mods};
  }
  static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  public Mod Install(string id){
   using(var guard=new FileStream(Local(".catalog.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
    var entry=Get(false).mods.SingleOrDefault(m=>m.id==id);if(entry==null)throw new Exception("模组不在下载目录中。");if(entry.installed)throw new Exception("模组已安装；现有版本和配置已保留。");
    byte[] bytes=Download(entry);
    string temp=Local(".download-"+Guid.NewGuid().ToString("N")+".zip");try{File.WriteAllBytes(temp,bytes);return new Store(root).Import(temp);}finally{if(File.Exists(temp))File.Delete(temp);}
   }
  }
  public ModUpdateResult Update(string id){
   using(var guard=new FileStream(Local(".catalog.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
    var entry=Get(false).mods.SingleOrDefault(m=>m.id==id);
    if(entry==null||!entry.installed)throw new Exception("请先安装此模组。");
    if(!entry.updateAvailable)throw new Exception("已安装相同或更高版本，无需更新。");
    byte[] bytes=Download(entry);string temp=Local(".download-"+Guid.NewGuid().ToString("N")+".zip");
    try{File.WriteAllBytes(temp,bytes);var store=new Store(root);return new ModUpdater(store,updateRuntime==null?null:updateRuntime(store)).Update(temp,id,entry.installedVersion,entry.version);}
    finally{if(File.Exists(temp))File.Delete(temp);}
   }
  }
  byte[] Download(CatalogEntry entry){
    byte[] bytes=fetch(new Uri(entry.url),32*1024*1024);if(bytes.Length>32*1024*1024||Hash(bytes)!=entry.sha256)throw new Exception("下载校验失败，原有模组未修改。");
    using(var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
     if(zip.Entries.Count>10000)throw new Exception("Too many ZIP entries.");long total=0;
     foreach(var file in zip.Entries){total+=file.Length;if(total>128L*1024*1024)throw new Exception("Expanded ZIP exceeds size limit.");if(file.FullName.EndsWith("/"))continue;string extension=Path.GetExtension(file.FullName).ToLowerInvariant();string name=Path.GetFileName(file.FullName);if(!new[]{".lua",".ini",".md",".txt"}.Contains(extension)&&name!="LICENSE"&&name!="LICENSE.AzurLua"&&name!="config.ui.json")throw new Exception("Unexpected file in mod download.");}
     var manifests=zip.Entries.Where(f=>Path.GetFileName(f.FullName)=="mod.ini").ToArray();if(manifests.Length!=1||manifests[0].Length>16384)throw new Exception("Invalid mod manifest.");string text;using(var reader=new StreamReader(manifests[0].Open(),Encoding.UTF8,true))text=reader.ReadToEnd();var values=new Dictionary<string,string>();foreach(string raw in text.Split('\n')){string line=raw.Trim();if(line.Length==0||line.StartsWith(";")||line.StartsWith("#")||line=="[mod]")continue;int at=line.IndexOf('=');if(at<1||values.ContainsKey(line.Substring(0,at).Trim()))throw new Exception("Invalid mod manifest.");values.Add(line.Substring(0,at).Trim(),line.Substring(at+1).Trim());}
     string prefix=manifests[0].FullName.Substring(0,manifests[0].FullName.Length-"mod.ini".Length);var descriptors=zip.Entries.Where(f=>Path.GetFileName(f.FullName)=="config.ui.json").ToArray();if(descriptors.Length>1)throw new Exception("Duplicate configuration UI descriptor.");foreach(var descriptor in descriptors){if(descriptor.FullName!=prefix+"config.ui.json"||descriptor.Length>65536)throw new Exception("Invalid configuration UI location/size.");using(var reader=new StreamReader(descriptor.Open(),new UTF8Encoding(false,true),true))ModUi.Parse(reader.ReadToEnd());}
     if(!values.ContainsKey("id")||!values.ContainsKey("version")||values["id"]!=entry.id||values["version"]!=entry.version)throw new Exception("Downloaded module ID/version does not match the catalog.");
    }
    return bytes;
  }
 }
}
