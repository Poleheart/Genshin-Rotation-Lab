namespace Rotation;

partial class MainWin {
 sealed class TopicGap(LessonLab lab):TopicDesk(lab){
  const string Ref="doc/专题交互练习/13";
  const string Prompt="请只在独立示例中试排。用 run_workbench 的 comparison 传 {\"example\":\"rotation\",\"gap\":{\"index\":11},\"samples\":3,\"seed\":7741}。比较补两组、三组普攻接重击时的冷却、战技起手、第一击差异和三组秒伤。后续动作不许推迟，请说明选择。不要更改我的方案。";
  static readonly GapSpot Spot=new(11);
  internal static LessonCourse Course()=>Topic("gap","冷却空档能补几下？","用刻晴的战技试排六种补招，保住起手帧，再检查第二轮能否收尾。",5,l=>new TopicGap(l),[
   new("observe","查看第 12 步","运行练习短轴，找出战技请求、上个动作结束和战技起手这三个时刻。","原轴从 05 刻晴与萍末中去掉三组普攻接重击。复测使用独立副本。",Ref),
   new("wait","扣除上个动作占用的时间","选择这一步可用于补招的冷却帧数。","战技还不能施放，但上一个动作已结束。只计算这两个时刻之间的帧数。",Ref),
   new("trial","同条件比较六种补招","运行三组配对试排。每次都从相同的短轴开始，只换战技前的补招。","同一种子下分别跑原轴与六个候选。留意等得最少的一行，它的起手也可能晚了。",Ref),
   new("choose","不能让技能晚一帧","在不推迟后续动作、不丢原命中且三组都没有下降的候选中，选择减少等待后平均秒伤最高的一项。","可以逐行查看。起手与命中是第一组数据，秒伤为三组平均值。",Ref),
   new("replay","再跑一轮会怎样？","复测选中的补招，再看战斗限时 40.4 秒时第二轮的收尾。","用首组种子复现，再跑两轮。看看最后一击有没有因前面的延误而丢失。无需连接助手。",Ref)
  ],["7.4/启玄-7.4-V2.zip"]);

