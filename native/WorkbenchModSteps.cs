namespace Rotation;

partial class MainWin {
 static readonly string[] ActorFields=["stars","el","type","asc","charges","energy","stamina","particleDelay","baseEM","curve","promotion","growth","effectIdentity","body","region"];
 static readonly string[] MoveFields=["name","frames","hit","ratio","growth","element","units","cd","recovery"];
 static readonly string[] GearFields=["star","minStar","type","curve","parts","substat","attack","secondary","ascension"];
 static readonly string[] ReactionFields=["trigger","aura","priority","reverse","damage","delay","formulaType"];
 static readonly string[] ElementFields=["color","code","resistance","cooldown"];
 static Obj WorkModSteps()=>McpObj(
  ("fields",McpObj(("actor",McpStrings(ActorFields)),("weapon",McpStrings(GearFields)),("set",McpStrings(["star","minStar","parts","circletOnly"])),
   ("reaction",McpStrings(ReactionFields)),("element",McpStrings(ElementFields)),("elementRules",McpStrings(["budget","routes","native","flow"])),
   ("rules",McpStrings(["groups","attributes","ports"])),("usage","{op:'fields',values:{...}}。数组整体替换，结构见 source。reaction 的 formulaType 表示原定义的公式类型。"))),
  ("normals","count 为 1 至 6，或用 order 指定旧段号序列，0 新增空段"),
  ("move",McpObj(("slot","skill / burst / charge / attack1 等"),("values",McpStrings(MoveFields)))),
  ("trait","action 为 add / remove / name / shift。add 可传 level 指定命座或 ascension 指定天赋。name 为新名称，slot 指定已有挂载位。"),
  ("graph","可选 slot 指定角色技能、天赋或命座。默认编辑当前源图。entryId 和可选 sourceSlot 从其他对象复制。也可用 draftId 和 draftRevision 复制已授权副本，或 template 选 blank / skill / modifier。definition 可提供完整的可编辑源图对象，与其他来源互斥。slot 写 $last 表示紧接在新增天赋或命座之后挂载。commands 为现有蓝图编辑命令。"),
  ("ports","先用 section=ports 查询节点参数。graph.commands 可用 set_port 传 nodeId、portId 与 value、choice 或 text。show_port 切换 direction=input/output 和 visible。rewire 传 linkId 与变化的 from、fromPort、to 或 toPort，保留连线编号。编辑组内节点用 scopeId 指定组编号。"),
  ("evidence","通过 slot 和 values 中的 group、node、field 定位参数。写入 title、version、state（游戏文本 / 社区资料 / 本机实测 / 暂定 / 来源冲突）、source、date、input、unit、condition、test、checked、clip。study 可附 read_workbench_mods 的 calibration 记录。省略保留，clearStudy=true 清除。保存会记录当前值。remove=true 仅移除这条标注。"),
  ("mount","entryId 选已发布对象。武器和套装挂载 modifier，套装另有 minPieces。仅限理之冠时设 circletOnly=true，每个挂载的 minPieces 填 1。元素规则集挂载 element / reaction。怪物用 preset 选 "+string.Join(" / ",EnemyLayout.Presets.Select(x=>x.Key))+"，或 entryId 加 groupId。"),
  ("unmount","角色指定 slot。装备、怪物和元素规则集按 id 解除，装备按 mount，怪物按事件组编号，规则集按元素或反应编号。"),
  ("rule.node","普通直伤图按 nodeId 修改 values，支持 name / value / args / muted / x / y。"),
  ("formula","元素及反应公式，传 formulaType 选内置模板或 definition 替换公式图。"));
 static void ModFields(J target,Obj values,string[] allow){
  WorkRequire(target is Obj&&values is {Count:>0},"请列出要修改的字段");
  foreach(var (key,value) in values){
   WorkRequire(allow.Contains(key)&&value!=null,"字段未开放或缺少数值，请查询 guide","unknown_field");
   var k=key=="formulaType"?"path":key;
   if(key is "groups" or "attributes" or "ports" or "curve" or "promotion" or "parts" or "attack" or "secondary" or "ascension" or "routes" or "native" or "flow" or "args"){
    if(key=="curve"&&target["attack"]!=null)McpEditCommands.Text(values,key,128,true);
    else WorkRequire(value is Arr{Count:<=1024},"请传入合法的列表");
   }else if(key is "reverse" or "muted" or "circletOnly")WorkBool(key,key,true).Check(values);
   else if(key is "el" or "type" or "asc" or "name" or "element" or "substat" or "color" or "trigger" or "aura" or "damage" or "formulaType" or "effectIdentity" or "body" or "region"||key=="growth"&&target["moves"]!=null)
    McpEditCommands.Text(values,key,128,key is "substat" or "damage" or "effectIdentity");
   else McpEditCommands.Number(values,key);
   target[k]=value.Copy();
  }
 }
 void ApplyModStep(ModCatalog catalog,string kind,J data,Obj step,List<ModEntry> reads,Arr changes,J tools){
  var op=McpEditCommands.Text(step,"op");var body=data["graph"]??data["actor"]??data["source"]??data;
  var parameters=step.Copy().AsObject();parameters.Remove("op");
  var change=McpObj(("op",op));changes.Add(change);
  var values=step["values"] as Obj;
  string slot=McpText(step,"slot");
  var slotField=WorkString("slot","技能或天赋挂载位",64);
  WorkArg Bag()=>new("values","字段","object",true,1,32);
  ModEntry Pick(){
   var entry=ModPick(catalog,McpEditCommands.Text(step,"entryId"));
   WorkRequire(entry.State is ModState.Published or ModState.Draft,"请选用可用的发布对象或草稿");
   if(entry.Registered&&!reads.Contains(entry))reads.Add(entry);
   change["source"]=entry.Key;return entry;
  }
  switch(op){
   case "evidence":{
    WorkCheck(parameters,slotField,Bag(),WorkBool("remove","移除标注"),WorkBool("clearStudy","清除实测"));
    var raw=EvidenceBook.Sources(kind,data).FirstOrDefault(r=>r.Slot==slot).Raw;
    WorkRequire(raw is Obj,"找不到这份蓝图，请核对角色挂载位。");
    WorkRequire(values.All(p=>p.Key=="study"&&p.Value is Obj||p.Value?.GetValueKind()==JsonValueKind.String&&p.Key is
     "group" or "node" or "field" or "title" or "version" or "state" or "source" or "date" or "input" or "unit" or "condition" or "test" or "checked" or "clip" or "recorded"),
     "依据字段未开放或类型不匹配","unknown_field");
    var graph=Blueprint.Parse(raw.ToJsonString());
    WorkRequire(values["study"]==null||!step["clearStudy"].Yes(),"不能同时设置和清除校准记录。");
    EvidenceNote note;
    try{
     if(values["study"] is J study)Calibration.Parse(study);
     note=values.Deserialize<EvidenceNote>(EvidenceBook.Options);
     if(note.Study==null&&!step["clearStudy"].Yes())
      note=note with{Study=EvidenceBook.Notes(graph).FirstOrDefault(u=>u.Key==note.Key)?.Study};
    }catch(InvalidDataException ex){throw McpEditCommands.Bad(ex.Message);}
    try{EvidenceBook.Update(graph,note,step["remove"].Yes());}
    catch(InvalidDataException ex){throw McpEditCommands.Bad(ex.Message);}
    raw["evidence"]=JsonSerializer.SerializeToNode(graph.Evidence,EvidenceBook.Options);
    change["slot"]=slot;change["group"]=note.Group;change["node"]=note.Node;change["field"]=note.Field;
    change["removed"]=step["remove"].Yes();break;
   }
   case "fields":
    WorkCheck(parameters,Bag());
    if(kind=="reaction"&&values["formulaType"]!=null)ElementLibrary.SwitchFormula(body,values["formulaType"].Str(),tools);
    ModFields(kind is "weapon" or "set"?body["gear"]:body,values,kind switch{
     "weapon"=>GearFields,"set"=>["star","minStar","parts","circletOnly"],"actor" when body["base"].Str()==""=>ActorFields,
     "reaction"=>ReactionFields,"element"=>ElementFields,"elementRules"=>["budget","routes","native","flow"],
     "rules"=>["groups","attributes","ports"],_=>throw McpEditCommands.Bad("此对象没有可修改的基础字段")});
    change["fields"]=McpStrings(values.Select(x=>x.Key));break;
   case "normals" when kind=="actor":
    if(step["order"] is Arr order){
     WorkCheck(parameters,new WorkArg("order","段号","array",true,1,6));
     ActorLayout.Reorder(data,order.Select((x,i)=>McpEditCommands.Int(new Obj{["n"]=x.Copy()},"n",0,6)).ToArray());
    }else{WorkCheck(parameters,WorkInt("count","段数",1,6,true));ActorLayout.Resize(data,step["count"].I());}
    change["count"]=body["normals"].I();break;
   case "move" when kind=="actor":
    WorkCheck(parameters,slotField,Bag());
    WorkRequire(ActorLibrary.MountSlots(data).Contains(slot)&&body["moves"]?[slot]!=null,"找不到技能挂载位");
    ModFields(body["moves"][slot],values,MoveFields);change["slot"]=slot;break;
   case "trait" when kind=="actor":{
    var act=McpEditCommands.Text(step,"action");var actionField=WorkString("action","操作类型",16,true);
    var level=WorkInt("level","命之座层数",1,6);var name=WorkString("name","名称",60);
    if(act=="add"){
     WorkCheck(parameters,actionField,level,name,WorkInt("ascension","突破等级",0,6));
     WorkRequire(step["level"]==null||step["ascension"]==null,"请分别指定天赋或命座");
     slot=step["level"]==null?ActorLayout.AddPassive(data,step["ascension"].I()):ActorLayout.AddCons(data,step["level"].I());
    }else if(act=="remove"){WorkCheck(parameters,actionField,slotField);ActorLayout.RemoveTrait(data,slot);}
    else if(act=="shift"){WorkCheck(parameters,actionField,slotField,level);ActorLayout.MoveCons(data,slot,step["level"].I());}
    else{WorkCheck(parameters,actionField,slotField,name);WorkRequire(act=="name"&&step["name"]!=null,"请指定合法的天赋操作");}
    if(step["name"]!=null)ActorLayout.Traits(data).Single(x=>x["id"].Str()==slot)["name"]=step["name"].Copy();
    change["action"]=act;change["slot"]=slot;break;
   }
   case "graph" when kind is "actor" or "enemy" or "weapon" or "set" or "modifier" or "skill" or "formula":{
    WorkCheck(parameters,slotField,WorkString("entryId","来源"),WorkString("sourceSlot","来源挂载位"),WorkString("template","模板",16,false,["blank","skill","modifier"]),
     WorkString("draftId","蓝图副本"),WorkInt("draftRevision","副本修订",0,int.MaxValue),new WorkArg("commands","图命令","array",false,1,64),new WorkArg("definition","蓝图源图","object",false,1,128));
    if(slot=="$last"&&kind=="actor"&&changes.Count>=2&&changes[^2]["op"].Str()=="trait"&&changes[^2]["action"].Str()=="add")slot=changes[^2]["slot"].Str();
    WorkRequire(kind=="actor"?ActorLibrary.MountSlots(data).Contains(slot):step["slot"]==null,"角色必须指定有效挂载位，其他图无需指定");
    WorkRequire(new[]{"entryId","template","draftId","definition"}.Count(k=>step[k]!=null)<=1&&
     (step["sourceSlot"]==null||step["entryId"]!=null)&&(step["draftRevision"]==null)==(step["draftId"]==null),"请选择唯一的图来源");
    var original=kind=="actor"?data["sources"][slot]:body;BlueprintDoc graph;
    if(step["definition"] is Obj definition){
     WorkRequire(definition["format"].Str()==Blueprint.Format&&definition["nodes"] is Arr&&definition["links"] is Arr,"请提供完整的蓝图源图，不接受已编译的执行计划");
     graph=Blueprint.Parse(definition.ToJsonString());
    }else if(step["entryId"]!=null){
     var src=Pick();WorkRequire(src.Kind=="actor"==(step["sourceSlot"]!=null),"来源是角色时请指定 sourceSlot");
     var raw=src.Kind=="actor"?src.Data["sources"][step["sourceSlot"].Str()]:src.Source;
     WorkRequire(raw?["format"].Str()==Blueprint.Format,"来源没有可挂载的蓝图");
     graph=Blueprint.Parse(raw.ToJsonString());
    }else if(step["draftId"]!=null){
     var draft=GrantedDraft;
     WorkRequire(draft!=null&&draft.DocumentId==step["draftId"].Str()&&draft.Session.Revision==step["draftRevision"].I()&&
      !draft.Pane.EditingChildOrDragging&&draft.Pending==null,"授权副本已变动或正在编辑","revision_conflict");
     graph=Blueprint.CopyGraph(draft.Session.Doc);
    }else if(step["template"]!=null){
     graph=step["template"].Str() switch{"skill"=>SkillTemplates.SandroneCharge(),"modifier"=>BuffMigration.Template(BlueprintTemplates.Modifier),
      _=>new BlueprintDoc{Kind=kind=="actor"?ActorLayout.IsTrait(data,slot)?"modifier":"skill":kind,Name="空白图",Id=Blueprint.NewObjectId()}};
    }else graph=Blueprint.Parse(original?.ToJsonString()??throw McpEditCommands.Bad("挂载位为空，请指定图来源"));
    if(kind!="actor"){
     WorkRequire(graph.Kind==kind||kind is "weapon" or "set" or "modifier"&&graph.Kind is "weapon" or "set" or "modifier","蓝图类型与目标不匹配");
     graph.Id=body["id"].Str();graph.Kind=kind;graph.Name=body["name"].Str();
     if(body["gear"]!=null)graph.Gear=body["gear"].Deserialize<GearDefinition>(GearDefinition.Options);
    }
    if(step["commands"] is Arr commands){
     var preview=EditMcpGraph(graph,commands,out var created);graph=preview.Doc;change["created"]=created;
    }
    if(kind=="actor"){ActorLibrary.Attach(data,slot,graph);change["slot"]=slot;}
    else if(kind is "weapon" or "set" or "modifier")data["graph"]=WorkModGraph(graph);
    else if(kind=="enemy")data["source"]=EnemyLibrary.CompileSource(graph);
    else{var raw=WorkModGraph(graph);data.AsObject().Clear();foreach(var (key,value) in raw.Pairs())data[key]=value.Copy();}
    break;
   }
   case "unmount" when kind=="actor":
    WorkCheck(parameters,slotField);WorkRequire(data["sources"][slot]!=null,"此处没有挂载源图");
    ActorLibrary.Bind(data,slot,null);change["slot"]=slot;break;
   case "mount":case "unmount":
    EditModMount(kind,data,body,parameters,op=="mount",Pick,change);break;
   case "rule.node" when kind=="rules":
    WorkCheck(parameters,WorkString("nodeId","节点",128,true),Bag());
    ModFields(RuleBook.Node(body,step["nodeId"].Str()),values,["name","value","args","muted","x","y"]);break;
   case "formula" when kind is "element" or "reaction":
    if(step["definition"]!=null){
     WorkCheck(parameters,new WorkArg("definition","公式图","object",true,1,128));
     body["formula"]=step["definition"].Copy();
    }else{
     WorkCheck(parameters,WorkString("formulaType","模板类型",64,true));var type=step["formulaType"].Str();
     if(kind=="reaction")ElementLibrary.SwitchFormula(body,type,tools);else WorkRequire(type=="element.apply","请选择元素附着公式");
     body["formula"]=ElementLibrary.Template(tools,type);
    }
    break;
   default:throw McpEditCommands.Bad("该对象不支持这条编辑命令");
  }
 }
}
