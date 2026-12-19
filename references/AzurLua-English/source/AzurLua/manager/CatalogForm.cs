using System;using System.IO;using System.Linq;using System.Drawing;using System.ComponentModel;using System.Diagnostics;using System.Windows.Forms;
namespace AzLua {
 public class CatalogForm:Form {
  readonly ModCatalog service;readonly TextBox search=new TextBox();readonly ListView list=new ListView();readonly Label status=new Label();readonly Button filter=new Button(),download=new Button();CatalogResult data;int mode;bool busy;
  public CatalogForm(Store store):this(new ModCatalog(store.Root)){}
  internal CatalogForm(ModCatalog catalog){
   service=catalog;Text="AzurLua · 获取与更新模组";Size=new Size(960,650);MinimumSize=new Size(760,480);StartPosition=FormStartPosition.CenterParent;BackColor=Color.FromArgb(29,28,32);ForeColor=Color.WhiteSmoke;Font=new Font("Segoe UI",10);
   var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=52,Padding=new Padding(12),WrapContents=false};
   search.Width=220;search.TextChanged+=(s,e)=>Render();bar.Controls.Add(search);
   filter.Text="全部";filter.Click+=(s,e)=>{mode=(mode+1)%4;Render();};bar.Controls.Add(filter);
   bar.Controls.Add(Button("刷新",()=>Run(()=>service.Get(true))));download.Text="下载并导入";
   download.Click+=(s,e)=>{
    if(list.SelectedItems.Count==0)return;var item=(CatalogEntry)list.SelectedItems[0].Tag;
    Run(()=>{
     if(item.updateAvailable){var updated=service.Update(item.id);var next=service.Get(false);next.message="已更新至 "+updated.version+"；配置和启用状态已保留，旧版已备份。";return next;}
     service.Install(item.id);return service.Get(false);
    });
   };bar.Controls.Add(download);
   bar.Controls.Add(Button("使用说明",()=>{if(list.SelectedItems.Count>0)Process.Start(new ProcessStartInfo(((CatalogEntry)list.SelectedItems[0].Tag).Readme){UseShellExecute=true});}));
   list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.BackColor=Color.FromArgb(43,42,47);list.ForeColor=ForeColor;
   list.Columns.Add("模组",210);list.Columns.Add("最新版本",90);list.Columns.Add("作者",130);list.Columns.Add("状态",170);list.Columns.Add("标签",220);
   list.SelectedIndexChanged+=(s,e)=>{if(IsDisposed||Disposing||list.IsDisposed||list.Disposing)return;SyncAction();if(list.SelectedItems.Count>0)status.Text=((CatalogEntry)list.SelectedItems[0].Tag).description;};
   status.Dock=DockStyle.Bottom;status.Height=65;status.Padding=new Padding(12);status.Text="正在读取模组目录…";Controls.Add(list);Controls.Add(status);Controls.Add(bar);Shown+=(s,e)=>Run(()=>service.Get(true));
  }
  bool Matches(CatalogEntry entry){return mode==0||mode==1&&!entry.installed||mode==2&&entry.installed||mode==3&&entry.updateAvailable;}
  void SyncAction(){
   var entry=list.SelectedItems.Count==0?null:(CatalogEntry)list.SelectedItems[0].Tag;
   download.Text=entry!=null&&entry.updateAvailable?"更新到 "+entry.version:entry!=null&&entry.installed?"已安装":"下载并导入";
   download.Enabled=!busy&&entry!=null&&(!entry.installed||entry.updateAvailable);
  }
  Button Button(string text,Action action){var b=new Button{Text=text,AutoSize=true};b.Click+=(s,e)=>{try{action();}catch(Exception error){status.Text=error.Message;}};return b;}
  void Run(Func<CatalogResult> action){
   if(busy)return;busy=true;download.Enabled=false;status.Text="正在下载、校验并处理模组，请稍候…";
   var worker=new BackgroundWorker();worker.DoWork+=(s,e)=>e.Result=action();
   worker.RunWorkerCompleted+=(s,e)=>{
    Action finish=()=>{worker.Dispose();if(IsDisposed||Disposing)return;busy=false;if(e.Error!=null){Render();status.Text=e.Error.Message;return;}data=(CatalogResult)e.Result;Render();status.Text=String.IsNullOrEmpty(data.message)?"新安装默认关闭；更新保留配置和启用状态，旧版自动备份。":data.message;};
    if(IsDisposed||Disposing){worker.Dispose();return;}if(InvokeRequired){try{BeginInvoke(finish);}catch(InvalidOperationException){worker.Dispose();}}else finish();
   };worker.RunWorkerAsync();
  }
  void Render(){
   if(IsDisposed||Disposing)return;download.Enabled=false;if(data==null)return;
   filter.Text=new[]{"全部","未安装","已安装","可更新"}[mode]+" ("+data.mods.Count(Matches)+")";
   string selected=list.SelectedItems.Count==0?null:((CatalogEntry)list.SelectedItems[0].Tag).id;
   list.BeginUpdate();try{
    list.Items.Clear();foreach(var e in data.mods.Where(e=>Matches(e)&&(e.name+" "+e.id+" "+e.author+" "+String.Join(" ",e.tags)).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0)){
     var row=new ListViewItem(new[]{e.name,e.version,e.author,e.installed?(e.updateAvailable?"可更新 · ":"已安装 ")+e.installedVersion:"未安装",String.Join(" · ",e.tags)}){Tag=e};list.Items.Add(row);if(e.id==selected)row.Selected=true;
    }
   }finally{list.EndUpdate();}SyncAction();
  }
 }
}
