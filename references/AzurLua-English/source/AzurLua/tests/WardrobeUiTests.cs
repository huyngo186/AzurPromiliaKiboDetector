using System;using System.IO;using System.Linq;using System.Reflection;using System.Text;using System.Windows.Forms;using AzLua;
static class WardrobeUiTests {
 static void Require(bool value,string message){if(!value)throw new Exception(message);}
 static T Field<T>(WardrobeForm form,string name){return (T)typeof(WardrobeForm).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);}
 static string Catalog(bool owned){return "{\"schema\":1,\"skins\":[{\"id\":101010,\"hero_id\":101010,\"hero_name\":\"涂山小玉\",\"name\":\"桃玉衔香\",\"owned\":true},{\"id\":1010101,\"hero_id\":101010,\"hero_name\":\"涂山小玉\",\"name\":\"桃兔绮乐\",\"owned\":false},{\"id\":107003,\"hero_id\":107003,\"hero_name\":\"阿比\",\"name\":\"云间青空\",\"owned\":true},{\"id\":1070031,\"hero_id\":107003,\"hero_name\":\"阿比\",\"name\":\"羽梦颂歌\",\"owned\":"+(owned?"true":"false")+"}]}";}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();string root=Path.GetFullPath(args[0]);var store=new Store(root);string state=Path.Combine(root,"state","wardrobe.local");Directory.CreateDirectory(state);string file=Path.Combine(state,"catalog.json");Store.Write(file,Catalog(false),new UTF8Encoding(false));
  var mod=new Mod{Id="wardrobe.local"};using(var form=new WardrobeForm(store,mod)){
   var heroes=Field<ComboBox>(form,"heroes");var skins=Field<ComboBox>(form,"skins");Require(heroes.Items.Count==2,"Hero filtering failed");Require(((HeroEntry)heroes.SelectedItem).id==101010,"Preferred Tushan selection failed");Require(((SkinEntry)skins.SelectedItem).id==1010101,"Preferred Tushan skin failed");
   heroes.SelectedIndex=1;skins.SelectedIndex=1;Require(((SkinEntry)skins.SelectedItem).id==1070031,"Abi selection failed");
   Store.Write(file,Catalog(true),new UTF8Encoding(false));typeof(WardrobeForm).GetMethod("RefreshState",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);Require(((HeroEntry)heroes.SelectedItem).id==107003&&((SkinEntry)skins.SelectedItem).id==1070031,"Catalog update lost selected hero or skin");
   typeof(WardrobeForm).GetMethod("Send",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{"apply"});var options=store.ReadOptions(mod);Require(options["hero_id"]=="107003"&&options["clothing_id"]=="1070031"&&options["action"]=="apply","Apply command selected wrong skin");string nonce=options["revision"];
   store.WardrobeCommand(mod,"restore",0,0);options=store.ReadOptions(mod);Require(options["action"]=="restore"&&options["revision"]!=nonce&&options["clothing_id"]=="1070031","Restore requires selection or overwrites preferences");
  }
  Console.WriteLine("PASS wardrobe UI hero/skin filtering, defaults, live ownership update preserving selections, correct apply command, restore without selection");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
