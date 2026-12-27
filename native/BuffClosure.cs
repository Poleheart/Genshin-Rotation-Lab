namespace Rotation;

// Formula is a nested graph, so an outer wire cannot bypass a capture port.
// Interface slots have stable identifiers independent of their display order.
static class BuffClosure {
  public static readonly Dictionary<string,string> Titles=new(){
    ["bindMod"]="绑定修正",["readMod"]="读取修正",["writeMod"]="写入修正存储值",["revokeMod"]="撤销修正",["constructMod"]="构造修正",["capture"]="捕获参数",["curve"]="折线曲线",["createBuff"]="创建 Buff",["buffEffect"]="构造效果",["ruleEffect"]="提供修正",["buffContext"]="创建入口",["buffEnd"]="效果输出",
    ["buffQuery"]="查询 Buff",["readBuff"]="读取 Buff",["writeBuff"]="写入 Buff",
    ["refreshBuff"]="刷新期限",["extendBuff"]="延长时间",["removeBuff"]="移除 Buff"
  };
  public static readonly string[] Picks=["latest","oldest","soonest","index"];
  public static readonly string[] Policies=["replace","ignore","refresh"];
  internal static bool Boundary(string type)=>type is "buffContext" or "buffEnd";
  internal static bool Pure(string type)=>Boundary(type)||MenuCatalog.IsNode(type)||type is "capture" or "curve" or "frame" or "constant" or "formulaGroup" or "add" or "multiply"||FormulaOps.All.ContainsKey(type);
  internal static IEnumerable<string> Slots(BlueprintNode n)=>
    (n.Type=="createBuff"?n.Formula?.Nodes?.FirstOrDefault(x=>x?.Type=="buffContext")?.Allowed:n.Allowed)
    ?.Where(x=>!string.IsNullOrEmpty(x)).Distinct()??[];
  internal static string SlotName(BlueprintNode n,string id,int index){
    var boundary=n.Type=="createBuff"?n.Formula?.Nodes?.FirstOrDefault(x=>x?.Type=="buffContext"):n;
    return boundary?.SlotLabels?.GetValueOrDefault(id) is {Length:>0} name?name:(n.Type=="bindMod"?"修正 ":"效果 ")+(index+1);
  }
  internal static void NameSlot(BlueprintDoc d,string id,string label){
    foreach(var n in d.Nodes.Where(x=>Boundary(x.Type))){
      if(string.IsNullOrWhiteSpace(label))n.SlotLabels?.Remove(id);
      else (n.SlotLabels??=new())[id]=label.Trim();
    }
  }
  public static void Link(BlueprintDoc d,string source,string port,string dest,string input)=>
    d.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(source,port),To=new(dest,input)});

  internal static BlueprintDoc New(bool empty=false){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="closure",Name="Buff 数值变化",
      Nodes={
        new(){Id="context",Type="buffContext",Name="捕获与时间",X=55,Y=70},
        new(){Id="result",Type="buffEnd",Name="最终数值",X=945,Y=70}
      }};
    if(!empty)Append(d,"first");
    return d;
  }
  internal static string NextSlot(BlueprintDoc body){
    var start=body.Nodes.First(n=>n.Type=="buffContext");
    var existing=Slots(start).ToHashSet();
    if(existing.Count==0&&!start.FirstSlotRetired)return "first";
    // Slot IDs are part of public bindings, so never recycle a removed
    // initial slot or use the current index as a replacement identifier.
    string next;
    do next="n_"+Guid.NewGuid().ToString("N")[..12];while(existing.Contains(next));
    return next;
  }
  internal static void Append(BlueprintDoc d,string id){
    foreach(var n in d.Nodes.Where(x=>Boundary(x.Type)))n.Allowed.Add(id);
    Link(d,"context","stored."+id,"result",id);
  }
  internal static void Remove(BlueprintDoc d,string id){
    foreach(var n in d.Nodes.Where(x=>Boundary(x.Type))){
      if(n.Allowed.Remove(id)&&id=="first"&&n.Type=="buffContext")n.FirstSlotRetired=true;
      n.SlotLabels?.Remove(id);
    }
    d.Links.RemoveAll(l=>l.From.Node=="context"&&l.From.Port.EndsWith("."+id,StringComparison.Ordinal)||l.To.Node=="result"&&l.To.Port==id);
  }
  const PortType N=PortType.Number,B=PortType.Boolean,E=PortType.Exec;
  internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n){
    if(ModifierNodes.Handles(n.Type))return ModifierNodes.Ports(n);
    PortDef exec=new("in","执行",E),ok=new("then","成功",E),fail=new("fail","失败",E),
      target=new("target","实例",PortType.BuffRef,true);
    var clocks=new PortDef[]{new("born","创建帧",N),new("age","已持续帧",N),new("duration","设定持续帧",N),
      new("left","剩余帧",N),new("progress","变化进度",N)};
    var slots=Slots(n).ToArray();
    string Suffix(string id,int i)=>n.SlotLabels?.GetValueOrDefault(id)??(i+1).ToString();
    PortDef recipients=new("objects","接收集合",PortType.ObjectSet);
    return n.Type switch{
      "capture"=>([],[new("value","创建时取值",FormulaOps.Unit(n.Unit))]),
      "curve"=>([new("value","进度",N,true)],[new("valueOut","结果",N)]),
      "constructMod"=>ModSignature.Ports(n),
      "ruleEffect"=>([new("value",FormulaNames.Unit(n.Offer?.Unit??"percent"),(n.Offer?.Unit??"percent") switch{"percent"=>PortType.Percent,"boolean"=>B,_=>N},true),
         new("gate","适用条件",B),new("objects","目标集合",PortType.ObjectSet),..(n.Offer?.Limit>0?new PortDef[]{new("free","免扣条件",B)}:[])],[new("effect","效果",PortType.BuffEffect)]),
      "buffEffect"=>([new("value","数值",N,true)],[new("effect","效果",PortType.BuffEffect)]),
      "createBuff"=>([exec,recipients,..slots.Select((id,i)=>new PortDef(id,SlotName(n,id,i),PortType.ModDefinition,true)),
        ..(n.Formula?.Nodes??[]).Where(p=>p?.Type=="capture").Select(p=>new PortDef("arg."+p.Id,p.Name,FormulaOps.Unit(p.Unit),true))],
        [ok,fail,new("key","Key",PortType.BuffKey),new("created","本次实例",PortType.BuffRef),new("bindings","绑定集合",PortType.ModBinding)]),
      "buffContext"=>([],[..slots.SelectMany((id,i)=>new PortDef[]{
        new("stored."+id,"存储值 "+Suffix(id,i),N),new("initial."+id,"初始值 "+Suffix(id,i),N),
        new("live."+id,"实时输入 "+Suffix(id,i),N)}),..clocks,new("frame","当前帧",N)]),
      "buffEnd"=>(slots.Select((id,i)=>new PortDef(id,SlotName(n,id,i)+" · 数值",N,true)).ToArray(),[]),
      "buffQuery"=>([new("target","Key",PortType.BuffKey,true)],[new("ref","选中实例",PortType.BuffRef),new("count","存活数",N),new("exists","找到",B),new("bindings","绑定集合",PortType.ModBinding)]),
      "readBuff"=>([target],[new("exists","有效",B),new("initial","初始值",N),new("stored","存储值",N),new("final","最终值",N),..clocks,
        new("remaining","剩余次数",N),new("available","可用次数",N),new("spent","已扣次数",N),
        new("lastHit","上次扣次命中",N),new("lastFrame","上次扣次帧",N),new("lastTarget","上次扣次目标",N)]),
      "writeBuff"=>([exec,target,recipients,new("value","数值",N,true)],[ok,fail]),
      _=>([exec,target,recipients],[ok,fail])
    };
  }
  internal static BlueprintNode Declaration(BlueprintDoc d,BlueprintNode user){
    for(int i=0;i<2&&user!=null;i++){
      var from=d.Links.FirstOrDefault(l=>l?.To?.Node==user.Id&&l.To.Port=="target")?.From?.Node;
      user=d.Nodes.FirstOrDefault(n=>n?.Id==from);
      if(user?.Type=="createBuff")return user;
    }
    return null;
  }
  internal static List<Issue> CheckBody(BlueprintDoc d,BlueprintNode owner=null,BlueprintDoc parent=null){
    var errors=new List<Issue>();
    if(d?.Kind!="closure"||d.Nodes==null||d.Links==null||d.Nodes.Any(n=>n==null||!Pure(n.Type))
      ||d.Nodes.Count(n=>n.Type=="buffContext"&&n.Id=="context")!=1||d.Nodes.Count(n=>n.Type=="buffEnd"&&n.Id=="result")!=1
      ||d.Nodes.Count(n=>Boundary(n.Type))!=2||d.Tracks?.Count>0||d.Groups?.Count>0){
      errors.Add(new("closure.scope",IssueLevel.Error,"闭包需要配对的创建入口和效果输出，仅允许只读计算节点。"));return errors;
    }
    d=NodeMute.Effective(d);
    var slots=d.Nodes.Single(n=>n.Id=="context").Allowed;
    if(slots==null||slots.Count>16||slots.Any(id=>string.IsNullOrWhiteSpace(id)||id.Contains('.')||id=="in")
      ||slots.Distinct().Count()!=slots.Count||d.Nodes.Single(n=>n.Id=="result").Allowed?.SequenceEqual(slots)!=true){
      errors.Add(new("closure.interface",IssueLevel.Error,"效果接口缺失、重复或顺序不一致。"));return errors;
    }
    errors.AddRange(Blueprint.CheckRaw(d));
    if(owner?.Duration==0&&parent?.Links.Any(l=>l.To.Node==owner.Id&&l.To.Port==ParameterFields.Input(owner,"duration"))!=true)foreach(var l in d.Links.Where(l=>l?.From?.Node=="context")){
      if(l.From.Port=="left"||l.From.Port=="progress"&&owner.Delay==0&&parent?.Links.Any(x=>x.To.Node==owner.Id&&x.To.Port=="span")!=true)
        errors.Add(new("closure.clock",IssueLevel.Error,"永久效果没有有限期限。使用已持续帧，或设置变化时长后读取进度。","context",l.From.Port));
    }
    return errors;
  }
  internal static void Validate(BlueprintDoc d,BlueprintNode n,List<Issue> issues){
    void Fail(string message)=>issues.Add(new("closure.config",IssueLevel.Error,message,n.Id));
    if(ModifierNodes.Handles(n.Type))ModifierNodes.Validate(d,n,issues);
    if(n.Type=="constructMod")ModSignature.Validate(d,n,issues);
    if(n.Type=="ruleEffect")RuleOffer.Validate(n,Fail);
    if(n.Type=="curve"&&(n.Table==null||n.Table.Count is <2 or >64||n.Table.Any(x=>!double.IsFinite(x))))
      Fail("曲线需要 2 到 64 个等间距采样值。");
    if((Boundary(n.Type)||n.Type=="capture")&&d.Kind!="closure")Fail("创建入口与效果输出只能在创建 Buff 内部使用。");
    if(n.Type=="createBuff"){
      if(string.IsNullOrWhiteSpace(n.Key)||n.Max is <1 or >64||n.SetCount is <0 or >5||n.Duration is <0 or >36000||n.Delay is <0 or >36000||n.Num is <0 or >2)
        Fail("请检查 Key、持续帧、变化时长、实例上限和满额策略。");
      foreach(var issue in CheckBody(n.Formula,n,d))issues.Add(new("closure."+issue.Code,issue.Level,
        $"数值闭包 · {issue.NodeId} {issue.PortId}  {issue.Message}",n.Id));
    }
    if(n.Type=="buffQuery"&&(n.Num is <0 or >3||n.Delay is <0 or >63))Fail("查询方式或实例序号无效。");
    if(n.Type is "refreshBuff" or "extendBuff"&&n.Duration is <1 or >36000)Fail("请输入 1 到 36000 帧。");
    if(n.Type is "writeBuff" or "readBuff" && Declaration(d,n) is {} decl){
      if(!Slots(decl).Contains(n.Key)&&(n.Type=="writeBuff"||d.Links.Any(l=>l?.From?.Node==n.Id&&l.From.Port is not ("exists" or "age" or "left" or "born" or "duration" or "progress"))))Fail("效果引用已失效，请重新选择效果。");
      if(n.Type=="readBuff"&&d.Links.Any(l=>l?.From?.Node==n.Id&&(l.From.Port is "remaining" or "available" or "spent" or "lastHit" or "lastTarget" or "lastFrame"))){
        var effect=d.Links.FirstOrDefault(l=>l?.To?.Node==decl.Id&&l.To.Port==n.Key)?.From?.Node;
        if(d.Nodes.FirstOrDefault(x=>x?.Id==effect) is {Type:"ruleEffect",Offer.Limit:<=0} or {Type:"buffEffect"})
          Fail("当前效果没有设置触发上限，无法读取扣次数据。请选择按次效果。");
      }
      if(decl.Duration==0&&!d.Links.Any(x=>x.To.Node==decl.Id&&x.To.Port=="duration")&&d.Links.Any(l=>l?.From?.Node==n.Id&&(l.From.Port=="left"||l.From.Port=="progress"&&decl.Delay==0&&!d.Links.Any(x=>x.To.Node==decl.Id&&x.To.Port=="span"))))
        Fail("永久效果需要指定变化时长才能读取进度，不能读取有限期限。");
    }
  }
}
