using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("AzurLua Setup")]
[assembly: AssemblyProduct("AzurLua Mod Manager")]
[assembly: AssemblyCompany("horizon8964")]
[assembly: AssemblyCopyright("horizon8964")]
[assembly: AssemblyVersion("0.2.20.0")]
[assembly: AssemblyFileVersion("0.2.20.0")]

namespace AzurLuaSetup {
    sealed class Options {
        public string Game,Root;
        public bool Silent,NoShortcut,NoLaunch,Uninstall,Relocated;public int WaitPid;
        public static Options Parse(string[] args) {
            var o=new Options();
#if UNINSTALL_ONLY
            o.Uninstall=true;o.Root=AppDomain.CurrentDomain.BaseDirectory;
#endif
            for(int i=0;i<args.Length;i++)switch(args[i]){
                case "--game-exe":if(++i==args.Length)throw new ArgumentException("Missing game EXE path.");o.Game=args[i];break;
                case "--install-root":if(++i==args.Length)throw new ArgumentException("Missing runtime directory.");o.Root=args[i];break;
                case "--silent":o.Silent=true;break;
                case "--no-shortcut":o.NoShortcut=true;break;
                case "--no-launch":o.NoLaunch=true;break;
                case "--uninstall":o.Uninstall=true;break;
                case "--relocated":o.Relocated=true;break;
                case "--wait-pid":if(++i==args.Length||!Int32.TryParse(args[i],out o.WaitPid)||o.WaitPid<=0)throw new ArgumentException("Invalid setup process ID.");break;
                default:throw new ArgumentException("Unknown setup option: "+args[i]);
            }
            if(o.Silent&&!o.Uninstall&&String.IsNullOrWhiteSpace(o.Game))throw new ArgumentException("--silent requires --game-exe.");
            if(o.Uninstall&&String.IsNullOrWhiteSpace(o.Root))throw new ArgumentException("Uninstall requires --install-root, or run the installed Uninstall.exe.");
            return o;
        }
    }
    static class Installer {
        public const string Version="0.2.20";
        public const string DefaultGame="AzurPromilia.exe";
        public static string FindDefaultGame() {
            string own=AppDomain.CurrentDomain.BaseDirectory;
            var candidates=new List<string>{Path.Combine(own,DefaultGame),Path.Combine(own,"AzurPromilia_Game",DefaultGame)};
            string parent=Path.GetDirectoryName(own.TrimEnd(Path.DirectorySeparatorChar));
            if(parent!=null)candidates.Add(Path.Combine(parent,"AzurPromilia_Game",DefaultGame));
            foreach(var drive in DriveInfo.GetDrives()){
                if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)continue;
                try{
                    if(!drive.IsReady)continue;
                    string root=drive.RootDirectory.FullName;
                    string settings=Path.Combine(root,"AzurLuaModLoader","settings.json");
                    if(File.Exists(settings)&&new FileInfo(settings).Length<65536){
                        var values=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(settings,Encoding.UTF8));
                        object game;if(values!=null&&values.TryGetValue("Game",out game)&&game is string&&
                            String.Equals(Path.GetFileName((string)game),DefaultGame,StringComparison.OrdinalIgnoreCase))candidates.Add((string)game);
                    }
                    candidates.Add(Path.Combine(root,"AzurPromilia","AzurPromilia_Game",DefaultGame));
                    candidates.Add(Path.Combine(root,"Games","AzurPromilia","AzurPromilia_Game",DefaultGame));
                }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
            }
            foreach(string path in candidates)if(File.Exists(path)&&File.Exists(Path.Combine(Path.GetDirectoryName(path),"GameAssembly.dll")))return Path.GetFullPath(path);
            return null;
        }
        public static OpenFileDialog CreatePicker() {
            var dialog=new OpenFileDialog{Title="AzurLua - Select AzurPromilia.exe",Filter="AzurPromilia.exe|AzurPromilia.exe|Game executable (*.exe)|*.exe",
                FileName=DefaultGame,CheckFileExists=true,Multiselect=false,RestoreDirectory=true};
            string found=FindDefaultGame();if(found!=null)dialog.InitialDirectory=Path.GetDirectoryName(found);
            return dialog;
        }
        // CreateProcess command-line quoting; arguments are never evaluated as shell code.
        static string Quote(string value) {
            var b=new StringBuilder("\"");int slashes=0;
            foreach(char c in value){
                if(c=='\\'){slashes++;continue;}
                if(c=='\"'){b.Append('\\',slashes*2+1);b.Append(c);}
                else{b.Append('\\',slashes);b.Append(c);}
                slashes=0;
            }
            b.Append('\\',slashes*2);b.Append('"');return b.ToString();
        }
        static string FileHash(string path){using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
        public static bool Relocate(Options options){
            if(!options.Uninstall||options.Relocated||!String.Equals(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location).TrimEnd('\\'),Path.GetFullPath(options.Root).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return false;
            string folder=Path.Combine(Path.GetTempPath(),"AzurLua-Uninstall-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            string copy=Path.Combine(folder,"Uninstall.exe");File.Copy(Assembly.GetExecutingAssembly().Location,copy);
            var args=new List<string>{"--uninstall","--install-root",Path.GetFullPath(options.Root),"--relocated","--wait-pid",Process.GetCurrentProcess().Id.ToString()};if(options.Silent)args.Add("--silent");
            Process.Start(new ProcessStartInfo(copy,String.Join(" ",args.ConvertAll(Quote))){UseShellExecute=false,CreateNoWindow=options.Silent,WindowStyle=options.Silent?ProcessWindowStyle.Hidden:ProcessWindowStyle.Normal});return true;
        }
        public static void CleanupRelocated(Options options){
            if(!options.Relocated)return;
            string exe=Assembly.GetExecutingAssembly().Location,folder=Path.GetDirectoryName(exe),prefix=Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')+"\\";
            if(!folder.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(folder),"^AzurLua-Uninstall-[a-f0-9]{32}$")||Path.GetFileName(exe)!="Uninstall.exe")return;
            string script=Path.Combine(folder,"Cleanup.ps1");
            File.WriteAllText(script,@"param([string]$FilePath,[string]$Expected,[int]$WaitPid)
$ErrorActionPreference='Stop'
try{$p=[Diagnostics.Process]::GetProcessById($WaitPid);$p.WaitForExit()}catch{}
$folder=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($FilePath))
$prefix=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
if(-not $folder.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($folder) -notmatch '^AzurLua-Uninstall-[a-f0-9]{32}$' -or [IO.Path]::GetFileName($FilePath) -ne 'Uninstall.exe'){exit 1}
if(([IO.File]::GetAttributes($folder) -band [IO.FileAttributes]::ReparsePoint) -ne 0){exit 1}
$sha=[Security.Cryptography.SHA256]::Create();$stream=[IO.File]::OpenRead($FilePath)
try{$hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}finally{$stream.Dispose();$sha.Dispose()}
if($hash -ne $Expected){exit 1}
[IO.File]::Delete($FilePath);[IO.File]::Delete($PSCommandPath)
if(@([IO.Directory]::EnumerateFileSystemEntries($folder)).Count -eq 0){[IO.Directory]::Delete($folder,$false)}
",new UTF8Encoding(false));
            var args=new List<string>{"-NoProfile","-ExecutionPolicy","Bypass","-File",script,"-FilePath",exe,"-Expected",FileHash(exe),"-WaitPid",Process.GetCurrentProcess().Id.ToString()};
            var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe"),String.Join(" ",args.ConvertAll(Quote))){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};start.EnvironmentVariables.Remove("PSModulePath");Process.Start(start);
        }
        static string Extract(string root) {
            using(Stream resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("AzurLua.Release.zip")){
                if(resource==null)throw new IOException("The embedded installation package is missing.");
                using(var archive=new ZipArchive(resource,ZipArchiveMode.Read)){
                    if(archive.Entries.Count>10000)throw new IOException("Invalid installation package.");
                    long total=0;string prefix=Path.GetFullPath(root).TrimEnd('\\')+"\\";
                    foreach(var entry in archive.Entries){
                        total=checked(total+entry.Length);if(total>128L*1024*1024)throw new IOException("Installation package exceeds size limit.");
                        string relative=entry.FullName.Replace('/','\\');
                        if(Path.IsPathRooted(relative)||relative.Contains(":")||((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new IOException("Invalid installation package path.");
                        string target=Path.GetFullPath(Path.Combine(root,relative));
                        if(!target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("Installation package path escapes its temporary folder.");
                        if(relative.EndsWith("\\")){Directory.CreateDirectory(target);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using(Stream input=entry.Open())using(Stream output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
                    }
                }
            }
            string[] scripts=Directory.GetFiles(root,"Install.ps1",SearchOption.AllDirectories);
            if(scripts.Length!=1)throw new IOException("The embedded installer script is missing or ambiguous.");
            return scripts[0];
        }
        public static string Run(Options options) {
            string temp=Path.Combine(Path.GetTempPath(),"AzurLua-Setup-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try{
                string script;string catalog=null,selfHash=null;
#if UNINSTALL_ONLY
                foreach(string name in new[]{"Uninstall.ps1","HashFileActions.cs","uninstall-catalog.json"})using(Stream resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("AzurLua."+name))using(var file=File.Create(Path.Combine(temp,name))){if(resource==null)throw new IOException("Missing uninstall resource.");resource.CopyTo(file);}
                script=Path.Combine(temp,"Uninstall.ps1");catalog=Path.Combine(temp,"uninstall-catalog.json");selfHash=FileHash(Assembly.GetExecutingAssembly().Location);
#else
                script=Extract(temp);
                if(options.Uninstall){
                    string package=Path.GetDirectoryName(script);script=Path.Combine(package,"Uninstall.ps1");catalog=Path.Combine(package,"uninstall-catalog.json");
                    selfHash=FileHash(Path.Combine(package,"payload","Uninstall.exe"));
                }
#endif
                var arguments=new List<string>{"-NoProfile","-NonInteractive","-ExecutionPolicy","Bypass","-File",script,"-NoUi"};
                if(options.Uninstall){arguments.Add("-CatalogPath");arguments.Add(catalog);arguments.Add("-SelfHash");arguments.Add(selfHash);}
                else{arguments.Add("-GameExe");arguments.Add(Path.GetFullPath(options.Game));}
                if(!String.IsNullOrWhiteSpace(options.Root)){arguments.Add("-InstallRoot");arguments.Add(Path.GetFullPath(options.Root));}
                if(!options.Uninstall){if(options.NoShortcut)arguments.Add("-NoShortcut");if(options.NoLaunch)arguments.Add("-NoLaunch");}
                string powershell=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe");
                var start=new ProcessStartInfo{FileName=powershell,Arguments=String.Join(" ",arguments.ConvertAll(Quote)),WorkingDirectory=Path.GetDirectoryName(script),
                    UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true,
                    StandardOutputEncoding=new UTF8Encoding(false),StandardErrorEncoding=new UTF8Encoding(false)};
                // A parent PowerShell 7 session can export incompatible module paths.
                // Let Windows PowerShell initialize its own built-in module search path.
                start.EnvironmentVariables.Remove("PSModulePath");
                var output=new StringBuilder();object gate=new object();int exitCode;
                using(var process=new Process{StartInfo=start}){
                    DataReceivedEventHandler append=(s,e)=>{if(e.Data!=null)lock(gate)output.AppendLine(e.Data);};
                    process.OutputDataReceived+=append;process.ErrorDataReceived+=append;
                    process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();process.WaitForExit();exitCode=process.ExitCode;
                }
                string message=output.ToString();
                if(exitCode!=0)throw new IOException(String.IsNullOrWhiteSpace(message)?"Installation did not complete.":message.Trim());
                return message;
            }finally{
                // Only remove our unique temporary extraction folder, after verifying its resolved location.
                string path=Path.GetFullPath(temp),prefix=Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')+"\\";
                if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(path).StartsWith("AzurLua-Setup-",StringComparison.Ordinal)){
                    try{Directory.Delete(path,true);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }
        }
    }
    sealed class SetupForm : Form {
        readonly Options options;
        readonly Label status=new Label();
        readonly Button action=new Button();
        readonly ProgressBar progress=new ProgressBar();
        bool installing,finished;
        public SetupForm(Options value){
            options=value;Text=(options.Uninstall?"AzurLua Uninstall":"AzurLua Setup")+" · "+Installer.Version;Size=new Size(640,300);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(18,24,37);ForeColor=Color.FromArgb(230,237,247);
            var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=1,RowCount=5};Controls.Add(panel);
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,48));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,28));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,24));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            panel.Controls.Add(new Label{Text="AzurLua Mod Manager",Font=new Font(Font.FontFamily,22,FontStyle.Bold),AutoSize=true},0,0);
            panel.Controls.Add(new Label{Text="by horizon8964",AutoSize=true,ForeColor=Color.FromArgb(157,175,198)},0,1);
            status.Text=options.Uninstall?"校验后卸载 AzurLua。已修改文件、个人数据和备份会保留。":"选择 AzurPromilia.exe 即可安装。";status.Dock=DockStyle.Fill;panel.Controls.Add(status,0,2);
            progress.Dock=DockStyle.Fill;progress.Visible=false;panel.Controls.Add(progress,0,3);
            action.Text=options.Uninstall?"卸载 AzurLua":"选择游戏 EXE 并安装";action.AutoSize=true;action.Anchor=AnchorStyles.Right;action.BackColor=Color.FromArgb(60,104,192);action.FlatStyle=FlatStyle.Flat;action.FlatAppearance.BorderSize=0;
            action.Click+=(s,e)=>{if(finished)Close();else if(options.Uninstall)Install();else SelectAndInstall();};panel.Controls.Add(action,0,4);
            Shown+=(s,e)=>{if(!options.Uninstall)BeginInvoke(new Action(()=>{if(String.IsNullOrWhiteSpace(options.Game))SelectAndInstall();else Install();}));};
            FormClosing+=(s,e)=>{if(installing)e.Cancel=true;};
        }
        void SelectAndInstall(){
            using(var picker=Installer.CreatePicker()){
                if(picker.ShowDialog(this)!=DialogResult.OK){Close();return;}
                options.Game=picker.FileName;
            }
            Install();
        }
        void Install(){
            installing=true;action.Enabled=false;progress.Visible=true;progress.Style=ProgressBarStyle.Marquee;status.Text=options.Uninstall?"正在校验并卸载，请稍候……":"正在安装，请稍候……";
            var worker=new BackgroundWorker();
            worker.DoWork+=(s,e)=>e.Result=Installer.Run(options);
            worker.RunWorkerCompleted+=(s,e)=>{
                installing=false;progress.Visible=false;action.Enabled=true;worker.Dispose();
                if(e.Error!=null){status.Text="操作未完成，请查看提示后重试。";action.Text=options.Uninstall?"重试卸载":"重新选择游戏 EXE";MessageBox.Show(this,e.Error.Message,"AzurLua",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
                finished=true;status.Text=options.Uninstall?(((string)e.Result).Contains("UNINSTALL_PARTIAL")?"卸载已执行；有文件因修改或占用而保留，详情见卸载报告。":"卸载完成。原文件已恢复，个人数据、备份和卸载报告已保留。"):"安装完成。正常启动游戏并进入大世界后，在管理器中启用模组。";action.Text="完成";
            };
            worker.RunWorkerAsync();
        }
    }
    static class Program {
        [STAThread]static int Main(string[] args){
            bool silent=Array.IndexOf(args,"--silent")>=0;
            Options options=null;
            try{
                if(silent){Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});}
                options=Options.Parse(args);
                if(Installer.Relocate(options))return 0;
                if(options.WaitPid>0){try{using(var previous=Process.GetProcessById(options.WaitPid))if(!previous.WaitForExit(5000))throw new IOException("Previous uninstall process has not exited.");}catch(ArgumentException){}}
                if(options.Silent){Console.WriteLine(Installer.Run(options));return 0;}
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new SetupForm(options));return 0;
            }catch(Exception e){if(silent)Console.Error.WriteLine(e.Message);else MessageBox.Show(e.Message,"AzurLua Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
            finally{if(options!=null)try{Installer.CleanupRelocated(options);}catch{}}
        }
    }
}
