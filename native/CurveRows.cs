namespace Rotation;

// Choices are cheap data rows. Build checkboxes only for the visible range.
// Scrolling reuses the containers, seeking only changes text in visible cells.
sealed class CurveRow(Func<CurveRow,UIElement> draw){
  internal Action Refresh;
  internal UIElement Build()=>draw(this);
}
sealed class CurveRows:ListBox {
  readonly Dictionary<ListBoxItem,CurveRow> visible=[];
  internal CurveRows(){
    BorderThickness=new(0);Background=B(PanelBg);Foreground=B(White);Padding=new(0);
    Focusable=false;HorizontalContentAlignment=HorizontalAlignment.Stretch;
    ScrollViewer.SetCanContentScroll(this,true);
    ScrollViewer.SetHorizontalScrollBarVisibility(this,ScrollBarVisibility.Disabled);
    ScrollViewer.SetVerticalScrollBarVisibility(this,ScrollBarVisibility.Visible);
    VirtualizingPanel.SetIsVirtualizing(this,true);
    VirtualizingPanel.SetVirtualizationMode(this,VirtualizationMode.Recycling);
    VirtualizingPanel.SetScrollUnit(this,ScrollUnit.Pixel);
    VirtualizingPanel.SetCacheLength(this,new VirtualizationCacheLength(.3));
    ItemContainerStyle=Application.Current.TryFindResource("CurveRow") as Style;
  }
  internal int Realized=>visible.Count;
  internal void Paint(){foreach(var r in visible.Values.ToArray())r.Refresh?.Invoke();}
  internal void Load(IEnumerable<CurveRow> entries,bool top=true){
    var list=entries.ToList();ItemsSource=list;
    if(top&&list.Count>0)ScrollIntoView(list[0]);
  }
  protected override void PrepareContainerForItemOverride(DependencyObject element,object item){
    base.PrepareContainerForItemOverride(element,item);
    var l=(ListBoxItem)element;var row=(CurveRow)item;
    visible[l]=row;l.Content=row.Build();row.Refresh?.Invoke();
  }
  protected override void ClearContainerForItemOverride(DependencyObject element,object item){
    if(visible.Remove((ListBoxItem)element,out var old))old.Refresh=null;
    base.ClearContainerForItemOverride(element,item);
  }
}

