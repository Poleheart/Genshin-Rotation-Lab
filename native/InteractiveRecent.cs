namespace Rotation;

partial class MainWin {
 sealed partial class InputMap {
  internal Rect RecentBox {get;private set;}
  internal string Recap {get;private set;}="";
  static int Waiting(InteractiveDesk desk,InteractiveEngine source,int who){
   if(source.End||desk.ReadOnly||desk.Plan["cycles"].I()>1||desk.Plan["steps"] is not Arr steps)return 0;
   int waiting=0;
   // Commands enter in tape order. Earlier ones have already been answered
   // once we reach a terminal receipt. Ignore future inputs during review.
   for(int i=steps.Count-1;i>=0;i--){
    var row=steps[i];
    int at=row["at"].I();
    if(at<=0||at>source.Frame||row["key"].Str()!="attack"||row["who"].I()!=who)continue;
    string sid=row["sid"].Str();
    if(sid==""||row["times"].I(1)!=1)continue;
    if(source.FinishedNormals.Contains(sid))break;
    waiting++;
   }
   return waiting;
  }
  internal string RecentText {get;private set;}="";
  static string RecentLabel(NormalSwing s){
   if(s.Interrupted)return !s.Connected&&s.Hits>0&&s.End!="fallen"?"打断后命中":s.Finish;
   if(s.Hits>0)return s.Hits==1?"命中":$"命中 ×{s.Hits}";
   if(s.MissFrame>=0)return s.NoTarget?"无目标":"落空";
   return s.End==""?"出手":s.End=="complete"?"已收招":"已出手";
  }

  // This list follows accepted starts, not clicks. A second request can't
  // displace a hit, or make a delayed projectile appear to be a new attack.
  void DrawRecent(DrawingContext dc,InteractiveEngine source,Rect bounds){
   if(!ShowFeedback||bounds.Width<300||bounds.Height<82)return;
   int who=source.Head["row"].At(0).I();
   int skipped=source.SkippedPerActor.GetValueOrDefault(who);
   if(!source.NormalStarts.TryGetValue(who,out var starts)||(starts.Count<2&&skipped==0))return;
   int latest=source.NormalHistory[(who,starts[^1])].Latest;
   if(source.Frame-latest>240&&!Desk.Recording)return;
   double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   double font=Math.Min(16,PreferenceTheme.TypeSize(bounds.Width<490?12:13.5));
   FormattedText Label(string s,string color,bool bold=true)=>new(s,CultureInfo.InvariantCulture,
    FlowDirection.LeftToRight,bold?heavy:recentFace,font,B(color),dpi);
   double row=Math.Ceiling(font*1.84),pad=9,offset=Label("F00000",Dim).Width+pad+6;
   double stampWidth=Label("A9",White).Width;
   double width=offset+stampWidth+Label("打断后命中",White).Width+4*pad;
   string summary="";
   FormattedText caption=null;
   if(skipped>0){
    int actual=source.Head["row"].At(6).At(who).At(17)?["normal"]?["count"].I()??0;
    int pending=Waiting(Desk,source,who);
    summary=$"出手 {actual}    未出手 {skipped}"+(pending>0?$"    待定 {pending}":"");
    caption=Label(summary,Dim,false);
    width=Math.Max(width,caption.Width+pad*2);
   }
   int capacity=bounds.Width<450?3:InteractiveEngine.RecentLimit;
   double top=bounds.Top+4;
   if(!BossBar.IsEmpty&&BossBar.Left<bounds.Left+width+10)top=Math.Max(top,BossBar.Bottom+6);
   // Fix the origin while rows fill. Reserve no extra canvas or input surface.
   for(int count=Math.Min(capacity,starts.Count);count>=(caption==null?2:1);count--){
    double extra=caption==null?0:row;
    var box=new Rect(bounds.Left+5,top,width,count*row+10+extra);
    if(!bounds.Contains(box)||reserved.Any(r=>r.IntersectsWith(box)))continue;
    RecentBox=box;reserved.Add(box);
    dc.DrawRoundedRectangle(Tint(Floor,233),PenFor(GridLine,1,225),box,6,6);
    if(caption!=null){
     Recap=summary;
     dc.DrawText(caption,new Point(box.Left+pad,box.Top+3+(row-caption.Height)*.5));
     dc.DrawLine(PenFor(GridLine,1,210),new Point(box.Left+pad,box.Top+3+row),new Point(box.Right-pad,box.Top+3+row));
    }
    var messages=new List<string>(count);
    for(int k=0;k<count;k++){
     int f=starts[starts.Count-count+k];
     var s=source.NormalHistory[(who,f)];
     string text=RecentLabel(s);
     messages.Add($"F{f} {s.Stamp} {text}");
     double y=box.Top+5+extra+k*row;
     if(k==count-1)dc.DrawRoundedRectangle(Tint(s.Tint,28),null,new Rect(box.Left+4,y,width-8,row),4,4);
     void Draw(FormattedText label,double x)=>dc.DrawText(label,new Point(box.Left+x,y+(row-label.Height)*.5));
     Draw(Label("F"+f,Dim,false),pad);
     Draw(Label(s.Stamp,White),offset);
     Draw(Label(text,s.Tint),offset+stampWidth+pad);
    }
    RecentText=string.Join("\n",messages);
    return;
   }
  }
  static readonly Typeface recentFace=new("Segoe UI");
 }
}
