namespace Rotation;

partial class MainWin {
 // Only count the launch of these dialogs/commands. No arguments, paths, UID,
 // searches, document names, timestamps, or destructive actions enter the ranking.
 static readonly string[] frequentCommands=[
   "file.open","inventory.import","tools.analysis","file.saveAs","inventory.open","tools.video",
   "tools.optimizer","tools.macro","file.export","inventory.workspace","inventory.miyoushe","file.lunaris",
   "inventory.phone","tools.debug","tools.inversion","tools.mcp","mods.actor","mods.enemy","file.new"];
 int CommandFrequency(string id)=>workspaceBook.FixedCommandOrder?0:workspaceBook.CommandUses.GetValueOrDefault(id);
 void RecordCommandUse(string id){
   if(workspaceBook==null||workspaceReadOnly||workspaceBook.FixedCommandOrder||InLesson||!frequentCommands.Contains(id))return;
   var uses=workspaceBook.CommandUses;
   // Keep counters bounded and allow a change in habits to displace old preferences.
   if(uses.GetValueOrDefault(id)>=1000){
    foreach(var key in uses.Keys.ToArray()){
     if(uses[key]<2)uses.Remove(key);else uses[key]/=2;
    }
   }
   uses[id]=uses.GetValueOrDefault(id)+1;
 }
 IEnumerable<WorkCommand> SuggestedCommands(Dictionary<string,WorkCommand> commands)=>
    frequentCommands.Where(id=>!workspaceBook.Favorites.Contains(id)&&commands.ContainsKey(id))
     .OrderByDescending(CommandFrequency).Select(id=>commands[id]);
 sealed record WorkCommand(string Id,string Title,string Menu,string Scope,Action Run,string Keys="",string Reason="",string Aliases=""){
   internal string Path=>Menu+"  ›  "+Title;
   internal bool Enabled=>string.IsNullOrEmpty(Reason);
   internal string Help=>CommandHelp(Id,Title,Aliases);
   internal string Tip=>(Help is {Length:>0} hint?hint+"\n":"")+Path+"　·　"+Scope+(Keys==""?"":"　"+Keys)+(Enabled?"":"\n"+Reason);
 }
 Area lastWorkspaceArea;
 Area CommandArea(){
   if(workspace==null)return null;
   if(maximized!=null)return maximized;
   var leaves=workspace.Leaves().Where(a=>a.Panel?.IsVisible==true).ToList();
   if(leaves.Count==0)leaves=workspace.Leaves().ToList();
   return leaves.FirstOrDefault(a=>a.Panel?.IsMouseOver==true)
     ??leaves.FirstOrDefault(a=>a.Panel?.IsKeyboardFocusWithin==true)
     ??leaves.FirstOrDefault(a=>a==lastWorkspaceArea)
     ??leaves.FirstOrDefault(a=>a.Kind=="综合分析")??leaves.Last();
 }
 internal static string ShortcutLabel(string id,string fallback=""){
   string key=shortcutName?.Invoke(id);
   return string.IsNullOrWhiteSpace(key)?fallback:key;
 }
 static bool WorkspaceMatch(string id,KeyEventArgs e,Key key,ModifierKeys modifiers)=>
   shortcutMatches?.Invoke(id,e)??(e.Key==key&&Keyboard.Modifiers==modifiers);
 static readonly (string id,Key key)[] editorKeys=[
   ("battlefield",Key.V),("curves",Key.G),("debug",Key.J),("rules",Key.R),
   ("inversion",Key.I),("optimizer",Key.O),("actions.add",Key.A),("blueprint",Key.B)];
 static string AreaHint(string title,int index){
   var id=EditorId(title);
   var match=editorKeys.FirstOrDefault(k=>k.id==id);
   if(match.id!=null)return ShortcutLabel("editor."+match.id,"Shift+"+match.key);
   return index is >=0 and <12?"Shift+F"+(index+1):"";
 }
 readonly Dictionary<string,Action> workspaceHooks=[];
 Action FeatureAction(string name){
   if(InLesson&&name is "OpenMcp" or "OpenArtifactImport")return null;
   if(!workspaceHooks.TryGetValue(name,out var callback)){
     var method=WorkspaceFeature(name);
     if(method?.ReturnType==typeof(void))callback=method.CreateDelegate<Action>(this);
     workspaceHooks[name]=callback;
   }
   return callback;
 }
 void OpenContextHelp()=>(FeatureAction("OpenManual")??Help)();
 void ToggleSimulation(){
   if(busy)cancellation?.Cancel();else _=SimulateIfReady();
 }
 void OpenRecentMenu(){
   var recent=WorkspaceFeature("RecentPlans")?.Invoke(this,null) as IEnumerable<string>;
   var open=WorkspaceFeature("OpenRecentPlan",typeof(string));
   var rows=Col();
   foreach(var path in (recent??[]).Where(p=>!string.IsNullOrWhiteSpace(p)).Take(30)){
     var button=Btn(Path.GetFileName(path),()=>{HideWorkspacePopup();open?.Invoke(this,[path]);},false,path);
     rows.Children.Add(button);
   }
   if(rows.Children.Count==0)rows.Children.Add(T("暂无最近方案",Dim));
   ShowWorkspacePopup(menuButtons["文件"].IsVisible?menuButtons["文件"]:toolbarMore,ScrollCommands(rows));
 }
 IEnumerable<WorkCommand> CommandList(Area area=null){
   if(workspace==null)yield break;
   area??=CommandArea();
   string job=busy?"请等待当前模拟完成，或先停止模拟。":"";
   const string app="本机",planScope="当前方案",view="当前工作区",part="当前分区";
   if(FeatureAction("NewBlankPlan") is {} create)
     yield return new("file.new","新建空白方案","文件",planScope,create,"",job);
   yield return new("file.open","打开方案…","文件",planScope,LoadPlan,"Ctrl+O",job,"载入 文件");
   yield return new("file.lunaris","导入 Lunaris 战斗记录…","文件",app,PickLunaris,"",job,"lunaris-run JSON 逐击 还原 排轴");
   if(plan?["lunaris"] is Obj)
     yield return new("file.lunaris.compare","对照 Lunaris 原记录…","文件",planScope,CompareLunaris,"",job,"本地模拟 原始伤害 逐击");
   if(WorkspaceFeature("RecentPlans")!=null&&WorkspaceFeature("OpenRecentPlan",typeof(string))!=null)
     yield return new("file.recent","最近打开  ›","文件",app,OpenRecentMenu,"",job,"记录");
   yield return new("file.saveAs","另存方案…","文件",planScope,SavePlan,"Ctrl+Shift+S","","保存 导出方案");
   yield return new("file.export","导出模拟结果…","文件","上次模拟",Export,"",result==null?"请先运行模拟。":"","CSV JSON 报告");
   yield return new("workspace.import","导入工作区布局…","文件",app,ImportWorkspaces);
   yield return new("workspace.export","导出当前工作区…","文件",view,()=>ExportWorkspaces(currentTab));
   yield return new("workspace.exportAll","导出所有工作区…","文件",app,()=>ExportWorkspaces(null));

   yield return new("undo","撤销方案修改","编辑",planScope,()=>History(true),ShortcutLabel("undo","Ctrl+Z"),undo.Count==0?"方案没有可撤销的修改。":"");
   yield return new("redo","重做方案修改","编辑",planScope,()=>History(false),ShortcutLabel("redo","Ctrl+Y"),redo.Count==0?"方案没有可重做的修改。":"");
   yield return new("layout.undo","撤销布局调整","编辑",view,UndoDock,"",priorLayout==null?"当前工作区没有布局历史。":"");
   yield return new("layout.redo","重做布局调整","编辑",view,RedoDock,"",currentTab.Forward.Count==0?"当前工作区没有可重做的布局。":"");
   yield return new("action.return","添加回位动作…","编辑",planScope,ChooseReturn,"",plan["custom"].Yes()?"请先退出高级脚本模式。":"","returnpos 位移 返回原位");
   yield return new("plan.ignoreEnergy","定位「忽略能量限制」","编辑",planScope,LocateIgnoreEnergy,"","","忽略元素爆发能量限制 忽略能量");
   if(FeatureAction("OpenPreferences") is {} prefs)
     yield return new("preferences","首选项…","编辑",app,prefs,ShortcutLabel("preferences","Ctrl+,"),"","设置 默认值 选项");
   yield return new("inventory.open","打开练度库","练度库",app,Accounts,"","","UID 背包 公开展柜");
   const string formats="导入练度 导入背包 GOOD JSON CSV Kamera GenshinData 扫描目录 莫娜 原魔 材料 预检";
   if(FeatureAction("OpenArtifactImport") is {} import)
     yield return new("inventory.import","导入圣遗物与背包…","练度库",app,import,"","",formats);
   else yield return new("inventory.import","导入圣遗物与背包…","练度库",app,Accounts,"","此版本未提供背包导入。",formats);
   yield return new("inventory.miyoushe","米游社扫码…","练度库",app,OpenMiyoushe,"","","国服 角色同步 扫码登录 练度");
   yield return new("inventory.phone","从手机详情页导入…","练度库",app,()=>OpenSync(true),"","","米游社 安卓 ADB 角色详情");
   if(inventoryPane!=null)yield return new("inventory.workspace","练度与背包工作区","练度库",app,()=>OpenEditorWorkspace("练度与背包"));

   yield return new("mods.open","模组管理器","模组",part,ShowMods,"","","管理 注册 导入装备");
   yield return new("mods.actor","角色工坊","模组",app,ActorWorkshop,"","","创建角色 导入角色");
   yield return new("mods.enemy","怪物工坊","模组",app,OpenEnemyEditor,Aliases:"敌人蓝图 怪物库 敌人库 阶段");
   yield return new("mods.publish","迁移与发布…","模组",app,()=>new ReleaseDesk(this).View.ShowDialog(),"","","批量升级 导入预检 回退");
   yield return new("mods.volume","分卷发布…","模组",app,()=>new ReleaseDesk(this).ShowVolume(),"","","分卷压缩 预检 合集");
   var mods=workspace.Leaves().Select(a=>a.Live?.Content).OfType<ModManager>().FirstOrDefault(m=>m.IsVisible);
   yield return new("blueprint.group.delete","删除节点组…","模组","模组管理器",()=>mods.ConfirmWorkspaceRemoval(),"",
     mods?.CanRemoveGroup==true?"":"请在模组管理器选中可删除的自定义节点组。","移入回收站 引用 删除节点组");
   var bp=area?.Live?.Content as BlueprintPane;
   string needGraph=bp==null?"请先选择蓝图编辑器。":bp.WorkspaceGraphReason;
   yield return new("blueprint.search","添加节点…","模组","当前蓝图",()=>bp.WorkspaceFind(),ShortcutLabel("blueprint.search","Shift+A"),needGraph,"搜索节点");
   yield return new("blueprint.mute","禁用或启用节点","模组","当前蓝图",()=>bp.WorkspaceToggle(),ShortcutLabel("blueprint.mute","M"),
     needGraph!=""?needGraph:bp.WorkspaceCanMute?"":"请先在蓝图中选中可禁用的节点。","静音 禁用节点");
   yield return new("command.find","查找命令…","工具",app,()=>FindWorkspaceCommand(area),ShortcutLabel("command.find","Ctrl+Shift+P"),"","命令搜索");
   yield return new("run",busy?"停止模拟":"运行模拟","工具",planScope,ToggleSimulation,ShortcutLabel("run","Ctrl+Enter"),"","运行模拟 取消 停止");
   if(!InLesson){
     var reason=plan["custom"].Yes()?"请先退出高级脚本模式。":Steps.Count==0?"请先添加动作。":"";
     yield return new("tools.analysis","排轴分析","工具",planScope,()=>OpenRotationAdvice(false),"",reason,"容错 DPS 损失 充能 实战");
     yield return new("tools.video","录像转排轴","工具",planScope,()=>OpenRotationAdvice(true),"","","战斗视频 导入录像 识别 反向校准");
     yield return new("tools.macro","导出按键宏…","工具",planScope,()=>OpenActionMacro([],false),"",reason,"雷蛇 Razer Synapse XML");
   }
   yield return new("tools.optimizer","圣遗物优化","工具",planScope,OpenOptimizer);
   yield return new("tools.inversion","参数反演","工具","实验副本",()=>OpenModArea("参数反演"));
   yield return new("tools.debug","逐帧调试","工具","上次模拟",()=>OpenDebug(),"","","诊断");
   yield return new("tools.script","高级脚本…","工具",planScope,Script);
   if(FeatureAction("OpenMcp") is {} mcp)
     yield return new("tools.mcp","MCP 连接…","工具",app,mcp,"","","权限 授权");
   yield return new("help.manual","使用手册","帮助","当前上下文",OpenContextHelp,"F1","","搜索 问号 帮助");
   if(FeatureAction("OpenTutorials") is {} tutorials)
     yield return new("help.tutorials","交互教程…","帮助","独立练习",tutorials,"","","引导 教程");
   if(!InLesson)
     yield return new("help.learn","学习此功能","帮助",part,()=>LearnEditor(area.Kind),"",
       LessonEntry(area.Kind)?"":"当前分区还没有对应课程。可打开交互教程查看全部课程。","学习 教程 练习 "+area.Kind);
   yield return new("help.shortcuts","快捷键与操作","帮助",app,()=>FindWorkspaceCommand(area,true),"","","按键");
   yield return new("help.runtime","运行检查…","帮助",app,ShowRuntimeHealth,"","","版本 引擎 MCP 缺失 兼容 修复");
   yield return new("help.quick","简短帮助","帮助",app,Help);
   if(FeatureAction("OpenLicenses") is {} licenses)yield return new("help.licenses","开源许可…","帮助",app,licenses,"","","第三方 声明");
   if(FeatureAction("OpenAbout") is {} about)yield return new("help.about","关于原神排轴…","帮助",app,about,"","","版本 项目声明 非官方 由粉丝制作");

   int at=workspaceBook.Tabs.IndexOf(currentTab),count=workspaceBook.Tabs.Count;
   string full=count>=MaxWorkspaceTabs?"已打开 40 个工作区，请先关闭一个。":"";
   string single=count<=1?"至少保留一个工作区。":"";
   yield return new("workspace.add","添加工作区…","工作区",app,ShowWorkspaceDirectory);
   yield return new("workspace.manage","管理当前工作区","工作区",view,()=>ShowTabOptions(currentTab,tabMenu));
   yield return new("workspace.areas","切换收起的分区","工作区",view,CompactAreaMenu,"",compactMode&&workspace.A!=null?"":"仅在小窗口的多分区布局中可用。","抽屉");
   yield return new("workspace.previous","切换到上一个标签","工作区",app,()=>SwitchWorkspace(workspaceBook.Tabs[(at+count-1)%count]),"Ctrl+PageUp",count>1?"":"当前只有一个标签。");
   yield return new("workspace.next","切换到下一个标签","工作区",app,()=>SwitchWorkspace(workspaceBook.Tabs[(at+1)%count]),"Ctrl+PageDown",count>1?"":"当前只有一个标签。");
   yield return new("workspace.left","向左移动标签","工作区",view,()=>MoveWorkspace(currentTab,at-1),"Alt+← · 标签",at>0?"":"已是最左侧标签。");
   yield return new("workspace.right","向右移动标签","工作区",view,()=>MoveWorkspace(currentTab,at+1),"Alt+→ · 标签",at+1<count?"":"已是最右侧标签。");
   yield return new("workspace.startup","将当前标签组固定为启动布局","工作区",app,()=>SetStartupGroup(true),"",workspaceReadOnly?"当前为临时布局。":"");
   yield return new("workspace.resume","启动时继续上次退出的布局","工作区",app,()=>SetStartupGroup(false),"",workspaceBook.Startup.Count==0?"没有固定的启动组。":"");
   yield return new("workspace.copy","复制当前工作区","工作区",view,()=>DuplicateWorkspace(currentTab),"",full);
   yield return new("workspace.rename","重命名工作区","工作区",view,()=>RenameWorkspace(currentTab),"F2 · 标签");
   yield return new("workspace.close","关闭工作区","工作区",view,()=>CloseWorkspace(currentTab),"",single);
   yield return new("workspace.reopen","重新打开关闭的标签","工作区",app,()=>ReopenWorkspace(workspaceBook.Closed.First()),"",workspaceBook.Closed.Count==0?"暂无已关闭标签。":full);
   yield return new("workspace.reset","恢复当前工作区","工作区",view,ResetWorkspace,"","","恢复布局 恢复预设 重置");
   yield return new("workspace.template","另存为个人模板…","工作区",view,()=>RenameWorkspace(currentTab,true),"",workspaceBook.Templates.Count<MaxWorkspaceTabs?"":"个人模板已满，请先删除一个。");
   foreach(var t in WorkspaceTemplates())yield return new("workspace."+t.Id,"切换到"+t.Name,"工作区",app,()=>ActivateWorkspace(t.Id),"",workspaceBook.Tabs.Any(tab=>tab.Source==t.Id)?"":full,t.Purpose);

   if(area==null)yield break;
   yield return new("area.menu","更换编辑器…","区域",part,()=>OpenAreaMenu(area));
   if(CanFoldWorkspace&&OuterSplit(workspace,true)!=null){
     yield return new("area.left",OuterFolded(true)?"展开左侧分区":"收起左侧分区","区域",view,()=>FoldWorkspaceSide(true),"T");
     yield return new("area.right",OuterFolded(false)?"展开右侧分区":"收起右侧分区","区域",view,()=>FoldWorkspaceSide(false),"N");
   }
   yield return new("area.options","当前视图选项","区域",part,()=>LocalOptions(area,AreaButton(area,"area.options")),"",
     area.Frozen==null&&HasLocalOptions(area)?"":"当前分区没有可调整的局部选项。","显示列 网格 曲线分轴 图层");
   yield return new("area.pin",area.Frozen==null?"固定当前帧对照":"取消固定","区域",part,()=>ToggleComparison(area),"",PinRestriction(area),"图钉 样本 固定对照帧");
   yield return new("area.maximize",maximized==null?"最大化区域":"还原区域","区域",part,()=>MaxArea(area),ShortcutLabel("area.maximize","Ctrl+Space"),"","Ctrl 空格");
   yield return new("area.splitX","左右拆分","区域",part,()=>DivideArea(area,true),"",SplitReason(area,true));
   yield return new("area.splitY","上下拆分","区域",part,()=>DivideArea(area,false),"",SplitReason(area,false));
   yield return new("area.close","关闭此区域","区域",part,()=>CloseArea(area),"",workspace==area?"至少保留一个区域。":"");
   for(int i=0;i<editors.Length;i++){
     var editor=editors[i];
     yield return new("editor."+editor.Id,editor.Title,"编辑器",part,()=>ChangeArea(area,editor.Title),AreaHint(editor.Title,i),"","更换编辑器 "+editor.Group);
   }
 }
 string SplitReason(Area area,bool across){
   if(!CanBranch(area))return "分区数量或嵌套层级已达到上限。";
   if(area.Panel is {} p&&(across?p.ActualWidth:p.ActualHeight)<MinArea*2+SplitGap)return "分区过小，请先放大或换方向。";
   return "";
 }
 internal IEnumerable<(string Id,string Title,string Path,string Keys,string Reason)> WorkspaceCommands()=>
   CommandList().Select(c=>(c.Id,c.Title,c.Path,c.Keys,c.Reason));
 internal bool ExecuteWorkspaceCommand(string id)=>DispatchWorkspaceCommand(id,CommandArea());
 bool DispatchWorkspaceCommand(string id,Area area){
   if(workspace==null||dragArea!=null||!FinishWorkspaceInput())return false;
   var command=CommandList(area).FirstOrDefault(c=>c.Id==id);
   if(command==null)return false;
   if(!command.Enabled){status.Text=command.Reason;return false;}
   command.Run();
   // These windows also have direct entry points in the team and action editors.
   if(id is not ("inventory.open" or "inventory.import" or "tools.analysis" or "tools.video" or "tools.macro"))RecordCommandUse(id);
   return true;
 }
 internal FrameworkElement WorkspaceAnchor(string id){
   if(workspace==null||string.IsNullOrEmpty(id))return null;
   if(id.StartsWith("editor.",StringComparison.Ordinal)&&EditorTitle(id[7..]) is {} name)
     return workspace.Leaves().FirstOrDefault(a=>a.Panel?.IsVisible==true&&a.Kind==name)?.Panel;
   if(id.StartsWith("workspace.",StringComparison.Ordinal)&&workspaceBook.Tabs.FirstOrDefault(t=>t.Source==id[10..]) is {} tab)
     return workspaceButtons.GetValueOrDefault(tab);
   if(id=="workspace.add")return tabPlus;
   if(id=="workspace.areas")return compactAreas?.IsVisible==true?compactAreas:null;
   if(workspaceControls.TryGetValue(id,out var button)&&button.IsVisible)return button;
   if(id.StartsWith("area.",StringComparison.Ordinal)&&CommandArea() is {} area)
     return AreaButton(area,id)??area.Panel;
   if(id=="plan.ignoreEnergy"&&workspace.Leaves().FirstOrDefault(a=>a.Kind=="队伍与环境"&&a.Panel?.IsVisible==true)?.Live?.Content is Border host)
     return FindWorkspaceControl<CheckBox>(host,id);
   var cmd=CommandList().FirstOrDefault(c=>c.Id==id);
   if(cmd==null)return null;
   if(cmd.Menu=="工作区")return tabMenu;
   return menuButtons.GetValueOrDefault(cmd.Menu) is {IsVisible:true} menu?menu:toolbarMore;
 }
 static Button AreaButton(Area area,string id){
   if(area?.Panel is not {} panel)return null;
   return FindWorkspaceControl<Button>(panel,id) is {IsVisible:true} button?button:FindWorkspaceControl<Button>(panel,"area.menu");
 }
 static T FindWorkspaceControl<T>(DependencyObject root,string id) where T:FrameworkElement{
   if(root is T el&&System.Windows.Automation.AutomationProperties.GetAutomationId(el)=="workspace:"+id)return el;
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
     if(FindWorkspaceControl<T>(VisualTreeHelper.GetChild(root,i),id) is {} found)return found;
   return null;
 }
 void ChooseReturn(){
   var add=workspace.Leaves().FirstOrDefault(a=>a.Live?.Content is AddPanel);
   if(add==null&&workspace.Leaves().FirstOrDefault(a=>a.Kind=="动作编辑器")?.Live?.Content is Border editor){
     OpenActionInput(editor);
     add=workspace.Leaves().FirstOrDefault(a=>a.Live?.Content is AddPanel);
   }
   if(add==null){add=CommandArea();ChangeArea(add,"添加动作");}
   RevealArea(add);
   if(add?.Live?.Content is AddPanel pane){
     pane.PickReturn();pane.Count.Focus();
     status.Text="已选回位。请检查帧数，再点击添加。";
   }
 }
 void LocateIgnoreEnergy(){
   var target=workspace.Leaves().FirstOrDefault(a=>a.Kind=="队伍与环境");
   if(target==null&&!ActivateWorkspace("rotation"))return;
   target=workspace.Leaves().FirstOrDefault(a=>a.Kind=="队伍与环境");
   if(target==null){target=CommandArea();ChangeArea(target,"队伍与环境");}
   RevealArea(target);
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     if(WorkspaceAnchor("plan.ignoreEnergy") is CheckBox box){
       box.BringIntoView();box.Focus();status.Text="已定位能量限制。按空格切换。";
     }
   }));
 }
 sealed partial class ModManager {
   internal bool CanRemoveGroup=>Selected is {Kind:"modifier"} item&&(item.Registered||item.State==ModState.Draft);
   internal void ConfirmWorkspaceRemoval(){if(CanRemoveGroup)RemovalDialog(Selected).ShowDialog();}
 }
 sealed partial class ReleaseDesk {
   internal void ShowVolume(){compressed=true;Change(0);View.ShowDialog();}
 }
}
sealed partial class BlueprintPane {
 internal string WorkspaceGraphReason=>activeChild?.WorkspaceGraphReason??
   (mode!=Mode.None?"请先完成或取消当前拖动。":s.Doc.Kind=="character"?"请先打开一张可编辑的节点图。":"");
 internal bool WorkspaceCanMute=>activeChild?.WorkspaceCanMute??visibleNodes.Values.Any(n=>selected.Contains(n.Id)&&NodeMute.Can(n));
 internal void WorkspaceFind(){if(activeChild!=null)activeChild.WorkspaceFind();else SearchNodes();}
 internal void WorkspaceToggle(){if(activeChild!=null)activeChild.WorkspaceToggle();else ToggleMute();}
}
