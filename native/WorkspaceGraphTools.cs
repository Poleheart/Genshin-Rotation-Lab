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
 static Button GraphTool(string title,Action run,string hint=null){
   var b=Btn(title,run,false,hint??title);b.Background=Brushes.Transparent;b.Padding=M(7,3);b.Margin=M(1,1);b.MinHeight=25;
   return b;
 }
 void SaveGraph(){s.Save();Tell("已保存 "+System.IO.Path.GetFileName(s.File));}
 void GraphUndo(){if(!s.Undo())Tell("没有可撤销的操作。",Dim);}
 void GraphRedo(){if(!s.Redo())Tell("没有可重做的操作。",Dim);}
 void ToggleGraphTree(){hideTools=!hideTools;RefreshProblems();}
 void ToggleGraphInspector(){inspector.Visibility=inspector.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;}
 void GraphCommandMenu(Button origin,string group){
   if(group=="all"){
     var choices=Col();
     foreach(var (id,label) in new[]{("file","蓝图"),("edit","编辑"),("view","视图")})
       choices.Children.Add(MainWin.MenuAction(label,()=>GraphCommandMenu(origin,id),true,"›"));
     GraphPopup(origin,choices);return;
   }
   var items=Col();
   void Entry(string text,Action click,string key="",bool enabled=true){
     items.Children.Add(MainWin.MenuAction(text,()=>{DismissGraphMenu();click();},enabled,key));
   }
   void Divide()=>items.Children.Add(MainWin.MenuSeparator());
   if(group=="file"){
     Entry("新建行为蓝图",NewDoc);
     Entry("新建技能",NewSkill);
     Entry("打开蓝图",()=>OpenMenu(origin),"›");
     Entry("从模板新建",()=>TemplateMenu(origin),"›");
     Divide();
     Entry("保存",SaveGraph);Entry("另存为…",SaveAs);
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
     Entry(hideTools?"显示对象树":"隐藏对象树",ToggleGraphTree,"T");
     Entry(inspector.Visibility==Visibility.Visible?"隐藏属性":"显示属性",ToggleGraphInspector,"N");Divide();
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
   var save=GraphTool("保存",SaveGraph);
   var shortcuts=Row(MainWin.ToolRule(5),newSkill,save);
   var nodes=GraphTool("节点",()=>SetTimeline(false));var timeline=GraphTool("时间轴",()=>SetTimeline(true));
   var split=GraphTool("并排",ShowSplit,"节点和时间轴并排");
   var modes=Row(MainWin.ToolRule(5),nodes,timeline,split);
   var validate=GraphTool("校验",Validate);validate.Foreground=B(Blue);
   var calculate=GraphTool("计算",Calculate);
   var sources=GraphTool("编译来源",ShowSources);
   var zoom=Row(MainWin.ToolRule(5),GraphTool("−",()=>SetZoom(scale.ScaleX/1.2),"缩小"),zoomText,GraphTool("＋",()=>SetZoom(scale.ScaleX*1.2),"放大"));
   var fit=GraphTool("适应",Fit,"缩放到全部节点");
   var row=Docked(new Border(),left:Row(compact,files,edit,view,shortcuts,modes),right:Row(validate,calculate,sources,zoom,fit));
   row.ClipToBounds=true;row.Margin=M(3,1);
   void Reflow(){
     double n=row.ActualWidth/Math.Max(1,PreferenceTheme.FontRatio);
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
