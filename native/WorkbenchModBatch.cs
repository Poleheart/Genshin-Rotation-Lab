namespace Rotation;

partial class MainWin {
 // Publishing is always through ReleaseStore. No file is changed by building
 // this detached batch, including when a later actor fails to compile.
 void CheckModSources(WorkMod proposal,ModCatalog now){
  var affected=proposal.Bases.Concat(proposal.Batch?.Reads??[]).Concat(proposal.Batch?.Edits.Select(e=>e.Target)??[])
   .DistinctBy(e=>e.File,StringComparer.OrdinalIgnoreCase).ToList();
  if(blueprints?.Dirty==true&&affected.FirstOrDefault(e=>string.Equals(e.File,blueprints.File,StringComparison.OrdinalIgnoreCase)) is {} open)
   throw new McpException("revision_conflict","蓝图「"+McpSafeText(open.Name)+"」有未保存的编辑。请保存后重新预览。",
    McpObj(("objectKey",open.Key),("editorRevision",blueprints.Revision),("dirty",true)));
  if(proposal.Catalog==ModStamp(now))return;
  var conflicts=new Arr();
  foreach(var basis in proposal.Bases.Concat(proposal.Batch?.Reads??[]).DistinctBy(e=>e.File)){
   var found=now.Items.FirstOrDefault(e=>e.File==basis.File);
   if(found!=null&&ModTicket(basis)==ModTicket(found))continue;
   var row=McpObj(("objectKey",basis.Key),("expected",basis.Revision),("actual",found?.Revision),("missing",found==null));
   if(found!=null){
    var fields=new Arr();
    VersionInspection.Diff(basis.Data,found.Data,capture:(change,_,_)=>{
     if(fields.Count<8)fields.Add(McpObj(("slot",change.Slot),("nodeId",change.Node),("field",change.Path)));
    },exclude:McpPrivateName);
    row["fields"]=fields;
   }
   conflicts.Add(row);if(conflicts.Count==12)break;
  }
  throw new McpException("catalog_conflict","模组库在预览后有修改，请重新读取对象和引用，再预览。",
   McpStripPrivate(McpObj(("conflicts",conflicts),("refresh","read_workbench_mods"))));
 }
 static List<ModEntry> WorkOrder(IEnumerable<ModEntry> rows,Dictionary<string,string[]> deps){
  List<ModEntry> sorted=[];
  var active=new HashSet<string>();var seen=new HashSet<string>();
  var input=rows.ToDictionary(e=>e.Key);
  void Visit(ModEntry e){
   if(seen.Contains(e.Key))return;
   WorkRequire(active.Add(e.Key),"本批次存在循环引用，请先拆开循环依赖。","dependency_cycle");
   foreach(string key in deps[e.Key])Visit(input[key]);
   active.Remove(e.Key);seen.Add(e.Key);sorted.Add(e);
  }
  foreach(var entry in input.Values)Visit(entry);
  return sorted;
 }
 async Task<WorkMod> BuildWorkBatch(ModCatalog cat,Obj args,CancellationToken token,bool local=false){
  if(args["objects"] is not Arr{Count:>=1 and <=12} objects)throw McpEditCommands.Bad("批量更新需要 1 至 12 个已注册对象。");
  var clock=Stopwatch.StartNew();
  var byKey=new Dictionary<string,(ModEntry Entry,Obj Request,int Index)>();
  int ops=0;
  for(int i=0;i<objects.Count;i++){
   var row=objects[i] as Obj;
   WorkCheck(row,WorkString("entryId","来源修订",128,true),WorkString("name","新名称",64),WorkListArg("steps","编辑步骤",1,64));
   var entry=ModPick(cat,row["entryId"].Str());
   WorkRequire(entry.Registered&&cat.Find(entry.Kind,entry.Id)?.File==entry.File,"批量修订只允许已注册对象的当前版本。","catalog_conflict");
   WorkRequire(byKey.TryAdd(entry.Key,(entry,row,i)),"同一对象只能在本批次中出现一次。","duplicate_object");
   ops+=1+(row["steps"] as Arr??[]).Sum(step=>step is Obj obj&&obj["commands"] is Arr list?Math.Max(1,list.Count):1);
  }
  WorkRequire(ops<=512,"整批最多 512 个对象和图操作，请分批预览。","budget_exceeded");
  var basis=byKey.Values.Select(pair=>pair.Entry).ToList();
  var deps=basis.ToDictionary(e=>e.Key,e=>cat.Dependencies(e)
   .Where(d=>d.Key!=e.Key&&byKey.TryGetValue(d.Key,out var src)&&src.Entry.Revision==d.Revision)
   .Select(d=>d.Key).Distinct().ToArray());
  // A new mount or an explicit graph source can also refer to a peer.
  foreach(var (key,entry) in byKey){
   var links=deps[key].ToHashSet();
   foreach(var step in entry.Request["steps"] as Arr??[]){
    if(step is not Obj op||op["entryId"]==null)continue;
    var peer=ModPick(cat,McpEditCommands.Text(op,"entryId"));
    if(peer.Key!=key&&byKey.TryGetValue(peer.Key,out var other)&&other.Entry.Revision==peer.Revision)links.Add(peer.Key);
   }
   deps[key]=links.Order(StringComparer.Ordinal).ToArray();
  }
  var sorted=WorkOrder(basis,deps);
  var batch=new ReleaseBatch((local?"局部修订 ":"MCP · 批量修订 ")+sorted.Count+" 个对象",[],[],[]);
  var steps=new Arr();var pages=new WorkPages();
  void CheckBudget(){
   token.ThrowIfCancellationRequested();
   WorkRequire(clock.Elapsed.TotalSeconds<10,"批量预览已达到 10 秒，请按对象缩小批次。","budget_exceeded");
  }
  foreach(var source in sorted){
   CheckBudget();
   var (_,raw,index)=byKey[source.Key];
   var request=raw.Copy().AsObject();request["action"]="revise";
   try{
    var part=await BuildWorkMod(cat,request,token,batch.Resolved);
    CheckBudget();
    var edit=part.Batch.Edits.Single();
    WorkRequire(edit.After.Key==source.Key&&edit.After.Revision>source.Revision,"本批只应更新指定对象的修订。","catalog_conflict");
    batch.Edits.Add(edit);
    batch.Reads.AddRange(part.Batch.Reads);batch.Resolved.Add(new(source),part.Compiled);
    batch.Notes.Add(source.Name+"  "+source.Version+" → "+edit.After.Version);
    pages.Mod(source,edit.After);
    steps.Add(McpObj(("index",index),("objectKey",source.Key),("count",part.Review["steps"].AsArray().Count),
     ("requires",McpStrings(deps[source.Key])),("before",ModInfo(source)),("item",ModInfo(edit.After))));
   }catch(Exception ex)when(ex is not OperationCanceledException){
    var error=ex as McpException;
    throw new McpException(error?.Code??"mod_validation_failed",$"对象 {index+1} · "+McpSafeText(source.Name+"　"+ex.Message.Split('\n')[0]),
     McpObj(("objectIndex",index),("objectKey",source.Key),("cause",error?.Details)));
   }
  }
  CheckBudget();
  return WorkBatchReview(cat,batch,"batch",sorted,steps,pages);
 }
 WorkMod RevertWorkBatch(WorkGrant g,ModCatalog cat,string id){
  WorkRequire(g.Published.Contains(id),"只可撤回本次会话提交且未撤回的模组修订。","history_conflict");
  ReleaseBatch batch;
  try{batch=ReleaseStore.Undo(Home,id);}
  catch(Exception e)when(e is IOException or InvalidDataException){throw new McpException("history_conflict","提交后的对象已被修改或回退记录不可用，请在模组管理器核对。");}
  var bases=new List<ModEntry>();var steps=new Arr();var pages=new WorkPages();
  foreach(var edit in batch.Edits){
   WorkRequire(edit.Before!=null,"回退记录缺少目标修订。","history_conflict");
   if(edit.After==null)WorkRequire(!cat.Uses(edit.Before).Any(u=>u.Revision==edit.Before.Revision&&!u.Snapshot&&!batch.Edits.Any(x=>x.File==u.Owner.File)),
     "此修订已有新的使用者，请先解除引用。","in_use");
   bases.Add(edit.Before);pages.Mod(edit.Before,edit.After);
   steps.Add(McpObj(("index",steps.Count),("objectKey",edit.Before.Key),("before",ModInfo(edit.Before)),
    ("item",edit.After==null?null:ModInfo(edit.After)),("requires",new Arr())));
  }
  return WorkBatchReview(cat,batch,"revert",bases,steps,pages);
 }
 WorkMod WorkBatchReview(ModCatalog cat,ReleaseBatch batch,string action,List<ModEntry> sources,Arr steps,WorkPages pages){
  string stamp=ModStamp(cat),id=McpId();
  string digest=McpHash(string.Join("|",new[]{id,action,stamp,planRevision.ToString(),batch.Reverts}
   .Concat(batch.Edits.Select(e=>ModTicket(e.Target)))));
  var target=batch.Edits[0].Target;
  var uses=sources.SelectMany(e=>cat.Uses(e)).ToList();
  var details=McpObj(("uses",McpArr(uses.Take(60).Select(ModUseInfo))),("useCount",uses.Count));
  var review=McpObj(("action",action),("changeId",id),("digest",digest),("approvalRequired",true),
   ("references",details),("objectCount",batch.Edits.Count),("steps",steps),("notes",McpStrings(batch.Notes.Take(32))));
  pages.Describe(review,planRevision,stamp);
  return new(id,digest,planRevision,stamp,action,target,batch,review,true){Pages=pages,Bases=sources};
 }
}
