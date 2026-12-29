namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed class InputStrip : TapeCanvas {
  const double Start=91,Top=26,H=32,Small=20;
  readonly bool[] folded=new bool[4];
  static readonly string[] Names=["动作","移动","朝向与目标","结算标记"];
  static readonly string[] Colors=[Blue,Green,"#D3AFFE",Gold];
  internal readonly record struct Picked(int Lane,int Index,int Frame);
  internal Picked? Selection;
  internal int NormalMarks{get;private set;}
  Picked? drag;
  readonly List<(Rect rect,Picked entry,string hint)> bounds=new();
  int offset,range;
  double anchor;
  int? moving;
  bool scrub,pan;
  internal double Desired=>Top+folded.Sum(b=>b?Small:H)+12;
  double Pixels=>Math.Max(.0001,(ActualWidth-Start-12)/Math.Max(1,range));
  double X(int f)=>Start+(f-offset)*Pixels;
  int FrameAt(double x)=>Math.Clamp((int)Math.Round(offset+(x-Start)/Pixels),0,Math.Max(0,Desk.MaxFrame));
  internal InputStrip(InteractivePane p):base(p){
   System.Windows.Automation.AutomationProperties.SetName(this,"输入轨和结算标记，单击定位，双击编辑，拖动调整帧。");
   LostMouseCapture+=(_,_)=>{drag=null;pan=scrub=false;moving=null;InvalidateVisual();};
   PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.Escape){Cancel();e.Handled=true;}
    else if(e.Key==Key.Delete&&Selection is {} s){pane.RemoveEntry(s);e.Handled=true;}
    else if(e.Key is Key.Enter or Key.F2&&Selection is {} item){pane.EditEntry(item);e.Handled=true;}
   };
  }
  internal void Reset(){offset=0;range=Math.Clamp(Desk.MaxFrame,1,900);Selection=null;Cancel();}
  internal void Cancel(){
   drag=null;pan=scrub=false;moving=null;Cursor=Cursors.Arrow;
   if(IsMouseCaptured)ReleaseMouseCapture();InvalidateVisual();
  }
  void SetOffset(int value){offset=Math.Clamp(value,0,Math.Max(0,Desk.MaxFrame-range));InvalidateVisual();}
  protected override void OnMouseWheel(MouseWheelEventArgs e){
   if(Desk.Engine==null)return;
   var x=e.GetPosition(this).X;int f=FrameAt(x);
   if(Keyboard.Modifiers==ModifierKeys.Shift)SetOffset(offset-(int)(e.Delta/120d*range/8));
   else{
    range=Math.Clamp((int)(range*Math.Pow(.78,e.Delta/120d)),Math.Min(20,Desk.MaxFrame),Desk.MaxFrame);
    SetOffset((int)(f-(x-Start)/Pixels));
   }
   e.Handled=true;
  }
  protected override void OnMouseDown(MouseButtonEventArgs e){
   if(Desk.Engine==null||Desk.Busy||!pane.IsOwner)return;
   pane.Pause();Focus();e.Handled=true;var p=e.GetPosition(this);anchor=p.X;
   if(p.X<Start){
    double row=Top;
    if(p.Y<Top){Reset();range=Desk.MaxFrame;return;}
    for(int i=0;i<4;i++){
     row+=folded[i]?Small:H;
     if(p.Y<row){folded[i]=!folded[i];pane.Reflow();return;}
    }
    return;
   }
   if(e.ChangedButton==MouseButton.Middle){pan=true;CaptureMouse();return;}
   var found=bounds.LastOrDefault(t=>t.rect.Contains(p));
   if(found.hint!=null){
    Selection=found.entry;InvalidateVisual();
    if(e.ChangedButton==MouseButton.Right||e.ClickCount>=2){
     if(found.entry.Lane<3)pane.EditEntry(found.entry);else pane.Go(found.entry.Frame);
     return;
    }
    drag=found.entry;CaptureMouse();
   }else{Selection=null;scrub=true;moving=FrameAt(p.X);CaptureMouse();InvalidateVisual();}
  }
  protected override void OnMouseMove(MouseEventArgs e){
   Point at=e.GetPosition(this);
   if(pan){SetOffset(offset-(int)Math.Round((at.X-anchor)/Pixels));anchor=at.X;return;}
   if(scrub)moving=FrameAt(at.X);
   else if(drag is {} entry){
    if(entry.Lane==3||!pane.Editable)return;
    if(Math.Abs(at.X-anchor)>4||moving!=null){
     moving=Math.Clamp(entry.Frame+(int)Math.Round((at.X-anchor)/Pixels),1,Desk.MaxFrame);Cursor=Cursors.SizeWE;
    }
   }else{
    var found=bounds.LastOrDefault(t=>t.rect.Contains(at));
    ToolTip=found.hint??"单击定位 · 拖动调整时间 · 双击或右键编辑 · 滚轮缩放 · 中键平移";
    Cursor=found.hint!=null?Cursors.Hand:Cursors.Arrow;return;
   }
   InvalidateVisual();
  }
  protected override void OnMouseUp(MouseButtonEventArgs e){
   if(!IsMouseCaptured)return;
   var entry=drag;int? at=moving;bool jump=scrub;Cancel();e.Handled=true;
   if(entry!=null){
    if(at!=null&&at!=entry.Value.Frame)pane.MoveEntry(entry.Value,at.Value);
    else pane.Go(entry.Value.Frame);
   }else if(jump&&at!=null)pane.Go(at.Value);
  }
  int latest=-1;
  readonly TapeIndex[] views=[new(),new(),new(),new(),new()];
  IEnumerable<TapeIndex.Entry> Entries(Arr rows,int lane,InteractiveEngine engine){
   if(lane!=0)return views[lane].Visible(rows,TapeIndex.Kind.Gesture,offset,offset+range,engine.Executed,Desk.TapeRevision);
   // Steps can be inserted before existing rows. Their displayed extents
   // include queued waits and the release of a held key.
   return Actions();
   IEnumerable<TapeIndex.Entry> Actions(){
    for(int i=0;i<rows.Count;i++){
     var a=rows[i];int start=InputTape.At(a,engine.Executed);
     int end=Math.Max(a["release"].I(),InputTape.End(a,start));
     int visible=Math.Max(end,engine.Executed.GetValueOrDefault(a["sid"].Str(),start));
     if(start>0&&start<=offset+range&&visible>=offset)yield return new(i,start,end);
    }
   }
  }
  void DrawNormals(DrawingContext dc,InteractiveEngine engine,double y,double width){
   // Keep these separate from hit ticks. One swing may have no hit, several
   // targets, or an arrow in flight well after another attack has started.
   var swings=engine.NormalHistory.Where(p=>p.Key.frame>=offset&&p.Key.frame<=offset+range)
     .OrderBy(p=>p.Key.frame).ToArray();
   for(int i=0;i<swings.Length;i++){
    var (key,s)=swings[i];
    double x=X(s.Frame),room=(i+1<swings.Length?X(swings[i+1].Key.frame):width)-x;
    string caption=s.Stamp,full=caption+" "+s.Verdict;
    if(room>=full.Length*10+4)caption=full;
    else if(s.Interrupted&&room>=32)caption+=s.Connected?"收":"断";
    else if(room<caption.Length*7+5)caption=s.Interrupted&&!s.Connected?"断":s.Index.ToString();
    double size=Math.Clamp(room-2,2,caption.Length*10+4);
    var rect=new Rect(x,y+1,size,15);
    dc.DrawRoundedRectangle(Tint(s.Tint,44),null,rect,2,2);
    dc.DrawLine(PenFor(s.Tint,1.5),new(x,y+2),new(x,y+15));
    if(size>=12)Ink(dc,caption,x+size/2+1,y+8,s.Tint,10,true,true);
    bounds.Add((rect,new(3,-1,s.Frame),pane.Card(key.who)+" · "+s.Trace(0)+"\n单击回看起手"));
    NormalMarks++;
   }
  }
  protected override void OnRender(DrawingContext dc){
   NormalMarks=0;
   double width=ActualWidth;if(width<Start||ActualHeight<4)return;
   dc.DrawRectangle(B("#1D242E"),null,new(new(),RenderSize));
   var plan=Desk.Plan;var engine=Desk.Engine;
   if(plan==null||engine==null||range<=0)return;
   // The simulation limit can shrink without replacing the editor.
   range=Math.Min(range,Desk.MaxFrame);
   offset=Math.Min(offset,Desk.MaxFrame-range);
   int now=engine.Frame;
   if(latest!=now&&moving==null&&(now<offset||now>offset+range))offset=Math.Clamp(now-range/3,0,Math.Max(0,Desk.MaxFrame-range));
   latest=now;bounds.Clear();
   int tick=new[]{1,2,5,10,15,30,60,120,300,600,1200,3000,6000,12000,36000}.FirstOrDefault(v=>v*Pixels>64,36000);
   for(int f=(int)Math.Ceiling((double)offset/tick)*tick;f<=offset+range;f+=tick){
    double x=X(f);dc.DrawLine(PenFor(Line),new(x,Top-4),new(x,ActualHeight));
    Ink(dc,"F"+f,x+4,Top*.5,Dim,10);
   }
   if(Desk.CutUntil>0){
    double x1=Math.Max(Start,X(Desk.CutFrom)),x2=Math.Min(width,X(Desk.CutUntil));
    if(x2>x1)dc.DrawRectangle(Tint(Gold,20),null,new Rect(x1,0,x2-x1,ActualHeight));
    foreach(int edge in new[]{Desk.CutFrom,Desk.CutUntil}){
     double x=X(edge);
     if(x>=Start&&x<=width)dc.DrawLine(PenFor(Gold,1.5,225,true),new(x,0),new(x,ActualHeight));
    }
   }
   double y=Top;
   for(int lane=0;lane<4;lane++){
    double h=folded[lane]?Small:H;
    dc.DrawLine(PenFor(Line),new(0,y),new(width,y));
    bool locked=Desk.CutUntil>0&&lane<3&&(Desk.Allowed&(1<<lane))==0;
    string title=lane==3&&engine.NormalHistory.Count>0&&!Desk.ReadOnly?"普攻与结算":Names[lane];
    Ink(dc,(folded[lane]?"▸ ":"▾ ")+(locked?(lane==2?"方向":title)+" · 锁":title),7,y+h/2,locked?Dim:Colors[lane],11,true);
    if(!folded[lane]){
     dc.PushClip(new RectangleGeometry(new Rect(Start,y,width-Start,h)));
     if(lane<3&&!Desk.ReadOnly){
      var list=Track(plan,lane);
      double lastLabel=Start-1;
      var pixels=new HashSet<int>();
      Pen plain=lane>0?PenFor(Colors[lane],1,211):null;
      Brush fill=lane>0?Tint(Colors[lane],59):null;
      foreach(var (i,start,end) in Entries(list,lane,engine)){
       var a=list[i];
       string label=lane switch{
        0=>pane.Card(a["who"].I())+" · "+InputTape.Title(a["key"].Str()),
        1=>a["kind"].Str()=="stop"?"停止":(a["mode"].Str()=="dash"?"冲刺 ":"行走 ")+a["duration"]+"f",
        _=>a["kind"].Str() switch{"auto"=>"自动","target"=>"目标 "+a["target"],_=>a["angle"]+"°"+(a["turn"].D()==0?"":" → "+(a["angle"].D()+a["turn"].D()).ToString("0.#")+"°")}
       };
       double left=X(start),length=Math.Max(lane==0?9:3,(end-start)*Pixels);
       if(lane==2&&length<=4&&!pixels.Add((int)left))continue;
       if(lane==0){
        int actual=engine.Executed.GetValueOrDefault(a["sid"].Str(),start);
        if(actual>start)dc.DrawLine(PenFor(Dim,1.25,180,true),new(left,y+h/2),new(X(actual),y+h/2));
        if(a["release"]!=null)length=Math.Max(length,(a["release"].I()-start)*Pixels);
       }
       var box=new Rect(left,y+4,length,h-8);
       bool selected=Selection is {} s&&s.Lane==lane&&s.Index==i;
       string ink=lane==0?pane.Paint(a["who"].I()):Colors[lane];
       dc.DrawRoundedRectangle(selected?Tint(ink,104):fill??Tint(ink,59),selected?PenFor(White,1.6,211):plain??PenFor(ink,1,211),box,3,3);
       if(length>=39)Ink(dc,label,left+5,y+h/2,White,11,max:length-8);
       else if(left>=lastLabel){
        int n=i+1<list.Count?InputTape.At(list[i+1],engine.Executed):0;
        double room=n>start?X(n)-left-length-7:108;
        if(room>=17){
         double usedWidth=Math.Min(Math.Min(108,room),Math.Max(31,label.Length*10));
         Ink(dc,label,left+length+4,y+h/2,ink,10,max:usedWidth);
         lastLabel=left+length+usedWidth+4;
        }
       }
       string detail=lane==0&&a["key"].Str()=="attack"&&engine.Executed.TryGetValue(a["sid"].Str(),out var began)
        &&engine.NormalHistory.TryGetValue((a["who"].I(),began),out var swing)?"\n"+swing.Trace(0):"";
       bounds.Add((box,new(lane,i,start),$"F{start}  {label}{detail}\n双击编辑或拖动修改帧"));
      }
     }else if(lane==3){
      if(!Desk.ReadOnly&&engine.NormalHistory.Count>0)DrawNormals(dc,engine,y,width);
      var used=new HashSet<int>();
      void Tick(int f,string hint,string c){
       double px=X(f);if(f<offset||f>offset+range||!used.Add((int)px))return;
       double pad=NormalMarks>0?17:2;
       dc.DrawLine(PenFor(c,2,192),new(px,y+pad+(NormalMarks>0?2:6)),new(px,y+h-4));
       bounds.Add((new Rect(px-3,y+pad,7,h-pad-2),new(3,-1,f),"F"+f+"   "+hint));
      }
      foreach(var (i,f,_) in views[4].Visible(engine.EnemyActions,TapeIndex.Kind.Marker,offset,offset+range)){
       var a=engine.EnemyActions[i];Tick(f,$"敌人 #{a["slot"]}  {a["name"]} · {a["state"]}",FieldIntent.Color(a["state"].Str()));
      }
      foreach(var (i,f,_) in views[0].Visible(engine.Markers,TapeIndex.Kind.Marker,offset,offset+range)){
       var m=engine.Markers[i];Tick(f,m["text"].Str(),m["kind"].Str() is "blocked" or "interrupted" or "pause"?"#FF907A":Gold);
      }
      foreach(var (i,f,_) in views[3].Visible(engine.Hits,TapeIndex.Kind.Hit,offset,offset+range))
       Tick(f,engine.Hits[i][2].Str(),Green);
     }
     dc.Pop();
    }
    y+=h;
   }
   Ink(dc,"全览",11,Top/2);
   double line=X(moving??now);
   if(line>=Start&&line<=width){
    var color=moving!=null?Gold:Green;
    dc.DrawLine(PenFor(color,1.5),new(line,Top-2),new(line,y));
    double x=Math.Clamp(line-23,Start,Math.Max(Start,width-61));
    dc.DrawRoundedRectangle(B(color),null,new Rect(x,2,58,Top-4),3,3);
    Ink(dc,"F"+(moving??now),x+29,Top/2,Back,11,true,true);
   }
  }
 }
}
