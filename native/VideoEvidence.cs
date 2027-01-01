namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  // Decode only the small neighbourhood of each anchor. Keep timestamps
  // in presentation order, including for two different source frame rates.
  sealed record FrameAt(int Ms,BitmapSource Picture,BitmapSource Log=null);
  static FrameAt[] ReadStrip(string file,int ms,CancellationToken token,BattleVideoLog.Turn? turn=null){
   var strip=new List<FrameAt>();
   BattleVideoReader.Read(file,Math.Max(0,ms-260),Math.Min(10800000,ms+261),1,f=>{
    token.ThrowIfCancellationRequested();
    if(strip.Count>0&&f.Ms<=strip[^1].Ms)return;
    strip.Add(new(f.Ms,Snapshot(f,672),turn.HasValue?LogCrop(f,turn.Value):null));
   },token,null,72);
   return strip.ToArray();
  }
  static int Closest(FrameAt[] frames,int at){
   if(frames.Length==0)throw new InvalidDataException("该区间没有可预览的画面。");
   int index=Array.FindIndex(frames,f=>f.Ms>=at);
   if(index<0)return frames.Length-1;
   if(index>0&&at-frames[index-1].Ms<frames[index].Ms-at)index--;
   return index;
  }
  int shownMs=-1,pendingStep;
  bool stepping;
  FrameAt[] neighbourhood=[];
  internal void Step(int by){
   if(path==null){Seek(cursor.Value+by*1000d/60);return;}
   if(stepping){pendingStep=Math.Clamp(pendingStep+by,-120,120);return;}
   Pause();
   pendingStep=by;
   PreviewTask=WalkFrames();
  }
  async Task WalkFrames(){
   using var cts=new CancellationTokenSource();video=cts;
   var token=cts.Token;
   var file=path;
   stepping=true;
   try{
    int at=shownMs>=0?shownMs:TimeMs;
    while(!closed&&pendingStep!=0&&video==cts){
     int by=Math.Sign(pendingStep);
     int i=Array.FindIndex(neighbourhood,f=>f.Ms==at);
     if(i<0||i+by<0||i+by>=neighbourhood.Length){
      await decoder.WaitAsync(token);
      FrameAt[] updated;
      try{updated=await Task.Run(()=>ReadStrip(file,at,token),token);}
      finally{decoder.Release();}
      if(closed||video!=cts||pendingStep==0)return;
      by=Math.Sign(pendingStep);
      neighbourhood=updated;
      i=Closest(neighbourhood,at);
     }
     if(i+by<0||i+by>=neighbourhood.Length){
      stamp.ToolTip="这一侧没有更多相邻画面。";return;
     }
     var frame=neighbourhood[i+by];
     pendingStep-=by;
     pausedUpdate=true;
     try{
      shownMs=at=frame.Ms;cursor.Value=at;
      player.Opacity=1;player.Source=frame.Picture;preview.Visibility=Visibility.Collapsed;
      stamp.ToolTip="原片画面时间 "+Seconds(at)+" 秒";
     }finally{pausedUpdate=false;}
    }
   }catch(Exception ex){
    if(!closed&&video==cts&&!token.IsCancellationRequested)status.Text="无法逐帧查看。"+ex.Message;
   }finally{if(video==cts){video=null;stepping=false;pendingStep=0;}}
  }
  internal sealed class EvidenceViewer {
   sealed class Strip(string file,string caption) {
    readonly Image image=new(){Stretch=Stretch.Uniform};
    readonly TextBlock stamp=T("",Blue,13,true);
    readonly TextBlock context=Para("");
    FrameAt[] frames=[];
    int target,index;
    internal int Time=>frames.Length<1?-1:frames[index].Ms;
    internal UIElement Pane()=>Block(Docked(Block(image,"#101318",2),
     Col(T(caption,White,14,true),Para(Path.GetFileName(file)),stamp),context),PanelBg,9);
    internal void Clear(){
     frames=[];image.Source=null;stamp.Text="读取中…";context.Text="";
    }
    internal FrameAt[] Read(int ms,CancellationToken token)=>ReadStrip(file,ms,token);
    internal void Show(FrameAt[] values,J interval,int at){
     frames=values;target=at;
     index=Closest(frames,at);
     context.Text=Seconds(interval["fromMs"].I())+" → "+Seconds(interval["toMs"].I())+" 秒    ·    间隔 "+interval["observed"]+" 帧";
     Move(0);
    }
    internal bool Can(int step)=>frames.Length>0&&index+step>=0&&index+step<frames.Length;
    internal void Move(int step){
     if(!Can(step))return;
     index+=step;
     image.Source=frames[index].Picture;
     int diff=Time-target;
     stamp.Text="画面 "+Seconds(Time)+" 秒    ·    "+(diff==0?"观察时刻":(diff>0?"+":"")+diff+" 毫秒");
    }
   }
   readonly Strip main,other;
   readonly J point;
   readonly Arr samples;
   readonly Button previous,next;
   readonly TextBlock info=Para("",Blue);
   readonly ComboBox sample;
   internal readonly Window View;
   internal Task Last=Task.CompletedTask;
   internal int PrimaryMs=>main.Time;
   internal int ValidationMs=>other.Time;
   CancellationTokenSource work;
   bool endpoint=true,closed;
   internal EvidenceViewer(Window parent,string left,string right,J value,Arr matches,string member){
    point=value;samples=matches;
    main=new(left,"主录像");other=new(right,"复验录像");
    View=Dialog(parent,"对照录像证据",Math.Min(1314,SystemParameters.WorkArea.Width-36),Math.Min(652,SystemParameters.WorkArea.Height-52));
    View.MinWidth=Math.Min(750,View.Width);View.MinHeight=Math.Min(425,View.Height);
    previous=Btn("上一帧",()=>Move(-1));next=Btn("下一帧",()=>Move(1));
    sample=Pick(samples.Select((q,i)=>"复验 "+(i+1)+"  ·  "+Seconds(q["fromMs"].I())+" 秒"),0,null,175);
    sample.SelectionChanged+=(_,_)=>Last=Load(endpoint);
    var top=Block(Col(T(member+"    "+point["label"]+"    ·    "+point["clock"],White,15,true),
      Wrap(sample,Btn("对齐起点",()=>Last=Load(false)),Btn("对齐终点",()=>Last=Load(true)),previous,next),
      info),Back,9);
    var bottom=Block(Docked(Para("左右各按原片移动一帧。帧率不同或有丢帧时，两边经过的毫秒数可能不同。上下键切换起止，左右键逐帧查看。"),right:Btn("返回校准",View.Close)),PanelBg,9);
    View.Content=Docked(Split(true,main.Pane(),other.Pane(),.5,260,260),top,bottom);
    View.PreviewKeyDown+=(_,e)=>{
     if(sample.IsKeyboardFocusWithin)return;
     switch(e.Key){
      case Key.Left:Move(-1);break;
      case Key.Right:Move(1);break;
      case Key.Up:Last=Load(false);break;
      case Key.Down:Last=Load(true);break;
      case Key.Escape:View.Close();break;
      default:return;
     }
     e.Handled=true;
    };
    View.Closed+=(_,_)=>{closed=true;work?.Cancel();main.Clear();other.Clear();};
    Last=Load(true);
   }
   void Move(int step){
    if(closed||work!=null||!main.Can(step)||!other.Can(step))return;
    main.Move(step);other.Move(step);
    previous.IsEnabled=main.Can(-1)&&other.Can(-1);next.IsEnabled=main.Can(1)&&other.Can(1);
   }
   async Task Load(bool end){
    if(closed||sample.SelectedIndex<0)return;
    work?.Cancel();endpoint=end;
    using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(30));work=cts;
    var token=cts.Token;
    string field=end?"toMs":"fromMs";
    var check=samples[sample.SelectedIndex];
    int a=point[field].I(),b=check[field].I();
    info.Text="正在按录像时间戳读取…";
    main.Clear();other.Clear();previous.IsEnabled=next.IsEnabled=false;
    try{
     await Task.Delay(55,token);
     var frames=await Task.WhenAll(Task.Run(()=>main.Read(a,token),token),Task.Run(()=>other.Read(b,token),token));
     if(closed||cts!=work)return;
     main.Show(frames[0],point,a);other.Show(frames[1],check,b);
     info.Text=(end?"按终点对齐":"按起点对齐")+"    ·    主录像 "+point["observed"]+" 帧，复验 "+check["observed"]+" 帧。画面先后只表示可见时刻。";
    }catch(Exception ex){
     if(closed||cts!=work)return;
     main.Clear();other.Clear();info.Text=token.IsCancellationRequested?"本次读取超时，可重新对齐。":ex.Message;
    }finally{
     if(work==cts){work=null;Move(0);}
    }
   }
  }
 }
}
