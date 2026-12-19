using System;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Windows.Forms;using AzLua;
class ManagerShellTests {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wparam,IntPtr lparam);
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Fails(Action action){try{action();}catch{return;}throw new Exception("Expected hotkey change to fail");}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();string root=Path.GetFullPath(args[0]);var store=new Store(root);
  Check(store.Config.ManagerHotkey.key==45&&store.Config.ManagerHotkeyEnabled,"Default shortcut is not Insert");
  store.Config.ManagerHotkey=new TrialHotkey{key=135,control=true,alt=true,shift=true};store.Save();
  using(var shell=new ManagerShell(store,true)){
   Check(!shell.WindowVisible&&shell.RegisteredHotkey!=0,"Hidden manager did not register its global key");
   int first=shell.RegisteredHotkey;SendMessage(shell.MessageWindow,0x312,new IntPtr(first),IntPtr.Zero);Application.DoEvents();
   Check(shell.WindowVisible,"Registered shortcut did not open the manager");
   shell.HideManager();Application.DoEvents();Check(!shell.WindowVisible,"Close did not retain tray residency");
   SendMessage(shell.MessageWindow,ManagerWindow.ShowMessage,IntPtr.Zero,IntPtr.Zero);Application.DoEvents();
   Check(shell.WindowVisible&&Application.OpenForms.OfType<MainForm>().Count()==1,"IPC activation created duplicate windows");
   Check(Application.OpenForms.OfType<MainForm>().Single().TopMost,"Manager must appear above a topmost game window");
   shell.SetHotkey(new TrialHotkey{key=135,control=true,alt=true,shift=true},true);
   Check(shell.RegisteredHotkey==first,"Saving an unchanged hotkey should keep its registration");
   using(var collision=new ManagerWindow("AzurLua Hotkey Test "+Guid.NewGuid().ToString("N"))){
    Check(collision.Register(1,new TrialHotkey{key=134,control=true,alt=true,shift=true}),"Unable to reserve conflict fixture key");
    Fails(()=>shell.SetHotkey(new TrialHotkey{key=134,control=true,alt=true,shift=true},true));
    Check(shell.RegisteredHotkey==first&&new Store(root).Config.ManagerHotkey.key==135,"Conflict discarded the original binding");
   }
   shell.SetHotkey(new TrialHotkey{key=133,control=true,shift=true},true);
   var saved=new Store(root).Config;Check(saved.ManagerHotkey.key==133&&saved.ManagerHotkey.control&&saved.ManagerHotkey.shift&&!saved.ManagerHotkey.alt,"Custom chord did not persist");
   shell.SetHotkey(saved.ManagerHotkey,false);shell.HideManager();Application.DoEvents();
   SendMessage(shell.MessageWindow,0x312,new IntPtr(first),IntPtr.Zero);Check(!shell.WindowVisible&&shell.RegisteredHotkey==0,"Disabled shortcut still activates");
   shell.SetHotkey(saved.ManagerHotkey,true);
  }
  using(var reopened=new ManagerShell(new Store(root),true)){Check(reopened.RegisteredHotkey!=0&&!reopened.WindowVisible,"Saved chord failed after reopening");}
  File.WriteAllText(Path.Combine(root,"proof.txt"),"PASS default Insert; hidden tray startup; global shortcut activation; window reuse; close-to-tray; unchanged binding; conflict preservation; custom chord persistence; disabled shortcut; reopen and cleanup");
  Console.WriteLine(File.ReadAllText(Path.Combine(root,"proof.txt")));return 0;
 }catch(Exception error){Directory.CreateDirectory(args[0]);File.WriteAllText(Path.Combine(args[0],"error.txt"),error.ToString());Console.Error.WriteLine(error);return 1;}}
}
