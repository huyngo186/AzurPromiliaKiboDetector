using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace AzLua {
 public class ModUpdateResult {public bool ok=true;public string id,version,backup;}
 internal sealed class ModUpdateRuntime {
  internal Func<bool> Running;internal Func<RuntimeStatus> Status;internal Action<int> Delay;
  internal Action<string,string> Move=Directory.Move;internal int TimeoutMs=8000;
  internal ModUpdateRuntime(Store store){Running=store.GameRunning;Status=store.LiveStatus;Delay=Thread.Sleep;}
 }
 public static class ModVersions {
  static bool Parse(string text,out Version core,out string[] prerelease){
   core=null;prerelease=null;if(text==null||text.Length>128)return false;
   var m=Regex.Match(text,@"^(\d+\.\d+\.\d+)(?:-([0-9A-Za-z.-]+))?(?:\+([0-9A-Za-z.-]+))?$");
   if(!m.Success||!Version.TryParse(m.Groups[1].Value,out core))return false;
   prerelease=m.Groups[2].Success?m.Groups[2].Value.Split('.'):new string[0];return prerelease.All(x=>x.Length>0);
  }
  public static bool Newer(string candidate,string installed){
   Version a,b;string[] ap,bp;if(!Parse(candidate,out a,out ap)||!Parse(installed,out b,out bp))return false;
   int c=a.CompareTo(b);if(c!=0)return c>0;if(ap.Length==0||bp.Length==0)return ap.Length==0&&bp.Length!=0;
   for(int i=0;i<Math.Min(ap.Length,bp.Length);i++){
    bool an=ap[i].All(Char.IsDigit),bn=bp[i].All(Char.IsDigit);
    if(an&&bn){string x=ap[i].TrimStart('0'),y=bp[i].TrimStart('0');c=x.Length.CompareTo(y.Length);if(c==0)c=String.CompareOrdinal(x,y);}
    else c=an!=bn?(an?-1:1):String.CompareOrdinal(ap[i],bp[i]);
    if(c!=0)return c>0;
   }
   return ap.Length>bp.Length;
  }
 }
 internal sealed class ModUpdater {
  readonly Store store;readonly ModUpdateRuntime runtime;static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
  internal ModUpdater(Store source,ModUpdateRuntime hooks=null){store=source;runtime=hooks??new ModUpdateRuntime(source);}
  static Mod Extract(string archive,string stage){
   Directory.CreateDirectory(stage);using(var zip=ZipFile.OpenRead(archive)){
    long total=0;if(zip.Entries.Count>10000)throw new Exception("压缩包文件数超限。");
    foreach(var entry in zip.Entries){
     total=checked(total+entry.Length);if(total>128L*1024*1024)throw new Exception("Lua 模组包超过 128 MiB。");
     if(((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new Exception("包内包含链接。");
     string relative=entry.FullName.Replace('/','\\'),path=Store.Local(stage,relative);
     if(relative.EndsWith("\\")){Directory.CreateDirectory(path);continue;}
     Directory.CreateDirectory(Path.GetDirectoryName(path));using(var input=entry.Open())using(var output=new FileStream(path,FileMode.CreateNew))input.CopyTo(output);
    }
   }
   string[] manifests=Directory.GetFiles(stage,"mod.ini",SearchOption.AllDirectories);
   if(manifests.Length!=1)throw new Exception("压缩包需要且只能包含一个 mod.ini。");
   return Store.ReadMod(Path.GetDirectoryName(manifests[0]));
  }
  static void PreserveConfiguration(string source,string target,string relative=""){
   string folder=relative.Length==0?source:Store.Local(source,relative);
   foreach(string item in Directory.GetFileSystemEntries(folder)){
    string rel=relative.Length==0?Path.GetFileName(item):Path.Combine(relative,Path.GetFileName(item));
    string safe=Store.Local(source,rel);
    if(Directory.Exists(safe)){PreserveConfiguration(source,target,rel);continue;}
    if(rel.Equals("mod.ini",StringComparison.OrdinalIgnoreCase)||rel.Equals("config.ui.json",StringComparison.OrdinalIgnoreCase))continue;
    string extension=Path.GetExtension(safe).ToLowerInvariant(),first=rel.Split('\\','/')[0].ToLowerInvariant();
    if(!new[]{".ini",".json",".toml",".yaml",".yml"}.Contains(extension)&&!new[]{"config","configs","presets"}.Contains(first))continue;
    string destination=Store.Local(target,rel);Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(safe,destination,true);
   }
  }
  static List<Mod> Affected(List<Mod> mods,string id,Dictionary<string,bool> enabled){
   var ids=new HashSet<string>{id};bool changed;
   do{changed=false;foreach(var mod in mods)if(enabled[mod.Id]&&!ids.Contains(mod.Id)&&mod.Depends.Any(ids.Contains)){ids.Add(mod.Id);changed=true;}}while(changed);
   var byId=mods.Where(m=>ids.Contains(m.Id)).ToDictionary(m=>m.Id);var result=new List<Mod>();var marks=new Dictionary<string,int>();
   Action<string> visit=null;visit=key=>{int mark;if(marks.TryGetValue(key,out mark)){if(mark==1)throw new Exception("模组依赖存在循环。");return;}marks[key]=1;foreach(var dep in byId[key].Depends)if(byId.ContainsKey(dep))visit(dep);marks[key]=2;result.Add(byId[key]);};
   foreach(string key in ids.OrderBy(x=>x))visit(key);return result;
  }
  void WaitStopped(string id,int pid){
   var timer=Stopwatch.StartNew();while(timer.ElapsedMilliseconds<runtime.TimeoutMs){
    if(!runtime.Running())return;var status=runtime.Status();
    if(status==null||status.pid!=pid)throw new Exception("游戏会话已变化，更新已取消。");
    var mod=(status.mods??new ModStatus[0]).FirstOrDefault(m=>m.id==id);
    if(mod!=null&&mod.state=="disabled")return;
    runtime.Delay(100);
   }
   throw new Exception("等待 "+id+" 停止超时，旧版本未替换。");
  }
  internal ModUpdateResult Update(string archive,string id,string expectedVersion,string nextVersion){
   string stage=Store.Local(store.Root,".update-"+Guid.NewGuid().ToString("N"));
   var changed=new List<Mod>();var originalRequests=new Dictionary<string,string>();
   bool oldMoved=false,newMoved=false,committed=false;string backup=null,destination=null;
   using(store.LockModChanges())try{
    store.Config=new Store(store.Root).Config;
    var errors=new List<string>();var all=store.Scan(errors);if(errors.Count>0)throw new Exception(String.Join("\n",errors));
    var old=all.SingleOrDefault(m=>m.Id==id);if(old==null||old.Version!=expectedVersion)throw new Exception("已安装版本发生变化，请刷新后重试。");
    if(!ModVersions.Newer(nextVersion,old.Version))throw new Exception("已安装相同或更高版本，无需更新。");
    var next=Extract(archive,stage);if(next.Id!=id||next.Version!=nextVersion)throw new Exception("更新包的模组 ID 或版本不匹配。");
    var enabled=new Dictionary<string,bool>();
    foreach(var mod in all){string request=store.Requested(mod.Id);enabled[mod.Id]=request==null?mod.Enabled:request=="1";}
    bool nextDefault=next.Enabled;string oldRequest=store.Requested(id);
    next.Enabled=enabled[id];Store.Order(all.Where(m=>m.Id!=id).Select(m=>new Mod{Id=m.Id,Depends=m.Depends,Enabled=enabled[m.Id]}).Concat(new[]{next}));
    PreserveConfiguration(old.Directory,next.Directory);
    var affected=Affected(all,id,enabled);
    bool running=runtime.Running();var live=running?runtime.Status():null;
    if(running&&(live==null||live.runtime!="ready"))throw new Exception("游戏运行时未连接，无法确认停止；请退出游戏后更新。");
    backup=Store.Local(store.Root,Path.Combine("backups","mod-updates",id+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)));
    Directory.CreateDirectory(backup);destination=Store.Local(store.ModsPath,Path.GetFileName(old.Directory));
    foreach(var mod in affected)originalRequests[mod.Id]=store.Requested(mod.Id);
    var record=new {id=id,oldVersion=old.Version,newVersion=next.Version,directory=destination,createdUtc=DateTime.UtcNow.ToString("o"),enabled=old.Enabled,requests=originalRequests};
    Store.Write(Path.Combine(backup,"update.json"),Json.Serialize(record),new UTF8Encoding(false));
    if(running){
     foreach(var mod in affected.AsEnumerable().Reverse()){
      originalRequests[mod.Id]=store.Requested(mod.Id);changed.Add(mod);store.Request(mod.Id,"0");WaitStopped(mod.Id,live.pid);
     }
    }
    runtime.Move(destination,Path.Combine(backup,"previous"));oldMoved=true;
    runtime.Move(next.Directory,destination);newMoved=true;
    bool explicitPreference=store.Config.Enabled.ContainsKey(id);
    if(!explicitPreference){store.Config.Enabled[id]=old.Enabled;store.SaveConfigurationOnly();}
    committed=true;
    // Missing overrides must retain the old manifest's enabled default.
    if(oldRequest==null&&old.Enabled!=nextDefault){if(!running)changed.Add(old);originalRequests[id]=old.Enabled?"1":"0";}
    return new ModUpdateResult{id=id,version=nextVersion,backup=backup};
   }catch(Exception error){
    if(!committed&&oldMoved){
     try{if(newMoved)runtime.Move(destination,Path.Combine(backup,"failed-new"));runtime.Move(Path.Combine(backup,"previous"),destination);}
     catch(Exception rollback){throw new Exception("更新失败且自动回退未完成，旧版备份："+backup+"；"+rollback.Message,error);}
    }
    throw;
   }finally{
    Exception resumeError=null;
    foreach(var mod in changed.AsEnumerable().Reverse())try{store.Request(mod.Id,originalRequests[mod.Id]);}catch(Exception error){resumeError=error;}
    if(Directory.Exists(stage))Directory.Delete(stage,true);
    if(resumeError!=null)throw new Exception("恢复模组启用状态失败，请在管理器重新设置开关；备份："+backup,resumeError);
   }
  }
 }
}
