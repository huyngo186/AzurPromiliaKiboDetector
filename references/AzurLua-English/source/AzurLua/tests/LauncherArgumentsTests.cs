using System;using System.IO;using System.Linq;using System.Text;using System.Diagnostics;using System.Collections.Generic;using System.Reflection;using System.Threading;using System.Web.Script.Serialization;using System.Windows.Forms;using AzLua;
class LauncherArgumentsTests {
 static IEnumerable<Control> Children(Control parent){foreach(Control c in parent.Controls){yield return c;foreach(var child in Children(c))yield return child;}}
 [STAThread]static void Main(string[] args){Console.OutputEncoding=new UTF8Encoding(false);Application.EnableVisualStyles();string root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);string fixture=Path.Combine(root,"Runtime's $cash & tick 空格");Directory.CreateDirectory(fixture);
  string source=Path.Combine(root,"ArgumentProbe.cs");File.WriteAllText(source,"using System;using System.IO;using System.Web.Script.Serialization;class Probe{static void Main(string[] args){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,\"captured.json\"),new JavaScriptSerializer().Serialize(args));}}",Encoding.UTF8);
  string csc=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Microsoft.NET\Framework64\v4.0.30319\csc.exe");var compile=Process.Start(new ProcessStartInfo(csc,"/nologo /target:winexe /platform:x64 /r:System.Web.Extensions.dll /out:\""+Path.Combine(fixture,"AzurLuaLauncherSetup.exe")+"\" \""+source+"\""){UseShellExecute=false,CreateNoWindow=true});compile.WaitForExit();if(compile.ExitCode!=0)throw new Exception("Probe compilation failed");
  var store=new Store(fixture+"\\");string expected=store.Root;if(!expected.EndsWith("\\"))throw new Exception("Fixture must retain production trailing separator");
  using(var form=new MainForm(store)){var button=Children(form).OfType<Button>().Single(b=>b.Text=="接入启动器");typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(button,new object[]{EventArgs.Empty});
   string capture=Path.Combine(fixture,"captured.json");var deadline=DateTime.UtcNow.AddSeconds(6);string[] actual=null;while(DateTime.UtcNow<deadline){try{if(File.Exists(capture))actual=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(capture));}catch{}if(actual!=null)break;Application.DoEvents();Thread.Sleep(20);}
   if(actual==null||actual.Length!=2||actual[0]!="--configure"||actual[1]!=expected)throw new Exception("Actual manager button changed Windows arguments. Expected="+new JavaScriptSerializer().Serialize(new[]{"--configure",expected})+" actual="+new JavaScriptSerializer().Serialize(actual));
  }
  string[] edge={"", "plain", "trailing\\", "space and trailing\\", "embedded\"quote", "slashes\\\\\"quote", "中文 $cash & tick"};
  var roundtrip=Process.Start(new ProcessStartInfo(Path.Combine(fixture,"AzurLuaLauncherSetup.exe"),String.Join(" ",edge.Select(Store.QuoteArgument))){UseShellExecute=false,CreateNoWindow=true});if(!roundtrip.WaitForExit(5000)||roundtrip.ExitCode!=0)throw new Exception("Argument roundtrip process failed");
  var echoed=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(Path.Combine(fixture,"captured.json")));if(!edge.SequenceEqual(echoed))throw new Exception("Quoted argument roundtrip mismatch");
  Console.WriteLine("PASS actual manager button forwards Unicode/spaces/apostrophes/$/& and trailing directory separator unchanged through Windows process startup");
 }
}
