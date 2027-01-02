namespace Rotation;

partial class MainWin {
 readonly Border workspaceStrip=Block(null,Back);
 readonly StackPanel workspaceLabels=Row();
 readonly ScrollViewer workspaceScroller=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden};
 readonly Dictionary<WorkspaceTab,Button> workspaceButtons=[];
 Button tabPlus,tabMenu;
 WorkspaceTab draggedLabel,dragTarget;
 Point labelStart;
 bool labelMoved;
 static Button StripButton(string caption,Action action,string id,string tip,bool accent=false){
   var button=WorkspaceControl(Btn(caption,action,accent,tip),id,tip);
   button.Margin=M(1,1);button.Padding=M(8,4);button.MinHeight=26;
   ToolTipService.SetShowOnDisabled(button,true);
   return button;
 }
 void InitWorkspaceControls(){
   WatchWorkspaceInput();
   workspaceStrip.Background=Brushes.Transparent;
   workspaceStrip.HorizontalAlignment=HorizontalAlignment.Left;
   workspaceScroller.Content=workspaceLabels;
   workspaceScroller.Focusable=false;
   workspaceScroller.VerticalAlignment=VerticalAlignment.Center;
   workspaceScroller.PreviewMouseWheel+=(_,e)=>{
     workspaceScroller.ScrollToHorizontalOffset(workspaceScroller.HorizontalOffset-e.Delta);e.Handled=true;
   };
   tabPlus=GlyphTool("\uE710",()=>ExecuteWorkspaceCommand("workspace.add"),"workspace.add","添加工作区 · 浏览布局缩略图");
   tabMenu=FlatTool("布局 ▾",()=>ExecuteWorkspaceCommand("workspace.manage"),"workspace.manage","切换或管理工作区、布局历史和模板");
   var left=GlyphTool("\uE76B",()=>workspaceScroller.PageLeft(),"workspace.scrollLeft","向左滚动工作区");
   var right=GlyphTool("\uE76C",()=>workspaceScroller.PageRight(),"workspace.scrollRight","向右滚动工作区");
   var arrows=Row(left,right);arrows.Visibility=Visibility.Collapsed;
   workspaceScroller.ScrollChanged+=(_,_)=>{
     double available=workspaceScroller.ViewportWidth+(arrows.Visibility==Visibility.Visible?arrows.ActualWidth:0);
     Display(arrows,available>=236&&workspaceScroller.ExtentWidth>available+1);
     left.IsEnabled=workspaceScroller.HorizontalOffset>0;
     right.IsEnabled=workspaceScroller.HorizontalOffset<workspaceScroller.ScrollableWidth-.5;
   };
   workspaceScroller.SizeChanged+=(_,e)=>{
     if(e.WidthChanged&&commandBar!=null)SetTabDensity(UiUnits(commandBar.ActualWidth));
     if(e.WidthChanged&&draggedLabel==null&&currentTab!=null&&workspaceButtons.TryGetValue(currentTab,out var button))
       button.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(button.IsVisible&&draggedLabel==null)button.BringIntoView();}));
   };
   compactAreas=FlatTool("分区 ▾",()=>ExecuteWorkspaceCommand("workspace.areas"),"workspace.areas","小窗口切换分区。放宽窗口可恢复原比例。");
   compactAreas.Visibility=Visibility.Collapsed;
   restoreLeft=RestoreSideButton(true);restoreRight=RestoreSideButton(false);
   var rightPanel=Row(arrows,tabPlus,tabMenu,restoreLeft,restoreRight,compactAreas);
   rootGrid.SizeChanged+=(_,_)=>CheckWorkspaceSize();
   var bar=Docked(workspaceScroller,right:rightPanel);bar.Background=Brushes.Transparent;
   workspaceStrip.Child=bar;
   workspaceStrip.LostMouseCapture+=(_,e)=>{if(e.OriginalSource==workspaceStrip)CancelTabDrag();};
   workspaceStrip.PreviewMouseMove+=(_,e)=>{
     if(draggedLabel==null||!workspaceStrip.IsMouseCaptured)return;
     var pos=e.GetPosition(workspaceLabels);
     if(!labelMoved&&(pos-labelStart).Length<SystemParameters.MinimumHorizontalDragDistance)return;
     labelMoved=true;
     var p=e.GetPosition(workspaceScroller);
     if(p.X<16)workspaceScroller.LineLeft();else if(p.X>workspaceScroller.ActualWidth-16)workspaceScroller.LineRight();
     var target=workspaceButtons.FirstOrDefault(entry=>new Rect(entry.Value.TranslatePoint(new(),workspaceLabels),entry.Value.RenderSize).Contains(pos)).Key;
     if(target==dragTarget)return;
     dragTarget=target;PaintTabSelection();
   };
   workspaceStrip.PreviewMouseLeftButtonUp+=(_,e)=>{
     if(draggedLabel==null)return;
     var tab=draggedLabel;var dest=dragTarget;bool moved=labelMoved;
     var p=e.GetPosition(workspaceStrip);
     CancelTabDrag();e.Handled=true;
     if(!new Rect(workspaceStrip.RenderSize).Contains(p))return;
     if(!moved)SwitchWorkspace(tab);
     else if(dest!=null)MoveWorkspace(tab,workspaceBook.Tabs.IndexOf(dest));
   };
   DpiChanged+=(_,_)=>CancelTabDrag();
   Deactivated+=(_,_)=>CancelTabDrag();
 }
 void CancelTabDrag(){
   if(draggedLabel==null)return;
   draggedLabel=dragTarget=null;labelMoved=false;
   if(workspaceStrip.IsMouseCaptured)workspaceStrip.ReleaseMouseCapture();
   PaintTabSelection();
 }
 void SetTabDensity(double width){
   if(tabMenu==null)return;
   string label=workspaceReadOnly?"临时布局":workspaceBook.Startup.Count==0?"布局":"固定启动组";
   tabMenu.ToolTip=label+"　·　切换工作区、管理和导入导出";
   tabMenu.Content=width<880?"▾":label+" ▾";
   tabMenu.MinWidth=24;
   if(compactAreas!=null&&workspace!=null)compactAreas.Content=width<315?"分区":width<650?"分区 ▾":"分区 "+workspace.Leaves().Count()+" ▾";
   foreach(var button in workspaceButtons.Values){
     button.MinWidth=width<765?47:56;
     double budget=workspaceScroller.ActualWidth>0?Math.Floor(workspaceScroller.ActualWidth)-3:176;
     button.MaxWidth=Math.Max(button.MinWidth,Math.Min(budget,width<520?84:width<850?128:176));
   }
 }
 void PaintTabSelection(){
   foreach(var (tab,button) in workspaceButtons){
     bool active=tab==currentTab;
     button.Background=B(dragTarget==tab?Line:active?Bar:PanelBg);
     button.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
     if(button.Content is Border strip&&strip.Child is TextBlock caption){
       strip.BorderBrush=active||dragTarget==tab?B(Blue):Brushes.Transparent;
       caption.Foreground=B(active?White:Dim);
       caption.FontWeight=button.FontWeight;
     }
   }
 }
 void SelectTabMenu(Button origin){
   var menu=Col();
   foreach(var tab in workspaceBook.Tabs){
     var item=FlatTool("",()=>{HideWorkspacePopup();SwitchWorkspace(tab);},"switch."+tab.Id,tab.Name);
     var text=T(tab.Name,tab==currentTab?Blue:White,13,tab==currentTab);
     var row=Docked(text,left:ToolGlyph(tab==currentTab?"\uE73E":"",Blue));
     row.Background=Brushes.Transparent;row.Width=248;item.Content=row;
     menu.Children.Add(item);
   }
   ShowWorkspacePopup(origin,ScrollCommands(menu));
 }
 partial void RefreshWorkspaceStrip(){
   if(tabPlus==null)return;
   var tabs=workspaceBook.Tabs;
   if(!tabs.SequenceEqual(workspaceLabels.Children.OfType<Button>().Select(b=>b.Tag as WorkspaceTab))){
     workspaceButtons.Clear();workspaceLabels.Children.Clear();
     foreach(var tab in tabs){
       var button=StripButton(tab.Name,()=>SwitchWorkspace(tab),"tab."+tab.Id,tab.Name);
       button.Tag=tab;
       button.Padding=new Thickness(0);button.Margin=M(1,0);button.MinHeight=31;
       button.PreviewMouseLeftButtonDown+=(_,e)=>{
         if(e.ClickCount==2){e.Handled=true;RenameWorkspace(tab);return;}
         if(!FinishWorkspaceInput())return;
         e.Handled=true;
         if(workspaceStrip.CaptureMouse()){draggedLabel=tab;labelStart=e.GetPosition(workspaceLabels);}
       };
       button.MouseRightButtonUp+=(_,e)=>{e.Handled=true;ShowTabOptions(tab,button);};
       button.PreviewKeyDown+=(_,e)=>{
         if(e.Key==Key.Apps){e.Handled=true;ShowTabOptions(tab,button);}
         else if(e.Key==Key.F2){e.Handled=true;RenameWorkspace(tab);}
         else if(Keyboard.Modifiers==ModifierKeys.Alt&&e.SystemKey is Key.Left or Key.Right){
           e.Handled=true;MoveWorkspace(tab,tabs.IndexOf(tab)+(e.SystemKey==Key.Left?-1:1));
           workspaceButtons[tab].Focus();
         }
       };
       workspaceButtons.Add(tab,button);workspaceLabels.Children.Add(button);
     }
   }
   foreach(var (tab,button) in workspaceButtons){
     if(button.Content is Border {Child:TextBlock currentLabel})currentLabel.Text=tab.Name;
     else{
       var label=T(tab.Name,tab==currentTab?White:Dim,13,tab==currentTab);
       label.Margin=new Thickness(11,5,11,4);label.HorizontalAlignment=HorizontalAlignment.Center;
       button.Content=new Border{Child=label,BorderThickness=new Thickness(0,0,0,2)};
     }
     button.ToolTip=tab.Name+"　/　"+string.Join("、",tab.Root.Leaves().Select(a=>a.Kind))+
       "\n双击或按 F2 改名，拖动或按 Alt + ← / → 排序，右键管理";
     System.Windows.Automation.AutomationProperties.SetName(button,tab.Name);
   }
   PaintTabSelection();
   SetTabDensity(UiUnits(commandBar?.ActualWidth??1280));
   var active=workspaceButtons[currentTab];
   active.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>active.BringIntoView()));
 }
 bool WorkspaceTabKey(KeyEventArgs e){
   if(workspace==null)return false;
   if(draggedLabel!=null){
     if(e.Key==Key.Escape)CancelTabDrag();
     return e.Handled=true;
   }
   if(e.Key is not (Key.PageDown or Key.PageUp)||Keyboard.Modifiers!=ModifierKeys.Control)return false;
   ExecuteWorkspaceCommand(e.Key==Key.PageDown?"workspace.next":"workspace.previous");
   return e.Handled=true;
 }
 void HideWorkspacePopup(){if(areaPopup!=null)areaPopup.IsOpen=false;}
 void ShowWorkspacePopup(FrameworkElement anchor,UIElement content,PlacementMode placement=PlacementMode.Bottom,UIElement initialFocus=null){
   HideWorkspacePopup();
   var body=Block(content,Back,5);
   body.BorderThickness=new Thickness(1);body.CornerRadius=new CornerRadius(4);body.BorderBrush=B(Line);
   var popup=new Popup{PlacementTarget=anchor,Child=body,Placement=placement,AllowsTransparency=true,StaysOpen=false,VerticalOffset=2};
   body.PreviewKeyDown+=(_,e)=>{
     if(e.Handled||Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})return;
     if(e.Key==Key.Escape&&WorkspaceParent<NumericField>(e.OriginalSource as DependencyObject)?.Interacting==true)return;
     if(e.Key==Key.Escape){popup.IsOpen=false;anchor.Focus();e.Handled=true;}
     else if(e.Key is Key.Up or Key.Down && Keyboard.FocusedElement is not (TextBoxBase or ComboBox or NumericField)){
       if(Keyboard.FocusedElement is UIElement control){
         control.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
         e.Handled=true;
       }
     }
   };
   KeyboardNavigation.SetTabNavigation(body,KeyboardNavigationMode.Cycle);
   areaPopup=popup;popup.IsOpen=true;
   body.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     if(!popup.IsOpen)return;
     if(initialFocus!=null)initialFocus.Focus();
     else body.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
   }));
 }
 void ShowTabOptions(WorkspaceTab tab,Button anchor){
   var items=Col(T(tab.Name,Blue,13,true));
   int index=workspaceBook.Tabs.IndexOf(tab);
   void Item(string name,string id,Action run,bool enabled=true,string note=""){
     var button=StripButton(name,()=>{HideWorkspacePopup();run();},id,note==""?name:note);
     button.Content=Docked(T(name,White,13),right:T(note,Dim,11));
     ((DockPanel)button.Content).Width=285;((DockPanel)button.Content).Background=Brushes.Transparent;
     button.IsEnabled=enabled;button.Background=B(Back);items.Children.Add(button);
   }
   void Section(string name)=>items.Children.Add(T(name,Dim,11,true));
   if(anchor==tabMenu&&workspaceBook.Tabs.Count>1){
     Item("切换工作区　›","workspace.switch",()=>SelectTabMenu(anchor),true,"Ctrl + PgUp / PgDn");
     items.Children.Add(MenuSeparator());
   }
   Item("重命名","workspace.rename",()=>RenameWorkspace(tab),true,"F2");
   Item("复制工作区","workspace.copy",()=>DuplicateWorkspace(tab),workspaceBook.Tabs.Count<MaxWorkspaceTabs);
   Item("向左移动","workspace.left",()=>MoveWorkspace(tab,index-1),index>0,"Alt + ←");
   Item("向右移动","workspace.right",()=>MoveWorkspace(tab,index+1),index+1<workspaceBook.Tabs.Count,"Alt + →");
   Item("关闭工作区","workspace.close",()=>CloseWorkspace(tab),workspaceBook.Tabs.Count>1);
   Item("重新打开上次关闭的标签","workspace.reopen",()=>ReopenWorkspace(workspaceBook.Closed.FirstOrDefault()),workspaceBook.Closed.Count>0&&workspaceBook.Tabs.Count<MaxWorkspaceTabs);
   Section("分区与模板");
   Item("撤销布局调整","layout.undo",()=>{if(SwitchWorkspace(tab))UndoDock();},tab.Back.Count>0);
   Item("重做布局调整","layout.redo",()=>{if(SwitchWorkspace(tab))RedoDock();},tab.Forward.Count>0);
   Item("恢复当前工作区","workspace.reset",()=>{if(SwitchWorkspace(tab))ResetWorkspace();});
   Item("另存为个人模板…","workspace.template",()=>RenameWorkspace(tab,true),workspaceBook.Templates.Count<MaxWorkspaceTabs);
   Item("导出此工作区…","workspace.export",()=>ExportWorkspaces(tab));
   Item("导入布局…","workspace.import",ImportWorkspaces);
   Section("启动布局");
   Item("导出所有已打开的工作区…","workspace.exportAll",()=>ExportWorkspaces(null));
   Item("将当前标签组固定为启动布局","workspace.startup",()=>SetStartupGroup(true),!workspaceReadOnly);
   if(workspaceBook.Startup.Count!=0)Item("启动时继续上次退出的布局","workspace.resume",()=>SetStartupGroup(false));
   ShowWorkspacePopup(anchor,new ScrollViewer{Content=items,MaxHeight=Math.Max(180,DesktopBounds.Visible.Height*.78),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 }
 string NameWorkspace(WorkspaceTab tab,string name,bool template){
   var group=template?workspaceBook.Templates:workspaceBook.Tabs;
   string value=CleanTabName(name,"");
   if(value=="")return "请输入名称。";
   if(group.Any(t=>t!=tab&&value.Equals(t.Name,StringComparison.OrdinalIgnoreCase)))return "名称已使用。";
   if(template){
    if(group.Count>=MaxWorkspaceTabs)return "个人模板已满。";
    CaptureWorkspaceState();
    group.Add(new WorkspaceTab{Name=value,Source="personal",Root=CloneTree(tab.Root)});
   }else tab.Name=value;
   SaveWorkspace();RefreshWorkspaceStrip();return "";
 }
 void RenameWorkspace(WorkspaceTab tab,bool template=false){
   var d=Dialog(this,template?"另存为个人模板":"重命名工作区",455,192);
   var group=template?workspaceBook.Templates:workspaceBook.Tabs;
   var name=Box(template?UniqueTabName(group,tab.Name):tab.Name);name.MaxLength=40;
   var error=T("",Gold,12);
   var cancel=Btn("取消",d.Close);cancel.IsCancel=true;
   var ok=Btn(template?"保存模板":"确定",()=>{
     error.Text=NameWorkspace(tab,name.Text,template);
     if(error.Text!=""){name.Focus();return;}
     d.DialogResult=true;
   },true);ok.IsDefault=true;
   d.Content=Block(Col(T(template?"只保存分区与视图选项":"工作区名称",Dim,12),name,error,Row(ok,cancel)),PanelBg,12);
   d.Loaded+=(_,_)=>{name.Focus();name.SelectAll();};d.ShowDialog();
 }
}
