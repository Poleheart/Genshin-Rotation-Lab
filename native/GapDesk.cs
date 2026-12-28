namespace Rotation;

partial class MainWin {
 bool CanTryGaps=>!busy&&result?["why"]?["aligned"].Yes()==true&&decisionRevision==planRevision&&!dirty&&
  !plan["custom"].Yes()&&!InputTape.Enabled(plan);
 bool IsGap(J action){
  if(action==null||action["after"].Yes()||action["start"]==null||action["key"].Str() is "wait" or "returnpos")return false;
  var spot=GapSpot.Read(action);
  return spot.Index>=0&&spot.Index<Steps.Count&&Steps[spot.Index]["key"].Str()!="returnpos"&&
   (action["blocked"].I()>0||GapWait(plan,spot)>0);
 }
 J GapAt(int step)=>!CanTryGaps?null:CurrentDecisions().Actions
  .Where(a=>IsGap(a)&&(step<0||a["index"].I()==step||a["index"].I()==step+1&&Steps.At(step)?["key"].Str()=="wait"))
  .OrderByDescending(a=>a["blocked"].I()).FirstOrDefault();
 bool OpenGapDesk(Window owner,J request){
  if(!FinishWorkspaceInput()||!CanTryGaps||!IsGap(request)||!CurrentDecisions().Actions.Contains(request)){
   status.Text="当前方案没有相应的等待记录，请先重新模拟。";return false;
  }
  var desk=new GapDesk(this,owner,request);
  desk.View.ShowDialog();return desk.Applied;
 }

