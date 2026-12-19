using System;using System.IO;using System.Reflection;using System.Globalization;using System.Windows.Forms;using System.Drawing;using AzLua;
static class FirstPersonUiTests {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static T Field<T>(object form,string name){return (T)form.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);}
 static void Reject(Action action){bool rejected=false;try{action();}catch{rejected=true;}Check(rejected,"Invalid setting was accepted");}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();var store=new Store(Path.GetFullPath(args[0]));var mod=new Mod{Id="camera.firstperson"};var trial=new Mod{Id="trial.party"};var key=new TrialHotkey{key=118};
  Check(store.ReadHotkey(mod,118).key==118&&store.ReadTrialHotkey(trial).key==119,"Camera and team hotkey defaults mixed");
  var settings=store.ReadFirstPerson(mod);Check(settings.fov==75&&settings.height_offset==.12&&settings.forward_offset==.16&&settings.stable_head,"Camera defaults wrong");
  var savedCulture=CultureInfo.CurrentCulture;System.Threading.Thread.CurrentThread.CurrentCulture=new CultureInfo("de-DE");
  settings.fov=83;settings.height_offset=.19;settings.forward_offset=.17;settings.stable_head=false;key.control=true;
  store.SaveFirstPerson(mod,settings,key,null);var options=store.ReadOptions(mod);Check(options["height_offset"]=="0.19"&&!options.ContainsKey("revision"),"Save used local decimal separator or replayed apply");
  store.SaveFirstPerson(mod,settings,key,"apply");string nonce=store.ReadOptions(mod)["revision"];store.SaveFirstPerson(mod,settings,key,null);Check(nonce==store.ReadOptions(mod)["revision"],"Plain save changed action revision");
  var loaded=store.ReadFirstPerson(mod);Check(loaded.height_offset==.19&&loaded.forward_offset==.17&&!loaded.stable_head,"Invariant configuration round trip failed");
  settings.fov=Double.NaN;Reject(()=>store.SaveFirstPerson(mod,settings,key,"apply"));Check(nonce==store.ReadOptions(mod)["revision"],"Invalid settings partially saved");
  store.SaveFirstPerson(mod,null,null,"restore");Check(store.ReadOptions(mod)["action"]=="restore"&&store.ReadOptions(mod)["height_offset"]=="0.19","Restore required valid pending edits or erased saved options");
  nonce=store.ReadOptions(mod)["revision"];store.Config.Enabled["trial.party"]=true;settings.fov=75;
  Reject(()=>store.SaveFirstPerson(mod,settings,new TrialHotkey{key=119},"apply"));Check(nonce==store.ReadOptions(mod)["revision"],"Key conflict saved partially");
  store.Config.Enabled["camera.firstperson"]=true;var team=new[]{new TeamChoice{slot=0},new TeamChoice{slot=1},new TeamChoice{slot=2}};
  Reject(()=>store.SaveTrialTeam(trial,team,new TrialHotkey{key=118,control=true},null));
  System.Threading.Thread.CurrentThread.CurrentCulture=savedCulture;
  using(var form=new FirstPersonForm(store,mod)){
   Check(Field<NumericUpDown>(form,"fov").Value==83&&Field<TextBox>(form,"shortcut").Text=="Ctrl + F7","Saved UI configuration not loaded");
   typeof(FirstPersonForm).GetMethod("CaptureBinding",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{Keys.Control|Keys.F6});
   Check(Field<TextBox>(form,"shortcut").Text=="Ctrl + F6","Custom shortcut recording failed");
   form.Show();Application.DoEvents();using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(Path.Combine(store.Root,"firstperson-ui.png"));}form.Close();
  }
  options=store.ReadOptions(mod);options["fov"]="1e300";options["height_offset"]="NaN";store.SaveOptions(mod,options);
  using(var form=new FirstPersonForm(store,mod))Check(Field<NumericUpDown>(form,"fov").Value==110&&Field<NumericUpDown>(form,"height").Value==.12m,"Damaged or extreme numeric settings crashed UI");
  Console.WriteLine("PASS first-person invariant options, atomic validation/actions, independent defaults, two-way shortcut conflicts, UI reload/key capture and damaged-settings recovery");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
