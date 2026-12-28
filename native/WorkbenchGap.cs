namespace Rotation;

partial class MainWin {
 Obj StartGapComparison(WorkGrant grant,Obj args,Obj spec,J draft){
  WorkCheck(spec,WorkString("example","练习",16,false,["rotation"]),new WorkArg("gap","试排位置","object",true),WorkInt("samples","配对组数",1,GapSampleLimit),
    WorkNumber("fixedSeed","起始种子") with{Id="seed"});
  bool practice=spec.ContainsKey("example");
  WorkRequire(!practice||draft==null,"刻晴练习使用单独的排轴，请勿同时指定待审副本。");
  var trial=spec["gap"].AsObject();
  WorkCheck(trial,WorkInt("index","动作行",0,MaxActionSteps-1,true),WorkInt("cycle","具体轮次",1,200),
   WorkInt("repeat","本步中的第几次动作",1,50),WorkBool("auto","自动切换前"),WorkInt("allowDelay","允许推迟帧数",0,GapToleranceLimit));
  var position=new GapSpot(trial["index"].I(),trial["cycle"].I(1),trial["repeat"].I(1),trial["auto"].Yes());
  int count=spec["samples"].I(3),limit=trial["allowDelay"].I();
  var snapshot=practice?RevisionStudy.Practice(true).Plan:(draft??plan).Copy();long seed=(long)spec["seed"].D(snapshot["fixedSeed"].D(7741));
  ValidateGap(snapshot,position,count,seed);
  var job=new McpJob{Kind="comparison",Source=practice?"gap_practice":draft==null?"gap_current":"gap_preview",Revision=planRevision,
   DocumentId=WorkDocument,WorkSession=grant.Id,InputDigest=McpHash(snapshot.ToJsonString()),TimeoutSeconds=WorkTimeout,
   GapChange=draft==null?null:grant.Pending.Id,Profile=draft==null?null:grant.Pending.Profile};
  job.Cancel.CancelAfter(TimeSpan.FromSeconds(WorkTimeout));
  return StartMcpJob(job,args,async token=>{
   var report=await TrialGaps(snapshot,position,count,seed,token,p=>job.Progress=5+90*p.Done/p.Total,job.TempRoot);
   token.ThrowIfCancellationRequested();
   job.Summary=GapSummary(report,job,limit);
  });
 }
 static Obj GapSummary(GapReport report,McpJob job,int limit){
  bool practice=job.Source=="gap_practice";
  var summary=GapNumbers(report,limit,!practice);
  summary["baseRevision"]=job.Revision.Value;
  summary["basis"]=practice?"rotation":job.GapChange==null?"current":"preview";
  summary["changeId"]=job.GapChange;summary["inputDigest"]=job.InputDigest;
  summary["instructions"]=practice?
    "刻晴练习使用 05 的短轴。结果仅用于练习，不向当前方案提供修改命令。":job.GapChange==null?
    "仅比较本次候选。单次结果只供观察。复核文档和修订后，将所选 commands 交给 preview_workbench，试算通过后由用户决定是否采用。":
    "commands 基于待审副本。保留原提案命令，放弃副本后将原命令和这些补招命令依次合并为一份新预览。";
  return McpStripPrivate(summary).AsObject();
 }
 static Obj GapNumbers(GapReport report,int limit,bool commands=false){
  Obj Location(GapSpot s)=>McpObj(("index",s.Index),("cycle",s.Cycle),("repeat",s.Repeat),("auto",s.Auto));
  Obj Band(GapBand s)=>McpObj(("start",s.Start),("endExclusive",s.End),("label",s.Label),("added",s.Extra));
  Obj Clip(GapDiagram g)=>g==null?null:McpObj(("seed",g.Seed),("begin",g.Begin),("end",g.End),
    ("beforeStart",g.OldStart),("afterStart",g.NewStart),("before",McpArr(g.Old.Select(Band))),("after",McpArr(g.New.Select(Band))));
  static string TrimLabel(string name)=>name.Length<=140?name:name[..139]+"…";
  Obj Pair(GapPair p)=>McpObj(("seed",p.Seed),("before",p.Before),("after",p.After),("delta",p.Change),
    ("beforeStart",p.BeforeStart),("afterStart",p.AfterStart),("beforeWait",p.BeforeWait),("afterWait",p.AfterWait),
    ("totalBefore",p.TotalBefore),("totalAfter",p.TotalAfter),("saved",p.Saved),("maxDelay",p.MaxDelay),
    ("delayed",p.Delayed is GapSpot later?Location(later):null),("lostActions",p.LostSteps),
    ("linkedBefore",p.Coverage.LinkedBefore),("linkedAfter",p.Coverage.LinkedAfter),
    ("targetCount",p.Coverage.Targets.Length),
    ("targets",McpArr(p.Coverage.Targets.Take(32).Select(t=>McpObj(("target",t.Target),("beforeHits",t.BeforeHits),
     ("afterHits",t.AfterHits),("beforeDamage",t.BeforeDamage),("afterDamage",t.AfterDamage))))),
    ("lostApplications",p.Coverage.LostAuras),("totalsOnly",p.Coverage.TotalsOnly),("affectedTargetPairs",p.Coverage.Count),
    ("targetLosses",McpArr(p.Coverage.Examples.Select(t=>McpObj(("action",Location(t.Spot)),("target",t.Target),("hits",t.Hits),("applications",t.Auras))))),
    ("lostHits",p.LostHits),("addedHits",p.AddedHits),("newMisses",p.NewMisses),("endsAfterHit",p.EndsAfterHit),
    ("countBefore",p.CountBefore),("countAfter",p.CountAfter),("issues",McpStrings(p.Issues.Select(TrimLabel))),
    ("firstHit",McpObj(("frame",p.FirstHit.Frame),("prior",TrimLabel(p.FirstHit.Prior)),("next",TrimLabel(p.FirstHit.Next)))));
  Obj Describe(GapCandidate c){
   var item=McpObj(("id",c.Patch.Id),("label",c.Patch.Label),("status",c.Status(limit)),
    ("fits",c.Fits(limit)),("favorable",c.Favor(limit)));
   if(c.Patch.Owner>=0)item["actor"]=c.Patch.Owner;
   if(!c.Complete){item["error"]=TrimLabel(c.Failure);return item;}
   item["dps"]=c.Dps;item["delta"]=c.Gain;item["maxDelay"]=c.MaxDelay;
   item["lowerSamples"]=c.Lower;item["averageFramesSaved"]=c.Freed;
   item["pairs"]=McpArr(c.Pairs.Select(Pair));
   if(c.Pairs[0].Preview is GapDiagram picture)item["timeline"]=Clip(picture);
   if(commands&&c.Fits(limit))item["commands"]=c.Patch.Commands.Copy();
   return item;
  }
  var pick=report.Best(limit);
  Obj Original(GapSample b){
   var a=b.Find(report.Spot);
   return McpObj(("seed",b.Seed),("dps",b.Dps),("hits",b.Hits.Length),("start",a?.Start??-1),
    ("wait",a?.Blocked??0),("totalWait",b.TotalWait));
  }
  return McpObj(("type","gap"),("position",Location(report.Spot)),("reason",report.Reason),("manualWait",report.Manual),
   ("originals",McpArr(report.Originals.Select(Original))),("duration",report.Originals[0].Seconds),
   ("samples",report.Originals.Count),("seed",report.Seed),("allowDelay",limit),
   ("baseDps",report.Base),("options",McpArr(report.Options.Select(Describe))),("singleSample",report.Originals.Count==1),
   ("preferred",pick?.Patch.Id??"keep"));
 }
 void ReviewGapJob(McpJob job,Obj response){
  if(job.Source is not ("gap_current" or "gap_preview"))return;
  bool stale=response["stale"].Yes()||job.WorkSession!=workGrant?.Id||
   job.GapChange!=null&&job.GapChange!=workGrant?.Pending?.Id;
  if(!stale)return;
  response["stale"]=true;
  if(response["result"] is not Obj details)return;
  details.Remove("preferred");
  foreach(var o in details["options"].AsArray())o.AsObject().Remove("commands");
  details["instructions"]="试排源方案或待审副本已变化。旧结果仅供回看，请按当前修订重新试排。";
 }
}
