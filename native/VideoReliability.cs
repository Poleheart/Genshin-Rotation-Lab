namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  readonly Button reliability;
  internal sealed partial class ReliabilityDesk {
   readonly VideoDesk desk;
   internal readonly Window View;
   internal readonly DataGrid Rows=Table(("版本","Mode",74),("步","Step",50),("队员 / 动作","Actor",162),
    ("原片 / 秒","Time",92),("组数","Count",62),("首个种子","Seed",112),("首次受阻 / 校时等待","Reason",0));
   readonly ComboBox count=Pick(["8 组","16 组","32 组"],0,null,92);
   readonly TextBlock status=Para("",Blue),detail=Para(""),headline=T("校时版与顺序版",White,15,true);
   readonly Button start,cancel,visit,delay,inspect,damage,tune,fit,sequence;
   readonly ProgressBar bar=new(){Height=3,Maximum=1,Background=B(Back),Foreground=B(Green),BorderThickness=new Thickness(0)};
   bool closed;
   CancellationTokenSource work;
   internal Task Last=Task.CompletedTask;
   internal J Result;
   record Fault(string Mode,string Step,string Actor,string Time,int Count,string Seed,string Reason,int Event,string Energy,int Move);
   internal ReliabilityDesk(VideoDesk parent){
    desk=parent;
    View=Dialog(desk.View,"换种子检查掉招",Math.Min(915,SystemParameters.WorkArea.Width-32),Math.Min(535,SystemParameters.WorkArea.Height-48));
    View.MinWidth=Math.Min(742,View.Width);View.MinHeight=Math.Min(436,View.Height);
    start=Btn("开始复测",()=>Last=Run(),true);
    cancel=Btn("停止",()=>work?.Cancel());
    visit=Btn("回看这一步",Visit,true);
    delay=Btn("试延后爆发",()=>{
     if(Rows.SelectedItem is Fault f&&f.Move>0)Last=Run(f);
    },false,"只推迟这一招，后面的输入帧保持不动。按同批种子和另一批新种子分别对照，原方案不变。");
    inspect=Btn("延后对照明细…",InspectDelay);
    tune=Btn("试调估计起手",()=>Last=Run(tuning:true),false,"只改推测的起手，首组种子选帧，固定帧号再换种子验证。保留原校时版。");
    sequence=Btn("连续等球",()=>Last=Run(chain:true),false,"按首批不同步骤的缺能量记录，最多依次试四处爆发。保留动作，固定帧号，再用同样多的新种子复测。");
    fit=Btn("微调明细…",()=>{
     if(work==null&&!closed&&desk.current()&&(Result?["fitTrial"] is Obj||Result?["sequenceTrial"] is Obj))
      FitWindow(Result?["sequenceTrial"] is Obj).ShowDialog();
    });
    damage=Btn("逐组伤害…",()=>{
     if(!closed&&work==null&&desk.current()&&Result?["damage"]?["paired"].I()>0)DamageWindow().ShowDialog();
    },false,"比较相同种子下两种输入的总伤和 DPS，包含受阻样本。");
    var top=Block(Col(Docked(headline,right:Wrap(tune,sequence,fit,damage,count,start,cancel)),
     Para("固定队伍、装备、动作和战斗时长，每组只换随机种子。校时版按原定帧零缓冲执行，顺序版允许等待。每个版本每组只记第一次受阻。"),
     new ScrollViewer{Content=status,MaxHeight=86,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},bar),PanelBg,12);
    var bottom=Block(Col(new ScrollViewer{Content=detail,MaxHeight=112,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Docked(Para("相同时差至少出现两次时，可试延后一次爆发。原方案不变。"),
      right:Row(inspect,delay,visit,Btn("返回录像",View.Close)))),PanelBg,11);
    View.Content=Docked(Rows,top,bottom);
    Rows.SelectionChanged+=(_,_)=>Update();
    count.SelectionChanged+=(_,_)=>Update();
    View.Closed+=(_,_)=>{closed=true;work?.Cancel();};
    View.Loaded+=(_,_)=>{if(work==null&&Result==null)Last=Run();};
    Update();
   }
   void Visit(){
    if(work!=null||Rows.SelectedItem is not Fault f||f.Event<1||!desk.current())return;
    View.Close();desk.FocusEvent(f.Event);
   }
   void Update(){
    var idle=!closed&&work==null;
    start.IsEnabled=count.IsEnabled=idle&&desk.current();cancel.Visibility=idle?Visibility.Collapsed:Visibility.Visible;
    visit.IsEnabled=idle&&Rows.SelectedItem is Fault f&&f.Event>0&&desk.current();
    visit.Content=desk.path==null?"定位观察记录":"回看这一步";
    int move=(Rows.SelectedItem as Fault)?.Move??0;
    delay.Visibility=move>0?Visibility.Visible:Visibility.Collapsed;
    delay.Content="试延后 "+move+" 帧";
    delay.IsEnabled=idle&&move>0&&desk.current()&&Result?["tested"].I()==(8<<count.SelectedIndex);
    inspect.Visibility=Result?["trial"]?["tested"].I()>0?Visibility.Visible:Visibility.Collapsed;
    inspect.IsEnabled=idle&&desk.current();
    var video=desk.Result?["summary"]?["video"];
    tune.Visibility=video?["estimates"].I()>0&&video["retimed"]?["maxShift"].I()>0&&video["inputs"].I()==0&&
     video["restarts"].I()==0&&!desk.source["ignore"].Yes()?Visibility.Visible:Visibility.Collapsed;
    tune.IsEnabled=idle&&desk.current();
    sequence.Visibility=Result?["strict"]?["firstFailures"] is Arr failures&&failures.Any(f=>f["key"].Str()=="burst"&&
     f["energy"]?["times"]?.At(0)?["count"].I()>=2)&&video?["restarts"].I()==0&&!desk.source["ignore"].Yes()?
     Visibility.Visible:Visibility.Collapsed;
    sequence.IsEnabled=idle&&desk.current();
    fit.Visibility=Result?["fitTrial"] is Obj||Result?["sequenceTrial"] is Obj?Visibility.Visible:Visibility.Collapsed;
    fit.Content=Result?["sequenceTrial"] is Obj?"等球明细…":"微调明细…";
    fit.IsEnabled=idle&&desk.current();
    damage.IsEnabled=idle&&desk.current()&&Result?["damage"]?["paired"].I()>0;
    if(Result!=null)detail.Text=Rows.SelectedItem is Fault{Mode:"等球"} wait?wait.Energy:
     Rows.SelectedItem is Fault row&&row.Energy.Length>0?
     row.Mode+"版第 "+row.Step+" 步    "+row.Actor+"    "+row.Count+" 组首先在此受阻。\n"+row.Energy:
     Rows.SelectedItem is Fault other?other.Mode+"版    "+other.Actor+"    "+other.Count+" 组首先在此受阻。"+other.Reason:
     Result["text"].Str();
    if(Result?["trial"] is Obj test&&Rows.SelectedItem is Fault{Mode:"校时"} selected&&test["event"].I()==selected.Event){
     string Summary(J mode)=>mode["same"]["before"]+" → "+mode["same"]["after"]+" 组，新种子 "+
      mode["holdout"]["before"]+" → "+mode["holdout"]["after"]+" 组。";
     detail.Text="只延后第 "+test["step"]+" 步 "+test["frames"]+" 帧。选时样本打完 "+Summary(test)+
      (test["adjacent"] is Obj tail?"\n给相邻动作留出接招时间。选时样本打完 "+Summary(tail):"")+
      "\n点「延后对照明细」查看每组首次受阻的位置。原方案未改动。";
    }
   }
   record RunRow(string Phase,string Seed,string Base,string Single,string Next,J Before,J After,J Linked);
   void InspectDelay(){
    if(work!=null||closed||!desk.current()||Result?["trial"]?["tested"].I()<=0)return;
    DelayWindow().ShowDialog();
   }
   internal Window DelayWindow(){
    var t=Result["trial"];
    var view=Dialog(View,"爆发延后对照",Math.Min(990,SystemParameters.WorkArea.Width-32),Math.Min(625,SystemParameters.WorkArea.Height-48));
    var grid=Table(("样本","Phase",88),("种子","Seed",110),("原校时版","Base",224),("只延后爆发","Single",224),("相邻接招","Next",0));
    var list=new List<RunRow>();
    static string ResultLine(J fault)=>fault==null?"完整执行":"第 "+fault["step"]+" 步 · "+fault["reason"];
    var tail=t["adjacent"];
    foreach(var (key,phase) in new[]{("same","选时"),("holdout","新种子")}){
     int i=0;
     foreach(var r in t[key]["samples"].AsArray()){
      var linked=tail?[key]?["samples"].At(i++)?["trial"];
      list.Add(new(phase,r["seed"].Str(),ResultLine(r["original"]),ResultLine(r["trial"]),
       tail==null?"未移动相邻动作":ResultLine(linked),r["original"],r["trial"],linked));
     }
    }
    string summary="第 "+t["step"]+" 步爆发    F"+t["from"]+" → F"+t["to"]+"    ·    延后 "+t["frames"]+" 帧";
    string steps=tail?["edits"] is Arr edits?"相邻接招另外移动 "+string.Join("、",edits.Select(r=>"第 "+r["step"]+" 步 F"+r["from"]+" → F"+r["to"]))+"。":"没有可单独移动的相邻动作。";
    string Line(string label,J data){
     var baseline=data["same"];var extra=data["holdout"];
     int lost=baseline["loss"].I()+extra["loss"].I();
     return label+"    选时样本 "+baseline["before"]+" → "+baseline["after"]+" / "+baseline["tested"]+
      " 组    ·    新种子 "+extra["before"]+" → "+extra["after"]+" / "+extra["tested"]+" 组    ·    "+
      (lost>0?lost+" 组原本能完成，改后失败":data["verdict"].Str()=="improved"?"两批完整执行数都提高":"两批未同时提高，保留原时刻");
    }
    var intro=Para(t["count"]+" 组在这个间隔补足能量。"+steps+"  下表显示两批样本完整执行的组数。");
    intro.ToolTip=new TextBlock{Text=t["text"].Str(),MaxWidth=525,TextWrapping=TextWrapping.Wrap};
    var info=Col(T(summary,White,15,true),intro,Para(Line("只延后爆发",t),Blue));
    if(tail!=null)info.Children.Add(Para(Line("相邻接招",tail),Blue));
    var top=Block(new ScrollViewer{Content=info,MaxHeight=142,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},PanelBg,12);
    void Jump(int column){
     if(!desk.current()||closed||grid.SelectedItem is not RunRow row)return;
     var fault=column==0?row.Before:column==1?row.After:row.Linked;
     if(fault?["event"].I()>0){
      view.Close();View.Close();desk.FocusEvent(fault["event"].I());
     }
    }
    var original=Btn("回看原版",()=>Jump(0));
    var single=Btn("回看单招",()=>Jump(1));
    var follow=Btn("回看相邻接招",()=>Jump(2));
    follow.Visibility=tail==null?Visibility.Collapsed:Visibility.Visible;
    grid.SelectionChanged+=(_,_)=>{
     var row=grid.SelectedItem as RunRow;
     original.IsEnabled=row?.Before?["event"].I()>0;
     single.IsEnabled=row?.After?["event"].I()>0;
     follow.IsEnabled=row?.Linked?["event"].I()>0;
    };
    grid.ItemsSource=list;grid.SelectedIndex=0;
    var bottom=Block(Docked(Para("每格显示首次受阻。选中一行可回看原片。"),right:Row(original,single,follow,Btn("返回复测",view.Close))),PanelBg,10);
    view.Content=Docked(grid,top,bottom);
    return view;
   }
   internal void Render(){
    int n=Result["tested"].I();
    var list=new List<Fault>();
    foreach(var (key,title) in new[]{("strict","校时"),("queued","顺序")}){
     foreach(var fault in Result[key]["firstFailures"].AsArray()){
      int e=fault["event"].I(),slot=fault["slot"].I();
      var r=e>0?desk.Result["rows"].At(e-1):null;
      list.Add(new(title,e>0?fault["step"].Str():"—",r==null?"—":desk.names[slot-1]+" · "+Caption(desk.Observations[e-1]),
       e>0?Seconds(fault["ms"].I()):"—",fault["count"].I(),fault["firstSeed"].Str(),fault["reason"].Str(),e,
       fault["energy"]?["text"].Str()??"",key=="strict"&&fault["key"].Str()=="burst"&&
        fault["energy"]?["times"].At(0)?["count"].I()>=2?fault["energy"]["times"][0]["frames"].I():0));
     }
    }
    int failures=list.Count;
    if(Result["energyWaits"] is Arr waits)
     foreach(var w in waits){
      int e=w["event"].I(),slot=w["slot"].I();
      list.Add(new("等球",w["step"].Str(),desk.names[slot-1]+" · 爆发",Seconds(w["ms"].I()),w["missing"].I(),
       w["samples"]?.At(0)?["seed"].Str()??"—","校时等 "+w["wait"]+" 帧，原帧 "+w["missing"]+" 组能量不足",e,w["text"].Str(),0));
     }
    Rows.ItemsSource=list;
    if(list.Count>0)Rows.SelectedItem=list.FirstOrDefault(f=>f.Event==Result["trial"]?["event"].I())??list[0];
    headline.Text="校时版 "+Result["strict"]["passed"]+" / "+n+"    ·    顺序版 "+Result["queued"]["passed"]+" / "+n;
    status.Text=Result["duration"]+" 秒    "+Result["steps"]+" 个动作    起始种子 "+Result["samples"].At(0)["seed"]+
     (Result["trial"] is Obj t&&t["tested"].I()>0?"    第 "+t["step"]+" 步延后对照完成。":failures>0?"    选择一行定位第一次受阻。":"    两版均执行完整。");
    if(Result["damage"] is Obj d&&d["delta"]!=null)
     status.Text+="    顺序版平均 DPS 差 "+Signed(d["delta"])+(d["capped"].I()>0?"（含击败封顶）":"");
    if((Result["fitTrial"]??Result["sequenceTrial"]) is Obj attempt)status.Text=attempt["text"].Str()+"\n"+status.Text;
    else if(Result["suggestion"]!=null)status.Text+="\n"+Result["suggestion"].Str();
    if(list.Count>failures)status.Text+="\n等球行单列校时时的等待，组数仅计原帧能量不足，不叠加到受阻次数。";
    Update();
   }
   static bool SameSequence(J old,J updated){
    var a=old?["sequenceTrial"];var b=updated?["sequenceTrial"];
    if(a==null||b==null||b["tested"].I()!=64||!b["expanded"].Yes()||
       !J.DeepEquals(a["seed"],b["seed"])||!J.DeepEquals(a["waits"],b["waits"])||
       !J.DeepEquals(a["edits"],b["edits"])||!J.DeepEquals(a["same"],b["same"])||
       a["holdout"]?["samples"] is not Arr before||b["holdout"]?["samples"] is not Arr after||
       before.Count!=old["tested"].I()||before.Count+after.Count!=64)return false;
    return before.Count<=after.Count&&before.Select((pair,i)=>J.DeepEquals(pair,after[i])).All(same=>same);
   }
   async Task Run(Fault target=null,bool tuning=false,bool chain=false,J expandedFrom=null){
    if(work!=null||closed||!desk.current())return;
    using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));work=cts;Update();
    try{
     int n=expandedFrom?["tested"].I()??new[]{8,16,32}[count.SelectedIndex];
     status.Text=expandedFrom==null?"正在核对校时版并复算 "+n+" 组…":
      "沿用首批 "+n+" 组，复核选出的帧号后再用 "+(64-n)+" 组验证…";bar.Value=0;
     var req=desk.Request(new(desk.Observations,desk.clipCode,desk.validation,desk.validationCode,desk.validationName,
      Clock:desk.clock,ValidationClock:desk.validationClock,Totals:desk.damageTotals,Duration:desk.ReadDuration()));
     req["goal"]=expandedFrom!=null?"录像连续等球，扩至 64 组":chain?"录像连续等球":tuning?"录像试调估计起手":target==null?"录像换种子检查掉招":"录像第 "+target.Step+" 步试算等球";
     req["budget"]=n;req["seed"]=desk.Result["summary"]["seed"].Copy();
     var data=await AdviceRun(desk.source,req,cts.Token,msg=>{
      if(closed||work!=cts)return;
      string stage=msg["stage"].Str();
      int part=stage switch{"校时版与顺序版复算"=>0,"只延后一次爆发" or "试调估计起手" or "逐处试等球"=>1,"独立种子对照" or "固定微调帧复测" or "新种子整轮复核"=>2,_=>-1};
      if(part<0)return;
      int limit=Math.Max(1,msg["limit"].I(n));
      bar.Value=Math.Clamp((part+msg["done"].D()/limit)/(target==null&&!tuning&&!chain?1:3),0,1);
      status.Text=stage+"    "+msg["done"]+" / "+limit+" 组";
     });
     cts.Token.ThrowIfCancellationRequested();
     if(closed)return;
     if(!desk.current())throw new InvalidDataException("方案已改变，请重新打开录像。");
     var result=data["summary"]?["video"]?["reliability"];
     if(result==null||result["tested"].I()!=n)
      throw new InvalidDataException(result?["text"].Str()??"本轮没有完成两版对照。");
     if(chain&&result["sequenceTrial"] is not Obj)throw new InvalidDataException("本轮未返回连续等球结果。");
     if(tuning&&result["fitTrial"] is not Obj)throw new InvalidDataException("本轮未返回微调结果。");
     if(target!=null&&(result["trial"]?["tested"].I()!=2*n||result["trial"]["frames"].I()!=target.Move||
        result["trial"]["event"].I()!=target.Event))
      throw new InvalidDataException(result["trial"]?["text"].Str()??"本轮没有完成延后对照。");
     var before=desk.Result["rows"].AsArray();var after=data["rows"].AsArray();
     if(before.Count!=after.Count||before.Where((r,i)=>!J.DeepEquals(r["retimed"],after[i]["retimed"])||
        !J.DeepEquals(r["editor"],after[i]["editor"])).Any())
      throw new InvalidDataException("动作或帧号已变化，请重新复核草稿。");
     if(expandedFrom!=null&&(expandedFrom!=Result||!SameSequence(expandedFrom,result)))
      throw new InvalidDataException("扩展复测未能重现先前的帧号与逐组结果，未采用本次试验。");
     if(chain&&result["sequenceTrial"]["canSave"].Yes())TrialCopy(result,true);
     if(tuning&&result["fitTrial"]["canSave"].Yes())TrialCopy(result);
     if(expandedFrom!=null)count.SelectedIndex=n==8?0:1;
     Result=result;bar.Value=1;Render();
    }catch(Exception e){
     status.Text=(cts.IsCancellationRequested?"复测已停止。":e.Message)+(Result==null?"":"表中保留上次完整结果。");
    }finally{work=null;Update();}
   }
  }
 }
}
