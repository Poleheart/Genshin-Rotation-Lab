namespace Rotation;

partial class MainWin {
 McpJob WorkStudyJob(WorkGrant g,string id){
  if(!mcpJobs.TryGetValue(id,out var job)||job.WorkSession!=g.Id||job.Owner!=g.Owner||job.DocumentId!=WorkDocument||job.Phase!="completed"||job.Study==null)
   throw new McpException("job_not_found","需要本次会话中已完成的实验任务");
  if(job.Profile!=null)WorkSelected(g,job.Profile.Id);
  return job;
 }
 static Obj StudyGoalRead(J goal){
  var row=goal.Copy().AsObject();
  if(row["path"]!=null){row["field"]=row["path"].Copy();row.Remove("path");}
  return row;
 }
 static J WorkStudyRequest(McpJob job,Obj settings,Func<string,J> holdout){
  var mode=job.Study;
  var cmd=mode switch{"measure"=>"fit-measure","inputs"=>"fit-catalog",_=>mode};
  var q=new Obj{["cmd"]=cmd,["plan"]=job.Plan.Copy()};
  if(mode=="advice"){
   q["cmd"]="rotation-advice";q["settings"]=settings;
   return q;
  }
  if(mode=="inputs"){
   if(settings["validationRunId"]!=null)q["validation"]=new Obj{["plan"]=holdout(settings["validationRunId"].Str())};
   return q;
  }
  if(mode=="fields"){
   foreach(var (k,v) in settings)q[k]=v.Copy();
   return q;
  }
  if(settings["pieces"] is Arr pieces){
   StudyPieces(pieces);settings["verify"]??=settings["samples"].Copy();
   WorkRequire(settings["verify"].I()>=settings["samples"].I(),"复核样本数不能少于初筛");
  }
  if(settings["goals"] is Arr goals)settings["goals"]=StudyGoals(goals,mode,job.Plan);
  if(mode=="fit"){
   foreach(var v in settings["variables"].AsArray()){
    WorkCheck(v as Obj,StudyVarFields());WorkRequire(v["min"].D()<=v["max"].D(),"反演下限不能超过上限");
   }
   if(settings["validation"] is Obj validation){
    WorkCheck(validation,HoldoutFields());
    var other=holdout(validation["runId"].Str());
    var group=WorkSubset(validation,"samples","seed");group["goals"]=StudyGoals(validation["goals"].AsArray(),"fit",other);
    group["plan"]=other;q["validation"]=group;settings.Remove("validation");
   }
  }
  settings["budget"]??=60;
  q["settings"]=settings;return q;
 }
 async Task RunWorkStudy(McpJob job,Obj request,CancellationToken token){
  J answer;
  if(job.Study=="optimize"){
   request["cmd"]="bounds";
   try{await OptimizeRequest(request,token,_=>{},job.TempRoot);}
   catch(Exception ex)when(!token.IsCancellationRequested){throw new McpException("invalid_substats",ex.Message);}
   token.ThrowIfCancellationRequested();request["cmd"]="optimize";
  }
  answer=await OptimizeRequest(request,token,progress=>{
   int n=progress["done"].I(),all=Math.Max(1,progress["limit"].I());
   job.Progress=Math.Clamp(progress["stage"].Str()=="复核"?80+18*n/all:15+65*n/all,10,98);
  },job.TempRoot);
  var summary=new Obj();var rows=job.StudyRows;
  switch(job.Study){
   case "advice":
    summary=answer["summary"].Copy().AsObject();job.StudyRows=answer["rows"].Copy().AsArray();
    break;
   case "fields":
    summary["frame"]=request["frame"].I();
    foreach(var (kind,keys,labels) in new[]{("stat","stats","aliases"),("frame","frames","frameNames")}){
     int i=0;foreach(var field in answer[keys].AsArray()){
      var row=McpObj(("kind",kind),("field",field.Copy()),("label",answer[labels].At(i++).Str()));
      if(kind=="frame")row["frame"]=request["frame"].I();rows.Add(row);
     }
    }
    break;
   case "bounds":job.StudyRows=answer.AsArray();break;
   case "inputs":summary=WorkSubset(answer,"same");job.StudyRows=answer["parameters"].Copy().AsArray();break;
   case "measure":summary=answer.AsObject();break;
   case "optimize":
    summary=WorkSubset(answer,"base","meta","size","count","exhaustive","verify","evaluationSeed");
    summary["goals"]=McpArr(request["settings"]["goals"].AsArray().Select(StudyGoalRead));
    job.StudyRows=answer["finalists"].Copy().AsArray();break;
   case "fit":
    var report=answer["report"];summary=WorkSubset(report,"algorithm","valid","failed","ties","budget","variables","leaders","bestTrial","training","validation","warnings");
    foreach(string key in new[]{"training","validation"})if(summary[key]?["goals"] is Arr series)summary[key]["goals"]=McpArr(series.Select(StudyGoalRead));
    job.StudyRows=report["trials"].Copy().AsArray();job.Fitted=answer["trainPlan"].Copy();
    break;
  }
  job.Summary=summary;
 }
 Obj StartWorkStudy(Obj args){
  var g=RequireWork(args);
  return WorkOnce("start_workbench_study",args,g,()=>{
   WorkRevision(args,false);
   WorkRequire(mcpWorking==null,"请先等待或取消当前任务","job_busy");
   WorkRequire(mcpOptimizeId!=null&&mcpDebugId!=null,"当前档位不允许实验","permission_denied");
   var mode=McpText(args,"mode");var settings=args["settings"]?.Copy() as Obj;
   WorkCheck(settings,StudyFields(mode));
   var draft=args.ContainsKey("changeId")||args.ContainsKey("digest")?WorkPending(g,args):null;
   WorkRequire(draft==null||!args.ContainsKey("runId"),"请选择待应用提案或已完成试排之一");
   J FromRun(string key){
    var r=WorkRun(g,key);WorkRequire(r.Revision==planRevision||r.PublishedAt==planRevision,"试排已过期，请基于当前修订重新运行","revision_conflict");
    if(r.Profile!=null)WorkSelected(g,r.Profile.Id);return r.Plan.Copy();
   }
   var from=args.ContainsKey("runId")?McpText(args,"runId"):null;
   var input=from!=null?FromRun(from):(draft?.After??plan).Copy();
   WorkRequire(!input["custom"].Yes(),"当前只允许结构化动作方案","script_mode");
   var job=new McpJob{Kind="study",Study=mode,Source=mode,DocumentId=WorkDocument,Revision=planRevision,WorkSession=g.Id,
    Profile=from!=null?mcpJobs[from].Profile:draft?.Profile,Plan=input,TimeoutSeconds=WorkTimeout};
   if(job.Profile!=null)WorkSelected(g,job.Profile.Id);
   if(mode is not ("verify" or "inputs")){
    // Advice chooses the sample count from the goal unless explicitly supplied.
    if(mode!="advice")settings["samples"]??=1;
    settings["seed"]??=input["fixedSeed"]?.Copy()??(mode=="advice"?74581:12345);
    if(mode is "optimize" or "bounds")WorkRequire(settings["seed"].D()<=int.MaxValue,"副词条优化种子应在 1 至 2147483647 之间，请显式传 seed");
   }
   BagStudy bag=null;J selected=null;Obj request=null;
   if(mode=="inventory")bag=PrepareWorkBag(g,job,settings);
   else if(mode=="verify"){
    WorkRequire(draft==null&&from==null,"背包复核使用原任务的冻结排轴，请勿另指定来源");
    var search=WorkStudyJob(g,settings["jobId"].Str());bag=search.Bag;
    WorkRequire(bag!=null,"请指定 inventory 任务");
    WorkRequire(search.Revision==planRevision,"当前方案已改变，请重新试配","revision_conflict");
    selected=bag.Candidates.At(settings["index"].I());WorkRequire(selected!=null,"候选行不存在");
    job.Profile=bag.Profile;job.Plan=search.Plan.Copy();
   }else request=WorkStudyRequest(job,settings,FromRun).AsObject();
   if(mode=="advice"&&from==null&&draft==null&&!settings.ContainsKey("events")&&!settings.ContainsKey("validationEvents")&&
      CurrentRecording is {} selectedRecording)
    request["desktopRecording"]=selectedRecording.Snapshot();
   job.InputDigest=McpHash(job.Plan.ToJsonString());
   job.Cancel.CancelAfter(TimeSpan.FromSeconds(WorkTimeout));
   return StartMcpJob(job,args,async token=>{
    if(bag!=null)await RunBagStudy(job,bag,selected,token);else await RunWorkStudy(job,request,token);
    job.Summary["mode"]=mode;job.Summary["rows"]=job.StudyRows.Count;job.Summary["previewOnly"]=true;
    job.Summary["inputDigest"]=job.InputDigest;
    if(settings["seed"]!=null&&mode!="advice"){job.Summary["seed"]=settings["seed"].Copy();job.Summary["samples"]=settings["samples"].Copy();}
   });
  });
 }
 Obj ReadWorkStudy(Obj args){
  var job=WorkStudyJob(RequireWork(args),McpText(args,"jobId"));
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",25,1,100);
  string query=McpText(args,"query");int count=0;var items=new Arr();
  for(int i=0;i<job.StudyRows.Count;i++){
   var row=job.StudyRows[i];if(query!=""&&!row.ToJsonString().Contains(query,StringComparison.OrdinalIgnoreCase))continue;
   if(count++>=offset&&items.Count<limit)items.Add(McpObj(("index",i),("row",row.Copy())));
  }
  return McpObj(("mode",job.Study),("summary",job.Summary.Copy()),("stale",planRevision!=job.Revision),("items",items),("total",count),("nextOffset",McpNextOffset(offset,items.Count,count)));
 }
 void RegisterWorkStudy(Action<PlanOp> add){
  add(new("study.candidate","采纳已复核的实验候选","优化与反演",[WorkString("jobId","实验任务",96,true),WorkInt("index","试排行号，录像用 0 时间版、1 顺序版、2 校时版、3 独立复验命中参数、4 持续长按、5 微调起手试验、6 连续等球试验",0,999),
    WorkBool("restoreSource","一并恢复实验输入方案")],(p,a)=>{
    var study=WorkStudyJob(workGrant,a["jobId"].Str());int i=a["index"].I();
    WorkRequire(study.Revision==planRevision,"方案已更改，请重新实验","revision_conflict");
    WorkRequire(a["restoreSource"].Yes()||study.InputDigest==McpHash(p.ToJsonString()),"当前批次与实验输入不同。先核对改动，需要时用 restoreSource 明确恢复冻结的实验输入","study_mismatch");
    J copy;
    if(study.Study=="optimize"){
     var candidate=study.StudyRows.At(i);WorkRequire(candidate!=null&&candidate["loss"].D()==0,"此候选不存在或仍有未满足的约束","candidate_unavailable");
     copy=WorkOptimized(study.Plan,candidate);
    }else if(study.Study=="advice"){
     try{copy=AdviceCopy(study.Plan,study.Summary,study.StudyRows,i);}
     catch(InvalidDataException ex){throw new McpException("candidate_unavailable",ex.Message);}
    }else if(study.Study=="verify"){
     WorkRequire(!study.Summary["readOnly"].Yes(),"单人普攻为只读练习，不能替换当前排轴。请用当前队伍试配。","candidate_unavailable");
     WorkRequire(study.Verified?.At(i)!=null,"候选未通过库存、约束或材料复核，或队伍不存在","candidate_unavailable");
     copy=study.Verified[i].Copy();
     copy["iterations"]=study.Plan["iterations"].Copy();copy["fixedSeed"]=study.Plan["fixedSeed"].Copy();
    }else if(study.Study=="fit"&&study.Fitted!=null){
     WorkRequire(i==0,"反演只支持采纳已复算的最优解");copy=study.Fitted.Copy();
     foreach(string key in new[]{"iterations","fixedSeed","title"})copy[key]=study.Plan[key].Copy();
    }else throw new McpException("candidate_unavailable","请使用 optimize、verify 或 fit 的已完成任务。背包候选需先复核");
    p.AsObject().Clear();foreach(var (key,value) in copy.Pairs())p[key]=value.Copy();
   },"使用候选前查看复核样本、反演误差和实际改动。所有修改仍需经方案预览和应用。"));
 }
}
