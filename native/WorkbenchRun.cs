namespace Rotation;

partial class MainWin {
 const int WorkTimeout=600,WorkReportBytes=160_000_000;
 static Obj WorkBudget()=>McpObj(("maxSeconds",MaxPlanSeconds),("maxIterations",NumberLimits("iterations").Max),("maxFrames",MaxPlanFrames),
  ("maxCycles",NumberLimits("cycles").Max),("maxTargets",NumberLimits("targets").Max),("concurrent",1),("timeoutSeconds",WorkTimeout),("retainedJobs",4),("maxResultBytes",WorkReportBytes));
 static Task<J> RunPlanModel(J snapshot,CancellationToken token,Obj capture=null,string tempRoot=null,bool workerInfo=false)=>
  Bridge(capture==null?"run":"debug",snapshot,new Obj{["series"]=true,["spatial"]=true,["debug"]=capture?.Copy(),["workerInfo"]=workerInfo},token,tempRoot,WorkReportBytes);
 void PauseReportViews(){
  if(workspace!=null)foreach(var area in workspace.Leaves())if(area.Live?.Content is BattlefieldPane field)field.Pause();
 }
 void InstallReport(J snapshot,J data,string before,long document,TraceRun recorded=null,string timing=""){
  actual=snapshot;result=data;reportedDocument=document;BindReport(recorded);RuleResult?.Invoke();
  dirty=plan.ToJsonString()!=before||planDocument!=document;
  string warn=string.Join("、",data["warnings"].AsArray().Select(s=>s.Str()));
  status.Foreground=B(dirty||warn.Length>0?Gold:Green);
  status.Text=dirty?"运行期间方案已修改，需重新运行":$"已模拟 {data["seconds"].D():0.##} 秒   ·   {data["iterations"]} 次{timing}    {warn}";
  if(recording!=null&&!dirty)status.Text+="   ·   "+recording.Summary;
  if(!dirty)Save();
 }
 void PublishWorkReport(McpJob job){
  WorkRequire(job.InputDigest==McpHash(plan.ToJsonString()),"试算输入与当前计划不符","run_mismatch");
  PauseReportViews();
  InstallReport(plan.Copy(),job.Data,plan.ToJsonString(),planDocument);
  job.Published=true;job.PublishedAt=planRevision;job.PublishSkipped=null;RefreshPlanStatus();
 }
 McpJob WorkRun(WorkGrant g,string id){
  if(g==null||!mcpJobs.TryGetValue(id,out var job)||job.WorkSession!=g.Id||job.Owner!=g.Owner||job.DocumentId!=WorkDocument||
    job.Kind!="simulation"||job.Phase!="completed"||job.Plan==null||job.Data==null)
   throw new McpException("job_not_found","需要本次工作台授权下的已完成模拟");
  return job;
 }
 void RegisterWorkRun(Action<PlanOp> add){
  add(new("plan.from_trial","从保留的试排恢复方案","方案",[WorkString("runId","工作台运行编号",96,true)],(p,a)=>{
   var run=WorkRun(workGrant,a["runId"].Str());
   WorkRequire((run.PublishedAt??run.Revision)==planRevision,"试排基于较早的方案，请基于当前修订重新试排","revision_conflict");
   p.AsObject().Clear();foreach(var (key,value) in run.Plan.Pairs())p[key]=value.Copy();
  },"用于对照后重新预览同一修订的较优方案。每项试排保留完整输入。"));
 }
 Obj StartWorkSimulation(Obj args){
  bool publish=McpFlag(args,"publish");var g=RequireWork(args,publish);
  return WorkOnce("run_workbench",args,g,()=>{
   WorkRevision(args,publish);
   bool trial=args.ContainsKey("changeId")||args.ContainsKey("digest");
   WorkRequire(!trial||!publish,"副本只可试算。采纳时用 apply_workbench 同时传 runId");
   WorkRequire(mcpDebugId!=null,"当前没有试排授权","permission_denied");
   WorkRequire(mcpWorking==null,"已有任务正在进行，请先等待或取消","job_busy");
   var draft=trial?WorkPending(g,args):null;
   if(draft?.Profile!=null)WorkSelected(g,draft.Profile.Id);
   if(args.ContainsKey("comparison")){
    WorkRequire(!publish,"成对复测只返回报告，不能覆盖当前结果。");
    return StartComparison(g,args,draft?.After);
   }
   var snapshot=(draft?.After??plan).Copy();
   WorkRequire(!snapshot["custom"].Yes(),"工作台试排只接受结构化动作，高级脚本请在桌面运行","script_mode");
   long report=reportRevision;
   var job=new McpJob{Profile=draft?.Profile,Source=trial?"workbench_preview":"workbench_current",DocumentId=WorkDocument,Revision=planRevision,
    WorkSession=g.Id,InputDigest=McpHash(snapshot.ToJsonString()),TimeoutSeconds=WorkTimeout,
    Names=snapshot["team"].AsArray().Select(m=>WorkActor(m)["name"].Str()).ToArray()};
   job.Cancel.CancelAfter(TimeSpan.FromSeconds(job.TimeoutSeconds));
   if(publish)job.Commit=()=>{
    if(g!=workGrant||job.Owner!=g.Owner||job.DocumentId!=WorkDocument||planRevision!=job.Revision||reportRevision!=report||
       busy||System.Windows.Interop.ComponentDispatcher.IsThreadModal||job.InputDigest!=McpHash(plan.ToJsonString())){
     job.PublishSkipped="桌面方案、结果或编辑状态已变化。保留本次试排，未替换桌面结果。";return;
    }
    PublishWorkReport(job);
   };
   return StartMcpJob(job,args,async token=>{
    await Bridge("check",snapshot,null,token,job.TempRoot);job.Progress=25;
    var data=await RunPlanModel(snapshot,token,tempRoot:job.TempRoot);
    token.ThrowIfCancellationRequested();job.Progress=90;
    WorkRequire(data["iterations"].I()==snapshot["iterations"].I()&&data["frames"] is Arr {Count:>0},"引擎返回的样本数或帧数据不完整","incomplete_run");
    job.Data=data;job.Plan=snapshot;
    job.Summary=McpObj(("title",snapshot["title"].Str()),("seed",snapshot["fixedSeed"].Copy()),("inputDigest",job.InputDigest),
     ("iterations",data["iterations"].I()),("seconds",data["seconds"].D()),("frames",data["frames"].AsArray().Count),
     ("total",data["total"].D()),("dps",data["dps"].D()),("hitCount",data["hits"].AsArray().Count),
     ("targets",snapshot["targets"].I()),("cycles",snapshot["cycles"].I()),("team",McpStrings(job.Names)),("warnings",data["warnings"].Copy()),
     ("ruleMode",snapshot["rules"]?["mode"]?.Str()??"native"),("elementMode",snapshot["elementRules"]?["mode"]?.Str()??"native"),
     ("sample",WorkSampleSummary(data)));
   });
  });
 }
 static Obj WorkSampleSummary(J data){
  var events=data["events"].AsArray();
  int actions=events.Count(e=>e[2].Str()=="草露与幻戏"&&e[3].Str().StartsWith("施放幻戏"));
  int regular=events.Count(e=>e[2].Str()=="草露与幻戏"&&e[3].Str().StartsWith("普通重击"));
  return McpObj(("enemySummary",data["enemySummary"]?.Copy()),("enemyBatch",data["enemyBatch"]?.Copy()),("enemyDefeat",data["enemyDefeat"]?.Copy()),("duckSample",data["duckSample"]?.Copy()),("neferSpecial",actions),("neferRegular",regular),("neferSpecialRatio",actions+regular==0?null:(J)((double)actions/(actions+regular))),
   ("note","幻戏、逐击、帧、事件、enemyDefeat 与 duckSample 来自回放样本。enemyBatch 按整批统计击破次数与成功用时（单位帧），伤害构成、能量与等待为整批统计。"));
 }
 Obj ReadWorkReport(Obj args){
  var job=McpRunFrom(args);var data=job?.Data??result;var names=job?.Names??chart.Names;
  WorkRequire(data!=null,"请先运行模拟","no_result");
  string section=McpText(args,"section");
  if(section=="difference")return ReadDifference(args,job);
  if(section is "explanations" or "actions" or "waits" or "contacts"){
   var review=DecisionsFor(data,names);
   var answer=review.Read(args);
   answer["runId"]=job?.Id;
   answer["reportRevision"]=job==null?(J)reportRevision:null;
   answer["planRevision"]=job==null?(J)decisionRevision:job.Revision;
   answer["stale"]=job==null?decisionRevision!=planRevision:job.DocumentId!=WorkDocument||(job.PublishedAt??job.Revision)!=planRevision;
   return answer;
  }
  WorkRequire(section is "events" or "sources" or "energy" or "bars" or "enemyActions" or "enemyDecisions","请选择战斗日志、伤害构成、能量、时间轴、敌人行动或选招");
  var source=data[section] as Arr??[];string query=McpText(args,"query");int actor=McpReadInt(args,"slot",-1),enemySlot=McpReadInt(args,"target",-1);
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",50,1,200);
  int from=McpReadInt(args,"fromFrame",0),to=McpReadInt(args,"toFrame",MaxPlanFrames);
  WorkRequire(from<=to,"帧范围的起点不能晚于终点");
  if(section=="enemyDecisions")limit=Math.Min(limit,8);
  int index=0,total=0;var rows=new Arr();
  string[] reasons=["能量不足","战技冷却","爆发冷却","切人冷却","冲刺冷却","体力不足","动作间隔"];
  foreach(var r in source){
   int row=index++;
   if(section is "enemyActions" or "enemyDecisions"){
    int active=r["actor"].I(),at=r["frame"].I();
    if(at<from||at>to||actor!=-1&&actor!=active||enemySlot!=-1&&enemySlot!=r["slot"].I())continue;
    string player=r["slot"].I()==0&&section=="enemyDecisions"?"":McpWho(names,active);
    if(query!=""&&!(r["enemy"].Str()+" "+r["name"]+" "+r["state"]+" "+r["node"]+" "+r["why"]+" "+player).Contains(query,StringComparison.OrdinalIgnoreCase)&&!(section=="enemyDecisions"&&EnemyChoice.Match(r,query)))continue;
    if(total++<offset||rows.Count>=limit)continue;
    var action=r.Copy();action["index"]=row;action["actorName"]=player;rows.Add(action);continue;
   }
   int who=r[section=="bars"?2:section=="events"?1:0].I();
   if(actor!=-1&&actor!=who)continue;
   if(section is "bars" or "events"&&(r[0].I()>to||r[section=="bars"?1:0].I()<from))continue;
   string name=McpWho(names,who);
   if(query!=""&&!(name+" "+string.Join(" ",r.AsArray().Select(v=>v.Str()))).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
   if(total++<offset||rows.Count>=limit)continue;
   var item=McpObj(("index",row),("slot",who),("name",name));
   switch(section){
    case "bars":item["start"]=r[0].I();item["end"]=r[1].I();item["action"]=r[3].Str();item["shortcut"]=r[4].Str();break;
    case "events":item=McpEvent(r.AsArray(),row,names);break;
    case "sources":item["source"]=r[1].Str();item["dps"]=r[2].D();item["meanHits"]=r[3].D();item["sharePercent"]=100*r[2].D()/Math.Max(1,data["dps"].D());break;
    case "energy":
     item["fieldSeconds"]=r[1].D();item["endingEnergy"]=r[2].D();var waits=new Obj();
     for(int i=0;i<reasons.Length;i++)waits[reasons[i]]=r.At(i+3).D();
     item["waitSeconds"]=waits;break;
   }
   rows.Add(item);
  }
  return McpObj(("section",section),("runId",job?.Id),("reportRevision",job==null?(J)reportRevision:null),("total",total),
    ("nextOffset",McpNextOffset(offset,rows.Count,total)),("items",rows),("sample",WorkSampleSummary(data)));
 }
}
