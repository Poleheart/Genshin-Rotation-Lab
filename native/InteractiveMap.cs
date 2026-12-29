namespace Rotation;

partial class MainWin {
 abstract class TapeCanvas : FrameworkElement {
  internal readonly InteractivePane pane;
  internal InteractiveDesk Desk=>pane.desk;
  internal TapeCanvas(InteractivePane p){
   pane=p;SnapsToDevicePixels=true;Focusable=true;ClipToBounds=true;
  }
  protected static Brush Tint(string color,int opacity)=>B($"@alpha:{opacity:X2}:"+color);
  protected static Pen PenFor(string color,double width=1,int opacity=255,bool dash=false){
   Pen pen=new(Tint(color,opacity),width);if(dash)pen.DashStyle=DashStyles.Dash;pen.Freeze();return pen;
  }
  readonly Typeface regular=new(PreferenceTheme.FontStack);
  protected readonly Typeface heavy=new(new FontFamily(PreferenceTheme.FontStack),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
  protected void Ink(DrawingContext dc,string text,double x,double y,string color=Dim,double size=11,bool bold=false,bool center=false,double max=0){
   if(string.IsNullOrEmpty(text))return;
   FormattedText ft=new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,bold?heavy:regular,
    PreferenceTheme.TypeSize(size),B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
   if(max>0)ft.MaxTextWidth=Math.Max(1,max);
   dc.DrawText(ft,new(x-(center?ft.Width*.5:0),y-ft.Height*.5));
  }
  protected static void PathLine(DrawingContext dc,IList<Point> vs,Pen pen,Brush fill=null){
   if(vs.Count<2)return;
   StreamGeometry path=new();
   using(var g=path.Open()){
    g.BeginFigure(vs[0],fill!=null,fill!=null);
    for(int i=1;i<vs.Count;i++)g.LineTo(vs[i],true,false);
   }
   path.Freeze();dc.DrawGeometry(fill,pen,path);
  }
  internal static Vector Dir(double degrees){double a=degrees*Math.PI/180;return new(Math.Sin(a),Math.Cos(a));}
  internal static double Angle(Vector d)=>Math.Atan2(d.X,d.Y)*180/Math.PI;
  internal static Point Pos(J p)=>new(p?["x"].D()??0,p?["y"].D()??0);
  internal static J Body(J b)=>b?["steps"].At(0);
  protected static Vector Facing(J n)=>new(n?["dx"].D()??0,n?["dy"].D()??0);
  internal static string Why(string state)=>state switch {
   "filtered"=>"不在选取集合","other"=>"非指定目标","outside"=>"范围外","hit"=>"命中","picked"=>"已覆盖","interval"=>"同目标间隔","duplicate"=>"本束已命中",
   "limit"=>"命中上限","ignored"=>"本击忽略","excluded"=>"筛选排除","dead"=>"已退场","locked"=>"已锁定","height"=>"高度不足",
   "invulnerable"=>"不可受击","inactive"=>"未登场","miss"=>"未命中","rejected"=>"判定未通过","untargetable"=>"不可选中","unselectable"=>"不可选中",_=>state
  };
 }
 sealed partial class InputMap : TapeCanvas {
  // Only the resolved contact list can confirm a miss. Selection previews can be partial.
  internal static bool MissedEnemies(J shot){
   if(shot["hostile"].Yes()||shot["checks"] is not Arr checks)return false;
   bool known=false;
   foreach(var row in checks){
    if(row?["kind"].Str()!="enemy")continue;
    if(row["state"].Str() is not ("outside" or "dead" or "filtered" or "ignored" or "other" or
      "height" or "excluded" or "rejected" or "miss" or "inactive" or "untargetable" or "unselectable"))return false;
    known=true;
   }
   return known;
  }
  const string Floor="#161D25",GridLine="#34414F",Actor="#68DECB",Target="#F3A17E",Aim="#8FC0FF";
  Point centre=new(0,2),start,previous;
  bool pan,drag,autoFit=true;
  internal double Scale=28;
  J PlayerPose=>Body(Desk.Engine?.Head?["bodies"]?.AsArray().FirstOrDefault(b=>b["kind"].Str()=="player"));
  internal Point Player=>Pos(PlayerPose);
  internal double Bearing=>Angle(Facing(PlayerPose));
  internal Point Screen(Point v)=>new(ActualWidth*.5+(v.X-centre.X)*Scale,ActualHeight*.5-(v.Y-centre.Y)*Scale);
  internal Point World(Point v)=>new(centre.X+(v.X-ActualWidth*.5)/Scale,centre.Y-(v.Y-ActualHeight*.5)/Scale);
  internal Vector? CursorVector;
  internal InputMap(InteractivePane view):base(view){
   Cursor=Cursors.Cross;FocusVisualStyle=null;
   SizeChanged+=(_,_)=>{if(autoFit&&ActualWidth>12&&ActualHeight>12)Fit();};
   System.Windows.Automation.AutomationProperties.SetName(this,"交互排轴战场。单击定向、拖线移动、右键选中、空格录制。");
   PreviewKeyDown+=(_,e)=>pane.KeyDownOnMap(e);
   PreviewKeyUp+=(_,e)=>pane.KeyUpOnMap(e);
   LostKeyboardFocus+=(_,_)=>{if(!IsKeyboardFocusWithin)pane.Pause();Cancel();};
   LostMouseCapture+=(_,_)=>{if(pan||drag||pane.MouseHeld){pane.Pause();Cancel();}};
   MouseLeave+=(_,_)=>{if(!IsMouseCaptured)CursorVector=null;};
  }
  internal void Cancel(){
   pan=drag=false;CursorVector=null;Cursor=Cursors.Cross;
   if(IsMouseCaptured)ReleaseMouseCapture();
   InvalidateVisual();
  }
  internal void Fit(){
   autoFit=true;
   var bodies=Desk.Engine?.Head?["bodies"] as Arr;
   if(bodies==null)return;
   var bounds=new Rect(Player.X-3,Player.Y-3,6,6);
   foreach(var b in bodies){var v=Body(b);var r=Math.Max(v["r"].D(),.6);var p=Pos(v);bounds.Union(new Rect(p.X-r,p.Y-r,2*r,2*r));}
   // Only include the aim when fitting on request or opening a replay.
   // Following the expanding edge every tick would move the mouse target.
   if(CurrentSight() is {} guide){
    for(int i=0;i<=90;i++)bounds.Union(Player+Dir(guide.bearing+guide.spread*(i/90d-.5))*guide.radius);
   }
   bounds.Inflate(2.5,2.5);
   centre=new(bounds.X+bounds.Width/2,bounds.Y+bounds.Height/2);
   Scale=Math.Clamp(Math.Min(ActualWidth/bounds.Width,ActualHeight/bounds.Height),.18,52);
   InvalidateVisual();
  }
  protected override void OnMouseWheel(MouseWheelEventArgs e){
   autoFit=false;var v=e.GetPosition(this);var before=World(v);
   Scale=Math.Clamp(Scale*Math.Pow(1.15,e.Delta/120d),1.5,220);
   centre+=before-World(v);e.Handled=true;InvalidateVisual();
  }
  protected override void OnMouseDown(MouseButtonEventArgs e){
   if(Desk.Engine==null)return;
   Focus();start=previous=e.GetPosition(this);e.Handled=true;
   if(e.ChangedButton==MouseButton.Middle){pan=true;Cursor=Cursors.ScrollAll;CaptureMouse();return;}
   if(!pane.Editable)return;
   if(e.ChangedButton==MouseButton.Right){
    var pool=pane.Targets().Where(t=>(Screen(Pos(Body(t.body)))-start).Length<=Math.Max(12,(Body(t.body)["r"].D()+.08)*Scale)).ToArray();
    if(pool.Length<=1){pane.SelectTarget(pool.FirstOrDefault().slot);return;}
    pane.Pause();
    var menu=new ContextMenu();
    foreach(var t in pool){
     MenuItem option=new(){Header=pane.TargetName(t.slot,t.body)+"    "+(Pos(Body(t.body))-Player).Length.ToString("0.0")+" 米"};
     option.Click+=(_,_)=>pane.SelectTarget(t.slot);menu.Items.Add(option);
    }
    menu.PlacementTarget=this;menu.IsOpen=true;return;
   }
   if(e.ChangedButton==MouseButton.Left){
    if(Desk.Recording){pane.AttackDown();CaptureMouse();return;}
    drag=true;CaptureMouse();
   }
  }
  protected override void OnMouseMove(MouseEventArgs e){
   var at=e.GetPosition(this);
   if(pan){autoFit=false;centre+=World(previous)-World(at);previous=at;InvalidateVisual();return;}
   var world=World(at);CursorVector=world-Player;
   if(drag&&(start-at).Length>=4)CursorVector=world-World(start);
   if(Desk.Recording&&pane.IsOwner&&IsKeyboardFocused)pane.TurnMouse(CursorVector.Value);
   pane.Coordinate(world,CursorVector.Value,drag);InvalidateVisual();
  }
  protected override void OnMouseUp(MouseButtonEventArgs e){
   if(e.ChangedButton==MouseButton.Middle&&pan){Cancel();e.Handled=true;return;}
   if(e.ChangedButton!=MouseButton.Left)return;
   e.Handled=true;
   if(pane.MouseHeld){pane.AttackUp();if(IsMouseCaptured)ReleaseMouseCapture();return;}
   if(!drag)return;
   var end=e.GetPosition(this);bool move=(end-start).Length>=4;
   var direction=move?World(end)-World(start):World(end)-Player;
   Cancel();
   if(direction.Length<.001||!pane.Editable)return;
   if(move)pane.DrawWalk(direction);else pane.SetDirection(Angle(direction));
  }
  void Arrow(DrawingContext dc,Point from,Point end,string color,bool dashed=false){
   var d=end-from;if(d.Length<1)return;d.Normalize();
   var v=new Vector(-d.Y,d.X);
   dc.DrawLine(PenFor(color,1.6,235,dashed),from,end);
   PathLine(dc,[end,end-d*10+v*4,end-d*10-v*4],null,B(color));
  }
  (double radius,double bearing,double spread,bool live)? CurrentSight(){
   if(pane.LiveSight() is {} live)return (live.radius,live.bearing,live.spread,true);
   var guide=PlayerPose?["area"];
   if(guide?["kind"].Str()!="fan")return null;
   return (guide["r"].D(),Angle(Facing(guide)),guide["angle"].D(),false);
  }
  void Fan(DrawingContext dc,Point c,double radius,double from,double turn,string color,int alpha,bool dash=false){
   var points=new List<Point>{c};
   int count=Math.Clamp((int)Math.Ceiling(Math.Abs(turn)/4),1,100);
   for(int i=0;i<=count;i++){var d=Dir(from+turn*i/count);points.Add(c+new Vector(d.X,-d.Y)*radius);}
   PathLine(dc,points,PenFor(color,1,130,dash),Tint(color,alpha));
  }
  void Shape(DrawingContext dc,J r,string color,bool predicted){
   if(r?["selection"]?["view"] is J scan){
    foreach(var rec in scan["seen"] as Arr??new Arr()){
     var at=Screen(Pos(rec));
     dc.DrawLine(PenFor(color,1.3,180,true),Screen(new(rec["originX"].D(),rec["originY"].D())),at);
     dc.DrawEllipse(null,PenFor(color,1.4,235),at,12,12);
     Ink(dc,"入框 F"+rec["f"],at.X,at.Y+29,color,11,true,true);
    }
    return;
   }
   var shape=r?["shape"]??r?["area"];if(shape==null)return;
   var p=Screen(Pos(shape));var dir=Facing(shape);
   var edges=PenFor(color,1.4,212,predicted);
   var fill=Tint(color,predicted?21:40);
   var sweep=r["selection"]?["sweep"];
   if(sweep?["swept"].Yes()==true){
    double from=sweep["from"].D();
    foreach(double to in (sweep["via"] as Arr??new Arr()).Select(a=>a.D()).Append(sweep["to"].D())){
     if(Math.Abs(to-from)>.01)Fan(dc,Screen(Pos(sweep)),shape["length"].D()*Scale,from,Math.Clamp(to-from,-360,360),Aim,25,true);
     from=to;
    }
   }
   switch(shape["kind"].Str()){
    case "box":
     var off=new Vector(dir.Y,dir.X)*(shape["width"].D()*Scale*.5);var length=new Vector(dir.X,-dir.Y)*shape["length"].D()*Scale;
     PathLine(dc,[p+off,p+off+length,p-off+length,p-off],edges,fill);break;
    case "fan":
     var angle=shape["angle"].D();Fan(dc,p,shape["r"].D()*Scale,Angle(dir)-angle*.5,angle,color,35,predicted);break;
    case "circle":
     var radius=shape["r"].D()*Scale;double inner=shape["inner"].D()*Scale;
     if(inner>0&&inner<radius)dc.DrawGeometry(fill,edges,FieldIntent.Band(p,radius,inner));
     else dc.DrawEllipse(fill,edges,p,radius,radius);
     break;
   }
  }
  readonly List<Rect> reserved=[];
  readonly List<(Point p,double offset,string text,string tint)> warnings=[];
  void TargetLabel(DrawingContext dc,string text,Point anchor,string tint){
   if(string.IsNullOrEmpty(text))return;
   var ft=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,heavy,
    PreferenceTheme.TypeSize(11),B(tint),VisualTreeHelper.GetDpi(this).PixelsPerDip){
    MaxTextWidth=145,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
   var origin=new Point(anchor.X-ft.Width/2,anchor.Y-ft.Height/2);
   var box=new Rect(origin,new Size(ft.Width,ft.Height));box.Inflate(3,2);
   if(box.Left<2||box.Right>ActualWidth-2||box.Top<4||box.Bottom>ActualHeight-31)return;
   foreach(var r in reserved)if(r.IntersectsWith(box))return;
   reserved.Add(box);dc.DrawText(ft,origin);
  }
  void DrawWarnings(DrawingContext dc,double w,double h){
   if(warnings.Count==0||w<100||h<90)return;
   var bounds=new Rect(5,Desk.Preview!=null?46:22,w-10,h-(Desk.Preview!=null?80:56));
   foreach(var (p,offset,text,tint) in warnings.Take(32)){
    var ft=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,heavy,
     PreferenceTheme.TypeSize(11),B(tint),VisualTreeHelper.GetDpi(this).PixelsPerDip){
     MaxTextWidth=Math.Min(228,w-32),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
    if(!MapCaptions.Place(p,offset,new(ft.Width+14,Math.Ceiling(ft.Height)+6),bounds,reserved,out var box,out var line))continue;
    if(line is Point end){
     var dir=end-p;dir.Normalize();
     dc.DrawLine(PenFor(tint,1,135),p+dir*11,end);
    }
    dc.DrawRoundedRectangle(Tint(Floor,236),PenFor(tint,1,127),box,4,4);
    dc.DrawText(ft,new(box.X+7,box.Y+3));
   }
  }
  protected override void OnRender(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight;if(w<1||h<1)return;
   dc.DrawRectangle(B(Floor),null,new Rect(0,0,w,h));
   var origin=Screen(new());double major=Scale<5?20:Scale<14?5:Scale<24?2:1;
   var line=PenFor(GridLine,1,127);
   for(double x=origin.X%(Scale*major);x<w;x+=Scale*major)dc.DrawLine(line,new(x,0),new(x,h));
   for(double y=origin.Y%(Scale*major);y<h;y+=Scale*major)dc.DrawLine(line,new(0,y),new(w,y));
   dc.DrawLine(PenFor(GridLine,1.6),new(origin.X,0),new(origin.X,h));dc.DrawLine(PenFor(GridLine,1.6),new(0,origin.Y),new(w,origin.Y));
   BossBar=NormalBar=CueBox=RecentBox=Rect.Empty;CueText=RecentText=Recap="";
   var source=Desk.Engine;
   if(source?.Head?["bodies"] is not Arr bodies)return;
   int f=source.Frame;
   var path=source.Trail.TakeLast(1200).Select(Screen).ToList();
   PathLine(dc,path,PenFor(Actor,2,143));
   var front=bodies.FirstOrDefault(n=>n["kind"].Str()=="player");
   var hero=Screen(Player);
   warnings.Clear();reserved.Clear();
   reserved.Add(new Rect(hero.X-38,hero.Y-38,76,76));
   var selected=pane.ShownTarget;
   var currentSight=CurrentSight();
   if(front!=null&&currentSight is {} guide){
    var (radius,bearing,spread,live)=guide;
    Fan(dc,hero,radius*Scale,bearing-spread*.5,spread,Aim,30,live);
    string title=live?"蓄力预览":"瞄准";
    Ink(dc,$"{title}   {radius:0.##} 米   扇形 {spread:0.#}°",14,Desk.Preview!=null?37:18,Aim,11,true);
   }
   else if(front!=null&&Desk.Plan?["interactive"]?["sight"] is J sight){
    var activeActor=Desk.Plan["team"].At(source.Head["row"].At(0).I());
    string id=activeActor?["avatar"]?["effectIdentity"]?.Str()??activeActor?["id"].Str();
    bool mark=id=="nahida"&&sight["mark"].Str()!="";
    if(mark||id=="chasca"&&sight["volley"].Yes()){
     double spread=mark?sight["markAngle"].D(50):sight["volleyAngle"].D(60);
     double radius=mark?sight["markRadius"].D(25):sight["volleyRadius"].D(10);
     var bearing=pane.Walk==null&&pane.SketchVector is Vector sketch&&sketch.Length>.001?Angle(sketch):Angle(Facing(Body(front)));
     Fan(dc,hero,radius*Scale,bearing-spread*.5,spread,Aim,19,true);
     Ink(dc,$"瞄准辅助  {spread:0.#}°   {radius:0.#} 米",14,Desk.Preview!=null?37:18,Aim,11,true);
    }
   }
   foreach(var b in bodies){
    var s=Body(b);var screen=Screen(Pos(s));string kind=b["kind"].Str();
    if(FieldIntent.Read(s) is {Timed:true} intent){
     if(s["area"]!=null)Shape(dc,s,intent.Tint,f<intent.Strike);
     if(kind=="danger"){
      warnings.Add((screen,Math.Min(Scale*(s["area"]?["r"].D()??0)+6,Math.Min(w,h)*.3),intent.Label(f),intent.Tint));continue;
     }
     if(intent.State is "瞄准" or "已锁定"){
      var aim=Screen(new(intent.X,intent.Y));var aPen=PenFor(intent.Tint,1.2,210);
      dc.DrawLine(PenFor(intent.Tint,1.15,172,true),screen,aim);
      dc.DrawLine(aPen,aim-new Vector(6,0),aim+new Vector(6,0));
      dc.DrawLine(aPen,aim-new Vector(0,6),aim+new Vector(0,6));
      dc.DrawEllipse(null,aPen,aim,8,8);
     }
    }
    if(kind is "player" or "enemy" or "danger")continue;
    double range=s["area"]?["r"].D()??s["r"].D();
    string color=kind is "field" or "orbit"?Gold:Green;
    if(range>0)dc.DrawEllipse(Tint(color,15),PenFor(color,1,136,true),screen,range*Scale,range*Scale);
    dc.DrawRectangle(B(color),null,new Rect(screen.X-3.5,screen.Y-3.5,7,7));
    if(b["name"].Str()!=""){
     Ink(dc,b["name"].Str(),screen.X+8,screen.Y,color,10,max:108);
     reserved.Add(new Rect(screen.X-5,screen.Y-10,123,20));
    }
   }
   var active=source.Shots.TakeLast(40).Where(a=>a["f"].I()==f).ToArray();
   foreach(var a in active)Shape(dc,a,a["hostile"].Yes()?"#FF756D":MissedEnemies(a)?Gold:Green,false);
   if(Desk.Preview!=null)Shape(dc,Desk.Preview,Blue,true);
   if(pane.EnemyAt(1).At(18)?["links"] is Obj links){
    foreach(var (_,link) in links){
     if(!link["open"].Yes()||link["members"] is not Arr members)continue;
     var points=pane.Targets().Where(t=>members.Any(k=>k.Str()==pane.EnemyAt(t.slot).At(18)?["id"].Str()))
      .Select(t=>Screen(Pos(Body(t.body)))).ToList();
     PathLine(dc,points,PenFor(Gold,2,237,true));
    }
   }
   var enemies=pane.Targets().ToArray();
   // Populate all footprints before placing names. A crowded wave must
   // never cover another member's slot with a name or a repeated hit tag.
   foreach(var (_,t) in enemies){
    var p=Screen(Pos(Body(t)));
    reserved.Add(new Rect(p.X-12,p.Y-12,24,24));
   }
   DrawBossBar(dc,w,h,currentSight!=null||Desk.Plan?["interactive"]?["sight"]!=null);
   var badges=new List<Rect>();
   foreach(var (slot,t) in enemies.OrderByDescending(t=>t.slot==selected?2:Body(t.body)["primary"].Yes()?1:0)){
    var s=Body(t);var p=Screen(Pos(s));double r=Math.Max(3,Scale*s["r"].D());
    bool chosen=selected==slot,contact=source.Hits.TakeLast(32).Any(n=>n[0].I()==f&&n[5].I()==InteractivePane.Instance(t));
    string color=contact?Green:chosen?Aim:Target;
    dc.DrawEllipse(Tint(color,48),PenFor(color,1.65),p,r,r);
    if(chosen||s["primary"].Yes())dc.DrawEllipse(null,PenFor(color,1,215,!chosen),p,r+4,r+4);
    if(chosen)dc.DrawLine(PenFor(Aim,1,138,true),hero,p);
    var badge=new Rect(p.X-10,p.Y-10,20,20);
    bool numbered=!badges.Any(a=>a.IntersectsWith(badge));
    if(numbered){
     badges.Add(badge);
     dc.DrawEllipse(B("#27323F"),null,p,10,10);
     bool duck=EncounterReadout.Duck(pane.EnemyAt(slot));
     Ink(dc,duck?(slot>1?"鸭"+(slot-1):"本"):slot.ToString(),p.X,p.Y,color,duck&&slot>1?10:12,true,true);
    }
    if(numbered&&pane.EnemyAt(slot).At(18)!=null){
     string unit=EncounterReadout.Duck(pane.EnemyAt(slot))?"":t["name"].Str();
     TargetLabel(dc,unit,new Point(p.X,p.Y+Math.Max(r+14,23)),color);
    }
    if(FieldIntent.Read(s) is {Timed:true} intent)
     warnings.Add((p,Math.Min(r+8,Math.Min(w,h)*.3),intent.Label(f),intent.Tint));
    if(numbered&&(!contact||!ShowFeedback||enemies.Length<=2))
     TargetLabel(dc,contact?"命中":!BossBar.IsEmpty&&EncounterReadout.Special(pane.EnemyAt(slot))?source.Head["auras"].At(slot-1).Str():pane.TargetState(slot),new Point(p.X,p.Y-Math.Max(r+15,22)),contact?Green:White);
   }
   DrawWarnings(dc,w,h);
   foreach(var m in source.Markers.TakeLast(30).Where(m=>m["kind"].Str()=="contact"&&f-m["frame"].I()<=9))
    dc.DrawEllipse(null,PenFor(Green,1,190),Screen(Pos(m)),16,16);
   if(front!=null){
    var d=currentSight is {} preview?Dir(preview.bearing):Facing(Body(front));
    Arrow(dc,hero,hero+new Vector(d.X,-d.Y)*33,Actor);
   }
   dc.DrawEllipse(B(Actor),PenFor(Floor,2),hero,8,8);
   var candidate=pane.SketchVector??(drag?CursorVector:null);
   if(candidate is Vector v&&v.Length>.001){
    var tip=hero+new Vector(v.X,-v.Y)*Scale;Arrow(dc,hero,tip,Aim,true);
    Ink(dc,pane.Walk!=null?$"{v.Length:0.##} 米":$"{Angle(v):0.#}°",tip.X,tip.Y-12,Aim,11,true,true);
    reserved.Add(new Rect(tip.X-42,tip.Y-23,84,30));
   }
   double top=Desk.Preview!=null?48:h<210&&currentSight==null?6:31;
   if(w>90&&h>top+34){
    var bounds=new Rect(5,top,w-10,h-top-34);
    DrawFeedback(dc,source.Feedback.Visible,f,bounds,reserved);
    if(front!=null&&candidate==null&&Desk.Preview==null){
     DrawActorCue(dc,hero,f,bounds);
     DrawRecent(dc,source,bounds);
    }
   }
   DrawNormal(dc,w,h);
   double pixels=Scale*major;
   if(NormalBar.IsEmpty||NormalBar.Left>pixels+65){
    dc.DrawRectangle(Tint(Floor,215),null,new Rect(8,h-33,pixels+55,24));
    dc.DrawLine(PenFor(Dim,2),new(16,h-21),new(16+pixels,h-21));
    Ink(dc,major+" 米",23+pixels,h-21);
   }
   if(w>345&&(NormalBar.IsEmpty||NormalBar.Right<w-116))Ink(dc,"+Y  ↑    ·    +X  →",w-110,h-21);
   if(Desk.Preview!=null)Ink(dc,"虚线 · 试算判定 F"+Desk.Preview["f"],14,18,Blue,11,true);
   if(IsKeyboardFocused)dc.DrawRectangle(null,PenFor(Desk.Recording?"#FA907D":Blue,2,180),new Rect(1,1,Math.Max(0,w-2),Math.Max(0,h-2)));
  }
 }
}
