namespace Rotation;

partial class MainWin {
 sealed record ViewOp(string Op,string Name,WorkArg[] Args,Action<Obj> Execute,string Hint=null){
  internal Obj Describe(string target="view")=>McpObj(("op",Op),("name",Name),("target",target),("permission","full"),
   ("parameters",McpArr(Args.Select(a=>a.Describe()))),("hint",Hint));
 }
 sealed class ViewHistory {
  internal readonly Stack<Area> Undo=new(),Redo=new();
 }
 static bool RetainWorkArea(Area a)=>a.Frozen!=null||a.Live?.Content switch{
  BlueprintPane doc=>doc.Session.Dirty||doc.WorkspaceChildren().Any()||doc.EditingChildOrDragging,
  StudyWorkspace study=>study.HasWork,
  InteractivePane input=>input.IsOwner&&(input.desk.Changed||input.desk.Recording||input.Walk!=null||input.Aiming!=null),
  _=>false
 };
 void CheckWorkRemove(IEnumerable<Area> removing){
  foreach(var a in removing){
   WorkRequire(!RetainWorkArea(a),"分区中有草稿、冻结对照或未完成录制。请先在桌面处理，或新开工作区","unsaved_editor");
   WorkRequire(a.Live?.Content is not Border task||!optTasks.ContainsKey(task),"分区仍在优化，请等待任务结束","busy");
  }
 }
 Obj WorkViewState(){
  var leaves=new Arr();var splits=new Arr();
  void Visit(Area a,string branch){
   if(a.A!=null){
    splits.Add(McpObj(("branch",branch),("across",a.Across),("ratio",a.Ratio)));
    Visit(a.A,branch+"A");Visit(a.B,branch+"B");return;
   }
   var slot=McpObj(("index",leaves.Count),("branch",branch),("editor",a.Editor),("maximized",maximized==a),
    ("visible",a.Panel!=null&&(maximized==null||a==maximized)&&(!compactMode||showAllCompact||a==currentTab.CompactLeaf)),
    ("protected",RetainWorkArea(a)),("frozen",a.Frozen!=null));
   if(a.Live?.Content is CurvePane pane&&pane.book!=null)slot["curves"]=pane.WorkView();
   if(a.Live?.Content is BattlefieldPane map){slot["layers"]=WorkLayers(map.settings);slot["playing"]=map.Playing;}
   if(ViewLens(a) is {} lens){
    var condition=lens.Current;
    slot["hitFilter"]=condition.Describe();slot["hasKeyword"]=condition.Query!="";
    slot["filterRevision"]=McpHash(condition.Describe(true).ToJsonString());
   }
   leaves.Add(slot);
  }
  Visit(workspace,"root");
  static Obj Tab(WorkspaceTab t)=>McpObj(("id",t.Id),("name",t.Name),("source",t.Source));
  var s=McpObj(("tabs",McpArr(workspaceBook.Tabs.Select(Tab))),("current",currentTab.Id),("areas",leaves),("splits",splits),
   ("closed",McpArr(workspaceBook.Closed.Select(Tab))),("reportRevision",reportRevision),("compact",compactMode));
  s["personal"]=McpArr(workspaceBook.Templates.Select(Tab));s["fixedStartup"]=workspaceBook.Startup.Count>0;
  s["baselineRevision"]=baselineRevision;s["hasBaseline"]=baselineSample!=null&&baselineSample.Document==planDocument;
  s["layoutId"]=McpHash(s.ToJsonString());s["documentId"]=WorkDocument;s["revision"]=planRevision;s["frame"]=current;
  return s;
 }
 Obj ReadWorkView(){
  var s=WorkViewState();
  s["templates"]=McpArr(WorkspaceTemplates().Select(t=>McpObj(("id",t.Id),("name",t.Name),("purpose",t.Purpose))));
  s["editors"]=McpArr(editors.Select(t=>McpObj(("id",t.Id),("name",t.Title),("group",t.Group))));
  s["commands"]=McpArr(WorkViewOps().Select(x=>x.Describe()));
  return s;
 }
 Obj ChangeWorkView(Obj args){
  var g=RequireWork(args,full:true);
  return WorkOnce("arrange_workbench",args,g,()=>{
   WorkRevision(args,true);
   WorkRequire(!switchingWorkspace&&dragArea==null&&activeStepDrag==null&&
     !(Keyboard.FocusedElement is TextBox box&&box.IsKeyboardFocusWithin&&!box.IsReadOnly),"请先完成当前编辑或拖动","busy");
   WorkRequire(McpText(args,"layoutId")==WorkViewState()["layoutId"].Str(),"目标分区或报告已变，请重新查询 read_workbench_view","layout_conflict");
   var op=WorkViewOps().FirstOrDefault(x=>x.Op==McpText(args,"op"));
   if(op==null)throw new McpException("unknown_operation","请用 read_workbench_view 查询布局操作");
   var parameters=args.ContainsKey("parameters")?args["parameters"] as Obj:new Obj();
   WorkCheck(parameters,op.Args);
   var before=currentTab.Back.LastOrDefault();var tab=currentTab;
   op.Execute(parameters);
   if(tab==currentTab&&before!=priorLayout&&priorLayout!=null&&op.Op is "workspace.reset" or "area.change" or "area.split" or "area.close" or "area.resize"){
    if(!g.Layouts.TryGetValue(tab.Id,out var h))g.Layouts[tab.Id]=h=new();
    if(h.Undo.Count>0&&h.Undo.Peek()!=before)h.Undo.Clear();
    h.Undo.Push(priorLayout);h.Redo.Clear();
   }
   var response=WorkViewState();response["op"]=op.Op;return response;
  });
 }
 static Obj WorkLayers(BattlefieldSettings b)=>McpObj(("grid",b.Grid),("names",b.Names),("aura",b.Aura),("facing",b.Facing),
  ("bodies",b.Bodies),("objects",b.Objects),("fields",b.Fields),("threats",b.Threats),("attacks",b.Attacks),("damage",b.Damage),
  ("solo",b.Solo),("trails",b.Trails),("follow",b.Follow),("hold",b.Hold),("speed",b.Speed));
 IEnumerable<ViewOp> WorkViewOps(){
  var index=WorkInt("area","分区序号",0,255,true);
  var editor=WorkString("editor","编辑器",64,true,editors.Select(x=>x.Id).ToArray());
  var tabId=WorkString("id","标签编号",128,true);
  Area Leaf(Obj p)=>workspace.Leaves().ElementAtOrDefault(p["area"].I())??throw new McpException("area_not_found","找不到此分区");
  static void Done(bool yes)=>WorkRequire(yes,"当前状态无法完成切换，请检查工作区数量、草稿或输入","workspace_unavailable");
  yield return new("workspace.activate","切换内置布局",[WorkString("template","预设",64,true,WorkspaceTemplates().Select(t=>t.Id).ToArray())],
   p=>Done(ActivateWorkspace(p["template"].Str())),"优先复用已打开的同类标签。");
  yield return new("workspace.new","新建工作区",[editor],p=>{
   var root=new Area(EditorTitle(p["editor"].Str()));Done(AddWorkspace(new WorkspaceTab{Name=root.Kind,Source="custom",Root=root,Original=CloneTree(root)}));
  });
  yield return new("workspace.select","切换标签",[tabId],p=>Done(SwitchWorkspace(workspaceBook.Tabs.FirstOrDefault(t=>t.Id==p["id"].Str()))));
  foreach(string key in new[]{"workspace.rename","workspace.template"}){
   bool template=key=="workspace.template";
   yield return new(key,template?"保存个人模板":"重命名当前工作区",[WorkString("name","名称",40,true)],p=>{
    string issue=NameWorkspace(currentTab,p["name"].Str(),template);WorkRequire(issue=="",issue);
   });
  }
  yield return new("workspace.personal","从个人模板新建工作区",[tabId],p=>{
   var item=workspaceBook.Templates.FirstOrDefault(x=>x.Id==p["id"].Str())??throw McpEditCommands.Bad("模板不存在");
   Done(AddWorkspace(new(){Name=item.Name,Source="personal",Root=CloneTree(item.Root),Original=CloneTree(item.Root)}));
  });
  yield return new("workspace.startup","固定当前标签组或恢复上次退出布局",[WorkBool("fixed","固定为启动布局",true)],p=>{
   WorkRequire(!workspaceReadOnly,"当前为临时布局");SetStartupGroup(p["fixed"].Yes());
  });
  yield return new("workspace.reset","恢复当前工作区",[],p=>{CheckWorkRemove(workspace.Leaves());ResetWorkspace();});
  yield return new("area.pin","固定当前帧或取消固定",[index,WorkBool("enabled","固定",true)],p=>{
   var a=Leaf(p);if((a.Frozen!=null)==p["enabled"].Yes())return;
   var reason=PinRestriction(a);WorkRequire(string.IsNullOrEmpty(reason),reason);
   ToggleComparison(a);Done((a.Frozen!=null)==p["enabled"].Yes());
  });
  yield return new("workspace.duplicate","复制当前工作区",[],p=>Done(DuplicateWorkspace(currentTab)));
  yield return new("workspace.move","移动当前标签",[WorkInt("index","新位置",0,MaxWorkspaceTabs-1,true)],
   p=>Done(workspaceBook.Tabs.IndexOf(currentTab)==p["index"].I()||MoveWorkspace(currentTab,p["index"].I())));
  yield return new("workspace.close","关闭当前工作区",[],p=>{CheckWorkRemove(workspace.Leaves());Done(CloseWorkspace(currentTab));});
  yield return new("workspace.reopen","重新打开已关闭标签",[tabId],p=>Done(ReopenWorkspace(workspaceBook.Closed.FirstOrDefault(t=>t.Id==p["id"].Str()))));
  yield return new("area.change","更改编辑器",[index,editor],p=>{
   var leaf=Leaf(p);CheckWorkRemove([leaf]);ChangeArea(leaf,EditorTitle(p["editor"].Str()));Done(leaf.Editor==p["editor"].Str());
  });
  yield return new("area.split","拆分分区",[index,editor,WorkBool("across","左右拆分，关闭为上下",true)],p=>{
   var leaf=Leaf(p);WorkRequire(CanBranch(leaf),"超过分区数或嵌套限制");
   DivideArea(leaf,p["across"].Yes(),EditorTitle(p["editor"].Str()));Done(leaf.B!=null);
  });
  yield return new("area.maximize","最大化或还原分区",[index,WorkBool("enabled","最大化",true)],p=>{
   var leaf=Leaf(p);if(p["enabled"].Yes()){if(maximized!=leaf)MaxArea(leaf);}else if(maximized!=null){WorkRequire(maximized==leaf,"请指定当前最大化的分区");MaxArea(leaf);}
  });
  yield return new("area.close","合并掉此分区",[index],p=>{
   var leaf=Leaf(p);WorkRequire(leaf!=workspace,"至少保留一个分区");CheckWorkRemove([leaf]);CloseArea(leaf);
  });
  yield return new("area.resize","调整分隔线",[WorkString("branch","分隔线编号",32,true),new("ratio","第一侧占比","number",true,.05,.95)],p=>{
   var id=p["branch"].Str();WorkRequire(id.StartsWith("root",StringComparison.Ordinal),"分隔线编号来自 splits");
   var node=workspace;
   foreach(char c in id[4..])node=(c=='A'?node.A:c=='B'?node.B:null)??throw new McpException("area_not_found","找不到此分隔线");
   WorkRequire(node.A!=null,"没有可调整的分隔线");double value=p["ratio"].D();if(node.Ratio==value)return;
   priorLayout=CopySplits(workspace);node.Ratio=value;ArrangeAreas();
  });
  yield return new("area.history","撤销或重做本会话的分区调整",[WorkString("direction","方向",8,true,["undo","redo"])],p=>{
   var back=p["direction"].Str()=="undo";
   if(!workGrant.Layouts.TryGetValue(currentTab.Id,out var history))throw new McpException("history_conflict","本会话尚未调整此工作区");
   var from=back?history.Undo:history.Redo;var to=back?history.Redo:history.Undo;
   var source=back?currentTab.Back:currentTab.Forward;var dest=back?currentTab.Forward:currentTab.Back;
   WorkRequire(from.Count>0&&source.Count>0&&source[^1]==from.Peek(),"手工布局调整优先，请在桌面撤销","history_conflict");
   CheckWorkRemove(workspace.Leaves().Except(source[^1].Leaves()));MoveLayout(back);from.Pop();to.Push(dest[^1]);
  });
  yield return new("view.guide","在手册中打开指定页面",[WorkString("pageId","手册页面",512,true),WorkString("key","段落编号",128)],p=>{
   var ix=ManualSession.Load();
   WorkRequire(ix.IsCompletedSuccessfully&&ix.Result.ById.ContainsKey(p["pageId"].Str()),"请先用 read_workbench_guide 查询手册并核对 pageId");
   ShowGuide(new(p["pageId"].Str(),p["key"].Str()));
  });
  yield return new("view.baseline","记录或清除对照基准",[WorkString("action","操作",16,true,["capture","clear"])],p=>{
    WorkRequire(reportedDocument==planDocument&&(baselineSample==null||baselineSample.Document==planDocument),
      "当前样本或基准属于另一份方案，请先在桌面核对。","revision_conflict");
    RecordBaseline(p["action"].Str()=="clear");
  },"只保留本次会话的逐击摘要，read_workbench_report 的 difference 可按组读取。");
  yield return new("view.hits","筛选逐击伤害",[index,..HitSelection.Fields],p=>{
   var a=Leaf(p);var lens=ViewLens(a);
   WorkRequire(lens!=null&&a.Frozen==null,"请先打开未冻结的逐击伤害或综合分析分区。","workspace_unavailable");
   var spec=p.Copy().AsObject();spec.Remove("area");
   var condition=HitSelection.Parse(spec);
   RevealArea(a);
   if(a.Live.Content==viewHost)tabs.SelectedIndex=1;
   else if(a.Live.Content is TabControl group)group.SelectedIndex=1;
   lens.Apply(condition);SaveWorkspace();
  },"替换本分区的条件。只传 area 可清除；逐击条件与 list_hits 的 where 相同。");
  yield return new("view.seek","定位逐帧、战场和曲线",[WorkInt("frame","帧",0,MaxPlanFrames,true)],p=>{
   int f=p["frame"].I();WorkRequire(result!=null&&f<=chart.Total,"该帧超出当前报告范围","no_result");PauseReportViews();Seek(f);
  });
  yield return new("view.curves","选取数据曲线及试排对照",[index,new("ids","曲线编号列表","array",true,1,16),WorkString("compareRunId","同帧长的试排 B",96),
   WorkString("scale","纵轴显示",12,false,["units","relative","overlay"]),WorkBool("seconds","以秒显示"),WorkInt("fromFrame","起始帧",0,MaxPlanFrames),WorkInt("toFrame","结束帧",0,MaxPlanFrames)],p=>{
    var leaf=Leaf(p);if(leaf.Frozen!=null||leaf.Live?.Content is not CurvePane pane||pane.book==null||pane.book!=WorkSeries(null))throw new McpException("no_series","请选择显示当前报告的数据曲线分区");
    var a=WorkSeriesSelection(pane.book,p["ids"]);
    int lo=p["fromFrame"].I(),hi=p["toFrame"].I(pane.book.End);
    WorkRequire(lo<hi&&hi<=pane.book.End,"请选择报告有效帧区间");
    CurveBook trial=null;CurveItem[] other=null;
    if(p["compareRunId"]!=null){
     trial=WorkSeries(WorkRun(workGrant,p["compareRunId"].Str()));other=WorkSeriesSelection(trial,p["ids"]);
     WorkRequire(pane.book.End==trial.End&&a.Select(x=>x.Unit).SequenceEqual(other.Select(x=>x.Unit)),"对照曲线需要相同帧长和单位","incompatible_series");
    }
    pane.ReplaceLines(a);if(other!=null)pane.CompareTrial(trial,other);
    if(p["scale"]!=null)pane.Mode(p["scale"].Str());if(p["seconds"]!=null)pane.TimeUnit(p["seconds"].Yes());
    pane.plot.Range(lo,hi);
   },"从 read_workbench_series 读取曲线编号。试排 B 的附加曲线不存入下次布局。");
  yield return new("view.battlefield","战场图层与回放",[index,
   ..WorkLayers(new()).Where(p=>p.Value.GetValueKind() is JsonValueKind.False or JsonValueKind.True).Select(p=>WorkBool(p.Key,p.Key)),
   WorkInt("hold","命中保留帧",1,120),new("speed","回放速度","number",false,.1,4),WorkBool("play","播放")],p=>{
    var leaf=Leaf(p);
    if(leaf.Frozen!=null||leaf.Live?.Content is not BattlefieldPane pane||result==null)throw new McpException("no_result","请选择显示当前报告的二维战场");
    var b=pane.settings;
    bool On(string name,bool old)=>p.ContainsKey(name)?p[name].Yes():old;
    b.Grid=On("grid",b.Grid);b.Names=On("names",b.Names);b.Aura=On("aura",b.Aura);b.Facing=On("facing",b.Facing);
    b.Bodies=On("bodies",b.Bodies);b.Objects=On("objects",b.Objects);b.Fields=On("fields",b.Fields);b.Threats=On("threats",b.Threats);b.Attacks=On("attacks",b.Attacks);
    b.Damage=On("damage",b.Damage);b.Solo=On("solo",b.Solo);b.Trails=On("trails",b.Trails);b.Follow=On("follow",b.Follow);
    b.Hold=p["hold"].I(b.Hold);b.Speed=p["speed"].D(b.Speed);pane.ChangeLayers();
    if(p["play"]!=null&&p["play"].Yes()!=pane.Playing)pane.TogglePlay();
   });
 }
}
