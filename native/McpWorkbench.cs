namespace Rotation;

partial class MainWin {
 const string WorkStage="M14";
 sealed record WorkChange(string Id,string Digest,long Revision,string Before,J After,Obj Review){
  internal bool Approved;
  internal WorkProfile Profile;
  internal WorkPages Pages;
 }
 sealed record WorkEntry(string Id,string Before,string After);
 sealed class WorkGrant(string mode,long doc){
  internal readonly string Id=McpId(),Mode=mode;
  internal readonly long Document=doc;
  internal string Owner;
  internal WorkProfile Profile;
  internal WorkChange Pending;
  internal WorkRecording Recording;
  internal WorkMod Mod;
  internal readonly HashSet<string> Published=[];
  internal WorkShelf Shelf=new();
  internal readonly Dictionary<string,ViewHistory> Layouts=new();
  internal bool Validating;
  internal readonly Stack<WorkEntry> Undo=new(),Redo=new();
  internal readonly Dictionary<string,(string Hash,Obj Reply)> Receipts=new();
  internal readonly Dictionary<string,string> Seen=new();
 }
 WorkGrant workGrant;
 bool workApplying;
 string WorkDocument=>"rotation:"+planDocument;
 string WorkModeName=>workGrant!=null?AccessName(workGrant.Mode):GrantedDraft!=null||mcpDebugId!=null?"自定义":"只读";
 void SetWorkMode(string mode){
  WorkRequire(mode is "read_only" or "experiment" or "collaborate" or "full","未知授权档位");
  if(mode!="read_only"&&!Mcp.Running){Mcp.Start(mode);return;}
  IssueWorkGrant(mode,null,mcpDraft?.Grant!=null||mode=="full");
 }
 void IssueWorkGrant(string mode,string owner,bool attached,bool publish=true){
  workGrant=null;
  mcpDraft?.Revoke();
  InventoryPreviewRevoke();
  StopMcpDebug(false);
  if(mode!="read_only"&&Mcp.Running){
   workGrant=new WorkGrant(mode,planDocument){Owner=owner};
   mcpDebugId=McpId();mcpOptimizeId=McpId();
   if(mode!="experiment")mcpViewId=McpId();
   if(mcpDraft!=null&&attached){
    mcpDraft.Grant=McpId();mcpDraft.Continuous=mode=="full";
   }
  }
  if(publish&&mcp?.Running==true)mcp.UpdateMode(McpMode);
 }
 void WorkPlanChanged(){
  var grant=workGrant;
  if(grant!=null)grant.Recording=null;
  if(grant==null||workApplying)return;
  if(grant.Document!=planDocument){RenewWorkSession(grant,grant.Owner);return;}
  grant.Pending=null;grant.Mod=null;grant.Undo.Clear();grant.Redo.Clear();
  mcp?.Notify();
 }
 bool WorkOtherClient(Obj args)=>workGrant?.Owner is {} owner&&owner!=McpText(args,"_client");
 Obj WorkContext(Obj args){
  var g=workGrant;
  bool other=WorkOtherClient(args);
  var pending=other?null:g?.Pending;
  return McpObj(("stage",WorkStage),("commandContract",RuntimeHealth.Contract),("runtime",RuntimeHealth.Latest?.Describe()),("documentId",WorkDocument),("revision",planRevision),("mode",g?.Mode??"read_only"),
   ("sessionId",other?null:g?.Id),("ownedByOtherClient",other),("busy",busy),("maxCommands",128),
   ("recording",other?null:CurrentRecording?.Description()),
   ("profile",other?null:g?.Profile?.Info()),("budget",WorkBudget()),("commandCount",WorkCommands.Count),("approvalRequired",g?.Mode=="collaborate"),
   ("canApply",!other&&!busy&&g?.Mode is "collaborate" or "full"),
   ("modPreview",other||g?.Mod==null?null:McpObj(("changeId",g.Mod.Id),("digest",g.Mod.Digest),("sourceDigest",g.Mod.Catalog),("baseRevision",g.Mod.Revision),("approved",g.Mod.Approved),("approvalRequired",g.Mod.NeedsApproval))),
   ("pending",pending==null?null:McpObj(("changeId",pending.Id),("digest",pending.Digest),("approved",pending.Approved))),
   ("undoId",other?null:g?.Undo.FirstOrDefault()?.Id),("redoId",other?null:g?.Redo.FirstOrDefault()?.Id));
 }
 WorkGrant RequireWork(Obj args,bool write=false,bool full=false){
  var g=workGrant;var owner=McpText(args,"_client");
  if(mcp?.Running!=true||g==null||g.Document!=planDocument||g.Id!=McpText(args,"sessionId")||owner==""||g.Owner!=null&&g.Owner!=owner)
   throw new McpException("permission_denied","需要当前客户端的工作台授权。在桌面「AI 连接」选择档位后重新获取 get_context.workbench");
  if(write&&g.Mode=="experiment"||full&&g.Mode!="full")
   throw new McpException("permission_denied",full?"请在桌面选择「完全同意」":"试验仅能预览和试算。要应用到当前方案，请在桌面授予协作权限");
  WorkRequire(McpText(args,"documentId")==WorkDocument,"目标方案已切换，请重新读取当前方案","document_mismatch");
  return g;
 }
 void WorkRevision(Obj args,bool write){
  WorkRequire(McpReadInt(args,"baseRevision",-1)==planRevision,"桌面方案已修改，请刷新后重新预览","revision_conflict");
  if(write)WorkRequire(!busy&&!System.Windows.Interop.ComponentDispatcher.IsThreadModal,"请等待当前桌面任务结束并完成弹窗中的编辑","busy");
 }
 Obj WorkOnce(string command,Obj args,WorkGrant g,Func<Obj> execute){
  string request=McpEditCommands.Text(args,"requestId",96),hash=McpFingerprint(command,args);
  if(g.Seen.TryGetValue(request,out var prior)){
   WorkRequire(prior==hash,"请求编号已用于不同参数，请使用新的 requestId","request_conflict");
   if(!g.Receipts.TryGetValue(request,out var found))throw new McpException("request_expired","历史回执已过期，操作不会重复执行。请重新读取当前状态");
   var replay=found.Reply.Copy().AsObject();replay["replayed"]=true;replay["currentRevision"]=planRevision;
   if(command=="preview_workbench_mod")replay["active"]=g.Mod?.Id==replay["changeId"].Str();
   if(command=="preview_workbench")replay["active"]=g.Pending?.Id==replay["changeId"].Str();
   return replay;
  }
  WorkRequire(g.Seen.Count<4096,"本次授权已达到请求上限，请重新授权","session_limit");
  var result=execute();g.Owner??=McpText(args,"_client");
  if(g.Receipts.Count>=64)g.Receipts.Remove(g.Receipts.Keys.First());
  g.Seen.Add(request,hash);g.Receipts.Add(request,(hash,result.Copy().AsObject()));
  mcp?.Notify();
  return result;
 }
 internal async Task<Obj> McpDispatchAsync(string command,Obj args,string instance,CancellationToken token){
  if(command=="inspect_workbench"&&McpText(args,"section")=="runtime"){
   await RuntimeHealth.Get(token:token);
   token.ThrowIfCancellationRequested();
  }
  if(command=="inspect_workbench"&&McpText(args,"section")=="enemyMoves"){
   var p=InspectWorkPlan(args);
   var isCopy=p!=plan;var rev=planRevision;var doc=WorkDocument;
   string query=McpText(args,"query").Trim();
   int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",25,1,100);
   var data=await Bridge("enemy-behavior",p.Copy(),token:token);
   var settings=data["options"].Copy().AsObject();settings.Remove("graph");
   var moves=new List<Obj>();
   foreach(var agent in data["profiles"].AsArray()){
    var actor=agent.Copy().AsObject();actor.Remove("moves");
    foreach(var move in agent["moves"].AsArray()){
     if(query.Length>0&&!(agent["name"].Str()+" "+move["name"]+" "+move["node"]+" "+move["shape"]).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
     moves.Add(McpObj(("actor",actor.Copy()),("move",move.Copy())));
    }
   }
   var page=moves.Skip(offset).Take(limit).ToList();
   return McpObj(("section","enemyMoves"),("revision",rev),("documentId",doc),("preview",isCopy),("source",data["source"].Copy()),
    ("options",settings),("total",moves.Count),("items",McpArr(page)),("nextOffset",McpNextOffset(offset,page.Count,moves.Count)));
  }
  if(command=="read_workbench_guide")return await WorkGuide(args,token);
  if(command=="workbench_file")return await WorkFileOperation(args,token);
  if(command is "preview_workbench_mod" or "apply_workbench_mod")return await DispatchWorkMods(command,args,token);
  if(command!="preview_workbench")return McpDispatch(command,args,instance);
  var g=RequireWork(args);
  var id=McpEditCommands.Text(args,"requestId",96);
  if(g.Seen.ContainsKey(id))return WorkOnce(command,args,g,()=>throw new InvalidOperationException());
  WorkRevision(args,false);
  WorkRequire(!g.Validating,"正在校验另一批提案，请稍后重试","busy");
  g.Validating=true;
  try{
   var change=WorkPreview(g,args);
   // Validate against the same model, equipment manifests, enemy program
   // and input compiler as the desktop. Do not expose a proposal while awaiting I/O.
   try{await Bridge("check",change.After,token:token);}
   catch(Exception e)when(e is not OperationCanceledException){
    throw new McpException("plan_validation_failed","整份方案未通过校验。"+McpSafeText(e.Message.Split('\n')[0].Trim()).Trim());
   }
   token.ThrowIfCancellationRequested();
   WorkRequire(g==workGrant&&RequireWork(args)==g,"工作台授权已变更","permission_denied");
   WorkRevision(args,false);
   WorkRequire(change.Before==McpHash(plan.ToJsonString()),"校验期间原方案已改变","revision_conflict");
   if(change.Profile!=null)WorkSelected(g,change.Profile.Id);
   return WorkOnce(command,args,g,()=>{g.Pending=change;return change.Review.Copy().AsObject();});
  }finally{g.Validating=false;}
 }
 Obj WorkDispatch(string command,Obj args){
  bool write=command is "apply_workbench" or "workbench_history";
  var g=RequireWork(args,write);
  return WorkOnce(command,args,g,()=>{
   WorkRevision(args,write);
   if(command=="workbench_history")return WorkHistory(g,args);
   var change=WorkPending(g,args);
   if(command=="discard_workbench"){
    g.Pending=null;return McpObj(("discarded",true),("changeId",change.Id),("revision",planRevision));
   }
   if(change.Profile!=null)WorkSelected(g,change.Profile.Id);
   WorkRequire(change.Approved||g.Mode=="full","请在桌面审阅本批差异，批准后可按原请求重试","approval_required");
   WorkRequire(change.Before!=McpHash(change.After.ToJsonString()),"这批命令没有产生变化，可放弃预览","no_changes");
   var run=args.ContainsKey("runId")?WorkRun(g,McpEditCommands.Text(args,"runId")):null;
   WorkRequire(run==null||run.InputDigest==McpHash(change.After.ToJsonString()),"运行结果与待应用的方案不一致，请先试算同一份预览","run_mismatch");
   var reply=WorkApply(g,change);
   if(run!=null){PublishWorkReport(run);reply["published"]=true;reply["runId"]=run.Id;reply["dirty"]=dirty;}
   return reply;
  });
 }
 WorkChange WorkPending(WorkGrant g,Obj args){
  var c=g.Pending;
  if(c==null||c.Id!=McpText(args,"changeId")||c.Digest!=McpText(args,"digest"))
   throw new McpException("change_mismatch","未找到匹配的提案，可能已拒绝、撤回或失效");
  WorkRequire(c.Revision==planRevision&&c.Before==McpHash(plan.ToJsonString()),"原方案已改变，请重新预览","revision_conflict");
  return c;
 }
 WorkChange WorkPreview(WorkGrant g,Obj args){
  WorkRequire(g.Pending==null,"已有待处理提案，请先应用或放弃","pending_change");
  if(args["commands"] is not Arr ops||ops.Count is <1 or >128)throw new McpException("invalid_argument","每批需要 1 至 128 条命令");
  var after=plan.Copy();var labels=new Arr();
  for(int i=0;i<ops.Count;i++){
   try{
    var row=ops[i] as Obj;
    WorkCheck(row,WorkString("op","命令",80,true),new WorkArg("parameters","参数","object"));
    string op=row["op"].Str();ExecuteWork(after,op,row["parameters"] as Obj??new Obj());
    labels.Add(WorkCommands[op].Name);
   }catch(McpException e){
    throw new McpException(e.Code,$"第 {i+1} 条命令未执行。{e.Message}",McpObj(("index",i),("cause",e.Details)));
   }catch(Exception e)when(e is InvalidOperationException or InvalidDataException or ArgumentException){
    throw new McpException("invalid_argument",$"第 {i+1} 条命令未执行。{e.Message}",McpObj(("index",i)));
   }
  }
  InputTape.Reconcile(after);
  string id=McpId(),before=McpHash(plan.ToJsonString());
  string digest=McpHash($"{g.Id}|{WorkDocument}|{id}|{planRevision}|{before}|{McpHash(after.ToJsonString())}");
  var review=McpObj(("changeId",id),("digest",digest),("revision",planRevision),("documentId",WorkDocument),("actions",labels),
   ("approvalRequired",g.Mode=="collaborate"),("trialOnly",g.Mode=="experiment"));
  var pages=WorkDiff(plan,after);pages.Describe(review,planRevision,before);
  bool fromProfile=ops.Any(o=>o["op"].Str().StartsWith("library.",StringComparison.Ordinal)||
    o["parameters"]?["jobId"] is {} job&&mcpJobs.GetValueOrDefault(job.Str())?.Profile!=null||
    o["parameters"]?["runId"] is {} run&&mcpJobs.GetValueOrDefault(run.Str())?.Profile!=null);
  return new(id,digest,planRevision,before,after,review){Pages=pages,Profile=fromProfile?WorkSelected(g):null};
 }
 static WorkPages WorkDiff(J before,J after){
  var rows=new WorkPages();
  void Walk(string key,J a,J b){
   if(J.DeepEquals(a,b))return;
   if(a is Obj left&&b is Obj right){
    foreach(string k in left.Select(x=>x.Key).Union(right.Select(x=>x.Key)).Where(k=>!McpPrivateName(k)))
     Walk(key.Length==0?k:key+"."+k,left[k],right[k]);
    return;
   }
   if(a is Arr aa&&b is Arr bb){
    for(int i=0;i<Math.Max(aa.Count,bb.Count);i++)Walk(key+"["+i+"]",aa.At(i),bb.At(i));
    return;
   }
   rows.Add("plan","当前方案","","","","排轴",key,a,b);
  }
  Walk("",before,after);
  return rows;
 }
 Obj WorkApply(WorkGrant g,WorkChange c){
  WorkRequire(previous==plan.ToJsonString(),"桌面有尚未提交的编辑，完成编辑后再试","revision_conflict");
  WorkAtomic(()=>{plan=c.After.Copy();Mark();Reload();});
  g.Undo.Push(new(c.Id,c.Before,McpHash(plan.ToJsonString())));g.Redo.Clear();g.Pending=null;g.Mod=null;
  return McpObj(("applied",true),("changeId",c.Id),("revision",planRevision),("dirty",dirty));
 }
 Obj WorkHistory(WorkGrant g,Obj args){
  bool back=McpText(args,"direction") switch{"undo"=>true,"redo"=>false,_=>throw new McpException("invalid_argument","方向应为 undo 或 redo")};
  var source=back?g.Undo:g.Redo;var dest=back?g.Redo:g.Undo;
  WorkRequire(g.Pending==null,"请先处理待审提案","pending_change");
  var expected=source.FirstOrDefault();var actual=(back?undo:redo).FirstOrDefault();
  WorkRequire(expected!=null&&expected.Id==McpText(args,"changeId")&&actual!=null&&
   McpHash(plan.ToJsonString())==(back?expected.After:expected.Before)&&McpHash(actual)==(back?expected.Before:expected.After),
   "只能在本次授权中撤销或重做助手刚提交的操作。手工编辑会中止助手历史","history_conflict");
  WorkAtomic(()=>History(back));
  dest.Push(source.Pop());g.Mod=null;
  return McpObj(("changed",true),("revision",planRevision),("changeId",expected.Id),("direction",back?"undo":"redo"));
 }
 void WorkAtomic(Action commit){
  var oldDocument=planDocument;int oldZone=zone;
  var oldPlan=plan;var oldPrevious=previous;var wasDirty=dirty;var oldRevision=planRevision;var preserve=preserveLast;
  var u=undo.ToArray();var r=redo.ToArray();
  workApplying=true;
  try{commit();}
  catch{
   planDocument=oldDocument;zone=oldZone;
   plan=oldPlan;previous=oldPrevious;dirty=wasDirty;planRevision=oldRevision;preserveLast=preserve;
   undo=new(u.Reverse());redo=new(r.Reverse());
   try{Reload();Save();RefreshPlanStatus();}catch{throw new McpException("restore_failed","工作台保存失败，内存方案已恢复。请检查工作目录");}
   throw new McpException("apply_failed","方案未提交，已恢复原方案");
  }finally{workApplying=false;}
 }
}
