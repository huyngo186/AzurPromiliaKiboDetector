using System;using System.IO;using System.Text;using System.Linq;using System.Collections.Generic;using System.Diagnostics;using System.Runtime.InteropServices;using System.Security.Cryptography;using System.Web.Script.Serialization;using System.Windows.Forms;
namespace AzLua {
 public static class NativeLauncherSetup {
  const string Original="064b4527d62e0698003eb009ddaae0a400b07a25c350c1cc453343a31eb46cf5";
  const string Legacy="17fd0bbc988163a3f573d09258b2b61861a9e006e1db87a9db475fddfd4b3e83";
  static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=8*1024*1024};
  static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
  static void Safe(string p){for(string q=Path.GetFullPath(p);q!=null;q=Path.GetDirectoryName(q))if((File.Exists(q)||Directory.Exists(q))&&(File.GetAttributes(q)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked launcher paths are not supported.");}
  static string Full(string p){return Path.GetFullPath(p).TrimEnd('\\');}
  static bool Same(string a,string b){return String.Equals(Full(a),Full(b),StringComparison.OrdinalIgnoreCase);}
  static Dictionary<string,object> Dict(object o){return (Dictionary<string,object>)o;}
  static IEnumerable<KeyValuePair<string,Dictionary<string,object>>> Entries(Dictionary<string,object> node,string prefix){foreach(var pair in Dict(node["files"])){var entry=Dict(pair.Value);string name=prefix+pair.Key;if(entry.ContainsKey("files")){foreach(var child in Entries(entry,name+"/"))yield return child;}else if(entry.ContainsKey("offset")&&!entry.ContainsKey("unpacked"))yield return new KeyValuePair<string,Dictionary<string,object>>(name,entry);}}
  public static byte[] Patch(byte[] source,string runtime){
   if(Hash(source)!=Original)throw new Exception("Unsupported launcher resource version. Original files were preserved.");
   int jsonLength=BitConverter.ToInt32(source,12),start=8+BitConverter.ToInt32(source,4);var header=Dict(Json.DeserializeObject(Encoding.UTF8.GetString(source,16,jsonLength)));var chunks=new List<byte[]>();long offset=0;
   foreach(var pair in Entries(header,"")){var e=pair.Value;long old=Int64.Parse((string)e["offset"]);int size=Convert.ToInt32(e["size"]);var data=new byte[size];Buffer.BlockCopy(source,checked(start+(int)old),data,0,size);
    if(pair.Key=="preload.js"){
     string append="\n// AZURLUA_NATIVE_PRELOAD\ntry { require("+Json.Serialize(Path.Combine(runtime,"launcher","integration.js"))+"); } catch (e) { console.error(\"AzurLua launcher integration unavailable\", e.message); }\n";
     data=data.Concat(Encoding.UTF8.GetBytes(append)).ToArray();
     if(e.ContainsKey("integrity")){var integrity=Dict(e["integrity"]);int block=Convert.ToInt32(integrity["blockSize"]);var blocks=new List<string>();for(int i=0;i<data.Length;i+=block)blocks.Add(Hash(data.Skip(i).Take(Math.Min(block,data.Length-i)).ToArray()));integrity["hash"]=Hash(data);integrity["blocks"]=blocks.ToArray();}
    }
    e["offset"]=offset.ToString();e["size"]=data.Length;offset+=data.Length;chunks.Add(data);
   }
   byte[] raw=Encoding.UTF8.GetBytes(Json.Serialize(header));int payloadSize=(4+raw.Length+3)&~3;using(var ms=new MemoryStream())using(var writer=new BinaryWriter(ms)){writer.Write(4);writer.Write(payloadSize+4);writer.Write(payloadSize);writer.Write(raw.Length);writer.Write(raw);writer.Write(new byte[payloadSize-4-raw.Length]);foreach(var data in chunks)writer.Write(data);return ms.ToArray();}
  }
  [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder text,ref int length);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr process);
  sealed class LauncherRunningException:Exception {public LauncherRunningException(string message):base(message){}}
  static void Stopped(string exe){foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){using(p){IntPtr h=OpenProcess(0x1000,false,p.Id);try{var b=new StringBuilder(32768);int length=b.Capacity;if(h==IntPtr.Zero||!QueryFullProcessImageName(h,0,b,ref length))throw new LauncherRunningException("Close the official launcher from its system tray, then retry.");if(Same(b.ToString(),exe))throw new LauncherRunningException("Exit the official launcher completely from its system tray, then retry.");}finally{if(h!=IntPtr.Zero)CloseHandle(h);}}}}
  static string Target(string launcher){launcher=Full(launcher);if(!File.Exists(launcher)||!Path.GetFileName(launcher).Equals("launcher.exe",StringComparison.OrdinalIgnoreCase))throw new Exception("Select the official launcher.exe.");string target=Path.Combine(Path.GetDirectoryName(launcher),"resources","app.asar");Safe(launcher);Safe(target);if(!File.Exists(target))throw new Exception("The selected launcher has no resources/app.asar.");return target;}
  static void Replace(string target,byte[] bytes,string expected){Safe(target);if(Hash(File.ReadAllBytes(target))!=expected)throw new Exception("Launcher changed before replacement; files preserved.");string temp=target+".azurlua-"+Guid.NewGuid().ToString("N");try{File.WriteAllBytes(temp,bytes);File.Replace(temp,target,null);}finally{if(File.Exists(temp))File.Delete(temp);}}
  static string Receipt(string root){return Path.Combine(root,"launcher","native-install.json");}
  static Dictionary<string,object> ReadReceipt(string root){Safe(Receipt(root));return Dict(Json.DeserializeObject(File.ReadAllText(Receipt(root),Encoding.UTF8)));}
  static byte[] OriginalBackup(string root,Dictionary<string,object> r){string backup=Full((string)r["backup"]);if(!backup.StartsWith(Full(root)+"\\backups\\",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(backup)!="app.asar")throw new Exception("Invalid original backup path.");Safe(backup);byte[] bytes=File.ReadAllBytes(backup);if(Hash(bytes)!=Original)throw new Exception("Original launcher backup failed SHA-256 verification.");return bytes;}
  public static void Install(string root,string launcher){root=Full(root);Safe(root);string target=Target(launcher);Stopped(launcher);byte[] current=File.ReadAllBytes(target),original=current;string backup;
   if(Hash(current)==Original){backup=Path.Combine(root,"backups","native-launcher-"+Guid.NewGuid().ToString("N"),"app.asar");Directory.CreateDirectory(Path.GetDirectoryName(backup));File.WriteAllBytes(backup,current);}
   else {var old=ReadReceipt(root);if(!Same(target,(string)old["target"]))throw new Exception("Existing launcher integration belongs to another launcher.");original=OriginalBackup(root,old);backup=(string)old["backup"];string expected=Hash(Patch(original,root));if(Hash(current)!=expected&&Hash(current)!=Legacy)throw new Exception("Launcher has changed; unknown files preserved.");}
   byte[] patched=Patch(original,root);var record=new Dictionary<string,object>{{"schema",1},{"product","AzurLua.NativeLauncher"},{"target",target},{"launcher",Full(launcher)},{"backup",backup},{"original_sha256",Original},{"patched_sha256",Hash(patched)}};
   string receipt=Receipt(root);Directory.CreateDirectory(Path.GetDirectoryName(receipt));Safe(receipt);Store.Write(receipt,Json.Serialize(record),new UTF8Encoding(false));
   Replace(target,patched,Hash(current));
   var store=new Store(root);if(String.IsNullOrWhiteSpace(store.Config.Launcher)||!Same(store.Config.Launcher,launcher)){store.Config.Launcher=Full(launcher);store.Save();}
  }
  public static void Remove(string root){root=Full(root);Safe(root);if(!File.Exists(Receipt(root)))return;var r=ReadReceipt(root);string target=Full((string)r["target"]);string launcher=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(target)),"launcher.exe");if(!Same(Target(launcher),target))throw new Exception("Invalid launcher resource path.");Stopped(launcher);byte[] original=OriginalBackup(root,r);string hash=Hash(File.ReadAllBytes(target));if(hash==Original)return;if(hash!=Hash(Patch(original,root))&&hash!=Legacy)throw new Exception("Launcher was modified or updated; preserved. Restore its verified resources before removing the integration helpers.");Replace(target,original,hash);}
  [STAThread]public static void Main(string[] args){bool ui=args.Length>0&&args[0]=="--configure";try{if(args.Length<2)throw new Exception("Missing action/runtime.");string root=Full(args[1]);if(args[0]=="--remove")Remove(root);else if(args[0]=="--install"&&args.Length==3)Install(root,args[2]);else if(ui){Application.EnableVisualStyles();var store=new Store(root);using(var picker=new OpenFileDialog{Title="选择已完全退出的官方启动器 launcher.exe",FileName="launcher.exe",Filter="官方启动器|launcher.exe",CheckFileExists=true}){if(File.Exists(store.Config.Launcher))picker.InitialDirectory=Path.GetDirectoryName(store.Config.Launcher);if(picker.ShowDialog()!=DialogResult.OK)return;Install(root,picker.FileName);}MessageBox.Show("启动器接入完成。重新打开官方启动器即可。","AzurLua");}else throw new Exception("Unsupported action.");}
   catch(Exception e){Environment.ExitCode=e is LauncherRunningException?2:1;if(ui)MessageBox.Show(e.Message,"AzurLua launcher integration",MessageBoxButtons.OK,MessageBoxIcon.Warning);else Console.Error.WriteLine(e.Message);}}
 }
}
