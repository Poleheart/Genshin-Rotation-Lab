namespace Rotation;

partial class MainWin {
 sealed record BagStudy(WorkProfile Profile,Arr Plans,Obj Options,Arr Candidates,GapTrial Gap=null);
 static WorkArg[] BagStudyFields()=>[
  WorkString("profileId","本次所选档案",96,true),WorkListArg("roles","可调整的队员。roles、fillMissing 和 swapEquipped 三选一",1,16),
  WorkString("fillMissing","试补缺件的背包角色编号。固定本人练度及装备，仅空位可选空闲圣遗物，需共享角色、武器与圣遗物。",96),
  WorkString("swapEquipped","试换一件。指定已穿满的角色编号，选择 part 或 allParts=true。需分享角色、武器、圣遗物三栏。",96),
  WorkInt("part","试换部位，花、羽、沙、杯、冠依次为 0 至 4。仅用于 swapEquipped。",0,4),
  WorkBool("allParts","与 swapEquipped 同用。各部位放在一起，每次只换一件。启用时不填 part。"),
  WorkListArg("gapFilters","仅用于试补和试换。每个部位可限定 slot、set、main、minLevel 和 itemId，所有条件须同时满足",1,5),
  WorkBool("solo","仅用于试补和试换。单人普攻为只读对照，默认沿用当前队伍。"),
  WorkListArg("otherRuns","共同试配的其他排轴编号",0,3),WorkString("goal","目标",12,false,["dps","total","wait","window"]),
  WorkListArg("limits","按队指定伤害区间与秒伤门槛，只有起始帧表示单帧",0,4),
  WorkBool("stable","保持循环"),WorkBool("allowUnknown","允许装备者未知"),WorkBool("craft","允许合成"),
  WorkInt("moraLimit","摩拉支出上限",0,int.MaxValue),WorkString("borrow","借用范围",12,false,["none","team","all"]),
  WorkString("upgrades","升级方式",12,false,["none","steps","custom"]),WorkListArg("targets","自选升级目标",1,16)];
 static WorkArg[] BagRoleFields()=>[
  WorkInt("team","队号",0,3),WorkInt("who","队员",0,3,true),WorkListArg("slots","0 到 4 为圣遗物，5 为武器",0,6,true),
  WorkBool("character","用库存角色练度"),new("force","按部位指定 itemId 的对象","object",false,0,6),WorkString("set","套装编号",96),
  WorkInt("pieces","头冠套装 1 件，其余为 2 或 4 件",1,4),WorkReal("er","充能下限",0,1000),WorkReal("crit","暴击率下限",0,1000),
  WorkReal("energy","能量下限",0,500),WorkInt("frame","能量帧",0,MaxPlanFrames),WorkInt("energyEvery","能量复查间隔，0 只检查一次",0,MaxPlanFrames),WorkInt("bursts","最少爆发次数",0,200),WorkInt("cycle","循环帧数",0,MaxPlanFrames)];
 static WorkArg[] BagLimitFields()=>[
  WorkInt("team","队号，从 0 起",0,3,true),WorkInt("who","出伤队员，-1 为全队",-1,3),
  WorkInt("target","目标编号，0 为全部",0,1024),WorkString("clock","命中帧或结算帧",12,false,["contact","settled"]),
  WorkInt("from","起始帧，按帧优化时必填",0,MaxPlanFrames),WorkInt("to","结束帧，含两端",0,MaxPlanFrames),
  WorkReal("minDamage","指定帧平均伤害下限",0,1e15),WorkReal("minDps","整队平均秒伤下限",0,1e12)];
 static WorkArg[] BagUpgradeFields()=>[
  WorkString("role","队号.队员",6,true),WorkInt("level","角色目标等级",0,90),WorkInt("ascend","突破阶数",0,6),
  WorkInt("weaponLevel","武器目标等级",0,90),WorkInt("weaponAscend","武器突破阶数",0,6),WorkListArg("talents","三项基础天赋",3,3)];
 static int StudyInteger(J item,int max){
  WorkRequire(item?.GetValueKind()==JsonValueKind.Number&&item.I()==item.D()&&item.I()>=0&&item.I()<=max,"列表内的整数超出范围");return item.I();
 }
 static bool AllSwapParts(Obj settings,bool swap){
  if(settings.ContainsKey("allParts")){
   WorkBool("allParts","全部位单件对比").Check(settings);
   WorkRequire(swap,"allParts 仅适用于试换。");
  }
  var all=settings["allParts"].Yes();
  WorkRequire(swap==(all||settings.ContainsKey("part"))&&!(all&&settings.ContainsKey("part"))&&
    (!swap||!settings.ContainsKey("fillMissing")),"试换需要指定 swapEquipped，再选 part 或 allParts=true，不能同时试补缺件。");
  return all;
 }
 BagStudy PrepareWorkBag(WorkGrant g,McpJob job,Obj settings){
  var profile=WorkSelected(g,settings["profileId"].Str(),true);
  GapTrial gap=null;
  bool swap=settings.ContainsKey("swapEquipped");
  bool all=AllSwapParts(settings,swap);
  if(swap||settings.ContainsKey("fillMissing")){
   var entry=WorkEquipped(profile).GetValueOrDefault(settings[swap?"swapEquipped":"fillMissing"].Str());
   gap=PrepareGaps(profile.Bag,entry,job.Plan,settings["solo"].Yes(),swap&&!all?settings["part"].I():null,all);
   gap=gap.Narrow(settings["gapFilters"] as Arr,profile.Original);
   settings.Remove("swapEquipped");settings.Remove("part");settings.Remove("allParts");
   settings.Remove("fillMissing");settings.Remove("solo");settings.Remove("gapFilters");gap.Configure(settings);
  }else WorkRequire(settings["roles"] is Arr&&!settings.ContainsKey("solo")&&!settings.ContainsKey("gapFilters"),"请选择试配队员，或用 fillMissing 试补缺件、swapEquipped 与 part 或 allParts 试换一件。");
  var plans=new Arr((gap?.Plan??job.Plan).Copy());
  foreach(var id in settings["otherRuns"] as Arr??[]){
   WorkRequire(id?.GetValueKind()==JsonValueKind.String,"请输入同一会话的试排编号");
   var next=WorkRun(g,id.Str());
   WorkRequire(next.Revision==planRevision||next.PublishedAt==planRevision,"共同试配需要基于当前修订的试排","revision_conflict");
   plans.Add(next.Plan.Copy());
  }
  job.Profile=profile;settings.Remove("profileId");settings.Remove("otherRuns");
  var windows=new HashSet<int>();
  foreach(var row in settings["limits"] as Arr??[]){
   WorkCheck(row as Obj,BagLimitFields());
   int t=row["team"].I();
   WorkRequire(t<plans.Count&&windows.Add(t),"指定帧的队伍不存在或重复");
   WorkRequire(row["who"].I()<plans[t]["team"].AsArray().Count&&row["target"].I()<=EnemyLibrary.TargetCount(plans[t]),"指定帧的队员或敌人不存在");
   WorkRequire(row["from"]!=null||settings["goal"].Str()!="window"&&row["to"]==null&&row["minDamage"].D()==0,"请指定起始帧");
   int from=row["from"].I(),to=row["to"]?.I()??from;
   WorkRequire(from<=to&&to<=Math.Floor(plans[t]["duration"].D()*60),"指定帧超出排轴时长或结束帧早于起始帧");
  }
  WorkRequire(settings["goal"].Str()!="window"||windows.Count==plans.Count,"按指定帧优化时请为每支队伍给出 limits");
  var roleIds=new HashSet<string>();
  foreach(var role in settings["roles"].AsArray()){
   WorkCheck(role as Obj,BagRoleFields());role["team"]??=0;
   int team=role["team"].I(),who=role["who"].I();
   WorkRequire(team<plans.Count&&who<plans[team]["team"].AsArray().Count&&roleIds.Add(team+"."+who),"试配队员不存在或重复");
   var slots=role["slots"].AsArray().Select(x=>StudyInteger(x,5)).ToArray();
   if(slots.Any(s=>s<5))profile.RequireSection("artifacts");
   if(slots.Contains(5))profile.RequireSection("weapons");
   if(role["character"].Yes())profile.RequireSection("characters");
   WorkRequire(slots.Distinct().Count()==slots.Length&&(slots.Length>0||role["character"].Yes()),"请选择不同部位或库存角色练度");
   if(role["force"] is Obj force)foreach(var (key,id) in force.ToArray()){
    WorkRequire(slots.Any(s=>s.ToString()==key)&&id?.GetValueKind()==JsonValueKind.String,"只能固定已选择的部位");
    force[key]=profile.Original(id.Str());
   }
   if(role["set"].Str() is {Length:>0} setKey){
    WorkRequire(db["sets"][setKey]!=null,"试配需要已支持的内置圣遗物套装");
    bool single=EarlySets.Crown(setKey);
    role["pieces"]??=single?1:4;
    WorkRequire(single?role["pieces"].I()==1:role["pieces"].I() is 2 or 4,
     single?"此套装只有理之冠，件数需为 1":"普通套装件数需为 2 或 4");
   }
  }
  if(settings["upgrades"].Str() is "steps" or "custom")profile.RequireSection("materials");
  WorkRequire((settings["upgrades"].Str()=="custom")==settings.ContainsKey("targets"),"自选升级时需指定 targets");
  foreach(var row in settings["targets"] as Arr??[]){
   WorkCheck(row as Obj,BagUpgradeFields());WorkRequire(roleIds.Contains(row["role"].Str()),"升级对象必须是试配队员");
   row["talents"]??=new Arr(0,0,0);foreach(var t in row["talents"].AsArray())StudyInteger(t,10);
   foreach(string key in new[]{"level","ascend","weaponLevel","weaponAscend"})row[key]??=0;
  }
  settings["budget"]??=24;return new(profile,plans,settings,[],gap);
 }
 static Obj WorkBagRow(J candidate,WorkProfile profile){
  var result=WorkSubset(candidate,"number","group","category","requests","payment","outcome","delta","upgradeDelta");
  result["swaps"]=McpArr(candidate["swaps"].AsArray().Select(change=>{
   var row=WorkSubset(change,"team","who","slot","key","from","owner","level","borrowed","unknown");
   row["itemId"]=profile.Items[change["id"].Str()];return row;
  }));
  result["order"]=McpArr(candidate["order"].AsArray().Select(m=>{
   var step=WorkSubset(m,"team","who","slot","owner","from","review");
   step["itemId"]=profile.Items[m["id"].Str()];
   if(m["displaced"]!=null)step["displacedItemId"]=profile.Items[m["displaced"].Str()];
   return step;
  }));
  return result;
 }
 static Task<J> CallBag(Arr plans,InventorySnapshot snapshot,Obj options,J candidate,CancellationToken token,string tempRoot=null)=>
  Bridge("inventory",extra:new Obj{{"op",candidate==null?"trial":"verify"},{"plans",plans.Copy()},{"state",snapshot.ForBridge()},
   {"options",options.Copy()},{"candidate",candidate.Copy()}},token:token,tempRoot:tempRoot);
 static async Task RunBagStudy(McpJob job,BagStudy bag,J selected,CancellationToken token){
  var profile=bag.Profile;var data=await CallBag(bag.Plans,profile.Bag,bag.Options,selected,token,job.TempRoot);
  token.ThrowIfCancellationRequested();
  WorkRequire(profile.Fresh(),"背包或练度已变化，已放弃这次试配","profile_changed");
  if(selected==null){
   job.Bag=bag;
   foreach(var group in data["groups"].Pairs())foreach(var row in group.Value.AsArray()){
    bag.Candidates.Add(row.Copy());job.StudyRows.Add(WorkBagRow(row,profile));
   }
   job.Summary=WorkSubset(data,"base","goal","seed","samples","stats","roles","frontiers","plannedTeams","stable");
   job.Summary["requiresVerification"]=true;
  }else{
   job.Summary=WorkSubset(data,"applicable","base");job.Summary["candidate"]=WorkBagRow(data["row"],profile);
   job.StudyRows=data["details"].Copy().AsArray();
   if(data["applicable"].Yes()&&bag.Gap?.Solo!=true)job.Verified=data["plans"].Copy().AsArray();
  }
  if(bag.Gap!=null){
   job.Summary[bag.Gap.Swapping?"swap":"gap"]=bag.Gap.Summary();
   if(bag.Gap.Swapping&&selected==null){
    var options=data["groups"]["now"].AsArray();
    job.Summary["comparison"]=options.Count==0?"noEligible":options[0]["delta"].D()>0?"improved":"keep";
   }
   if(bag.Gap.Solo){
    job.Summary["readOnly"]=true;
    if(selected!=null){job.Summary["verified"]=data["applicable"].Yes();job.Summary["applicable"]=false;}
   }
  }
 }
}
