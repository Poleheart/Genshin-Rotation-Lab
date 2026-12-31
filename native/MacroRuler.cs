namespace Rotation;

// Macro time, in milliseconds. This view never sends keyboard or mouse input.
sealed class MacroRuler : FrameworkElement {
 static readonly Typeface Face=new("Microsoft YaHei UI");
 readonly List<(int Index,Rect Body,string Label)> marks=new();
 internal Action<int> Choose;
 J preview;
 int index=-1;
 internal MacroRuler(){
  Height=94;ClipToBounds=true;Cursor=Cursors.Hand;
  MouseLeftButtonDown+=(_,e)=>{int pick=At(e.GetPosition(this));if(pick>=0)Choose?.Invoke(pick);};
  MouseMove+=(_,e)=>{
   int hover=At(e.GetPosition(this));
   ToolTip=hover<0?null:marks.First(x=>x.Index==hover).Label;
  };
  MouseLeave+=(_,_)=>ToolTip=null;
 }
 internal void Update(J data,int selected){
  preview=data;index=selected;InvalidateVisual();
 }
 int At(Point mouse){
  int best=-1;double gap=16;
  foreach(var m in marks){
   if(Math.Abs(mouse.Y-m.Body.Top-m.Body.Height*.5)>14)continue;
   double d=Math.Max(0,Math.Max(m.Body.Left-mouse.X,mouse.X-m.Body.Right));
   if(d<gap){best=m.Index;gap=d;}
  }
  return best;
 }
 protected override void OnRender(DrawingContext dc){
  marks.Clear();
  if(preview?["strokes"] is not Arr a||a.Count==0||ActualWidth<240)return;
  double w=ActualWidth,h=ActualHeight,left=58,right=w-12;
  var rule=new Pen(B(Line),1);
  void Text(string value,double x,double y,string ink=Dim,bool center=false){
   var label=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,
     PreferenceTheme.TypeSize(11),B(ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
   dc.DrawText(label,new Point(Math.Clamp(center?x-label.Width/2:x,0,Math.Max(0,w-label.Width-3)),y));
  }
  dc.DrawRectangle(B(Back),null,new Rect(0,0,w,h));
  int total=preview["total"].I(),span=Math.Clamp(total,500,6200);
  var selected=a.At(index);int at=selected?["down"].I()??0;
  int begin=Math.Clamp(at-span/3,0,Math.Max(total-span,0));
  double scale=(right-left)/span;
  double X(int t)=>left+(t-begin)*scale;
  int step=new[]{100,200,250,500,1000,2000,5000}.FirstOrDefault(m=>m*scale>=72,5000);
  Text("键盘",9,30,Green);Text("鼠标",9,56,Blue);
  dc.DrawLine(rule,new Point(0,49),new Point(w,49));
  for(int tick=(begin+step-1)/step*step;tick<=begin+span;tick+=step){
   double x=X(tick);
   Text((tick/1000.0).ToString("0.##")+"s",x,4,Dim,true);
   dc.DrawLine(rule,new Point(x,24),new Point(x,77));
  }
  dc.PushClip(new RectangleGeometry(new Rect(left-2,22,right-left+6,58)));
  double[] written={left-4,left-4};
  for(int i=0;i<a.Count;i++){
   var s=a[i];int down=s["down"].I(),up=s["up"].I();
   if(up<begin)continue;
   if(down>begin+span)break;
   bool mouse=s["button"].Str().StartsWith("Mouse");
   int lane=mouse?1:0;
   string k=s["key"].Str().Replace("鼠标","");
   var body=new Rect(X(down),28+26*lane,Math.Max(2,X(up)-X(down)),16);
   marks.Add((i,body,$"第 {s["index"].I()+1} 步  ·  {k}  {down} – {up} ms"));
   var ink=i==index?Gold:mouse?Blue:Green;
   dc.DrawRoundedRectangle(B(ink),null,body,2,2);
   double size=k.Length==1?18:36;
   bool inside=body.Width>size+3;
   double x=Math.Max(left,inside?body.Left+3:body.Right+3);
   if(!inside&&x+size>right)x=body.Left-size;
   if(x>written[lane]&&x+size<=right&&(inside||i==a.Count-1||X(a[i+1]["down"].I())>x+size||i==index)){
    Text(k,x,body.Top,inside?Back:ink);written[lane]=x+size;
   }
  }
  dc.Pop();
  // The strip below is a locator for long rotations, with no rounding of
  // the press times in the actual file.
  double max=Math.Max(span,total);
  dc.DrawRectangle(B(Line),null,new Rect(left,84,right-left,3));
  dc.DrawRectangle(B(Blue),null,new Rect(left+begin/max*(right-left),84,span/max*(right-left),3));
 }
}
