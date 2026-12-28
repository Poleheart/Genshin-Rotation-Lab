namespace Rotation;

partial class MainWin {
 const int GapSampleLimit=8,GapToleranceLimit=180;
 int GapWait(J source,GapSpot spot){
  var s=source["steps"]?.At(spot.Index-1);
  return spot.Repeat==1&&s!=null&&s["key"].Str()=="wait"&&Zone(s)==Zone(source["steps"][spot.Index])?s["times"].I():0;
 }
 static bool GapBound(J p,J row)=>row?["sid"].Str() is {Length:>0} sid&&p["interactive"] is Obj t&&
  new[]{"moves","aims"}.Any(k=>(t[k] as Arr??[]).Any(e=>e["bind"].Str()==sid));
 static void ValidateGap(J p,GapSpot spot,int samples,long seed){
  var steps=WorkSteps(p);
  WorkRequire(spot.Index>=0&&spot.Index<steps.Count,"找不到要试排的动作。");
  var s=steps[spot.Index];
  WorkRequire(s["key"].Str() is not ("wait" or "returnpos"),"请选择等待后的实际动作。");
  WorkRequire(spot.Cycle>=1&&spot.Cycle<=Math.Max(1,p["cycles"].I(1))&&spot.Repeat>=1&&spot.Repeat<=s["times"].I(1),"所选轮次或重复次数不存在。");
  WorkRequire(samples is >=1 and <=GapSampleLimit&&seed is >=1 and <=uint.MaxValue,"试排使用 1 至 8 组配对样本和正整数种子。");
  WorkRequire(p["duration"].D()>0&&p["duration"].D()<=MaxPlanSeconds&&steps.Count<=MaxActionSteps,"排轴时长或动作数超出试排范围。");
  WorkRequire(!InputTape.Enabled(p)&&!steps.Any(a=>a["at"].I()>0||a["press"]!=null||a["release"]!=null),
    "当前使用交互轨道或固定输入帧，请在交互排轴里局部重录。","fixed_inputs");
  WorkRequire(spot.Repeat==1||!GapBound(p,s),"重复动作绑定了轨道，不能将同一段走位拆到两行。","bound_step");
 }
 List<GapCandidate> GapOptions(J source,GapSpot spot,GapSample baseline){
  var first=baseline.Find(spot);
  WorkRequire(first is {Start:>=0},"所选动作在首个种子下未完成起手。请核对轮次、种子和战斗时长。","gap_not_executed");
  int time=GapWait(source,spot);
  WorkRequire(first.Blocked>0||time>0,"这里没有动作锁以外的等待。请换一项冷却、能量或切人等待。","no_gap");
  var row=source["steps"][spot.Index];
  int zone=Zone(row);
  int owner=spot.Auto||first.Key=="swap"?baseline.Owner:first.Actor;
  WorkRequire(source["team"].At(owner)!=null,"无法确定等待时的前台角色。","unknown_actor");
  bool front=spot.Repeat==1&&owner==first.Actor&&!spot.Auto&&first.Key!="swap";
  var choices=new List<GapCandidate>();
  static Obj Op(string key,params (string,J)[] fields)=>McpObj(("op","rotation."+key),("parameters",McpObj(fields)));
  void Fill(int n,bool combo){
   var ops=new Arr();
   int at=spot.Index;
   if(spot.Repeat>1){
    ops.Add(Op("copy",("rows",new Arr(at)),("zone",zone),("gap",at+1)));
    ops.Add(Op("count",("index",at),("times",spot.Repeat-1)));
    ops.Add(Op("count",("index",at+1),("times",row["times"].I()-spot.Repeat+1)));at++;
   }
   int added=combo?2*n:1;
   for(int i=0;i<added;i++)
    ops.Add(Op("insert",("who",owner),("zone",zone),("key",i%2==0?"attack":"charge"),("gap",at+i),("times",combo?1:n)));
   var patch=new GapPatch((combo?"az":"a")+n,combo?("普攻接重击 × "+n):("普通攻击 × "+n),spot,ops,added,SwapFirst:front,Owner:owner);
   choices.Add(new(patch));
  }
  for(int n=1;n<=3;n++)Fill(n,false);
  for(int n=1;n<=3;n++)Fill(n,true);
  if(time>0){
   if(time>1)choices.Add(new(new("shorten","等待缩至 "+(time/2)+" 帧",spot,
     new Arr(Op("count",("index",spot.Index-1),("times",time/2))),Shorten:time-time/2)));
   var remove=new GapCandidate(new("remove","去掉前 "+time+" 帧等待",spot,
    new Arr(Op("remove",("rows",new Arr(spot.Index-1)))),Shorten:time,Remove:true));
   if(GapBound(source,source["steps"][spot.Index-1]))remove.Failure="等待绑定了走位或朝向，删除会移除轨道。本候选已跳过。";
   choices.Add(remove);
  }
  return choices;
 }
 J ApplyGapPatch(J original,GapPatch patch){
  var trial=original.Copy();
  foreach(var c in patch.Commands)ExecuteWork(trial,c["op"].Str(),c["parameters"].AsObject());
  InputTape.Reconcile(trial);
  WorkRequire(J.DeepEquals(original["interactive"],trial["interactive"]),"本次改动会改变附属轨道。请先检查绑定。","bound_step");
  return trial;
 }
 readonly record struct GapProgress(int Done,int Total,long Seed,string Label);
 async Task<GapReport> TrialGaps(J snapshot,GapSpot spot,int count,long seed,CancellationToken token,
  Action<GapProgress> progress=null,string temp=null){
  ValidateGap(snapshot,spot,count,seed);
  int manual=GapWait(snapshot,spot),done=0,total=count*(7+(manual>1?2:manual));
  var originals=new List<GapSample>();
  List<GapCandidate> options=null;
  async Task<GapSample> Run(J input,long next,GapSpot pick){
   token.ThrowIfCancellationRequested();
   var doc=input.Copy();doc["iterations"]=1;doc["fixedSeed"]=next;
   var output=await Bridge("run",doc,null,token,temp,WorkReportBytes);
   token.ThrowIfCancellationRequested();
   return GapSample.Read(next,output,pick,doc);
  }
  for(int i=0;i<count;i++){
   long next=(seed-1+i)%uint.MaxValue+1;
   progress?.Invoke(new(done,total,next,"原排轴"));
   var baseline=await Run(snapshot,next,spot);
   originals.Add(baseline);done++;
   options??=GapOptions(snapshot,spot,baseline);
   foreach(var c in options){
    token.ThrowIfCancellationRequested();
    progress?.Invoke(new(done,total,next,c.Patch.Label));
    if(c.Failure==""){
     try{
      var candidate=Dispatcher.CheckAccess()?ApplyGapPatch(snapshot,c.Patch):
       await Dispatcher.InvokeAsync(()=>ApplyGapPatch(snapshot,c.Patch),DispatcherPriority.Background,token);
      var sample=await Run(candidate,next,c.Patch.Map(spot).Value);
      c.Pairs.Add(GapPair.Compare(baseline,sample,c.Patch,manual,i==0));
     }catch(Exception ex)when(ex is not (OperationCanceledException or OutOfMemoryException)){
      token.ThrowIfCancellationRequested();
      c.Failure=ex is McpException or InvalidDataException?ex.Message:"此组动作无法完成模拟。请单独检查该角色的动作条件。";
     }
    }
    done++;
   }
  }
  token.ThrowIfCancellationRequested();
  progress?.Invoke(new(done,total,seed,"已完成"));
  var anchor=originals[0].Find(spot);
  return new(spot,anchor.Reason!=""?anchor.Reason:"显式等待",seed,manual,originals,options);
 }
}
