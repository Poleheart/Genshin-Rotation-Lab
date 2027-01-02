namespace Rotation;

partial class MainWin {
 StepDrag activeStepDrag;
 sealed class StepDrag {
   readonly MainWin win;
   readonly Border host;
   readonly DataGrid table;
   readonly Grid surface;
   readonly Canvas guide=new(){IsHitTestVisible=false,ClipToBounds=true};
   readonly Button[] sections;
   readonly Action<string> feedback;
   readonly DispatcherTimer timer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(55)};
   readonly Border insertion=new(){Height=3,CornerRadius=new CornerRadius(1.5)};
   readonly Border highlight=new(){CornerRadius=new CornerRadius(3),BorderThickness=new Thickness(2)};
   readonly TextBlock caption=T("",White,12,true);
   readonly Border badge;
   readonly Border dot=new(){CornerRadius=new CornerRadius(5)};
   int[] rows=[];
   int pressed=-1;
   StepRow editOnRelease;
   Point origin,pointer;
   StepTarget? target;
   bool copy;
   long revision;
   int edge;
   internal int Ticks {get;private set;}
   internal StepTarget? Target=>target;
   internal bool Copying=>copy;
   internal StepDrag(MainWin win,Border host,DataGrid table,Grid surface,Button[] sections,Action<string> feedback){
     this.win=win;this.host=host;this.table=table;this.surface=surface;
     this.sections=sections;this.feedback=feedback;
     badge=Block(caption,"#1D2025",2);badge.BorderThickness=new Thickness(1);badge.CornerRadius=new CornerRadius(4);
     surface.Children.Add(guide);
     table.PreviewMouseLeftButtonDown+=OnPress;
     surface.PreviewMouseMove+=OnMove;
     surface.PreviewMouseRightButtonDown+=(_,e)=>{if(Active){Cancel();e.Handled=true;}};
     surface.PreviewMouseLeftButtonUp+=(_,e)=>{
       pressed=-1;
       if(!Active)return;
       e.Handled=true;
       if(editOnRelease is {} step){
         var source=table.InputHitTest(e.GetPosition(table)) as DependencyObject;
         bool same=source!=null&&ItemsControl.ContainerFromElement(table,source) is DataGridRow row&&ReferenceEquals(row.Item,step);
         Cancel();
         if(same&&revision==win.planRevision&&host.Tag==table&&step.Step.Parent==win.Steps)
           win.EditStep(host,step.Index-1);
         return;
       }
       pointer=e.GetPosition(surface);Update(Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
       var drop=target;
       var selection=rows;
       bool duplicate=copy;
       Cancel();
       if(drop is {} at&&revision==win.planRevision&&host.Tag==table)win.ApplyStepPlacement(host,selection,at,duplicate);
     };
     surface.LostMouseCapture+=(_,e)=>{if(Active&&e.OriginalSource==surface)Cancel();};
     surface.Unloaded+=(_,_)=>{pressed=-1;if(Active)Cancel();};
     surface.IsVisibleChanged+=(_,_)=>{if(!surface.IsVisible&&Active)Cancel();};
     timer.Tick+=(_,_)=>ScrollOnce();
   }
   bool Active=>win.activeStepDrag==this;
   void OnPress(object sender,MouseButtonEventArgs e){
     pressed=-1;
     var source=e.OriginalSource as DependencyObject;
     if(FromCount(source)||WorkspaceParent<ButtonBase>(source)!=null||source==null)return;
     if(ItemsControl.ContainerFromElement(table,source) is not DataGridRow {Item:StepRow row})return;
     // Shift extends the native DataGrid selection. A small unintentional
     // pointer motion while choosing the range must not move a single row.
     if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return;
     if(e.ClickCount%2==0&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){
       // Opening a dismissible popup on the second down lets the same
       // gesture's outside mouse-up dismiss it. Finish the click first.
       e.Handled=true;
       if(BeginCapture())editOnRelease=row;
       return;
     }
     pressed=row.Index-1;
     var selected=SelectedSteps(table);
     rows=selected.Contains(pressed)?selected:[pressed];
     origin=e.GetPosition(surface);
   }
   bool BeginCapture(){
     win.activeStepDrag?.Cancel();
     if(!surface.CaptureMouse())return false;
     revision=win.planRevision;win.activeStepDrag=this;
     win.Deactivated+=Deactivate;
     win.DpiChanged+=Dpi;
     win.PreviewKeyUp+=KeyUp;
     return true;
   }
   void OnMove(object sender,MouseEventArgs e){
     if(e.LeftButton!=MouseButtonState.Pressed){pressed=-1;if(Active)Cancel();return;}
     if(editOnRelease!=null)return;
     if(pressed<0&&!Active)return;
     pointer=e.GetPosition(surface);
     if(!Active){
       var delta=pointer-origin;
       if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
       pressed=-1;
       if(!win.FinishWorkspaceInput()||table!=host.Tag||!surface.IsVisible)return;
       if(!BeginCapture())return;
       surface.ForceCursor=true;
       var from=SelectedSteps(table);
       if(!rows.SequenceEqual(from)){
         table.UnselectAll();
         foreach(int i in rows)table.SelectedItems.Add(table.Items[i]);
       }
     }
     e.Handled=true;
     Update(Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
   }
   void Deactivate(object sender,EventArgs e)=>Cancel();
   void Dpi(object sender,DpiChangedEventArgs e)=>Cancel();
   void KeyUp(object sender,KeyEventArgs e){
     if(editOnRelease==null&&e.Key is Key.LeftCtrl or Key.RightCtrl)Update(Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
   }
   internal void KeyDown(KeyEventArgs e){
     e.Handled=true;
     if(e.Key==Key.Escape)Cancel();
     else if(editOnRelease==null&&e.Key is Key.LeftCtrl or Key.RightCtrl)Update(true);
   }
   internal void Cancel(){
     if(!Active)return;
     win.activeStepDrag=null;pressed=-1;editOnRelease=null;timer.Stop();
     win.Deactivated-=Deactivate;win.DpiChanged-=Dpi;win.PreviewKeyUp-=KeyUp;
     guide.Children.Clear();feedback(null);
     surface.ForceCursor=false;surface.ClearValue(FrameworkElement.CursorProperty);
     if(surface.IsMouseCaptured)surface.ReleaseMouseCapture();
   }
   Rect Bounds(FrameworkElement element)=>new(element.TranslatePoint(new(),surface),element.RenderSize);
   void Place(FrameworkElement child,double x,double y,double width,double height){
     child.Width=Math.Max(0,width);child.Height=Math.Max(0,height);
     Canvas.SetLeft(child,x);Canvas.SetTop(child,y);guide.Children.Add(child);
   }
   // Resolve a gap, not a destination row. At a section boundary the two halves
   // produce the same gap but different sections. Empty sections have tab targets.
   void Update(bool duplicate){
     if(!Active)return;
     if(revision!=win.planRevision||host.Tag!=table||!surface.IsMouseCaptured){Cancel();return;}
     copy=duplicate;target=null;guide.Children.Clear();edge=0;
     var frame=Bounds(table);
     double top=frame.Top+table.ColumnHeaderHeight;
     if(!double.IsFinite(top))top=LibraryControls<DataGridColumnHeadersPresenter>(table).FirstOrDefault() is {} header?Bounds(header).Bottom:frame.Top;
     double bottom=frame.Bottom;
     var scroller=Scroller(table);
     if(scroller?.ComputedHorizontalScrollBarVisibility==Visibility.Visible)bottom-=SystemParameters.HorizontalScrollBarHeight;
     double width=frame.Width-(scroller?.ComputedVerticalScrollBarVisibility==Visibility.Visible?SystemParameters.VerticalScrollBarWidth:0);
     int section=Array.FindIndex(sections,b=>b.IsVisible&&Bounds(b).Contains(pointer));
     double line=top;
     if(section>=0)target=new(win.InsertAt(section),section);
     else if(pointer.X>=frame.Left&&pointer.X<frame.Left+width&&pointer.Y>=top&&pointer.Y<=bottom){
       double depth=Math.Min(35,(bottom-top)*.22);
       if(scroller!=null&&pointer.Y<top+depth&&scroller.VerticalOffset>.01)edge=-1;
       if(scroller!=null&&pointer.Y>bottom-depth&&scroller.VerticalOffset+.01<scroller.ScrollableHeight)edge=1;
       if(table.ItemContainerGenerator.ContainerFromIndex(table.Items.Count-1) is DataGridRow last&&pointer.Y>=Bounds(last).Bottom){
         target=new(table.Items.Count,win.Zone(win.Steps.Last()));line=Bounds(last).Bottom;
       }else{
         var local=surface.TranslatePoint(pointer,table);
         var hit=table.InputHitTest(local) as DependencyObject;
         if(hit!=null&&ItemsControl.ContainerFromElement(table,hit) is DataGridRow {Item:StepRow row} element){
           Rect r=Bounds(element);
           bool after=pointer.Y>=r.Top+r.Height*.5;
           target=new(row.Index-(after?0:1),win.Zone(row.Step));
           line=after?r.Bottom:r.Top;
         }
       }
     }
     if(edge==0)timer.Stop();else if(!timer.IsEnabled)timer.Start();
     var op=target is {} slot?win.PlaceSteps(rows,slot,copy):new StepPlacement(-1,"拖到行间或顶部的分区标签");
     var ink=B(op.Allowed?copy?Green:Blue:Dim);
     surface.Cursor=op.Allowed?Cursors.SizeAll:Cursors.No;
     string verb=copy?"复制":"移动";
     string from=rows.Length==1?win.ActionBadge(rows[0]):rows.Length+" 步";
     string tip=op.Allowed?verb+"到"+win.Areas[target.Value.Zone]+" · 第 "+(op.At+1)+" 步":op.Problem;
     feedback(from+"   →   "+tip);
     if(target==null||width<=0||bottom<=top)return;
     if(section>=0){
       var r=Bounds(sections[section]);highlight.BorderBrush=ink;
       Place(highlight,r.X,r.Y,r.Width,r.Height);
       line=top;
     }else{
       line=Math.Clamp(line,top,bottom);
       insertion.Background=dot.Background=ink;
       Place(insertion,frame.Left+3,line-1.5,width-5,3);
       Place(dot,frame.Left+2,line-4,8,8);
     }
     caption.Text=tip;caption.Foreground=ink;badge.BorderBrush=ink;
     // A previous gap can have a shorter label. Clear its explicit size before
     // measuring the next one, with a little space for fractional DPI rounding.
     badge.Width=badge.Height=double.NaN;
     badge.Measure(new Size(Math.Max(10,width-12),double.PositiveInfinity));
     var size=badge.DesiredSize;
     size.Width=Math.Min(Math.Ceiling(size.Width)+8,Math.Max(10,width-12));
     if(bottom-top>=size.Height+8){
       double y=line+size.Height+6<bottom?line+5:line-size.Height-5;
       Place(badge,frame.Left+Math.Max(3,width-size.Width-6),Math.Max(top,y),size.Width,size.Height);
     }
   }
   void ScrollOnce(){
     if(!Active||!surface.IsMouseCaptured||edge==0){timer.Stop();return;}
     if(Scroller(table) is not {} scroll){timer.Stop();return;}
     if(edge<0)scroll.LineUp();else scroll.LineDown();
     table.UpdateLayout();Ticks++;Update(copy);
   }
 }
}
