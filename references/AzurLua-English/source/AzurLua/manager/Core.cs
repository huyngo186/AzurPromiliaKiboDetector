using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace AzLua {
    public class Settings {
        public string Game = "";
        public string Launcher = "";
        public string RuntimeLibrary = "AzurLuaHost.dll";
        public Dictionary<string, bool> Enabled = new Dictionary<string, bool>();
        public TrialHotkey ManagerHotkey = new TrialHotkey{key=45};
        public bool ManagerHotkeyEnabled = true;
    }
    public class Mod {
        public string Id, Name, Version, Description, Entry, Directory;
        public string[] Depends;
        public bool Enabled;
    }
    public class ModStatus { public string id, state, message; }
    public class RuntimeStatus { public int schema, pid, main_thread; public string runtime; public ModStatus[] mods; }
    public class HeroEntry { public int id;public string name;public bool owned;public override string ToString(){return name+"  ("+id+")";} }
    public class HeroCatalog { public int schema;public HeroEntry[] heroes; }
    public class SkinEntry {public int id,hero_id;public string hero_name,name;public bool owned;public override string ToString(){return name+"  · "+(owned?"已拥有":"本地显示");}}
    public class SkinCatalog {public int schema;public SkinEntry[] skins;}
    public class VehicleEntry {public int id;public string name,kind;public bool local_available,owned;public override string ToString(){return (name??id.ToString())+"  · "+kind+(local_available?"":"  · 资源未下载");}}
    public class VehicleCatalog {public int schema;public VehicleEntry[] vehicles;}
    public class RosterSlot { public int slot,id;public string name;public override string ToString(){return "位置 "+(slot+1)+" · "+name;} }
    public class RosterCatalog { public int schema,current_slot;public RosterSlot[] slots; }
    public class BuildStep {public int value,level_cap;public string name;public override string ToString(){return name;}}
    public class HeroBuild {public int id;public BuildStep[] ranks,grades;}
    public class EquipmentChoice {public int config_id,owned_guid,level,quality=5;}
    public class EquipmentEntry:EquipmentChoice {public int type,rarity,max_level;public string name;public override string ToString(){return config_id==0?"不装备":(owned_guid>0?"背包 · ":"试用 · ")+name+(owned_guid>0?"  Lv."+level+"  #"+owned_guid:"  ("+config_id+")");}}
    public class BuildCatalog {public int schema;public HeroBuild[] heroes;public EquipmentEntry[] equipment;}
    public class TeamChoice {public int slot,hero_id,level=60,rank=1,grade;public string gear_mode="inherit";public EquipmentChoice[] equipment=Enumerable.Range(0,5).Select(i=>new EquipmentChoice()).ToArray();}
    public class TeamSlotState {public int slot,hero_id,level,rank,grade;public string state,message,gear_mode;}
    public class TeamRuntime {public int schema;public string phase,hotkey;public TeamSlotState[] slots;}
    public class FirstPersonOptions {public double fov=75,height_offset=.12,forward_offset=.16;public bool stable_head=true;}
    public class TrialHotkey {
        public int key=119;public bool control,alt,shift;
        public void Validate(){if(key<8||key>254||new[]{16,17,18,27,91,92,160,161,162,163,164,165}.Contains(key)||(alt&&key==115)||(control&&alt&&key==46))throw new Exception("请选择普通按键或 Ctrl / Alt / Shift 组合，避免系统保留快捷键。");}
        public override string ToString(){return (control?"Ctrl + ":"")+(alt?"Alt + ":"")+(shift?"Shift + ":"")+((System.Windows.Forms.Keys)key).ToString();}
    }
    public class Store {
        // Quote for the Windows argv parser, including backslashes before quotes/end.
        public static string QuoteArgument(string value) {
            if(value==null)throw new ArgumentNullException("value");
            var result=new StringBuilder("\"");int slashes=0;
            foreach(char c in value){
                if(c=='\\'){slashes++;continue;}
                result.Append('\\',c=='"'?slashes*2+1:slashes);result.Append(c);slashes=0;
            }
            result.Append('\\',slashes*2);return result.Append('"').ToString();
        }
        public readonly string Root;
        public Settings Config;
        public string ModsPath { get { return Path.Combine(Root,"mods"); } }
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        internal static FileStream SharedReader(string file) { return new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete); }
        static string ReadShared(string file) { using(var stream=SharedReader(file))using(var reader=new StreamReader(stream,Encoding.UTF8,true))return reader.ReadToEnd(); }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool WritePrivateProfileString(string section,string key,string value,string file);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern uint GetPrivateProfileString(string section,string key,string fallback,StringBuilder value,uint size,string file);
        static string LoaderSetting(string file,string key){var value=new StringBuilder(32768);GetPrivateProfileString("Loader",key,"",value,32768,file);return value.ToString();}
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ProcessEntry {
            public uint size,usage,pid; public UIntPtr heap; public uint module,threads,parent; public int priority; public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string executable;
        }
        [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32FirstW(IntPtr snapshot,ref ProcessEntry entry);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32NextW(IntPtr snapshot,ref ProcessEntry entry);
        [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
        bool GameProcessExists(int pid) {
            IntPtr snapshot=CreateToolhelp32Snapshot(2,0);if(snapshot==new IntPtr(-1))return false;
            try { var entry=new ProcessEntry{size=(uint)Marshal.SizeOf(typeof(ProcessEntry))};
                for(bool ok=Process32FirstW(snapshot,ref entry);ok;ok=Process32NextW(snapshot,ref entry))
                    if(entry.pid==pid&&String.Equals(entry.executable,Path.GetFileName(Config.Game),StringComparison.OrdinalIgnoreCase))return true;
                return false;
            }finally{CloseHandle(snapshot);}
        }
        public Store(string root) {
            Root=Path.GetFullPath(root);Directory.CreateDirectory(ModsPath);
            string file=Path.Combine(Root,"settings.json");
            Config=File.Exists(file)?Json.Deserialize<Settings>(ReadShared(file)):new Settings();
            if(Config==null||Config.Enabled==null)throw new Exception("管理器设置无效。");
        }
        public static void Write(string file,string value,Encoding encoding) {
            string temp=file+".tmp-"+Guid.NewGuid().ToString("N");
            try { File.WriteAllText(temp,value,encoding);if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file); }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }
        public void Save() {
            using(LockModChanges())SaveUnlocked();
        }
        internal IDisposable LockModChanges() {
            try{return new FileStream(Local(Root,".mod-update.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){throw new Exception("模组正在更新或保存，请稍候重试。");}
        }
        internal void SaveConfigurationOnly(){Write(Path.Combine(Root,"settings.json"),Json.Serialize(Config),new UTF8Encoding(false));}
        void SaveUnlocked() {
            SaveConfigurationOnly();
            var ini=new StringBuilder("[mods]\r\n");
            foreach(var entry in Config.Enabled.OrderBy(x=>x.Key))ini.Append(entry.Key+"="+(entry.Value?"1":"0")+"\r\n");
            string path=Path.Combine(Root,"enabled.ini");Write(path,ini.ToString(),Encoding.Unicode);
            WritePrivateProfileString(null,null,null,path);
        }
        internal string Requested(string id) {
            if(!Id(id))throw new Exception("无效模组 ID。");
            const string missing="__AZURLUA_MISSING__";var text=new StringBuilder(64);
            GetPrivateProfileString("mods",id,missing,text,(uint)text.Capacity,Path.Combine(Root,"enabled.ini"));
            return text.ToString()==missing?null:text.ToString();
        }
        internal void Request(string id,string value) {
            if(!Id(id)||(value!=null&&value!="0"&&value!="1"))throw new Exception("无效模组启用请求。");
            if(!WritePrivateProfileString("mods",id,value,Path.Combine(Root,"enabled.ini")))throw new IOException("无法写入模组启用状态。");
        }
        internal bool GameRunning() {
            string name=Path.GetFileNameWithoutExtension(Config.Game??"");if(String.IsNullOrWhiteSpace(name))return false;
            var processes=Process.GetProcessesByName(name);try{return processes.Length>0;}finally{foreach(var process in processes)process.Dispose();}
        }
        static bool Id(string id) { return !String.IsNullOrEmpty(id)&&Regex.IsMatch(id,@"^[a-z0-9][a-z0-9._-]{0,95}$")&&id!="."&&id!=".."; }
        static void NoLinks(string path) { if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("不支持链接路径："+path); }
        public static string Local(string root,string relative) {
            if(String.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(":"))throw new Exception("无效包内路径。");
            string prefix=Path.GetFullPath(root).TrimEnd('\\','/')+Path.DirectorySeparatorChar;
            string path=Path.GetFullPath(Path.Combine(prefix,relative));
            if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new Exception("包内路径越界。");
            string current=path;
            while(current!=null&&current.Length>=prefix.Length){if(File.Exists(current)||Directory.Exists(current))NoLinks(current);current=Path.GetDirectoryName(current);}
            return path;
        }
        public static Mod ReadMod(string root) {
            NoLinks(root);string file=Path.Combine(root,"mod.ini");NoLinks(file);
            if(new FileInfo(file).Length>16384)throw new Exception("mod.ini 超过 16 KiB。");
            var values=new Dictionary<string,string>();string section="";
            var allowed=new HashSet<string>(new[]{"api","id","name","version","entry","description","depends","enabled"});
            foreach(string raw in File.ReadAllLines(file,Encoding.UTF8)){
                string line=raw.Trim();if(line.Length==0||line.StartsWith(";")||line.StartsWith("#"))continue;
                if(line.StartsWith("[")){section=line;if(section!="[mod]")throw new Exception("未知模组分区。");continue;}
                int at=line.IndexOf('=');if(section!="[mod]"||at<1)throw new Exception("清单格式错误。");
                string key=line.Substring(0,at).Trim();if(!allowed.Contains(key)||values.ContainsKey(key))throw new Exception("未知或重复字段："+key);
                values.Add(key,line.Substring(at+1).Trim());
            }
            Func<string,string> get=k=>values.ContainsKey(k)?values[k]:"";
            if(get("api")!="azlua1"||!Id(get("id")))throw new Exception("需要 api=azlua1 和合法模组 ID。");
            string entry=get("entry");string script=Local(root,entry);
            if(!entry.EndsWith(".lua",StringComparison.OrdinalIgnoreCase)||!File.Exists(script))throw new Exception("缺少 Lua 入口文件。");
            if(get("enabled")!="true"&&get("enabled")!="false")throw new Exception("enabled 必须是 true 或 false。");
            string[] deps=get("depends").Length==0?new string[0]:get("depends").Split(',').Select(x=>x.Trim()).ToArray();
            if(deps.Length>32||deps.Any(x=>!Id(x)||x==get("id"))||deps.Distinct().Count()!=deps.Length)throw new Exception("模组依赖无效。");
            return new Mod{Id=get("id"),Name=get("name").Length==0?get("id"):get("name"),Version=get("version"),Description=get("description"),Entry=entry,Directory=Path.GetFullPath(root),Depends=deps,Enabled=get("enabled")=="true"};
        }
        public List<Mod> Scan(List<string> errors) {
            var result=new List<Mod>();var seen=new HashSet<string>();
            foreach(string dir in Directory.GetDirectories(ModsPath).OrderBy(x=>x)){
                try{
                    if(!File.Exists(Path.Combine(dir,"mod.ini")))continue;
                    Mod mod=ReadMod(dir);if(!seen.Add(mod.Id))throw new Exception("重复模组 ID："+mod.Id);
                    bool value;if(Config.Enabled.TryGetValue(mod.Id,out value))mod.Enabled=value;
                    result.Add(mod);
                }catch(Exception e){errors.Add(Path.GetFileName(dir)+"："+e.Message);}
            }return result;
        }
        public static List<Mod> Order(IEnumerable<Mod> source) {
            var active=source.Where(x=>x.Enabled).ToDictionary(x=>x.Id);var result=new List<Mod>();var marks=new Dictionary<string,int>();
            Action<string> visit=null;
            visit=id=>{
                if(!active.ContainsKey(id))throw new Exception("缺少或未启用依赖："+id);
                int mark;if(marks.TryGetValue(id,out mark)){if(mark==1)throw new Exception("循环依赖："+id);if(mark==2)return;}
                marks[id]=1;foreach(string dep in active[id].Depends)visit(dep);marks[id]=2;result.Add(active[id]);
            };
            foreach(string id in active.Keys.OrderBy(x=>x))visit(id);return result;
        }
        public void SetEnabled(Mod mod,bool enabled,IEnumerable<Mod> all) {
            bool previous=mod.Enabled,priorValue;bool hadValue=Config.Enabled.TryGetValue(mod.Id,out priorValue);mod.Enabled=enabled;
            try { Order(all);Config.Enabled[mod.Id]=enabled;Save(); }
            catch { mod.Enabled=previous;if(hadValue)Config.Enabled[mod.Id]=priorValue;else Config.Enabled.Remove(mod.Id);throw; }
        }
        public Mod Import(string zipFile) {
            string stage=Path.Combine(Root,".import-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
            try {
                using(var zip=ZipFile.OpenRead(zipFile)){
                    long total=0;if(zip.Entries.Count>10000)throw new Exception("压缩包文件数超限。");
                    foreach(var entry in zip.Entries){
                        total=checked(total+entry.Length);if(total>128L*1024*1024)throw new Exception("Lua 模组包超过 128 MiB。");
                        if(((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new Exception("包内包含链接。");
                        string relative=entry.FullName.Replace('/','\\');string path=Local(stage,relative);
                        if(relative.EndsWith("\\")){Directory.CreateDirectory(path);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using(Stream input=entry.Open())using(Stream output=new FileStream(path,FileMode.CreateNew))input.CopyTo(output);
                    }
                }
                string[] found=Directory.GetFiles(stage,"mod.ini",SearchOption.AllDirectories);
                if(found.Length!=1)throw new Exception("压缩包需要且只能包含一个 mod.ini。");
                Mod mod=ReadMod(Path.GetDirectoryName(found[0]));string destination=Local(ModsPath,mod.Id);
                var errors=new List<string>();if(Directory.Exists(destination)||Scan(errors).Any(x=>x.Id==mod.Id))throw new Exception("已存在相同 ID 的模组。");
                Config.Enabled[mod.Id]=false;Save();Directory.Move(mod.Directory,destination);return ReadMod(destination);
            }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
        }
        public RuntimeStatus LiveStatus() {
            string file=Path.Combine(Root,"status.json");if(!File.Exists(file)||DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromSeconds(10))return null;
            try{var value=Json.Deserialize<RuntimeStatus>(ReadShared(file));if(value==null||value.schema!=1)return null;
                if(!GameProcessExists(value.pid))return null;return value;
            }catch{return null;}
        }
        public string Check() {
            var errors=new List<string>();var mods=Scan(errors);if(errors.Count>0)throw new Exception(String.Join(Environment.NewLine,errors));Order(mods);
            if(!File.Exists(Config.Game)||!String.Equals(Path.GetExtension(Config.Game),".exe",StringComparison.OrdinalIgnoreCase))throw new Exception("请选择游戏启动 EXE。");
            string runtime=Local(Root,Config.RuntimeLibrary);
            if(!File.Exists(runtime)||!File.Exists(Path.Combine(Root,"runtime","bootstrap.lua")))throw new Exception("Lua 运行时不完整。");
            string proxy=Path.Combine(Path.GetDirectoryName(Config.Game),"xinput1_4.dll");if(!File.Exists(proxy))throw new Exception("XInput 启动入口不存在。");
            string ini=Path.Combine(Path.GetDirectoryName(Config.Game),"azurlua-bootstrap.ini");
            if(!File.Exists(ini))ini=@"E:\APMI_Local\apmi-xinput.ini"; // Existing local installations before the portable release.
            if(!File.Exists(ini)||LoaderSetting(ini,"Enabled")!="1"||!String.Equals(LoaderSetting(ini,"Game"),Path.GetFullPath(Config.Game),StringComparison.OrdinalIgnoreCase)||!String.Equals(LoaderSetting(ini,"Library"),runtime,StringComparison.OrdinalIgnoreCase))throw new Exception("XInput 尚未指向此游戏及 Lua 运行时，请运行安装脚本。");
            return "自检通过："+mods.Count(x=>x.Enabled)+" 个 Lua 模组已启用。";
        }
        public void Launch() { if(!File.Exists(Config.Launcher))throw new Exception("请选择有效的启动器 EXE。");Save();Process.Start(new ProcessStartInfo(Config.Launcher){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(Config.Launcher)}); }
        public Dictionary<string,string> ReadOptions(Mod mod) {
            string file=Path.Combine(Root,"config",mod.Id+".ini");var result=new Dictionary<string,string>();
            if(File.Exists(file))foreach(string raw in ReadShared(file).Split(new[]{"\r\n","\n"},StringSplitOptions.None)){
                string line=raw.Trim();int at=line.IndexOf('=');if(at>0&&!line.StartsWith(";")&&!line.StartsWith("#"))result[line.Substring(0,at).Trim()]=line.Substring(at+1).Trim();
            }return result;
        }
        public HeroEntry[] ReadHeroCatalog() {
            string file=Path.Combine(Root,"state","trial.party","catalog.json");if(!File.Exists(file))return new HeroEntry[0];
            var data=Json.Deserialize<HeroCatalog>(ReadShared(file));return data==null||data.heroes==null?new HeroEntry[0]:data.heroes;
        }
        public void SetUidDisplay(Mod mod,string mode,string value){
            var saved=ReadOptions(mod);SetUidDisplay(mod,mode,value,saved.ContainsKey("name_enabled")&&saved["name_enabled"]=="true",saved.ContainsKey("custom_name")?saved["custom_name"]:"");
        }
        public void SetUidDisplay(Mod mod,string mode,string value,bool replaceName,string displayName){
            if(mode!="original"&&mode!="hide"&&mode!="custom")throw new Exception("未知 UID 显示模式。");
            value=value??"";
            if(mode=="custom"&&(value.Length<1||value.Length>20||value.Any(c=>c<'0'||c>'9')))throw new Exception("自定义 UID 需为 1–20 位数字。");
            displayName=displayName??"";
            if(replaceName&&(String.IsNullOrWhiteSpace(displayName)||displayName.Length>32||displayName.Any(c=>Char.IsControl(c)||c=='<'||c=='>')))throw new Exception("显示名称需为 1–32 个字符，不能包含换行或格式标签。");
            var options=ReadOptions(mod);options["mode"]=mode;if(mode=="custom")options["custom_uid"]=value;options["name_enabled"]=replaceName?"true":"false";if(replaceName)options["custom_name"]=displayName;SaveOptions(mod,options);
        }
        public SkinEntry[] ReadSkinCatalog(){string file=Path.Combine(Root,"state","wardrobe.local","catalog.json");if(!File.Exists(file))return new SkinEntry[0];var data=Json.Deserialize<SkinCatalog>(ReadShared(file));return data==null||data.skins==null?new SkinEntry[0]:data.skins;}
        public VehicleEntry[] ReadVehicleCatalog(){string file=Path.Combine(Root,"state","vehicle.local","catalog.json");if(!File.Exists(file))return new VehicleEntry[0];var data=Json.Deserialize<VehicleCatalog>(ReadShared(file));return data==null||data.schema!=1||data.vehicles==null?new VehicleEntry[0]:data.vehicles.Where(x=>x!=null&&x.id>0).ToArray();}
        public void VehicleCommand(Mod mod,string action,int vehicle){
            if(action!="ride"&&action!="leave")throw new Exception("未知载具操作。");
            if(action=="ride"&&!ReadVehicleCatalog().Any(x=>x.id==vehicle&&x.local_available))throw new Exception("请选择模型已在本地的载具。");
            var options=ReadOptions(mod);if(action=="ride")options["vehicle_id"]=vehicle.ToString(System.Globalization.CultureInfo.InvariantCulture);options["action"]=action;options["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,options);
        }
        public void WardrobeCommand(Mod mod,string action,int hero,int skin){
            if(action!="apply"&&action!="restore")throw new Exception("未知装扮操作。");
            if(action=="apply"&&(hero<=0||skin<=0))throw new Exception("请选择角色及装扮。");
            var values=ReadOptions(mod);if(action=="apply"){values["hero_id"]=hero.ToString();values["clothing_id"]=skin.ToString();}values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,values);
        }
        public RosterCatalog ReadRoster() {
            string file=Path.Combine(Root,"state","trial.party","roster.json");
            if(!File.Exists(file))return new RosterCatalog{slots=new RosterSlot[0]};
            var data=Json.Deserialize<RosterCatalog>(ReadShared(file));
            return data==null||data.slots==null?new RosterCatalog{slots=new RosterSlot[0]}:data;
        }
        public void TrialCommand(Mod mod,string action,int hero,int level,int slot) {
            if(action!="apply"&&action!="restore"&&action!="prepare")throw new Exception("未知试用操作。");
            if(hero<=0||level<1||level>100||slot<0||slot>3)throw new Exception("角色、等级或队伍位置无效（等级范围 1～100）。");
            var values=ReadOptions(mod);values.Remove("mode");values["hero_id"]=hero.ToString();values["level"]=level.ToString();values["slot"]=slot.ToString();
            values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,values);
        }
        public TeamRuntime ReadTeamRuntime(){string file=Path.Combine(Root,"state","trial.party","team.json");return File.Exists(file)?Json.Deserialize<TeamRuntime>(ReadShared(file)):null;}
        public BuildCatalog ReadBuildCatalog(){string file=Path.Combine(Root,"state","trial.party","loadouts.json");var data=File.Exists(file)?Json.Deserialize<BuildCatalog>(ReadShared(file)):null;return data??new BuildCatalog{heroes=new HeroBuild[0],equipment=new EquipmentEntry[0]};}
        public TeamChoice ReadTrialBuild(Mod mod,int slot){
            var v=ReadOptions(mod);Func<string,int,int> get=(key,fallback)=>{int n;return v.ContainsKey(key)&&Int32.TryParse(v[key],out n)?n:fallback;};string p="slot_"+slot+"_";
            var item=new TeamChoice{slot=slot,rank=get(p+"rank",1),grade=get(p+"grade",0),gear_mode=v.ContainsKey(p+"gear_mode")?v[p+"gear_mode"]:"inherit"};
            for(int i=0;i<5;i++){string e=p+"gear_"+(i+1)+"_";item.equipment[i]=new EquipmentChoice{config_id=get(e+"id",0),owned_guid=get(e+"guid",0),level=get(e+"level",0),quality=get(e+"quality",5)};}return item;
        }
        public TrialHotkey ReadTrialHotkey(Mod mod){return ReadHotkey(mod,119);}
        public TrialHotkey ReadHotkey(Mod mod,int fallback){var values=ReadOptions(mod);int key;var binding=new TrialHotkey{key=values.ContainsKey("hotkey_vk")&&Int32.TryParse(values["hotkey_vk"],out key)?key:fallback,control=values.ContainsKey("hotkey_ctrl")&&values["hotkey_ctrl"]=="true",alt=values.ContainsKey("hotkey_alt")&&values["hotkey_alt"]=="true",shift=values.ContainsKey("hotkey_shift")&&values["hotkey_shift"]=="true"};try{binding.Validate();return binding;}catch{return new TrialHotkey{key=fallback};}}
        public FirstPersonOptions ReadFirstPerson(Mod mod){
            var values=ReadOptions(mod);Func<string,double,double> number=(key,fallback)=>{double n;return values.ContainsKey(key)&&Double.TryParse(values[key],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n)?n:fallback;};
            return new FirstPersonOptions{fov=number("fov",75),height_offset=number("height_offset",.12),forward_offset=number("forward_offset",.16),stable_head=!values.ContainsKey("stable_head")||values["stable_head"]=="true"||values["stable_head"]=="1"};
        }
        public void SaveFirstPerson(Mod mod,FirstPersonOptions options,TrialHotkey binding,string action){
            if(action!=null&&action!="apply"&&action!="restore")throw new Exception("未知第一人称操作。");var values=ReadOptions(mod);
            if(action!="restore"){
                if(options==null||binding==null||new[]{options.fov,options.height_offset,options.forward_offset}.Any(x=>Double.IsNaN(x)||Double.IsInfinity(x))||options.fov<50||options.fov>110||options.height_offset<-.3||options.height_offset>.5||options.forward_offset<-.2||options.forward_offset>.3)throw new Exception("视野范围为 50～110 度，机位高度为 -0.30～0.50 米，前移为 -0.20～0.30 米。");
                binding.Validate();var trial=ReadTrialHotkey(new Mod{Id="trial.party"});bool active;Config.Enabled.TryGetValue("trial.party",out active);
                if(active&&binding.key==trial.key&&binding.control==trial.control&&binding.alt==trial.alt&&binding.shift==trial.shift)throw new Exception("此快捷键已用于试用编队，请选择其他按键。");
                Func<double,string> text=n=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture);values["fov"]=text(options.fov);values["height_offset"]=text(options.height_offset);values["forward_offset"]=text(options.forward_offset);values["stable_head"]=options.stable_head?"true":"false";
                values["hotkey_vk"]=binding.key.ToString();values["hotkey_ctrl"]=binding.control?"true":"false";values["hotkey_alt"]=binding.alt?"true":"false";values["hotkey_shift"]=binding.shift?"true":"false";
            }
            if(action!=null){values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");}SaveOptions(mod,values);
        }
        public void SaveTrialTeam(Mod mod,TeamChoice[] slots,TrialHotkey hotkey,string action){
            if(slots==null||slots.Length!=3||slots.Select(x=>x.slot).Distinct().Count()!=3||slots.Any(x=>x.slot<0||x.slot>2||x.hero_id<0||x.level<1||x.level>100))throw new Exception("请为三个位置设置有效角色和等级（1～100）。");
            var selected=slots.Where(x=>x.hero_id>0).ToArray();if(selected.Select(x=>x.hero_id).Distinct().Count()!=selected.Length)throw new Exception("三个位置请选择不同的试用角色。");
            if(action!=null&&action!="apply")throw new Exception("未知编队操作。");hotkey.Validate();
            bool cameraActive;if(Config.Enabled.TryGetValue("camera.firstperson",out cameraActive)&&cameraActive){var cameraKey=ReadHotkey(new Mod{Id="camera.firstperson"},118);if(hotkey.key==cameraKey.key&&hotkey.control==cameraKey.control&&hotkey.alt==cameraKey.alt&&hotkey.shift==cameraKey.shift)throw new Exception("此快捷键已用于第一人称视角，请选择其他按键。");}
            var catalog=ReadBuildCatalog();
            foreach(var item in slots){
                if(item.rank<0||item.rank>12||item.grade<0||item.grade>6||!(new[]{"inherit","none","custom"}.Contains(item.gear_mode))||item.equipment==null||item.equipment.Length!=5)throw new Exception("临阶度、定弦或装备配置无效。");
                var hero=(catalog.heroes??new HeroBuild[0]).FirstOrDefault(x=>x.id==item.hero_id);
                if(hero!=null&&(!(hero.ranks??new BuildStep[0]).Any(x=>x.value==item.rank)||!(hero.grades??new BuildStep[0]).Any(x=>x.value==item.grade)))throw new Exception("所选临阶度或定弦不在该角色的本地配置中。");
                for(int i=0;i<5;i++){var e=item.equipment[i];if(e==null||e.config_id<0||e.owned_guid<0||e.owned_guid>=2000000000||e.level<0||e.level>100||e.quality<1||e.quality>5)throw new Exception("装备等级或品质无效。");
                    if(item.hero_id>0&&item.gear_mode=="custom"&&e.config_id>0){var entry=(catalog.equipment??new EquipmentEntry[0]).FirstOrDefault(x=>x.config_id==e.config_id&&x.owned_guid==e.owned_guid&&x.type==i+1);if(entry==null||e.level>entry.max_level)throw new Exception("装备已变化或超过本地等级上限，请重新选择。");}
                }
            }
            var values=ReadOptions(mod);values["team_schema"]="2";
            foreach(var item in slots){string p="slot_"+item.slot+"_";values[p+"hero"]=item.hero_id.ToString();values[p+"level"]=item.level.ToString();values[p+"rank"]=item.rank.ToString();values[p+"grade"]=item.grade.ToString();values[p+"gear_mode"]=item.gear_mode;for(int i=0;i<5;i++){var e=item.equipment[i];string key=p+"gear_"+(i+1)+"_";values[key+"id"]=e.config_id.ToString();values[key+"guid"]=e.owned_guid.ToString();values[key+"level"]=e.level.ToString();values[key+"quality"]=e.quality.ToString();}}
            values["hotkey_vk"]=hotkey.key.ToString();values["hotkey_ctrl"]=hotkey.control?"true":"false";values["hotkey_alt"]=hotkey.alt?"true":"false";values["hotkey_shift"]=hotkey.shift?"true":"false";
            if(selected.Length>0){values["hero_id"]=selected[0].hero_id.ToString();values["level"]=selected[0].level.ToString();values["slot"]=selected[0].slot.ToString();}
            if(action!=null){values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");}SaveOptions(mod,values);
        }
        public void RestoreTrialTeam(Mod mod){var values=ReadOptions(mod);values["action"]="restore";values["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,values);}
        public void SaveOptions(Mod mod,Dictionary<string,string> values) {
            var ini=new StringBuilder("[options]\r\n");foreach(var p in values.OrderBy(x=>x.Key)){
                if(!Id(p.Key)||p.Value.IndexOfAny(new[]{'\r','\n','\0'})>=0)throw new Exception("配置键或值无效。");ini.Append(p.Key+"="+p.Value+"\r\n");
            }
            Directory.CreateDirectory(Path.Combine(Root,"config"));string file=Path.Combine(Root,"config",mod.Id+".ini");Write(file,ini.ToString(),Encoding.Unicode);WritePrivateProfileString(null,null,null,file);
        }
    }
    internal static class EnglishUi {
        static readonly Dictionary<string,string> Phrases=new Dictionary<string,string> {
            {"AzurLua · 获取与更新模组","AzurLua · Browse and Update Mods"},{"游戏 EXE","Game EXE"},{"启动器（选填）","Launcher (optional)"},
            {"获取模组","Browse Mods"},{"导入 Lua 模组","Import Lua Mod"},{"刷新","Refresh"},{"模组文件夹","Mods Folder"},{"运行日志","Runtime Logs"},{"窗口快捷键","Window Hotkey"},
            {"运行状态","Runtime Status"},{"模块 ID","Module ID"},{"依赖","Dependencies"},{"模组配置","Mod Settings"},{"重载选中模组","Reload Selected Mod"},{"启动前自检","Pre-launch Check"},
            {"打开启动器","Open Launcher"},{"接入启动器","Integrate Launcher"},{"卸载 AzurLua","Uninstall AzurLua"},{"选择","Browse..."},{"选择启动器 EXE","Select Launcher EXE"},
            {"启动器|*.exe","Launcher|*.exe"},{"程序|*.exe","Programs|*.exe"},{"Lua 模组包|*.zip","Lua Mod Package|*.zip"},{"Lua 模组 ZIP|*.zip","Lua Mod ZIP|*.zip"},
            {"AzurLua Mod Manager · 0.2.19","AzurLua Mod Manager · English Fork 0.2.19"},{"等待运行时","Waiting for runtime"},{"未启用","Disabled"},{"运行中","Running"},{"已停用","Disabled"},
            {"已生效","Active"},{"就绪","Ready"},{"运行失败","Failed"},{"正在启动","Starting"},{"依赖未就绪","Dependencies not ready"},{"正在等待对应角色","Waiting for required character"},
            {"保持试用角色","Keeping trial character"},{"同步战斗数据","Syncing combat data"},{"等待大世界","Waiting for open world"},{"准备试用数据","Preparing trial data"},{"创建角色实体","Creating character entity"},
            {"切换主控","Switching active character"},{"还原队伍","Restoring team"},{"待完成角色适配","Character adaptation required"},{"检查接口","Checking interface"},{"还原失败，仍驻留","Restore failed; module remains active"},
            {"Lua 运行时未连接 · 状态过期时不会显示为已加载","Lua runtime is not connected. Stale status is not shown as loaded."},{"游戏 PID ","Game PID "},{" · Unity 主线程 "," · Unity main thread "},{" · Lua "," · Lua "},
            {"入口：","Entry: "},{"尚无当前会话回执。","No status from the current session yet."},{"发现 ","Found "},{" 个 Lua 模组。开关在主线程安全点应用。"," Lua mod(s). Switches apply at a safe point on the main thread."},
            {"尚无模组。点击“导入 Lua 模组”选择单独下载的 ZIP。","No mods found. Click Import Lua Mod to select a downloaded ZIP."},{"已提交：","Queued: "},{"。实际启停结果见运行状态。",". Check Runtime Status for the result."},
            {"已导入 ","Imported "},{"，当前关闭，可勾选启用。",". It is disabled; check it to enable."},{"已打开启动器；请从启动器进入游戏。","Launcher opened. Start the game from the launcher."},{"已自动接入官方启动器；重新打开启动器即可。 ","Official launcher integration is complete. Reopen the launcher. "},
            {"等待官方启动器完全退出后自动接入。 ","Waiting for the official launcher to exit before integrating. "},{"自动接入暂未完成：","Automatic integration is pending: "},{" 可使用接入启动器按钮重试。"," Use Integrate Launcher to retry."},
            {"Lua 文件将在下次启动读取。","Lua files will be loaded on the next game start."},{"已收到停止回执，正在重新加载 ","Stop confirmed. Reloading "},{"未能确认停止，未重新加载：","Could not confirm stop; module was not reloaded: "},{"正在等待停止回执，再重新读取脚本。","Waiting for stop confirmation before reloading the script."},
            {"正在等待此模组的停止回执。","Waiting for this mod to stop."},{"请先选择一个模组。","Select a mod first."},{"请先启用模组。","Enable the mod first."},{"此模组正在重载。","This mod is already reloading."},{"请先停用依赖此模块的模组。","Disable mods that depend on this module first."},
            {"管理器设置无效。","Invalid manager settings."},{"模组正在更新或保存，请稍候重试。","A mod update or save is in progress. Try again shortly."},{"无效模组 ID。","Invalid mod ID."},{"无效模组启用请求。","Invalid mod enable request."},{"无法写入模组启用状态。","Could not save the mod enabled state."},
            {"不支持链接路径：","Linked paths are not supported: "},{"无效包内路径。","Invalid package path."},{"包内路径越界。","Package path escapes its archive destination."},{"mod.ini 超过 16 KiB。","mod.ini exceeds 16 KiB."},{"未知模组分区。","Unknown mod section."},{"清单格式错误。","Invalid manifest format."},
            {"未知或重复字段：","Unknown or duplicate field: "},{"需要 api=azlua1 和合法模组 ID。","Manifest must specify api=azlua1 and a valid mod ID."},{"缺少 Lua 入口文件。","Lua entry file is missing."},{"enabled 必须是 true 或 false。","enabled must be true or false."},{"模组依赖无效。","Invalid mod dependencies."},
            {"重复模组 ID：","Duplicate mod ID: "},{"缺少或未启用依赖：","Missing or disabled dependency: "},{"循环依赖：","Circular dependency: "},{"压缩包文件数超限。","Archive contains too many files."},{"Lua 模组包超过 128 MiB。","Lua mod package exceeds 128 MiB."},{"包内包含链接。","Archive contains a link."},
            {"压缩包需要且只能包含一个 mod.ini。","Archive must contain exactly one mod.ini."},{"已存在相同 ID 的模组。","A mod with this ID already exists."},{"请选择游戏启动 EXE。","Select the game executable."},{"Lua 运行时不完整。","Lua runtime is incomplete."},{"XInput 启动入口不存在。","XInput bootstrap is missing."},{"XInput 尚未指向此游戏及 Lua 运行时，请运行安装脚本。","XInput is not configured for this game and Lua runtime. Run the installer."},
            {"自检通过：","Check passed: "},{" 个 Lua 模组已启用。"," Lua mod(s) enabled."},{"请选择有效的启动器 EXE。","Select a valid launcher executable."},{"启动入口配置不属于当前 AzurLua 安装。","Bootstrap configuration does not belong to this AzurLua installation."},{"写入加载开关失败。","Could not save the loader switch."},
            {"AzurLua 模组管理器","AzurLua Mod Manager"},{"打开管理器","Open Manager"},{"退出管理器","Exit Manager"},{"窗口快捷键…","Window Hotkey..."},{"管理器程序不存在。","Manager executable is missing."},{"此窗口快捷键已被占用，原快捷键保持不变。","That hotkey is already in use. The current hotkey was kept."},
            {"管理器窗口快捷键","Manager Window Hotkey"},{"启用全局快捷键","Enable global hotkey"},{"点击输入框并按下要使用的按键。","Click the box and press the key you want to use."},{"保存","Save"},{"取消","Cancel"},{"窗口快捷键：","Window hotkey: "},{"窗口快捷键已关闭；可从托盘打开管理器。","Window hotkey disabled. Open the manager from the system tray."},
            {"全部","All"},{"未安装","Not installed"},{"已安装","Installed"},{"可更新","Update available"},{"下载并导入","Download and Import"},{"下载","Download"},{"更新","Update"},{"更新到 ","Update to "},{"使用说明","Instructions"},{"最新版本","Latest Version"},{"作者","Author"},{"状态","Status"},{"标签","Tags"},
            {"正在读取模组目录…","Loading mod catalog..."},{"正在下载、校验并处理模组，请稍候…","Downloading, verifying, and installing. Please wait..."},{"已更新至 ","Updated to "},{"；配置和启用状态已保留，旧版已备份。",". Settings and enabled state were preserved; the previous version was backed up."},{"新安装默认关闭；更新保留配置和启用状态，旧版自动备份。","New installs are disabled by default. Updates preserve settings and enabled state, and back up the previous version."},{"已安装相同或更高版本，无需更新。","The same or a newer version is already installed."},{"下载校验失败，原有模组未修改。","Download verification failed. The installed mod was not changed."},{"下载请求失败：","Download request failed: "},{"模组不在下载目录中。","Mod is not in the download catalog."},
            {"启动器接入完成。重新打开官方启动器即可。","Launcher integration is complete. Reopen the official launcher."},{"选择已完全退出的官方启动器 launcher.exe","Select the official launcher executable after it has fully exited."},{"已安装版本发生变化，请刷新后重试。","Installed version changed. Refresh and try again."},{"模组已安装；现有版本和配置已保留。","Mod is already installed. Existing version and settings were kept."},{"停止超时，旧版本未替换。","Stop timed out. The previous version was not replaced."},{"游戏会话已变化，更新已取消。","Game session changed. Update cancelled."},{"游戏运行时未连接，无法确认停止；请退出游戏后更新。","Runtime is disconnected, so stop could not be confirmed. Exit the game before updating."},{"更新包的模组 ID 或版本不匹配。","Update package mod ID or version does not match."},{"更新失败且自动回退未完成，旧版备份：","Update and rollback failed. Previous version backup: "},{"恢复模组启用状态失败，请在管理器重新设置开关；备份：","Could not restore mod switches. Set them again in the manager. Backup: "},{"操作已写入，等待模组读取。","Command saved. Waiting for the mod to read it."},
            {"第一人称视角","First-person View"},{"视野角度（度）","Field of View (degrees)"},{"眼位高度偏移（米）","Eye Height Offset (m)"},{"机位前移（米）","Camera Forward Offset (m)"},{"稳定头部机位（减轻动画晃动）","Stabilize head camera (reduce animation shake)"},{"机位跟随","Camera Follow"},{"恢复 F7","Reset to F7"},{"切换快捷键","Toggle Hotkey"},{"保存配置","Save Settings"},{"进入第一人称","Enter First-person View"},{"还原第三人称","Restore Third-person View"},{"请进入大世界并启用第一人称模组。","Enter the open world and enable the first-person mod."},{"隐藏头部与头发，保留身体；菜单、拍照及演出期间暂停。保存配置不会自动切换视角。","Hides the head and hair while keeping the body visible. Pauses in menus, photo mode, and cutscenes. Saving settings does not switch views."},{" 切换视角。"," toggles the view."},
            {"临阶、定弦与装备","Progression, Tuning, and Gear"},{"临阶度","Progression"},{"定弦","Tuning"},{"临阶 ","Progression "},{"定弦 "," Tuning "},{"装备","Gear"},{"沿用该位置原队员装备","Use the original member's gear in this slot"},{"不装备","No Gear"},{"自定义五个装备槽","Customize all five gear slots"},{"槽位","Slot"},{"装备选择","Gear"},{"等级","Level"},{"品质","Quality"},{"新手","Common"},{"进阶","Uncommon"},{"精良","Rare"},{"史诗","Epic"},{"传奇","Legendary"},{"背包装备沿用现有属性；试用装备可选等级和品质，使用本地主属性与套装效果。\r\n配置随整队应用，使用同一快捷键还原。","Owned gear keeps its current stats. Trial gear can use a selected level and quality with local main stats and set bonuses.\r\nSettings apply to the whole team and use the same hotkey to restore."},{"确定","OK"},{"三个位置分别配置角色、等级、临阶度、定弦与装备；选择“保留原队员”可只替换部分队伍。","Set a character, level, progression, tuning, and gear for each slot. Choose Keep Original to replace only part of the team."},{"原队员位置","Original Slot"},{"试用角色","Trial Character"},{"临阶／定弦／装备","Progression / Tuning / Gear"},{"应用／还原快捷键","Apply / Restore Hotkey"},{"恢复 F8","Reset to F8"},{"应用整队","Apply Team"},{"还原全部队员","Restore Team"},{"保留原队员","Keep Original"},{" · 空位，配置保留"," · Empty; settings kept"},{"空位，跳过","Empty; skipped"},{"等待回执","Waiting for response"},{"原队员","Original"},{"已应用","Applied"},{"已还原","Restored"},{"同步中","Syncing"},{"还原中","Restoring"},{"准备中","Preparing"},{"进入大世界并启用试用编队后可应用。","Enter the open world and enable Trial Party to apply the team."},{"空位自动跳过并保留配置；补齐队员后重新应用即可参与。快捷键保存后生效，启动时不自动应用。","Empty slots are skipped and kept. Apply again after filling the slots. Hotkey changes take effect when saved; the team is not applied automatically at startup."},{"等待编队数据更新：","Waiting for team data: "},{"快捷键已选择；点击保存配置或应用整队后生效。","Hotkey selected. Save settings or apply the team to activate it."},{"配置已保存；","Settings saved; "},{" 应用或还原当前配置。"," applies or restores the current settings."},{"配装","Gear setup"},{"沿用装备","Use current gear"},{"无装备","No gear"},{"位置 ","Slot "},{"空位，配置保留","Empty; settings kept"},{"槽 ","Slot "},
            {"载具 · 本地试用","Vehicle · Local Trial"},{"载具","Vehicle"},{"本地试用，使用游戏原有移动与飞行控制。\nT 下车；也可点击下方按钮恢复角色操控。","Local trial using the game's normal movement and flight controls.\nPress T to dismount, or use the button below to return to character control."},{"骑乘选中载具","Ride Selected Vehicle"},{"下车／还原","Dismount / Restore"},{"请进入大世界并启用载具模组。","Enter the open world and enable the Vehicles mod."},{"等待载具目录：","Waiting for vehicle catalog: "},{"操作已提交，等待游戏回执。","Command submitted. Waiting for a game response."},{"载具试用","Vehicle Trial"},{"本地显示","Local display"},{"资源未下载","Assets not downloaded"},
            {"皮肤装扮 · 本地替换","Outfit · Local Replacement"},{"角色","Character"},{"应用装扮","Apply Outfit"},{"全部还原","Restore All"},{"请进入大世界并启用皮肤装扮模组。","Enter the open world and enable the Wardrobe mod."},{"对应角色加入当前队伍后生效；仅本地显示，可随时还原。","Takes effect when the matching character joins the active team. Local display only; can be restored at any time."},{"请选择装扮。","Select an outfit."},{"装扮目录等待更新：","Waiting for outfit catalog: "},{"皮肤装扮","Wardrobe"},
            {"UID 与玩家名称","UID and Player Name"},{"原始显示","Original Display"},{"隐藏 UID","Hide UID"},{"自定义 UID","Custom UID"},{"UID 显示模式","UID Display Mode"},{"自定义玩家名称","Custom Player Name"},{"显示名称","Display Name"},{"仅修改本机界面显示，真实账号 UID、名称及复制功能仍由游戏提供。\r\n支持个人信息与拍照预览；先勾选此模组，停用可还原。","Changes the local interface only. The game still provides the real account UID, name, and copy feature.\r\nSupports profile and photo previews. Enable this mod first; disable it to restore the original display."},{"全部恢复原始显示","Restore Original Display"},{"预览：UID:","Preview: UID: "},{"预览：隐藏 UID 文字","Preview: UID text hidden"},{"预览：游戏原始 UID","Preview: original in-game UID"},{"玩家名称：","Player name: "},{"玩家名称：使用原始名称","Player name: original"},{"已保存，等待运行时应用。","Saved. Waiting for the runtime to apply it."},{"请在主窗口启用 UID 与玩家名称模组。","Enable the UID and Player Name mod in the main window."},
            {"选择普通按键或 Ctrl / Alt / Shift 组合，避免系统保留快捷键。","Choose a regular key or a Ctrl / Alt / Shift combination. Avoid reserved system hotkeys."},{"无效 UID 显示模式。","Invalid UID display mode."},{"自定义 UID 需为 1–20 位数字。","Custom UID must contain 1–20 digits."},{"显示名称需为 1–32 个字符，不能包含换行或格式标签。","Display name must be 1–32 characters and cannot contain line breaks or markup."},{"未知第一人称操作。","Unknown first-person action."},{"未知编队操作。","Unknown team action."},{"未知装扮操作。","Unknown outfit action."},{"未知试用操作。","Unknown trial action."},{"未知载具操作。","Unknown vehicle action."},{"请选择模型已在本地的载具。","Select a vehicle model that is installed locally."},{"请选择角色及装扮。","Select a character and outfit."},{"请选择有效角色和等级（1～100）。","Choose a valid character and level (1–100)."},{"三个位置请选择不同的试用角色。","Choose a different trial character for each slot."},{"临阶度、定弦或装备配置无效。","Invalid progression, tuning, or gear settings."},{"所选临阶度或定弦不在该角色的本地配置中。","The selected progression or tuning is not available for this character in the local data."},{"装备等级或品质无效。","Invalid gear level or quality."},{"装备已变化或超过本地等级上限，请重新选择。","Gear changed or exceeds the local level limit. Select it again."},{"视野范围为 50～110 度，机位高度为 -0.30～0.50 米，前移为 -0.20～0.30 米。","Field of view must be 50–110 degrees, camera height -0.30–0.50 m, and forward offset -0.20–0.30 m."},{"此快捷键已用于试用编队，请选择其他按键。","This hotkey is already assigned to Trial Party. Choose another key."},{"此快捷键已用于第一人称视角，请选择其他按键。","This hotkey is already assigned to First-person View. Choose another key."}
        };
        static readonly List<KeyValuePair<string,string>> Ordered=Phrases.OrderByDescending(x=>x.Key.Length).ToList();
        internal static string Translate(string value){if(String.IsNullOrEmpty(value))return value;foreach(var phrase in Ordered)value=value.Replace(phrase.Key,phrase.Value);return value;}
        internal static void Apply(Control root){if(root==null)return;root.Text=Translate(root.Text);var list=root as ListView;if(list!=null){foreach(ColumnHeader column in list.Columns)column.Text=Translate(column.Text);foreach(ListViewItem row in list.Items)foreach(ListViewItem.ListViewSubItem cell in row.SubItems)cell.Text=Translate(cell.Text);}var grid=root as DataGridView;if(grid!=null)foreach(DataGridViewColumn column in grid.Columns)column.HeaderText=Translate(column.HeaderText);foreach(Control child in root.Controls)Apply(child);var form=root as Form;if(form!=null)foreach(Form owned in form.OwnedForms)Apply(owned);if(root.ContextMenuStrip!=null)Apply(root.ContextMenuStrip);}
        internal static void Apply(ContextMenuStrip menu){foreach(ToolStripItem item in menu.Items)Apply(item);}
        static void Apply(ToolStripItem item){item.Text=Translate(item.Text);var drop=item as ToolStripDropDownItem;if(drop!=null)foreach(ToolStripItem child in drop.DropDownItems)Apply(child);}
    }
}
