namespace Rotation;

partial class MainWin {
 static bool WorkPreferenceAllowed(PreferenceSpec spec)=>!spec.Id.StartsWith("save.",StringComparison.Ordinal);
 Obj WorkPreferenceList(Obj args){
  string text=McpText(args,"query");var saved=Preferences.Saved;
  return McpObj(("version",Preferences.Version),("items",McpArr(PreferenceCatalog.All
   .Where(s=>WorkPreferenceAllowed(s)&&(text==""||s.Matches(text,saved.Values[s.Id])))
   .Select(s=>McpObj(("id",s.Id),("name",s.Name),("group",s.Group),("kind",s.Kind.ToString()),("unit",s.Unit),
     ("min",s.Kind==PreferenceKind.Number?s.Min:null),("max",s.Kind==PreferenceKind.Number?s.Max:null),
     ("choices",s.Choices==null?null:McpStrings(s.Choices)),("scope",s.Scope),("value",JsonSerializer.SerializeToNode(saved.Values[s.Id])),
     ("default",JsonSerializer.SerializeToNode(s.Default)))))),("desktopOnly","存储、隐私、诊断与声明设置只能在桌面调整。"));
 }
 Obj ApplyWorkSettings(Obj args){
  var g=RequireWork(args,true,true);
  return WorkOnce("apply_workbench_preferences",args,g,()=>{
   WorkRevision(args,true);
   WorkRequire(Preferences.Saved==Preferences.Current&&!Preferences.SafeStart,"请先结束首选项预览或安全启动","busy");
   WorkRequire(McpReadInt(args,"version",-1)==Preferences.Version,"首选项已更改，请重新读取","settings_conflict");
   if(args["values"] is not Obj {Count:>0 and <=128} values)throw McpEditCommands.Bad("需要 1 至 128 项首选项");
   var old=Preferences.Saved;var next=old.Edit();var delta=new Arr();
   foreach(var (id,raw) in values){
    if(!PreferenceCatalog.ById.TryGetValue(id,out var spec)||!WorkPreferenceAllowed(spec))throw new McpException("unsupported_capability","未开放该设置，请查看 read_workbench_preferences");
    if(!spec.Accept(raw,out var clean))throw McpEditCommands.Bad("「"+spec.Name+"」取值无效");
    if(Equals(next[id],clean))continue;
    delta.Add(McpObj(("id",id),("before",JsonSerializer.SerializeToNode(next[id])),("after",JsonSerializer.SerializeToNode(clean))));
    next[id]=clean;
   }
   if(delta.Count>0){
    WorkRequire(!PreferenceKeys.Conflicts(next).Any(),"快捷键与当前设置冲突");
    try{
     var saved=Preferences.Store.Commit(old,next);
     WorkRequire(saved.Conflicts.Count==0,"其他窗口已更改这些设置，请先在桌面核对","settings_conflict");
     Preferences.Accept(saved.Snapshot);
    }catch(Exception e)when(e is IOException or UnauthorizedAccessException){throw new McpException("save_failed","首选项文件不可写，请在桌面检查保存位置");}
   }
   return McpObj(("version",Preferences.Version),("changes",delta));
  });
 }
 async Task<Obj> WorkGuide(Obj args,CancellationToken token){
  WorkRequire(manualSeed!=null,"本版本未装入手册","manual_unavailable");
  var ix=await ManualSession.Load().WaitAsync(token);
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",30,1,100);
  if(args["pageId"]!=null){
   WorkRequire(ix.ById.TryGetValue(McpEditCommands.Text(args,"pageId",512),out var page),"未找到此手册页面");
   return McpObj(("id",page.Id),("name",page.Title),("summary",page.Summary),("kind",page.Kind),("total",page.Rows.Count),
    ("related",McpStrings(page.Related)),("rows",McpArr(page.Rows.Skip(offset).Take(limit).Select(r=>McpObj(("key",r.Key),("label",r.Label),("text",r.Body),("note",r.Side))))));
  }
  var query=McpText(args,"query");
  var hits=ix.Search(query,limit:500,token:token);
  return McpObj(("availablePages",ix.Pages.Length),("matches",hits.Count),("items",McpArr(hits.Skip(offset).Take(limit).Select(h=>
   McpObj(("pageId",h.Page.Id),("name",h.Page.Title),("kind",h.Page.Kind),("key",h.Key),("excerpt",h.Excerpt))))));
 }
 static string WorkSurface(string id)=>id switch{
  "team" or "actions" or "actions.add"=>"inspect_workbench · preview_workbench",
  "difference"=>"arrange_workbench / view.baseline · read_workbench_report / difference · workbench_file / differenceReview",
  "hits"=>"list_hits / where · arrange_workbench / view.hits · read_workbench_report / contacts",
  "analysis" or "log" or "sources" or "targets" or "energy" or "phases" or "reactions"=>"read_workbench_report · list_hits · list_reactions",
  "timeline" or "damage" or "frame"=>"read_frame · list_hits · arrange_workbench / view.seek",
  "optimizer" or "inversion"=>"list_workbench_studies · start_workbench_study · read_workbench_study",
  "advice"=>"analyze_rotation · read_workbench_study",
  "video"=>"analyze_rotation · 在桌面选择供 MCP 分析的录像观察记录",
  "blueprint" or "skills"=>"read_graph · read_timeline · preview_edits · preview_workbench_mod / graph",
  "actor" or "mods" or "enemy" or "elements" or "rules"=>"read_workbench_mods · preview_workbench_mod · apply_workbench_mod",
  "debug"=>"trace_hit · read_frame · focus_item","curves"=>"read_workbench_series · workbench_file / curveCsv, curvePng",
  "battlefield"=>"read_workbench_field · arrange_workbench / view.battlefield","interactive"=>"preview_workbench · run_workbench",
  "inventory"=>"read_workbench_library · start_workbench_study","manual"=>"read_workbench_guide · arrange_workbench / view.guide",
  _=>null
 };
 string WorkRoute(string id)=>id switch{
  "file.new"=>"workbench_file / new","file.open"=>"workbench_file / open","file.saveAs"=>"workbench_file / plan",
  "file.export"=>"workbench_file / report, frame, verification, curveCsv, curvePng, energyReview, gapReview, differenceReview",
  "workspace.import"=>"workbench_file / layoutImport","workspace.export" or "workspace.exportAll"=>"workbench_file / layout",
  "undo" or "redo"=>"workbench_history","layout.undo" or "layout.redo"=>"arrange_workbench / area.history",
  "action.return"=>"preview_workbench / rotation.insert","plan.ignoreEnergy"=>"preview_workbench / simulation.configure",
  "preferences"=>"read_workbench_preferences · apply_workbench_preferences","inventory.workspace"=>"read_workbench_library · arrange_workbench",
  "mods.open" or "mods.actor" or "mods.enemy" or "blueprint.group.delete"=>"read_workbench_mods · preview_workbench_mod",
  "mods.publish"=>"workbench_file / import, bundle · preview_workbench_mod / migrate",
  "blueprint.search"=>"search_node_types · describe_node_type","blueprint.mute"=>"preview_edits / set_node.muted",
  "command.find" or "help.shortcuts"=>"list_workbench_capabilities","run"=>"run_workbench · cancel_job",
  "tools.optimizer" or "tools.inversion"=>"start_workbench_study","tools.debug"=>"trace_hit · focus_item",
  "tools.analysis"=>"analyze_rotation · read_workbench_study",
  "help.runtime"=>"inspect_workbench / runtime · get_context.workbench.runtime",
  "help.manual" or "help.quick"=>"read_workbench_guide · arrange_workbench / view.guide",
  "workspace.add"=>"arrange_workbench / workspace.new","workspace.manage"=>"read_workbench_view",
  "workspace.previous" or "workspace.next"=>"arrange_workbench / workspace.select",
  "workspace.left" or "workspace.right"=>"arrange_workbench / workspace.move","workspace.copy"=>"arrange_workbench / workspace.duplicate",
  "workspace.resume" or "workspace.startup"=>"arrange_workbench / workspace.startup",
  "workspace.rename" or "workspace.close" or "workspace.reopen" or "workspace.reset" or "workspace.template" or
   "area.pin" or "area.close" or "area.maximize"=>"arrange_workbench / "+id,
  "area.splitX" or "area.splitY"=>"arrange_workbench / area.split","area.menu"=>"arrange_workbench / area.change",
  "area.options"=>"arrange_workbench / view.curves, view.battlefield",
  _ when id.StartsWith("editor.")=>"arrange_workbench / area.change",
  _ when WorkspaceTemplates().Any(t=>"workspace."+t.Id==id)=>"arrange_workbench / workspace.activate",
  _=>null
 };
 static string DesktopAction(string id)=>id switch{
  "area.left" or "area.right"=>"在桌面临时收放当前工作区的分区。按 T 收放左侧，按 N 收放右侧，布局和排轴保持不变。",
  "tools.video"=>"本机选择录像并预览识别的动作，确认后再带入排轴。",
  "tools.macro"=>"本机预览并导出按键宏，保存路径由用户选择。",
  "file.recent"=>"只打开本次选择的文件，不读取最近文件记录。",
  "file.lunaris"=>"本机选择 Lunaris 记录、加载蓝图并确认带入副本。助手可用 inspect_lunaris 只读核对已提供的 JSON。",
  "file.lunaris.compare"=>"在桌面并排查看原始逐击与当前方案。助手可用 inspect_lunaris 与 list_hits 分别读取两边。",
  "inventory.open" or "inventory.import"=>"账号选择、原始背包写入和导入确认留在桌面。可按授权档案试配。",
  "inventory.miyoushe" or "inventory.phone"=>"登录验证及手机读入由本人在桌面操作。",
  "tools.mcp"=>"授权与连接由本人控制。","tools.script"=>"不接受外部任意脚本。","mods.volume"=>"分卷归档与冲突修复需在桌面预览。",
  "help.learn" or "help.tutorials"=>"交互课程由学习者在独立练习中完成，助手可搜索手册。",
  "help.licenses" or "help.about"=>"本机说明窗口。","workspace.areas"=>"小窗口抽屉由用户按视口展开。",_=>null
 };
 Obj WorkCapabilities(Obj args){
  var q=McpText(args,"query");
  bool Match(string id,string name)=>(id+" "+name).Contains(q,StringComparison.OrdinalIgnoreCase);
  var tabs=editors.Where(x=>Match(x.Id,x.Title)).Select(x=>McpObj(("id",x.Id),("name",x.Title),("operations",WorkSurface(x.Id))));
  var menu=WorkspaceCommands().Where(c=>Match(c.Id,c.Title)).Select(c=>McpObj(("id",c.Id),("name",c.Title),("menu",c.Path),("keys",c.Keys),
    ("operations",WorkRoute(c.Id)),("desktopOnly",DesktopAction(c.Id)),("uiReason",c.Reason)));
  return McpObj(("workbench",WorkContext(args)),("editors",McpArr(tabs)),("menu",McpArr(menu)),
     ("note","菜单列出对应的业务操作和人工入口。模板内的按钮、手势或弹窗不逐个模拟，参数与限制请查对应命令。"));
 }
}