 sealed class GapDesk {
  readonly MainWin w;
  readonly long revision,document,report;
  readonly string before;
  readonly J source;
  readonly J[] anchors;
  readonly ComboBox point;
  readonly TextBlock heading=T("",Blue,15,true),outcome=Para("",White),status=Para("");
  readonly Border detail=new(){Margin=M(9,6)};
  readonly ProgressBar meter=new(){Minimum=0,Maximum=1,Height=3,Foreground=B(Green),Background=B(Back)};
  internal readonly Window View;
  internal readonly NumericField Samples,Seed,Allowance;
  internal readonly DataGrid Rows=Table(("调整方式","Name",162),("平均秒伤","Dps",102),("变化","Percent",84),
   ("本步等待","Wait",96),("整轴省帧","Freed",86),("最大推迟","Shift",86),("判定","Verdict",0));
  internal readonly Button Try,Apply,Stop,Export;
  internal Task Last=Task.CompletedTask;
  internal GapReport Study;
  internal bool Applied;
  internal string Failure="";
  CancellationTokenSource run;
  bool closed;
  int count=3,tolerance;
  long seed;
  J Anchor=>anchors[Math.Clamp(point.SelectedIndex,0,anchors.Length-1)];
  GapSpot Selected=>GapSpot.Read(Anchor);
  GapCandidate Candidate=>(Rows.SelectedItem as Line)?.Trial;
  bool Fresh=>w.planDocument==document&&w.planRevision==revision&&w.reportRevision==report&&w.CanTryGaps&&
   w.previous==before&&w.plan.ToJsonString()==before;
  internal record Line(GapCandidate Trial,string Name,string Dps,string Percent,string Wait,string Freed,string Shift,string Verdict);
  internal GapDesk(MainWin root,Window parent,J request){
   w=root;source=w.plan.Copy();before=source.ToJsonString();revision=w.planRevision;document=w.planDocument;report=w.reportRevision;
   seed=(long)source["fixedSeed"].D(7741);
   if(seed<=0||seed>uint.MaxValue)seed=7741;
   View=Dialog(parent,"试排空档",1080,743);View.MinWidth=545;View.MinHeight=470;
   anchors=w.CurrentDecisions().Actions.Where(w.IsGap).ToArray();
   string Label(J a){
    int wait=w.GapWait(source,GapSpot.Read(a));
    return DecisionIndex.Step(a)+"   "+w.CurrentDecisions().Owner(a)+" · "+DecisionIndex.Title(a)+"    F"+a["start"]+
      "    等待 "+a["blocked"]+" 帧"+(wait>0?"    前置等待 "+wait+" 帧":"");
   }
   point=Pick(anchors.Select(Label),Math.Max(0,Array.IndexOf(anchors,request)));
   point.ToolTip="选择实际发起的某一轮、某一次动作。同一步的排轴修改会作用于全部循环。";
   point.SelectionChanged+=(_,_)=>Reset();
   Samples=new("3",1,GapSampleLimit,true,value=>{count=int.Parse(value);Reset();},80){ToolTip="每组用同一个种子分别运行原轴与各候选。"};
   Seed=new(seed.ToString(),1,uint.MaxValue,true,value=>{seed=long.Parse(value);Reset();},128){ToolTip="只用于本次配对复测，不更改原方案的种子。"};
   Allowance=new("0",0,GapToleranceLimit,true,value=>{tolerance=int.Parse(value);ShowResults();},83){ToolTip="任意一轮的原动作最多可晚多少帧。输入 0 时保住原动作起手。改这里无需重跑。"};
   Try=Btn("开始试排",()=>Start(false),false,"F5   在副本运行，不改变主方案。");
   Stop=Btn("停止",()=>run?.Cancel());
   Apply=Btn("采用并模拟",()=>Start(true),true,"先重跑一遍当前设置，成功后一次写回排轴。按 Ctrl + Z 撤销。");
   Rows.CanUserSortColumns=false;
   Rows.CanUserReorderColumns=false;
   double[] minimum=[136,94,76,74,78,78,130];
   for(int i=0;i<minimum.Length;i++)Rows.Columns[i].MinWidth=minimum[i];
   Rows.Columns[6].Width=new DataGridLength(1,DataGridLengthUnitType.Star);
   Rows.SelectionChanged+=(_,_)=>Details();
   Rows.LoadingRow+=(_,e)=>{
    if(e.Row.Item is Line l){
     e.Row.Foreground=B(l.Trial==null?Blue:l.Trial==Study?.Best(tolerance)?Green:!l.Trial.Fits(tolerance)?Dim:White);
     e.Row.ToolTip=l.Trial?.Failure is {Length:>0} err?err:l.Verdict;
    }
   };
   var fields=Wrap(Row(T("配对组数",Dim,12),Samples),Row(T("起始种子",Dim,12),Seed),Row(T("允许推迟",Dim,12),Allowance,T("帧",Dim,12)),Try,Stop);
   var header=Block(Col(Docked(point,left:heading),fields,outcome,meter),Bar,8);
   var body=Split(false,Rows,Block(Scroll(detail),Back,0),.46,111,100);
   var close=Btn("返回",()=>View.Close());
   Export=Btn("导出复盘",Save,false,"Ctrl + S    导出所有候选的匿名离线报告。不会采用改动。");
   var foot=Block(Docked(status,right:Row(Export,close,Apply)),Bar,7);
   status.MaxHeight=60;
   View.Content=Docked(body,header,foot);
   Rows.SizeChanged+=(_,_)=>{
    double width=Rows.ActualWidth;
    if(width<1)return;
    Rows.Columns[4].Visibility=width>=810?Visibility.Visible:Visibility.Collapsed;
    Rows.Columns[5].Visibility=width>=725?Visibility.Visible:Visibility.Collapsed;
    Rows.Columns[3].Visibility=width>=634?Visibility.Visible:Visibility.Collapsed;
    double[] widths=[width>=725?162:138,width>=725?102:94,84,96,86,86];
    for(int i=0;i<widths.Length;i++)if(Rows.Columns[i].Visibility==Visibility.Visible)
     PreferenceTables.ApplyWidth(Rows,Rows.Columns[i],new DataGridLength(widths[i]));
    Rows.Columns[6].Width=new DataGridLength(1,DataGridLengthUnitType.Star);
   };
   View.PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){Save();e.Handled=true;return;}
    if(e.Key==Key.Escape&&!(Samples.Interacting||Seed.Interacting||Allowance.Interacting)){
     if(run!=null)run.Cancel();else View.Close();e.Handled=true;
    }else if(e.Key==Key.F5&&run==null){Start(false);e.Handled=true;}
   };
   View.Closed+=(_,_)=>{closed=true;run?.Cancel();};
   Reset();
  }
  static string Pct(double before,double delta)=>before<=0?"—":(delta/before*100).ToString("+0.00;-0.00;0.00",CultureInfo.InvariantCulture)+"%";
  static string Signed(double d)=>d.ToString("+0.#;-0.#;0",CultureInfo.InvariantCulture);
  static string Frame(int f)=>f<0?"未起手":"F"+f;
  static string Span(IEnumerable<double> values,int digits=1){
   var range=values.ToArray();
   return range.Min()==range.Max()?F(range[0],digits):F(range.Min(),digits)+" – "+F(range.Max(),digits);
  }
  void Reset(){
   if(run!=null||closed)return;
   Study=null;Failure="";Rows.ItemsSource=null;meter.Value=0;
   heading.Text="试排空档";
   var a=Anchor;
   var time=w.GapWait(source,Selected);
   var limits=GapRequest.Read(a).Reason;
   outcome.Text=(limits==""?"手动等待":limits)+"   ·   请求 "+DecisionIndex.Time(a["requested"])+
    "   →   起手 "+DecisionIndex.Time(a["start"])+"   ·   额外等待 "+a["blocked"]+" 帧"+(time>0?"   ·   前一步等待 "+time+" 帧":"");
   outcome.Foreground=B(White);
   Rows.ItemsSource=new[]{new Line(null,"保留原轴","待复测","—",a["blocked"].Str(),"—","—","当前记录")};
   int n=7+(time>1?2:time);
   detail.Child=Col(T("在这段等待里能打几下？",White,15,true),
     Para("在所选动作前分别补 1 到 3 次普通攻击，或 1 到 3 组普通攻击接重击。"+
      (time>0?"另试缩短或去掉前一步手动等待。":"")+(Selected.Auto?"自动切换角色之前由原前台补招。":"")+
      "同一行的修改会影响所有循环。按原始动作逐次检查推迟、丢招和未命中。"),
     Para("先看战技、爆发和换人的实际起手，再看整队秒伤。整轴等待统计冷却、能量等额外限制与手动等待，不计正常动作后摇。",White));
   status.Text="预计运行 "+(n*count)+" 次   ·   副本试排   ·   F5 开始";
   Controls();
  }
  bool CanExport=>run==null&&!closed&&Failure==""&&Study!=null&&Study.Seed==seed&&Study.Spot==Selected&&
   Study.Originals.Count==count&&Fresh;
  internal string Render()=>CanExport?ReviewPage.Gap(GapNumbers(Study,tolerance)):
    throw new InvalidDataException("试排数据已变化，请重新试排。");
  void Save(){
   if(!Samples.CommitWorkspaceInput()||!Seed.CommitWorkspaceInput()||!Allowance.CommitWorkspaceInput())return;
   if(!CanExport){status.Text="请先完成本次试排。";return;}
   var study=Study;int limit=tolerance;
   var message=SaveReview(View,"试排空档-第"+(Selected.Index+1)+"步",()=>CanExport&&Study==study&&limit==tolerance,Render);
   if(message!=null)status.Text=message;
  }
  void Controls(){
   bool free=run==null&&!closed;
   Try.IsEnabled=free;Stop.Visibility=free?Visibility.Collapsed:Visibility.Visible;
   Try.Content=Study==null?"开始试排":"重新试排";
   point.IsEnabled=Samples.IsEnabled=Seed.IsEnabled=Allowance.IsEnabled=free;
   Export.IsEnabled=CanExport;
   Apply.IsEnabled=free&&Study!=null&&Candidate?.Fits(tolerance)==true&&Candidate.Pairs.Count==count&&Fresh;
  }
  void ShowResults(){
   if(Study==null||closed)return;
   var best=Study.Best(tolerance);var remembered=Candidate;
   double old=Study.Base;
   var baseline=Study.Originals;
   outcome.Foreground=B(best==null?Gold:Green);
   string baseText=$"原轴 {F(old,1)} DPS   ·   ";
   outcome.Text=baseText+(best==null?"保留原轴   ·   暂无同时满足起手、命中、等待与收益的候选":
     (count==1?"本次样本较高   ":"建议试用   ")+best.Patch.Label+"   "+Pct(old,best.Gain)+"    ·   平均省 "+F(best.Freed,1)+" 帧");
   var list=new List<Line>{new(null,"保留原轴",F(old,1),"基准",Span(baseline.Select(x=>(double)(x.Find(Study.Spot)?.Blocked??0)),0),"0","0","原始方案")};
   foreach(var c in Study.Options.OrderByDescending(x=>x==best).ThenByDescending(x=>x.Fits(tolerance)).ThenByDescending(x=>x.Dps)){
    var v=c==best&&count>1?"建议试用":c.Status(tolerance);
    list.Add(!c.Complete?new(c,c.Patch.Label,"—","—","—","—","—",v):
     new(c,c.Patch.Label,F(c.Dps,1),Pct(old,c.Gain),Span(c.Pairs.Select(x=>(double)x.AfterWait),0),
     Signed(c.Freed),F(c.MaxDelay),v));
   }
   Rows.ItemsSource=list;
   Rows.SelectedItem=list.FirstOrDefault(x=>x.Trial==(remembered??best))??list.First();
   Details();
  }
  void Details(){
   Controls();
   if(Study==null||closed)return;
   var lines=Col();
   void Title(string label,string color=Blue)=>lines.Children.Add(T(label,color,14,true));
   void Note(string text,string color=Dim)=>lines.Children.Add(Para(text,color));
   var c=Candidate;
   if(c==null){
    Title("保留原轴    ·    "+Study.Reason);
    Note("只对下面列出的配对样本成立。选中上面的候选，查看每组种子和实际起手。");
    foreach(var b in Study.Originals){
     var act=b.Find(Study.Spot);
     Note($"种子 {b.Seed}    {F(b.Dps,1)} DPS    起手 {Frame(act?.Start??-1)}    本步等待 {act?.Blocked??0} 帧    整轴等待 {b.TotalWait} 帧    {b.Hits.Length} 次命中",White);
    }
   }else if(!c.Complete){
    Title(c.Patch.Label+"    ·    未完成",Gold);Note(c.Failure,White);
   }else{
    string actor=c.Patch.Owner>=0?w.WorkActor(source["team"][c.Patch.Owner])["name"].Str()+" · ":"";
    Title(actor+c.Patch.Label+"    ·    "+Study.Spot+" 之前    ·    "+c.Status(tolerance),c.Favor(tolerance)?Green:Gold);
    Note($"平均每秒伤害   {F(Study.Base,1)} → {F(c.Dps,1)}    {Pct(Study.Base,c.Gain)}    ·    候选范围 {Span(c.Pairs.Select(p=>p.After))}    ·    {c.Lower} / {count} 组下降",White);
    if(c.MaxDelay>tolerance){
     var v=c.Pairs.MaxBy(x=>x.MaxDelay);
     Note(v.Delayed+" 最多推迟 "+c.MaxDelay+" 帧，超过允许的 "+tolerance+" 帧。调整允许推迟帧数可重新筛选。",Gold);
    }
    foreach(var issue in c.Issues.Take(5))Note(issue,Gold);
    if(c.Pairs[0].Preview is {} diagram)lines.Children.Add(new GapTimeline(diagram));
    foreach(var p in c.Pairs){
     var content=Col(T($"种子 {p.Seed}    {F(p.Before,1)} → {F(p.After,1)} DPS   {Pct(p.Before,p.Change)}",p.Change<0?Gold:White,13,true),
      Para($"起手 {Frame(p.BeforeStart)} → {Frame(p.AfterStart)}    ·    本步等待 {p.BeforeWait} → {p.AfterWait} 帧    ·    整轴等待 {p.TotalBefore} → {p.TotalAfter} 帧    ·    命中 {p.CountBefore} → {p.CountAfter} 次",White));
     content.Children.Add(Para(p.FirstHit.Frame<0?"逐击未变化":"首个不同命中   "+p.FirstHit.Prior+"   →   "+p.FirstHit.Next));
     if(p.EndsAfterHit>0)content.Children.Add(Para(p.EndsAfterHit+" 次在命中后取消后续动作，已结算的命中保留。",Gold));
     if(p.Coverage.Targets.Length>1||p.Coverage.Count>0){
      content.Children.Add(Para($"按目标统计全部命中与伤害。可关联到动作的命中    {p.Coverage.LinkedBefore} → {p.Coverage.LinkedAfter} 次",Dim));
      foreach(var t in p.Coverage.Targets)
       content.Children.Add(Para($"目标 #{t.Target}    命中 {t.BeforeHits} → {t.AfterHits} 次    伤害 {F(t.BeforeDamage,1)} → {F(t.AfterDamage,1)}",
        t.AfterHits<t.BeforeHits?Gold:White));
     }
     if(p.Coverage.TotalsOnly)content.Children.Add(Para("有动作缺少完整目标记录，仅核对该动作的总次数。",Gold));
     if(p.LostSteps>0||p.LostHits>0||p.Coverage.LostAuras>0||p.NewMisses>0)
      content.Children.Add(Para($"原动作未完成 {p.LostSteps} 次    关联命中减少 {p.LostHits} 次    少单独附着 {p.Coverage.LostAuras} 次    新增未命中 {p.NewMisses} 次",Gold));
     if(p.Coverage.Count>0)content.Children.Add(Para("受影响的动作与目标共 "+p.Coverage.Count+" 处    "+string.Join("    ",p.Coverage.Examples.Take(3).Select(t=>t.Summary)),Gold));
     lines.Children.Add(Block(content,PanelBg,5));lines.Children.Add(new Border{Height=4});
    }
   }
   detail.Child=lines;(detail.Parent as ScrollViewer)?.ScrollToTop();
   if(run==null&&Failure=="")
    status.Text=count+" 组配对   ·   "+(count==1?"单次观察":"局部比较")+"   ·   Ctrl + Z 撤销";
  }
  void Start(bool apply){
   if(run!=null||closed||!Samples.CommitWorkspaceInput()||!Seed.CommitWorkspaceInput()||!Allowance.CommitWorkspaceInput())return;
   if(apply&&!Apply.IsEnabled)return;
   Last=Execute(apply);
  }
  async Task Execute(bool apply){
   using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));run=cancel;
   var token=cancel.Token;
   var selected=Candidate;
   Failure="";
   void Ensure(){
    token.ThrowIfCancellationRequested();
    if(!Fresh)throw new InvalidOperationException("方案或结果已经改变，请返回后重新试排。");
   }
   try{
    Ensure();Controls(); Rows.IsEnabled=!apply;
    var anchor=Selected;var n=count;long start=seed;
    if(apply){
     if(selected==null||!selected.Fits(tolerance)||selected.Pairs.Count!=n)throw new InvalidOperationException("请选择通过检查的候选。");
     status.Text="按方案的模拟次数和种子复算。成功后只修改排轴。";
     var next=w.ApplyGapPatch(source,selected.Patch);
     var data=await RunPlanModel(next,token);
     Ensure();
     if(data["frames"] is not Arr {Count:>0}||data["iterations"].I()!=next["iterations"].I(1))
      throw new InvalidDataException("本次模拟未完整返回，没有写入。");
     w.PauseReportViews();
     w.WorkAtomic(()=>{w.plan=next.Copy();w.Mark();w.Reload();});
     w.WorkPlanChanged();
     w.InstallReport(next,data,next.ToJsonString(),document);
     Applied=true;View.Close();return;
    }
    var progress=new Progress<GapProgress>(v=>{
     if(closed||run!=cancel)return;
     meter.Value=v.Done/(double)v.Total;
     status.Text=$"正在试排    {v.Done} / {v.Total}    ·    种子 {v.Seed}    ·    {v.Label}";
    });
    status.Text="准备配对样本…";
    var completed=await Task.Run(()=>w.TrialGaps(source,anchor,n,start,token,((IProgress<GapProgress>)progress).Report),token);
    Ensure();
    Study=completed;meter.Value=1;
   }catch(Exception error){
    if(closed)return;
    Failure=cancel.IsCancellationRequested?"试排已停止，保留原轴。":error.Message;
    outcome.Text=Failure;outcome.Foreground=B(Gold);meter.Value=0;
    status.Text=Fresh?"可调整参数后重新试排。":"关闭后请重新模拟。";
    if(!Fresh)Study=null;
   }finally{
    run=null;
    if(!closed){Rows.IsEnabled=true;if(Study!=null&&Failure=="")ShowResults();else Controls();}
   }
  }
 }
}
