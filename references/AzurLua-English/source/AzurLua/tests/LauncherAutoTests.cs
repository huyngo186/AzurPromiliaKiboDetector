using System;using System.IO;using System.Drawing;using System.Threading;using System.Windows.Forms;using AzLua;
class LauncherAutoTests {
 [STAThread]static void Main(string[] args){Application.EnableVisualStyles();string root=Path.GetFullPath(args[0]);string pending=Path.Combine(root,"launcher","auto-pending.json");if(!File.Exists(pending))throw new Exception("Missing pending fixture");
  using(var form=new MainForm(new Store(root+"\\"))){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();var deadline=DateTime.UtcNow.AddSeconds(15);while(File.Exists(pending)&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(20);}if(File.Exists(pending))throw new Exception("Manager did not finish pending integration automatically");form.Close();}
  Console.WriteLine("PASS actual manager automatically retries pending integration with trailing runtime separator");
 }
}
