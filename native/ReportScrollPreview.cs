using System.Windows.Documents;

namespace Rotation;

partial class MainWin {
 // While a vertical thumb or the timeline is captured, paint just the rows
 // in view. Commit the real grid once on release. Selection, keyboard
 // and copying remain native, and both paths use the current sort and filter.
 sealed class ReportScrollPreview:Adorner {
   readonly record struct Column(BattleColumn Source,string Field,double X,double Width);
   readonly DataGrid table;
   readonly ScrollViewer viewport;
   readonly ScrollBar bar;
   readonly ScrollBar indicator;
   readonly AdornerLayer layer;
   readonly List<Column> columns=[];
   readonly Dictionary<(string Field,string Value),FormattedText> labels=[];
   readonly Typeface face;
   readonly double dpi,pitch;
   readonly bool wasDeferred;
   double offset;
   int selected;
   bool finished;

   internal static void Install(DataGrid grid){
     ScrollViewer.SetCanContentScroll(grid,true);
     VirtualizingPanel.SetVirtualizationMode(grid,VirtualizationMode.Recycling);
     VirtualizingPanel.SetScrollUnit(grid,ScrollUnit.Pixel);
     VirtualizingPanel.SetCacheLength(grid,new VirtualizationCacheLength(0));
     ReportScrollPreview current=null;
     // Pixel mode otherwise treats one system line as 16 DIPs regardless
     // of the row height. Respect wheel settings and fractional detents.
     double wheelRows=0;
     DispatcherOperation wheel=null;
     grid.PreviewMouseWheel+=(_,e)=>{
       int lines=SystemParameters.WheelScrollLines;
       if(lines<=0||e.Delta==0||Keyboard.Modifiers!=ModifierKeys.None||current!=null||
         Scroller(grid) is not {ScrollableHeight:>0} view)return;
       e.Handled=true;
       wheelRows-=e.Delta/120d*lines;
       wheel??=grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
         var distance=wheelRows;wheelRows=0;wheel=null;
         if(view.IsVisible&&current==null&&distance!=0)
           view.ScrollToVerticalOffset(view.VerticalOffset+distance*ScrollScale(grid,view));
       }));
     };
     void Finish(){
       wheel?.Abort();wheel=null;wheelRows=0;
       current?.Finish();current=null;
     }
     grid.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((_,e)=>{
       if(WorkspaceParent<ScrollBar>(e.OriginalSource as DependencyObject) is not {Orientation:Orientation.Vertical} scroll||
          WorkspaceParent<ScrollViewer>(scroll) is not {} view||view.ScrollableHeight<=0)return;
       Finish();
       current=Create(grid,view,scroll);
     }),true);
     grid.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,_)=>Finish()),true);
     grid.IsVisibleChanged+=(_,_)=>{if(!grid.IsVisible)Finish();};
     grid.Unloaded+=(_,_)=>Finish();
   }

   internal static ReportScrollPreview Create(DataGrid grid,ScrollViewer view,ScrollBar scroll=null){
     if(grid.Items.Count==0||grid.Items[0] is not (Hit or Item)||
        LibraryControls<DataGridRowsPresenter>(view).FirstOrDefault() is not {} rows||
        AdornerLayer.GetAdornerLayer(rows) is not {} layer||rows.ActualHeight<=0)return null;
     var preview=new ReportScrollPreview(grid,view,scroll,rows,layer);
     if(preview.columns.Count==0)return null;
     preview.Start();
     return preview;
   }
   ReportScrollPreview(DataGrid grid,ScrollViewer view,ScrollBar scroll,DataGridRowsPresenter rows,AdornerLayer layer):base(rows){
     IsHitTestVisible=false;Focusable=false;
     table=grid;viewport=view;bar=scroll;this.layer=layer;
     if(bar==null)indicator=LibraryControls<ScrollBar>(view).FirstOrDefault(b=>b.Orientation==Orientation.Vertical&&b.IsVisible);
     wasDeferred=view.IsDeferredScrollingEnabled;
     dpi=VisualTreeHelper.GetDpi(grid).PixelsPerDip;
     face=new(grid.FontFamily,grid.FontStyle,grid.FontWeight,grid.FontStretch);
     pitch=view.ExtentHeight/grid.Items.Count;
     if(!double.IsFinite(pitch)||pitch<1)return;
     var first=LibraryControls<DataGridRow>(rows).FirstOrDefault(r=>r.Item is Hit or Item&&r.IsVisible);
     if(first==null)return;
     // Use actual cell positions, including column resizing, ordering,
     // scaling and horizontal scroll. Paint frozen columns last.
     foreach(var col in grid.Columns.OfType<BattleColumn>().Where(c=>c.Visibility==Visibility.Visible).OrderBy(c=>c.IsFrozen)){
       if(col.Binding is not Binding binding||col.GetCellContent(first) is not TextBlock cell||cell.ActualWidth<=0)continue;
       columns.Add(new(col,binding.Path.Path,cell.TranslatePoint(new(),rows).X,cell.ActualWidth));
     }
   }
   void Start(){
     selected=table.SelectedIndex;
     offset=bar?.Value??viewport.VerticalOffset;
     layer.Add(this);
     if(bar==null)return;
     bar.ValueChanged+=Moved;
     viewport.SetCurrentValue(ScrollViewer.IsDeferredScrollingEnabledProperty,true);
   }
   void Moved(object sender,RoutedPropertyChangedEventArgs<double> e){
     offset=e.NewValue;
     InvalidateVisual();
   }
   internal double Offset=>offset;
   internal void Show(int index,double top){
     if(selected==index&&Math.Abs(top-offset)<.01)return;
     selected=index;offset=top;
     // Move the indicator without asking the ScrollViewer to realize cells.
     indicator?.SetCurrentValue(RangeBase.ValueProperty,top);
     InvalidateVisual();
   }
   internal void Finish(){
     if(finished)return;
     finished=true;
     indicator?.SetCurrentValue(RangeBase.ValueProperty,viewport.VerticalOffset);
     if(bar!=null){
       bar.ValueChanged-=Moved;
       viewport.SetCurrentValue(ScrollViewer.IsDeferredScrollingEnabledProperty,wasDeferred);
     }
     layer.Remove(this);
   }
   static string Value(object entry,string field)=>entry switch{
     Hit h=>Value(h,field),
     Item i=>field switch{
       "Frame"=>i.Frame.ToString(),"Who"=>i.Who,"Kind"=>i.Kind,"Desc"=>i.Desc,"Info"=>i.Info,_=>""
     },
     _=>""
   };
   static string Value(Hit h,string field)=>field switch{
     "Frame"=>h.Frame.ToString(),"Who"=>h.Who,"Skill"=>h.Skill,"Reaction"=>h.Reaction,
     "Critical"=>h.Critical,"Amount"=>PreferenceNumber.HitAmount(h),"Target"=>h.Target.ToString(),"Element"=>h.Element,_=>""
   };
   FormattedText Label(Column col,string value){
     var key=(col.Field,value);
     if(labels.TryGetValue(key,out var label))return label;
     if(labels.Count>=512)labels.Clear();
     string color=col.Field switch{
       "Who"=>BattleColors.MemberColor(value),"Reaction" or "Kind"=>BattleColors.Reaction(value)??(value=="—"?Dim:White),
       "Element"=>BattleColors.ElementCellColor(value),_=>null
     };
     bool dot=col.Field=="Who"&&color!=null;
     FormattedText Format(string s){
       var text=new FormattedText(dot?"●  "+s:s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,
         table.FontSize,color==null?table.Foreground:B(color),dpi);
       if(dot){text.SetFontSize(9,0,3);text.SetForegroundBrush(B(PreferenceTheme.BaseColor(color)),0,3);}
       return text;
     }
     label=Format(value);
     if(col.Field is "Who" or "Element" or "Reaction"&&label.Width>col.Width+.3)label=Format(col.Source.Short(value));
     if(col.Field is "Skill" or "Desc")BattleColors.Highlight(label,value);
     label.MaxLineCount=1;label.MaxTextWidth=col.Width;label.Trimming=TextTrimming.CharacterEllipsis;
     labels[key]=label;return label;
   }
   protected override void OnRender(DrawingContext dc){
     if(finished)return;
     double width=RenderSize.Width,limit=RenderSize.Height;
     dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
     dc.DrawRectangle(table.Background,null,new Rect(RenderSize));
     int first=Math.Max(0,(int)Math.Floor(offset/pitch));
     double top=first*pitch-offset;
     for(int i=first;i<table.Items.Count&&top<limit;i++,top+=pitch){
       var entry=table.Items[i];
       var fill=selected==i?B("#344960"):i%2==0?table.RowBackground:table.AlternatingRowBackground;
       double y=Math.Round(top*dpi)/dpi;
       dc.DrawRectangle(fill,null,new Rect(0,y,width,pitch));
       if(table.GridLinesVisibility is DataGridGridLinesVisibility.Horizontal or DataGridGridLinesVisibility.All)
         dc.DrawRectangle(table.HorizontalGridLinesBrush,null,new Rect(0,y+pitch-1,width,1));
       foreach(var col in columns){
         if(col.X>=width||col.X+col.Width<=0)continue;
         if(col.Source.IsFrozen)dc.DrawRectangle(fill,null,new Rect(col.X-6,y,col.Width+12,pitch-1));
         string value=Value(entry,col.Field);
         if(string.IsNullOrEmpty(value))continue;
         var text=Label(col,value);
         dc.DrawText(text,new Point(col.X,y+Math.Round((pitch-1-text.Height)*.5*dpi)/dpi));
       }
     }
     dc.Pop();
   }
 }
}
