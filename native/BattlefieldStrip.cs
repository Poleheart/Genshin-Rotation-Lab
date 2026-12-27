namespace Rotation;

// The strip marks every attack resolution, including attempted attacks
// without a damage event. Gray ticks are misses. All panes seek in frames.
sealed class BattlefieldStrip:FrameworkElement {
 internal Action<int> Jump;
 FieldScene scene;
 int current,hover=-1;
 DrawingGroup picture;
 int paletteRevision;
 static readonly Typeface Face=new("Microsoft YaHei UI");
 internal BattlefieldStrip(){
   Height=39;Cursor=Cursors.Hand;ClipToBounds=true;Focusable=true;
   SizeChanged+=(_,_)=>{picture=null;InvalidateVisual();};
   System.Windows.Automation.AutomationProperties.SetName(this,"战场判定时间轴");
   ToolTip="单击或拖动定位。彩色刻度表示命中或附着，灰色刻度表示未命中。按住 Shift 吸附最近一次判定。";
 }
 internal void Show(FieldScene value,int tick){
   if(scene!=value){scene=value;picture=null;hover=-1;}
   current=tick;InvalidateVisual();
 }
 internal double X(int f)=>12+Math.Max(1,ActualWidth-24)*f/Math.Max(1d,scene.End);
 internal int FrameAt(double x,bool snap){
   if(scene==null)return 0;
   var f=(int)Math.Round(Math.Clamp((x-12)/Math.Max(1,ActualWidth-24),0,1)*scene.End);
   if(!snap||scene.Ticks.Length==0||scene.At(f).Length>0)return f;
   int a=scene.Next(f,-1),b=scene.Next(f,1);
   return a==-1?b:b==-1||f-a<=b-f?a:b;
 }
 void DrawText(DrawingContext dc,string label,double x,double y,string ink){
   var line=new FormattedText(label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,10.5,B(ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
   dc.DrawText(line,new(Math.Clamp(x-line.Width*.5,2,Math.Max(2,ActualWidth-line.Width-2)),y));
 }
 DrawingGroup Paint(){
   var layer=new DrawingGroup();
   using var dc=layer.Open();
   dc.DrawRectangle(B("#1B2027"),null,new Rect(RenderSize));
   dc.DrawRectangle(B("#303946"),null,new Rect(12,18,Math.Max(1,ActualWidth-24),13));
   var spacing=new[]{6,12,30,60,120,300,600,900,1800,3600,7200,18000,36000}.FirstOrDefault(n=>X(n)-12>=63,36000);
   for(int f=0;f<=scene.End;f+=spacing){
     double x=X(f);
     dc.DrawLine(new Pen(B("#505C6B"),1),new(x,15),new(x,33));
     DrawText(dc,Timeline.Tick(f),x,1,Dim);
   }
   foreach(int f in scene.Ticks){
     var batch=scene.At(f);
     var hit=batch.FirstOrDefault(a=>a.Lands>0);
     double x=X(f);
     dc.DrawLine(new Pen(B(hit?.Color??"#818997"),1.6),new(x,hit==null?25:18),new(x,31));
   }
   return layer;
 }
 protected override void OnRender(DrawingContext dc){
   base.OnRender(dc);
   if(scene==null||ActualWidth<27)return;
   if(paletteRevision!=PreferenceTheme.Revision){picture=null;paletteRevision=PreferenceTheme.Revision;}
   picture??=Paint();dc.DrawDrawing(picture);
   var x=X(current);
   dc.DrawRectangle(B("#2255CEB2"),null,new Rect(12,18,Math.Max(0,x-12),13));
   var cursor=Preferences.Current.Changed("timeline.cursor")?"@timeline.cursor":Green;
   dc.DrawLine(new Pen(B(cursor),2),new(x,1),new(x,36));
   dc.DrawRoundedRectangle(B(cursor),null,new Rect(x-4,28,8,8),2,2);
   if(hover<0)return;
   double h=X(hover);dc.DrawLine(new Pen(B(White),1),new(h,15),new(h,34));
   dc.DrawRoundedRectangle(B("#141921"),null,new Rect(Math.Clamp(h-28,0,Math.Max(0,ActualWidth-56)),0,56,17),3,3);
   DrawText(dc,"F"+hover,h,1,White);
 }
 void Move(MouseEventArgs e){
   hover=FrameAt(e.GetPosition(this).X,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
   if(IsMouseCaptured&&hover!=current)Jump?.Invoke(hover);
   InvalidateVisual();e.Handled=true;
 }
 protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
   base.OnMouseLeftButtonDown(e);Focus();CaptureMouse();Move(e);
 }
 protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
   base.OnMouseLeftButtonUp(e);if(IsMouseCaptured){Move(e);ReleaseMouseCapture();}
 }
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);Move(e);}
 protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);hover=-1;InvalidateVisual();}
}
