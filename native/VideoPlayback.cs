namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  // Both lanes share the source clip clock. A shifted simulated action
  // is a separate marker and must never overwrite an observation.
  sealed record CuePoint(int Event,int Step,int Ms,int? Adjusted,string Name,bool Estimate);
  sealed class ActionStrip : FrameworkElement {
   internal CuePoint[] Points=[];
   internal double Duration=1,Now;
   internal Action<CuePoint,bool> PickPoint;
   double X(double ms)=>5+Math.Clamp(ms/Duration,0,1)*Math.Max(0,ActualWidth-10);
   internal ActionStrip(){
    Height=23;Margin=M(3,1);Cursor=Cursors.Hand;
    ToolTip="上排为录像草稿，浅蓝为估计起手。下排为校时版。点击标记跳到对应时刻。";
    System.Windows.Automation.AutomationProperties.SetName(this,"录像草稿与校时版动作时间");
    MouseLeftButtonDown+=(_,e)=>{
     var p=e.GetPosition(this);
     bool adjusted=p.Y>ActualHeight/2&&Points.Any(x=>x.Adjusted.HasValue);
     var closest=Points.Where(q=>!adjusted||q.Adjusted.HasValue)
      .MinBy(q=>Math.Abs(X(adjusted?q.Adjusted.Value:q.Ms)-p.X));
     if(closest==null)return;
     PickPoint?.Invoke(closest,adjusted);e.Handled=true;
    };
   }
   protected override void OnRender(DrawingContext dc){
    base.OnRender(dc);
    double w=ActualWidth,h=ActualHeight;
    if(w<20||h<10)return;
    dc.DrawRectangle(B(Back),null,new Rect(0,0,w,h));
    dc.DrawRectangle(B(Line),null,new Rect(5,h/2,w-10,1));
    foreach(var q in Points){
     dc.DrawRectangle(B(q.Estimate?Blue:White),null,new Rect(X(q.Ms)-.8,2,1.6,h/2-3));
     if(q.Adjusted is int value)dc.DrawRectangle(B(Green),null,new Rect(X(value)-.8,h/2+2,1.6,h/2-3));
    }
    dc.DrawRectangle(B(Gold),null,new Rect(X(Now)-1,0,2,h));
   }
  }
  readonly ActionStrip strip=new();
  internal readonly CheckBox Follow=Check("跟随",true,_=>{});
  readonly TextBlock watching=T("",Blue,12,true),predicted=T("",Green,12,true);
  FrameworkElement playback;
  bool tracking;
  internal int OnScreenStep{get;private set;}
  internal int OnSimStep{get;private set;}

  FrameworkElement Playback(){
   strip.PickPoint=(point,adjusted)=>{
    if(work!=null||closed)return;
    FollowRow(point);
    Seek(adjusted?point.Adjusted.Value:point.Ms);
   };
   Follow.ToolTip="播放时列表跟随录像中的动作。取消勾选可保留选中行，不影响下方校时对照。";
   var labels=new Grid();
   labels.ColumnDefinitions.Add(new ColumnDefinition());
   labels.ColumnDefinitions.Add(new ColumnDefinition());
   labels.Children.Add(watching);labels.Children.Add(predicted);Grid.SetColumn(predicted,1);
   playback=Col(strip,Docked(labels,right:Follow));
   playback.Visibility=Visibility.Collapsed;
   return playback;
  }
  void SetPlayback(){
   strip.Points=[];OnScreenStep=OnSimStep=0;
   playback.Visibility=Visibility.Collapsed;
   if(recordingOnly||Result?["rows"] is not Arr rows||Result?["summary"]?["video"] is not Obj v)return;
   int origin=v["startMs"].I();
   strip.Points=rows.Where(r=>r["draftStep"]!=null&&r["candidate"]!=null).Select(r=>{
    int slot=r["slot"].I(),step=r["draftStep"].I(),index=r["event"].I()-1;
    int? adjusted=r["retimed"]?["at"]==null?null:origin+(int)Math.Round((r["retimed"]["at"].I()-1)*1000d/60);
    string label=(slot>=1&&slot<=names.Length?names[slot-1]+" ":"")+Caption(Observations[index]);
    return new CuePoint(index,step,r["ms"].I(),adjusted,label,r["evidence"].Str()=="estimate");
   }).ToArray();
   if(strip.Points.Length==0)return;
   if(!opened)cursor.Maximum=Math.Max(cursor.Maximum,Math.Max(strip.Points[^1].Adjusted??0,strip.Points[^1].Ms));
   playback.Visibility=Visibility.Visible;
   AtTime(TimeMs);
  }
  void FollowRow(CuePoint point){
   if(point==null||Selected?.Index==point.Event)return;
   var item=Rows.Items.OfType<Entry>().FirstOrDefault(r=>r.Index==point.Event);
   if(item==null)return; // never defeat a user-selected evidence filter
   tracking=true;
   try{Rows.SelectedItem=item;Rows.ScrollIntoView(item);}
   finally{tracking=false;}
  }
  void AtTime(int ms){
   if(strip.Points.Length==0)return;
   strip.Duration=Math.Max(1,cursor.Maximum);
   strip.Now=ms;strip.InvalidateVisual();
   var seen=strip.Points.LastOrDefault(x=>x.Ms<=ms);
   var sim=strip.Points.LastOrDefault(x=>x.Adjusted<=ms);
   string LineFor(CuePoint item,string label,bool simulated){
    if(item==null)return label+"  —";
    return label+" "+(item.Estimate&&!simulated?"≈":"")+item.Step+"  "+item.Name;
   }
   if(seen?.Step!=OnScreenStep||sim?.Step!=OnSimStep){
    watching.Text=LineFor(seen,"画面",false);
    predicted.Text=LineFor(sim,"校时",true);
    watching.ToolTip=seen==null?"尚未到首招。":watching.Text+"  ·  "+Seconds(seen.Ms)+" 秒"+(seen.Estimate?"，起手为画面估计。":"");
    predicted.ToolTip=sim==null?"尚无对应的校时动作。":predicted.Text+"  ·  "+Seconds(sim.Adjusted.Value)+" 秒，映射至原片时钟。";
    if(playing&&Follow.IsChecked==true)FollowRow(seen);
   }
   OnScreenStep=seen?.Step??0;OnSimStep=sim?.Step??0;
  }
 }
}
