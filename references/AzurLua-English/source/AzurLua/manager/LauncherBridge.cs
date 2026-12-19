using System;using System.IO;using System.Linq;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Web.Script.Serialization;using System.Windows.Forms;
namespace AzLua {
 public static class LauncherBridge {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern uint GetPrivateProfileString(string section,string key,string fallback,StringBuilder value,uint size,string file);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool WritePrivateProfileString(string section,string key,string value,string file);
  static string Read(string file,string key){var b=new StringBuilder(32768);GetPrivateProfileString("Loader",key,"",b,32768,file);return b.ToString();}
  static string Bootstrap(Store s){string p=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(s.Config.Game)),"azurlua-bootstrap.ini");if(!File.Exists(p)||!String.Equals(Path.GetFullPath(Read(p,"Game")),Path.GetFullPath(s.Config.Game),StringComparison.OrdinalIgnoreCase)||!String.Equals(Path.GetDirectoryName(Path.GetFullPath(Read(p,"Library"))),s.Root,StringComparison.OrdinalIgnoreCase))throw new Exception("启动入口配置不属于当前 AzurLua 安装。");return p;}
  [STAThread]public static void Main(string[] args){Console.OutputEncoding=new UTF8Encoding(false);var json=new JavaScriptSerializer();try{
   if(args.Length<2)throw new Exception("Missing runtime/action");var store=new Store(args[0]);var errors=new List<string>();var mods=store.Scan(errors);string action=args[1];
   if(action=="resident"||action=="manager"){ManagerShell.EnsureRunning(store.Root,action=="manager");Console.WriteLine("{\"ok\":true}");return;}
   if(action=="catalog"){Console.WriteLine(json.Serialize(new ModCatalog(store.Root).Get(args.Length>2&&args[2]=="refresh")));return;}
   if(action=="download"){if(args.Length!=3)throw new Exception("Missing module ID");var installed=new ModCatalog(store.Root).Install(args[2]);Console.WriteLine(json.Serialize(new{ok=true,id=installed.Id,version=installed.Version}));return;}
   if(action=="update"){if(args.Length!=3)throw new Exception("Missing module ID");Console.WriteLine(json.Serialize(new ModCatalog(store.Root).Update(args[2])));return;}
   if(action=="readme"){if(args.Length!=3)throw new Exception("Missing module ID");var entry=new ModCatalog(store.Root).Get(false).mods.Single(e=>e.id==args[2]);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(entry.Readme){UseShellExecute=true});Console.WriteLine("{\"ok\":true}");return;}
   if(action=="global"){if(args.Length!=3||(args[2]!="on"&&args[2]!="off"))throw new Exception("Invalid global state");if(!WritePrivateProfileString("Loader","Enabled",args[2]=="on"?"1":"0",Bootstrap(store)))throw new Exception("写入加载开关失败。");}
   else if(action=="toggle"){if(args.Length!=4||(args[3]!="on"&&args[3]!="off"))throw new Exception("Invalid module state");store.SetEnabled(mods.Single(m=>m.Id==args[2]),args[3]=="on",mods);}
   else if(action=="config"){Application.EnableVisualStyles();using(var owner=new MainForm(store))owner.ConfigureMod(mods.Single(m=>m.Id==args[2]));}
   else if(action=="import"){Application.EnableVisualStyles();using(var picker=new OpenFileDialog{Title="导入 Lua 模组",Filter="Lua 模组 ZIP|*.zip"})if(picker.ShowDialog()==DialogResult.OK)store.Import(picker.FileName);}
   else if(action=="folder")System.Diagnostics.Process.Start("explorer.exe","\""+store.ModsPath+"\"");
   else if(action!="state")throw new Exception("Unsupported action");
   mods=store.Scan(new List<string>());var live=store.LiveStatus();Console.WriteLine(json.Serialize(new{ok=true,loadEnabled=Read(Bootstrap(store),"Enabled")=="1",connected=live!=null,mods=mods.Select(m=>new{id=m.Id,name=m.Name,version=m.Version,description=m.Description,enabled=m.Enabled,state=live==null?"等待运行时":((live.mods??new ModStatus[0]).FirstOrDefault(v=>v.id==m.Id)??new ModStatus{state="等待运行时"}).state}).ToArray(),errors=errors.ToArray()}));
  }catch(Exception e){Console.WriteLine(json.Serialize(new{ok=false,error=e.Message}));Environment.ExitCode=1;}}
 }
}
