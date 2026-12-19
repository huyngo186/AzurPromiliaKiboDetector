using System;using System.IO;using System.Linq;using System.Reflection;using System.Text;using System.Windows.Forms;using AzLua;
static class BuildUiTests {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static T Field<T>(object form,string name){return (T)form.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();var store=new Store(args[0]);var folder=Path.Combine(store.Root,"state","trial.party");Directory.CreateDirectory(folder);
  var catalog=new BuildCatalog{schema=1,heroes=new[]{new HeroBuild{id=101014,ranks=Enumerable.Range(0,13).Select(i=>new BuildStep{value=i,name="临阶 "+i}).ToArray(),grades=new[]{new BuildStep{value=0,name="0"},new BuildStep{value=6,name="6"}}}},equipment=new[]{new EquipmentEntry{type=1,config_id=1468111,name="旷野烈阳",max_level=15,rarity=4},new EquipmentEntry{type=1,config_id=1110111,owned_guid=4,name="游历者之剑",max_level=5,level=2,quality=2},new EquipmentEntry{type=5,config_id=1150211,owned_guid=2,name="戒指",max_level=5,quality=2}}};
  Store.Write(Path.Combine(folder,"loadouts.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(catalog),new UTF8Encoding(false));
  var original=new TeamChoice{slot=0,hero_id=101014};TeamChoice result;
  using(var form=new TrialBuildForm(store,101014,original)){
   var rank=Field<ComboBox>(form,"rank");var grade=Field<ComboBox>(form,"grade");var mode=Field<ComboBox>(form,"mode");var gear=Field<ComboBox[]>(form,"gear");var levels=Field<NumericUpDown[]>(form,"levels");var quality=Field<ComboBox[]>(form,"quality");
   Check(rank.Items.Count==13&&((BuildStep)rank.Items[12]).value==12&&grade.Items.Count==2,"Native rank0..12 choices missing");Check(!gear[0].Enabled,"Inherit mode edits equipment");mode.SelectedIndex=2;rank.SelectedIndex=12;grade.SelectedIndex=1;
   foreach(EquipmentEntry e in gear[0].Items)if(e.config_id==1468111)gear[0].SelectedItem=e;Check(levels[0].Enabled&&levels[0].Maximum==15&&levels[0].Value==15,"Native equipment level cap failed");levels[0].Value=10;quality[0].SelectedIndex=3;
   Check(gear[4].Items.Count==2&&gear[1].Items.Count==1,"Equipment types mixed between slots");foreach(EquipmentEntry e in gear[4].Items)if(e.owned_guid==2)gear[4].SelectedItem=e;Check(!levels[4].Enabled&&!quality[4].Enabled,"Owned item was editable");
   typeof(TrialBuildForm).GetMethod("Accept",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);result=form.Result;
  }
  Check(original.rank==1&&original.gear_mode=="inherit"&&original.equipment[0].config_id==0,"Dialog mutated unsaved configuration");Check(result.rank==12&&result.grade==6&&result.equipment[0].level==10&&result.equipment[4].owned_guid==2,"Independent loadout choices lost");
  result.hero_id=101014;result.level=100;var mod=new Mod{Id="trial.party"};var team=new[]{result,new TeamChoice{slot=1},new TeamChoice{slot=2}};store.SaveTrialTeam(mod,team,new TrialHotkey(),null);var loaded=store.ReadTrialBuild(mod,0);Check(loaded.rank==12&&loaded.grade==6&&loaded.equipment[0].quality==4&&loaded.equipment[4].owned_guid==2&&store.ReadOptions(mod)["slot_0_level"]=="100","Rank12/level100 did not round trip");result.rank=13;bool rejected=false;try{store.SaveTrialTeam(mod,team,new TrialHotkey(),"apply");}catch{rejected=true;}Check(rejected&&store.ReadOptions(mod)["slot_0_rank"]=="12"&&!store.ReadOptions(mod).ContainsKey("revision"),"Invalid rank partially saved or applied");result.rank=12;result.level=101;rejected=false;try{store.SaveTrialTeam(mod,team,new TrialHotkey(),"apply");}catch{rejected=true;}Check(rejected&&store.ReadOptions(mod)["slot_0_level"]=="100"&&!store.ReadOptions(mod).ContainsKey("revision"),"Invalid level partially saved or applied");
  Console.WriteLine("PASS native rank0..12 and level100 selection/save, rank13/level101 rejected atomically, five equipment types, owned gear read-only, native gear cap, independent edit/cancel and round trip");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