  // Keep only derived measurements in checkpoints. Rebuild proposals from the
  // bundled sample when replaying, never execute commands from saved lesson data.
  sealed record Attempt(string Id,string Label,int Delay,bool Fits,int Lower,string Status,double Dps,double Gain,
   double[] Samples,int Hits,int Wait,int Diff,GapDiagram Timeline);
  sealed record Study(double Base,double[] Original,string Pick,Attempt[] Rows);
  sealed record Proof(string Id,int Hits,double Dps,int SecondStart,int Saved,int Lost,string Missing);
  Study study=lab.Data["trials"]?.Deserialize<Study>();
  Proof proof=lab.Data["replay"]?.Deserialize<Proof>();
  J View=>State["record"];
  int Blocked=>View?["wait"]?.I()??0;
  int Answer=>State["answer"].I(-1);
  bool Right=>Blocked>0&&Answer==Blocked;
  Attempt Pick=>study?.Rows.FirstOrDefault(row=>row.Id==State["id"].Str());
  bool Selected=>Right&&Pick is {} pick&&pick.Id==study.Pick&&pick.Fits&&pick.Lower==0;
  bool Tested=>Selected&&proof!=null&&proof.Id==Pick.Id&&proof.Hits==Pick.Hits&&Math.Abs(proof.Dps-Pick.Samples[0])<.01;
  string Review(){
   if(Pick is not {} row)return "选中一项补招，比较两行时间轴。";
   if(!row.Fits)return row.Delay>0?$"战技等了 {row.Wait} 帧，但后续动作最晚推迟了 {row.Delay} 帧。请换一项。":row.Status;
   if(row.Lower>0)return $"其中 {row.Lower} 组秒伤下降。请逐组对照。";
   return Selected?$"三组平均秒伤提高 {row.Gain/study.Base:P2}，后续动作没有推迟。":
     "这项能按时起手。再看看能按时起手的其他候选，哪项平均秒伤更高？";
  }
  string Explain()=>Right?$"有 {Blocked} 帧可以尝试补招。":
    Answer<0?"选择冷却等待的帧数。":Answer>Blocked?"算进了上个动作的时间，先扣掉那一段。":"这是上个动作还占用的时间。";
  internal override string Summary()=>Tested?$"{Pick.Label}    首组命中 {View["hits"]} → {proof.Hits} 次。两轮共少等 {proof.Saved} 帧。":"在不推迟后续动作的条件下试排。";
  internal override LessonVerdict Evaluate(string step)=>step switch{
   "observe"=>Need(Blocked>0,"已读取请求、动作结束与实际起手。","请先运行练习短轴。"),
   "wait"=>Need(Right,Explain(),Explain()),
   "trial"=>Need(Right&&study?.Rows.Length==6,"三组配对试排已完成。","选择实际冷却等待后运行试排。"),
   "choose"=>Need(Selected,Review(),Review()),
   "replay"=>Need(Tested,Summary(),"选好补招，再复测首组和两轮收尾。"),
   _=>LessonVerdict.Wait("请选择练习步骤。")
  };
  internal override void Begin()=>Lab.SetPlan(RevisionStudy.Practice(true).Plan);
  void Refresh(string message,bool warn=false){Tell(message,warn);Redraw();Lab.Changed();}
  void Reveal(string key){
   Host.Dispatcher.InvokeAsync(()=>{
    if(Lab.Active&&Lab.ViewState==this&&Lab.Find(key) is {IsVisible:true} panel)panel.BringIntoView();
   },DispatcherPriority.ContextIdle);
  }
  internal override void Locate(string id){
   if(id=="replay"&&Tested){Reveal("proof");return;}
   base.Locate(id);
  }
  void ResetChoice(){State.Remove("id");State.Remove("replay");proof=null;}
  void ResetTrials(){ResetChoice();State.Remove("trials");study=null;}
  static J Source(){
   var p=RevisionStudy.Practice(true).Plan;
   p["iterations"]=1;p["fixedSeed"]=PracticeSeed;return p;
  }
  async Task<GapSample> RunOne(J p,GapSpot spot,CancellationToken token)=>
   GapSample.Read(PracticeSeed,await Lab.SimulateAsync(p,token),spot,p);
  async Task Observe(CancellationToken token){
   await Task.Yield();token.ThrowIfCancellationRequested();
   var before=await RunOne(Source(),Spot,token);
   var a=before.Find(Spot);
   Require(a?.Blocked>0&&a.Start>a.Request+a.Blocked,"请核对随包的刻晴示例，所选动作的等待条件已变化。");
   token.ThrowIfCancellationRequested();
   State["record"]=McpObj(("request",a.Request),("start",a.Start),("wait",a.Blocked),("hits",before.Hits.Length));
   State.Remove("answer");ResetTrials();
   Refresh("从上一个动作结束的那一帧开始算。");
  }
  void AnswerWait(int answer){
   if(answer!=Answer){ResetTrials();State["answer"]=answer;}
   Refresh(Explain(),!Right);
  }
  async Task Try(CancellationToken token){
   if(!Right){Tell(Explain(),true);return;}
   var report=await Host.TrialGaps(Source(),Spot,3,PracticeSeed,token,p=>{
    if(Lab.Active&&!token.IsCancellationRequested)Tell($"已完成 {p.Done} / {p.Total}    种子 {p.Seed}    {p.Label}");
   });
   token.ThrowIfCancellationRequested();
   Require(report.Options.Count==6&&report.Options.All(c=>c.Complete&&c.Pairs.Count==3&&c.Pairs[0].Preview!=null)
     &&report.Best(0)!=null,"本次未跑全三组配对试排或没有符合条件的补招，请检查示例。");
   var trials=new Study(report.Base,report.Originals.Select(x=>x.Dps).ToArray(),report.Best(0).Patch.Id,
    report.Options.Select(c=>{
     var p=c.Pairs[0];
     return new Attempt(c.Patch.Id,c.Patch.Label,c.MaxDelay,c.Fits(0),c.Lower,c.Status(0),c.Dps,c.Gain,
      c.Pairs.Select(pair=>pair.After).ToArray(),p.CountAfter,p.AfterWait,p.FirstHit.Frame,p.Preview);
    }).ToArray());
   ResetChoice();State["trials"]=JsonSerializer.SerializeToNode(trials);study=trials;
   Refresh("先核对起手，再比较同条件下的平均秒伤。");
  }
  void Select(string id){
   if(study==null||!study.Rows.Any(r=>r.Id==id))return;
   if(Pick?.Id!=id){ResetChoice();State["id"]=id;}
   Refresh(Review(),!Selected);Reveal("comparison");
  }
  async Task Repeat(CancellationToken token){
   if(!Selected){Tell(Review(),true);return;}
   async Task<GapPair> Check(J source,GapSpot spot,GapSample before,string id){
    var patch=Host.GapOptions(source,spot,before).Single(c=>c.Patch.Id==id).Patch;
    var after=await RunOne(Host.ApplyGapPatch(source,patch),patch.Map(spot).Value,token);
    return GapPair.Compare(before,after,patch,0,false);
   }
   var plan=Source();
   var test=await Check(plan,Spot,await RunOne(plan,Spot,token),Pick.Id);
   Require(test.CountAfter==Pick.Hits&&Math.Abs(test.After-Pick.Samples[0])<.01&&test.AfterStart==Pick.Timeline.NewStart,
    "复测与首组结果不同，请重新试排。");
   plan["cycles"]=2;plan["duration"]=40.4;
   var second=Spot with{Cycle=2};var baseline=await RunOne(plan,second,token);
   var onTime=await Check(plan,second,baseline,Pick.Id);
   var late=await Check(plan,second,baseline,"az3");
   token.ThrowIfCancellationRequested();
   Require(onTime.MaxDelay==0&&onTime.LostSteps==0&&onTime.LostHits==0&&late.LostHits>0,"第二轮结果与练习条件不符，请核对示例。");
   var replay=new Proof(Pick.Id,test.CountAfter,test.After,onTime.AfterStart,onTime.Saved,late.LostHits,
    late.Issues.FirstOrDefault(s=>s.Contains("第 2 轮"))??late.Issues.FirstOrDefault());
   State["replay"]=JsonSerializer.SerializeToNode(replay);proof=replay;
   Refresh(Summary());Reveal("proof");
  }
  internal override async Task Demonstrate(string id,CancellationToken cancel){
   if(View==null||id=="observe")await Observe(cancel);
   if(id=="observe")return;
   if(!Right)AnswerWait(Blocked);
   if(id=="wait")return;
   if(study==null||id=="trial")await Try(cancel);
   if(id=="trial")return;
   if(!Selected)Select(study.Pick);
   if(id=="replay")await Repeat(cancel);
  }
  protected override UIElement Draw(){
   var current=View;
   int start=current?["start"]?.I()??0,request=current?["request"]?.I()??0,lockFrames=start-request-Blocked;
   var content=Col(Heading("刻晴  /  星斗归位","05 短轴    ·    第 12 步    ·    24 秒    ·    练习副本"),
    Wrap(Job("observe","运行练习短轴",Observe),T(current==null?"只读随包样例，不动自己的排轴":
     $"F{request} 请求    F{start-Blocked} 可接招    F{start} 战技起手",current==null?Dim:White)));
   var pickTime=Wrap(T("冷却空档有几帧？",White,13,true));
   if(current!=null){
    foreach(int n in new[]{lockFrames,start-request,Blocked})pickTime.Children.Add(
      Command("time"+n,n+" 帧",()=>AnswerWait(n),Answer==n));
    if(Answer>=0)pickTime.Children.Add(T(Right?"✓  正确":"再试试",Right?Green:Gold,12));
   }else pickTime.Children.Add(T("运行后可选",Dim,12));
   content.Children.Add(Anchor("wait",Block(pickTime,Bar,3)));
   var run=Job("trial","比较六种补招",Try);run.IsEnabled=Right;
   content.Children.Add(Wrap(run,T("3 组    ·    每组原轴和 6 个候选    ·    允许推迟 0 帧",Dim,12)));
   var table=Col();
   Grid Line(UIElement label,string wait,string cast,string hits,string dps,string color=White){
    var row=new Grid{Margin=M(1,0)};
    var parts=new UIElement[]{label,T(wait,color,12),T(cast,color,12),T(hits,color,12),T(dps,color,12,true)};
    double[] spans=[36,13,16,12,23];
    for(int i=0;i<parts.Length;i++){
     row.ColumnDefinitions.Add(new(){Width=new GridLength(spans[i],GridUnitType.Star)});
     Grid.SetColumn(parts[i],i);row.Children.Add(parts[i]);
    }
    return row;
   }
   table.Children.Add(Line(T("战技前补招",Dim,12),"等待","起手","命中","平均秒伤",Dim));
   if(study!=null){
    table.Children.Add(Line(T("原排轴",Dim,12),Blocked.ToString(),"F"+start,View["hits"].Str(),F(study.Base,1),Dim));
    foreach(var row in study.Rows){
     var btn=Command(row.Id,row.Label,()=>Select(row.Id),Pick==row,row.Timeline.NewStart>row.Timeline.OldStart?"比原轴更晚起手":row.Label);
     table.Children.Add(Line(btn,row.Wait.ToString(),"F"+row.Timeline.NewStart,row.Hits.ToString(),F(row.Dps,1),row.Fits?White:Gold));
    }
    table.Children.Add(Para("等待、起手、命中取首组。秒伤为三组平均。选中一行查看明细。"));
   }else table.Children.Add(Para("先从短轴读出等待，再检查六种补招是否都能在同一帧起手。"));
   content.Children.Add(Anchor("choose",Block(table,Bar,4)));
   if(Pick is {} choice){
    content.Children.Add(Para(Review(),Selected?Green:Gold));
    content.Children.Add(Anchor("comparison",new GapTimeline(choice.Timeline)));
    var groups=Wrap();
    for(int i=0;i<choice.Samples.Length;i++)
     groups.Children.Add(Block(T($"{PracticeSeed+i}   {F(study.Original[i],1)} → {F(choice.Samples[i],1)}",
       choice.Samples[i]<study.Original[i]?Gold:White,12),Bar,2));
    content.Children.Add(groups);
    content.Children.Add(Para($"首组逐击记录首次变化在 F{choice.Diff}，总命中从 {View["hits"]} 次变为 {choice.Hits} 次。"));
   }
   var replay=Job("replay","复测首组与第二轮",Repeat);replay.IsEnabled=Selected;
   content.Children.Add(Wrap(replay,T("种子 7741    ·    两轮限时 40.4 秒",Dim,12)));
   if(Tested){
    content.Children.Add(Anchor("proof",Block(Col(Para($"首组重放    {proof.Hits} 次命中    全队秒伤 {F(proof.Dps,1)}",Green),
      Para($"两轮共少等 {proof.Saved} 帧。第二轮战技仍在 F{proof.SecondStart} 起手，原有命中全部保留。",White),
      Para($"改补三组普攻接重击，少了 {proof.Lost} 次原有命中。{proof.Missing}",Gold)),Bar,5)));
    content.Children.Add(Wrap(Command("copy","复制示例问题",()=>{
     try{Clipboard.SetText(Prompt);Tell("已复制独立示例，没有发送或开启助手授权。");}
     catch{Tell("剪贴板忙，请稍后再试。",true);}
    }),T("可选    ·    只含练习条件",Dim,12)));
    content.Children.Add(Para(Prompt));
   }
   return Scroll(content);
  }
 }
}
