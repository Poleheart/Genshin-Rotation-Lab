namespace Rotation;

// Editor coordinates are always relative to the initial player position.
// Hold scale during a drag so a moving target stays under the pointer.
sealed class LayoutBoard:FrameworkElement {
 internal Arr Points;
 internal int FocusIndex;
 internal Action<int> Moved;
 double zoom=1,scale=1;
 Point Origin=>new(ActualWidth/2,ActualHeight/2);
 int drag=-1;Vector delta;
 Point Original;
 internal LayoutBoard(){
  ClipToBounds=true;Cursor=Cursors.Hand;Focusable=true;
  MouseWheel+=(_,e)=>{if(drag!=-1)return;zoom=Math.Clamp(zoom*Math.Pow(1.16,e.Delta/120d),.25,40);InvalidateVisual();e.Handled=true;};
  MouseLeftButtonDown+=(_,e)=>{
   if(!IsEnabled||drag>=0||Points==null)return;
   var p=e.GetPosition(this);
   int hit=Enumerable.Range(0,Points.Count).Where(i=>(p-Center(i)).Length<=Math.Max(15,Points[i]["radius"].D()*scale))
    .OrderBy(i=>(p-Center(i)).Length).ThenBy(i=>i==FocusIndex?0:1).DefaultIfEmpty(-1).First();
   if(hit<0)return;
   Focus();if(!CaptureMouse())return;
   drag=hit;Original=new(Points[drag]["x"].D(),Points[drag]["y"].D());delta=p-Center(hit);
   FocusIndex=hit;Moved?.Invoke(hit);e.Handled=true;InvalidateVisual();
  };
  MouseMove+=(_,e)=>{
   if(drag<0||!IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;
   var v=(e.GetPosition(this)-delta-Origin)/scale;
   int decimals=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?2:1;
   SetPoint(Math.Round(Math.Clamp(v.X,-200,200),decimals),Math.Round(Math.Clamp(-v.Y,-200,200),decimals));
   e.Handled=true;
  };
  MouseLeftButtonUp+=(_,e)=>{if(drag<0)return;End();e.Handled=true;};
  KeyDown+=(_,e)=>{if(e.Key!=Key.Escape||drag<0)return;SetPoint(Original.X,Original.Y);End();e.Handled=true;};
  LostMouseCapture+=(_,_)=>{drag=-1;InvalidateVisual();};
 }
 void SetPoint(double x,double y){
  Points[drag]["x"]=x;Points[drag]["y"]=y;Moved?.Invoke(drag);InvalidateVisual();
 }
 void End(){drag=-1;ReleaseMouseCapture();InvalidateVisual();}
 internal void Fit(){zoom=1;InvalidateVisual();}
 Point Center(int i)=>Origin+new Vector(Points[i]["x"].D()*scale,-Points[i]["y"].D()*scale);
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight;
  dc.DrawRectangle(B("#141D27"),null,new Rect(0,0,w,h));
  if(w<50||h<50||Points==null||Points.Count==0)return;
  if(drag<0){
   double x=Points.Max(p=>Math.Abs(p["x"].D())+p["radius"].D());
   double y=Points.Max(p=>Math.Abs(p["y"].D())+p["radius"].D());
   scale=Math.Max(.1,zoom*Math.Min((w/2-23)/Math.Max(3,x),(h/2-23)/Math.Max(3,y)));
  }
  var origin=Origin;var axis=new Pen(B("#456176"),1.2);
  double step=new[]{.1,.2,.5,1,2,5,10,20,50,100,200,500}.FirstOrDefault(v=>v*scale>=23,500);
  var fine=new Pen(B("#233340"),1);
  for(double x=origin.X%(step*scale);x<=w;x+=step*scale)dc.DrawLine(fine,new(x,0),new(x,h));
  for(double y=origin.Y%(step*scale);y<=h;y+=step*scale)dc.DrawLine(fine,new(0,y),new(w,y));
  dc.DrawLine(axis,new(origin.X,0),new(origin.X,h));dc.DrawLine(axis,new(0,origin.Y),new(w,origin.Y));
  void Caption(double x,double y,string value,string color,bool center=false){
   var text=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight, new Typeface(FontFamilyName),12,B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
   dc.DrawText(text,new Point(x-(center?text.Width/2:0),y-(center?text.Height/2:0)));
  }
  dc.DrawLine(new Pen(B(Green),1.5){DashStyle=DashStyles.Dash},origin,Center(0));
  foreach(int i in Enumerable.Range(0,Points.Count).OrderBy(i=>i==FocusIndex?1:0)){
   var c=Center(i);double radius=Points[i]["radius"].D()*scale;
   var color=i==FocusIndex?"#86E7CC":i==0?"#FFAA85":"#90B4E2";
   dc.DrawEllipse(B(i==FocusIndex?"#50369D89":"#40436991"),new Pen(B(color),i==FocusIndex?2:1),c,radius,radius);
   dc.DrawEllipse(B("#1C2F41"),new Pen(B(color),1),c,10,10);Caption(c.X,c.Y,(i+1).ToString(),color,true);
  }
  dc.DrawEllipse(B(Green),null,origin,5,5);
  Caption(w-39,origin.Y+6,"+X →",Dim);Caption(origin.X+7,5,"+Y ↑",Dim);
  Caption(12,h-26,"每格 "+step+" m",Dim);
 }
 const string FontFamilyName="Microsoft YaHei UI";
}
