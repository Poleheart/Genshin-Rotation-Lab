namespace Rotation;

partial class MainWin {
 Button compactAreas;
 bool compactMode,compactQueued,showAllCompact;
 bool SinglePaneLayout=>compactMode&&!showAllCompact&&maximized==null&&workspace?.A!=null;
 bool SmallWorkspace()=>rootGrid.ActualWidth>0&&rootGrid.ActualHeight>0&&workspace!=null&&
    (rootGrid.ActualWidth<1030||rootGrid.ActualHeight<476||!Fits(workspace));
 void CheckWorkspaceSize(){
   if(compactQueued||workspace==null||dragArea!=null||SmallWorkspace()==compactMode)return;
   compactQueued=true;
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
     compactQueued=false;
     if(workspace==null||dragArea!=null||SmallWorkspace()==compactMode)return;
     if(SmallWorkspace()&&workspace.Leaves().FirstOrDefault(a=>a.Panel?.IsKeyboardFocusWithin==true) is {} focused)
       currentTab.CompactLeaf=focused;
     DrawWorkspace();
   }));
 }
 Area LayoutForSize(){
   // Keep the user's split tree and ratios intact. Narrow windows only change
   // which of the already mounted documents occupies the available rectangle.
   compactMode=SmallWorkspace();
   if(!compactMode||!Fits(workspace))showAllCompact=false;
   if(compactAreas!=null){
     compactAreas.Visibility=compactMode&&workspace.A!=null?Visibility.Visible:Visibility.Collapsed;
     SetTabDensity(UiUnits(commandBar?.ActualWidth??1280));
   }
   if(!SinglePaneLayout)return maximized??workspace;
   var candidates=workspace.Leaves().ToArray();
   if(currentTab.CompactLeaf==null||!candidates.Contains(currentTab.CompactLeaf)){
     string main=currentTab.Source switch{
       "rotation"=>"战斗时间轴","frames" or "inspection"=>"逐击伤害","calibration"=>"蓝图编辑器","comparison"=>"结果对照","battlefield" or "enemies"=>"二维战场",
       "curves"=>"数据曲线","rules"=>"逐帧调试","blueprint"=>"蓝图编辑器","gear"=>"圣遗物优化","experiment"=>"参数反演",_=>""
     };
     currentTab.CompactLeaf=candidates.FirstOrDefault(a=>a.Kind==main)??candidates.MaxBy(a=>{
       Rect r=Region(workspace,a,WorkspaceRect);return r.Width*r.Height;
     });
   }
   return currentTab.CompactLeaf;
 }
 void RevealArea(Area area){
   if(area==null||!workspace.Leaves().Contains(area)||!FinishWorkspaceInput())return;
   if(maximized!=null&&maximized!=area)maximized=null;
   if(OuterFolded(true)||OuterFolded(false))UnfoldFor(area);
   if(compactMode)currentTab.CompactLeaf=area;
   if(area.Panel==null||!area.Panel.IsVisible)DrawWorkspace();
   lastWorkspaceArea=area;
 }
 internal bool RevealWorkspaceEditor(string id){
   if(workspace==null||id==null||!id.StartsWith("editor.",StringComparison.Ordinal))return false;
   var area=workspace.Leaves().FirstOrDefault(a=>a.Editor==id[7..]);
   if(area==null)return false;
   RevealArea(area);return area.Panel!=null;
 }
 void CompactAreaMenu(){
   var rows=Col(T("当前工作区的分区",Blue,13,true));
   int number=0;
   foreach(var area in workspace.Leaves()){
     string name=++number+"　"+area.Kind;
     var button=StripButton(name,()=>{
       HideWorkspacePopup();showAllCompact=false;maximized=null;currentTab.CompactLeaf=area;
       DrawWorkspace();lastWorkspaceArea=area;
     },"editor."+area.Editor,name,area.Panel?.IsVisible==true);
     rows.Children.Add(button);
   }
   var toggle=Btn(showAllCompact?"只看主区域":"并排查看全部",()=>{
     HideWorkspacePopup();showAllCompact=!showAllCompact;maximized=null;DrawWorkspace();
   });
   toggle.IsEnabled=showAllCompact||Fits(workspace);rows.Children.Add(toggle);
   var note=Para("窗口变宽后自动恢复原比例。");note.Width=202;rows.Children.Add(note);
   ShowWorkspacePopup(compactAreas,ScrollCommands(rows));
 }

 sealed partial class ModManager {
   UIElement BrowserCommands(){
     void Builtins(string key){
       selectBusy=true;
       try{types.SelectedIndex=0;states.SelectedIndex=Array.FindIndex(filters,x=>x.key==key);search.Clear();}
       finally{selectBusy=false;}
       Filter();
     }
     var menus=w.LibraryMenus("mods",
       ("文件",[
         new("导入",Import,"导入单个模组文件"),
         new("迁移与发布",()=>ReleaseDialog(),"批量打包、预检导入、升级方案和回退"),
         null,new("刷新",Reload,"重新读取本机模组")]),
       ("新建",[
         new("新建角色",NewActor),new("新建武器",()=>New("weapon")),new("新建套装",()=>New("set")),
         new("新建节点组",()=>New("modifier")),
         null,new("新建目标",()=>OpenTarget(EnemyLayout.New("新目标"))),new("新建规则集",()=>NewRules()),
         null,new("新建元素",()=>EditElement("element")),new("新建反应",()=>EditElement("reaction")),new("新建元素规则集",()=>EditElement("elementRules"))]),
       ("内置",[
         new("内置对象",()=>Builtins("Native")),new("内置节点",()=>Builtins("NodeSources"),"筛选有可编辑节点的角色、武器和圣遗物套装"),
         new("原版规则",()=>EditElement("original")),
         null,new("秘星典谕 · 武器",()=>w.EditGear(BuffMigration.Template(BlueprintTemplates.Edict))),
         new("乐园遗落之花 · 套装",()=>w.EditGear(BuffMigration.Template(BlueprintTemplates.Flower))),
         new("精通组模板",()=>w.EditGear(BuffMigration.Template(BlueprintTemplates.Modifier)),"打开可调整元素精通的节点组示例")]),
       ("工具",[
         new("角色工坊",w.ActorWorkshop),new("怪物工坊",()=>{w.OpenEnemyEditor();Refresh();}),
         new("战斗规则",()=>w.OpenModArea("战斗规则")),new("元素与反应",()=>w.OpenModArea("元素与反应")),
         null,new("参数依据",()=>ShowEvidenceList(null),"按版本、状态与参数名筛选，双击定位节点")]));
     var top=Docked(menus,right:summary);
     var query=Docked(search,left:T("搜索",Dim,12),right:QuietAction("清除",()=>Select(null),"清除搜索并重置类型和状态"));
     var picks=new UniformGrid{Rows=1,Columns=2,Width=254};
     types.Width=states.Width=double.NaN;
     picks.Children.Add(types);picks.Children.Add(states);
     var bar=new Grid();
     bar.RowDefinitions.Add(new(){Height=GridLength.Auto});bar.RowDefinitions.Add(new(){Height=GridLength.Auto});
     bar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});bar.ColumnDefinitions.Add(new());
     Place(bar,picks,0);Place(bar,query,1);
     void Fit(){
       double width=UiUnits(bar.ActualWidth);
       bool stacked=width<452;
       Display(summary,width>=350);
       picks.Width=stacked?double.NaN:254*PreferenceTheme.FontRatio;
       Grid.SetColumnSpan(picks,stacked?2:1);
       Grid.SetColumn(query,stacked?0:1);Grid.SetColumnSpan(query,stacked?2:1);
       Grid.SetRow(query,stacked?1:0);
     }
     bar.SizeChanged+=(_,_)=>Fit();Fit();
     return Col(top,bar);
   }
 }
}

