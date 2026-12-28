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
   UIElement BrowserCommands(WrapPanel commands,WrapPanel filters){
     var full=Col(commands,filters);
     var query=Box();query.ToolTip=search.ToolTip;
     query.SetBinding(TextBox.TextProperty,new Binding("Text"){Source=search,Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
     bool expanded=false,compact=false;
     var more=Btn("更多 ▾",()=>{},false,"新建、筛选、发布和其他模组命令");
     var shortRow=Docked(query,left:T("搜索",Dim,12),right:more);
     var host=Block(full,Bar);
     var stack=Col(shortRow,host);
     var scroll=Scroll(null);
     more.Click+=(_,_)=>{expanded=!expanded;Arrange();};
     void Arrange(){
       shortRow.Visibility=compact?Visibility.Visible:Visibility.Collapsed;
       more.Content=expanded?"收起 ▴":"更多 ▾";
       if(compact&&host.Child!=scroll){
         host.Child=null;scroll.Content=full;host.Child=scroll;
       }else if(!compact&&host.Child!=full){
         scroll.Content=null;host.Child=full;
       }
       scroll.MaxHeight=Math.Clamp(ActualHeight*.42,94,315);
       host.Visibility=compact&&!expanded?Visibility.Collapsed:Visibility.Visible;
     }
     SizeChanged+=(_,_)=>{compact=ActualWidth<725;Arrange();};
     Arrange();return stack;
   }
 }
}

sealed partial class BlueprintPane {
 Border workspaceTimelineCover;
 bool compactCanvasTools,compactInspector;
 bool toolsBefore,inspectorBefore;
 UIElement WorkspaceGraphBar(UIElement commands){
   if(workspaceCamera==null)return commands;
   SizeChanged+=(_,e)=>{
     double width=e.NewSize.Width,height=e.NewSize.Height;
     bool tools=width<970||height<350;
     if(compactCanvasTools!=tools){
       if(tools)toolsBefore=hideTools;
       compactCanvasTools=tools;hideTools=tools||toolsBefore;
       RefreshProblems();
     }
     bool detail=width<716||height<267;
     if(compactInspector!=detail){
       if(detail)inspectorBefore=inspector.Visibility==Visibility.Collapsed;
       compactInspector=detail;
       inspector.Visibility=detail||inspectorBefore?Visibility.Collapsed:Visibility.Visible;
     }
   };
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
   workspaceTimelineCover.Visibility=s.Doc.Kind=="skill"?Visibility.Collapsed:Visibility.Visible;
   var grid=new Grid();grid.Children.Add(main);grid.Children.Add(workspaceTimelineCover);return grid;
 }
}
