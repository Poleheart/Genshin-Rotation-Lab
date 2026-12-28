namespace Rotation;

readonly record struct GapBand(int Start,int End,string Label,bool Extra){
 internal int Length=>End-Start;
 internal string Summary=>$"{Label}    F{Start} – F{End-1}    {Length} 帧";
}

sealed record GapDiagram(long Seed,int Begin,int End,int OldStart,int NewStart,GapBand[] Old,GapBand[] New){
 // The two lanes share absolute frame coordinates. End is exclusive. A coloured
 // action occupies time until the next input can start or a real wait begins.
 internal static GapDiagram From(GapSample a,GapSample b,GapPatch amendment,int manual){
  var spot=amendment.Spot;var left=a.Find(spot);var right=b.Find(amendment.Map(spot).Value);
  if(left==null||right==null||left.Start<0||right.Start<0)return null;
  GapBand[] Bands(GapSample data,GapRequest anchor,int wait,bool changed){
   var rows=new List<GapBand>(anchor.Holds??[]);
   if(wait>0&&data.Find(new(spot.Index-1,spot.Cycle)) is {Start:>=0} w)
    rows.Add(new(w.Start,w.Start+wait,"手动等待",false));
   if(changed){
    var added=data.Actions.Where(t=>amendment.Inserted(t.Spot)&&t.Spot.Cycle==spot.Cycle&&t.Start>=0)
       .OrderBy(t=>t.Start).ToArray();
    for(int i=0;i<added.Length;i++){
     var action=added[i];
     int stop=i+1<added.Length?added[i+1].Start:anchor.Start;
     var next=i+1<added.Length?added[i+1]:anchor;
     foreach(var band in next.Holds??[])if(band.Start>=action.Start)stop=Math.Min(stop,band.Start);
     if(action.Holds!=null)rows.AddRange(action.Holds);
     rows.Add(new(action.Start,stop,action.Key=="attack"?"普攻":"重击",true));
    }
   }
   return rows.Where(r=>r.Length>0).OrderBy(r=>r.Start).ToArray();
  }
  var old=Bands(a,left,manual,false);var fresh=Bands(b,right,manual-amendment.Shorten,true);
  int start=old.Concat(fresh).Select(r=>r.Start).Append(left.Request).Append(right.Request).Min();
  int end=Math.Max(left.Start,right.Start);
  return end<=start?null:new(a.Seed,start,end,left.Start,right.Start,old,fresh);
 }
 internal string Describe(bool current,int frame){
  var list=current?New:Old;
  if(frame>=(current?NewStart:OldStart))return "已起手";
  foreach(var r in list)if(frame>=r.Start&&frame<r.End)return r.Summary;
  return "输入或接招间隔";
 }
}

// Hover and arrow keys inspect the sample without moving the main result cursor.
sealed class GapTimeline:FrameworkElement {
 readonly GapDiagram graph;
 int hover=-1;
 static readonly Typeface Face=new("Microsoft YaHei UI");
 const double Left=43,Right=61;
 internal GapTimeline(GapDiagram value){
  graph=value;Height=68;Margin=M(5,2);Focusable=true;Cursor=Cursors.Cross;ClipToBounds=true;
  System.Windows.Automation.AutomationProperties.SetName(this,Description());
  MouseMove+=(_,e)=>{hover=At(e.GetPosition(this).X);InvalidateVisual();};
  MouseLeftButtonDown+=(_,e)=>{Focus();hover=At(e.GetPosition(this).X);InvalidateVisual();e.Handled=true;};
  MouseLeave+=(_,_)=>{if(!IsKeyboardFocused){hover=-1;InvalidateVisual();}};
  LostKeyboardFocus+=(_,_)=>{hover=-1;InvalidateVisual();};
  PreviewKeyDown+=(_,e)=>{
   if(e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))return;
   hover=e.Key switch{Key.Home=>graph.Begin,Key.End=>graph.End,_=>Math.Clamp(
    (hover<0?graph.Begin:hover)+(e.Key==Key.Right?1:-1),graph.Begin,graph.End)};
   e.Handled=true;InvalidateVisual();
  };
 }
 internal string Description()=>"种子 "+graph.Seed+"   原轴  "+string.Join("   ",graph.Old.Select(x=>x.Summary))+
  "   候选  "+string.Join("   ",graph.New.Select(x=>x.Summary));
 internal double X(int f)=>Left+Math.Max(1,ActualWidth-Left-Right)*(f-graph.Begin)/(graph.End-graph.Begin);
 internal int At(double x)=>graph.Begin+(int)Math.Round((graph.End-graph.Begin)*Math.Clamp((x-Left)/Math.Max(1,ActualWidth-Left-Right),0,1));
 protected override void OnRender(DrawingContext dc){
  if(ActualWidth<Left+Right+40)return;
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
  void Label(string text,double x,double y,string color,double width,bool center=false){
   if(width<=1)return;
   var value=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,11.5,B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip)
    {MaxTextWidth=width,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
   dc.DrawText(value,new Point(center?x+Math.Max(0,(width-value.Width)/2):x,y));
  }
  double right=X(graph.End);
  void Lane(double y,string title,int start,GapBand[] bands){
   Label(title,1,y+1,Dim,Left-3);
   dc.DrawRoundedRectangle(B(Bar),null,new(Left,y,Math.Max(0,X(start)-Left),19),2,2);
   foreach(var band in bands){
    double at=X(band.Start),width=Math.Max(1,X(band.End)-at-1);
    string color=band.Extra?(band.Label=="普攻"?Blue:Green):Gold;
    dc.DrawRoundedRectangle(B(color),null,new(at,y,width,19),2,2);
    var subject=band.Extra?band.Label:band.Label=="手动等待"?"手动等待":"等待";
    string name=width>=93?subject+" "+band.Length+" 帧":width>=47?subject:band.Extra?(band.Label=="普攻"?"A":"Z"):band.Length.ToString();
    if(width>=18)Label(name,at+1,y+1,Back,width-2,true);
   }
   dc.DrawLine(new Pen(B(White),1.5),new(X(start),y-2),new(X(start),y+21));
   Label("F"+start,right+6,y+1,White,Right-7);
  }
  Lane(21,"原轴",graph.OldStart,graph.Old);Lane(45,"候选",graph.NewStart,graph.New);
  if(hover>=0){
   dc.DrawLine(new Pen(B(White),1),new(X(hover),18),new(X(hover),65));
   Label($"F{hover}    原轴  {graph.Describe(false,hover)}    ·    候选  {graph.Describe(true,hover)}",1,0,White,ActualWidth-1);
  }else Label($"种子 {graph.Seed}   ·   F{graph.Begin} 至 F{graph.End}    ·    指向色块查看帧数，单击后可用方向键",1,0,Dim,ActualWidth-1);
 }
}
