namespace Rotation;

sealed partial class BattleMap {
 const string Neutral="#98A8BC",Teal="#57DFC6",Paper="#171D25";
 static readonly Typeface Face=new(PreferenceTheme.FontStack);
 static readonly Typeface Bold=new(new FontFamily(PreferenceTheme.FontStack),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
 readonly List<Rect> busy=[];
 readonly List<(Point origin,string text,string tint,string id,bool bold,double offset)> tags=[];
 double dpi;
 static Brush Alpha(string color,int alpha)=>B($"@alpha:{alpha:X2}:"+color);
 static Pen Stroke(string c,double width=1,int opacity=255,bool dashed=false){
   var p=new Pen(Alpha(c,opacity),width);
   if(dashed)p.DashStyle=DashStyles.Dash;
   p.Freeze();return p;
 }
 FormattedText Label(string text,string c,double size=12,bool strong=false,double limit=0){
   var ft=new FormattedText(text??"",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
     strong?Bold:Face,PreferenceTheme.TypeSize(size),B(c),dpi){MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
   if(limit>0)ft.MaxTextWidth=limit;
   return ft;
 }
 void TextAt(DrawingContext dc,Point p,string text,string tint,double size=11,bool bold=false){
   var ft=Label(text,tint,size,bold);
   dc.DrawText(ft,new(p.X-ft.Width/2,p.Y-ft.Height/2));
 }
 static void Path(DrawingContext dc,Point[] pts,Brush fill,Pen outline,bool close=true){
   if(pts.Length==0)return;
   var path=new StreamGeometry();
   using(var c=path.Open()){
     c.BeginFigure(pts[0],fill!=null,close);
     for(int i=1;i<pts.Length;i++)c.LineTo(pts[i],true,false);
   }
   path.Freeze();dc.DrawGeometry(fill,outline,path);
 }
 static Vector Normal(double angle){
   double a=angle*Math.PI/180;
   return new(Math.Sin(a),-Math.Cos(a));
 }
 // 1, 2, 5 × 10^k metres at every zoom level.
 static double Nice(double value){
   double p=Math.Pow(10,Math.Floor(Math.Log10(value)));
   return p*(value/p<2?1:value/p<5?2:5);
 }
 void GridLines(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight,scale=Scale;
   Point o=Screen(new(0,0));
   Pen minor=Stroke("#212933"),major=Stroke("#293541");
   double majorUnit=Nice(143/scale);
   double unit=majorUnit/5,step=unit*scale;
   double SnapLine(double x)=>(Math.Round(x*dpi)+.5)/dpi;
   if(Options.Grid){
     int x0=(int)Math.Ceiling(-o.X/step),y0=(int)Math.Ceiling(-o.Y/step);
     for(int i=x0;i<=x0+Math.Ceiling(w/step);i++){
       double x=SnapLine(o.X+i*step);
       dc.DrawLine(i%5==0?major:minor,new(x,0),new(x,h));
       if(i%5==0&&x>58&&x<w-120&&h>=128)TextAt(dc,new(x,h-13),(i*unit).ToString("0.##"),"#748294",10);
     }
     for(int i=y0;i<=y0+Math.Ceiling(h/step);i++){
       double y=SnapLine(o.Y+i*step);
       dc.DrawLine(i%5==0?major:minor,new(0,y),new(w,y));
       if(i%5==0&&y>45&&y<h-58&&w>=220)TextAt(dc,new(18,y),(-i*unit).ToString("0.##"),"#748294",10);
     }
     if(o.X>0&&o.X<w)dc.DrawLine(Stroke("#538D83",1,172),new(SnapLine(o.X),0),new(SnapLine(o.X),h));
     if(o.Y>0&&o.Y<h)dc.DrawLine(Stroke("#AC6A6C",1,175),new(0,SnapLine(o.Y)),new(w,SnapLine(o.Y)));
     dc.DrawEllipse(null,Stroke("#ADB2BD",1,165),o,4,4);
   }
   if(w>175&&h>110){
     // Keep an orientation reference even after dragging the origin offscreen.
     Point origin=new(18,h-18);
     dc.DrawLine(Stroke("#EB848B",1.6),origin,origin+new Vector(20,0));
     dc.DrawLine(Stroke("#70CEAF",1.6),origin,origin-new Vector(0,20));
     TextAt(dc,new(47,h-18),"X","#EC979D",10,true);
     TextAt(dc,new(18,h-48),"Y","#78D9B9",10,true);
     dc.DrawEllipse(B("#B7C4D3"),null,origin,2.3,2.3);
     busy.Add(new Rect(0,h-59,60,59));
     var length=Nice(94/scale);
     var bar=Stroke("#B5C3D0",1.2);
     double end=w-18,start=end-length*scale;
     dc.DrawLine(bar,new(start,h-14),new(end,h-14));
     foreach(double x in new[]{start,end})dc.DrawLine(bar,new(x,h-19),new(x,h-14));
     TextAt(dc,new((start+end)/2,h-26),length.ToString("0.###")+" m","#CAD4E1",11);
     busy.Add(new Rect(start-12,h-40,w-start+12,40));
   }
 }
 void Volume(DrawingContext dc,FieldShape a,string color,bool field=false,bool chosen=true,bool past=false,bool guide=false){
   var p=Screen(a.Center);
   var r=a.R*Scale;
   bool dashed=field||past;
   var edge=Stroke(color,field?(chosen?2.1:1.4):chosen?1.9:1,field?(chosen?250:188):past?138:chosen?240:137,dashed);
   if(guide){
    edge=new Pen(Alpha(Teal,235),2){DashStyle=DashStyles.Dot,DashCap=PenLineCap.Round};edge.Freeze();
   }
   var fill=Alpha(guide?Teal:color,guide?9:field?17:past?17:chosen?39:14);
   switch(a.Kind){
    case "box":{
      var corners=a.Corners.Select(Screen).ToArray();
      Path(dc,corners,fill,edge);
      dc.DrawLine(guide?edge:Stroke(color,3,190),corners[0],corners[3]);
      break;
    }
    case "circle":
      if(a.Inner>0)dc.DrawGeometry(fill,edge,FieldIntent.Band(p,r,a.Inner*Scale));
      else if(r<30000)dc.DrawEllipse(fill,edge,p,r,r);
      else if((p-Half).Length+Half.X+Half.Y<r)dc.DrawRectangle(fill,null,new Rect(RenderSize));
      break;
    case "fan":{
      var g=new StreamGeometry();
      using(var c=g.Open()){
        c.BeginFigure(p,true,true);
        c.LineTo(p+Normal(a.Bearing-a.Angle/2)*r,true,false);
        c.ArcTo(p+Normal(a.Bearing+a.Angle/2)*r,new(r,r),0,a.Angle>180,SweepDirection.Clockwise,true,false);
      }
      g.Freeze();dc.DrawGeometry(fill,edge,g);
      break;
    }
    default:return; // targeted and set-only attacks have no radial volume
   }
   dc.DrawLine(edge,new(p.X-5,p.Y),new(p.X+5,p.Y));
   dc.DrawLine(edge,new(p.X,p.Y-5),new(p.X,p.Y+5));
 }

 void Trail(DrawingContext dc,FieldTrack t){
   var poses=t.Steps;
   string color=Scene.Tint(t,Frame);
   for(int i=t.Step(Frame);i>0&&poses[i].F>=Frame-90;i--){
     Point a=Screen(poses[i-1].Center),b=Screen(poses[i].Center);
     int alpha=185-(Frame-poses[i].F)*3/2;
     bool jump=(poses[i].Center-poses[i-1].Center).Length>.85;
     dc.DrawLine(Stroke(color,2.5,alpha,jump),a,b);
     if(jump||i==1)dc.DrawEllipse(Alpha(Paper,226),Stroke(color,1.3,alpha),a,4,4);
   }
 }
 void Body(DrawingContext dc,FieldTrack t){
   var q=t.At(Frame);var p=Screen(q.Center);
   string color=Scene.Tint(t,Frame);
   double r=q.R*Scale;
   var selected=t.Id==Selected;
   if(Options.Bodies&&q.R>0){
     int opacity=t.Kind=="enemy"?200:t.Kind=="player"?228:130;
     dc.DrawEllipse(Alpha(color,t.Kind=="enemy"?22:10),Stroke(color,selected?1.8:1.1,opacity,t.Kind is not ("enemy" or "player")),p,r,r);
   }
   if(!selected||q.R<=0||!Options.Bodies||r<20)return;
   var s=Stroke(color,1,190,true);
   var end=p+new Vector(r,0);
   dc.DrawLine(s,p,end);
   dc.DrawLine(s,new(end.X,end.Y-4),new(end.X,end.Y+4));
   if(r>72){
     var label=new Point(p.X+r*.64,p.Y-11);
     TextAt(dc,label,$"r {q.R:0.##} m",color,10);
     busy.Add(new Rect(label.X-25,label.Y-8,50,16));
   }
 }
 void Glyph(DrawingContext dc,FieldTrack t){
   if(t.Kind is "enigma" or "manifest"){EnigmaGlyph(dc,t);return;}
   var q=t.At(Frame);var p=Screen(q.Center);
   if(p.X < -16||p.Y < -16||p.X>ActualWidth+16||p.Y>ActualHeight+16)return;
   var color=Scene.Tint(t,Frame);
   double size=t.Kind switch{"enemy"=>11,"player"=>10,"field"=>8,"core" or "pickup"=>6.5,_=>8};
   bool selected=t.Id==Selected,hovered=t.Id==Hover;
   if(selected||hovered){
     dc.DrawEllipse(Alpha(White,18),Stroke(selected?White:Neutral,1.5),p,size+5,size+5);
   }
   var dark=B("#111820");
   var stroke=Stroke(color,1.7);
   Vector forward=new(q.DX,-q.DY);
   if(forward.LengthSquared>.001)forward.Normalize();
   if(Options.Facing&&(t.Kind is "enemy" or "player")&&forward.Length>0){
     double span=size+12;
     Vector side=new(-forward.Y,forward.X);
     var tip=p+forward*span;
     busy.Add(new Rect(tip.X-5,tip.Y-5,10,10));
     Path(dc,[p+forward*(span+2),p+forward*(span-6)+side*4,p+forward*(span-6)-side*4],B(color),null);
   }
   switch(t.Kind){
     case "player":{
       if(!Options.Facing||forward.Length==0)forward=new(0,-1);
       Vector side=new(-forward.Y,forward.X);
       dc.DrawEllipse(dark,Stroke(Paper,2),p,11,11);
       if(Options.Facing)
         Path(dc,[p+forward*11,p+side*8-forward*8,p-forward*4,p-side*8-forward*8],B(color),Stroke(White,1,202));
       else dc.DrawEllipse(B(color),stroke,p,7,7);
       break;
     }
     case "enemy":
       dc.DrawEllipse(dark,stroke,p,size,size);
       TextAt(dc,p,t.Key.ToString(),White,t.Key>99?9:11,true);
       break;
     case "orbit":
       dc.DrawEllipse(dark,stroke,p,size,size);
       dc.DrawEllipse(B(color),null,p,4,4);
       break;
     case "field":
       dc.DrawEllipse(dark,stroke,p,size,size);
       dc.DrawEllipse(B(color),null,p,3.2,3.2);
       break;
     case "core":{
       var leaf=new StreamGeometry();
       using(var c=leaf.Open()){
         c.BeginFigure(new(p.X,p.Y-9),true,true);
         c.BezierTo(new(p.X-10,p.Y),new(p.X-5,p.Y+6),new(p.X,p.Y+6),true,false);
         c.BezierTo(new(p.X+5,p.Y+6),new(p.X+10,p.Y),new(p.X,p.Y-9),true,false);
       }
       dc.DrawGeometry(B(color),Stroke(Paper,1.4),leaf);
       dc.DrawLine(Stroke(Paper,1.1),p+new Vector(0,5),p+new Vector(0,1));
       break;
     }
     default:{
       int sides=t.Kind is "summon" or "gadget"?6:4;
       Path(dc,Enumerable.Range(0,sides).Select(i=>p+Normal(360d*i/sides)*size).ToArray(),dark,stroke);
       dc.DrawEllipse(B(color),null,p,2.2,2.2);
       break;
     }
   }
   busy.Add(new Rect(p.X-size-4,p.Y-size-4,size*2+8,size*2+8));
   if(Options.Names||selected||hovered){
     string name=Scene.Caption(t,Frame);
     if(t.Kind=="enemy"&&q.Primary)name="主目标  "+name;
     if(q.Intent==null&&Options.Fields&&q.Area is {Kind:"circle"} z)
       name+=t.Kind=="field"?$"  ·  {z.R:0.##} m":$"  ·  范围 {z.R:0.##} m";
     if(Options.Fields&&t.Kind=="player"&&q.Area is {Kind:"fan"} sight)
       name+=$"  ·  瞄准 {sight.R:0.##} 米  {sight.Angle:0.#}°";
     if(t.Kind!="danger"||q.Intent==null)tags.Add((p,name,color,t.Id,selected||t.Kind=="player",size+8));
     if(Options.Threats&&q.Intent is {} move&&(move.Timed||t.Kind=="enemy"))
       tags.Add((p,move.Label(Frame),move.Tint,t.Id,move.Timed||selected,size+(t.Kind=="danger"?8:30)));
   }
   if(t.Kind=="enemy"&&Options.Aura){
     var enemy=Scene.Target(t.Key,Frame);var aura=enemy.At(1).Str();
     if(enemy.At(18)?["slot"]!=null&&enemy[3].D()>0)tags.Add((p,(enemy[18]["armor"].Yes()?"装甲 ":"盾量 ")+enemy[3].D().ToString("0.##"),Gold,t.Id,false,28));
     if(aura!="")tags.Add((p,aura,BattleColors.Element(Regex.Split(aura,"[ 、]")[0]),t.Id,false,22));
   }
 }
 void Sweep(DrawingContext dc,FieldAttack a){
   if(a.Selection?.View is {} view){
     foreach(var p in view.Seen){
       var start=Screen(p.Origin);var end=Screen(p.Position);
       dc.DrawLine(Stroke(a.Color,1.4,195,true),start,end);
       dc.DrawEllipse(Alpha(Paper,220),Stroke(a.Color,1.5),end,4,4);
       if(Options.Names&&a==Attack)tags.Add((end,"入框 F"+p.F,a.Color,"t"+p.Key,false,34));
     }
     return;
   }
   if(a.Selection?.Sweep is not {} s)return;
   if(s.Swept){
     // Show the trajectory of the centre line. The final volume and the
     // engine's sampled contacts remain separate, including rejected targets.
     var count=(s.Via?.Length??0)+1;
     double start=s.From;
     int i=0;
     foreach(var end in (s.Via??[]).Append(s.To)){
       double turn=end-start;
       int steps=Math.Clamp((int)Math.Ceiling(Math.Abs(turn)/3),1,240);
       var p=Screen(s.Origin((double)i/count));
       var q=Screen(s.Origin((double)(i+1)/count));
       if(Math.Abs(turn)>.01||(p-q).Length>=1){
         var pts=new Point[steps+3];pts[0]=p;pts[^1]=q;
         for(int k=0;k<=steps;k++){
           double phase=(double)k/steps;
           pts[k+1]=p+(q-p)*phase+Normal(start+turn*phase)*(Scale*a.Shape.Length);
         }
         Path(dc,pts,Alpha(Teal,a==Attack?27:14),Stroke(Teal,1,a==Attack?172:94,true));
       }
       start=end;i++;
     }
   }
   if(a!=Attack)return;
   foreach(var (key,first) in s.First){
     if(first.f>a.F)continue;
     var v=first.test.Contact;var position=Screen(v.Position);
     string tint=first.test.State=="picked"?Teal:Gold;
     dc.DrawEllipse(Alpha(Paper,238),Stroke(tint,1.5),position,4,4);
     if(Options.Names)tags.Add((position,"初触 F"+first.f,tint,"t"+key,false,32));
   }
 }
 void Relations(DrawingContext dc){
   if(Scene.Row(Frame).At(8).At(0).At(18)?["links"] is not Obj links)return;
   foreach(var (_,link) in links){
     if(!link["open"].Yes()||link["members"] is not Arr members)continue;
     var pts=VisibleObjects.Where(t=>t.Kind=="enemy"&&members.Any(m=>m.Str()==Scene.Target(t.Key,Frame).At(18)?["id"].Str()))
      .Select(t=>Screen(t.At(Frame).Center)).ToArray();
     if(pts.Length>=2)Path(dc,pts,null,Stroke(Gold,2,228,true),false);
   }
 }
 void Contacts(DrawingContext dc,FieldAttack a){
   bool prior=a.F!=Frame;
   string tint=Preferences.Current.Changed("battle.hit")?"@battle.hit":a.Color;
   foreach(var test in a.Checks){
     if(!test.Landed||test.Kind=="gadget"&&!Options.Objects)continue;
     var p=Screen(test.Center);
     var now=Scene.Track(test.Id,Frame)?.At(Frame);
     if((now==null||(Screen(now.Center)-p).Length>2)&&Options.Bodies)
       dc.DrawEllipse(null,Stroke(tint,1,151,true),p,test.R*Scale,test.R*Scale);
     // Target reticles mark contacts, never an invented single-target radius.
     double r=test.Kind=="gadget"?11:17;
     busy.Add(new Rect(p.X-r-1,p.Y-r-1,2*r+2,2*r+2));
     foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1}){
       var corner=p+new Vector(x*r,y*r);
       Path(dc,[corner-new Vector(6*x,0),corner,corner-new Vector(0,6*y)],null,Stroke(tint,2,prior?155:243),false);
     }
     if(Options.Damage&&Scene.Damage(test) is {} hit){
       string amt=PreferenceTables.Damage(hit.Damage)+(hit.Crit?" ✦":"");
       if(hit.Reaction!=""&&hit.Reaction!="—")amt=hit.Reaction+"  "+amt;
       tags.Add((p,amt,BattleColors.Reaction(hit.Reaction)??BattleColors.Element(hit.Element),test.Id,true,26));
     }
   }
 }

