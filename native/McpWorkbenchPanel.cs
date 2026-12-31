namespace Rotation;

partial class MainWin {
 void RenderWorkAccess(StackPanel host,bool enabled){
  host.Children.Clear();
  var g=workGrant;
  var modes=new WrapPanel{Margin=M(0,5)};
  foreach(var (id,label,hint) in new[]{
   ("read_only","只读","查看方案与结果，结束本次工作台授权"),
   ("experiment","试验","仅可操作临时副本"),
   ("collaborate","协作","逐批审阅后应用到当前方案"),
   ("full","完全同意","允许连续编辑方案、蓝图副本、模组、布局和首选项，支持试排、定位和优化。方案更改将自动保存。")}){
   bool active=enabled&&(g?.Mode==id||id=="read_only"&&g==null&&mcpDebugId==null&&GrantedDraft==null);
   var button=Btn((active?"✓ ":"")+label,()=>{
    if(workGrant!=g||active&&id!="read_only")return;
    SelectWorkMode(id);
   },active,hint);
   System.Windows.Automation.AutomationProperties.SetAutomationId(button,"workspace:mcp.mode."+id);
   modes.Children.Add(button);
  }
  host.Children.Add(modes);
  if(!enabled){
   host.Children.Add(Para("点击档位即可连接。会记住你的选择，重启后仍需手动开启连接。「完全同意」允许连续编辑和自动保存，请只连接可信客户端。",Dim));
   return;
  }
  string note=g?.Mode switch{
   "experiment"=>"试排和优化均使用临时副本，当前方案保持原样。",
   "collaborate"=>"已开启试排、优化与定位。修改前在这里审阅差异，每批只需批准一次。",
   "full"=>"方案自动保存。切换方案、重连和重启都保留「完全同意」。点「只读」撤权，停止连接仅断开服务。",
   _=>WorkModeName=="自定义"?"已启用单项授权，点「只读」可一并收回。":"当前仅可查询。「完全同意」允许连续编辑并自动保存，包含试排、定位和优化。"
  };
  host.Children.Add(Para(note,g?.Mode=="full"?Gold:Dim));
  if(g==null)return;
  host.Children.Add(Para($"{plan["title"].Str()}   ·   修订 {planRevision}   ·   "+(g.Owner==null?"等待首个客户端":"已绑定客户端")+"   ·   "+(g.Pending==null?g.Mod==null?"暂无提案":"模组待处理":g.Pending.Approved?"已批准，等待应用":"有待处理提案"),Blue));
  if(g.Shelf.Folder!=null||g.Shelf.Files.Count>0)host.Children.Add(Para((g.Shelf.Folder==null?"尚未选择交付位置":"只新建文件   "+g.Shelf.Folder)+"    ·    本次可用文件 "+g.Shelf.Files.Count,Blue));
  if(g.Profile!=null)host.Children.Add(Para("已选练度   "+g.Profile.Caption,Blue));
  if(CurrentRecording is {} clip)
   host.Children.Add(Wrap(Para("本次可分析录像观察 "+clip.Events.Count+" 条，复验 "+(clip.Validation?.Count??0)+" 条",Blue),
    Btn("取消录像选择",()=>ClearRecording(clip))));
  if(g.Mod is {} mod){
   var action=mod.Action switch{"batch"=>"批量修订","revert"=>"回退本批修订","recycle"=>"移入回收站","restore"=>"恢复","revise"=>"发布新修订","migrate"=>"迁移挂载与旧节点","enable"=>"启用","disable"=>"停用","new"=>"新建",_=>"复制"};
   var subject=mod.Action is "batch" or "revert"?mod.Batch.Edits.Count+" 个对象":mod.Item.Type+"   "+mod.Item.Name+"  "+mod.Item.Version;
   host.Children.Add(Para("模组预览   "+action+"   ·   "+subject,mod.NeedsApproval&&!mod.Approved?Gold:Blue));
   if(mod.NeedsApproval){
    string effect=mod.Action=="recycle"?"没有发现引用。移除后可从回收站恢复。":"会更新已注册对象，保留原有排轴快照。可从「记录与回退」撤回。";
    var lines=new List<string>{effect};
    if(mod.Action is "batch" or "revert")foreach(var edit in mod.Batch.Edits)lines.Add(edit.Target.Type+"  "+edit.Target.Name+"   "+edit.Target.Version);
    else lines.Add("对象编号   "+mod.Item.Id);
    foreach(var use in mod.Review["references"]["uses"].AsArray().Take(6))lines.Add("引用   "+use["name"]+"   "+use["location"]);
    if(mod.Review["changes"] is Arr diff)foreach(var row in diff.Take(8))lines.Add(row["field"]+"    "+row["before"]+"  →  "+row["after"]);
    var box=Box(string.Join(Environment.NewLine,lines));box.IsReadOnly=true;box.TextWrapping=TextWrapping.Wrap;box.MaxHeight=148;
    box.AcceptsReturn=true;box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;host.Children.Add(box);
   }
   var controlsMod=new WrapPanel();
   controlsMod.Children.Add(Btn($"查看 {mod.Pages.Rows.Count} 处改动",()=>ShowWorkReview(mod.Pages,mod.Review)));
   if(mod.NeedsApproval&&!mod.Approved)controlsMod.Children.Add(Btn("批准"+action,()=>ReviewWorkMod(g,mod,true),true));
   if(mod.Approved)controlsMod.Children.Add(T("已批准，等待提交   ",Green));
   controlsMod.Children.Add(Btn("放弃模组预览",()=>ReviewWorkMod(g,mod,false)));
   host.Children.Add(controlsMod);
  }
  if(g.Pending is not {} c)return;
  var rows=c.Review["changes"].AsArray();
  var names=WorkCommands.Values.SelectMany(x=>x.Args).GroupBy(a=>a.Id).ToDictionary(k=>k.Key,k=>k.First().Name);
  string Show(J value)=>value==null?"—":value.GetValueKind() switch{ JsonValueKind.True=>"开",JsonValueKind.False=>"关",_=>value.Str() };
  var text=new StringBuilder(string.Join("、",c.Review["actions"].AsArray().Select(x=>x.Str())));
  foreach(var row in rows){
   string field=row["field"].Str();
   text.AppendLine().Append(names.GetValueOrDefault(field,field)).Append("    ").Append(Show(row["before"])).Append("  →  ").Append(Show(row["after"]));
  }
  var area=Box(text.ToString());area.IsReadOnly=true;area.TextWrapping=TextWrapping.Wrap;area.MaxHeight=156;
  area.AcceptsReturn=true;area.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  host.Children.Add(area);
  var controls=new WrapPanel();
  controls.Children.Add(Btn($"查看 {c.Pages.Rows.Count} 处改动",()=>ShowWorkReview(c.Pages,c.Review)));
  if(g.Mode=="collaborate"&&!c.Approved)controls.Children.Add(Btn("批准本批修改",()=>ReviewWork(g,c,true),true));
  controls.Children.Add(Btn("放弃提案",()=>ReviewWork(g,c,false)));
  host.Children.Add(controls);
 }
 bool ReviewWork(WorkGrant g,WorkChange c,bool approve){
  if(g==null||g!=workGrant||c==null||g.Pending!=c||c.Revision!=planRevision||!Mcp.Running)return false;
  if(approve){
   if(g.Mode!="collaborate"||c.Before!=McpHash(plan.ToJsonString()))return false;
   c.Approved=true;
  }else g.Pending=null;
  Mcp.Notify();return true;
 }
}
