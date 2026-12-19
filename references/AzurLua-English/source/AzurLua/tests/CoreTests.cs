using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using AzLua;
static class CoreTests {
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    static void Reject(Action action,string message){try{action();}catch{return;}throw new Exception(message);}
    static void Mod(string root,string folder,string id,string deps){string dir=Path.Combine(root,"mods",folder);Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"main.lua"),"return {}",Encoding.UTF8);File.WriteAllText(Path.Combine(dir,"mod.ini"),"[mod]\napi=azlua1\nid="+id+"\nname=中文模块\nentry=main.lua\ndepends="+deps+"\nenabled=true\n",Encoding.UTF8);}
    static int Main(string[] args){try{
        string launchMarker=Environment.GetEnvironmentVariable("AZURLUA_LAUNCH_TEST_MARKER");
        if(!String.IsNullOrEmpty(launchMarker)){File.WriteAllText(launchMarker,Path.GetFileName(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName));return 0;}
        string root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);var store=new Store(root);
        Mod(root,"base","base","");Mod(root,"child","child","base");var errors=new List<string>();var mods=store.Scan(errors);
        Require(errors.Count==0&&Store.Order(mods).Select(x=>x.Id).SequenceEqual(new[]{"base","child"}),"Dependency order");
        Reject(()=>store.SetEnabled(mods.First(x=>x.Id=="base"),false,mods),"Disabled dependency accepted");
        mods.First(x=>x.Id=="base").Depends=new[]{"child"};Reject(()=>Store.Order(mods),"Dependency cycle accepted");
        Reject(()=>Store.Local(root,"..\\outside.lua"),"Path traversal accepted");Reject(()=>Store.Local(root,@"C:\outside.lua"),"Absolute path accepted");
        string zip=Path.Combine(root,"evil.zip");using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create)){using(var writer=new StreamWriter(archive.CreateEntry("../outside.lua").Open()))writer.Write("escape");}
        Reject(()=>store.Import(zip),"ZIP traversal accepted");Require(!File.Exists(Path.Combine(Path.GetDirectoryName(root),"outside.lua")),"ZIP escaped destination");
        string good=Path.Combine(root,"good.zip");using(var archive=ZipFile.Open(good,ZipArchiveMode.Create)){
            using(var writer=new StreamWriter(archive.CreateEntry("包/mod.ini").Open()))writer.Write("[mod]\napi=azlua1\nid=imported\nname=导入模块\nentry=main.lua\nenabled=true\n");
            using(var writer=new StreamWriter(archive.CreateEntry("包/main.lua").Open()))writer.Write("return {}");
        }
        var imported=store.Import(good);Require(store.Config.Enabled[imported.Id]==false,"Import was automatically enabled");
        var options=new Dictionary<string,string>{{"hero_id","1001"},{"label","中文角色"}};store.SaveOptions(imported,options);Require(store.ReadOptions(imported)["label"]=="中文角色","Unicode configuration roundtrip");
        Require(store.LiveStatus()==null,"Nonexistent runtime treated as connected");
        string client=Path.Combine(root,"国际服 Client");Directory.CreateDirectory(client);
        store.Config.Game=Path.Combine(client,"International Client.exe");store.Config.Launcher="";
        File.WriteAllText(store.Config.Game,"fixture");File.WriteAllText(Path.Combine(client,"xinput1_4.dll"),"fixture");
        File.WriteAllText(Path.Combine(root,"AzurLuaHost.dll"),"fixture");Directory.CreateDirectory(Path.Combine(root,"runtime"));File.WriteAllText(Path.Combine(root,"runtime","bootstrap.lua"),"return {}");
        string bootstrap=Path.Combine(client,"azurlua-bootstrap.ini");
        File.WriteAllText(bootstrap,"[Loader]\r\nEnabled=1\r\nGame="+store.Config.Game+"\r\nLibrary="+Path.Combine(root,"AzurLuaHost.dll")+"\r\n",Encoding.Unicode);
        Require(store.Check().Contains("自检通过"),"Generic client EXE without a launcher was rejected");
        File.WriteAllText(bootstrap,"[Loader]\r\nEnabled=1\r\nGame=wrong.exe\r\nLibrary="+Path.Combine(root,"AzurLuaHost.dll")+"\r\n",Encoding.Unicode);
        Reject(()=>store.Check(),"Bootstrap for another client was accepted");
        Console.WriteLine("PASS region-independent EXE and adjacent bootstrap; optional launcher; wrong target rejected");
        bool launcherRequired=false;try{store.Launch();}catch(Exception e){launcherRequired=e.Message.Contains("启动器 EXE");}
        Require(launcherRequired,"Missing launcher silently fell back to game client");
        string launcherExe=Path.Combine(client,"TestLauncher.exe"),marker=Path.Combine(root,"launcher-started.txt");
        File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location,launcherExe);
        string priorMarker=Environment.GetEnvironmentVariable("AZURLUA_LAUNCH_TEST_MARKER");
        try{
            Environment.SetEnvironmentVariable("AZURLUA_LAUNCH_TEST_MARKER",marker);store.Config.Launcher=launcherExe;store.Launch();
            for(int i=0;i<40&&!File.Exists(marker);i++)System.Threading.Thread.Sleep(50);
            Require(File.Exists(marker)&&File.ReadAllText(marker)=="TestLauncher.exe","Open Launcher did not start the configured launcher");
        }finally{Environment.SetEnvironmentVariable("AZURLUA_LAUNCH_TEST_MARKER",priorMarker);}
        Console.WriteLine("PASS Open Launcher starts configured launcher and never falls back to client EXE");
        string snapshot=Path.Combine(root,"snapshot.json");File.WriteAllText(snapshot,"old");
        using(var held=Store.SharedReader(snapshot)){
            Store.Write(snapshot,"new",new UTF8Encoding(false));
            using(var reader=new StreamReader(held))Require(reader.ReadToEnd()=="old","Reader lost its atomic snapshot");
        }
        Require(File.ReadAllText(snapshot)=="new","Shared reader blocked atomic replacement");
        Console.WriteLine("PASS held manager reader permits atomic status replacement");
        Console.WriteLine("PASS manager dependency order/cycle, disabled provider, path and ZIP traversal, import off, Unicode config, absent runtime");return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