sealed partial class BlueprintPane {
 Border workspaceTimelineCover;
 UIElement workspaceTimelineContent;
 UIElement WorkspaceGraphBar(UIElement commands){
   if(workspaceCamera!=null||s.Doc.Kind=="enemy"||s.Fragment)
     SizeChanged+=(_,_)=>ArrangeGraphSides();
   return commands;
 }
 UIElement WorkspaceGraphBody(UIElement main){
   if(workspaceCamera==null||!wantTimeline)return main;
   Button saved=null,templates=null;
   var actions=Wrap(Btn("新建技能",NewSkill,true),saved=Btn("打开蓝图 ▾",()=>OpenMenu(saved)),
     templates=Btn("选择模板 ▾",()=>TemplateMenu(templates)));
   var content=Col(T("当前蓝图没有技能时间轴",White,16,true),
     Para("打开一张技能蓝图后，此处分轨显示施放和事件。上方节点图会同步显示同一份文档。"),actions);
   content.MaxWidth=540;content.VerticalAlignment=VerticalAlignment.Center;
   workspaceTimelineCover=Block(content,PanelBg,14);
   workspaceTimelineContent=main;
   var grid=new Grid();grid.Children.Add(main);grid.Children.Add(workspaceTimelineCover);return grid;
 }
}
