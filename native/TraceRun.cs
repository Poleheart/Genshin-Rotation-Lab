namespace Rotation;

sealed class TraceRun {
 internal readonly TraceSources Sources;
 internal readonly TraceRow[] Rows;
 internal readonly J Meta,Query,Plan;
 internal readonly Dictionary<int,TraceRow> BySeq=[],ByLog=[],ByHit=[];
 internal readonly Dictionary<int,string> Marks=[];
 internal readonly Dictionary<int,int> Index=[],Links=[];
 internal readonly Dictionary<int,List<int>> LinkedLogs=[];
 internal readonly ILookup<int,TraceRow> Hits,Events,Bindings;
 readonly Dictionary<(string,string),string> labels=[];
 readonly Dictionary<string,string> ports=[];
 internal readonly int Start,End,TotalFrames,Sample,Dropped;
 internal int FirstLost=>Meta["firstLost"].I(int.MaxValue);
 internal int LastLost=>Meta["lastLost"].I(-1);
 internal readonly string BatchSeed,Seed;
 internal string[] Names=[];
 internal Item[] Log=[];
 internal Hit[] Damage=[];
 internal string Who(int actor)=>actor>=0&&actor<Names.Length?Names[actor]:"队伍";
 internal Item LogAt(int i)=>i>=0&&i<Log.Length?Log[i]:null;
 internal Hit HitAt(int i)=>i>=0&&i<Damage.Length?Damage[i]:null;
 internal bool Full(int f)=>f>=Start&&f<=End&&(f<FirstLost||f>LastLost)&&Query["actor"]==null&&Query["port"].Str()==""&&Query["values"]?.Yes()!=false;
 internal string Absent(int f)=>Full(f)?"未求值":"未采集";
 internal string Interval=>Start+"–"+End;
 internal string Summary=>$"样本 {Sample}/{Meta["iterations"]}   ·   F{Start}–{End}   ·   {Rows.Length:N0} 条"+(Dropped>0?$"   ·   F{FirstLost}–{LastLost} 丢弃 {Dropped:N0} 条":"");
 internal string Identity=>$"{Meta["engine"]}    批次种子 {BatchSeed}    样本种子 {Seed}\n运行摘要 {Meta["planHash"]}\n规则摘要 "+(Meta["ruleHash"].Str() is {Length:>0} hash?hash:"原生")+
    $"\n范围 F{Start}–{End}    采集 {Rows.Length:N0}    筛去 {Meta["excluded"]}    丢弃 {Dropped}"+(Query["actor"]==null?"":"    "+Who(Query["actor"].I()))+(Query["port"].Str()==""?"":"    端口 "+Query["port"]);
 static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
 internal TraceRun(J plan,J data,string draft,J catalog,CancellationToken token,J definitions=null){
   var trace=data["trace"];
   if(trace?["format"].Str()!="rotation-trace/1"||trace["entries"] is not Arr)throw new InvalidDataException("没有兼容的逐帧调试记录。");
   Meta=trace;Plan=plan;Query=trace["query"];Start=Query["start"].I();
   TotalFrames=trace["totalFrames"].I((int)Math.Floor(plan["duration"].D()*60));End=Math.Min(TotalFrames,Query["end"].I(TotalFrames));
   Sample=Query["sample"].I();Dropped=trace["dropped"].I();Seed=trace["seed"].Str();BatchSeed=trace["batchSeed"].Str();
   Sources=new(plan,trace,catalog,definitions);
   if(definitions==null)Sources.Load(draft,token);
   foreach(var g in RuleBook.List(Sources.Formula?.Doc,"groups"))
     foreach(var n in RuleBook.List(g,"nodes"))labels[(RuleBook.Id(g),RuleBook.Id(n))]=RuleBook.Title(n);
   foreach(var p in RuleBook.List(Sources.Formula?.Doc,"ports"))ports[RuleBook.Id(p)]=RuleBook.Title(p);
   Rows=trace["entries"].Deserialize<TraceRow[]>(Options);
   int last=-1;
   for(int i=0;i<Rows.Length;i++){
     if(i%1024==0)token.ThrowIfCancellationRequested();
     var row=Rows[i];row.Run=this;
     // Before 05H a field grant had the same unique execution input but
     // the trace omitted its port. Keep the archived JSON untouched.
     if(row is {Kind:"exec",Key:"grant",Port:""}&&row.Path.StartsWith("$.character.",StringComparison.Ordinal))row.Port="in";
     if(row.Frame<last||row.Seq<=0||i>0&&row.Seq<=Rows[i-1].Seq)throw new InvalidDataException("调试记录顺序不正确。");
     last=row.Frame;
     Index[row.Seq]=i;BySeq[row.Seq]=row;
     if(row.Log>=0)ByLog[row.Log]=row;
     if(row.HitIndex>=0&&(row.Kind=="hit"||!ByHit.ContainsKey(row.HitIndex)))ByHit[row.HitIndex]=row;
     Locate(row);
   }
   Hits=Rows.Where(x=>x.Hit>0).ToLookup(x=>x.Hit);
   Bindings=Rows.Where(x=>x.BindingId>0).ToLookup(x=>x.BindingId);
   Events=Rows.ToLookup(x=>x.Event);
   if(trace["links"] is Arr links)foreach(var pair in links){
     int index=pair[0].I(),id=pair[1].I();
     Links[index]=id;
     if(!LinkedLogs.TryGetValue(id,out var group))LinkedLogs[id]=group=[];
     group.Add(index);
   }
 }
 internal void Locate(TraceRow row){
   row.Location=row.Source?.Locate(row.Path,row.Node,row.Port,row.Group,row.Block);
   if(row.Kind=="object"&&row.BindingId>0&&row.Definition!=""){
     var def=row.Source?.Locate(row.Path+".grant",row.Definition,"effect",row.Group,row.Block);
     if(def!=null&&row.Source.Graph(def)?.Nodes.Any(x=>x.Id==row.Definition)==true)row.Location=def with{Node=row.Definition,Port="effect"};
   }
   // An evaluated argument can be narrower than the compiled action span.
   if(row.Location is {} at && row.Kind=="input"&&row.Port!=""&&row.Node==at.Node)
     row.Location=at with{Port=row.Port};
   if(row.Asset=="rule"&&row.Group==""&&row.Node!="")row.Group=RuleBook.Id(RuleBook.Owner(Sources.Formula?.Doc,row.Node));
 }
 internal string RuleTitle(string group,string node,string port,string fallback){
   string label=labels.GetValueOrDefault((group,node));
   if(!string.IsNullOrEmpty(label))return label;
   if(ports.TryGetValue(port,out var name))return name;
   return TraceRow.Label(fallback);
 }
 internal string BlockName(TraceRow row){
   var block=row.Source?.Document?.Tracks.SelectMany(t=>t.Events).FirstOrDefault(e=>e.Id==row.EventBlock);
   return string.IsNullOrEmpty(block?.Name)?row.EventBlock:block.Name;
 }
 internal int Lower(int f){
   int l=0,h=Rows.Length;
   while(l<h){int m=l+(h-l)/2;if(Rows[m].Frame<f)l=m+1;else h=m;}
   return l;
 }
 internal IEnumerable<TraceRow> At(int f){
   for(int i=Lower(f);i<Rows.Length&&Rows[i].Frame==f;i++)yield return Rows[i];
 }
 internal TraceRow FromLog(int i){
   if(ByLog.TryGetValue(i,out var direct))return direct;
   if(!Links.TryGetValue(i,out var id))return null;
   var frame=LogAt(i)?.Frame;
   return Events[id].FirstOrDefault(r=>r.Frame==frame);
 }
 internal IEnumerable<int> LogsFor(TraceRow row){
   if(row.Log>=0)yield return row.Log;
   if(LinkedLogs.TryGetValue(row.Event,out var list))
     foreach(int index in list)if(index!=row.Log&&LogAt(index)?.Frame==row.Frame)yield return index;
 }
 internal IEnumerable<TraceRow> Chain(TraceRow row){
   // Sparse traces can have a missing parent. Never substitute a nearby hit.
   HashSet<int> seen=[];
   Stack<int> pending=[];pending.Push(row.Seq);
   while(pending.TryPop(out int id)){
     if(id<=0||!seen.Add(id)||!BySeq.TryGetValue(id,out var step))continue;
     yield return step;
     pending.Push(step.Parent);pending.Push(step.Cause);pending.Push(step.Event);
     foreach(int grant in step.Grants)pending.Push(grant);
   }
 }
 // Compute only when requested. Linking by creation sequence keeps two
 // recipients of the same modifier and two grants with the same key apart.
 internal List<TraceRow> Related(TraceRow row){
   var keep=new HashSet<int>();
   var grants=new HashSet<int>();
   var signals=new HashSet<int>();
   void Include(TraceRow r){
     foreach(var x in Chain(r)){
       keep.Add(x.Seq);
       if(x.Kind=="grant")grants.Add(x.Seq);
       if(x.Signal!=0)signals.Add(x.Signal);
     }
   }
   Include(row);
   if(row.BindingId>0){
     foreach(var step in Bindings[row.BindingId])keep.Add(step.Seq);
     if(row.BlockedBy is {} prior)foreach(var step in Hits[prior.Hit])keep.Add(step.Seq);
   }
   if(row.Strike>0){
     var ids=Rows.Where(x=>x.Strike==row.Strike&&x.Contact>0).Select(x=>x.Contact).ToHashSet();
     foreach(var item in Rows)if(item.Strike==row.Strike||item.ParentHit>0&&ids.Contains(item.ParentHit)||
       row.ParentHit>0&&item.Contact==row.ParentHit)Include(item);
   }
   var objects=Chain(row).Where(x=>x.ObjectRecord&&x.Instance>0).Select(x=>x.Instance).ToHashSet();
   if(objects.Count>0)
     foreach(var step in Rows)
       if(step.ObjectRecord&&objects.Contains(step.Instance))keep.Add(step.Seq);
   if(row.Hit>0&&row.Instance==0)
     foreach(var step in Hits[row.Hit])
       if(step.Kind=="object"&&step.State=="factor"||step.Kind is "hit" or "effect" or "offer" or "skip" or "selected" or "reserve" or "settle" or "publish" or "dealt")
         Include(step);
   if(row.Kind is "publish" or "receive" or "filter" or "field" or "skip"&&row.Signal>0){
     foreach(var step in Rows)
       if(step.Signal==row.Signal&&step.Kind is "grant" or "store" or "access")
         Include(step);
   }
   // Never infer a relationship by the display name, frame or serial alone.
   // In a partial recording the creator may be missing. Its unique sequence
   // still links the retained entries while another target stays separate.
   if(row.Cause>0&&row.Instance>0&&row.Kind is "capture" or "store" or "effect" or "refresh" or "expire" or "drop" or "access" or "offer" or "reserve")
     grants.Add(row.Cause);
   if(grants.Count!=0){
     var charges=new HashSet<int>();
     foreach(var step in Rows){
       if(step.Cause>0&&grants.Contains(step.Cause)&&step.Kind is "capture" or "effect" or "access" or "store" or "offer" or "reserve" or "skip" or "refresh" or "expire" or "drop"){
         keep.Add(step.Seq);
         if(step.Kind=="reserve")charges.Add(step.Seq);
         if(step.Kind=="store"||step.Kind=="access")Include(step);
       }else if(step.Kind=="settle"&&charges.Contains(step.Cause))keep.Add(step.Seq);
     }
   }
   return Rows.Where(x=>keep.Contains(x.Seq)||signals.Contains(x.Signal)&&x.Kind is "publish" or "field" or "receive" or "filter" or "skip").ToList();
 }
 internal TraceRow FirstDifference(int hit=0){
   var rows=hit>0?Hits[hit]:Rows;
   foreach(var h in rows.Where(x=>x.Asset=="rule").GroupBy(x=>x.Hit)){
     var first=h.FirstOrDefault(x=>x.IsDifference&&x.Native!=null);
     if(first==null)continue;
     var used=Hits[h.Key].Where(x=>x.Kind=="selected").Select(x=>x.Port).ToHashSet();
     // A changed optional port is only a candidate if it actually contributed
     // to this hit and this hit also diverged at a native checkpoint.
     return h.FirstOrDefault(x=>x.Seq<=first.Seq&&x.Baseline!=null&&x.Diverges&&used.Contains(x.Port))??first;
   }
   return null;
 }
 internal (TraceRow Prior,TraceRow Now,string Status) Compare(TraceRun prior){
   if(prior==null)return(null,null,"请先固定一份对照记录");
   if(!J.DeepEquals(Query,prior.Query))return(null,null,"采集范围、选项或样本编号不同，请使用相同设置");
   int i=0;
   while(i<Rows.Length&&i<prior.Rows.Length&&Rows[i].SameStep(prior.Rows[i]))i++;
   var a=prior.Rows.ElementAtOrDefault(i);var b=Rows.ElementAtOrDefault(i);
   bool lost=Dropped+prior.Dropped>0;
   string prefix=Meta["engine"].Str()!=prior.Meta["engine"].Str()?"引擎版本不同   ":Seed!=prior.Seed?"样本种子不同   ":"";
   if(a==null&&b==null)return(null,null,prefix+(lost?"保留区间一致，截断后无法比较":"已采集的指令和值一致"));
   if(a==null&&prior.Dropped>0||b==null&&Dropped>0)return(null,null,prefix+"一侧记录已截断，无法判断后续差异");
   return(a,b,prefix+"采集范围内首次差异");
 }
}
