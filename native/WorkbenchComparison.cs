namespace Rotation;

partial class MainWin {
 static Obj ComparisonDetails(ModCatalog catalog,ModEntry prior,ModEntry next,Obj args){
  WorkRequire(prior.Kind==next.Kind&&!prior.Builtin&&!next.Builtin,"请选择两份同类源图。");
  var digest=McpHash(ModTicket(prior)+"|"+ModTicket(next));
  WorkRequire(args["comparisonId"]==null||McpText(args,"comparisonId")==digest,"对照内容已经变化，请重新查询第一页。","catalog_conflict");
  var changes=VersionInspection.Diff(VersionInspection.Source(prior),VersionInspection.Source(next));
  string query=McpText(args,"query"),slot=McpText(args,"slot");
  var rows=changes.Where(x=>(slot==""||x.Slot==slot)&&x.Search.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
  int at=McpBounded(args,"offset",0,0,int.MaxValue);
  var page=rows.Skip(at).Take(McpBounded(args,"limit",30,1,100)).ToList();
  var impacts=VersionInspection.Uses(catalog,prior.Key);
  return McpStripPrivate(McpObj(("comparisonId",digest),("before",ModInfo(prior)),("after",ModInfo(next)),
   ("groups",McpArr(changes.GroupBy(x=>(x.Category,x.Kind)).Select(g=>McpObj(("category",g.Key.Category),("kind",g.Key.Kind),("count",g.Count()))))),
   ("offset",at),("total",rows.Count),("nextOffset",McpNextOffset(at,page.Count,rows.Count)),
   ("items",JsonSerializer.SerializeToNode(page,EvidenceBook.Options)),
   ("usageCount",impacts.Count),("uses",JsonSerializer.SerializeToNode(impacts.Take(100),EvidenceBook.Options)))).AsObject();
 }
 Obj StartComparison(WorkGrant g,Obj args,J preview){
  var spec=args["comparison"] as Obj;
  if(spec?.ContainsKey("gap")==true)return StartGapComparison(g,args,spec,preview);
  WorkCheck(spec,WorkString("example","示例",16,false,["manifest","rotation","icd"]),WorkString("entryId","候选对象"),
   WorkString("beforeEntryId","对照对象"),WorkString("modChangeId","模组预览"),WorkString("modDigest","模组摘要"),WorkString("objectKey","批次对象",128),
   WorkInt("samples","成对样本数",1,PairedTrials.MaxSamples),WorkNumber("fixedSeed","首个种子") with{Id="seed"});
  bool icd=McpText(spec,"example")=="icd";
  bool mod=spec.ContainsKey("entryId")||spec.ContainsKey("modChangeId");
  WorkRequire((mod?1:0)+(preview!=null?1:0)+(spec.ContainsKey("example")?1:0)==1,"请指定一类对照，使用排轴预览、示例或候选模组。");
  WorkRequire((!spec.ContainsKey("objectKey")||spec.ContainsKey("modChangeId"))&&(!spec.ContainsKey("beforeEntryId")||mod)&&
    spec.ContainsKey("modChangeId")==spec.ContainsKey("modDigest")&&!(spec.ContainsKey("entryId")&&spec.ContainsKey("modChangeId")),"模组候选和预览引用不完整或重复。");
  var cat=mod?new ModCatalog(Home,plan,db):null;
  RevisionStudy study;
  if(mod){
   RequireWork(args,full:true);
   ModEntry candidate;
   if(spec.ContainsKey("entryId"))candidate=ModPick(cat,McpText(spec,"entryId"));
   else{
    WorkRequire(g.Mod!=null&&g.Mod.Id==McpText(spec,"modChangeId")&&g.Mod.Digest==McpText(spec,"modDigest")&&
     g.Mod.Revision==planRevision&&g.Mod.Catalog==ModStamp(cat),"模组预览已过期。","catalog_conflict");
    CheckModSources(g.Mod,cat);
    if(spec.ContainsKey("objectKey"))
     candidate=g.Mod.Batch?.Edits.Select(e=>e.After).FirstOrDefault(e=>e?.Key==McpText(spec,"objectKey"))
      ??throw McpEditCommands.Bad("该对象不在本批候选中，或将在回退后移出。");
    else{
     WorkRequire(g.Mod.Action is not ("batch" or "revert"),"批次复测请用 objectKey 指定要对照的对象。");
     candidate=g.Mod.Item;
    }
   }
   var earlier=spec["beforeEntryId"]!=null?ModPick(cat,McpText(spec,"beforeEntryId")):null;
   WorkRequire(!candidate.Builtin&&(earlier==null||earlier.Key==candidate.Key),"复测要求同一对象的两个修订。");
   study=new(candidate.Name,plan.Copy(),null,earlier,candidate);
   WorkRequire(study.Uses(study.Plan),"当前排轴没有使用这项模组。");
  }else if(preview!=null)study=new("当前排轴与试排",plan.Copy(),preview.Copy(),null,null);
  else if(icd)study=EditedAttachment(PracticeNode);
  else study=RevisionStudy.Practice(McpText(spec,"example")=="rotation");
  int count=McpReadInt(spec,"samples",1);
  long seed=(long)spec["seed"].D(study.Plan["fixedSeed"].D(7741));
  var job=new McpJob{Kind="comparison",Source="paired",DocumentId=WorkDocument,Revision=planRevision,WorkSession=g.Id,TimeoutSeconds=WorkTimeout};
  job.Cancel.CancelAfter(TimeSpan.FromSeconds(job.TimeoutSeconds));
  return StartMcpJob(job,args,async token=>{
   if(icd){
    job.Summary=McpStripPrivate(await RunAttachment(study,seed,count,token,i=>job.Progress=10+i*80/(2*count),job.TempRoot)).AsObject();
    return;
   }
   var summary=await study.Run(cat??new ModCatalog(Home),db,count,seed,token,i=>job.Progress=10+i*80/(2*count),job.TempRoot);
   job.Summary=McpStripPrivate(JsonSerializer.SerializeToNode(summary,EvidenceBook.Options)).AsObject();
  });
 }
}
