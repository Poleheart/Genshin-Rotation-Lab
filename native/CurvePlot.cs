namespace Rotation;

// Only the cursor layer is redrawn while scrubbing. Integer samples are
// collapsed by screen pixel into min/max envelopes on dense time axes.
sealed class CurvePlot:FrameworkElement {
  static readonly Typeface Face=new(PreferenceTheme.FontStack);
  const double Top=31;
  double Left=>ActualWidth<460?57:74;
  double Right=>Math.Max(Left+1,ActualWidth-21);
  double Span=>Math.Max(1,Last-First);
  internal int First{get; private set;}
  internal int Last{get; private set;}
  internal int End{get; private set;}
  internal int Current{get; private set;}
  internal int Reference{get; private set;}=-1;
  internal bool Seconds=true;
  internal string Mode="units";
  internal Action<int> Seek;
  internal Action Changed,Readouts;
  IReadOnlyList<CurveLine> curves=[];
  sealed record Band(string Unit,CurveLine[] Lines,double Low,double High);
  Band[] bands=[];
  DrawingGroup cache;
  int paletteRevision;
  Size cacheSize;
  readonly List<(double X,string Text)> tickLabels=[];
  double headerOffset;
  internal void ScrollHeader(double dy){
    if(Math.Abs(headerOffset-dy)<.01)return;
    headerOffset=dy;InvalidateVisual();
  }
  int drag,anchor,priorFirst,priorLast;
  double pressX,dragX;
  int hover=-1;
  int pending=-1;
  bool queued;
  internal CurvePlot(){
    ClipToBounds=true;Focusable=true;Cursor=Cursors.Cross;
    SizeChanged+=(_,_)=>{cache=null;InvalidateVisual();};
    System.Windows.Automation.AutomationProperties.SetName(this,"时间与数值曲线");
  }
  internal int BandCount=>bands.Length;
  internal void Bind(IReadOnlyList<CurveLine> lines,int end,bool reset){
    curves=lines;End=Math.Max(end,0);
    if(reset){Reference=-1;First=0;Last=End;hover=-1;pending=-1;}
    Rebuild();
  }
  internal void PointAt(int f,bool follow=true){
    Current=f;
    if(follow&&drag==0&&(f<First||f>Last))Range(f-(Last-First)/2,f+(Last-First+1)/2);
    InvalidateVisual();
  }
  internal void Mark(int f){
    Reference=f<0?-1:Math.Min(f,End);
    InvalidateVisual();Readouts?.Invoke();
  }
  internal void Fit()=>Range(0,End);
  internal void Range(int first,int last){
    int span=Math.Clamp(last-first,Math.Min(1,End),End);
    int start=Math.Clamp(first,0,End-span);
    First=start;Last=start+span;hover=-1;Rebuild();
  }
  internal void Zoom(int f,double factor){
    f=Math.Clamp(f,First,Last);
    double t=Math.Clamp((f-First)/Span,0,1);
    int width=Math.Clamp((int)Math.Round(Span*factor),Math.Min(1,End),End);
    if(width==1&&factor>1&&End>1)width=2;
    if(width>=Span&&factor<1&&Span>1)width=(int)Span-1;
    int lo=f-(int)Math.Round(width*t);
    Range(lo,lo+width);
  }
  static double Nice(double n){
    if(n<=0||!double.IsFinite(n))return 1;
    var p=Math.Pow(10,Math.Floor(Math.Log10(n)));
    double a=n/p;
    return p*(a<=1?1:a<=2?2:a<=2.5?2.5:a<=5?5:10);
  }
  Band MakeBand(IGrouping<string,CurveLine> ls){
    var lines=ls.ToArray();
    if(Mode=="relative")return new("%",lines,0,100);
    double min=double.MaxValue,max=double.MinValue;
    foreach(var x in lines)if(x.Peak>=0){min=Math.Min(min,x.Min);max=Math.Max(max,x.Max);}
    if(min>max)return new(ls.Key,lines,0,1);
    if(lines.Any(x=>x.Item.Pulse)){min=Math.Min(min,0);max=Math.Max(max,0);}
    if(min==max){
      if(min==0)return new(ls.Key,lines,0,1);
      var p=Math.Max(.01,Math.Abs(min)*.08);
      min-=p;max+=p;
    }
    if(min>=0&&min<(max-min)*.5)min=0;
    if(max<=0&&-max<(max-min)*.5)max=0;
    var tick=Nice((max-min)/4);
    return new(ls.Key,lines,Math.Floor(min/tick+1e-9)*tick,Math.Ceiling(max/tick-1e-9)*tick);
  }
  internal void Rebuild(){
    foreach(var v in curves)v.Summarize(First,Last);
    bands=curves.Where(l=>l.Visible).GroupBy(l=>Mode=="units"?l.Item.Unit.Length>0?l.Item.Unit:"数值":"叠加").Select(MakeBand).ToArray();
    cache=null;
    MinHeight=bands.Length<=1?106:Top+bands.Length*140;
    Changed?.Invoke();
    InvalidateVisual();
  }
  internal int Frame(double x)=>Math.Clamp(First+(int)Math.Round((x-Left)/(Right-Left)*Span),First,Last);
  internal double X(int frame)=>Left+(frame-First)/Span*(Right-Left);
  static double Proportion(CurveLine a,double v)=>a.Max>a.Min?(v-a.Min)/(a.Max-a.Min):.5;
  double Y(Band b,Rect rect,CurveLine a,double v){
    var ratio=Mode=="relative"?Proportion(a,v):(v-b.Low)/(b.High-b.Low);
    return rect.Bottom-rect.Height*Math.Clamp(ratio,0,1);
  }
  void Label(DrawingContext dc,string value,double x,double y,string color,double size=11,int align=0,double max=400){
    var t=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,Face,PreferenceTheme.TypeSize(size),B(color),
      VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(1,max),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
    dc.DrawText(t,new(x-(align==0?0:align<0?t.Width:t.Width/2),y));
  }
  static string Tick(double v)=>Math.Abs(v)>=1e6?(v/1e6).ToString("0.##")+"M":
    Math.Abs(v)>=1e4?(v/1e4).ToString("0.##")+"万":Math.Abs(v)<1e-12?"0":CurveLine.Number(v);
  string Stamp(int f)=>Seconds?(f/60d).ToString("0.###")+" s":"F"+f;
  void DrawBase(DrawingContext dc){
    tickLabels.Clear();
    dc.DrawRectangle(B("#191D23"),null,new Rect(RenderSize));
    if(ActualWidth<95||ActualHeight<55)return;
    if(bands.Length==0){
      string tip=curves.Count>0?"勾选的曲线已隐藏或本次未记录":"在「选择数据」里勾选一项即可绘图";
      Label(dc,tip,ActualWidth/2,ActualHeight/2-11,Dim,13,1,ActualWidth-10);return;
    }
    double height=(ActualHeight-Top-3)/bands.Length;
    var area=new Rect(Left,Top,Right-Left,Math.Max(1,ActualHeight-Top));
    var grid=new Pen(B("#333942"),.8);grid.Freeze();
    var axis=new Pen(B("#4A515D"),1);axis.Freeze();
    dc.DrawRectangle(B("#21262D"),null,new Rect(0,0,ActualWidth,Top-2));
    var step=Nice(Span/(Seconds?60:1)*87/area.Width);
    var gap=Math.Max(1,(int)Math.Round(step*(Seconds?60:1)));
    for(int k=(First+gap-1)/gap*gap;k<=Last;k+=gap){
      double x=X(k);
      dc.DrawLine(grid,new Point(x,Top),new Point(x,ActualHeight-5));
      tickLabels.Add((Math.Min(x,ActualWidth-32),Stamp(k)));
    }
    for(int index=0;index<bands.Length;index++){
      var b=bands[index];
      var box=new Rect(Left,Top+index*height+13,Right-Left,Math.Max(1,height-31));
      if(index>0)dc.DrawLine(axis,new(0,box.Top-12),new(ActualWidth,box.Top-12));
      int n=Math.Clamp((int)(box.Height/46),1,6);
      double delta=Nice((b.High-b.Low)/n);
      if(b.High==1&&b.Low==0&&b.Unit=="开关")delta=1;
      for(int k=0;k<=n+2;k++){
        double value=(Math.Ceiling(b.Low/delta-1e-8)+k)*delta;
        if(value>b.High+delta*1e-6)break;
        double y=box.Bottom-box.Height*(value-b.Low)/(b.High-b.Low);
        dc.DrawLine(Math.Abs(value)<1e-10?axis:grid,new(box.Left,y),new(box.Right,y));
        Label(dc,Tick(value),Left-9,y-8,"#AEB8C5",11,-1,Left-10);
      }
      dc.DrawLine(axis,box.TopLeft,box.BottomLeft);
      if(index!=0)Label(dc,b.Unit,box.Left+4,box.Top-12,Blue,11,0,Math.Min(168,box.Width));
      dc.PushClip(new RectangleGeometry(new Rect(box.Left-1,box.Top-3,box.Width+2,box.Height+6)));
      foreach(var a in b.Lines)if(a.Peak>=0)Trace(dc,b,box,a);
      dc.Pop();
    }
  }
  void Trace(DrawingContext dc,Band band,Rect rect,CurveLine line){
    var ink=B(line.Ink);
    var pen=new Pen(ink,line.Item.Reference?1.45:1.7){LineJoin=PenLineJoin.Round};
    if(line.Item.Reference)pen.DashStyle=DashStyles.Dash;
    pen.Freeze();
    var geom=new StreamGeometry();
    using(var g=geom.Open()){
      bool drawing=false;
      double prev=0;
      void Segment(double x,double y)=>g.LineTo(new Point(x,y),true,false);
      bool pulse=line.Item.Pulse&&Mode!="relative";
      int bins=Math.Max(1,(int)Math.Floor(rect.Width));
      // The first and last values preserve steps. The envelope preserves
      // a one-frame burst or dip even when several frames share a pixel.
      for(int f=First;f<=Last;){
        int end=f;
        if(Span>bins){
          int pixel=(int)((long)(f-First)*bins/Span);
          end=Math.Min(Last,First+(int)Math.Ceiling((pixel+1)*Span/bins)-1);
        }
        double x=X(f),a=line.Values[f],lo=a,hi=a,z=line.Values[end];
        for(int i=f+1;i<=end;i++){
          double v=line.Values[i];
          if(!double.IsFinite(v))continue;
          if(!double.IsFinite(lo)){a=hi=lo=v;continue;}
          hi=Math.Max(hi,v);lo=Math.Min(lo,v);
        }
        f=end+1;
        if(!double.IsFinite(a)){drawing=false;continue;}
        if(pulse){
          if(hi==0&&lo==0)continue;
          g.BeginFigure(new(x,Y(band,rect,line,Math.Min(0,lo))),false,false);
          Segment(x,Y(band,rect,line,Math.Max(0,hi)));
          continue;
        }
        double y=Y(band,rect,line,a);
        if(!drawing){g.BeginFigure(new Point(x,y),false,false);drawing=true;}
        else {Segment(x,prev);if(y!=prev)Segment(x,y);}
        if(lo<Math.Min(a,z)||hi>Math.Max(a,z)){
          Segment(x,Y(band,rect,line,lo));Segment(x,Y(band,rect,line,hi));
        }
        prev=Y(band,rect,line,z);
        if(a!=z||lo!=hi)Segment(x,prev);
      }
    }
    geom.Freeze();
    dc.DrawGeometry(null,pen,geom);
  }
  protected override void OnRender(DrawingContext dc){
    if(cache==null||cacheSize!=RenderSize||paletteRevision!=PreferenceTheme.Revision){
      paletteRevision=PreferenceTheme.Revision;
      cacheSize=RenderSize;
      cache=new DrawingGroup();
      using(var sheet=cache.Open())DrawBase(sheet);
      cache.Freeze();
    }
    dc.DrawDrawing(cache);
    if(bands.Length==0||ActualWidth<95||ActualHeight<55)return;
    // Keep the time ruler in view while scrolling between units.
    double top=Math.Clamp(headerOffset,0,Math.Max(0,ActualHeight-Top));
    double bandHeight=(ActualHeight-Top-3)/bands.Length;
    double CursorX(int f)=>f<First||f>Last?double.NegativeInfinity:X(f);
    double now=CursorX(Current),mark=CursorX(Reference),preview=CursorX(hover);
    bool showMark=double.IsFinite(mark)&&Math.Abs(now-mark)>80;
    bool showPreview=drag==0&&double.IsFinite(preview)&&Math.Abs(preview-now)>83&&(!showMark||Math.Abs(preview-mark)>83);
    void Marker(int f,string color,bool tag,bool points){
      if(f<First||f>Last)return;
      double x=X(f);
      var pen=new Pen(B(color),1.15);
      if(!points)pen.DashStyle=DashStyles.Dash;
      dc.DrawLine(pen,new(x,top+Top-4),new(x,ActualHeight-3));
      if(tag){
        string text=Stamp(f);
        double width=Math.Max(42,text.Length*7+14);
        double left=Math.Clamp(x-width/2,0,ActualWidth-width);
        dc.DrawRoundedRectangle(B(color),null,new Rect(left,top+3,width,22),3,3);
        Label(dc,text,left+width/2,top+6,"#111A23",11.5,1,width-3);
      }
      if(!points)return;
      double height=bandHeight;
      for(int i=0;i<bands.Length;i++){
        var box=new Rect(Left,Top+i*height+13,Right-Left,Math.Max(1,height-31));
        foreach(var l in bands[i].Lines){
          var v=l.Values[f];if(!double.IsFinite(v))continue;
          var y=Y(bands[i],box,l,v);if(y<top+Top)continue;
          dc.DrawEllipse(B(l.Ink),new Pen(B("#151A21"),1.4),new(x,y),3.7,3.7);
        }
      }
    }
    dc.DrawRectangle(B("#21262D"),null,new Rect(0,top,ActualWidth,Top-2));
    var unit=bands[Math.Clamp((int)((top+12)/bandHeight),0,bands.Length-1)].Unit;
    Label(dc,unit,5,top+6,Blue,11,0,Left-11);
    foreach(var (x,stamp) in tickLabels)
      if(Math.Abs(x-now)>52&&(!showMark||Math.Abs(x-mark)>52)&&(!showPreview||Math.Abs(x-preview)>52))
        Label(dc,stamp,x,top+6,Dim,11,1,76);
    Marker(Reference,Preferences.Current.Changed("battle.curve")?"@battle.curve":Gold,showMark,false);
    if(hover>=0&&drag==0&&Math.Abs(preview-now)>4)Marker(hover,"#8093AA",showPreview,false);
    Marker(Current,Preferences.Current.Changed("timeline.cursor")?"@timeline.cursor":"#7EE4CE",true,true);
    if(drag==3)dc.DrawRectangle(B("#383F9EEC"),new Pen(B(Blue),1),new Rect(new Point(pressX,top+Top),new Point(dragX,ActualHeight)));
  }
  void Queue(int f){
    pending=f;
    if(queued)return;
    queued=true;
    Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>{
      queued=false;int frame=pending;pending=-1;
      if(frame>=0&&frame!=Current)Seek?.Invoke(frame);
    }));
  }
  protected override void OnMouseWheel(MouseWheelEventArgs e){
    if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return;
    Zoom(Preferences.ZoomCenter?(First+Last)/2:Frame(e.GetPosition(this).X),Preferences.ZoomIn(e.Delta)?.76:1.32);e.Handled=true;
  }
  protected override void OnMouseDown(MouseButtonEventArgs e){
    base.OnMouseDown(e);
    if(drag!=0||!IsEnabled)return;
    Focus();var p=e.GetPosition(this);
    e.Handled=true;
    if(e.ClickCount>=2){Fit();return;}
    pressX=dragX=Math.Clamp(p.X,Left,Right);anchor=Frame(pressX);
    bool left=e.ChangedButton==MouseButton.Left;
    if(left&&Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){Mark(Reference==anchor?-1:anchor);return;}
    priorFirst=First;priorLast=Last;
    drag=left?(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?3:1):2;
    if(drag==1)Seek?.Invoke(anchor);
    Cursor=drag==2?Cursors.ScrollWE:Cursors.Cross;CaptureMouse();
  }
  protected override void OnMouseMove(MouseEventArgs e){
    double x=e.GetPosition(this).X;
    if(drag==1)Queue(Frame(x));
    else if(drag==2){
      int delta=(int)Math.Round((pressX-x)/(Right-Left)*(priorLast-priorFirst));
      Range(priorFirst+delta,priorLast+delta);
    }else if(drag==3){dragX=Math.Clamp(x,Left,Right);InvalidateVisual();}
    else{hover=x<Left||x>Right?-1:Frame(x);InvalidateVisual();}
  }
  protected override void OnMouseLeave(MouseEventArgs e){hover=-1;InvalidateVisual();}
  protected override void OnMouseUp(MouseButtonEventArgs e){
    if(drag==0)return;
    int f=Frame(e.GetPosition(this).X);
    if(drag==1){pending=-1;if(Current!=f)Seek?.Invoke(f);}
    if(drag==3&&Math.Abs(anchor-f)>=1)Range(Math.Min(anchor,f),Math.Max(anchor,f));
    ReleaseMouseCapture();e.Handled=true;
  }
  protected override void OnLostMouseCapture(MouseEventArgs e){
    base.OnLostMouseCapture(e);drag=0;Cursor=Cursors.Cross;InvalidateVisual();
  }
}
