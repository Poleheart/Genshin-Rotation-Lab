namespace Rotation;

sealed record Item(int Frame,string Who,string Kind,string Desc,string Info="",string Value="",string Extra="",int Actor=-1,int Index=-1) {
 // A reaction view may project a hit into a four-column event row. Its index
 // belongs to the hit stream and must never be interpreted as a log index.
 public Hit RelatedHit {get;init;}
 internal J Choice {get;init;}
 public double SourceDps {get;init;}
 public double SourceShare {get;init;}
 public string Seconds=>(Frame/60d).ToString("0.000");
 public string Details=>RelatedHit?.Details??$"第 {Frame} 帧    {Seconds} 秒    {Who}    {Kind}\n{Desc}  {Value}  {Extra}\n{Info}";
}
sealed record Hit(int Frame,int Actor,string Who,string Skill,string Element,string Reaction,bool Crit,int Target,double Damage,string Breakdown,int Index=-1) {
 public string Time=>(Frame/60d).ToString("0.000");
 public string Kind {get;init;}="";
 public double DisplayDamage {get;init;}=Damage;
 public bool Separate=>Kind is "duck" or "shield";
 public string Category=>Kind switch{"duck"=>"机关承伤","shield"=>"护盾吸收","feedback"=>"机制返伤",_=>"伤害"};
 public string Amount=>F(Damage,1);
 public string DisplayLabel=>Separate?Category+" "+PreferenceTables.Damage(DisplayDamage,1):Kind=="feedback"?Category+" "+PreferenceTables.Damage(Damage,1):PreferenceTables.Damage(Damage,1);
 public string Critical=>Crit?"◆":"";
 public string Details=>$"{Who}    {Skill}    {(Separate?Category+" "+F(DisplayDamage,1)+"    计入总伤 "+Amount:Kind=="feedback"?"机制返伤 "+Amount:Element+"伤害 "+Amount)}    {Reaction}    {(Kind=="feedback"?"":Crit?"暴击":"未暴击")}\n第 {Frame} 帧    {Time} 秒    目标 {Target}\n\n{Breakdown}";
}
sealed record Segment(int Start,int End,int Who,string Label,string Tag);
sealed class Timeline:FrameworkElement {
 public string[] Names=[],Colors=[];
 public Hit[] Hits=[];public Item[] Seeds=[],Stars=[];
 bool Both=>Stars.Length>0&&Seeds.Length>0;public Segment[] Bars=[];
 public int Total=1320,CursorFrame,DefeatFrame=-1;
 public double Zoom=1,Offset;
 public TextBlock AuraReadout=T("",Dim,12);
 // Programmatic seeks preserve a deliberately selected row. A pointer
 // gesture also identifies the precise hit on densely populated frames.
 public Action<int> Seek;
 public Action<int,object> Navigate;
 public Action<Hit> OpenHit;
 public Action<Item[]> OpenEvents;
 public Action<string> Hint;
 public bool ShowNumbers=true;
 bool? frameUnit;
 ComboBox unitMenu;
 bool settingUnit;
 internal bool? FrameUnit {
   get=>frameUnit;
   set{
     frameUnit=value;
     if(unitMenu!=null){
       settingUnit=true;
       try{unitMenu.SelectedIndex=value.HasValue||unitMenu.Items.Count==2?(UseFrames?1:0):2;}
       finally{settingUnit=false;}
     }
     InvalidateVisual();
   }
 }
 public bool UseFrames {
   get=>frameUnit??Preferences.Current.Text("timeline.unit")=="帧";
   set=>FrameUnit=value;
 }
 internal ComboBox UnitChoice(Action<bool> onChange=null){
   bool local=onChange!=null;
   var menu=unitMenu=Pick(local?["秒","帧"]:new[]{"秒","帧","默认"},local||frameUnit.HasValue?(UseFrames?1:0):2,i=>{
     if(i<0||settingUnit)return;
     bool last=UseFrames;
     FrameUnit=i==2?null:i==1;
     if(last!=UseFrames)onChange?.Invoke(UseFrames);
   },local?66:76);
   menu.ToolTip=local?"刻度单位　切换时保留命中、播放头和缩放":"本区刻度单位　默认跟随首选项。切换时保留命中、播放头和缩放。";
   System.Windows.Automation.AutomationProperties.SetName(menu,"时间轴刻度单位");
   return menu;
 }
 public int DisplayMode;
 static double Gutter=>Math.Max(109,Math.Round(109*PreferenceTheme.FontRatio));
 static double Top=>Math.Max(28,PreferenceTheme.TypeSize(13)+15);
 double Plot=>Math.Max(10,ActualWidth-Gutter-12);
 double Span=>Total/Zoom;
 double Scale=>Plot/Span;
 double MarkerSpace=>Both?54:Seeds.Length>0||Stars.Length>0?29:0;
 double HeightPer=>Math.Max(12,(ActualHeight-Top-MarkerSpace)/Math.Max(1,Names.Length));
 // Drawing, inspection and double-click use exactly the same lane boundary.
 double ActionLane=>DisplayMode switch{
   1=>HeightPer,2=>0,
   _=>Math.Max(HeightPer*.42,Math.Min(PreferenceTheme.TypeSize(15)+5,HeightPer-9))
 };
 protected override Size MeasureOverride(Size available)=>new(0,Math.Max(80,Top+Names.Length*PreferenceTheme.TypeSize(18)+MarkerSpace));
 public void Clamp(){
   tracks=null;stamp=default;
   InvalidateMeasure();Zoom=Math.Clamp(Zoom,1,Math.Max(2,Total/45d));Offset=Math.Clamp(Offset,0,Math.Max(0,Total-Span));InvalidateVisual();
 }
 public void Center(int f){
   CursorFrame=f;
   if(f<Offset||f>Offset+Span){Offset=f-Span*.36;Clamp();}
   else InvalidateVisual();
 }
 public void Magnify(double mul,double fraction=.5){var f=Offset+fraction*Span;Zoom*=mul;Clamp();Offset=f-fraction*Span;Clamp();}
 public void Fit(){Zoom=1;Offset=0;Clamp();}
 public double X(double f)=>Gutter+(f-Offset)*Scale;
 int Frame(double x)=>Math.Clamp((int)Math.Round(Offset+(x-Gutter)/Scale),0,Total);
 public Timeline(){
  ClipToBounds=true;Focusable=true;Cursor=Cursors.Cross;
  MouseWheel+=(_,e)=>{if(Keyboard.Modifiers==ModifierKeys.Shift){Offset-=(Preferences.ZoomIn(e.Delta)?1:-1)*Span/8;Clamp();}else Magnify(Preferences.ZoomIn(e.Delta)?1.35:1/1.35,Preferences.ZoomCenter?.5:Math.Clamp((e.GetPosition(this).X-Gutter)/Plot,0,1));e.Handled=true;};
  MouseDown+=(_,e)=>{Focus();last=e.GetPosition(this);CaptureMouse();if(e.ChangedButton==MouseButton.Left)Move(last,true,e.ClickCount>1);};
  MouseUp+=(_,_)=>ReleaseMouseCapture();
  MouseMove+=(_,e)=>{var p=e.GetPosition(this);if(IsMouseCaptured&&(e.MiddleButton==MouseButtonState.Pressed||e.RightButton==MouseButtonState.Pressed)){Offset-=(p.X-last.X)/Scale;Clamp();}else Move(p,IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed,false);last=p;};
 }
 Point last;
 static int SeedLane(Item s)=>s.Desc.StartsWith("生成")?7:s.Desc.Contains("转化")?14:21;
 static int StarLane(Item s)=>s.Desc.Contains("风旋")?18:8;
 // Markers at the same time may mean different things. Hit-test the actual
 // painted lanes, then group every event of this frame for inspection.
 internal Item[] Markers(Point p){
  double y=p.Y-Top-Names.Length*HeightPer;
  if(y<0||p.X<Gutter)return [];
  bool stars=Stars.Length>0&&(!Both||y>=25);
  if(stars&&Both)y-=25;
  var rows=stars?Stars:Seeds;
  Item hit=null;double best=double.PositiveInfinity;
  foreach(var e in rows){
    var dx=X(e.Frame)-p.X;
    if(Math.Abs(dx)>=7||e.Frame<Offset||e.Frame>Offset+Span)continue;
    var dy=(stars?StarLane(e):SeedLane(e))-y;
    var dist=dx*dx+dy*dy;
    if(dist<best){hit=e;best=dist;}
  }
  if(hit==null)return [];
  return [hit,..rows.Where(e=>e.Frame==hit.Frame&&!ReferenceEquals(e,hit))];
 }
 // Read-only hit testing keeps help aligned with click, hover and zoom.
 internal object Inspect(Point p){
  if(p.X<Gutter)return null;
  int f=Frame(p.X),actor=(int)Math.Floor((p.Y-Top)/HeightPer);
  if(actor>=0&&actor<Names.Length){
   bool action=p.Y-Top-actor*HeightPer<ActionLane;
   if(action&&Bars.FirstOrDefault(a=>a.Who==actor&&a.Start<=f&&a.End>=f) is {} b)return b;
   if(DisplayMode!=1)return Hits.Where(h=>h.Actor==actor&&Math.Abs(X(h.Frame)-p.X)<6).OrderBy(h=>Math.Abs(X(h.Frame)-p.X)).FirstOrDefault();
  }else if(p.Y>=Top+Names.Length*HeightPer)return Markers(p);
  return null;
 }
 internal void Move(Point p,bool select,bool open){
  if(p.X<Gutter)return;
  int f=Frame(p.X);string text=$"F{f}   {f/60d:0.000} 秒";
  var datum=Inspect(p);
  if(datum is Segment b){
   text+=$"   {Names[b.Who]}  {b.Label}   F{b.Start} – F{b.End}";
   if(open)f=b.Start;
  }else if(datum is Hit near){
   f=near.Frame;var same=Hits.Where(h=>h.Actor==near.Actor&&h.Frame==f).ToArray();text=$"F{f}   {near.Who}  {near.Skill}   {near.Reaction}   {near.DisplayLabel}"+(same.Any(h=>h.Separate)&&same.Length>1?$"   机关与护盾 {PreferenceTables.Damage(same.Where(h=>h.Separate).Sum(h=>h.DisplayDamage))}":"")+(same.Length>1?$"   同帧 {same.Length} 击，共 {PreferenceTables.Damage(same.Sum(h=>h.Damage))}":"");if(open)OpenHit?.Invoke(near);
  }else if(datum is Item[]{Length:>0} rows){
   var s=rows[0];f=s.Frame;
   text=$"F{f}   {s.Who}   {s.Desc}"+(rows.Length>1?$"   同帧 {rows.Length} 条，双击查看":"");
   if(open){if(IsMouseCaptured)ReleaseMouseCapture();OpenEvents?.Invoke(rows);}
  }
  Hint?.Invoke(text);
  if(!select)return;
  if(Navigate!=null)Navigate(f,datum);else Seek?.Invoke(f);
 }
 static readonly Typeface face=new(PreferenceTheme.FontStack);
 internal static string Tick(int f)=>Tick(f,Preferences.Current.Text("timeline.unit")=="帧");
 static string Tick(int f,bool frames)=>frames?"F"+f:(f/60d).ToString("0.###")+"s";
 internal int Step(){
   int raw=Preferences.Current.Number("timeline.step");
   if(raw>0)return raw*Math.Max(1,(int)Math.Ceiling(59*PreferenceTheme.FontRatio/(raw*Scale)));
   return new[]{1,2,5,10,15,30,60,120,180,300,600,900,1200,1800,3600}.FirstOrDefault(s=>s*Scale>59*PreferenceTheme.FontRatio,3600);
 }
 // Series are immutable for the life of a report. The cursor is the only
 // part that normally changes on a seek, so keep one vector drawing per view.
 readonly record struct TrackStamp(string[] Names,string[] Colors,Segment[] Bars,Hit[] Hits,Item[] Seeds,Item[] Stars,
   Size Size,double Dpi,double Zoom,double Offset,int Total,int Defeat,int Mode,bool Numbers,bool Frames,int Step,int Theme);
 TrackStamp stamp;
 DrawingGroup tracks;
 protected override void OnRender(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight,dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   var next=new TrackStamp(Names,Colors,Bars,Hits,Seeds,Stars,RenderSize,dpi,Zoom,Offset,Total,DefeatFrame,DisplayMode,ShowNumbers,UseFrames,Step(),PreferenceTheme.Revision);
   if(tracks==null||stamp!=next){
     var layer=new DrawingGroup();
     using(var canvas=layer.Open())DrawTracks(canvas);
     layer.Freeze();tracks=layer;stamp=next;
   }
   dc.DrawDrawing(tracks);
   var at=X(CursorFrame);
   if(Names.Length==0||w<Gutter+31||h<79||at<Gutter||at>w)return;
   string label="F"+CursorFrame;
   double width=Math.Max(53,Math.Ceiling(label.Length*PreferenceTheme.TypeSize(8)+12));
   var brush=B("@timeline.cursor");
   double x=Math.Clamp(at-17,Gutter,Math.Max(w-width-2,Gutter));
   dc.PushClip(new RectangleGeometry(new Rect(Gutter,0,Plot+10,h)));
   dc.DrawLine(new Pen(brush,1.5),new Point(at,0),new Point(at,h));
   dc.DrawRoundedRectangle(brush,null,new Rect(x,2,width,Top-5),3,3);
   dc.DrawText(new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,PreferenceTheme.TypeSize(12),B("#101C2B"),dpi),new Point(x+6,5));
   dc.Pop();
 }
 void DrawTracks(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight,rh=HeightPer;
  void Rect(double x,double y,double width,double height,string color,double radius=0){if(width>0&&height>0)dc.DrawRoundedRectangle(B(color),null,new Rect(x,y,width,height),radius,radius);}
  void Stroke(double x,double y,double a,double b,string color,double width=1)=>dc.DrawLine(new Pen(B(color),width),new Point(x,y),new Point(a,b));
  void Text(string value,double x,double y,string color=Dim,double size=11,double max=500){
    var t=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,PreferenceTheme.TypeSize(size),B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(1,max),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};dc.DrawText(t,new(x,y));
  }
  Rect(0,0,w,h,"#1D2025");
  if(Names.Length==0){Text("运行模拟后查看出伤时间轴",20,20);return;}
   if(w<Gutter+31||h<79){Text("请扩大分区",6,4);return;}
  Rect(0,0,w,Top,Bar);
  Text(UseFrames?"角色  /  帧":"角色  /  秒",12,6,White,12,Gutter-16);
  for(int i=0;i<Names.Length;i++){
   var y=Top+i*rh;Rect(0,y,w,rh-1,i%2==0?"#22262B":"#262A30");Rect(7,y+rh*.24,3,rh*.52,PreferenceTheme.BaseColor(Colors[i]),1);
   Text(Names[i],16,y+rh/2-PreferenceTheme.TypeSize(9),Colors[i],12,Gutter-21);
  }
  var sy=Top+Names.Length*rh;if(Seeds.Length>0)Text("草种子  "+Seeds.Count(x=>x.Desc.StartsWith("生成草原核")),12,sy+6,"#AED779");
  var starY=sy+(Both?25:0);if(Stars.Length>0)Text("星烁反应",12,starY+6,"#84D9FA");
  Stroke(Gutter-1,0,Gutter-1,h,Line);
  dc.PushClip(new RectangleGeometry(new Rect(Gutter,0,Plot+10,h)));
  var step=Step();
  for(double tick=Math.Floor(Offset/step)*step;tick<=Offset+Span;tick+=step){
    double x=X(tick);if(x<Gutter-.5)continue;
    Stroke(x,Top,x,h,"#3D434B",.8);if(x<w-40)Text(Tick((int)tick,UseFrames),x+3,6);
    for(int j=1;j<5;j++)Stroke(x+step*Scale*j/5,24,x+step*Scale*j/5,28,"#747D88");
  }
  if(DisplayMode!=2)foreach(var b in Bars){
    if(b.Start>Offset+Span||b.End<Offset)continue;
    double x=X(b.Start),y=Top+rh*b.Who+3,ww=Math.Max(2,X(b.End)-x-1),hh=ActionLane-5;
    string c=PreferenceTheme.BaseColor(Colors[b.Who]);var box=new Rect(x,y,ww,Math.Max(3,hh));
    dc.PushOpacity(.24);dc.DrawRoundedRectangle(B(c),null,box,3,3);dc.Pop();dc.DrawRoundedRectangle(null,new Pen(B(c),.8),box,3,3);
    if(hh>=PreferenceTheme.TypeSize(12)&&ww>10){
      var label=ww>b.Label.Length*PreferenceTheme.TypeSize(12)+12?b.Label:b.Tag;
      Text(label,x+Math.Max(2,(ww-label.Length*PreferenceTheme.TypeSize(10))/2),y+hh/2-PreferenceTheme.TypeSize(8),c,11,ww-1);
    }
  }
  if(DisplayMode!=1){
   var peak=Math.Max(1,Hits.Select(t=>t.Damage).DefaultIfEmpty().Max());var right=new double[Names.Length];
   var groups=Hits.Where(q=>q.Frame>=Offset&&q.Frame<=Offset+Span&&q.Actor>=0&&q.Actor<Names.Length)
     .GroupBy(q=>(q.Actor,q.Frame)).OrderBy(g=>g.Key.Actor).ThenBy(g=>g.Key.Frame).ToList();
   for(int k=0;k<groups.Count;k++){
    var g=groups[k];var (i,f)=g.Key;
    double next=k+1<groups.Count&&groups[k+1].Key.Actor==i?X(groups[k+1].Key.Frame):w;double x=X(f),laneTop=Top+i*rh+ActionLane,laneHeight=rh-ActionLane;
    double y=laneTop+laneHeight-Math.Min(6,laneHeight*.42),val=g.Sum(t=>t.Damage);
    double height=Math.Max(1,Math.Sqrt(Math.Min(1,val/peak))*(laneHeight-10));
    var color=PreferenceTheme.BaseColor(Colors[i]);
    var reaction=BattleColors.Reaction(g.MaxBy(h=>h.Damage).Reaction);
    Stroke(x,y,x,y-height,color,1.4);
    var radius=Math.Min(laneHeight*.35,reaction==null?2.8:3.6);
    var other=g.Where(t=>t.Separate).ToArray();
    if(val<=0&&other.Length>0){
      bool shield=other[0].Kind=="shield";
      var ink=shield?"#63B6F7":"#FDAD5B";
      var r=Math.Min(3.1,laneHeight*.31);
      if(shield)dc.DrawEllipse(null,new Pen(B(ink),1.35),new(x,y-3),r,r);
      else dc.DrawRectangle(null,new Pen(B(ink),1.35),new Rect(x-r,y-3-r,2*r,2*r));
      if(ShowNumbers&&x>right[i]+3&&rh>46){
       var label=(shield?"盾 ":"机关 ")+PreferenceTables.Damage(other.Sum(t=>t.DisplayDamage),axis:true);
       double end=x+(label.Length+1)*PreferenceTheme.TypeSize(7)+11;
       if(end<next){Text(label,x+5,Math.Max(laneTop,y-PreferenceTheme.TypeSize(15)),ink,10);right[i]=end;}
      }
      continue;
    }
    if(g.Any(t=>t.Kind=="feedback"))reaction=Gold;
    if(PreferenceTheme.Shapes&&reaction!=null){
      Rect(x-radius,y-height-radius,2*radius,2*radius,reaction,1);
      if(x>right[i]+3&&rh>52){
        string rx=g.MaxBy(h=>h.Damage).Reaction;
        double end=x+rx.Length*PreferenceTheme.TypeSize(12)+9;
        if(end<next){
          Text(rx,x+5,Math.Max(laneTop,y-height-PreferenceTheme.TypeSize(17)),reaction,10);right[i]=end;
        }
      }
    }else dc.DrawEllipse(B(val==0?Dim:reaction??color),null,new(x,y-height),radius,radius);
    if(ShowNumbers&&val>0&&x<ActualWidth-39&&x>right[i]+3&&rh>46&&(Zoom>=2||val>=peak*.22)){
      var label=PreferenceTables.Damage(val,axis:true);
      double end=x+label.Length*PreferenceTheme.TypeSize(7)+10;
      if(end<next){Text(label,x+5,Math.Max(laneTop,y-height-PreferenceTheme.TypeSize(9)),reaction??White,10);right[i]=end;}
    }
   }
  }
  foreach(var s in Seeds){
   if(s.Frame<Offset||s.Frame>Offset+Span)continue;
   var color=s.Desc.StartsWith("生成")?"#B7E389":s.Desc.Contains("转化")?"#80C6FB":Gold;
   double x=X(s.Frame),y=sy+SeedLane(s);
   Rect(x-2.5,y-2.5,5,5,color,1);
  }
  foreach(var s in Stars){
    if(s.Frame<Offset||s.Frame>Offset+Span)continue;
    bool end=s.Desc.Contains("引爆")||s.Desc.Contains("消失"),start=s.Desc.StartsWith("生成")||s.Desc.StartsWith("展开");
    double x=X(s.Frame),y=starY+StarLane(s);
    Rect(x-2,y-2,4,start||end?8:4,end?Gold:StarLane(s)==18?"#77D5AF":"#84D9FA",1);
   }
   if(DefeatFrame>=0&&X(DefeatFrame)<w){
    double edge=X(DefeatFrame),begin=Math.Max(Gutter,edge);
    dc.PushOpacity(.38);Rect(begin,Top,w-begin,h-Top,"#101620");dc.Pop();
    if(edge>=Gutter)Stroke(edge,Top,edge,h,Green,1.4);
    string label="击破 "+(DefeatFrame/60d).ToString("0.00")+" s";
    double width=PreferenceTheme.TypeSize(97);
    double left=begin+5;
    if(left+width>w&&edge-width-3>Gutter)left=edge-width-3;
    if(left+width<=w){
     Rect(left,Top+3,width,PreferenceTheme.TypeSize(18),"#204039",3);
     Text(label,left+6,Top+4,Green,11,width-8);
    }
   }
  dc.Pop();
 }
}

