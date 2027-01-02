namespace Rotation;

partial class MainWin {
 // Collapsing is a display choice. Keep the split, ratio and both live views
 // mounted so typing T/N never runs a close handler or changes layout history.
 static Area OuterSplit(Area node,bool left){
   if(node?.A==null)return null;
   if(!node.Across)return OuterSplit(node.A,left)??OuterSplit(node.B,left);
   return OuterSplit(left?node.A:node.B,left)??node;
 }
 bool CanFoldWorkspace=>currentTab!=null&&maximized==null&&!SinglePaneLayout&&dragArea==null;
 bool OuterFolded(bool left)=>currentTab!=null&&(left?currentTab.LeftFold:currentTab.RightFold)!=null;
 void UnfoldFor(Area area){
   if(currentTab.LeftFold?.A?.Leaves().Contains(area)==true)currentTab.LeftFold=null;
   if(currentTab.RightFold?.B?.Leaves().Contains(area)==true)currentTab.RightFold=null;
   ApplyWorkspaceSides();
 }
 void ApplyWorkspaceSides(){
   if(currentTab==null)return;
   bool full=maximized==null&&!SinglePaneLayout;
   if(currentTab.LeftFold!=null&&currentTab.LeftFold!=OuterSplit(workspace,true))currentTab.LeftFold=null;
   if(currentTab.RightFold!=null&&currentTab.RightFold!=OuterSplit(workspace,false))currentTab.RightFold=null;
   if(full){
     foreach(var edge in edges.Where(e=>e.Node.Across)){
       bool left=currentTab.LeftFold==edge.Node,right=currentTab.RightFold==edge.Node;
       if(!left&&!right&&edge.Handle.Visibility==Visibility.Visible)continue;
       var grid=edge.Grid;
       var cols=grid.ColumnDefinitions;
       cols[0].MinWidth=left?0:Minimum(edge.Node.A,true);
       cols[2].MinWidth=right?0:Minimum(edge.Node.B,true);
       cols[0].Width=left?new(0):new(edge.Node.Ratio,GridUnitType.Star);
       cols[2].Width=right?new(0):new(1-edge.Node.Ratio,GridUnitType.Star);
       cols[1].Width=new(left||right?0:SplitGap);
       Display(grid.Children[0],!left);Display(edge.Handle,!left&&!right);Display(grid.Children[2],!right);
     }
   }
   Display(restoreLeft,full&&OuterFolded(true));
   Display(restoreRight,full&&OuterFolded(false));
 }
 Button restoreLeft,restoreRight;
 Button RestoreSideButton(bool left){
   string text=left?"‹ T":"N ›";
   string side=left?"左":"右";
   var button=FlatTool(text,()=>FoldWorkspaceSide(left),"area.restore."+(left?"left":"right"),
     "展开"+side+"侧分区，恢复原来的宽度。也可按 "+(left?"T":"N")+"。");
   button.Foreground=B(Blue);button.Visibility=Visibility.Collapsed;
   return button;
 }
 bool FoldWorkspaceSide(bool left){
   if(!CanFoldWorkspace||OuterSplit(workspace,left) is not {} split||!FinishWorkspaceInput())return false;
   bool close=!OuterFolded(left);
   if(left){
     currentTab.LeftFold=close?split:null;
     if(currentTab.RightFold==split)currentTab.RightFold=null;
   }else{
     currentTab.RightFold=close?split:null;
     if(currentTab.LeftFold==split)currentTab.LeftFold=null;
   }
   ApplyWorkspaceSides();
   status.Text=(close?"已收起":"已展开")+(left?"左侧分区   T":"右侧分区   N");
   return true;
 }
 bool WorkspaceSideKey(Area area,KeyEventArgs e){
   if(e.Handled||Keyboard.Modifiers!=ModifierKeys.None||e.Key is not (Key.T or Key.N)||
      PreferenceKeys.InputActive||dragArea!=null||Mouse.Captured!=null||areaPopup?.IsOpen==true)return false;
   if(e.IsRepeat)return e.Handled=true;
   bool left=e.Key==Key.T;
   // Recovery should still work if collapsing the panel moved a different
   // editor beneath the pointer. A local editor owns its other shortcuts.
   if(CanFoldWorkspace&&OuterFolded(left))return e.Handled=FoldWorkspaceSide(left);
   bool Local(Area owner){
     if(owner==null||owner.Frozen!=null)return false;
     switch(owner.Live?.Content){
       case BlueprintPane graph:return graph.HandleKey(e);
       case EnemyPane enemy:return enemy.HandleKey(e);
       case RulesPane rules:return rules.HandleKey(e);
       case BattlefieldPane field when !left:return field.HandleKey(e);
       case InteractivePane live:live.ToggleSidebar(left);break;
       case CurvePane curve when left:curve.ToggleSidebar();break;
       case InventoryShelf shelf:return shelf.ToggleSidebar(left);
       case ModManager manager:return manager.ToggleSidebar(left);
       case DebugPane debug:return debug.ToggleSidebar(left);
       case GuideReader manual when left:manual.ToggleSidebar();break;
       default:return false;
     }
     return true;
   }
   if(Local(area))return e.Handled=true;
   // Prefer the focused editor's own sidebars over hiding an entire split
   // when the pointer rests on a header or an editor without that sidebar.
   var focused=(maximized??workspace).Leaves().FirstOrDefault(a=>a.Panel?.IsKeyboardFocusWithin==true);
   if(focused!=area&&Local(focused))return e.Handled=true;
   return e.Handled=FoldWorkspaceSide(left);
 }
 // Give split-based editors the same reversible behavior as the workbench.
 // Save the user's resized column widths, including non-default star ratios.
 sealed class SideColumns {
   Grid owner;
   (GridLength Width,double Minimum,Visibility Visible)[] prior;
   internal bool? FoldedLeft {get;private set;}
   internal void Reset(){
     if(owner==null)return;
     for(int i=0;i<3;i++){
       owner.ColumnDefinitions[i].MinWidth=prior[i].Minimum;
       owner.ColumnDefinitions[i].Width=prior[i].Width;
       owner.Children[i].Visibility=prior[i].Visible;
     }
     owner=null;prior=null;FoldedLeft=null;
   }
   internal void Toggle(Grid grid,bool left){
     bool restore=FoldedLeft==left;
     Reset();
     if(restore)return;
     owner=grid;FoldedLeft=left;
     prior=grid.ColumnDefinitions.Select((c,i)=>(c.Width,c.MinWidth,grid.Children[i].Visibility)).ToArray();
     for(int i=0;i<3;i++){
       bool visible=i==(left?2:0);
       grid.ColumnDefinitions[i].MinWidth=0;
       grid.ColumnDefinitions[i].Width=visible?new(1,GridUnitType.Star):new(0);
       Display(grid.Children[i],visible);
     }
   }
 }
}