partial class MainWin {
 sealed partial class CurvePane {
   readonly Border legendHead=new(){Margin=new Thickness(0,0,12,0)};
   readonly CurveRows legendRows=new();
   int level=-1;
   bool comparing;
   UIElement BuildLegend(){
     legendRows.SizeChanged+=(_,_)=>SyncLegend();
     return Docked(legendRows,Block(legendHead,"#2A3037"));
   }
   void SyncLegend(){
     comparing=plot.Reference>=0;
     if(anchor!=null){
       Paint(anchor,comparing);
       anchor.Content=comparing?"对照 F"+plot.Reference+"  ×":"+ 对照";
       anchor.ToolTip=comparing?"取消对照，差值等于当前值减去对照帧的值":"把当前帧设为对照点，也可以按住 Shift 单击曲线";
     }
     double avail=legendRows.ActualWidth;
     int next=avail>=770?4:avail>=648?3:avail>=532?2:avail>=390?1:0;
     if(level!=next||legendHead.Tag as bool?!=comparing){
       level=next;legendHead.Tag=comparing;FillLegend();
     }else UpdateNumbers();
   }
   void UpdateNumbers()=>legendRows.Paint();
   static TextBlock RightText(string value,string hue=White,double size=12,bool title=false){
     var label=T(value,hue,size,title);label.TextAlignment=TextAlignment.Right;label.Margin=M(5,2);
     return label;
   }
   void FillLegend(){
     int size=Math.Max(0,level);
     bool delta=comparing&&size>=1;
     bool low=size>=(delta?3:2),mean=size>=(delta?4:3),peak=size>=(delta?2:1);
     Grid Cells(){
       var widths=new List<double>{29,-1,94};
       if(delta)widths.Add(95);
       if(low)widths.Add(89);
       if(mean)widths.Add(91);
       if(peak)widths.Add(103);
       widths.Add(25);return Columns(widths.ToArray());
     }
     var head=Cells();head.Height=27;
     var title=T($"曲线   {lines.Count(l=>l.Visible)} / {lines.Count}",Dim,11,true);
     title.ToolTip="点击左侧色标暂时隐藏曲线，点击最右侧 × 取消选择。最小值、均值和最大值按显示区间计算。";
     Place(head,title,0);SetColumnSpan(title,2);
     int col=2;
     void Label(string s,string color=Dim){Place(head,RightText(s,color,11,true),col++);}
     Label("当前值",Green);if(delta)Label("差值",Gold);
     if(low)Label("最小值");if(mean)Label("均值");if(peak)Label("最大值   ↗");
     legendHead.Child=head;
     legendRows.Load(lines.Select(l=>new CurveRow(row=>{
       var g=Cells();g.Height=28;
       var tone=l.Item!=null?l.Visible?l.Ink:Dim:Gold;
       var show=Chip(l.Visible?"━":"○",()=>Hide(l),false,l.Visible?"隐藏曲线":"显示曲线");
       show.Background=Brushes.Transparent;show.Foreground=B(tone);show.Padding=M(1,0);show.FontSize=16;
       show.IsEnabled=l.Item!=null;Place(g,show,0);
       var name=T(l.Name,(!l.Visible?Dim:White),12);
       name.Margin=M(2,1);name.ToolTip=l.Item?.Description??(l.Name+"\n本次模拟没有这项数据，选择已保留。");
       if(l.Item?.Reference==true)name.Text="┄  "+name.Text;
       Place(g,name,1);
       int i=2;
       var value=RightText("",tone,12,true);Place(g,value,i++);
       var diff=RightText("",Gold);if(delta)Place(g,diff,i++);
       var min=RightText("",Dim);if(low)Place(g,min,i++);
       var avg=RightText("",Dim);if(mean)Place(g,avg,i++);
       var max=RightText("",Blue);if(peak){
         Place(g,max,i++);max.Cursor=Cursors.Hand;
         max.MouseLeftButtonDown+=(_,e)=>{if(l.Peak>=0)w.Seek(l.Peak);e.Handled=true;};
       }
       var close=Chip("×",()=>Remove(l.Id),false,"取消选择");
       close.Background=Brushes.Transparent;close.Padding=M(2,0);close.FontSize=14;Place(g,close,i);
       string N(double n)=>CurveLine.Number(n);
       if(l.Item==null)value.Text="本次未记录";
       else{
         value.ToolTip=" ";
         value.ToolTipOpening+=(_,_)=>{
           int f=plot.Current;double n=l.Values[f];
           value.ToolTip=l.Item.Description+$"\nF{f}   "+(double.IsFinite(n)?n.ToString("G14"):"—")+
             $"\n最小 {N(l.Min)}    均值 {N(l.Mean)}    最大 {N(l.Max)}"+(l.Peak>=0?$"    F{l.Peak}":"")+
             (plot.Reference>=0?$"\n对照 F{plot.Reference}   {N(l.Values[plot.Reference])}    差值 {N(n-l.Values[plot.Reference])}":"");
         };
         row.Refresh=()=>{
           double n=l.Values[plot.Current];
           value.Text=N(n);
           if(delta&&plot.Reference>=0){
             var d=n-l.Values[plot.Reference];diff.Text=(d>0?"+":"")+N(d);
           }
           if(low)min.Text=N(l.Min);if(mean)avg.Text=N(l.Mean);
           if(peak){max.Text=N(l.Max);max.ToolTip=l.Peak>=0?$"跳到显示区间内的峰值   F{l.Peak}":null;}
         };
       }
       return g;
     })),false);
   }
 }
}
