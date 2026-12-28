namespace Rotation;

sealed partial class IrResult {internal bool WatchViews;}

static partial class SharedNodes {
 internal static bool Identifier(string id)=>!string.IsNullOrEmpty(id)&&Regex.IsMatch(id,"^[a-zA-Z_][a-zA-Z0-9_.-]{0,95}$");
 static bool MountIdentifier(string id)=>!string.IsNullOrEmpty(id)&&id.Length<=1300&&Regex.IsMatch(id,@"\A[a-zA-Z_][a-zA-Z0-9_.-]*\z");
 internal static void Validate(BlueprintDoc d,BlueprintNode n,List<Issue> issues){
  void Error(string text,string port=null)=>issues.Add(new("shared."+n.Type,IssueLevel.Error,text,n.Id,port));
  if(n.Type is "publish" or "listen"){
   var e=n.Signal;
   if(e==null||!Identifier(e.Id)||e.Scope is not ("team" or "group" or "owner")||e.Version<1||e.Fields==null||e.Fields.Count>16||
     e.Fields.Any(f=>f==null||!Identifier(f.Id)||f.Unit is not ("number" or "percent" or "integer" or "boolean" or "object"))||
     e.Fields.Select(f=>f.Id).Distinct().Count()!=e.Fields.Count){Error("请检查事件编号、版本、权限和字段。字段编号须唯一。");return;}
   if(e.Id.StartsWith("core.")){
    if(n.Type=="publish"||!Native.TryGetValue(e.Id,out var built))Error("内置事件由引擎发布，请选择有效的监听入口。");
    else if(built.Version!=e.Version||built.Scope!=e.Scope)Error("内置事件「"+e.Id+"」的版本或权限不一致，请重新选择。");
    else {
      // A stored graph can omit fields made optional in a newer engine.
      // Keep saved sockets intact, and reject unknown or retyped fields.
      foreach(var f in e.Fields){
        var expected=built.Fields.FirstOrDefault(x=>x.Id==f.Id);
        if(expected==null||expected.Unit!=f.Unit||expected.Optional!=f.Optional)
          Error("内置事件「"+e.Id+"」的字段「"+f.Id+"」不存在，或其类型、必填状态已改变。","field."+f.Id);
      }
      foreach(var f in built.Fields)
        if(!f.Optional&&!e.Fields.Any(x=>x.Id==f.Id))Error("内置事件「"+e.Id+"」缺少必填字段「"+f.Id+"」。","field."+f.Id);
    }
   }
   // An immediate, unfiltered publication back to this permanent listener
   // cannot terminate. Branches, timers and dynamic recipients are resolved
   // by the engine with the complete set of active mounts.
   if(n.Type=="publish"&&!d.Links.Any(l=>l?.To?.Node==n.Id&&l.To.Port=="objects")){
     var from=d.Links.FirstOrDefault(l=>l?.To?.Node==n.Id&&l.To.Port=="in"&&l.From?.Port=="then")?.From?.Node;
     if(d.Nodes.FirstOrDefault(v=>v?.Id==from) is {Type:"listen",PerCast:false} start&&start.Signal?.Id==e.Id)
       Error("事件「"+e.Name+"」会在同一帧无条件回发到「"+start.Name+"」。请先检查退出条件，跨帧执行再接定时节点。","in");
   }
   foreach(var o in d.Nodes.Where(x=>x!=n&&x?.Signal?.Id==e.Id)){
    if(o.Signal.Version!=e.Version||o.Signal.Scope!=e.Scope||e.Fields.Any(f=>{
      var pair=o.Signal.Fields?.FirstOrDefault(x=>x?.Id==f.Id);
      return pair==null?!f.Optional:pair.Unit!=f.Unit||pair.Optional!=f.Optional;
    })){Error("事件 "+e.Id+" 与「"+o.Name+"」版本、权限或字段不一致，请重新绑定。");break;}
   }
  }
  if(n.Type is "sharedRead" or "sharedWrite" or "exposeBuff"){
   var b=n.Binding;
   if(b==null||!Identifier(b.Name)||!MountIdentifier(b.Host)||b.Version<1||!PublicEffects.Units.ContainsKey(b.Unit??"")||string.IsNullOrWhiteSpace(b.Slot))
      Error("请指定对方挂载编号、端口、版本和效果槽位。编号用字母或下划线开头。");
   if(n.Type!="exposeBuff"&&b!=null){
      if(!PublicEffects.Picks.ContainsKey(b.Pick??"latest")||b.Pick=="index"&&n.Num is <0 or >63)
         Error("请选择有效实例。按序号读取时从 0 开始，上限为 63。","index");
      if(n.Type=="sharedRead"&&b.Unit=="boolean"&&n.Text is "sumStored" or "sumInitial" or "sumFinal")
         Error("布尔值不能按层求和，请选择单个实例。","value");
   }
  }
  if(n.Type=="values"&&(n.Table?.Count is null or 0 or >256||!Lists.ContainsKey(n.Text)))Error("数值列表接受 1 至 256 项。");
  if(n.Type=="draw"){
   if(n.Text=="combatDisk"&&(n.BoxW<0||n.BoxW>n.BoxL||n.BoxL>120))Error("内外半径应在 0 至 120 米范围内，内半径不能超过外半径。");
   if(n.Text=="weight"&&(n.Table?.Count is null or 0 or >256||n.Table.Any(v=>v<0)||n.Table.Sum()<=0))Error("权重须非负，至少有一个正值。");
   if(n.Text is "real" or "int" or "combatReal" or "combatInt" or "combatShuffle"&&(n.BoxW>n.BoxL||n.Text is "int" or "combatInt" or "combatShuffle"&&(n.BoxW!=Math.Truncate(n.BoxW)||n.BoxL!=Math.Truncate(n.BoxL))))Error("请检查抽样范围与整数限制。");
  }
  if(n.Type=="readScan"){
    bool Connected(string name)=>d.Links.Any(l=>l.To.Node==n.Id&&l.To.Port==name);
    if(!Connected("ago")&&!Connected("frames")&&n.Delay+n.Duration>601)Error("取景最多向前读取 600 帧，请缩短取景帧数或截止偏移。","frames");
    if(n.Text is not ("" or null or "mark" or "volley" or "load"))Error("未知的取景方式。");
  }
  if(n.Type=="filterSet"&&n.Num is <0 or >128)Error("对象数量须在 0 至 128 之间。");
  if(n.Type=="startListener"&&d.Kind!="skill"&&(n.RequireExec||d.Links.Any(l=>l?.To?.Node==n.Id&&l.To.Port=="cast")))Error("按施放清理仅用于技能图。");
 }
 static Obj Schema(SignalSchema e)=>new(){
  ["id"]=e.Id,["version"]=e.Version,["scope"]=e.Scope,["name"]=e.Name,
  ["fields"]=new Arr(e.Fields.Select(f=>(J)new Obj{["id"]=f.Id,["unit"]=f.Unit,["optional"]=f.Optional}).ToArray())
 };
 internal static Obj Listen(BlueprintNode n)=>new(){["signal"]=Schema(n.Signal),["node"]=n.Id,["priority"]=n.Num,["temporary"]=n.PerCast};
 static Obj Binding(BlueprintNode node,Func<J> index){
   var b=node.Binding;
   var result=new Obj{["host"]=b.Host,["slot"]=b.Slot,["name"]=b.Name,["version"]=b.Version,["unit"]=b.Unit};
   if(b.Pick is not (null or "latest"))result["pick"]=b.Pick;
   if(b.Pick=="index")result["index"]=index()??new Obj{["const"]=node.Num};
   return result;
 }
 static BlueprintNode Input(BlueprintNode n,string port,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming)
  =>incoming.TryGetValue(n.Id+"\u0001"+port,out var l)?nodes[l.From.Node]:null;
 internal static bool SetDefault(BlueprintNode n)=>n.Type=="skillSetIn"&&n.DefaultSet is { } key&&key!="member"&&Sets.ContainsKey(key);
 internal static Obj Set(BlueprintNode n,string port,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult r,int depth=0){
  BlueprintNode Get(string key)=>Input(n,key,nodes,incoming);
  var q=Get(port);if(q==null)return null;
  if(depth>10||++r.StepCount>8192){r.Issues.Add(new("objects.limit",IssueLevel.Error,"集合查询嵌套过深或规模过大。",n.Id,port));return new();}
  Obj Child(string id)=>Set(q,id,nodes,incoming,r,depth+1);
  Obj s=new();
  switch(q.Type){
   case "skillSetIn":
    // A connected but empty set is still an explicit choice.
    return r.Sockets?.Set(q.Id)??(SetDefault(q)?new Obj{["group"]=q.DefaultSet}:null);
   case "objects":s["group"]=q.Text;s["index"]=q.Num;SkillIr.WiredNode(s,q,nodes,incoming,r,"index");break;
   case "readScan":
    if(q.Text is "" or null)r.WatchViews=true;
    s["group"]="scan";s["node"]=q.Id;
    s["view"]=new Obj{["profile"]=q.Text??"",["frames"]=q.Duration,["ago"]=q.Delay,["cap"]=q.Num,["angle"]=q.BoxL,["radius"]=q.BoxW,["swept"]=q.Shared};
    if(Child("input") is Obj subset)s["left"]=subset;
    SkillIr.WiredNode(s,q,nodes,incoming,r);break;
   case "gateSet":
    s["group"]="gate";s["ref"]=Input(q,"record",nodes,incoming)?.Id;
    s["tag"]=incoming[n.Id+"\u0001"+port].From.Port;s["left"]=Child("objects");break;
   case "combineSet":s["group"]=q.Text;s["left"]=Child("left");s["right"]=Child("right");break;
   case "filterSet":
    s["group"]="filter";s["left"]=Child("input");s["order"]=q.Status;s["origin"]=q.Text;
    if(!string.IsNullOrWhiteSpace(q.WithStatus))s["withStatus"]=q.WithStatus.Trim();
    if(!string.IsNullOrWhiteSpace(q.WithoutStatus))s["withoutStatus"]=q.WithoutStatus.Trim();
    if(q.Overlap)s["overlap"]=true;
    s["limit"]=q.Num;SkillIr.WiredNode(s,q,nodes,incoming,r,"limit","overlap");s["element"]=q.Element;s["tag"]=q.Key;s["actor"]=q.Stack;
    if(SkillIr.AreaAt(q,"area",nodes,incoming,r) is Obj area)s["area"]=area;
    break;
   case "skillMembers":s["group"]="zone";s["ref"]=SkillIr.SlotOf(q,nodes,incoming,r);break;
   case "snapshotSet":s["group"]="snapshot";s["ref"]=q.Id;break;
   default:r.Issues.Add(new("objects.source",IssueLevel.Error,"集合没有有效来源。",q.Id));break;
  }
  return r.Mark(s,q.Id,"objects");
 }
 internal static Obj Command(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult r,Func<string,J> read){
  Obj op=new(){["node"]=n.Id};
  Obj SetAt(string key)=>Set(n,key,nodes,incoming,r);
  switch(n.Type){
   case "publish":
    op["op"]="publish";op["signal"]=Schema(n.Signal);op["mode"]=n.Rotate?"each":"once";
    if(SetAt("objects") is Obj rec)op["targets"]=rec;
    var values=new Obj();
    foreach(var f in n.Signal.Fields)if(Input(n,"field."+f.Id,nodes,incoming)!=null)values[f.Id]=read("field."+f.Id);
    op["values"]=values;break;
   case "startListener" or "stopListener":
    op["op"]=n.Type=="startListener"?"start":"stop";op["ref"]=Input(n,"listener",nodes,incoming)?.Id;
    op["frames"]=n.Duration;op["mode"]=n.RequireExec?"cast":"owner";break;
   case "recordHit":op["op"]="recordHit";op["mode"]=n.Shared?"contact":"execute";op["frames"]=n.ICD;op["targets"]=SetAt("objects");break;
   case "snapshotSet":op["op"]="snapshot";if(n.Rotate)op["mode"]="shuffle";op["targets"]=SetAt("input");break;
   case "forObjects":op["op"]="foreach";op["targets"]=SetAt("objects");break;
   case "draw":op["op"]="sample";op["mode"]=n.Text;op["min"]=n.BoxW;op["max"]=n.BoxL;
    if(n.Text=="weight")op["weights"]=JsonSerializer.SerializeToNode(n.Table);break;
   case "sharedWrite":op["op"]="store";op["access"]=Binding(n,()=>Input(n,"index",nodes,incoming)==null?null:read("index"));op["values"]=new Obj{["value"]=read("value")};break;
  }
  if(n.Type is "publish" or "startListener" or "draw" or "snapshotSet" or "recordHit")SkillIr.WiredNode(op,n,nodes,incoming,r);
  return r.Mark(new Obj{["type"]="shared",["operation"]=op},n.Id);
 }
 internal static Obj Value(BlueprintNode n,string port,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult r,Func<string,J> read){
  var value=new Obj();
  Obj SetAt()=>Set(n,"objects",nodes,incoming,r);
  var index=()=>Input(n,"index",nodes,incoming)==null?new Obj{["const"]=n.Value}:read("index");
  void Op(string name,string field=null,string reference=null){
   value["op"]=name;if(field!=null)value["field"]=field;if(reference!=null)value["ref"]=reference;
  }
  switch(n.Type){
   case "listen":Op("event",port);break;
   case "publish":Op("publishID",null,n.Id);break;
   case "eventData":Op("event",n.Text);break;
   case "eventElement":
     if(Input(n,"elementId",nodes,incoming)==null)Op("event","isElement",n.Element);
     else{
       string[] engineOrder=["none","pyro","hydro","dendro","electro","cryo","anemo","geo","physical"];
       int code=Array.IndexOf(engineOrder,n.Element);
       if(code<0)r.Issues.Add(new("event.element",IssueLevel.Error,"请选择要匹配的元素类型。",n.Id));
       return new Obj{["op"]="eq",["args"]=new Arr(read("elementId"),new Obj{["const"]=code})};
     }
     break;
   case "eventTag":Op("event",n.HitTag=="hold"?"heldSkill":"tag",n.HitTag);break;
   case "eventKey":Op("event","key",n.Key);break;
   case "draw":Op(port=="ordinal"?"ordinal":port=="y"?"sampleY":"sample",null,n.Id);break;
   case "sampleId":Op("sampleID");break;
   case "sampleObject":Op("item","id");value["at"]=index();value["set"]=SetAt();break;
   case "forObjects":if(port=="index")Op("index");else Op("event","current");break;
   case "property":
     if((n.Text is "constructDistance" or "constructKind")&&!SharedNodes.Constructs.ContainsKey(n.Stat??""))r.Issues.Add(new("object.construct",IssueLevel.Error,"请选择要查询的岩造物。",n.Id));
     if(n.Text=="partyTrait"&&!ActorOps.ValidTrait(n.Stat))r.Issues.Add(new("object.partyTrait",IssueLevel.Error,"请填入单行特性名，上限 144 字节。",n.Id));
     if(n.Text=="characterKey"&&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.character",IssueLevel.Error,"请选择角色。",n.Id));
     if(n.Text is "weaponParam" or "hasWeaponParam"&&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.weaponParam",IssueLevel.Error,"请填写武器参数名。",n.Id));
     if(n.Text=="region"&&!SharedNodes.Regions.ContainsKey(n.Stat??""))r.Issues.Add(new("object.region",IssueLevel.Error,"请选择角色所属地区。",n.Id));
     if(n.Text=="enemyCount"&&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.counter",IssueLevel.Error,"请填写敌人计数编号。",n.Id));
     if(n.Text is "memberMark" or "memberMarkLeft" &&(string.IsNullOrWhiteSpace(n.Stat)||n.Stat.IndexOfAny(['\r','\n'])>=0))r.Issues.Add(new("object.memberMark",IssueLevel.Error,"请填写单行队员标记名。",n.Id));
     if(n.Text is "gameStatus" or "gameStatusLeft" &&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.status",IssueLevel.Error,"请填写战斗状态编号。",n.Id));
     Op("field",n.Text=="element"&&port=="menu"?"attackElement":n.Text);value["at"]=read("object");value["stat"]=n.Stat;break;
   case "containsObject":Op("contains");value["set"]=SetAt();value["at"]=read("object");break;
   case "summarize":
     if(n.Text!="count"&&n.Key=="enemyCount"&&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.counter",IssueLevel.Error,"请填写敌人计数编号。",n.Id));
     if(n.Text!="count"&&n.Key is "memberMark" or "memberMarkLeft" &&(string.IsNullOrWhiteSpace(n.Stat)||n.Stat.IndexOfAny(['\r','\n'])>=0))r.Issues.Add(new("object.memberMark",IssueLevel.Error,"请填写要统计的单行队员标记名。",n.Id));
     if(n.Text!="count"&&n.Key is "gameStatus" or "gameStatusLeft" &&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.status",IssueLevel.Error,"请填写要统计的战斗状态编号。",n.Id));
     if(n.Text!="count"&&(n.Key is "constructDistance" or "constructKind")&&!SharedNodes.Constructs.ContainsKey(n.Stat??""))r.Issues.Add(new("object.construct",IssueLevel.Error,"请选择要查询的岩造物。",n.Id));
     if(n.Text!="count"&&n.Key=="partyTrait"&&!ActorOps.ValidTrait(n.Stat))r.Issues.Add(new("object.partyTrait",IssueLevel.Error,"请填入要统计的单行特性名，上限 144 字节。",n.Id));
     if(n.Text!="count"&&n.Key=="characterKey"&&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.character",IssueLevel.Error,"请选择要统计的角色。",n.Id));
     if(n.Text!="count"&&n.Key is "weaponParam" or "hasWeaponParam"&&string.IsNullOrWhiteSpace(n.Stat))r.Issues.Add(new("object.weaponParam",IssueLevel.Error,"请填写要统计的武器参数名。",n.Id));
     if(n.Text!="count"&&n.Key=="region"&&!SharedNodes.Regions.ContainsKey(n.Stat??""))r.Issues.Add(new("object.region",IssueLevel.Error,"请选择要统计的地区。",n.Id));
     Op(n.Text,n.Key);value["stat"]=n.Stat;value["set"]=SetAt();break;
   case "sampleFacing":
     r.WatchViews=true;
     Op("sampleFacing",port);value["index"]=n.Delay;
     if(Input(n,"ago",nodes,incoming)!=null)value["at"]=read("ago");break;
   case "readScan":Op("viewEnabled",n.Text??"");break;
   case "values":Op("list",n.Text);value["table"]=JsonSerializer.SerializeToNode(n.Table);value["at"]=index();break;
   case "sharedRead":
     Op("read",port=="value"?n.Text:port);
     if(port=="isStat")value["stat"]=n.Stat;
     value["access"]=Binding(n,()=>Input(n,"index",nodes,incoming)==null?null:read("index"));break;
   case "grantCount":Op("granted",null,Input(n,"target",nodes,incoming)?.Id);value["set"]=SetAt();break;
   default:r.Issues.Add(new("shared.data",IssueLevel.Error,"无效的输出端口。",n.Id,port));break;
  }
  return new Obj{["source"]=value};
 }
 internal static void Exports(Obj spec,BlueprintDoc doc,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult r,BlueprintDoc authored){
  if(r.WatchViews)spec["watchViews"]=true;
  var list=new Arr();
  // M may remove a creator, one of its effects, a listener, or just the
  // export. Retain valid declared interfaces in a closed state so that a
  // consumer can still compile with exactly the same binding.
  var muted=authored.Nodes.Any(t=>t.Muted);
  var keys=muted?PublicEffects.Spawns(spec).Select(x=>x["key"].Str()).ToHashSet():null;
  foreach(var original in authored.Nodes.Where(n=>n.Type=="exposeBuff")){
   if(!nodes.TryGetValue(original.Id,out var n)){
    var owner=PublicEffects.Input(authored,original,"target");
    var link=original.Binding;
    if(muted&&owner?.Type=="createBuff"&&link!=null&&Identifier(link.Name)&&MountIdentifier(link.Host)&&
       link.Version>0&&PublicEffects.Units.ContainsKey(link.Unit??"")&&BuffClosure.Slots(owner).Contains(link.Slot))
      Append(original,owner,true);
    continue;
   }
   var key=Input(n,"target",nodes,incoming);
   if(key?.Type!="createBuff"){r.Issues.Add(new("shared.export",IssueLevel.Error,"请连接创建 Buff 的 Key。",n.Id,"target"));continue;}
   var b=n.Binding;
   if(!BuffClosure.Slots(key).Contains(b.Slot))r.Issues.Add(new("shared.slot",IssueLevel.Error,"效果槽位不存在。",n.Id,"target"));
   Append(n,key,muted&&!keys.Contains(key.Id));
  }
  void Append(BlueprintNode n,BlueprintNode key,bool disabled){
   var b=n.Binding;
   if(list.Any(x=>x["name"].Str()==b.Name))r.Issues.Add(new("shared.duplicate",IssueLevel.Error,"公开端口编号重复。",n.Id));
   var record=new Obj{["key"]=key.Id,["name"]=b.Name,["client"]=b.Host,["slot"]=b.Slot,["unit"]=b.Unit,["version"]=b.Version,["write"]=b.Write};
   if(disabled)record["disabled"]=true;
   list.Add(r.Mark(record,n.Id));
  }
  if(list.Count>0)spec["exports"]=list;
 }
}
