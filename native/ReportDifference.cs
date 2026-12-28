namespace Rotation;

partial class MainWin {
 // Store only primitive facts from the currently shown hit sample. Do not
 // retain frame dumps, the plan, inventory, trace data or account information.
 internal sealed record StrikeFact(int Index,int Frame,string ActorId,string Who,string Skill,string Reaction,string Element,
                                   bool Critical,int Target,string Enemy,double Damage){
   internal bool Equivalent(StrikeFact b)=>b!=null&&Frame==b.Frame&&ActorId==b.ActorId&&Skill==b.Skill&&Reaction==b.Reaction&&
      Element==b.Element&&Critical==b.Critical&&Target==b.Target&&Enemy==b.Enemy&&Damage==b.Damage;
   internal (string Key,string Label) Group(string mode)=>mode switch{
     "actor"=>(ActorId,Who),
     "skill"=>(ActorId+"\t"+Skill,Who+" · "+Skill),
     "reaction"=>(Reaction,Reaction),
     "target"=>(Target+"\t"+Enemy,(Enemy==""?"目标":Enemy)+" #"+Target),
     _=>throw McpEditCommands.Bad("对照分组应为 actor、skill、reaction 或 target。")
   };
 }
 internal sealed record ReportSample(long Document,long Revision,double Seconds,int Iterations,string Seed,int Sample,
                                      double BatchDps,StrikeFact[] Hits){
   internal double Sum {get;}=Hits.Sum(x=>x.Damage);
   internal double Dps=>Seconds<=0?0:Sum/Seconds;
   internal string Info=>$"{Seconds:0.###} 秒   ·   {Iterations} 次   ·   "+(Seed==""?"随机种子":"种子 "+Seed)+(Iterations>1?"  ·  样本 "+Sample:"");
   internal Obj Describe()=>McpObj(("seconds",Seconds),("iterations",Iterations),("seed",Seed),("sample",Sample),
      ("sumDamage",Sum),("sampleDps",Dps),("batchDps",BatchDps),("hits",Hits.Length));
   internal static ReportSample Create(J data,J input,string[] names,long document,long revision,int sample=1){
     var ids=(data["ids"] as Arr??[]).Select(id=>id.Str()).ToArray();
     string seed=input?["fixedSeed"].Str()??"";
     if(seed=="0")seed="";
     var targets=new Dictionary<int,string>();
     string Target(int n){
       if(!targets.TryGetValue(n,out var name)){
         var meta=data["enemyInstances"]?[n.ToString(CultureInfo.InvariantCulture)];
         name=meta?["name"].Str();
         if(string.IsNullOrWhiteSpace(name))name=meta?["role"].Str()??"";
         targets[n]=name;
       }
       return name;
     }
     var list=data["hits"].AsArray().Select((h,i)=>{
       int actor=h[1].I(),target=h[6].I();
       return new StrikeFact(i,h[0].I(),actor>=0&&actor<ids.Length?ids[actor]:"system."+actor,McpWho(names,actor),
         h[2].Str(),HitSelection.ReactionName(h[4].Str()),h[3].Str(),h[5].Yes(),target,Target(target),h[7].D());
     }).ToArray();
     return new(document,revision,data["seconds"].D(),data["iterations"].I(1),seed,sample,data["dps"].D(),list);
   }
 }
 internal sealed record ResultShift(string Key,string Label,int BeforeCount,int AfterCount,double Before,double After,
                                    int? First,StrikeFact Candidate,StrikeFact Original,string Group){
    public string Desc=>Label;
    public double? Rate=>Before==0?null:Difference/Before;
    public double Difference=>After-Before;
    public string Change=>Before==0?(After==0?"—":"新增"):(Difference/Before).ToString("+0.00%;-0.00%;0.00%",CultureInfo.CurrentCulture);
    public string AmountA=>PreferenceTables.Damage(Before,1);
    public string AmountB=>PreferenceTables.Damage(After,1);
    public string Gain=>(Difference>0?"+":"")+PreferenceTables.Damage(Difference,1);
    public string Hits=>$"{BeforeCount} → {AfterCount}";
    public string At=>First.HasValue?"F"+First:"—";
    public string Details{
      get{
        static string Strike(StrikeFact x)=>x==null?"无此命中":$"F{x.Frame}  {x.Who} · {x.Skill}  {x.Reaction}  #{x.Target}  {F(x.Damage,2)}";
        return Label+"   "+Hits+" 击   "+Gain+(First.HasValue?"\n首个变化  "+At+"\n基准   "+Strike(Original)+"\n当前   "+Strike(Candidate):"\n逐击一致");
      }
    }
    internal Obj Describe()=>McpObj(("name",Label),("beforeHits",BeforeCount),("afterHits",AfterCount),
      ("beforeDamage",Before),("afterDamage",After),("delta",Difference),("percent",Before==0?null:(J)(100*Difference/Before)),
      ("firstFrame",First),("beforeIndex",Original?.Index),("hitIndex",Candidate?.Index));
 }
 internal sealed class ReportPair(ReportSample a,ReportSample b){
   internal readonly ReportSample A=a,B=b;
   internal static readonly string[] Modes=["actor","skill","reaction","target"];
   internal static readonly string[] Labels=["按角色","按伤害来源","按反应","按目标"];
   internal string[] Warnings=>[
     ..(A.Seconds!=B.Seconds?new[]{"时长不同，先看每秒伤害"}:Array.Empty<string>()),
     ..(A.Iterations!=B.Iterations?new[]{"模拟次数不同"}:Array.Empty<string>()),
     ..(A.Seed==""||B.Seed==""?new[]{"随机种子未固定"}:A.Seed!=B.Seed?new[]{"固定种子不同"}:Array.Empty<string>()),
     ..(A.Sample!=B.Sample?new[]{"样本序号不同"}:Array.Empty<string>())
   ];
   static (int? First,StrikeFact Prior,StrikeFact Current) FirstChange(StrikeFact[] old,StrikeFact[] now){
     int i=0;
     while(i<old.Length&&i<now.Length&&old[i].Equivalent(now[i]))i++;
     var x=old.ElementAtOrDefault(i);var y=now.ElementAtOrDefault(i);
     return (x==null?y?.Frame:y==null?x.Frame:Math.Min(x.Frame,y.Frame),x,y);
   }
   internal (int? First,StrikeFact Prior,StrikeFact Current) Change=>FirstChange(A.Hits,B.Hits);
   internal List<ResultShift> Rows(string group){
     WorkRequire(Modes.Contains(group),"不支持此对照分组。");
     Dictionary<string,StrikeFact[]> Groups(ReportSample sample)=>sample.Hits.GroupBy(h=>h.Group(group).Key).ToDictionary(g=>g.Key,g=>g.ToArray());
     var before=Groups(A);var after=Groups(B);
     return before.Keys.Union(after.Keys).Select(id=>{
       var old=before.GetValueOrDefault(id,[]);var now=after.GetValueOrDefault(id,[]);
       var (first,x,y)=FirstChange(old,now);
       string label=(now.FirstOrDefault()??old[0]).Group(group).Label;
       return new ResultShift(id,label,old.Length,now.Length,old.Sum(h=>h.Damage),now.Sum(h=>h.Damage),first,y??(first==null?now.FirstOrDefault():null),x,group);
     }).OrderByDescending(r=>Math.Abs(r.Difference)).ThenByDescending(r=>r.After).ThenBy(r=>r.Key,StringComparer.Ordinal).ToList();
   }
   internal Obj Describe(string group,string query,int offset,int limit){
     var items=Rows(group).Where(x=>x.Label.Contains(query,StringComparison.OrdinalIgnoreCase)).ToArray();
     var page=items.Skip(offset).Take(limit).ToArray();var change=Change;
     return McpObj(("section","difference"),("group",group),("before",A.Describe()),("after",B.Describe()),
       ("sampleDpsDelta",B.Dps-A.Dps),("batchDpsDelta",B.BatchDps-A.BatchDps),("sumDelta",B.Sum-A.Sum),
       ("firstFrame",change.First),("beforeIndex",change.Prior?.Index),("hitIndex",change.Current?.Index),
       ("warnings",McpStrings(Warnings)),("items",McpArr(page.Select(x=>x.Describe()))),("offset",offset),
       ("total",items.Length),("nextOffset",McpNextOffset(offset,page.Length,items.Length)));
   }
 }
 ReportSample baselineSample;
 long baselineRevision;
 ReportSample ShownSample(){
   WorkRequire(result!=null&&actual!=null,"请先运行一次模拟。","no_result");
   return ReportSample.Create(result,actual,chart.Names,reportedDocument,reportRevision,recording?.Sample??1);
 }
 void RecordBaseline(bool clear){
   baselineSample=clear?null:ShownSample();baselineRevision++;Metrics();
   if(workspace!=null)foreach(var a in workspace.Leaves())if(a.Live?.Content is DifferencePanel pane)pane.ShowData();
 }
 Obj ReadDifference(Obj args,McpJob job){
   ReportSample basis=baselineSample;
   if(args["againstRunId"]!=null){
     var other=args.Copy().AsObject();other["runId"]=McpEditCommands.Text(args,"againstRunId");
     var prior=McpRunFrom(other)??throw new McpException("job_not_found","没有找到对照试排。");
     basis=ReportSample.Create(prior.Data,prior.Plan,prior.Names,planDocument,-1);
   }else WorkRequire(basis!=null&&basis.Document==planDocument,"请先在本方案记录基准，或用 againstRunId 指定对照试排。","missing_baseline");
   WorkRequire(job!=null||reportedDocument==planDocument,"桌面显示的是另一份排轴，请先重新模拟。","revision_conflict");
   var candidate=job==null?ShownSample():ReportSample.Create(job.Data,job.Plan,job.Names,planDocument,-1);
   var answer=new ReportPair(basis,candidate).Describe(McpText(args,"group","actor"),McpText(args,"query"),
     McpBounded(args,"offset",0,0,int.MaxValue),McpBounded(args,"limit",50,1,200));
   answer["runId"]=job?.Id;answer["againstRunId"]=args["againstRunId"].Copy();
   answer["baselineRevision"]=args["againstRunId"]==null?(J)baselineRevision:null;
   answer["reportRevision"]=job==null?(J)reportRevision:null;
   return answer;
 }
}
