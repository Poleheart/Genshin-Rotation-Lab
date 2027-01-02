namespace Rotation;

partial class MainWin {
 bool confirmingDrop;
 static string DropText(J value){
  if(value is not JsonValue scalar||!scalar.TryGetValue<string>(out var s))return "";
  var text=Regex.Replace(s.Length>256?s[..256]:s,@"[\s\p{Cf}\p{Cc}]+"," ").Trim();
  if(text.Length<=56)return text;
  return text[..(char.IsHighSurrogate(text[54])?54:55)]+"…";
 }
 bool ConfirmDrop(Window owner,DropBatch batch,string account=null,InventoryImport preview=null){
  if(confirmingDrop)return false;
  var doc=batch.Data;
  var files=batch.Paths.Select(Path.GetFileName).ToArray();
  string heading,action,description,summary=batch.Summary;
  bool warning=false;
  switch(batch.Kind){
   case FileDestination.Plan:
    heading="打开排轴？";action="打开排轴";
    var title=DropText(doc["title"]);
    summary=(title==""?"":title+"　·　")+$"{doc["team"].AsArray().Count} 人　{doc["steps"].AsArray().Count} 步";
    warning=savedPlanText!=null&&savedPlanText!=previous;
    description=warning?"打开后将替换当前排轴。如需保留未另存的修改，请先取消并另存。":"打开后将替换当前排轴，不会改写原文件。";
    break;
   case FileDestination.Lunaris:
    heading="查看 Lunaris 战斗记录？";action="查看记录";
    var seconds=doc["result"]["elapsed"].D();
    summary=$"{doc["team"].AsArray().Count} 人　{doc["hits"].AsArray().Count:N0} 次命中"+(seconds>0?$"　{seconds:0.##} 秒":"");
    description="先打开逐击核对页。选择「带入为副本」后才会更换当前排轴。";
    break;
   case FileDestination.Release:
    heading="预览蓝图或模组？";action="打开预览";
    summary=doc["assets"] is Arr assets?$"发布包　·　{assets.Count:N0} 个对象":"蓝图与模组";
    description="先检查文件和版本冲突。预览不会安装或覆盖本机内容。";
    break;
   default:
    account=preview?.DropLabel??account;
    var packet=batch.Packet;
    bool wallet=packet.Wallet!=null&&packet.Files.Count==0;
    bool review=preview?.DefaultDropOptions==false||!batch.AllJson||packet.Wallet!=null||packet.Files.Any(f=>f["kameraPart"].Str()=="dates");
    heading=wallet?"查看货币记录？":"导入练度与背包？";
    action=account==null?"确认并选档":review?"打开预览":"确认导入";
    if(string.IsNullOrEmpty(summary))summary=wallet?"货币记录":"背包数据 · 导入前将检查格式";
    description=wallet?"货币数值仅供查看，不写入档案。":
     review?"先核对预览，确认后才会保存。":
     "确认后自动添加新记录，跳过重复项。更新或冲突会先打开预览。";
    if(preview!=null)description="将替换当前预览。"+(review?description:"只自动保存新增记录，有更新或冲突时先核对。");
    break;
  }
  var dialog=Dialog(owner,"确认导入",464,250);
  dialog.ResizeMode=ResizeMode.NoResize;
  dialog.SizeToContent=SizeToContent.Height;dialog.MinHeight=0;
  dialog.MaxHeight=Math.Max(220,DesktopBounds.Visible.Height-32);
  dialog.ShowInTaskbar=false;
  var name=T(files.Length==1?files[0]:$"共 {files.Length} 个文件",White,13,true);
  var card=Col(name);
  if(files.Length>1){
   var names=T(string.Join("、",files.Take(2))+(files.Length>2?" 等":""),Dim,12);
   card.Children.Add(names);
  }
  var info=Para(summary,Blue);card.Children.Add(info);
  var panel=Block(card,Back,9);
  panel.ToolTip=string.Join("\n",files);panel.CornerRadius=new CornerRadius(5);panel.Margin=M(4,9);
  var body=Col(T(heading,White,17,true),panel);
  if(batch.Kind==FileDestination.Inventory)
   body.Children.Add(Para(account==null?"下一步选择或新建目标档案。":"目标档案　"+account,White));
  body.Children.Add(Para(description,warning?Gold:Dim));
  var cancel=Btn("取消",()=>dialog.DialogResult=false);
  var ok=Btn(action,()=>dialog.DialogResult=true,true);
  foreach(var button in new[]{ok,cancel}){button.MinHeight=32;button.MinWidth=85;}
  cancel.IsCancel=true;ok.IsDefault=!warning;
  var controls=Wrap(cancel,ok);controls.HorizontalAlignment=HorizontalAlignment.Right;
  controls.Margin=new Thickness(0,10,2,0);
  dialog.Content=Block(Docked(Scroll(body),bottom:controls),PanelBg,15);
  dialog.PreviewKeyDown+=(_,e)=>{
   if(e.Key!=Key.Escape)return;
   e.Handled=true;dialog.DialogResult=false;
  };
  dialog.Loaded+=(_,_)=>{if(warning)cancel.Focus();else ok.Focus();};
  System.Windows.Automation.AutomationProperties.SetAutomationId(dialog,"drop-confirmation");
  confirmingDrop=true;
  try{return dialog.ShowDialog()==true;}
  finally{confirmingDrop=false;}
 }
}
