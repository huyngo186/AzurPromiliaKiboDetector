using System;using System.IO;using System.Reflection;using System.Windows.Forms;using AzLua;
static class UidUiTests {
 static void Require(bool value,string message){if(!value)throw new Exception(message);}
 static T Field<T>(UidForm form,string name){return (T)typeof(UidForm).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();var store=new Store(Path.GetFullPath(args[0]));var mod=new Mod{Id="uid.display"};
  using(var form=new UidForm(store,mod)){
   var mode=Field<ComboBox>(form,"mode");var value=Field<TextBox>(form,"value");Require(mode.SelectedIndex==1&&!value.Enabled,"Default hide mode failed");
   mode.SelectedIndex=2;value.Text="0000012345";typeof(UidForm).GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);
   var options=store.ReadOptions(mod);Require(options["mode"]=="custom"&&options["custom_uid"]=="0000012345","Custom UID lost leading zeroes");
   Require(Field<Label>(form,"preview").Text.Contains("UID:0000012345"),"Preview failed");
   var rename=Field<CheckBox>(form,"rename");var name=Field<TextBox>(form,"nameValue");rename.Checked=true;name.Text="星原旅人";typeof(UidForm).GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);
   options=store.ReadOptions(mod);Require(options["name_enabled"]=="true"&&options["custom_name"]=="星原旅人","Unicode player name was not saved");Require(Field<Label>(form,"preview").Text.Contains("星原旅人"),"Player-name preview failed");
  }
  foreach(string bad in new[]{"","12a","１２３","123456789012345678901","12\n34","<b>1"}){bool rejected=false;try{store.SetUidDisplay(mod,"custom",bad);}catch{rejected=true;}Require(rejected,"Invalid UID accepted");}
  store.SetUidDisplay(mod,"original","");Require(store.ReadOptions(mod)["custom_uid"]=="0000012345","Restore erased saved custom UID");
  Require(store.ReadOptions(mod)["name_enabled"]=="true","UID-only change lost name preference");
  foreach(string bad in new[]{"","  ","<b>Player", "a\nb",new String('a',33)}){bool rejected=false;try{store.SetUidDisplay(mod,"hide","",true,bad);}catch{rejected=true;}Require(rejected,"Invalid name accepted");Require(store.ReadOptions(mod)["mode"]=="original","Invalid name partially saved UID options");}
  store.SetUidDisplay(mod,"original","",false,"");Require(store.ReadOptions(mod)["custom_name"]=="星原旅人","Disabling custom name erased saved text");
  using(var form=new UidForm(store,mod))Require(Field<ComboBox>(form,"mode").SelectedIndex==0,"Saved original mode not loaded");
  Console.WriteLine("PASS UID UI modes, preview, leading zeroes, validation, restore preserving custom UID");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}