 void Stamp(DrawingContext dc,string text,string color,bool right=false,double max=260){
   if(max<65)return;
   var ft=Label(text,color,11.5,true,max-16);
   var box=new Rect(right?ActualWidth-ft.Width-26:10,9,ft.Width+16,24);
   dc.DrawRoundedRectangle(Alpha("#10161E",231),Stroke(color,1,93),box,5,5);
   dc.DrawText(ft,new(box.X+8,box.Y+(box.Height-ft.Height)/2));
   busy.Add(box);
 }
 // Labels may move to avoid one another, but glyphs and collision centres
 // never move. A leader is drawn for displaced labels on stacked summons.
 void DrawTags(DrawingContext dc){
   labels.Clear();
   if(ActualWidth<100||ActualHeight<72)return;
   var extents=new Rect(4,4,ActualWidth-8,ActualHeight-8);
   foreach(var tag in tags.OrderByDescending(q=>q.id==Selected||q.id==Hover).ThenByDescending(q=>q.bold).Take(42)){
     var p=tag.origin;
     if(!extents.Contains(p))continue;
     var ft=Label(tag.text,tag.tint,tag.bold?12:11,tag.bold,Math.Min(195,ActualWidth-30));
     var w=ft.Width+14;const double h=22;
     if(!MapCaptions.Place(p,tag.offset,new(w,h),extents,busy,out var box,out var line))continue;
     if(line is Point end){
       var dir=end-p;dir.Normalize();
       dc.DrawLine(Stroke(tag.tint,1,135),p+dir*11,end);
     }
     bool selected=tag.id==Selected||tag.id==Hover;
     dc.DrawRoundedRectangle(Alpha("#111821",234),Stroke(tag.tint,1,selected?210:90),box,4,4);
     dc.DrawText(ft,new(box.X+7,box.Y+(h-ft.Height)/2));
     if(tag.id!="")labels.Add((box,tag.id));
   }
 }
 // Offset short measurements away from the two icons. Long ones use the
 // centre of the segment where possible. Never move a measured endpoint.
 void Ruler(DrawingContext dc,Point a,Point b,bool manual){
   var from=Screen(a);var to=Screen(b);var delta=to-from;
   if(ActualWidth<70||ActualHeight<38||!manual&&delta.Length<.1)return;
   var normal=delta.Length>.1?new Vector(-delta.Y,delta.X):new Vector(0,-1);normal.Normalize();
   var edge=Stroke(manual?"#FFDA8A":"#CBDCF2",manual?1.7:1,222,!manual);
   if(manual||delta.Length>34){
     var margin=manual?new Vector():delta*(16/delta.Length);
     dc.DrawLine(edge,from+margin,to-margin);
     if(manual)foreach(var p in new[]{from,to})dc.DrawLine(edge,p+normal*5,p-normal*5);
   }
   var center=from+delta*.5;
   var text=Label($"{(b-a).Length:0.###} m",manual?"#FFDB8D":"#CDDCF1",11,true);
   double w=text.Width+12;
   var bounds=new Rect(4,4,ActualWidth-8,ActualHeight-8);
   foreach(Vector offset in new Vector[]{new(),new(0,-43),new(0,43),new(w/2+28,0),new(-w/2-28,0),new(0,-70),new(0,70)}){
     var r=new Rect(center.X-w/2+offset.X,center.Y-10+offset.Y,w,20);
     if(!bounds.Contains(r)||busy.Any(x=>x.IntersectsWith(r)))continue;
     if(offset.Length>0){
       var end=new Point(Math.Clamp(center.X,r.Left,r.Right),Math.Clamp(center.Y,r.Top,r.Bottom));
       var v=end-center;
       dc.DrawLine(edge,center+v*(Math.Min(16,v.Length)/v.Length),end);
     }
     dc.DrawRoundedRectangle(B("#131B24"),edge,r,3,3);
     dc.DrawText(text,new(r.X+6,r.Y+(20-text.Height)/2));
     r.Inflate(3,3);busy.Add(r);return;
   }
 }
 protected override void OnRender(DrawingContext dc){
   base.OnRender(dc);dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   var w=ActualWidth;var h=ActualHeight;
   labels.Clear();busy.Clear();tags.Clear();
   dc.DrawRectangle(B(Paper),null,new Rect(RenderSize));
   if(w<40||h<32)return;
   if(Scene==null||Scene.Version!=1||Frame>Scene.Last){
     if(Scene?.Report?["spatialWarning"]!=null){
       TextAt(dc,Half-new Vector(0,12),"当前引擎不支持二维战场",Gold,12,true);
       if(w>260)TextAt(dc,Half+new Vector(0,13),"可继续查看战斗时间轴和逐帧数据",Neutral,12);
     }else TextAt(dc,Half,Scene?.Cut!=null?"本帧超出空间记录上限":"请运行模拟以显示战场",Neutral,12);
     return;
   }
   GridLines(dc);
   foreach(var t in VisibleObjects){
     var pos=t.At(Frame);if(!pos.ShowArea(Options))continue;
     if(pos.Intent is {} cast){
       bool preview=Frame<cast.Strike;
       Volume(dc,pos.Area,cast.Tint,preview,t.Id==Selected||cast.State is "判定中" or "命中" or "仅判定");
       if(cast.Timed&&!cast.Zone&&preview){
         var at=Screen(new(cast.X,cast.Y));var src=Screen(pos.Center);
         dc.DrawLine(Stroke(cast.Tint,1.1,164,true),src,at);
         dc.DrawEllipse(null,Stroke(cast.Tint,1.5,224),at,7,7);
       }
     }else Volume(dc,pos.Area,t.Kind=="field"?Teal:Scene.Tint(t,Frame),true,t.Id==Selected,guide:t.Kind=="player");
   }
   if(Options.Fields)Relations(dc);
   foreach(var sw in Displayed)Sweep(dc,sw);
   if(!Options.Solo)foreach(var a in Batch)if(a!=Attack&&a.Selection?.View==null)Volume(dc,a.Shape,a.Color,false,false,a.F<Frame);
   if(Attack!=null&&Attack.Selection?.View==null)Volume(dc,Attack.Shape,Attack.Color,false,true,Attack.F<Frame);
   if(Options.Trails)foreach(var t in VisibleObjects)if(t.Steps.Length>1)Trail(dc,t);
   foreach(var t in VisibleObjects)Body(dc,t);
   if(h>102&&w>=170){
     int j=Scene.Active(Frame);
     double part=w>=500?w*.46:w-20;
     Stamp(dc,$"{Scene.Who(j)}   ·   {Scene.Row(Frame)[1]}",Scene.ActorColor(j),max:part);
     if(Attack is {} a&&w>=500){
       string state=a.F==Frame?"F"+Frame:"余迹 F"+a.F;
       Stamp(dc,$"{state}   {a.DisplayName}   ·   {a.Outcome}",a.Color,true,w-part-28);
     }else if(Attack is {} prior&&prior.F!=Frame&&h>=140){
       var history=Label($"余迹 F{prior.F}",Gold,11,true);
       dc.DrawText(history,new(13,38));busy.Add(new Rect(10,36,history.Width+8,history.Height+5));
     }else if(Measuring&&w>=500)Stamp(dc,"拖动测距 · Alt 取消吸附",Gold,true,w-part-28);
   }
   foreach(var t in VisibleObjects)Glyph(dc,t);
   EnigmaAfterimages(dc);
   foreach(var a in Displayed.OrderByDescending(a=>a==Attack))Contacts(dc,a);
   if(!Measuring&&Selected!=null&&Selected!="t0"&&Selection?.At(Frame) is {} q&&Scene.Track("t0",Frame)?.At(Frame) is {} origin)
     Ruler(dc,origin.Center,q.Center,false);
   if(measureA is {} x&&measureB is {} y)Ruler(dc,x,y,true);
   DrawTags(dc);
 }
}
