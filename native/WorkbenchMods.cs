namespace Rotation;

partial class MainWin {
 // The catalog owns object identity. No protocol argument is interpreted as a file.
 sealed record WorkMod(string Id,string Digest,long Revision,string Catalog,string Action,ModEntry Item,
                       ReleaseBatch Batch,Obj Review,bool NeedsApproval){
  internal bool Approved;
  internal WorkPages Pages;
  internal List<ModEntry> Bases=[];
  internal Released Compiled;
 }
 static string ModTicket(ModEntry e)=>McpHash($"{e.State}|{e.File}|{e.Key}|{e.Revision}|"+e.Data.ToJsonString());
 static string ModStamp(ModCatalog catalog)=>McpHash(string.Join("\n",catalog.Items.Where(e=>!e.Builtin).Select(ModTicket).Order(StringComparer.Ordinal))+"\n"+string.Join("\n",catalog.Errors));
 static Obj ModInfo(ModEntry e)=>McpObj(("entryId",ModTicket(e)),("kind",e.Kind),("id",e.Id),("revision",e.Revision),("name",e.Name),
  ("state",e.State.ToString()),("label",e.Status),("summary",e.Description),("coverage",e.Nodes?.Scope));
 static Obj ModUseInfo(ModUse use)=>McpObj(("kind",use.Kind),("id",use.Id),("revision",use.Revision),
  ("consumer",use.Owner.Key),("name",use.Owner.Name),("state",use.Owner.State.ToString()),("location",use.Location),("slot",use.Slot),
  ("snapshot",use.Snapshot),("mount",use.Mount));
 static ModEntry ModPick(ModCatalog catalog,string ticket){
  var item=catalog.Items.FirstOrDefault(e=>ModTicket(e)==ticket);
  return item??throw new McpException("catalog_conflict","对象不存在或版本已变化，请重新查询模组管理器");
 }
 // Only elide fields whose exact value the blueprint reader will restore.
 // In particular, a zero may override a non-zero default.
 internal static void CompactGraphSource(J input){
  var defaults=J.Parse(Blueprint.Serialize(new BlueprintDoc{Nodes=[new BlueprintNode()]}))["nodes"][0].AsObject();
  void Walk(J item,bool group=false){
   if(item is Arr array){foreach(var child in array)Walk(child,group);return;}
   if(item is not Obj record)return;
   bool graph=group||record["format"].Str()==Blueprint.Format;
   if(graph&&record["nodes"] is Arr nodes&&record["links"] is Arr){
    foreach(var node in nodes.OfType<Obj>().Where(n=>n.ContainsKey("id")&&n.ContainsKey("type"))){
     foreach(var (key,value) in defaults)
      if(key is not ("id" or "type" or "name")&&node.TryGetPropertyValue(key,out var v)&&J.DeepEquals(v,value))node.Remove(key);
    }
   }
   foreach(var (property,child) in record)Walk(child,graph&&property=="groups");
  }
  Walk(input);
 }
 static Obj ModSource(J json,int index=0,bool compact=false){
  // Scrub the whole tree before chunking so a private value cannot span chunks.
  var copy=json.Copy();
  // "path" is private on the bridge. Expose only the known formula selectors.
  void MapFormula(J node){
   if(node is Arr a){foreach(var item in a)MapFormula(item);}
   if(node is not Obj obj)return;
   if(obj["path"] is {} type&&ElementLibrary.Paths.Contains(type.Str()))obj["formulaType"]=type.Copy();
   foreach(var value in obj)MapFormula(value.Value);
  }
  if(compact)CompactGraphSource(copy);
  MapFormula(copy);
  var safe=McpStripPrivate(copy);var raw=safe.ToJsonString();
  const int size=90000;
  if(raw.Length<=size&&index==0)return McpObj(("data",safe),("parts",1));
  WorkRequire(index>=0&&index<=(raw.Length-1)/size,"分片超出范围");
  return McpObj(("part",index),("parts",(raw.Length+size-1)/size),("json",raw.Substring(index*size,Math.Min(size,raw.Length-index*size))));
 }
 Obj ReadWorkMods(Obj args){
  var result=McpObj(("workbench",WorkContext(args)));
  string section=McpText(args,"section","list"),state=McpText(args,"state"),kind=McpText(args,"kind");
  if(section=="changes")return ReadWorkChanges(args);
  if(section=="calibration"){
   try{
    WorkRequire(args["study"]==null||args["recipe"]==null,"请提供一份校准记录或选择一个预设。");
    if(args["recipe"]==null&&args["study"]==null){
     result["recipes"]=JsonSerializer.SerializeToNode(CalibrationExamples.All,EvidenceBook.Options);
     result["instructions"]="按 recipe 读取样例，或用 study 提交匿名校准记录。verify=true 的独立片段不会参与拟合。reference 为待验证的参数。不会改变任何蓝图。";
     return result;
    }
    var study=args["study"]!=null?Calibration.Parse(args["study"]):CalibrationExamples.Get(McpText(args,"recipe"));
    var analysis=Calibration.Analyze(study);
    result["study"]=JsonSerializer.SerializeToNode(study,EvidenceBook.Options);
    result["analysis"]=JsonSerializer.SerializeToNode(analysis,EvidenceBook.Options);
    return result;
   }catch(InvalidDataException ex){throw McpEditCommands.Bad(ex.Message);}
  }
  if(section=="guide"){result["guide"]=WorkModGuide();return result;}
  var cat=new ModCatalog(Home,plan,db);
  result["unreadable"]=cat.Errors.Count;
  if(section=="list"){
   var rows=cat.Search(kind,state,McpText(args,"query")).ToList();
   int at=McpBounded(args,"offset",0,0,int.MaxValue);
   result["items"]=McpArr(rows.Skip(at).Take(McpBounded(args,"limit",30,1,100)).Select(ModInfo));
   result["total"]=rows.Count;result["offset"]=at;return result;
  }
  var g=RequireWork(args,full:true);
  WorkRequire(args["entryId"]==null||args["changeId"]==null,"请指定单个预览或目录条目");
  bool staged=args["changeId"]!=null;
  if(staged){
   WorkRequire(g.Mod!=null&&g.Mod.Id==McpText(args,"changeId"),"此模组预览已失效","preview_not_found");
   result["approved"]=g.Mod.Approved;
  }
  var e=staged?g.Mod.Item:ModPick(cat,McpEditCommands.Text(args,"entryId"));
  if(staged){
   CheckModSources(g.Mod,cat);
   if(args["objectKey"]!=null)e=g.Mod.Batch?.Edits.Select(x=>x.After).FirstOrDefault(x=>x?.Key==McpText(args,"objectKey"))
      ??throw McpEditCommands.Bad("该对象没有本批预览的目标版本。");
   else WorkRequire(g.Mod.Action is not ("batch" or "revert"),"请用 objectKey 指定批次中的单个对象。");
  }
  result["item"]=ModInfo(e);
  if(section=="ports"){result["definitionDigest"]=ReleaseCodec.Digest(e.Data);result["node"]=ReadModPorts(e,args);return result;}
  if(section=="diff"){
   result["comparison"]=ComparisonDetails(cat,ModPick(cat,McpEditCommands.Text(args,"beforeEntryId")),e,args);return result;
  }
  if(section=="evidence"){
   string query=McpText(args,"query");
   var rows=EvidenceBook.Collect(e.Kind,e.Data,McpText(args,"slot"))
    .Where(x=>x.Search.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
   int at=McpBounded(args,"offset",0,0,int.MaxValue);
   result["items"]=McpStripPrivate(McpArr(rows.Skip(at).Take(McpBounded(args,"limit",30,1,100)).Select(x=>McpObj(
    ("slot",x.Slot),("path",x.Path),("status",x.Status),("calibration",x.CalibrationStatus),("current",x.Current),("note",JsonSerializer.SerializeToNode(x.Note,EvidenceBook.Options))))));
   result["total"]=rows.Count;result["offset"]=at;return result;
  }
  if(section=="source"){
   var data=e.Data;
   if(args["slot"]!=null){
    WorkRequire(e.Kind=="actor"&&data["sources"]!=null,"只有角色对象有技能挂载位");
    data=data["sources"][McpEditCommands.Text(args,"slot")]??throw McpEditCommands.Bad("此挂载位没有源图");
   }
   result["source"]=ModSource(data,McpReadInt(args,"part"),args["compact"].Yes());return result;
  }
  WorkRequire(section=="references","未知的查询区域");
  result["uses"]=McpArr(cat.Uses(e).Take(200).Select(ModUseInfo));result["useCount"]=cat.Uses(e).Count();
  var deps=staged&&e.Registered?ReleaseCodec.Edges(e).Select(x=>McpObj(("kind",x.Key.Kind),("id",x.Key.Id),("revision",x.Key.Revision),("location",x.Location))):cat.Dependencies(e).Select(ModUseInfo);
  result["dependencies"]=McpArr(deps.Take(200));result["dependencyCount"]=deps.Count();
  return result;
 }
 bool ReviewWorkMod(WorkGrant g,WorkMod change,bool approve){
  if(g!=workGrant||g?.Mod!=change||change==null||g.Mode!="full"||planRevision!=change.Revision||!Mcp.Running)return false;
  if(approve)change.Approved=true;else g.Mod=null;
  mcp.Notify();return true;
 }
 async Task<Obj> DispatchWorkMods(string command,Obj args,CancellationToken token){
  var g=RequireWork(args,true,true);
  string request=McpEditCommands.Text(args,"requestId",96);
  if(g.Seen.ContainsKey(request))return WorkOnce(command,args,g,()=>throw new InvalidOperationException());
  WorkRequire(!g.Validating,"请先完成当前校验","busy");
  WorkRevision(args,true);
  g.Validating=true;
  try{
   if(command=="preview_workbench_mod"){
    var cat=new ModCatalog(Home,plan,db);
    var action=McpText(args,"action");
    WorkRequire((action=="batch")==args.ContainsKey("objects")&&(action=="revert")==args.ContainsKey("batchId"),"批次需传 objects，回退需传 batchId。");
    if(action is "batch" or "revert")WorkRequire(new[]{"kind","entryId","name","template","steps"}.All(k=>!args.ContainsKey(k)),"请勿混用单项操作和批次字段。");
    var preview=action switch{
     "batch"=>await BuildWorkBatch(cat,args,token),
     "revert"=>RevertWorkBatch(g,cat,McpEditCommands.Text(args,"batchId")),
     _=>await BuildWorkMod(cat,args,token)
    };
    token.ThrowIfCancellationRequested();
    WorkRequire(g==workGrant&&RequireWork(args,true,true)==g,"授权已变化","permission_denied");
    WorkRevision(args,true);
    CheckModSources(preview,new ModCatalog(Home,plan));
    return WorkOnce(command,args,g,()=>{g.Mod=preview;return preview.Review.Copy().AsObject();});
   }
   var pending=g.Mod;
   WorkRequire(pending!=null&&pending.Id==McpText(args,"changeId"),"请先预览模组变更","preview_not_found");
   WorkRequire(pending.Digest==McpText(args,"digest"),"模组摘要不一致","digest_mismatch");
   WorkRequire(pending.Revision==planRevision,"方案已改变，请再次检查引用","revision_conflict");
   if(McpText(args,"decision")=="discard")return WorkOnce(command,args,g,()=>{g.Mod=null;return McpObj(("discarded",true));});
   WorkRequire(!pending.NeedsApproval||pending.Approved,"请先在「AI 连接」审阅被覆盖或移除的对象","approval_required");
   token.ThrowIfCancellationRequested();
   var receipt=WorkOnce(command,args,g,()=>{
    using var gate=ReleaseStore.Enter();
    var current=new ModCatalog(Home,plan);
    CheckModSources(pending,current);
    string batch="";
    switch(pending.Action){
     case "recycle":
      WorkRequire(!current.Uses(pending.Item).Any()&&current.Errors.Count==0,"引用已变化或存在无法检查的对象","in_use");
      ModStorage.Recycle(Home,pending.Item,[]);break;
     case "restore":ModStorage.Restore(Home,pending.Item);break;
     default:batch=ReleaseStore.Commit(Home,pending.Batch,_=>token.ThrowIfCancellationRequested());break;
    }
    if(pending.Action is "batch" or "revise")g.Published.Add(batch);
    if(pending.Action=="revert")g.Published.Remove(pending.Batch.Reverts);
    g.Mod=null;g.Pending=null;
    return McpObj(("committed",true),("editedCount",pending.Batch?.Edits.Count??1),
                  ("items",McpArr((pending.Batch?.Edits??[]).Select(e=>ModInfo(e.Target)))),("canRevert",g.Published.Contains(batch)),("action",pending.Action),("kind",pending.Item.Kind),("id",pending.Item.Id),
                  ("revision",pending.Item.Revision),("batchId",batch),("changeId",pending.Id));
   });
   // Save the receipt before asynchronous refresh. Retries must never write twice.
   try{
    await RefreshPublishedObjects();
    if(pending.Action=="recycle")DetachRecycled(pending.Item);
    else if(blueprints?.File is {} file&&!blueprints.Dirty&&pending.Batch?.Edits.Any(x=>x.File==file)==true){
     if(File.Exists(file))blueprints.Load(file);else blueprints.DetachDraft();
    }
   }
   catch(Exception){receipt["notice"]="已写入，部分工作区刷新失败。请在模组管理器中刷新。";}
   return receipt;
  }catch(McpException){throw;}
  catch(Exception e)when(e is not OperationCanceledException){
   throw new McpException("mod_validation_failed",McpSafeText(e.Message.Split('\n')[0].Trim()));
  }finally{g.Validating=false;}
 }
 void DetachRecycled(ModEntry item){
  if(item.File==blueprints?.File)blueprints.DetachDraft();
  if(item.State!=ModState.Draft)return;
  if(item.Kind=="enemy")EnemyBook.Detached(item.Id);
  if(item.Kind=="rules")ruleBook?.Detached(item.Id);
 }
 async Task RefreshPublishedObjects(ReleaseActorCache checkedActors=null){
  GearMods.Reload();EnemyBook.Reload();await actors.Read(checkedActors);RefreshActors();RefreshMods();
  foreach(var pane in EnemyPanes())pane.Paint();
 }
}
