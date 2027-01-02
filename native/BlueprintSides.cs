namespace Rotation;

sealed partial class BlueprintPane {
 // This is a viewport preference. Two views of the same graph can use
 // different sidebars without changing the document or its undo stack.
 bool? localTreeOpen,localInspectorOpen;
 Point? anchorBeforeSideChange;
 bool preferTree;
 Action refreshSideButtons;
 bool TreeShown=>toolPanel.Visibility==Visibility.Visible;
 bool InspectorShown=>inspector.Visibility==Visibility.Visible;
 void ToggleGraphTree()=>ToggleGraphSide(true);
 void ToggleGraphInspector()=>ToggleGraphSide(false);
 void ToggleGraphSide(bool treeSide){
   // Pin a world point to the editor, including the case where opening one
   // side also resizes or closes the other. Repeated keys can share one layout.
   if(anchorBeforeSideChange==null&&world.IsVisible&&viewport.ActualWidth>0){
     anchorBeforeSideChange=world.TranslatePoint(default,this);
     viewport.LayoutUpdated+=RestoreSideAnchor;
   }
   bool open=treeSide?!TreeShown:!InspectorShown;
   if(open)preferTree=treeSide;
   if(treeSide){
     if(workspaceCamera!=null)workspaceCamera.TreeOpen=open;
     else localTreeOpen=open;
   }else{
     if(workspaceCamera!=null)workspaceCamera.InspectorOpen=open;
     else localInspectorOpen=open;
   }
   ArrangeGraphSides();
 }
 void RestoreSideAnchor(object sender,EventArgs e){
   // A fixed-size editor may not be re-arranged when its inner DockPanel is.
   viewport.LayoutUpdated-=RestoreSideAnchor;
   var anchor=anchorBeforeSideChange;
   anchorBeforeSideChange=null;
   if(!world.IsVisible||anchor==null)return;
   var offset=TranslatePoint(anchor.Value,viewport)-world.TranslatePoint(default,viewport);
   shift.X+=offset.X;shift.Y+=offset.Y;
   if(workspaceCamera!=null)PersistView();
 }
 void ArrangeGraphSides(){
   if(rules!=null)return;
   double width=ActualWidth>0?ActualWidth:double.MaxValue;
   double height=ActualHeight>0?ActualHeight:double.MaxValue;
   bool adaptive=workspaceCamera!=null;
   bool left=workspaceCamera?.TreeOpen??localTreeOpen??
     ((!adaptive||width>=970&&height>=350)&&(!timelineMode||SplitVisible||s.Issues.Count>0));
   bool right=workspaceCamera?.InspectorOpen??localInspectorOpen??(!adaptive||width>=716&&height>=267);
   // On a narrow split keep the most recently opened panel accessible.
   if(left&&right&&width<650){
     left=preferTree;right=!preferTree;
   }
   double room=Math.Max(80,width-112);
   // Let the tree share the width reduction in a docked split. Keep room for
   // both node menus at the current text scale and the full property editor.
   double treeWidth=adaptive&&right?Math.Clamp(Math.Max(176*PreferenceTheme.FontRatio,width*.145),176,216):216;
   toolPanel.Width=Math.Min(treeWidth,room);
   inspector.Width=Math.Min(258,room);
   MainWin.Display(toolPanel,left);
   MainWin.Display(inspector,right);
   refreshSideButtons?.Invoke();
 }
 Button GraphSideButton(bool left){
   string key=left?"T":"N";
   var stripe=new Border{Width=4,Margin=M(1,1),HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right};
   var icon=new Border{BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(2),Width=16,Height=13,Child=stripe};
   var letter=T(key,Dim,11,true);
   letter.Margin=new Thickness(4,0,0,0);
   var button=GraphTool("",()=>ToggleGraphSide(left));
   button.Content=Row(icon,letter);button.Padding=M(5,2);
   System.Windows.Automation.AutomationProperties.SetAutomationId(button,"workspace:blueprint."+(left?"tree":"inspector"));
   void UpdateButton(){
     bool open=left?TreeShown:InspectorShown;
     string label=(open?"收起":"展开")+(left?"左侧栏":"右侧栏");
     string target=left?(timelineMode&&!SplitVisible?"查看时间轴中的错误和提醒。":"查找节点并查看图中的错误和提醒。"):"调整所选项目的属性，点空白处查看蓝图设置。";
     button.ToolTip=label+"   "+key+"\n"+target;
     System.Windows.Automation.AutomationProperties.SetName(button,label);
     System.Windows.Automation.AutomationProperties.SetAcceleratorKey(button,key);
     icon.BorderBrush=letter.Foreground=B(open?Blue:Dim);
     stripe.Background=B(open?Blue:"#555C66");
     button.Background=open?B("#303944"):Brushes.Transparent;
   }
   refreshSideButtons+=UpdateButton;UpdateButton();
   return button;
 }
}
