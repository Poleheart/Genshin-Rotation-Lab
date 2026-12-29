namespace Rotation;

partial class MainWin {
 sealed class McpJob {
  internal readonly string Id=McpId();
  internal readonly CancellationTokenSource Cancel=new(TimeSpan.FromSeconds(45));
  internal string Kind="simulation",Source,Phase="queued",Failure,FailureCode,DocumentId,RequestId,Fingerprint,Owner;
  internal long? Revision;
  internal long Sequence;
  internal string[] Names=[];
  internal J Plan,Data;
  internal Obj Probe,Summary;
  internal Action Commit;
  internal string TempRoot;
  internal bool CleanupFailed;
  internal BlueprintDoc TraceGraph;
  internal FieldScene Field;
  internal WorkProfile Profile;
  internal string Study;
  internal Arr StudyRows=[],Verified;
  internal BagStudy Bag;
  internal J Fitted;
  internal string TraceMount;
  internal int Progress;
  internal bool UserCancelled,Published;
  internal int TimeoutSeconds=45;
  internal string WorkSession,InputDigest,PublishSkipped,GapChange;
  internal long? PublishedAt;
  internal bool Active=>Phase is "queued" or "running" or "cancelling";
  internal void Stop(){
   if(!Active)return;
   UserCancelled=true;Phase="cancelling";Cancel.Cancel();
  }
 }
 string mcpDebugId;
 readonly Dictionary<string,McpJob> mcpJobs=new();
 long mcpJobCounter;
 McpJob mcpWorking;
 internal bool McpClientOwns(string id)=>workGrant?.Owner==id||openDigest?.OwnsMcp(id)==true||GrantedDraft?.Pending?.Owner==id||mcpWorking?.Owner==id&&mcpWorking.Active;
 internal void ReleaseMcpClient(string id){
  if(workGrant is {} g&&g.Owner==id)RenewWorkSession(g,null);
  openDigest?.ClientLeft(id);
  if(GrantedDraft?.Pending?.Owner==id)GrantedDraft.Pending=null;
  foreach(var job in mcpJobs.Values.Where(j=>j.Owner==id&&j.Active))job.Stop();
 }
 Obj McpCloseClient(Obj args){
  ReleaseMcpClient(McpEditCommands.Text(args,"_client"));
  return new Obj{["closed"]=true};
 }
 void EnableMcpDebug(){
  if(!Mcp.Running||mcpDebugId!=null)return;
  mcpDebugId=McpId();Mcp.UpdateMode(McpMode);
 }
 void StopMcpDebug()=>StopMcpDebug(true);
 void StopMcpDebug(bool publish){
  mcpOptimizeId=null;mcpExport=null;
  EndMcpView();
  mcpDebugId=null;
  foreach(var job in mcpJobs.Values)job.Stop();
  mcpJobs.Clear();
  if(publish&&mcp?.Running==true)mcp.UpdateMode(McpMode);
 }
 void DropDraftJobs(){
  if(mcpCapturePane!=null&&mcpCapturePane==mcpDraft?.Pane)AllowMcpCapture(null);
  if(mcpExport?.Source.DocumentId!=null&&mcpExport.Source.WorkSession==null)mcpExport=null;
  foreach(var job in mcpJobs.Values.Where(x=>x.DocumentId!=null&&x.WorkSession==null).ToArray()){
   job.Stop();mcpJobs.Remove(job.Id);
  }
 }
 void RequireMcpDebug(Obj args){
  if(WorkOtherClient(args)||mcpDebugId==null||McpText(args,"debugId")!=mcpDebugId)
   throw new McpException("permission_denied","请在桌面 MCP 面板另行开启辅助调试，并使用本次 get_context 返回的 debugId");
 }
 McpJob RequireJob(Obj args,string key="jobId",bool completed=false){
  RequireMcpDebug(args);
  if(!mcpJobs.TryGetValue(McpEditCommands.Text(args,key),out var job))throw new McpException("job_not_found","任务不存在、已过期或不属于本次调试授权");
  if(completed&&(job.Phase!="completed"||job.Data==null||job.Kind!="simulation"))
   throw new McpException("result_unavailable","需要一个已完成的模拟任务");
  return job;
 }
 McpJob McpRunFrom(Obj args)=>args?.ContainsKey("runId")==true?RequireJob(args,"runId",true):null;
 Obj McpJobSummary(McpJob job){
  var value=new Obj{["jobId"]=job.Id,["kind"]=job.Kind,["status"]=job.Phase,["progress"]=job.Progress,["source"]=job.Source};
  if(job.Revision!=null){value["documentId"]=job.DocumentId;value["revision"]=job.Revision.Value;}
  if(job.WorkSession!=null){
   value["stale"]=job.DocumentId!=WorkDocument||(job.PublishedAt??job.Revision)!=planRevision;
   value["published"]=job.Published;
   value["publishSkipped"]=job.PublishSkipped;
   value["timeoutSeconds"]=job.TimeoutSeconds;
  }
  if(job.CleanupFailed)value["temporaryCleanupFailed"]=true;
  if(job.Failure!=null)value["error"]=new Obj{["code"]=job.FailureCode,["message"]=job.Failure};
  if(job.Phase=="completed"){
   if(job.Kind=="simulation")value["runId"]=job.Id;
   value["result"]=job.Summary.Copy();
  }
  ReviewGapJob(job,value);
  return value;
 }
 Obj McpJobQuery(string command,Obj args){
  var job=RequireJob(args);
  if(command=="cancel_job"){
   if(job.Owner!=McpText(args,"_client"))throw new McpException("permission_denied","只能取消本客户端发起的任务。其他任务请从桌面取消");
   job.Stop();
  }
  return McpJobSummary(job);
 }
 McpJob ReplayedJob(Obj args,string kind){
  RequireMcpDebug(args);
  string request=McpEditCommands.Text(args,"requestId",96),fingerprint=McpFingerprint(kind,args);
  var prior=mcpJobs.Values.FirstOrDefault(x=>x.RequestId==request);
  if(prior!=null&&prior.Fingerprint!=fingerprint)throw new McpException("request_conflict","请求编号已用于不同参数");
  if(prior==null&&mcpWorking!=null)throw new McpException("job_busy","同一时刻只能执行一个临时任务，请稍后重试");
  return prior;
 }
 Obj StartMcpJob(McpJob job,Obj args,Func<CancellationToken,Task> run){
  job.Owner=McpText(args,"_client");job.RequestId=McpEditCommands.Text(args,"requestId",96);job.Fingerprint=McpFingerprint(job.Kind,args);
  // Dictionary slots are reused after removal. Prune by submission order.
  while(mcpJobs.Count>=4){
   var oldest=mcpJobs.Values.MinBy(item=>item.Sequence);
   if(mcpTraceJob==oldest)mcpTraceWindow?.Close();
   if(mcpExport?.Source==oldest)mcpExport=null;
   mcpJobs.Remove(oldest.Id);
  }
  job.Sequence=++mcpJobCounter;
  mcpWorking=job;mcpJobs.Add(job.Id,job);
  _=CompleteMcpJob(job,run);
  return McpJobSummary(job);
 }
 async Task CompleteMcpJob(McpJob job,Func<CancellationToken,Task> run){
  try{
   job.Phase="running";job.Progress=10;
   await Task.Run(async ()=>{
    // Node's finally cannot run if its process is killed. Keep every
    // simulation, optimizer and package in an editor-owned directory.
    var temp=Directory.CreateTempSubdirectory("rotation-mcp-job-");
    job.TempRoot=temp.FullName;
    try{await run(job.Cancel.Token);}
    finally{
     for(int attempt=0;attempt<6;attempt++){
      try{temp.Delete(true);break;}
      catch(DirectoryNotFoundException){break;}
      catch(Exception e)when(e is IOException or UnauthorizedAccessException){
       if(attempt==5)job.CleanupFailed=true;else await Task.Delay(40*(attempt+1));
      }
     }
    }
   },job.Cancel.Token);
   job.Cancel.Token.ThrowIfCancellationRequested();
   // The commit is the only external effect, on the dispatcher after the
   // final cancellation and one-use permission check.
   job.Commit?.Invoke();
   job.Phase="completed";job.Progress=100;
  }catch(Exception ex){
   if(job.Cancel.IsCancellationRequested){
    job.Phase=job.UserCancelled?"cancelled":"timed_out";
    job.FailureCode=job.UserCancelled?"cancelled":"timeout";job.Failure=job.UserCancelled?"已取消任务":$"已超过 {job.TimeoutSeconds} 秒时间预算";
   }else{
    job.Phase="failed";job.FailureCode=ex is McpException failure?failure.Code:job.Kind+"_failed";
    job.Failure=ex.Message.Length>550?ex.Message[..550]:ex.Message;
   }
   job.Data=null;job.Plan=null;
  }finally{
   job.Commit=null;
   job.Cancel.Dispose();
   if(mcpWorking==job)mcpWorking=null;
   if(mcp?.Running==true)Mcp.Notify();
  }
 }
 static int TrialInt(Obj args,string key,int fallback,int min,int max){
  if(!args.ContainsKey(key))return fallback;
  return McpEditCommands.Int(args,key,min,max);
 }
 static void McpSteps(Obj args,J p){
  if(args["steps"]==null)return;
  if(args["steps"] is not Arr {Count:>0 and <=64} steps)throw McpEditCommands.Bad("临时动作列表须为 1 至 64 步");
  var temporary=new Arr();
  foreach(var row in steps){
   if(row is not Obj step)throw McpEditCommands.Bad("动作必须是对象");
   string key=McpEditCommands.Text(step,"key",32);
   if(!Regex.IsMatch(key,@"^[a-z][a-z0-9_]*$"))throw McpEditCommands.Bad("动作编号无效");
   int who=McpEditCommands.Int(step,"who",0,p["team"].AsArray().Count-1);
   int times=TrialInt(step,"times",1,1,key=="wait"?3600:50),zone=TrialInt(step,"zone",1,0,2);
   string parameters=McpText(step,"params");
   if(parameters.Length>240||!Regex.IsMatch(parameters,@"^[a-zA-Z0-9_.=, -]*$"))throw McpEditCommands.Bad("请只传动作参数");
   temporary.Add(new Obj{["key"]=key,["who"]=who,["times"]=times,["zone"]=zone,["params"]=parameters});
  }
  p["steps"]=temporary;p["script"]="";p["custom"]=false;
 }
 static J McpExamplePlan(string example){
  string path=example switch{
   "zone"=>Path.Combine("03H","zone-local.json"),
   "quill"=>Path.Combine("03H","quill-local.json"),
   "fields"=>Path.Combine("05B","overlap-plan.json"),
   "reaction"=>Path.Combine("06","lumen-plan.json"),
   _=>throw new McpException("unsupported_capability","当前版本没有此试排样例")
  };
  string file=Path.Combine(Root,"examples",path);
  if(!File.Exists(file))throw new McpException("unsupported_capability","发布目录缺少所选示例，请使用完整安装目录");
  return J.Parse(File.ReadAllText(file));
 }
 static void McpZonePlan(J p,string layout){
  if(layout is not ("same" or "independent"))throw McpEditCommands.Bad("乘区可选 same 或 independent");
  var mods=p["team"][0]["pieces"][0]["modifiers"].AsArray();
  var copy=mods[0].Copy();copy["mount"]="mcp_zone_30";copy["name"]="第二项 30%";copy["inputs"][0]["value"]=30;
  copy["spec"]["rules"][0]["do"][0]["spawn"]["effects"][0]["source"]["provide"]["port"]=layout=="same"?"zone":"zoneB";
  mods.Add(copy);
 }
 // Re-evaluate the engine's actual first-hit contributions with a standard
 // 1,000 baseline. The complete simulation damage is reported separately.
 static async Task<Obj> McpProbeZones(J p,J data,CancellationToken token){
  if(data["ruleHits"].At(0) is not {} first)return null;
  var frozen=first.Copy();var inputs=frozen["inputs"];
  foreach(string key in new[]{"baseBonus","flat","universalBonus","defAdj","ignoreDef","resistance","critDamage","weakPoint","elevation"})inputs[key]=0;
  foreach(string key in new[]{"talent","elementBonus","critRate","group"})inputs[key]=1;
  inputs["scaling"]=1000;inputs["actorLevel"]=90;inputs["targetLevel"]=90;inputs["roll"]=.7;
  var request=new Obj{["op"]="preview",["source"]=p["rules"]["package"]["source"].Copy(),["frozen"]=frozen};
  var preview=await Bridge("rules",null,new Obj{["request"]=request},token);
  return new Obj{["baseline"]=1000,["value"]=preview["value"].Copy(),["actualFirstHit"]=first["formula"].Copy(),
   ["contributions"]=McpArr(first["contributions"].AsArray().Select(c=>new Obj{["port"]=c["port"].Str(),["value"]=c["value"].D()}))};
 }
 static void McpConfigureTrial(Obj args,J p,string source){
  int seconds=TrialInt(args,"duration",Math.Clamp(p["duration"].I(12),1,60),1,60);
  p["duration"]=seconds;p["fixedSeed"]=TrialInt(args,"seed",12345,1,int.MaxValue);
  p["iterations"]=TrialInt(args,"iterations",1,1,4);
  if(p["monster"]?["id"].I()==9){
   PrepareBossFields(p);
   if(args.ContainsKey("targets")&&args["targets"].D()!=6)throw new McpException("invalid_argument","本体与 5 只冲鸭机关共享一场遭遇，不能单独修改数量");
  }else p["targets"]=TrialInt(args,"targets",Math.Clamp(p["targets"].I(1),1,5),1,5);
  p["cycles"]=TrialInt(args,"cycles",Math.Clamp(p["cycles"].I(1),1,12),1,12);
  McpSteps(args,p);
  string mode=McpText(args,"ruleMode","native");
  bool trace=McpFlag(args,"trace",false);
  if(mode=="native"){
   p.AsObject().Remove("rules");
  }else{
   if(mode is not ("compare" or "local")||p["rules"]?["package"]==null)
    throw new McpException("unsupported_capability","所选副本没有可用于对照或局部结算的规则包");
   p["rules"]["mode"]=mode;p["rules"]["trace"]=trace;
  }
  if(source=="zone"){
   if(mode!="local"||!trace)throw McpEditCommands.Bad("乘区试排须明确指定 ruleMode=local 和 trace=true");
   McpZonePlan(p,McpText(args,"zoneLayout","same"));
  }
 }
 Obj McpSimulate(Obj args){
  if(ReplayedJob(args,"simulation") is {} previous)return McpJobSummary(previous);
  string source=McpText(args,"source","current");
  var draft=GrantedDraft;
  J snapshot=null,actor=null;BlueprintDoc graph=null;string slot=null;
  if(source is "draft" or "original"){
   if(draft==null||draft.Grant!=McpText(args,"sessionId")||draft.DocumentId!=McpText(args,"documentId"))
    throw new McpException("permission_denied","需同时授权选中的角色草稿和辅助调试");
   int revision=McpEditCommands.Int(args,"baseRevision",0,int.MaxValue);
   if(draft.Session.Revision!=revision||draft.Pane.EditingChildOrDragging)throw RevisionConflict(draft.Session,revision);
   if(draft.Actor==null)throw new McpException("unsupported_capability","试排需要角色挂载位，请在桌面选择霜印示例或工坊角色副本");
   if(source=="draft"&&draft.Session.Issues.Any(i=>i.Level==IssueLevel.Error))throw new McpException("invalid_graph","需要先修复草稿诊断");
   snapshot=db["presets"][3].Copy();actor=draft.Actor.Copy();slot=draft.Slot;
   if(source=="draft")graph=Blueprint.CopyGraph(draft.Session.Doc);
  }else if(source=="current")snapshot=plan.Copy();
  else if(source is not ("zone" or "quill" or "fields" or "reaction"))throw new McpException("unsupported_capability","没有这种试排来源");
  var teamNames=people.ToDictionary(x=>x.Key,x=>x.Value["name"].Str());
  var job=new McpJob{Source=source,DocumentId=actor==null?null:draft.DocumentId,Revision=actor==null?null:draft.Session.Revision};
  return StartMcpJob(job,args,async token=>{
   var p=snapshot??McpExamplePlan(source);
   if(source=="quill")MountMcpQuill(job,p);
   if(actor!=null){
    if(graph!=null)ActorLibrary.Attach(actor,slot,graph);
    var member=await ActorLibrary.Compile(actor,token);
    p=SingleActorPlan(member,p);
   }
   token.ThrowIfCancellationRequested();
   McpConfigureTrial(args,p,source);
   await ConfigureMcpElements(p,args,token);
   job.Names=p["team"].AsArray().Select(m=>m["avatar"]?["name"]?.Str()??teamNames.GetValueOrDefault(m["id"].Str(),m["id"].Str())).ToArray();
   await Bridge("check",p,null,token,job.TempRoot);
   job.Progress=30;
   bool capture=McpFlag(args,"fieldTrace",source=="fields");
   var flags=new Obj{["spatial"]=true};if(capture)flags["debug"]=new Obj();
   var data=await Bridge(capture?"debug":"run",p,flags,token,job.TempRoot);
   token.ThrowIfCancellationRequested();job.Progress=90;
   if(data["frames"].AsArray().Count>3602)throw new McpException("budget_exceeded","结果超过 3600 帧，请缩短时长");
   job.Data=data;job.Plan=p;
   if(source=="zone")job.Probe=await McpProbeZones(p,data,token);
   job.Summary=new Obj{["title"]=p["title"].Str(),["seed"]=p["fixedSeed"].I(),["inputDigest"]=McpHash(p.ToJsonString()),
    ["iterations"]=data["iterations"].I(),["seconds"]=data["seconds"].D(),["frames"]=data["frames"].AsArray().Count,["total"]=data["total"].D(),
    ["dps"]=data["dps"].D(),["hitCount"]=data["hits"].AsArray().Count,["ruleMode"]=p["rules"]?["mode"]?.Str()??"native",
    ["ruleHash"]=data["ruleRun"]?["hash"].Copy(),["trace"]=data["ruleRun"]?["trace"]?.Yes()??false,["formulaProbe"]=job.Probe.Copy(),
    ["elementMode"]=p["elementRules"]?["mode"]?.Str()??"native",["elementHash"]=data["elementRun"]?["hash"].Copy(),
    ["elementTrace"]=data["elementRun"]?["trace"]?.Yes()??false,["fieldTrace"]=data["trace"]!=null,
    ["targets"]=p["targets"].I(),["cycles"]=p["cycles"].I(),["team"]=McpStrings(job.Names),["warnings"]=data["warnings"].Copy()};
  });
 }
 Obj McpCompare(Obj args){
  var left=RequireJob(args,"leftRunId",true);var right=RequireJob(args,"rightRunId",true);
  var a=left.Data;var b=right.Data;
  var lf=a["frames"].AsArray();var rf=b["frames"].AsArray();int? first=null;
  for(int f=0;f<Math.Max(lf.Count,rf.Count);f++)if(!J.DeepEquals(lf.At(f),rf.At(f))){first=f;break;}
  var lh=a["hits"].AsArray();var rh=b["hits"].AsArray();int differing=0;Obj firstHit=null;
  for(int i=0;i<Math.Max(lh.Count,rh.Count);i++){
   var x=lh.At(i);var y=rh.At(i);
   if(x!=null&&y!=null&&Enumerable.Range(0,8).All(col=>J.DeepEquals(x.At(col),y.At(col))))continue;
   differing++;firstHit??=new Obj{["index"]=i,["left"]=x==null?null:McpHit(x.AsArray(),i,false,left.Names),["right"]=y==null?null:McpHit(y.AsArray(),i,false,right.Names)};
  }
  return new Obj{["leftRunId"]=left.Id,["rightRunId"]=right.Id,["sameSeed"]=left.Plan["fixedSeed"]!=null&&left.Plan["fixedSeed"].D()==right.Plan["fixedSeed"].D(),
   ["firstDifferentFrame"]=first,["firstDifferentHit"]=firstHit,["changedHitCount"]=differing,["damageDelta"]=b["total"].D()-a["total"].D(),
   ["dpsDelta"]=b["dps"].D()-a["dps"].D(),["leftProbe"]=left.Probe.Copy(),["rightProbe"]=right.Probe.Copy()};
 }
}
