using System;using System.IO;using System.Reflection;using System.Text;using System.Linq;using System.Windows.Forms;using System.Drawing;using AzLua;
static class VehicleUiTests {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static T Field<T>(object form,string name){return (T)form.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);}
 static void Refresh(object form){form.GetType().GetMethod("RefreshState",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);}
 static void Reject(Action action){bool failed=false;try{action();}catch{failed=true;}Check(failed,"Invalid vehicle request accepted");}
 static void Write(string file,string text){Store.Write(file,text,new UTF8Encoding(false));}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();var store=new Store(Path.GetFullPath(args[0]));var mod=new Mod{Id="vehicle.local"};var folder=Path.Combine(store.Root,"state",mod.Id);Directory.CreateDirectory(folder);var catalog=Path.Combine(folder,"catalog.json");
  Check(store.ReadVehicleCatalog().Length==0,"Missing catalog should wait");
  Write(catalog,"{\"schema\":1,\"vehicles\":[null,{\"id\":-1},{\"id\":500927,\"name\":\"神辉圣蒜鸟\",\"kind\":\"陆行\",\"local_available\":true},{\"id\":500929,\"name\":\"砂糖面团号\",\"kind\":\"飞行\",\"local_available\":true},{\"id\":500999,\"name\":\"未下载载具\",\"kind\":\"飞行\",\"local_available\":false}]}");
  Check(store.ReadVehicleCatalog().Length==3,"Invalid catalog entries not filtered");store.SaveOptions(mod,new System.Collections.Generic.Dictionary<string,string>{{"sentinel","keep"}});
  store.VehicleCommand(mod,"ride",500929);var saved=store.ReadOptions(mod);var nonce=saved["revision"];Check(saved["vehicle_id"]=="500929"&&saved["action"]=="ride"&&saved["sentinel"]=="keep","Ride command/preference preservation");
  Reject(()=>store.VehicleCommand(mod,"ride",500999));Reject(()=>store.VehicleCommand(mod,"ride",1));Reject(()=>store.VehicleCommand(mod,"unknown",500929));Check(store.ReadOptions(mod)["revision"]==nonce,"Rejected request partially changed configuration");
  store.VehicleCommand(mod,"leave",0);saved=store.ReadOptions(mod);Check(saved["vehicle_id"]=="500929"&&saved["action"]=="leave"&&saved["revision"]!=nonce,"Leave depends on selection or erases preference");
  store.Config.Game=System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
  Action<string> status=state=>Write(Path.Combine(store.Root,"status.json"),"{\"schema\":1,\"pid\":"+System.Diagnostics.Process.GetCurrentProcess().Id+",\"runtime\":\"ready\",\"mods\":[{\"id\":\"vehicle.local\",\"state\":\""+state+"\",\"message\":\"测试回执\"}]}");
  status("ready");using(var form=new VehicleForm(store,mod)){
   var choices=Field<ComboBox>(form,"vehicles");Check(choices.Items.Count==3&&((VehicleEntry)choices.SelectedItem).id==500929,"Saved vehicle selection not restored");Check(Field<Button>(form,"ride").Enabled&&!Field<Button>(form,"leave").Enabled,"Ready buttons");
   choices.SelectedIndex=2;Check(!Field<Button>(form,"ride").Enabled,"Unavailable vehicle enabled");choices.SelectedIndex=0;
   status("creating");Refresh(form);Check(!Field<Button>(form,"ride").Enabled&&Field<Button>(form,"leave").Enabled,"Creation cannot be canceled");
   status("active");Refresh(form);Check(Field<Button>(form,"ride").Enabled&&Field<Button>(form,"leave").Enabled,"Active vehicle switch/leave unavailable");
   status("waiting_world");Refresh(form);Check(!Field<Button>(form,"ride").Enabled&&!Field<Button>(form,"leave").Enabled,"Commands enabled before world ready");
   status("ready");Refresh(form);form.Show();Application.DoEvents();using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(Path.Combine(store.Root,"vehicle-ui.png"));}form.Close();
  }
  saved=store.ReadOptions(mod);saved["vehicle_id"]="999999999999999999999999999999999";store.SaveOptions(mod,saved);using(var form=new VehicleForm(store,mod))Check(((VehicleEntry)Field<ComboBox>(form,"vehicles").SelectedItem).id==500927,"Malformed saved ID crashes UI");
  Write(catalog,"{\"schema\":2,\"vehicles\":[{\"id\":500927,\"local_available\":true}]}");Check(store.ReadVehicleCatalog().Length==0,"Unknown catalog version accepted");
  Console.WriteLine("PASS vehicle catalog validation, atomic request rejection, leave without selection, preserved options, ready/creating/active/loading UI states, saved-selection reload and corrupted-ID recovery");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
