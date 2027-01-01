namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  internal sealed partial class ReliabilityDesk {
   record TrialOption(string Label,string Status,string Max,string Count,string Total,string Edits);
   record TrialEdit(int Step,string Time,string Actor,string Original,string Offset,string Old,string New,string Diff,int Event);
   record TrialCheck(string Seed,string Baseline,string Candidate,string Status,string Delta,string Reason,int Event);
   internal J TrialCopy(J comparison,bool chain=false){
    var summary=desk.Result["summary"].Copy();
    summary["video"]["reliability"]=comparison.Copy();
    return AdviceCopy(desk.source,summary,desk.Result["rows"].AsArray(),chain?6:5);
   }
   internal Window FitWindow(bool chain=false){
    var snapshot=Result;
    var study=snapshot[chain?"sequenceTrial":"fitTrial"];
    var view=Dialog(View,chain?"连续等球对照":"估计起手微调对照",Math.Min(980,SystemParameters.WorkArea.Width-32),Math.Min(575,SystemParameters.WorkArea.Height-48));
    view.MinWidth=Math.Min(view.Width,715);view.MinHeight=Math.Min(view.Height,420);
    string name=chain?"等球版":"微调版";
    var attempts=chain?Table(("目标步","Label",160),("等球组数","Edits",78),("接招步数","Max",80),("改前完成","Total",80),
     ("改后完成","Count",80),("复算结论","Status",0)):Table(("首组选帧","Label",260),("试调步数","Edits",84),("最大时差","Max",84),("总时差","Total",84),
     ("偏移较大","Count",80),("复算结论","Status",0));
    var edits=Table(("步","Step",48),("原片 / 秒","Time",91),("角色与动作","Actor",186),("观察帧","Original",80),
     (chain?"调整原因":"起手假设","Offset",98),("原校时帧","Old",95),(name,"New",90),("距观察帧","Diff",0));
    var samples=Table(("复核种子","Seed",106),("原校时版","Baseline",110),(name,"Candidate",110),
     ("首次受阻对照","Status",132),("DPS 差","Delta",110),("受阻原因","Reason",0));
    var variants=new List<TrialOption>();
    void Option(string name,string moves,J metrics,string why){
     string Metric(string key)=>metrics?[key].Str()??"—";
     variants.Add(new(name,why,Metric("max"),Metric("warnings"),Metric("total"),moves));
    }
    bool saveable=study["canSave"].Yes();
    bool reviewed=study["holdout"] is Obj;
    int choice=study["selected"].I(-1);
    if(chain&&study["attempts"] is Arr runs){
     foreach(var a in runs){
      var membership=study["waits"] is Arr waits&&waits.Any(w=>w["step"].I()==a["step"].I());
      variants.Add(new("第 "+a["step"]+" 步 +"+a["frames"]+" 帧",membership?"已纳入复测":a["reason"]?.Str()??"单步试排",
       a["follow"]?.Str()??"—",a["after"]?.Str()??"—",a["before"]?.Str()??"—",a["count"].Str()));
     }
    }
    if(study["before"]!=null)Option("原校时版","0",study["before"],"对照基准");
    if(study["trials"] is Arr trials)
     for(int i=0;i<trials.Count;i++){
      var test=trials[i];
      Option(test["label"].Str(),test["adjusted"].Str(),test["after"],test["reason"]?.Str()??(choice==i?"选中并复测":"通过，另有更小偏移"));
     }
    attempts.ItemsSource=variants;
    var rows=desk.Result["rows"].AsArray();
    var modified=new List<TrialEdit>();
    var results=new List<TrialCheck>();
    var holdout=study["holdout"];
    if(reviewed){
     foreach(var item in study["edits"].AsArray()){
      int e=item["event"].I(),at=item["observed"].I(),shift=item["offset"].I(),output=item["to"].I();
      string why=chain?(study["waits"].AsArray().Any(w=>w["step"].I()==item["step"].I())?"等能量":"保留接招"):
       shift==0?"随校时变化":shift.ToString("+0;-0;0")+" 帧";
      modified.Add(new(item["step"].I(),Seconds(item["ms"].I()),desk.names[item["slot"].I()-1]+" · "+Caption(desk.Observations[e-1]),
       "F"+at,why,"F"+item["from"],"F"+output,
       (output-at).ToString("+0;-0;0")+" 帧",e));
     }
     static string Stop(int step)=>step==0?"完整执行":"第 "+step+" 步";
     foreach(var sample in holdout["samples"].AsArray()){
      int a=chain?sample["original"]?["step"].I()??0:sample["before"].I();
      int b=chain?sample["trial"]?["step"].I()??0:sample["after"].I();
      int earliest=a==0?b:b==0?a:Math.Min(a,b);
      int e=earliest==0?0:rows.FirstOrDefault(r=>r["draftStep"].I()==earliest)?["event"].I()??0;
      string status=a==b?(a==0?"均打完":"同一步受阻"):a==earliest?"改善":"更早受阻";
      string reason=chain?sample["original"]?["reason"].Str()??"":sample["beforeReason"].Str();
      string next=chain?sample["trial"]?["reason"].Str()??"":sample["reason"].Str();
      results.Add(new(sample["seed"].Str(),Stop(a),Stop(b),status,Signed(sample["damage"]?["delta"]),
       reason==next||next.Length==0?reason:reason.Length==0?next:reason+" → "+next,e));
     }
    }
    edits.ItemsSource=modified;
    samples.ItemsSource=results;
    var mode=Pick(reviewed?["各组首次受阻",chain?"等球明细":"微调明细","全部候选"]:["全部候选"],0,null,150);
    mode.Name="FitMode";
    var earlier=results.Where(r=>r.Status=="更早受阻").ToList();
    var watch=Check("只看更早受阻（"+earlier.Count+"）",false,on=>{
     var chosen=samples.SelectedItem as TrialCheck;
     var source=on?earlier:results;
     samples.ItemsSource=source;
     samples.SelectedItem=chosen!=null&&source.Contains(chosen)?chosen:source.FirstOrDefault();
     if(samples.SelectedItem!=null)samples.ScrollIntoView(samples.SelectedItem);
    });
    watch.Name="EarlierOnly";
    var heading=Docked(T(chain?"首批选时，新种子逐组复核":"首组选帧，固定帧号复核",White,15,true),right:Wrap(watch,mode));
    var hint=Para("",Blue);
    var summary=Para(study["text"].Str());
    var top=Block(Col(heading,summary,hint),PanelBg,12);
    var body=new Grid();body.Children.Add(samples);body.Children.Add(edits);body.Children.Add(attempts);
    int Page()=>reviewed?mode.SelectedIndex:2;
    int Mark()=>Page() switch{0=>(samples.SelectedItem as TrialCheck)?.Event??0,1=>(edits.SelectedItem as TrialEdit)?.Event??0,_=>0};
    var note=Para("");
    var jump=Btn("回看原片",()=>{
     int e=Mark();if(e<1||closed||!desk.current())return;
     view.Close();View.Close();desk.FocusEvent(e);
    });
    bool extra=chain&&reviewed&&snapshot["tested"].I() is 8 or 16&&study["tested"].I()==2*snapshot["tested"].I();
    var expand=Btn("扩至 64 组",()=>{
     if(!extra||closed||work!=null||!desk.current()||Result!=snapshot)return;
     view.Close();
     Last=Run(chain:true,expandedFrom:snapshot);
    },false,"沿用这次选定的所有帧号，首批选时组数不变。用剩余新种子核对更早受阻与完整执行，完成前保留上次结果。");
    expand.Visibility=extra?Visibility.Visible:Visibility.Collapsed;
    var save=Btn("另存试验副本…",()=>{},true);
    save.Visibility=saveable?Visibility.Visible:Visibility.Collapsed;
    void Select(){
     jump.IsEnabled=Mark()>0&&desk.current();
     hint.Text=Page() switch{
      0=>(watch.IsChecked==true?"下表已筛选，统计仍按全部复核种子。":"")+name+"减校时版。"+holdout["damage"]?["text"].Str(),
      1=>chain?"只试相同间隔至少出现两次的爆发，后续动作能回到原帧就停止顺延。":"起手假设只用于寻找可执行帧。后续动作可能跟着移动，副本采用「微调版」一列。",
      _=>chain?"逐处试算，每行显示调整前后完成整轮的样本数。等球组数只统计首次受阻且等候时长相同的样本。":"记录每个候选的最大时差、总绝对时差（帧）和偏移较大的步数。未通过复算的候选保留原因。"};
    }
    void Change(){
     samples.Visibility=Page()==0?Visibility.Visible:Visibility.Collapsed;
     watch.Visibility=Page()==0&&earlier.Count>0?Visibility.Visible:Visibility.Collapsed;
     edits.Visibility=Page()==1?Visibility.Visible:Visibility.Collapsed;
     attempts.Visibility=Page()==2?Visibility.Visible:Visibility.Collapsed;
     note.Text=Page()==0?"选中受阻样本，可回看两版较早受阻的步骤。":Page()==1?"只改副本帧号，保留原录像记录和队伍。":"选择候选仅供查看。";
     jump.Visibility=Page()==2?Visibility.Collapsed:Visibility.Visible;Select();
    }
    save.Click+=async (_,_)=>{
     if(!saveable||closed||work!=null||!desk.current()||Result!=snapshot)return;
     save.IsEnabled=false;
     using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));
     EventHandler stop=(_,_)=>cts.Cancel();
     view.Closed+=stop;
     try{
      var copy=TrialCopy(snapshot,chain);
      await Bridge("check",copy,token:cts.Token);
      if(!closed&&view.IsVisible&&desk.current()&&!cts.IsCancellationRequested&&Result==snapshot&&
       SaveAdviceFile(view,chain?"录像连续等球试验":"录像微调起手试验",copy))note.Text="试验副本已另存，录像和原排轴未改动。";
     }catch(Exception ex){note.Text=ex.Message;}
     finally{view.Closed-=stop;save.IsEnabled=true;}
    };
    watch.Click+=(_,_)=>Select();
    mode.SelectionChanged+=(_,_)=>Change();
    samples.SelectionChanged+=(_,_)=>Select();edits.SelectionChanged+=(_,_)=>Select();
    if(results.Count>0){
     samples.SelectedIndex=Math.Max(0,results.FindIndex(r=>r.Status=="更早受阻"));
     samples.Loaded+=(_,_)=>samples.ScrollIntoView(samples.SelectedItem);
    }
    if(modified.Count>0)edits.SelectedIndex=0;
    if(choice>=0)attempts.SelectedIndex=choice+(chain?0:1);
    var bottom=Block(Docked(note,right:Wrap(jump,expand,save,Btn("返回复测",view.Close))),PanelBg,10);
    view.Content=Docked(body,top,bottom);
    Change();return view;
   }
  }
 }
}
