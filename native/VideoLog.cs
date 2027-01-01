using Turn=Rotation.BattleVideoLog.Turn;
namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  readonly Button recent;
  internal Turn[] logTurns=[];
  void OpenLog(){
   if(work!=null||path==null||logTurns.Length==0)return;
   Pause();
   new LogViewer(this).View.ShowDialog();
  }
  // Use the uncropped source, compensating for the same symmetric matte
  // as the scan. A 672px preview has already lost the small digits.
  static BitmapSource LogCrop(BattleVideoReader.Frame f,Turn turn){
   int h=turn.Height,w=turn.Width;
   if(h<620||w>f.Width||h>f.Height||w*9<h*16-18)return null;
   int left=(f.Width-w)/2+10*h/1080,top=(f.Height-h)/2+470*h/1080;
   int cols=352*h/1080,rows=73*h/1080;
   var pixels=new int[cols*rows];
   for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
    var (r,g,b)=f.Color(left+x,top+y);
    pixels[y*cols+x]=r<<16|g<<8|b;
   }
   var picture=BitmapSource.Create(cols,rows,96,96,PixelFormats.Bgr32,null,pixels,cols*4);
   picture.Freeze();return picture;
  }
  // Proximity is a prompt to look for duplicates, not a match. In
  // particular, a reaction and the preceding attack can share a frame.
  int[] Neighbours(int ms)=>Enumerable.Range(0,Observations.Count)
   .Where(i=>Observations[i]["kind"].Str() is "hit" or "damage"&&Observations[i]["include"]?.Yes()!=false&&
    Math.Abs(Observations[i]["ms"].I()-ms)<=100)
   .OrderBy(i=>Math.Abs(Observations[i]["ms"].I()-ms)).ToArray();
  internal string RecordLog(int ms,int previous,int actor,string key,int replace){
   if(closed||work!=null||ms<0||ms>10800000||previous>=ms||actor<0||actor>=names.Length||!contactKeys.Contains(key))
    return "请核对画面、队员和招式。";
   var nearby=Neighbours(ms);
   if(replace>=0&&!nearby.Contains(replace))return "附近记录已变化，请重新核对。";
   if(nearby.Any(i=>i!=replace&&Observations[i]["ms"].I()==ms&&Observations[i]["slot"].I()==actor+1&&
      Observations[i]["key"].Str()==key))return "同一队员的这次命中已存在。";
   if(replace<0&&Observations.Count>=512)return "记录已满，请先缩短区间。";
   var next=Observations.Copy().AsArray();
   var entry=replace<0?new Obj():next[replace].AsObject();
   string note="手动核对近期出伤顺序。";
   if(replace>=0){
    if(entry["kind"].Str()=="hit"&&(entry["slot"].I()!=actor+1||entry["key"].Str()!=key))
     return "已有命中的招式不同，请另选记录。";
    note+="原记录 "+Seconds(entry["ms"].I())+" 秒。";
    next.RemoveAt(replace);
    entry.Remove("tint");entry.Remove("readings");entry.Remove("windowMs");
   }
   entry["ms"]=ms;entry["slot"]=actor+1;entry["key"]=key;entry["kind"]="hit";
   entry["source"]="manual";entry["confidence"]="medium";entry["note"]=note;
   if(previous>=0&&ms-previous<=1000)entry["windowMs"]=ms-previous;
   int index=next.TakeWhile(e=>e["ms"].I()<=ms).Count();
   next.Insert(index,entry);
   filter.SelectedIndex=0;
   Edit(next,index);
   status.Text=replace<0?"已补记首次命中，可撤销。":"已沿用原记录并修正命中时点，可撤销。";
   return null;
  }
  internal sealed class LogViewer {
   readonly VideoDesk desk;
   internal readonly Window View;
   internal readonly DataGrid Rows=Table(("序","Number",44),("秒","Time",80),("附近出伤","State",0));
   sealed record Item(int Number,Turn Turn,string Time,string State,bool Missing);
   readonly Item[] items;
   readonly CheckBox missing;
   readonly Image picture=new(){Stretch=Stretch.Uniform},before=new(){Stretch=Stretch.Uniform},after=new(){Stretch=Stretch.Uniform};
   readonly TextBlock message=Para("",Blue),clock=T("",White,14,true),prevTime=T("",Blue),nowTime=T("",Green);
   readonly Button back,forward,accept,locate;
   internal readonly ComboBox Actor,Action,Record=Pick([], -1,null,234);
   FrameAt[] frames=[];
   int[] refs=[];
   int index=-1;
   bool closing;
   CancellationTokenSource reading;
   internal Task Last=Task.CompletedTask;
   internal int Time=>index>=0?frames[index].Ms:-1;
   internal LogViewer(VideoDesk source){
    desk=source;
    View=Dialog(desk.View,"木桩 · 近期出伤顺序",Math.Min(1060,SystemParameters.WorkArea.Width-32),
     Math.Min(766,SystemParameters.WorkArea.Height-44));
    View.MinWidth=Math.Min(View.Width,766);View.MinHeight=Math.Min(View.Height,535);
    items=desk.logTurns.Select((t,n)=>{
     var neighbours=desk.Neighbours(t.Ms);
     return new Item(n+1,t,Seconds(t.Ms),neighbours.Length==0?"未记出伤":
      neighbours.Any(i=>desk.Observations[i]["kind"].Str()=="hit")?"已有命中":"待归属",neighbours.Length==0);
    }).ToArray();
    missing=Check("只看附近未记出伤",false,_=>Filter(Time<0?desk.TimeMs:Time));
    Rows.SelectionChanged+=(_,_)=>Last=Load();
    back=Btn("上一帧",()=>Walk(-1));forward=Btn("下一帧",()=>Walk(1));
    Actor=Pick(desk.names.Select((s,i)=>(i+1)+"  "+s),-1,null,148);
    Action=Pick(contactKeys.Select(Move),-1,null,117);
    accept=Btn("补记首次命中",Commit,true);
    locate=Btn("定位到原片",()=>{if(Time<0)return;int at=Time;View.Close();desk.Seek(at);});
    Actor.SelectionChanged+=(_,_)=>UpdateChoice();
    Action.SelectionChanged+=(_,_)=>UpdateChoice();
    Record.SelectionChanged+=(_,_)=>UpdateChoice();
    var left=Block(Docked(Rows,Col(T("换行画面  "+items.Length,White,15,true),missing),
     Para("检查前后 100 毫秒内已有的命中和伤害。相邻记录可能属于不同的攻击。")),PanelBg,8);
    var hints=Block(Col(Wrap(T("附近记录"),Record,T("队员"),Actor,T("招式"),Action),
     Wrap(accept,locate,Btn("关闭",View.Close)),message),PanelBg,7);
    var compare=Split(true,Block(Docked(before,prevTime),Back,5),Block(Docked(after,nowTime),Back,5),.5,154,154);
    compare.Height=Math.Min(135,Math.Max(85,View.Height*.16));
    var right=Docked(Block(picture,"#101318",2),
     Block(Col(clock,Wrap(back,forward,Btn("回到换行帧",()=>{if(Rows.SelectedItem is Item it&&frames.Length>0)ShowFrame(Closest(frames,it.Turn.Ms));}),
      T("↑ ↓ 换条　← → 逐帧",Blue))),Back,8),Col(compare,hints));
    View.Content=Split(true,left,right,277,256,417);
    View.PreviewKeyDown+=(_,e)=>{
     if(Actor.IsKeyboardFocusWithin||Action.IsKeyboardFocusWithin||Record.IsKeyboardFocusWithin)return;
     switch(e.Key){
      case Key.Left:Walk(-1);break;
      case Key.Right:Walk(1);break;
      case Key.Up:case Key.Down:
       if(Rows.Items.Count>0){
        Rows.SelectedIndex=Math.Clamp(Rows.SelectedIndex+(e.Key==Key.Up?-1:1),0,Rows.Items.Count-1);
        Rows.ScrollIntoView(Rows.SelectedItem);
       }
       break;
      case Key.Escape:View.Close();break;
      default:return;
     }
     e.Handled=true;
    };
    View.Closed+=(_,_)=>{closing=true;reading?.Cancel();frames=[];picture.Source=before.Source=after.Source=null;};
    Filter(desk.TimeMs);
   }
   void Filter(int at){
    var rows=items.Where(t=>missing.IsChecked!=true||t.Missing).ToArray();
    Rows.ItemsSource=rows;
    if(rows.Length==0){Last=Load();return;}
    Rows.SelectedItem=rows.MinBy(t=>Math.Abs(t.Turn.Ms-at));
    Rows.ScrollIntoView(Rows.SelectedItem);
   }
   async Task Load(){
    reading?.Cancel();
    picture.Source=before.Source=after.Source=null;
    frames=[];index=-1;refs=[];Record.ItemsSource=null;
    prevTime.Text=nowTime.Text="";back.IsEnabled=forward.IsEnabled=accept.IsEnabled=locate.IsEnabled=false;
    message.Text="只在确认队员和首次命中后标记。换行本身不会写入排轴。";
    if(Rows.SelectedItem is not Item entry){clock.Text="当前筛选没有记录";return;}
    using var cts=new CancellationTokenSource();
    reading=cts;
    var token=cts.Token;
    clock.Text="正在定位 "+entry.Time+" 秒…";
    try{
     await Task.Delay(65,token);
     await desk.decoder.WaitAsync(token);
     FrameAt[] result;
     try{result=await Task.Run(()=>ReadStrip(desk.path,entry.Turn.Ms,token,entry.Turn),token);}
     finally{desk.decoder.Release();}
     if(closing||token.IsCancellationRequested)return;
     frames=result;
     ShowFrame(Closest(frames,entry.Turn.Ms));
    }catch(OperationCanceledException)when(token.IsCancellationRequested){}
    catch(Exception ex){if(!closing&&!token.IsCancellationRequested)clock.Text="无法定位画面。"+ex.Message;}
    finally{if(reading==cts)reading=null;}
   }
   internal void Walk(int step){
    if(index>=0&&index+step>=0&&index+step<frames.Length)ShowFrame(index+step);
   }
   void ShowFrame(int at){
    if(closing||Rows.SelectedItem is not Item entry)return;
    index=at;
    picture.Source=frames[at].Picture;
    before.Source=at>0?frames[at-1].Log:null;after.Source=frames[at].Log;
    prevTime.Text=at>0?"上一帧　"+Seconds(frames[at-1].Ms)+" 秒":"没有上一帧";
    nowTime.Text="当前帧　"+Seconds(Time)+" 秒";
    clock.Text="第 "+entry.Number+" 条　换行 "+entry.Time+" 秒　当前画面 "+Seconds(Time)+" 秒";
    back.IsEnabled=at>0;forward.IsEnabled=at+1<frames.Length;locate.IsEnabled=true;
    refs=desk.Neighbours(Time);
    Record.ItemsSource=refs.Select(i=>{
     var e=desk.Observations[i];
     return Seconds(e["ms"].I())+" 秒　"+(e["kind"].Str()=="hit"?e["slot"]+" 号位 "+Move(e["key"].Str()):Kind(e))+
      (e["amount"]==null?"":" +"+e["amount"]);
    }).Append("另记一条首次命中").ToArray();
    Record.SelectedIndex=refs.Length==0?0:-1;
    UpdateChoice();
   }
   void UpdateChoice(){
    int n=Record.SelectedIndex;
    bool reuse=n>=0&&n<refs.Length;
    var entry=reuse?desk.Observations[refs[n]]:null;
    bool locked=entry?["kind"].Str()=="hit";
    Actor.IsEnabled=Action.IsEnabled=!locked;
    if(locked){
     int a=entry["slot"].I()-1,k=Array.IndexOf(contactKeys,entry["key"].Str());
     if(Actor.SelectedIndex!=a)Actor.SelectedIndex=a;
     if(Action.SelectedIndex!=k)Action.SelectedIndex=k;
    }
    accept.Content=reuse?"修正这条命中":"补记首次命中";
    accept.IsEnabled=index>=0&&n>=0&&Actor.SelectedIndex>=0&&Action.SelectedIndex>=0;
    message.Text=n<0&&refs.Length>0?"附近已有记录。若是同一次伤害，请选中原记录，避免重复。":
     reuse?"用当前画面修正选中记录的时点，保留原读数。可在排轴复核页撤销。":
     "请核对出伤角色和招式。只记首次命中，后台与后续伤害不必补记。";
   }
   internal void Commit(){
    if(closing||!accept.IsEnabled||Record.SelectedIndex<0||index<0)return;
    int n=Record.SelectedIndex;
    var error=desk.RecordLog(Time,index>0?frames[index-1].Ms:-1,Actor.SelectedIndex,contactKeys[Action.SelectedIndex],n<refs.Length?refs[n]:-1);
    if(error!=null){message.Text=error;return;}
    View.Close();
   }
  }
 }
}
