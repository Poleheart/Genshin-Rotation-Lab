namespace Rotation;

// One transform for drawing, picking, zooming and the ruler. World units are
// metres; +Y points up and angles are clockwise from +Y, like info.Point.
sealed partial class BattleMap:FrameworkElement {
 internal readonly BattlefieldSettings Options;
 internal FieldScene Scene {get;private set;}
 internal int Frame {get;private set;}
 internal FieldTrack[] VisibleObjects {get;private set;}=[];
 internal FieldAttack[] Batch {get;private set;}=[];
 internal FieldAttack Attack {get;private set;}
 internal FieldAttack[] Displayed=>Options.Solo&&Attack!=null?[Attack]:Batch;
 internal string Selected {get;private set;}
 internal string Hover {get;private set;}
 internal bool Measuring {get;private set;}
 internal Action Changed,Save,Pause;
 internal Action<Hit> Inspect;
 internal Action<string> Readout;
 internal FieldTrack Selection=>Scene?.Track(Selected,Frame);
 internal double Scale=>Options.Zoom>0?Options.Zoom:AutoView().scale;
 internal Point Center=>Options.Follow&&Scene?.Track("t0",Frame)?.At(Frame) is {} player?
   player.Center:Options.Zoom>0?new Point(Options.X,Options.Y):AutoView().center;
 Point Half=>new(ActualWidth/2,ActualHeight/2);
 Point cursor,press,startCenter;
 Point? measureA,measureB;
 MouseButton? drag;
 bool moved;
 readonly List<(Rect bounds,string id)> labels=[];
 internal double? Measurement=>measureA.HasValue&&measureB.HasValue?(measureB.Value-measureA.Value).Length:null;
 internal BattleMap(BattlefieldSettings settings){
   Options=settings;ClipToBounds=true;Focusable=true;Cursor=Cursors.Cross;
   System.Windows.Automation.AutomationProperties.SetName(this,"二维战场平面图");
   if(!double.IsFinite(settings.Zoom)||settings.Zoom is <0 or >1200||!double.IsFinite(settings.X)||!double.IsFinite(settings.Y))settings.Zoom=0;
   SizeChanged+=(_,_)=>InvalidateVisual();
   Unloaded+=(_,_)=>{if(IsMouseCaptured)ReleaseMouseCapture();};
 }
 internal void SetScene(FieldScene scene,int f){
   bool reset=!ReferenceEquals(scene,Scene);
   if(reset){Scene=scene;Selected=Hover=null;measureA=measureB=null;}
   if(reset||Frame!=f)labels.Clear();
   Frame=f;
   VisibleObjects=scene.Alive(f).Where(v=>v.Visible(Options))
     .OrderBy(v=>v.Kind switch{"field"=>0,"construct"=>1,"enemy"=>3,"player"=>4,_=>2})
     .ThenBy(v=>v.Key).ToArray();
   if(Selection==null||!Selection.Visible(Options))Selected=null;
   if(!VisibleObjects.Any(t=>t.Id==Hover))Hover=null;
   var next=Options.Attacks?scene.At(f,Options.Hold):[];
   if(reset||!next.Contains(Attack))Attack=next.FirstOrDefault(a=>a.Lands>0)??next.FirstOrDefault();
   Batch=next;
   if(IsMouseOver&&drag==null)NotifyPointer(cursor);
   InvalidateVisual();
 }
 internal void Select(string id,bool center=false){
   Selected=id;
   if(Selection is {Kind:"manifest"} mark&&Batch.FirstOrDefault(a=>a.Manifest==mark) is {} attack)Attack=attack;
   if(center&&Selection?.At(Frame) is {} q)MoveCenter(q.Center);
   InvalidateVisual();Changed?.Invoke();
 }
 internal void FocusAttack(FieldAttack a,bool fit=false){
   if(a!=null&&Batch.Contains(a)){
     Attack=a;
     if(fit)FitArea();
     InvalidateVisual();Changed?.Invoke();
   }
 }
 internal Point World(Point s)=>new(Center.X+(s.X-Half.X)/Scale,Center.Y-(s.Y-Half.Y)/Scale);
 internal Point Screen(Point w)=>new(Half.X+(w.X-Center.X)*Scale,Half.Y-(w.Y-Center.Y)*Scale);
 (Point center,double scale) AutoView(){
   var box=Scene?.Overview??new Rect(-4,-4,8,8);
   var center=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
   if(Options.Follow){
     center=Scene?.Track("t0",Frame)?.At(Frame)?.Center??center;
     // Keep zoom stable while following movement.
     return(center,Math.Max(.1,Options.Zoom>0?Options.Zoom:FitScale(box)));
   }
   return(center,FitScale(box));
 }
 double FitScale(Rect box)=>Math.Clamp(Math.Min(
   Math.Max(32,ActualWidth-106)/Math.Max(9,box.Width+1.4),
   Math.Max(24,ActualHeight-78)/Math.Max(8,box.Height+1.5)),.1,1200);
 internal void Fit(){
   Options.Follow=false;Options.Zoom=0;Options.X=Options.Y=0;
   Save?.Invoke();InvalidateVisual();Changed?.Invoke();
 }
 internal void FitArea(){
   var rect=Rect.Empty;
   foreach(var t in VisibleObjects){
     var p=t.At(Frame);rect.Union(p.Bounds);
     if(p.ShowArea(Options))rect.Union(p.Area.Bounds);
   }
   foreach(var a in Displayed){
     if(a.Selection?.View is {} view){
       foreach(var item in view.Seen){rect.Union(item.Position);rect.Union(item.Origin);}
     }else rect.Union(a.Shape.Bounds);
     if(a.Selection?.Sweep is {Swept:true} s){
       var d=a.Shape.Length+.5*a.Shape.Width;
       foreach(var p in new[]{s.Origin(0),s.Origin(1)})rect.Union(new Rect(p.X-d,p.Y-d,d*2,d*2));
     }
     foreach(var z in a.Tests)rect.Union(z.Center);
   }
   if(rect.IsEmpty){Fit();return;}
   Options.Zoom=FitScale(rect);
   MoveCenter(new(rect.Left+rect.Width/2,rect.Top+rect.Height/2));
   Changed?.Invoke();
 }
 internal string[] AreasAt(Point screen){
   if(!Options.Fields&&!Options.Threats)return [];
   Point p=World(screen);
   return VisibleObjects.Where(t=>t.At(Frame).ShowArea(Options)&&t.At(Frame).Area.Contains(p))
     .OrderBy(t=>t.At(Frame).Area.Bounds.Width).Select(t=>t.Id).ToArray();
 }
 void MoveCenter(Point p,bool save=true){
   Options.Zoom=Scale;Options.Follow=false;
   Options.X=Math.Clamp(p.X,-1e6,1e6);Options.Y=Math.Clamp(p.Y,-1e6,1e6);
   if(save)Save?.Invoke();
   InvalidateVisual();
 }
 internal void SetFollow(bool on){
   if(on){Options.Follow=true;Save?.Invoke();InvalidateVisual();}
   else MoveCenter(Center);
   Changed?.Invoke();
 }
 internal void Magnify(Point at,double factor){
   if(Options.Follow)at=Half;
   var p=World(at);Options.Zoom=Math.Clamp(Scale*factor,.1,1200);
   if(!Options.Follow)MoveCenter(Center+(p-World(at)),false);
   InvalidateVisual();Save?.Invoke();NotifyPointer(at);
 }
 internal void SetMeasure(bool on){
   Measuring=on;
   if(!on)measureA=measureB=null;
   Cursor=on?Cursors.Pen:Cursors.Cross;
   Changed?.Invoke();InvalidateVisual();
 }
 internal void Measure(Point a,Point b){
   measureA=a;measureB=b;InvalidateVisual();
 }
 internal void Clear(){
   if(IsMouseCaptured)ReleaseMouseCapture();
   SetMeasure(false);Select(null);
 }
 internal string[] PickAt(Point p){
   var named=labels.Where(l=>l.bounds.Contains(p)).Select(l=>l.id);
   var nearby=VisibleObjects.Reverse().Select(t=>(t,d:(Screen(t.At(Frame).Center)-p).Length));
   var centers=nearby.Where(a=>a.d<=13).OrderBy(a=>a.d);
   var bodies=nearby.Where(a=>a.d<=a.t.At(Frame).R*Scale+3).OrderBy(a=>a.d);
   return named.Concat(centers.Select(a=>a.t.Id)).Concat(bodies.Select(a=>a.t.Id)).Distinct().ToArray();
 }
 Point Snap(Point p){
   if(Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return World(p);
   foreach(var id in PickAt(p)){
     var at=Scene.Track(id,Frame).At(Frame).Center;
     if((Screen(at)-p).Length<=13||labels.Any(v=>v.id==id&&v.bounds.Contains(p)))return at;
   }
   return World(p);
 }
 void NotifyPointer(Point screen){
   var p=World(screen);
   string text=$"X {p.X:0.00}    Y {p.Y:0.00} m";
   if(Measurement is double d)text=$"距离 {d:0.###} m    "+text;
   else if(Hover!=null&&Scene?.Track(Hover,Frame) is {} t){
     var q=t.At(Frame);
     text=$"{Scene.Caption(t,Frame)}    X {q.X:0.###}    Y {q.Y:0.###} m";
   }
   Readout?.Invoke(text);
 }

 protected override void OnMouseWheel(MouseWheelEventArgs e){
   base.OnMouseWheel(e);Magnify(e.GetPosition(this),Math.Pow(1.18,(Preferences.Current.Flag("input.reverse")?-1:1)*e.Delta/120d));e.Handled=true;
 }
 protected override void OnMouseDown(MouseButtonEventArgs e){
   base.OnMouseDown(e);
   if(drag!=null||e.ChangedButton is not (MouseButton.Left or MouseButton.Right or MouseButton.Middle))return;
   Focus();press=cursor=e.GetPosition(this);startCenter=Center;moved=false;
   if(!CaptureMouse())return;
   drag=e.ChangedButton;
   if(drag==MouseButton.Left){
     Pause?.Invoke();
     if(Measuring)Measure(Snap(press),Snap(press));
   }else Cursor=Cursors.SizeAll;
   e.Handled=true;
 }
 protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   cursor=e.GetPosition(this);
   if(drag!=null){
     var delta=cursor-press;
     moved|=delta.Length>3;
     if(drag==MouseButton.Left&&Measuring)Measure(measureA??Snap(press),Snap(cursor));
     else if(moved)MoveCenter(startCenter+new Vector(-delta.X/Scale,delta.Y/Scale),false);
   }else{
     var id=PickAt(cursor).FirstOrDefault();
     if(id!=Hover){Hover=id;InvalidateVisual();}
     Cursor=Measuring?Cursors.Pen:Hover==null?Cursors.Cross:Cursors.Hand;
   }
   NotifyPointer(cursor);
 }
 protected override void OnMouseUp(MouseButtonEventArgs e){
   base.OnMouseUp(e);
   if(e.ChangedButton!=drag)return;
   var point=e.GetPosition(this);
   var button=drag;ReleaseMouseCapture();e.Handled=true;
   if(button==MouseButton.Left&&Measuring){
     Measure(measureA??Snap(press),Snap(point));NotifyPointer(point);
   }else if(moved){
     Save?.Invoke();Changed?.Invoke();
   }else if(button==MouseButton.Left){
     var names=PickAt(point);
     if(names.Length>0){
       if(e.ClickCount>1){
         var id=names.Contains(Selected)?Selected:names[0];
         var hit=Attack?.Tests.FirstOrDefault(t=>t.Id==id&&t.Hit>0);
         if(hit!=null&&Scene.Damage(hit) is {} h)Inspect?.Invoke(h);
         else Select(id,true);
       }else Select(names[(Array.IndexOf(names,Selected)+1)%names.Length]);
     }else{
       var match=Displayed.Where(a=>a.Selection?.View is {} view?view.Seen.Any(x=>(Screen(x.Position)-point).Length<=13):a.Shape.Contains(World(point))).ToArray();
       var areas=AreasAt(point);
       if(areas.Length>0&&(match.Length==0||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)))
         Select(areas[(Array.IndexOf(areas,Selected)+1)%areas.Length]);
       else if(match.Length>0)FocusAttack(match[(Array.IndexOf(match,Attack)+1)%match.Length]);
       else Select(null);
     }
   }else if(button==MouseButton.Right&&Measuring)SetMeasure(false);
 }
 protected override void OnLostMouseCapture(MouseEventArgs e){
   base.OnLostMouseCapture(e);drag=null;Cursor=Measuring?Cursors.Pen:Cursors.Cross;
 }
 protected override void OnMouseLeave(MouseEventArgs e){
   base.OnMouseLeave(e);Hover=null;
   if(drag==null)Readout?.Invoke("");InvalidateVisual();
 }
}
