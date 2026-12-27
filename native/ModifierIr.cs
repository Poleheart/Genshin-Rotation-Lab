namespace Rotation;

static partial class SkillIr {
  internal static Obj ModifierAt(BlueprintNode owner,string port,Dictionary<string,BlueprintNode> nodes,
    Dictionary<string,BlueprintLink> links,IrResult r){
    Obj Invalid(string reason){
      r.Issues.Add(new("modifier.link",IssueLevel.Error,reason,owner.Id,port));
      return new Obj();
    }
    if(r.ResolvingSlots.Count>=64||!r.ResolvingSlots.Add((owner,port)))
      return Invalid("修正定义存在循环引用或经过了过多层节点组。");
    try{
      if(!links.TryGetValue(owner.Id+"\u0001"+port,out var wire)||!nodes.TryGetValue(wire.From.Node,out var n))
        return Invalid("请连接一份修正定义。");
      if(n.Type=="modIn")return r.Sockets?.Modifier(n.Id)??Invalid("组输入没有提供修正定义。");
      if(n.Type=="skillGroup"){
        var group=r.SkillDefinitions.FirstOrDefault(x=>x.Id==n.Key);
        var output=group?.Nodes.FirstOrDefault(x=>x.Type=="modOut"&&ClockNodes.Port(x)==wire.From.Port);
        if(output==null)return Invalid("节点组未声明该修正输出。");
        return InCall(n,group,nodes,links,r,null,()=>ModifierAt(output,"value",group.Nodes.ToDictionary(x=>x.Id),
          group.Links.GroupBy(l=>l.To.Node+"\u0001"+l.To.Port).ToDictionary(g=>g.Key,g=>g.First()),r));
      }
      if(n.Type=="fieldModifier"){
        if(!ObjectNodes.EnemyEffects.ContainsKey(n.Text??""))return Invalid("请选择敌方抗性、防御力或普通直伤易伤。");
        var sig=new Obj{["node"]=n.Id,["unit"]="percent"};
        if(r.Sockets!=null)sig["path"]=r.Sockets.Id;
        return r.Mark(new Obj{["kind"]="field",["field"]=n.Text,["signature"]=sig,["element"]=n.Element,["value"]=Expr(n,"value",0,nodes,links,r)},n.Id);
      }
      if(n.Type is not ("constructMod" or "buffEffect" or "ruleEffect"))return Invalid("该接口只接受修正定义。");
      bool Has(string input)=>links.ContainsKey(n.Id+"\u0001"+input);
      JsonNode Read(string input)=>Expr(n,input,0,nodes,links,r);
      var m=n.Type=="constructMod"?n.Modifier:null;
      string kind=m!=null?ModSignature.Kind(m.Step):n.BuffKind;
      var source=new Obj{["kind"]=kind,["stat"]=m?.Step==ModSignature.Given?"heal":n.Stat,["value"]=Read("value")};
      if(m!=null){
        var type=new Obj{["step"]=m.Step,["side"]=m.Side,["sample"]=m.Sample,["unit"]=ModSignature.Unit(n),["node"]=n.Id};
        if(m.Step==ModSignature.Cooldown&&source["value"]?["const"] is {} k&&k.D() is <-1 or >100)
          return Invalid("冷却修正需在 −100% 至 10000% 之间。");
        if(!string.IsNullOrEmpty(m.Alias))type["alias"]=m.Alias;
        if(!string.IsNullOrEmpty(m.CostGroup))type["costGroup"]=m.CostGroup;
        if(r.Sockets!=null)type["path"]=r.Sockets.Id;
        if(Has("gate")&&m.Step!=ModSignature.Direct)type["gate"]=Read("gate");
        if(Has("priority"))type["priority"]=Read("priority");
        source["signature"]=type;
      }
      if(n.Type=="ruleEffect"||m?.Step==ModSignature.Direct){
        var offer=n.Offer.Pack();source["kind"]="port";source["provide"]=offer;
        if(Has("free"))offer["free"]=Read("free");
        if(Has("gate"))offer["gate"]=Read("gate");
        if(SharedNodes.Set(n,"objects",nodes,links,r) is Obj set)offer["targets"]=set;
      }else if(kind is "react" or "attack" or "stamina" or "cooldown")
        source["tags"]=new Arr((n.Tags??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(t=>(JsonNode)JsonValue.Create(t)).ToArray());
      if(!string.IsNullOrWhiteSpace(n.Status))source["when"]=new Arr(new Obj{["gameStatusActive"]=n.Status.Trim()});
      return r.Mark(source,n.Id);
    }finally{r.ResolvingSlots.Remove((owner,port));}
  }
}

static partial class BlueprintIr {
  static string BindingKey(BlueprintNode n,IrResult r)=>r.Sockets==null?n.Id:r.Sockets.Id+"/"+n.Id;
  internal static Obj ModReference(BlueprintNode node,string field,Dictionary<string,BlueprintNode> nodes,
      Dictionary<string,BlueprintLink> incoming,IrResult r,int depth=0){
    var target=nodes[incoming[node.Id+"\u0001target"].From.Node];
    var result=new Obj{["slot"]=node.Key};
    if(field!=null)result["field"]=field;
    if(target.Type=="bindMod"){
      result["key"]=BindingKey(target,r);
      result["index"]=Expr(node,"index",Math.Max(1,node.Num),nodes,incoming,r,depth+1);
    }else result["state"]=Selector(node,nodes,incoming,r);
    return result;
  }
  static Obj BindingAction(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r){
    if(n.Type!="bindMod"){
      var change=ModReference(n,null,nodes,links,r);
      change["op"]=n.Type=="revokeMod"?"revoke":"write";
      if(n.Type=="writeMod")change["value"]=Expr(n,"value",0,nodes,links,r);
      return new Obj{["type"]="alterMod",["alter"]=r.Mark(change,n.Id)};
    }
    void Fail(string text,string socket="in")=>r.Issues.Add(new("modifier.context",IssueLevel.Error,text,n.Id,socket,
      links.GetValueOrDefault(n.Id+"\u0001"+socket)?.Id));
    if(n.Text=="cast"&&r.GearParameters)Fail("本次施放需从角色动作触发。装备可选择本次挂载或本次攻击。");
    string stage=r.StrikeScopes.TryPeek(out var scope)?scope.Stage:null;
    if(n.Text=="attack"&&stage is not ("prepare" or "ready"))Fail("请选择「发射前」或「快照时」执行线。本次攻击绑定不能在命中后回写。");
    if(n.Text=="hit"&&stage!="before")Fail("本次命中需要「逐目标结算前」执行线。「命中时」已经完成结算。");
    var slots=new Arr();
    var plan=new Obj{["key"]=BindingKey(n,r),["owner"]=n.Text,["slots"]=slots,["who"]=n.Who};
    if(n.Text=="timer"){
      plan["frames"]=Expr(n,"duration",n.Duration,nodes,links,r);
      if(n.Hitlag)plan["hitlag"]=true;
    }
    if(n.Text=="buff")plan["state"]=Selector(n,nodes,links,r);
    if(n.Shared)plan["extra"]=true;
    if(n.ProviderScope){
      plan["provider"]=true;plan["label"]=n.Key;
      SkillIr.Wired(plan,n,nodes,links,r,"who","hitlag","extra","tag");
    }
    foreach(string id in BuffClosure.Slots(n)){
      var source=SkillIr.ModifierAt(n,id,nodes,links,r);
      if(links.ContainsKey(n.Id+"\u0001"+ParameterFields.Input(n,"tag"))&&(source["kind"].Str() is not ("attack" or "react")||n.Allowed.Count!=1))
        Fail("伤害筛选接线仅适用于单条命中属性或反应修正。","tag");
      if(source["kind"].Str()=="field")Fail("敌方修正需要连接「绑定领域修正」。",id);
      if(source["signature"]==null)Fail("独立绑定需要「构造修正」定义。",id);
      if(n.Text is "attack" or "hit" or "cast"&&source["kind"].Str() is not ("attack" or "port"))Fail("请选择命中属性或直接伤害。面板与治疗应使用其他来源。",id);
      if((n.Text=="hit"||n.Text=="attack"&&stage=="ready")&&source["signature"]?["sample"].Str()=="launch")Fail("此处已错过发射时点，请使用发射前或改为实时读取。",id);
      slots.Add(r.Mark(new Obj{["id"]=id,["source"]=source},n.Id,id));
    }
    RuleOffer.CheckSlots(plan,slots.ToDictionary(x=>x["id"].Str()),r);
    return new Obj{["type"]="bindMod",["bind"]=r.Mark(plan,n.Id)};
  }
}
