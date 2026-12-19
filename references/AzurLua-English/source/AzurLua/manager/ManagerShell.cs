using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Security.Principal;
using System.Windows.Forms;

namespace AzLua {
 internal sealed class ManagerWindow : NativeWindow,IDisposable {
  internal const int ShowMessage=0x8000+71;
  internal Action ShowRequested;internal int HotkeyId;
  [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
  [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
  [DllImport("user32.dll")]static extern bool ChangeWindowMessageFilterEx(IntPtr window,uint message,uint action,IntPtr change);
  internal ManagerWindow(string name){CreateHandle(new CreateParams{Caption=name,ExStyle=0x80});ChangeWindowMessageFilterEx(Handle,ShowMessage,1,IntPtr.Zero);}
  internal bool Register(int id,TrialHotkey binding){return RegisterHotKey(Handle,id,0x4000u|(binding.alt?1u:0)|(binding.control?2u:0)|(binding.shift?4u:0),(uint)binding.key);}
  internal void Unregister(int id){if(id!=0)UnregisterHotKey(Handle,id);}
  protected override void WndProc(ref Message message){
   if(message.Msg==ShowMessage||message.Msg==0x312&&message.WParam.ToInt32()==HotkeyId){if(ShowRequested!=null)ShowRequested();return;}base.WndProc(ref message);
  }
  public void Dispose(){Unregister(1);Unregister(2);DestroyHandle();}
 }
 internal sealed class ManagerShell : ApplicationContext {
  readonly Store store;readonly MainForm form;readonly ManagerWindow window;readonly NotifyIcon tray;
  readonly System.Windows.Forms.Timer privilegeTimer=new System.Windows.Forms.Timer{Interval=3000};
  bool exiting,elevationDeclined;TrialHotkey registeredBinding;
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string caption);
  [DllImport("user32.dll")]static extern bool PostMessage(IntPtr window,int message,IntPtr wparam,IntPtr lparam);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
  [DllImport("user32.dll")]static extern bool AllowSetForegroundWindow(uint process);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")]static extern bool BringWindowToTop(IntPtr window);
  [DllImport("user32.dll")]static extern bool AttachThreadInput(uint from,uint to,bool attach);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,int process);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  [DllImport("advapi32.dll")]static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
  [DllImport("advapi32.dll")]static extern bool GetTokenInformation(IntPtr token,int kind,out int value,int length,out int needed);
  internal static bool NeedsElevation(Store source){
   using(var identity=WindowsIdentity.GetCurrent())if(new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))return false;
   string game=source.Config.Game;if(String.IsNullOrWhiteSpace(game))return false;
   foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(game)))using(process){
    IntPtr handle=OpenProcess(0x1000,false,process.Id);if(handle==IntPtr.Zero)continue;
    try{IntPtr token;if(!OpenProcessToken(handle,8,out token))continue;try{int value,needed;if(GetTokenInformation(token,20,out value,4,out needed)&&value!=0)return true;}finally{CloseHandle(token);}}
    finally{CloseHandle(handle);}
   }
   return false;
  }
  static bool Elevate(Store source,bool hidden){
   try{Process.Start(new ProcessStartInfo(Path.Combine(source.Root,"AzurLuaModManager.exe"),(hidden?"--tray":"--show")+" --handoff"){UseShellExecute=true,Verb="runas",WorkingDirectory=source.Root});return true;}
   catch(System.ComponentModel.Win32Exception error){if(error.NativeErrorCode!=1223)throw;return false;}
  }
  internal static string Key(string root){using(var hash=SHA256.Create())return "AzurLua.Manager."+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd('\\').ToUpperInvariant()))).Replace("-","").Substring(0,24);}
  internal static void EnsureRunning(string root,bool show){
   var current=FindWindow(null,Key(root));if(current!=IntPtr.Zero){if(show){uint pid;GetWindowThreadProcessId(current,out pid);AllowSetForegroundWindow(pid);PostMessage(current,ManagerWindow.ShowMessage,IntPtr.Zero,IntPtr.Zero);}return;}
   string exe=Path.Combine(root,"AzurLuaModManager.exe");if(!File.Exists(exe))throw new Exception("管理器程序不存在。");
   Process.Start(new ProcessStartInfo(exe,show?"--show":"--tray"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=root});
  }
  internal static void Run(Store store,bool hidden,bool handoff=false){
   if(!handoff&&FindWindow(null,Key(store.Root))!=IntPtr.Zero){if(!hidden)EnsureRunning(store.Root,true);return;}
   if(NeedsElevation(store)&&Elevate(store,hidden))return;
   bool created;using(var gate=new Mutex(true,"Local\\"+Key(store.Root),out created)){
    if(!created&&handoff){try{created=gate.WaitOne(5000);}catch(AbandonedMutexException){created=true;}}
    if(!created){if(!hidden){for(int i=0;i<20&&FindWindow(null,Key(store.Root))==IntPtr.Zero;i++)Thread.Sleep(100);if(FindWindow(null,Key(store.Root))!=IntPtr.Zero)EnsureRunning(store.Root,true);}return;}
    try{using(var shell=new ManagerShell(store,hidden))Application.Run(shell);}finally{gate.ReleaseMutex();}
   }
  }
  internal ManagerShell(Store source,bool hidden){
   store=source;form=new MainForm(store);window=new ManagerWindow(Key(store.Root));window.ShowRequested=ShowManager;
   var menu=new ContextMenuStrip();menu.Items.Add("Open Manager",null,(s,e)=>ShowManager());menu.Items.Add("Window Hotkey...",null,(s,e)=>ConfigureHotkey());menu.Items.Add("Exit Manager",null,(s,e)=>ExitManager());
   tray=new NotifyIcon{Icon=SystemIcons.Application,Text="AzurLua Mod Manager",ContextMenuStrip=menu,Visible=true};tray.DoubleClick+=(s,e)=>ShowManager();
   form.ManagerHotkeyRequested+=(s,e)=>ConfigureHotkey();
   form.FormClosing+=(s,e)=>{if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;form.Hide();}};
   form.FormClosed+=(s,e)=>ExitThread();
   privilegeTimer.Tick+=(s,e)=>{if(exiting||elevationDeclined||!NeedsElevation(store))return;TryElevation(true);};privilegeTimer.Start();
   try{SetHotkey(store.Config.ManagerHotkey??new TrialHotkey{key=45},store.Config.ManagerHotkeyEnabled,false);}catch(Exception error){form.SetShellStatus(error.Message);}
   if(!hidden)ShowManager();
  }
  internal bool WindowVisible{get{return form.Visible;}}
  internal IntPtr MessageWindow{get{return window.Handle;}}
  internal int RegisteredHotkey{get{return window.HotkeyId;}}
  bool TryElevation(bool hidden){
   try{using(store.LockModChanges()){}if(Elevate(store,hidden)){ExitManager();return true;}elevationDeclined=true;}
   catch(Exception error){form.SetShellStatus(error.Message);elevationDeclined=true;}
   return false;
  }
  internal void ShowManager(){
   if(!exiting&&NeedsElevation(store)&&TryElevation(false))return;
   if(form.IsDisposed)return;form.TopMost=true;form.Show();if(form.WindowState==FormWindowState.Minimized)form.WindowState=FormWindowState.Normal;
   Form target=form;foreach(Form owned in form.OwnedForms)if(owned.Visible)target=owned;
   target.BringToFront();target.Activate();
   if(GetForegroundWindow()==target.Handle||SetForegroundWindow(target.Handle))return;
   uint ignored;uint foreground=GetWindowThreadProcessId(GetForegroundWindow(),out ignored),current=GetCurrentThreadId();
   bool attached=foreground!=0&&foreground!=current&&AttachThreadInput(current,foreground,true);
   try{BringWindowToTop(target.Handle);SetForegroundWindow(target.Handle);target.Activate();}
   finally{if(attached)AttachThreadInput(current,foreground,false);}
  }
  internal void HideManager(){form.Close();}
  internal void SetHotkey(TrialHotkey binding,bool enabled,bool save=true){
   if(enabled)binding.Validate();int previous=window.HotkeyId,next=previous==1?2:1;
   bool same=previous!=0&&registeredBinding!=null&&binding.key==registeredBinding.key&&binding.control==registeredBinding.control&&binding.alt==registeredBinding.alt&&binding.shift==registeredBinding.shift;
   bool added=enabled&&!same;
   if(added&&!window.Register(next,binding))throw new Exception("此窗口快捷键已被占用，原快捷键保持不变。");
   var current=new Store(store.Root).Config;var oldBinding=current.ManagerHotkey;bool oldEnabled=current.ManagerHotkeyEnabled;
   try{if(save){current.ManagerHotkey=binding;current.ManagerHotkeyEnabled=enabled;store.Config=current;store.Save();}}
   catch{if(added)window.Unregister(next);current.ManagerHotkey=oldBinding;current.ManagerHotkeyEnabled=oldEnabled;throw;}
   if(!enabled||!same)window.Unregister(previous);window.HotkeyId=enabled?(same?previous:next):0;registeredBinding=enabled?binding:null;
   tray.Text=enabled?"AzurLua · "+binding:"AzurLua Mod Manager";form.SetShellStatus(enabled?"Window hotkey: "+binding:"Window hotkey disabled; open the manager from the system tray.");
  }
  void ConfigureHotkey(){ShowManager();if(exiting)return;using(var dialog=new ManagerHotkeyForm(new Store(store.Root).Config,(key,enabled)=>SetHotkey(key,enabled)))dialog.ShowDialog(form);}
  internal void ExitManager(){
   try{using(store.LockModChanges()){exiting=true;form.Close();ExitThread();}}
   catch(Exception error){ShowManager();form.SetShellStatus(error.Message);}
  }
  protected override void Dispose(bool disposing){if(disposing){privilegeTimer.Dispose();window.Dispose();tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();form.Dispose();}base.Dispose(disposing);}
 }
 internal sealed class ManagerHotkeyForm:Form {
  internal ManagerHotkeyForm(Settings settings,Action<TrialHotkey,bool> save){
   Text="Manager Window Hotkey";ClientSize=new Size(450,245);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
   var initial=settings.ManagerHotkey??new TrialHotkey{key=45};var enabled=new CheckBox{Text="Enable global hotkey",Checked=settings.ManagerHotkeyEnabled,Left=20,Top=18,Width=300};
   var key=new TextBox{Left=20,Top=55,Width=405,ReadOnly=true,Text=((Keys)initial.key).ToString()};int selected=initial.key;
   var ctrl=new CheckBox{Text="Ctrl",Checked=initial.control,Left=20,Top=98,Width=85};var alt=new CheckBox{Text="Alt",Checked=initial.alt,Left=115,Top=98,Width=85};var shift=new CheckBox{Text="Shift",Checked=initial.shift,Left=210,Top=98,Width=90};
   key.KeyDown+=(s,e)=>{if(e.KeyCode!=Keys.ControlKey&&e.KeyCode!=Keys.ShiftKey&&e.KeyCode!=Keys.Menu){selected=(int)e.KeyCode;key.Text=e.KeyCode.ToString();ctrl.Checked=e.Control;alt.Checked=e.Alt;shift.Checked=e.Shift;}e.SuppressKeyPress=true;};
   var message=new Label{Text="Click the box and press the key you want to use.",Left=20,Top=135,Width=405,Height=45};var apply=new Button{Text="Save",Left=240,Top=195,Width=85};var cancel=new Button{Text="Cancel",Left=340,Top=195,Width=85,DialogResult=DialogResult.Cancel};
   apply.Click+=(s,e)=>{try{save(new TrialHotkey{key=selected,control=ctrl.Checked,alt=alt.Checked,shift=shift.Checked},enabled.Checked);DialogResult=DialogResult.OK;Close();}catch(Exception error){message.Text=error.Message;}};
   Controls.AddRange(new Control[]{enabled,key,ctrl,alt,shift,message,apply,cancel});AcceptButton=apply;CancelButton=cancel;
  }
 }
}
