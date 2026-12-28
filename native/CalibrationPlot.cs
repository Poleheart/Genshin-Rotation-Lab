namespace Rotation;

// All lanes share one scale. Open dots exclude the point, arrows are one-sided
// constraints. Do not merge the independent recording into the fitting lane.
sealed class CalibrationPlot:FrameworkElement {
 CalibrationResult result;
 ClipCheck item;
 public CalibrationPlot(){Height=132;ClipToBounds=true;Focusable=false;ToolTip="实心端点计入区间，空心端点不计。箭头表示这一侧尚未测出界限。竖线是当前对照参数。";}
 internal void Set(CalibrationResult value,ClipCheck selected){
  result=value;item=selected;
  Visibility=value?.Rows.Length>0?Visibility.Visible:Visibility.Collapsed;
  InvalidateVisual();
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);
  if(result==null||ActualWidth<260)return;
  var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
  var lines=new[]{("选中片段",item?.Bounds??new(null,null),Blue),("测量交集",result.Fit,Green),("独立复核",result.Verify,"#C5AAF3")};
  var ticks=lines.SelectMany(v=>new[]{v.Item2.Low,v.Item2.High}).Append(result.Reference).Where(x=>x!=null).Select(v=>v.Value).ToArray();
  if(ticks.Length==0)return;
  var low=ticks.Min();var high=ticks.Max();var pad=high==low?Math.Max(1,Math.Abs(high)*.04):(high-low)*.1;
  low-=pad;high+=pad;
  double left=110,right=ActualWidth-168;
  double X(double n)=>left+(n-low)*(right-left)/(high-low);
  void Text(string s,double x,double y,string ink,bool center=false,double limit=135){
   var f=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),PreferenceTheme.TypeSize(12),B(ink),dpi)
    {MaxTextWidth=limit,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
   dc.DrawText(f,new Point(center?x-f.Width/2:x,y-f.Height/2));
  }
  dc.DrawRectangle(B("#1C232B"),null,new Rect(RenderSize));
  int n=Math.Clamp((int)((right-left)/115),2,8);
  for(int j=0;j<=n;j++){
   double at=low+(high-low)*j/n;
   double x=X(at);
   dc.DrawLine(new Pen(B("#37414B"),1),new(x,25),new(x,124));
   Text(Measurement.N(at),x,13,Dim,true,Math.Max(52,(right-left)/n-3));
  }
  Text(result.Unit,12,13,Dim);
  for(int i=0;i<lines.Length;i++){
   var (label,m,color)=lines[i];
   double y=45+i*32;
   Text(label,12,y,color);Text(m.Display,right+14,y,White,false,150);
   if(m.Empty||m.Low==null&&m.High==null)continue;
   var a=m.Low is double l?X(l):left;var b=m.High is double h?X(h):right;
   dc.DrawLine(new Pen(B(color),4),new(a,y),new(b,y));
   void End(double x,bool missing,bool open,double delta){
    var p=new Pen(B(color),2);
    if(missing){
     dc.DrawLine(p,new(x+delta,y-6),new(x,y));dc.DrawLine(p,new(x+delta,y+6),new(x,y));
    }else dc.DrawEllipse(B(open?"#1C232B":color),p,new(x,y),4,4);
   }
   End(a,m.Low==null,m.OpenLow,7);End(b,m.High==null,m.OpenHigh,-7);
  }
  if(result.Reference is double v){
   var pen=new Pen(B(Gold),1.8){DashStyle=DashStyles.Dash};
   dc.DrawLine(pen,new(X(v),24),new(X(v),124));Text("对照 "+Measurement.N(v),right+55,13,Gold,false,109);
  }
 }
}
