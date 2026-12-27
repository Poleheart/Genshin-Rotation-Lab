namespace Rotation;

partial class MainWin {
 sealed partial class FitPane {
   int dimension;
   bool history;
   UIElement TrialChart(J report){
     var axes=report["variables"].AsArray();
     dimension=Math.Clamp(dimension,0,axes.Count-1);
     var detail=Para("",Green);
     var plot=new TrialPlot(report,detail){Height=122};
     Button scatter=null,steps=null;
     ComboBox select=null;
     void Redraw(){
       select.IsEnabled=!history;
       scatter.Background=B(history?Line:"#396AA3");
       steps.Background=B(history?"#396AA3":Line);
       plot.Set(dimension,history);
     }
     select=Pick(axes.Select(v=>v["place"]+" · "+v["name"]),dimension,i=>{dimension=i;Redraw();},175);
     scatter=Btn("误差分布",()=>{history=false;Redraw();},true,"每个点对应一组真实试算。横坐标为指定参数，纵坐标为拟合误差，越低越好。");
     steps=Btn("收敛过程",()=>{history=true;Redraw();},false,"按实际试算序号显示截至当次的最小拟合误差。");
     Redraw();
     var view=Block(Col(Wrap(scatter,steps,select),plot,detail),Back,4);
     view.Margin=new Thickness(wide?8:0,3,0,3);
     return view;
   }
   // The plot uses only training points. Connecting samples in parameter
   // space would suggest unmeasured values, so only the running minimum is a line.
   sealed class TrialPlot:FrameworkElement {
     readonly J report;
     readonly TextBlock status;
     readonly List<(Point p,int index)> dots=[];
     readonly double[][] rows;
     bool history;int dimension,cursor=-1;
     static readonly Typeface face=new("Microsoft YaHei UI");
     public TrialPlot(J r,TextBlock detail){
       report=r;status=detail;
       rows=r["trials"].AsArray().Select(a=>a.AsArray().Select(v=>v.D()).ToArray()).ToArray();
       MouseMove+=(_,e)=>Inspect(e.GetPosition(this));
       MouseLeave+=(_,_)=>Inspect(null);
     }
     public void Set(int channel,bool progress){
       dimension=channel;history=progress;cursor=-1;
       Describe();InvalidateVisual();
     }
     void Inspect(Point? at){
       if(dots.Count==0)return;
       int near=-1;double distance=double.PositiveInfinity;
       if(at is {} point)foreach(var dot in dots){
         double d=history?Math.Abs(dot.p.X-point.X):(dot.p-point).LengthSquared;
         if(d<distance){near=dot.index;distance=d;}
       }
       if(near==cursor)return;
       cursor=near;Describe();InvalidateVisual();
     }
     void Describe(){
       int i=cursor<0?Array.FindIndex(rows,x=>x[0]==report["bestTrial"].I()):cursor;
       if(i<0)return;
       var r=rows[i];var axis=report["variables"][dimension];
       string unit=axis["unit"].Str()=="percent"?"%":"";
       double error=history?rows.Take(i+1).Min(x=>x[1]):r[1];
       status.Text=(cursor<0?"最优   ":"")+"第 "+r[0]+" 组    "+
         (history?"截至该组最小误差 ":axis["name"]+" "+Display(r[dimension+2])+unit+"    误差 ")+Display(error);
     }
     protected override void OnRender(DrawingContext dc){
       base.OnRender(dc);dots.Clear();
       dc.DrawRectangle(B(Back),null,new Rect(RenderSize));
       if(ActualWidth<160||rows.Length==0)return;
       double left=66,top=12,bottom=ActualHeight-23,right=ActualWidth-24;
       var p=report["variables"][dimension];
       double lower=history?1:p["lower"].D(),upper=history?report["count"].I():p["last"].D();
       double peak=history?rows[0][1]:rows.Max(row=>row[1]);
       if(peak<=0)peak=1;
       double X(double x)=>upper==lower?(left+right)/2:left+(right-left)*((x-lower)/(upper-lower));
       double Y(double x)=>bottom-(bottom-top)*(x/peak);
       string Tick(double v)=>v>=1e6||v!=0&&Math.Abs(v)<.001?v.ToString("0.##E+0",CultureInfo.InvariantCulture):v.ToString("0.###",CultureInfo.InvariantCulture);
       void Text(double x,double y,string s,string ink=Dim,bool end=false){
         var label=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,11,B(ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
         dc.DrawText(label,new(Math.Max(0,Math.Min(ActualWidth-label.Width-1,x-(end?label.Width:0))),y));
       }
       var grid=new Pen(B("#353B44"),1);var line=new Pen(B(Blue),1.6);
       for(int i=0;i<=2;i++){
         var v=peak*(i*.5);double y=Y(v);
         dc.DrawLine(grid,new(left,y),new(right,y));
         Text(left-6,y-7,Tick(v),Dim,true);
       }
       Text(left,bottom+3,Tick(lower));
       if(upper>lower)Text(right,bottom+3,Tick(upper),Dim,true);
       if(right-left>=214)Text((left+right)/2-32,bottom+3,history?"试算序号":"参数值（"+Unit(p)+"）");
       double best=double.PositiveInfinity;
       Point previous=new(),selected=new();
       for(int i=0;i<rows.Length;i++){
         var row=rows[i];best=Math.Min(best,row[1]);
         var dot=new Point(X(history?row[0]:row[dimension+2]),Y(history?best:row[1]));
         if(history&&i>0){
           var step=new Point(dot.X,previous.Y);
           dc.DrawLine(line,previous,step);dc.DrawLine(line,step,dot);
         }
         if(!history||rows.Length<60)dc.DrawEllipse(B(Blue),null,dot,rows.Length>400?1.4:2.6,rows.Length>400?1.4:2.6);
         if(row[0]==report["bestTrial"].I())selected=dot;
         previous=dot;dots.Add((dot,i));
       }
       dc.DrawEllipse(B(Green),new Pen(B(Back),1.5),selected,5,5);
       if(cursor>=0&&cursor<dots.Count){
         var dot=dots[cursor].p;
         dc.DrawLine(new Pen(B(Gold),1),new(dot.X,bottom),dot);
         dc.DrawEllipse(B(Gold),new Pen(B(Back),1.5),dot,5,5);
       }
     }
   }
 }
}
