namespace Rotation;

partial class MainWin {
 // The outer surface owns a drag throughout. Moving the guide never remeasures
 // a ScrollViewer or replaces a child editor while the button is pressed.
 const double SplitGap=5,MinArea=88;
 sealed record AreaEdge(Area Node,Grid Grid,GridSplitter Handle);
 readonly List<AreaEdge> edges=[];
 Canvas dockGuide;
 DockDrag dragArea;
 sealed class DockDrag {
   internal Point Start,Last;
   internal double GrabOffset;
   internal AreaEdge Edge;
   internal Area Source;
   internal bool Right,Bottom,Swap,Menu,Across;
   internal bool? ForceAxis;
   internal readonly Dictionary<AreaEdge,double> Sizing=[];
   internal Area Proposal;
   internal string Caption;
   internal Cursor OldCursor;
 }
 static double Minimum(Area a,bool across)=>a.A==null?MinArea:a.Across==across?
   Minimum(a.A,across)+SplitGap+Minimum(a.B,across):Math.Max(Minimum(a.A,across),Minimum(a.B,across));
 static Area CopySplits(Area a)=>a.A==null?a:new(a.Across,a.Ratio,CopySplits(a.A),CopySplits(a.B));
 void DetachPriorLeaf(Area leaf,Area previous){
   for(int i=0;i<currentTab.Back.Count;i++)
     if(currentTab.Back[i].Leaves().Contains(leaf))currentTab.Back[i]=ReplaceLeaf(currentTab.Back[i],leaf,previous);
 }
 static Area PreviousView(Area a)=>new(a.Kind){Live=a.Live,Views=a.Views,LastEditors=a.LastEditors,PendingRestore=a.PendingRestore,PendingResult=a.PendingResult,Frozen=a.Frozen,Curves=a.Curves,Battlefield=a.Battlefield,MissingId=a.MissingId,Extra=a.Extra};
 static Area NewView(Area a)=>CloneTree(a);
 Rect BoundsOf(FrameworkElement el)=>new(el.TranslatePoint(new Point(0,0),rootGrid),el.RenderSize);
 // Rounding star-sized cells can leave a split grid one pixel wider than
 // its slot. Use the parent's allocation so linked dividers save the same
 // ratio even when their editors request slightly different render sizes.
 Rect SplitBounds(Grid grid){
   var slot=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(grid);
   if(slot.IsEmpty||VisualTreeHelper.GetParent(grid) is not UIElement parent)return BoundsOf(grid);
   return new Rect(parent.TranslatePoint(slot.TopLeft,rootGrid),slot.Size);
 }
 Rect WorkspaceRect=>new(rootGrid.RenderSize);
 static double Along(Point p,bool across)=>across?p.X:p.Y;
 static double LengthOf(Rect r,bool across)=>across?r.Width:r.Height;
 static double OriginOf(Rect r,bool across)=>across?r.X:r.Y;
 static double EdgeCenter(Rect r,bool across)=>OriginOf(r,across)+LengthOf(r,across)/2;
 Grid AreaSplit(Area a,UIElement first,UIElement second){
   var g=Split(a.Across,first,second,a.Ratio,Minimum(a.A,a.Across),Minimum(a.B,a.Across));
   var bar=(GridSplitter)g.Children[1];
   var edge=new AreaEdge(a,g,bar);edges.Add(edge);
   bar.Cursor=a.Across?Cursors.SizeWE:Cursors.SizeNS;
   bar.ToolTip="拖动调整大小   Ctrl 吸附   Shift 联动对齐边界   右键区域菜单";
   bar.MouseEnter+=(_,_)=>bar.Background=B("#518AC8");
   bar.MouseLeave+=(_,_)=>bar.Background=B("#101215");
   bar.PreviewMouseLeftButtonDown+=(_,e)=>{
     e.Handled=true;
     BeginDock(new(){Edge=edge,Start=e.GetPosition(rootGrid),Across=a.Across});
   };
   bar.PreviewMouseRightButtonDown+=(_,e)=>{
     if(dragArea!=null)return;
     e.Handled=true;EdgeMenu(edge,e.GetPosition(rootGrid));
   };
   // Retain keyboard resizing for focused dividers.
   bar.KeyUp+=(_,e)=>{
     if(e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))return;
     var bounds=SplitBounds(g);double n=LengthOf(bounds,a.Across)-SplitGap;
     if(n<=0)return;
     priorLayout=CopySplits(workspace);
     a.Ratio=Math.Clamp((a.Across?g.ColumnDefinitions[0].ActualWidth:g.RowDefinitions[0].ActualHeight)/n,.01,.99);
     SaveWorkspace();
   };
   return g;
 }
 UIElement Corners(Area a,DockPanel body){
   if(maximized!=null||SinglePaneLayout)return body;
   var panel=new Grid{ClipToBounds=true};
   panel.Children.Add(body);
   foreach(bool right in new[]{false,true})foreach(bool bottom in new[]{false,true}){
     var corner=new Border{
       Width=10,Height=10,Background=Brushes.Transparent,Cursor=Cursors.Cross,
       VerticalAlignment=bottom?VerticalAlignment.Bottom:VerticalAlignment.Top,
       HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,
       ToolTip="向内拖动拆分，拖到相邻区域合并。Ctrl 拖动交换，Shift 拖动复制。"
     };
     var handle=new System.Windows.Shapes.Path{
       Data=Geometry.Parse("M0,0 H9 L0,9 Z"),Fill=B("#718095"),Opacity=.48,
       RenderTransformOrigin=new(.5,.5),RenderTransform=new ScaleTransform(right?-1:1,bottom?-1:1)};
     corner.Child=handle;
     corner.MouseEnter+=(_,_)=>{handle.Fill=B(Blue);handle.Opacity=1;};
     corner.MouseLeave+=(_,_)=>{handle.Fill=B("#718095");handle.Opacity=.48;};
     corner.MouseLeftButtonDown+=(_,e)=>{
       e.Handled=true;
       BeginDock(new(){Source=a,Start=e.GetPosition(rootGrid),Right=right,Bottom=bottom,
         Swap=Keyboard.Modifiers.HasFlag(ModifierKeys.Control)});
     };
     panel.Children.Add(corner);
   }
   return panel;
 }
 void InitDocking(){
   rootGrid.PreviewMouseMove+=(_,e)=>{
     if(dragArea==null)return;
     e.Handled=true;UpdateDock(e.GetPosition(rootGrid),Keyboard.Modifiers);
   };
   rootGrid.PreviewMouseUp+=(_,e)=>{
     if(dragArea==null)return;
     e.Handled=true;
     if(e.ChangedButton!=MouseButton.Left||dragArea.Menu)return;
     UpdateDock(e.GetPosition(rootGrid),Keyboard.Modifiers);EndDock(true);
   };
   rootGrid.PreviewMouseDown+=(_,e)=>{
     if(dragArea==null)return;
     e.Handled=true;
     if(e.ChangedButton==MouseButton.Right)EndDock(false);
     else if(e.ChangedButton==MouseButton.Left&&dragArea.Menu){
       UpdateDock(e.GetPosition(rootGrid),Keyboard.Modifiers);EndDock(true);
     }
   };
   rootGrid.PreviewMouseWheel+=(_,e)=>{if(dragArea!=null)e.Handled=true;};
   rootGrid.LostMouseCapture+=(_,e)=>{if(e.OriginalSource==rootGrid)EndDock(false);};
   // A toolbar or status row may wrap while a simulation finishes. Keep the
   // pointer captured through that reflow and re-check the available space.
   rootGrid.SizeChanged+=(_,_)=>{
     if(dragArea is {} gesture)UpdateDock(gesture.Last,Keyboard.Modifiers);
   };
   Deactivated+=(_,_)=>EndDock(false);
   DpiChanged+=(_,_)=>EndDock(false);
   PreviewKeyUp+=(_,e)=>{
     if(dragArea==null)return;
     if(e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift)
       UpdateDock(dragArea.Last,Keyboard.Modifiers);
   };
 }
 bool DockKey(KeyEventArgs e){
   if(dragArea is not {} d)return false;
   e.Handled=true;
   if(e.Key==Key.Escape)EndDock(false);
   else if(e.Key==Key.Enter)EndDock(true);
   else{
     if(e.Key==Key.Tab&&d.Edge==null&&!e.IsRepeat)d.ForceAxis=!d.Across;
     UpdateDock(d.Last,Keyboard.Modifiers);
   }
   return true;
 }
 void BeginDock(DockDrag d){
   if(dragArea!=null||maximized!=null||!rootGrid.IsVisible)return;
   CaptureWorkspaceState();
   if(!Mouse.Capture(rootGrid,CaptureMode.Element))return;
   if(d.Edge!=null)d.GrabOffset=Along(d.Start,d.Across)-EdgeCenter(BoundsOf(d.Edge.Handle),d.Across);
   d.OldCursor=rootGrid.Cursor;
   dragArea=d;rootGrid.Cursor=d.Edge==null?Cursors.Cross:d.Edge.Handle.Cursor;
   UpdateDock(d.Start,Keyboard.Modifiers);
 }
 void EndDock(bool accept){
   if(dragArea is not {} d)return;
   dragArea=null;rootGrid.Cursor=d.OldCursor;
   if(rootGrid.IsMouseCaptured)rootGrid.ReleaseMouseCapture();
   dockGuide.Children.Clear();
   CheckWorkspaceSize();
   if(!accept)return;
   if(d.Edge!=null){
     if(d.Sizing.Count==0)return;
     priorLayout=CopySplits(workspace);
     foreach(var (edge,ratio) in d.Sizing){
       var a=edge.Node;a.Ratio=ratio;
       var first=new GridLength(ratio,GridUnitType.Star);
       var last=new GridLength(1-ratio,GridUnitType.Star);
       if(a.Across){edge.Grid.ColumnDefinitions[0].Width=first;edge.Grid.ColumnDefinitions[2].Width=last;}
       else{edge.Grid.RowDefinitions[0].Height=first;edge.Grid.RowDefinitions[2].Height=last;}
     }
     SaveWorkspace();
   }else if(d.Proposal!=null&&ValidArea(d.Proposal)&&LeavingDraft(workspace.Leaves().Except(d.Proposal.Leaves()))){
     priorLayout=workspace;workspace=d.Proposal;
     ArrangeAreas();
   }
 }
 void UpdateDock(Point p,ModifierKeys keys){
   var d=dragArea;if(d==null)return;
   d.Last=p;d.Proposal=null;d.Caption=null;d.Sizing.Clear();dockGuide.Children.Clear();
   if(d.Edge!=null)ResizePreview(d,keys);
   else DockPreview(d,keys);
 }
 static double SnapTo(double value,double size){
   double best=Math.Round(value/20)*20,dist=13;
   foreach(double part in new[]{.2,.25,1d/3,.4,.5,.6,2d/3,.75,.8}){
     var x=part*size;
     if(Math.Abs(x-value)<dist){dist=Math.Abs(x-value);best=x;}
   }
   return best;
 }
 void ResizePreview(DockDrag d,ModifierKeys keys){
   var e=d.Edge;bool axis=d.Across;
   var line=BoundsOf(e.Handle);double origin=EdgeCenter(line,axis);
   double delta=Along(d.Last,axis)-d.GrabOffset-origin;
   if(Math.Abs(delta)<.5)return;
   var bounds=SplitBounds(e.Grid);
   if(keys.HasFlag(ModifierKeys.Control)){
     double first=origin-OriginOf(bounds,axis)-SplitGap*.5;
     delta=SnapTo(first+delta,LengthOf(bounds,axis)-SplitGap)-first;
   }
   var group=keys.HasFlag(ModifierKeys.Shift)?
     edges.Where(x=>x.Handle.IsVisible&&x.Node.Across==axis&&Math.Abs(EdgeCenter(BoundsOf(x.Handle),axis)-origin)<=6).ToArray():[e];
   double lo=double.NegativeInfinity,hi=double.PositiveInfinity;
   foreach(var part in group){
     var r=ReferenceEquals(part,e)?bounds:SplitBounds(part.Grid);
     double left=OriginOf(r,axis)+SplitGap*.5;
     lo=Math.Max(lo,left+Minimum(part.Node.A,axis));
     hi=Math.Min(hi,left+LengthOf(r,axis)-SplitGap-Minimum(part.Node.B,axis));
   }
   if(hi<lo)return;
   double boundary=Math.Clamp(origin+delta,lo,hi);
   if(Math.Abs(boundary-origin)<.5)return;
   foreach(var part in group){
     var r=ReferenceEquals(part,e)?bounds:SplitBounds(part.Grid);
     var total=LengthOf(r,axis)-SplitGap;
     d.Sizing[part]=(boundary-OriginOf(r,axis)-SplitGap*.5)/total;
     GuideLine(r,boundary,axis);
   }
   double size=boundary-OriginOf(bounds,axis)-SplitGap*.5;
   int other=(int)Math.Round(LengthOf(bounds,axis)-SplitGap-size);
   string title=$"{size:0}  /  {other}  DIP     {size/(LengthOf(bounds,axis)-SplitGap):0%}";
   if(group.Length>1)title+=$"   ·   联动 {group.Length} 条边";
   ShowGuide(d,title);
 }
 void Shade(Rect r,string color="#2B74BCFF"){
   var region=new Border{Width=r.Width,Height=r.Height,BorderThickness=new Thickness(1.5),
     Background=B(color),BorderBrush=B(Blue),CornerRadius=new CornerRadius(3)};
   Canvas.SetLeft(region,r.X);Canvas.SetTop(region,r.Y);dockGuide.Children.Add(region);
 }
 void GuideLine(Rect r,double pos,bool along){
   var line=new Border{Background=B("#7ACFFF"),Width=along?3:r.Width,Height=along?r.Height:3};
   Canvas.SetLeft(line,along?pos-1.5:r.Left);Canvas.SetTop(line,along?r.Top:pos-1.5);
   dockGuide.Children.Add(line);
 }
 void ShowGuide(DockDrag d,string text){
   d.Caption=text;
   var tag=new Border{Background=B("#F1121A24"),BorderBrush=B("#678FB1"),BorderThickness=new Thickness(1),
     Padding=M(6,3),CornerRadius=new CornerRadius(5),Child=T(text,White,12,true)};
   tag.Measure(rootGrid.RenderSize);
   Canvas.SetLeft(tag,Math.Clamp(d.Last.X+15,2,Math.Max(2,rootGrid.ActualWidth-tag.DesiredSize.Width-3)));
   Canvas.SetTop(tag,Math.Clamp(d.Last.Y<50?d.Last.Y+20:d.Last.Y-tag.DesiredSize.Height-9,2,Math.Max(2,rootGrid.ActualHeight-tag.DesiredSize.Height-3)));
   dockGuide.Children.Add(tag);
 }
}
