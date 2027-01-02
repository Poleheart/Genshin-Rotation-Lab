namespace Rotation;

// The same WPF commands are shared by the full toolbar and compact menus.
// The editor owns popup state so an embedded graph never steals focus from a
// different document, even when both share a BlueprintSession.
sealed partial class BlueprintPane {
 Action refreshGraphTools;
 Popup graphPopup;
 bool FocusedInspector=>workspaceCamera!=null&&!s.Fragment&&!s.Embedded&&s.Doc.Kind!="character";
 readonly Dictionary<string,bool> sectionState=[];
 (string document,string selection) lastInspection;
 bool InspectSelection(){
   if(!FocusedInspector)return false;
   var picked=visibleNodes.Values.Where(n=>selected.Contains(n.Id)).ToList();
   var key=(s.Doc.Id,string.Join(",",picked.Select(n=>n.Id)));
   if(key!=lastInspection&&inspector.Child is ScrollViewer scroll)scroll.ScrollToTop();
   lastInspection=key;
   if(picked.Count==0)return false;
   var back=GraphTool("",()=>{selected.Clear();SelectionChanged();},"返回蓝图设置，管理挂载、注册与试用");
   back.SetResourceReference(FrameworkElement.StyleProperty,"WorkbenchEntry");
   var row=Docked(T(s.Doc.Name,Dim,11),left:T("‹  蓝图设置",Blue,12,true));
   row.Background=Brushes.Transparent;
   back.Content=row;
   System.Windows.Automation.AutomationProperties.SetName(back,"返回蓝图设置");
   props.Children.Add(back);
   props.Children.Add(MainWin.MenuSeparator());
   if(picked.Count==1){
     if(SocketInterfaces.IsPanel(picked[0]))PanelProps(picked[0]);
     else NodeProps(picked[0]);
   }else props.Children.Add(Para($"已选中 {picked.Count} 个节点，可复制或删除。"));
   return true;
 }
 StackPanel InspectorSection(string title,bool initial){
   if(!FocusedInspector){props.Children.Add(T(title,Blue,13,true));return props;}
   string key=s.Doc.Kind+"."+title;
   var body=Col();
   var arrow=T("",Dim,10);
   Button header=null;header=GraphTool("",()=>Show(body.Visibility!=Visibility.Visible));
   var content=Docked(T(title,White,12,true),left:arrow);
   content.Background=Brushes.Transparent;
   header.Content=content;
   header.SetResourceReference(FrameworkElement.StyleProperty,"WorkbenchEntry");
   header.Padding=M(2,0);
   header.Background=B("#2B3037");
   header.Margin=new Thickness(2,6,2,2);
   System.Windows.Automation.AutomationProperties.SetName(header,title);
   void Show(bool open){
     MainWin.Display(body,open);
     arrow.Text=open?"▾":"▸";
     header.ToolTip=(open?"折叠":"展开")+title;
     sectionState[key]=open;
   }
   Show(sectionState.GetValueOrDefault(key,initial));
   props.Children.Add(header);props.Children.Add(body);
   return body;
 }
 void DismissGraphMenu(){if(graphPopup!=null)graphPopup.IsOpen=false;}
 void GraphPopup(Button anchor,UIElement content){
   DismissGraphMenu();
   var shell=Block(MainWin.ScrollCommands(content),Back,5);
   shell.BorderThickness=new Thickness(1);shell.BorderBrush=B(Line);shell.CornerRadius=new CornerRadius(4);
   var popup=graphPopup=new Popup{PlacementTarget=anchor,Child=shell,StaysOpen=false,AllowsTransparency=true,Placement=PlacementMode.Bottom,VerticalOffset=2};
   KeyboardNavigation.SetTabNavigation(shell,KeyboardNavigationMode.Cycle);
   shell.PreviewKeyDown+=(_,e)=>{
     if(e.Key==Key.Escape){popup.IsOpen=false;anchor.Focus();e.Handled=true;}
     else if(e.Key is Key.Up or Key.Down&&Keyboard.FocusedElement is UIElement item){
       item.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
       e.Handled=true;
     }
   };
   popup.Closed+=(_,_)=>{if(graphPopup==popup)graphPopup=null;};
   popup.IsOpen=true;
   shell.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     if(popup.IsOpen)shell.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
   }));
 }
 static string GraphHint(string label)=>label switch{
   "菜单 ▾"=>"新建、保存或关闭蓝图，编辑节点并调整视图。",
   "蓝图 ▾" or "蓝图"=>"新建、打开、保存或关闭当前文档，校验蓝图并查看编译来源。",
   "编辑 ▾" or "编辑"=>"撤销和重做修改，查找节点或管理节点组。",
   "视图 ▾" or "视图"=>"切换节点和时间轴，调整缩放。T 切换左栏，N 切换右栏。",
   "新建行为蓝图"=>"从空白画布开始编排触发条件和效果。",
   "新建技能"=>"创建可编辑释放动作、伤害与触发帧的技能蓝图。",
   "打开蓝图"=>"从本机文件、最近保存的蓝图或草稿副本中选择。",
   "从模板新建"=>"选择公式、装备或技能示例，创建独立蓝图。",
   "关闭蓝图"=>"关闭节点与时间轴中的当前文档。有未保存修改时会先询问。",
   "保存"=>"应用已修改的子图并写入当前蓝图文件。",
   "另存为…"=>"将蓝图写入指定文件，并继续编辑新文件。",
   "校验"=>"检查节点、连线和参数。在左侧问题列表中点击条目可定位。",
   "计算"=>"按现有参数计算输出，查看各节点产生的数值。",
   "编译来源" or "编译来源…"=>"把编译结果与源节点对应起来，定位效果的来源。",
   "撤销"=>"还原这张蓝图的上一次修改。",
   "重做"=>"重新应用这张蓝图中刚撤销的修改。",
   "查找已有节点"=>"按名称定位画布上已有的节点。",
   "添加节点"=>"按名称、分类或英文编号搜索，选中后放到画布上。",
   "组输入"=>"设置节点组从外部接收的值或执行入口。",
   "组输出"=>"设置提供给外部节点的值或执行出口。",
   "成组"=>"将选中的节点及其连线封装成节点组。",
   "解组"=>"将选中的节点组展开到当前画布。",
   "节点" or "节点视图"=>"用节点和连线查看或修改蓝图逻辑。",
   "时间轴" or "技能时间轴"=>"按帧编辑技能轨道中的动作、事件和持续时间。",
   "节点与时间轴并排"=>"在同一分区对照技能的逻辑和事件时间。",
   "收起左侧栏" or "展开左侧栏"=>"切换对象树和问题列表，保留当前节点选择。",
   "收起右侧栏" or "展开右侧栏"=>"切换属性面板，保留所选节点及其参数。",
   "适应全部节点"=>"调整画布缩放与位置，让全部节点进入视野。",
   "放大"=>"以画布中心为基准，放大节点和连线。",
   "缩小"=>"缩小节点和连线，查看更多画布内容。",
   _=>null
 };
 static Button GraphTool(string title,Action run,string hint=null){
   var b=Btn(title,run,false,hint??GraphHint(title)??title);b.Background=Brushes.Transparent;b.Padding=M(7,3);b.Margin=M(1,1);b.MinHeight=25;
   return b;
 }
 void SaveGraph(){
   try{
     if(!ApplyChildren())return;
     s.Save();Tell("已保存 "+System.IO.Path.GetFileName(s.File));
   }catch(Exception ex){Tell("保存失败。"+ex.Message,Gold);}
 }
 void GraphUndo(){if(!s.Undo())Tell("没有可撤销的操作。",Dim);}
 void GraphRedo(){if(!s.Redo())Tell("没有可重做的操作。",Dim);}
 void GraphCommandMenu(Button origin,string group){
   if(group=="all"){
     var choices=Col();
     foreach(var (id,label) in new[]{("file","蓝图"),("edit","编辑"),("view","视图")}){
       var item=MainWin.MenuAction(label,()=>GraphCommandMenu(origin,id),true,"›");
       item.ToolTip=GraphHint(label);choices.Children.Add(item);
     }
     GraphPopup(origin,choices);return;
   }
   var items=Col();
   void Entry(string text,Action click,string key="",bool enabled=true){
     var button=MainWin.MenuAction(text,()=>{DismissGraphMenu();click();},enabled,key);
     button.ToolTip=(GraphHint(text)??text)+(key is "" or "›"?"":"   "+key)+(enabled?"":"\n请先打开技能蓝图。");
     ToolTipService.SetShowOnDisabled(button,true);
     items.Children.Add(button);
   }
   void Divide()=>items.Children.Add(MainWin.MenuSeparator());
   if(group=="file"){
     Entry("新建行为蓝图",NewDoc);
     Entry("新建技能",NewSkill);
     Entry("打开蓝图",()=>OpenMenu(origin),"›");
     Entry("从模板新建",()=>TemplateMenu(origin),"›");
     Divide();
     Entry("保存",SaveGraph,"Ctrl + S");Entry("另存为…",SaveAs);
     if(s.ExplicitSave)Entry("关闭蓝图",w.CloseBlueprint);
     Divide();
     Entry("校验",Validate);Entry("计算",Calculate);Entry("编译来源…",ShowSources);
   }
   if(group=="edit"){
     Entry("撤销",GraphUndo,"Ctrl + Z");Entry("重做",GraphRedo,"Ctrl + Y");Divide();
     Entry("查找已有节点",FindExisting,"Ctrl + F");
     Entry("添加节点",SearchNodes,MainWin.ShortcutLabel("blueprint.search","Shift + A"));
     if(BehaviorGraph.Supports(s.Doc.Kind)){
       Divide();Entry("组输入",()=>ShowInterface(true));Entry("组输出",()=>ShowInterface(false));
     }
     if(s.Doc.Kind!="character"){
       Divide();Entry("成组",EncapsulateSelection,"Ctrl + G");Entry("解组",ExpandSelectedGroup,"Ctrl + Alt + G");
     }
   }
   if(group=="view"){
     Entry("节点视图",()=>SetTimeline(false));
     Entry("技能时间轴",()=>SetTimeline(true),"",s.Doc.Kind=="skill");
     Entry("节点与时间轴并排",ShowSplit,"",s.Doc.Kind=="skill");
     Divide();
     Entry(TreeShown?"收起左侧栏":"展开左侧栏",ToggleGraphTree,"T");
     Entry(InspectorShown?"收起右侧栏":"展开右侧栏",ToggleGraphInspector,"N");Divide();
     Entry("适应全部节点",Fit);Entry("放大",()=>SetZoom(scale.ScaleX*1.2));Entry("缩小",()=>SetZoom(scale.ScaleX/1.2));
   }
   GraphPopup(origin,items);
 }
 void GraphPalette(Button origin,params Panel[] categories){
   var tools=categories.Where(p=>p.Visibility!=Visibility.Collapsed).SelectMany(p=>p.Children.OfType<Button>()).ToList();
   // Group by operation rather than by button text. Shift+A remains the full catalog.
   string Category(Button b)=>(b.Tag as string) switch{
     "listen" or "publish" or "skillEntry" or "skillDecide" or "timer" or "skillCycle"=>"事件与执行",
     "objects" or "fieldGroup" or "summonGroup" or "skillRange" or "skillLaunch"=>"对象与命中",
     "createBuff" or "constructMod" or "bindMod"=>"效果与修正",
     "skillVar" or "stackGroup" or "addStack" or "resetStacks" or "skillReadout"=>"状态与观察",
     _=>"输入与运算"
   };
   bool grouped=tools.Count>8;
   var left=Col();var right=Col();
   foreach(var group in tools.GroupBy(Category)){
     var column=group.Key is "对象与命中" or "效果与修正" or "状态与观察"?right:left;
     if(grouped){
       if(column.Children.Count>0)column.Children.Add(MainWin.MenuSeparator());
       var heading=T(group.Key,Dim,11,true);heading.Margin=M(11,5);
       column.Children.Add(heading);
     }
     foreach(var b in group){
       var entry=MainWin.MenuAction(b.Content.ToString().TrimStart('＋'),()=>{
         DismissGraphMenu();b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       },b.IsEnabled);
       if(grouped&&entry.Content is FrameworkElement content)content.Width=Math.Max(116,128*PreferenceTheme.FontRatio);
       entry.ToolTip=b.ToolTip??b.Content;
       column.Children.Add(entry);
     }
   }
   if(tools.Count==0)left.Children.Add(T("当前蓝图无可用命令",Dim,12));
   GraphPopup(origin,right.Children.Count==0?left:Row(left,new Border{Width=1,Background=B(Line),Margin=M(4,3)},right));
 }
 void GraphToolShelf(WrapPanel basic){
   Button quick=null,groups=null;
   quick=GraphTool("常用节点 ▾",()=>GraphPalette(quick,basic,effectsRow),"基础运算和常用行为节点");
   groups=GraphTool("节点组 ▾",()=>GraphPalette(groups,interfaceTools),"组输入、组输出、成组与解组");
   var row=new UniformGrid{Columns=2,Margin=M(2,1)};
   row.Children.Add(quick);row.Children.Add(groups);
   nodeTools.Children.Add(row);
   tree.Height=double.NaN;
   // Leave a guaranteed portion for diagnostics, also in a short split area.
   void FitTree(){
     double h=toolPanel.ActualHeight;
     if(h<=0)return;
     double reserved=s.Issues.Count>0?Math.Clamp(h*.33,80,210):34;
     tree.Height=Math.Clamp(h-reserved-104*PreferenceTheme.FontRatio,44,680);
   }
   toolPanel.SizeChanged+=(_,_)=>FitTree();
   tree.IsVisibleChanged+=(_,_)=>FitTree();
   resizeGraphTree=FitTree;
 }
 Action resizeGraphTree;
 UIElement GraphCommandBar(){
   Button Menu(string caption,string key){
     Button b=null;b=GraphTool(caption+" ▾",()=>GraphCommandMenu(b,key));
     return b;
   }
   var compact=Menu("菜单","all");var files=Menu("蓝图","file");var edit=Menu("编辑","edit");var view=Menu("视图","view");
   var newSkill=GraphTool("新建技能",NewSkill,"新建技能蓝图并预选角色动作");
   var save=GraphTool("保存",SaveGraph,GraphHint("保存")+"   Ctrl + S");
   var shortcuts=Row(MainWin.ToolRule(5),newSkill,save);
   var nodes=GraphTool("节点",()=>SetTimeline(false));var timeline=GraphTool("时间轴",()=>SetTimeline(true));
   var split=GraphTool("并排",ShowSplit,"节点和时间轴并排");
   var modes=Row(MainWin.ToolRule(5),nodes,timeline,split);
   var validate=GraphTool("校验",Validate);validate.Foreground=B(Blue);
   var calculate=GraphTool("计算",Calculate);
   var sources=GraphTool("编译来源",ShowSources);
   var zoom=Row(MainWin.ToolRule(5),GraphTool("−",()=>SetZoom(scale.ScaleX/1.2),"缩小"),zoomText,GraphTool("＋",()=>SetZoom(scale.ScaleX*1.2),"放大"));
   var fit=GraphTool("适应",Fit,"缩放到全部节点");
   var sides=Row(GraphSideButton(true),GraphSideButton(false));
   var row=Docked(new Border(),left:Row(compact,files,edit,view,sides,shortcuts,modes),right:Row(validate,calculate,sources,zoom,fit));
   row.ClipToBounds=true;row.Margin=M(3,1);
   void Reflow(){
     double width=row.ActualWidth/Math.Max(1,PreferenceTheme.FontRatio);
     MainWin.Display(sides,width>=164);
     double n=width-(sides.Visibility==Visibility.Visible?88:0);
     bool skill=s.Doc.Kind=="skill";
     MainWin.Display(shortcuts,n>=898);
     MainWin.Display(modes,skill&&n>=650);
     MainWin.Display(compact,n<193);
     MainWin.Display(files,n>=193);MainWin.Display(edit,n>=193);MainWin.Display(view,n>=193);
     MainWin.Display(zoom,n>=794);
     MainWin.Display(fit,n>=322);MainWin.Display(validate,n>=255);
     MainWin.Display(calculate,n>=416);MainWin.Display(sources,n>=527);
     foreach(var (button,on) in new[]{(nodes,!timelineMode),(timeline,timelineMode&&!SplitVisible),(split,SplitVisible)}){
       button.Background=on?B("#344960"):Brushes.Transparent;
       button.Foreground=B(on?White:Dim);
     }
   }
   row.SizeChanged+=(_,_)=>Reflow();refreshGraphTools=Reflow;
   row.Unloaded+=(_,_)=>DismissGraphMenu();
   return row;
 }
}
