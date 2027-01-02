namespace Rotation;

partial class MainWin {
 static (string Key,string Icon) Category(string group)=>group switch{
   "队伍与配装"=>("roster","\uE716"),"排轴编辑"=>("rotation","\uE8FD"),"战斗分析"=>("analysis","\uE9D2"),
   "工坊与蓝图"=>("workshop","\uE90F"),"规则与调试"=>("rules","\uE713"),"实战与对照"=>("practice","\uE7C1"),
   "帮助与工具"=>("tools","\uE897"),_=>(group??"unknown","\uE80A")
 };
 static string GroupEditor(Area area,string group){
   var choices=editors.Where(e=>e.Group==group);
   if(choices.Any(e=>e.Title==area.Kind))return area.Editor;
   // An older/newer layout can refer to a disabled editor or one that moved.
   if(area.LastEditors?.TryGetValue(Category(group).Key,out var last)==true&&choices.Any(e=>e.Id==last))return last;
   return choices.First().Id;
 }
 static void RememberEditor(Area area,string next){
   var from=editors.FirstOrDefault(e=>e.Title==area.Kind);
   var to=editors.First(e=>e.Title==next);
   // PreviousView retains the existing dictionary for undo. Write a new one
   // only after the switch has passed all unsaved-change and input checks.
   Dictionary<string,string> selected=area.LastEditors==null?new():new(area.LastEditors);
   if(from.Id!=null)selected[Category(from.Group).Key]=from.Id;
   selected[Category(to.Group).Key]=to.Id;
   area.LastEditors=selected;
 }
 static Button PickerButton(string id,string label,Action open,UIElement content,string tip){
   var button=WorkspaceControl(Btn("",open,false,tip),id,label);
   button.Margin=M(2,2);button.Padding=M(4,1);button.MinWidth=0;button.MinHeight=24;
   button.Background=B(Line);button.Content=content;
   button.HorizontalAlignment=HorizontalAlignment.Left;
   button.PreviewKeyDown+=(_,e)=>{
     if(e.Key==Key.Down){e.Handled=true;open();}
   };
   System.Windows.Automation.AutomationProperties.SetHelpText(button,tip);
   return button;
 }
 Button GroupSelector(Area a,Action open){
   var group=editors.FirstOrDefault(e=>e.Title==a.Kind).Group;
   return PickerButton("area.menu","功能分类",open,Row(ToolGlyph(Category(group).Icon,White,14),ToolGlyph("\uE70D",Dim,9)),
     (group??"功能分类")+"　·　切换大类，回到本分区上次选择的编辑器。\n右键标题栏可拆分、还原或关闭这个分区。");
 }
 Button EditorSelector(Area a,TextBlock title){
   var item=editors.FirstOrDefault(e=>e.Title==a.Kind);
   Button editor=null;
   void Select(){if(FinishWorkspaceInput())OpenAreaMenu(a,item.Group,editor);}
   title.Margin=M(4,0);title.ToolTip=null;title.MinWidth=0;
   var content=Docked(title,left:ToolGlyph(item.Icon??"\uE7BA",White,13),right:ToolGlyph("\uE70D",Dim,9));
   content.Background=Brushes.Transparent;
   string tip=(item.Group??"缺少编辑器")+"　›　"+a.Kind+"\n"+(a.MissingId??EditorHelp(item.Id))+"\n点击在本分区切换同类编辑器。";
   editor=PickerButton("area.editor",a.Kind,Select,content,tip);
   editor.Margin=new Thickness(1,2,2,2);return editor;
 }
 void OpenAreaMenu(Area a,string group=null,Button source=null){
   var anchor=source??AreaButton(a,"area.menu");
   if(anchor==null)return;
   bool picker=group!="区域操作";
   if(picker&&areaPopup is {IsOpen:true,Tag:"workspace.picker"} open&&open.PlacementTarget==anchor){
     HideWorkspacePopup();anchor.Focus();return;
   }
   var list=Col();var entries=new List<Button>();Button focus=null;
   var active=editors.FirstOrDefault(item=>item.Title==a.Kind).Group;
   Button RowEntry(string id,string title,string glyph,string aside,string help,Action run,bool selected=false){
     var entry=WorkspaceControl(Btn("",run,selected,help),id,title);
     if(!selected)entry.Background=B(Back);
     var line=Docked(T(title,White,13),left:AreaIcon(glyph),right:T(aside,selected?"#E3EFFC":Dim,11));
     line.Background=Brushes.Transparent;line.Width=(group==null?144:214)*Math.Max(1,PreferenceTheme.FontRatio);
     entry.Content=line;entry.Margin=M(0,1);entry.Padding=M(4,3);
     System.Windows.Automation.AutomationProperties.SetHelpText(entry,help);
     ToolTipService.SetPlacement(entry,PlacementMode.Right);ToolTipService.SetHorizontalOffset(entry,6);
     ToolTipService.SetShowOnDisabled(entry,true);entries.Add(entry);
     if(selected)focus=entry;
     return entry;
   }
   void Choose(string id){
     HideWorkspacePopup();
     DispatchWorkspaceCommand(id,a);
   }
   if(group==null){
     list.Children.Add(T("功能分类",Dim,11,true));
     foreach(var name in editors.Select(item=>item.Group).Distinct()){
       string id=GroupEditor(a,name);
       string help=name==active?"当前分类。右侧下拉可更换编辑器。":"切换到"+EditorTitle(id)+"。右侧下拉可更换同类编辑器。";
       RowEntry("area.group."+name,name,Category(name).Icon,name==active?"✓":"",help,()=>Choose("editor."+id),name==active);
     }
   }else{
     list.Children.Add(T(group,Dim,11,true));
     if(group=="区域操作"){
       var commands=CommandList(a).ToDictionary(c=>c.Id);
       void Operation(string id,string glyph){
         if(!commands.TryGetValue(id,out var cmd))return;
         var entry=RowEntry(id,cmd.Title,glyph,cmd.Keys,cmd.Tip,()=>Choose(id));entry.IsEnabled=cmd.Enabled;
       }
       if(LessonEntry(a.Kind))Operation("help.learn","\uE897");
       Operation("area.splitX","\uE7C4");Operation("area.splitY","\uE8FD");
       Operation("area.maximize","\uE740");Operation("area.close","\uE711");
       if(CanFoldWorkspace&&OuterSplit(workspace,true)!=null){
         Operation("area.left","\uE76B");Operation("area.right","\uE76C");
       }
       Operation("layout.undo","\uE7A7");Operation("layout.redo","\uE7A6");
       if(SupportsComparison(a))Operation("area.pin","\uE718");
       if(a.Frozen==null&&HasLocalOptions(a))Operation("area.options","\uE713");
       if(FeatureAction("OpenPreferences")!=null)Operation("preferences","\uE713");
     }else{
       foreach(var item in editors.Where(e=>e.Group==group)){
         string keys=AreaHint(item.Title,Array.IndexOf(editors,item));
         string id="editor."+item.Id;
         var tip=EditorHelp(item.Id)+(keys==""?"":"\n切换当前分区　"+keys);
         var entry=RowEntry(id,item.Title,item.Icon,keys,tip,()=>Choose(id),a.Kind==item.Title);
         focus??=entry;
       }
     }
   }
   if(!picker)foreach(var entry in entries)list.Children.Add(entry);
   else list.Children.Add(PickerColumns(entries,group==null));
   var scroll=ScrollCommands(list);
   scroll.MaxWidth=Math.Max(190,DesktopBounds.Visible.Width*.74-24);
   scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
   ShowWorkspacePopup(anchor,scroll,initialFocus:focus);
   if(picker)TogglePickerOnPress(areaPopup,anchor);
 }
 // A non-sticky Popup dismisses itself on outside mouse-down, before the
 // anchor's Click (mouse-up). Consume just the press on its own opener.
 static void TogglePickerOnPress(Popup popup,Button anchor){
   popup.Tag="workspace.picker";
   var input=InputManager.Current;
   void Press(object sender,PreProcessInputEventArgs e){
     if(!popup.IsOpen||e.StagingItem.Input is not MouseButtonEventArgs {ChangedButton:MouseButton.Left} mouse||
        mouse.RoutedEvent!=Mouse.PreviewMouseDownEvent||!anchor.IsVisible||
        !new Rect(anchor.RenderSize).Contains(mouse.GetPosition(anchor)))return;
     e.Cancel();popup.IsOpen=false;anchor.Focus();
   }
   input.PreProcessInput+=Press;
   popup.Closed+=(_,_)=>input.PreProcessInput-=Press;
 }
 // Keep the original top-to-bottom sequence, including Tab and shortcut order.
 static FrameworkElement PickerColumns(List<Button> entries,bool categories){
   const int limit=6;
   int rows=categories&&entries.Count>limit?Math.Min(limit,(entries.Count+1)/2):limit;
   var columns=Row();
   for(int start=0;start<entries.Count;start+=rows){
     var column=Col();column.VerticalAlignment=VerticalAlignment.Top;
     if(start>0)columns.Children.Add(new Border{Width=1,Background=B(Line),Margin=M(5,3)});
     columns.Children.Add(column);
     for(int i=start;i<Math.Min(start+rows,entries.Count);i++){
       var button=entries[i];
       if(start+rows<entries.Count)ToolTipService.SetPlacement(button,PlacementMode.Left);
       column.Children.Add(button);
     }
   }
   columns.PreviewKeyDown+=(_,e)=>{
     if(e.Key is not (Key.Left or Key.Right)||Keyboard.Modifiers!=ModifierKeys.None||
        Keyboard.FocusedElement is not Button current)return;
     int at=entries.IndexOf(current);
     if(at<0)return;
     int to=at/rows+(e.Key==Key.Right?1:-1);
     e.Handled=true;
     if(to<0||to*rows>=entries.Count)return;
     entries[Math.Min(to*rows+at%rows,entries.Count-1)].Focus();
   };
   return columns;
 }
}
