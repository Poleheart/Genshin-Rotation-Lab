namespace Rotation;

partial class MainWin {
 static J WorkMember(J p,int slot)=>p["team"].At(slot)??throw new McpException("invalid_argument","指定队员不在队伍中");
 static void WorkPutMember(J p,int slot,J member){
  var team=p["team"].AsArray();string id=member["id"].Str();
  WorkRequire(slot>=0&&slot<=team.Count&&slot<4,"请选择有效的队伍位置，最多 4 人");
  WorkRequire(!team.Where((m,i)=>i!=slot).Any(x=>x["id"].Str()==id),"该角色已在队内。","duplicate_actor");
  if(slot==team.Count)team.Add(member.Copy());else team[slot]=member.Copy();
 }
 static void WorkRemoveMember(J p,int slot){
  var team=p["team"].AsArray();WorkMember(p,slot);
  WorkRequire(team.Count>1,"至少保留一名角色");
  team.RemoveAt(slot);
  var steps=p["steps"].AsArray();
  for(int i=steps.Count-1;i>=0;i--){
   var s=steps[i];int who=s["who"].I();
   if(who==slot)steps.RemoveAt(i);else if(who>slot)s["who"]=who-1;
  }
  if(p["interactive"] is Obj t&&t["initial"]!=null){
   int initial=t["initial"].I();t["initial"]=initial==slot?0:initial>slot?initial-1:initial;
  }
  InputTape.Reconcile(p);
 }
 static void WorkSwapMembers(J p,int from,int to){
  WorkRequire(from!=to,"请指定两个不同位置");
  var a=WorkMember(p,from);var b=WorkMember(p,to);
  var team=p["team"].AsArray();team[from]=null;team[to]=a;team[from]=b;
  int Swap(int i)=>i==from?to:i==to?from:i;
  foreach(var s in p["steps"].AsArray())s["who"]=Swap(s["who"].I());
  if(p["interactive"] is Obj t)t["initial"]=Swap(t["initial"].I());
 }
 static void WorkMemberField(J c,string key,J value){
  if(key=="talents"){
   var talents=value.AsArray();
   for(int i=0;i<3;i++){
    J level=talents[i];
    WorkRequire(level?.GetValueKind()==JsonValueKind.Number&&level.I()==level.D()&&level.I() is >=1 and <=10,"三项基础天赋等级应为 1 至 10");
   }
  }
  if(key is "wp" or "params")WorkRequire(Regex.IsMatch(value.Str(),@"\A(?:[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+(?:,[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+)*)?\z"),"参数应写成 hold=1 或 ticks=6,short=0 等整数形式");
  c[key]=value.Copy();
 }
 void WorkSelectGear(J p,J member,string key,int part){
  bool weapon=part<0;string kind=weapon?"weapon":"set";
  string type=WorkActor(member)["type"].Str();
  Obj data=null;
  if(GearMods.Find(key) is {} mod){
   WorkRequire(mod.Enabled&&mod.Graph.Kind==kind&&(!weapon||mod.Gear.Type==type),"装备已停用或类型不符");
   data=ReleaseInputs.NewMount(mod.Snapshot.Copy()).AsObject();
  }else if(key==(weapon?"labblueprint":"labblueprintset")){
   WorkRequire(p["blueprints"] is Arr group&&group.Any(x=>x["who"].Str()==member["id"].Str()&&x["kind"].Str()==kind),"缺少已绑定的临时装备蓝图");
  }else if(weapon)WorkRequire(db["weapons"][key]?["type"].Str()==type,"武器不存在或与角色武器类型不符","gear_mismatch");
  else WorkRequire(key==""||db["sets"][key]!=null,"找不到该套装");
  if(!weapon&&(EarlySets.Crown(key)||data?["circletOnly"].Yes()==true))
    WorkRequire(part==4,"此套装仅可装备在理之冠，请选择 part=4","gear_mismatch");
  GearLibrary.Select(member,key,data,part);
 }
 void WorkArtifact(J p,Obj a){
  int part=a["part"].I();var member=WorkMember(p,a["slot"].I());var piece=member["pieces"][part];
  WorkRequire(a.Count>2,"请指定圣遗物属性");
  if(a["main"] is {} main)WorkRequire(db["mains"][part].AsArray().Any(x=>x.Str()==main.Str()),"该部位不能使用此主词条");
  if(a["subs"] is Arr subs){
   var normalized=new Arr();
   foreach(var pair in subs){
    if(pair is not Arr {Count:2}||pair[0]?.GetValueKind()!=JsonValueKind.String||pair[1]?.GetValueKind()!=JsonValueKind.Number||
      pair[1].D(-1) is <0 or >99999||pair[0].Str()!=""&&!db["subKeys"].AsArray().Any(x=>x.Str()==pair[0].Str()))
     throw new McpException("invalid_argument","副词条格式为 [属性编号,数值]，百分比填面板值");
    normalized.Add(pair.Copy());
   }
   while(normalized.Count<4)normalized.Add(new Arr("",0));
   piece["subs"]=normalized;
  }
  if(a.ContainsKey("set"))WorkSelectGear(p,member,a["set"].Str(),part);
  if(a.ContainsKey("main"))WorkMain(piece,a["main"].Str());
  if(a.ContainsKey("value"))piece["value"]=a["value"].Copy();
 }
 void WorkMain(J piece,string key){piece["main"]=key;piece["value"]=db["maxMain"][key].Copy();}
 void RegisterWorkTeam(Action<PlanOp> add){
  var slot=WorkInt("slot","队伍位置",0,3,true);
  add(new("team.select","添加或更换角色","队伍",[slot,WorkString("id","角色编号",128,true)],(p,a)=>{
   if(!people.TryGetValue(a["id"].Str(),out var card))throw new McpException("missing_actor","未找到已启用的角色");
   WorkPutMember(p,a["slot"].I(),card["default"]);
  },"插入下一空位或替换该位置。使用角色图鉴默认配置，保留本位置动作。"));
  add(new("team.remove","移出队伍","队伍",[slot],(p,a)=>WorkRemoveMember(p,a["slot"].I()),"一并移除该角色的动作和绑定输入，后续队员向前递补。"));
  add(new("team.swap","交换队员位置","队伍",[slot,WorkInt("other","另一位置",0,3,true)],(p,a)=>WorkSwapMembers(p,a["slot"].I(),a["other"].I()),"动作与初始前台跟随角色。"));
  add(new("team.configure","设置角色练度","队伍",[slot,WorkNumber("level","等级"),WorkNumber("cap","突破上限"),WorkInt("cons","命之座",0,6),
   new("talents","基础天赋等级","array",false,3,3,Hint:"普通攻击、元素战技、元素爆发，均为 1 至 10"),
   WorkInt("hp","初始生命值",1,100,unit:"%"),WorkNumber("energy","初始能量"),WorkString("params","角色参数",399)],
   (p,a)=>{
    var c=WorkMember(p,a["slot"].I());WorkRequire(a.Count>1,"请指定角色属性");
    foreach(var (key,value) in a)if(key!="slot")WorkMemberField(c,key,value);
   },"突破上限可用 20、40、50、60、70、80、90、95、100。能量 -1 使用默认值。"));
  add(new("gear.weapon","调整武器","装备",[slot,WorkString("id","武器编号"),WorkNumber("wl","武器等级"),WorkNumber("wcap","武器突破上限"),
   WorkNumber("refine","精炼等阶"),WorkString("wp","武器参数",399)],(p,a)=>{
    var c=WorkMember(p,a["slot"].I());WorkRequire(a.Count>1,"请指定武器或属性");
    if(a.ContainsKey("id"))WorkSelectGear(p,c,a["id"].Str(),-1);
    foreach(var (key,value) in a)if(key is not ("slot" or "id"))WorkMemberField(c,key,value);
   }));
  add(new("gear.artifact","配置圣遗物","装备",[slot,WorkInt("part","部位",0,4,true),WorkString("set","套装编号，空字符串为散件"),
   WorkString("main","主词条"),WorkNumber("value","主词条数值",false),new("subs","副词条","array",false,0,4,Hint:"传完整副词条列表，每项为 [属性编号,面板数值]。不足四条补空。")],
   WorkArtifact,"部位按花、羽、沙、杯、冠排序。circletOnly 为 true 时只能选部位 4。更改主词条会带入满级值。与桌面自由编辑一致，自定义面板无需符合强化规则，优化器另行校验。"));
 }
}
