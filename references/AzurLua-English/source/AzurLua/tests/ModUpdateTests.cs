using System;using System.IO;using System.IO.Compression;using System.Linq;using System.Text;using System.Collections.Generic;using System.Security.Cryptography;using System.Web.Script.Serialization;using AzLua;
class ModUpdateTests {
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Fails(Action work,string message){try{work();}catch{return;}throw new Exception(message);}
 static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
 static byte[] Zip(string version,string extra=null,string deps="",bool enabled=false){using(var ms=new MemoryStream()){
  using(var zip=new ZipArchive(ms,ZipArchiveMode.Create,true)){
   foreach(var pair in new Dictionary<string,string>{{"test.mod/mod.ini","[mod]\napi=azlua1\nid=test.mod\nversion="+version+"\nentry=main.lua\ndepends="+deps+"\nenabled="+(enabled?"true":"false")+"\n"},{"test.mod/main.lua","-- "+version+"\nreturn {}"}})using(var w=new StreamWriter(zip.CreateEntry(pair.Key).Open()))w.Write(pair.Value);
   if(extra!=null)using(var w=new StreamWriter(zip.CreateEntry(extra).Open()))w.Write("new default");
  }return ms.ToArray();
 }}
 static ModCatalog Service(string root,string version,byte[] data,Func<Store,ModUpdateRuntime> hooks=null,byte[] returned=null){
  var doc=new CatalogDocument{schema=1,mods=new[]{new CatalogEntry{id="test.mod",name="Test",version=version,author="horizon8964",description="fixture",tags=new[]{"test"},repository="AzurLua-Test",url="https://github.com/horizon8964/AzurLua-Test/releases/download/v"+version+"/test.mod-"+version+".zip",sha256=Hash(data)}}};
  string raw=Json.Serialize(doc);Directory.CreateDirectory(Path.Combine(root,"catalog"));File.WriteAllText(Path.Combine(root,"catalog","mods.json"),raw,Encoding.UTF8);
  return new ModCatalog(root,(uri,limit)=>uri.Host=="raw.githubusercontent.com"?Encoding.UTF8.GetBytes(raw):(returned??data),hooks);
 }
 static Store Seed(string root,bool enabled=true,string version="1.0.0"){
  Directory.CreateDirectory(root);string old=Path.Combine(root,"old.zip");File.WriteAllBytes(old,Zip(version));
  var store=new Store(root);var mod=store.Import(old);store.SetEnabled(mod,enabled,store.Scan(new List<string>()));
  Directory.CreateDirectory(Path.Combine(root,"config"));File.WriteAllText(Path.Combine(root,"config","test.mod.ini"),"player preference");
  File.WriteAllText(Path.Combine(mod.Directory,"user.ini"),"custom local preference");File.WriteAllText(Path.Combine(mod.Directory,"obsolete.lua"),"old code");
  return store;
 }
 static Mod Only(Store store){return store.Scan(new List<string>()).Single(m=>m.Id=="test.mod");}
 static ModUpdateRuntime Offline(Store store){return new ModUpdateRuntime(store){Running=()=>false};}
 static void AddConsumer(Store store,string id,string dependency){
  string path=Path.Combine(store.ModsPath,id);Directory.CreateDirectory(path);File.WriteAllText(Path.Combine(path,"mod.ini"),"[mod]\napi=azlua1\nid="+id+"\nentry=main.lua\ndepends="+dependency+"\nenabled=true\n");File.WriteAllText(Path.Combine(path,"main.lua"),"return {}");store.Config.Enabled[id]=true;store.Save();
 }
 static ModUpdateRuntime Live(Store store,List<string> events,bool stopFailure=false){
  var previous=new Dictionary<string,string>();var hooks=new ModUpdateRuntime(store){Running=()=>true,Delay=ms=>{},TimeoutMs=15};
  hooks.Status=()=>{
   var mods=store.Scan(new List<string>()).Select(mod=>{
    string request=store.Requested(mod.Id);string before;
    if(previous.TryGetValue(mod.Id,out before)&&before!=request)events.Add(mod.Id+"="+request);
    previous[mod.Id]=request;
    return new ModStatus{id=mod.Id,state=request=="0"&&!stopFailure?"disabled":"active"};
   }).ToArray();return new RuntimeStatus{schema=1,pid=123,runtime="ready",mods=mods};
  };
  hooks.Move=(a,b)=>{
   foreach(var mod in store.Scan(new List<string>()))if(mod.Id=="test.mod"||mod.Id.StartsWith("child"))Check(store.Requested(mod.Id)=="0","Code replaced before all dependents stopped");
   Directory.Move(a,b);
  };return hooks;
 }
 static int Main(string[] args){try{Run(Path.GetFullPath(args[0]));return 0;}catch(Exception e){Directory.CreateDirectory(args[0]);File.WriteAllText(Path.Combine(args[0],"error.txt"),e.ToString());Console.Error.WriteLine(e);return 1;}}
 static void Run(string parent){
  Directory.CreateDirectory(parent);
  Check(ModVersions.Newer("1.10.0","1.9.9")&&!ModVersions.Newer("1.0.0","2.0.0"),"Numeric version comparison failed");
  Check(ModVersions.Newer("1.0.0","1.0.0-rc.2")&&ModVersions.Newer("1.0.0-rc.10","1.0.0-rc.2")&&!ModVersions.Newer("1.0.0-rc.1","1.0.0"),"Prerelease comparison failed");
  Check(!ModVersions.Newer("1.0.0+build.2","1.0.0+build.1")&&!ModVersions.Newer("1.0.0","unknown"),"Metadata/unknown version comparison failed");
  foreach(bool active in new[]{false,true}){
   string root=Path.Combine(parent,"offline-"+active);var store=Seed(root,active);byte[] preferences=File.ReadAllBytes(Path.Combine(root,"settings.json"));
   var service=Service(root,"1.1.0",Zip("1.1.0","test.mod/user.ini"),Offline);Check(service.Get(false).mods.Single().updateAvailable,"Update status missing");
   var update=service.Update("test.mod");var current=Only(new Store(root));
   Check(current.Version=="1.1.0"&&current.Enabled==active,"Version/enabled state not preserved");
   Check(File.ReadAllBytes(Path.Combine(root,"settings.json")).SequenceEqual(preferences),"Existing preferences changed");
   Check(File.ReadAllText(Path.Combine(root,"config","test.mod.ini"))=="player preference"&&File.ReadAllText(Path.Combine(current.Directory,"user.ini"))=="custom local preference","User config was overwritten");
   Check(!File.Exists(Path.Combine(current.Directory,"obsolete.lua"))&&File.Exists(Path.Combine(update.backup,"previous","obsolete.lua")),"Old code not replaced/backed up");
   Check(!service.Get(false).mods.Single().updateAvailable,"Up-to-date status not cleared");
   Fails(()=>service.Update("test.mod"),"Same version overwrite accepted");
  }
  {
   string root=Path.Combine(parent,"ahead");Seed(root,true,"2.0.0");var service=Service(root,"1.1.0",Zip("1.1.0"),Offline);
   Check(!service.Get(false).mods.Single().updateAvailable,"Local newer build offered a downgrade");Fails(()=>service.Update("test.mod"),"Downgrade accepted");
  }
  foreach(string kind in new[]{"hash","traversal","identity","dependency","locked","move-failure","stop-failure","disconnected","session-change"}){
   string root=Path.Combine(parent,kind);var store=Seed(root);byte[] settings=File.ReadAllBytes(Path.Combine(root,"settings.json"));string source=File.ReadAllText(Path.Combine(Only(store).Directory,"main.lua"));
   byte[] zip=kind=="traversal"?Zip("1.1.0","../outside.lua"):kind=="identity"?Zip("2.0.0"):kind=="dependency"?Zip("1.1.0",null,"missing.mod"):Zip("1.1.0");
   Func<Store,ModUpdateRuntime> hooks=Offline;
   if(kind=="move-failure")hooks=s=>new ModUpdateRuntime(s){Running=()=>false,Move=(a,b)=>{if(a.Contains(".update-"))throw new IOException("Injected move failure");Directory.Move(a,b);}};
   if(kind=="stop-failure")hooks=s=>Live(s,new List<string>(),true);
   if(kind=="disconnected")hooks=s=>new ModUpdateRuntime(s){Running=()=>true,Status=()=>null};
   if(kind=="session-change")hooks=s=>{int n=0;return new ModUpdateRuntime(s){Running=()=>true,Delay=ms=>{},Status=()=>new RuntimeStatus{schema=1,runtime="ready",pid=++n==1?123:456,mods=new[]{new ModStatus{id="test.mod",state="disabled"}}}};};
   var service=Service(root,"1.1.0",zip,hooks,kind=="hash"?Zip("9.0.0"):null);
   if(kind=="locked")using(store.LockModChanges()){
    var mod=Only(store);Fails(()=>store.SetEnabled(mod,false,new[]{mod}),"Concurrent toggle accepted");Check(mod.Enabled&&store.Config.Enabled[mod.Id],"Rejected toggle polluted preferences");Fails(()=>service.Update("test.mod"),"Concurrent update accepted");
   }else Fails(()=>service.Update("test.mod"),kind+" did not fail");
   var current=Only(new Store(root));Check(current.Version=="1.0.0"&&File.ReadAllText(Path.Combine(current.Directory,"main.lua"))==source,kind+" replaced original source");
   Check(File.ReadAllBytes(Path.Combine(root,"settings.json")).SequenceEqual(settings)&&new Store(root).Requested("test.mod")=="1",kind+" lost preferences/enable request");
  }
  {
   string root=Path.Combine(parent,"live-dependents");var store=Seed(root);AddConsumer(store,"child.one","test.mod");AddConsumer(store,"child.two","child.one");
   var events=new List<string>();var service=Service(root,"1.1.0",Zip("1.1.0"),s=>Live(s,events));var result=service.Update("test.mod");
   Check(Only(new Store(root)).Version=="1.1.0","Live update did not commit");
   foreach(var id in new[]{"test.mod","child.one","child.two"})Check(store.Requested(id)=="1","Dependent flag not resumed: "+id);
   Check(events.IndexOf("child.two=0")<events.IndexOf("child.one=0")&&events.IndexOf("child.one=0")<events.IndexOf("test.mod=0"),"Dependency stop order incorrect");
   Check(Directory.Exists(Path.Combine(result.backup,"previous")),"Live update backup missing");
  }
  {
   string root=Path.Combine(parent,"legacy-default");var store=Seed(root);store.Config.Enabled.Remove("test.mod");store.Save();
   string manifest=Path.Combine(Only(store).Directory,"mod.ini");File.WriteAllText(manifest,File.ReadAllText(manifest).Replace("enabled=false","enabled=true"));
   var service=Service(root,"1.1.0",Zip("1.1.0"),Offline);service.Update("test.mod");
   Check(Only(new Store(root)).Enabled&&store.Requested("test.mod")=="1","Legacy enabled default lost when new package defaults off");
  }
  File.WriteAllText(Path.Combine(parent,"proof.txt"),"PASS version ordering; enabled/disabled updates; prefs and sidecars; backups; same/newer version guard; hash/path/ID/dependency rejection; concurrent toggles; file rollback; stop timeout; disconnected/restarted runtime; dependent stop/resume; legacy enabled defaults");
  Console.WriteLine(File.ReadAllText(Path.Combine(parent,"proof.txt")));
 }
}
