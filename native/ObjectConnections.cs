namespace Rotation;

// ObjectSlot is a storage address. Its contents are constrained by the
// producer and by operations such as "stop cycle". A dependency (host) only
// borrows the address, and must never be treated as another writer.
sealed class ObjectConnections {
  readonly record struct Need(string Kind,bool Creates=false);
  readonly record struct Source(string Kind,string Via=null);
  sealed class Contract {
    public Dictionary<string,Need> Inputs=new();
    public Dictionary<string,Source> Outputs=new();
  }
  readonly Dictionary<string,BlueprintGroup> groups;
  readonly Dictionary<string,Contract> contracts;
  readonly Dictionary<string,BlueprintNode> nodes;
  readonly Dictionary<(string node,string port),BlueprintLink> incoming;
  readonly List<BlueprintLink> links;
  readonly int depth;

  internal ObjectConnections(BlueprintDoc doc,List<BlueprintGroup> definitions=null):
    this(doc.Nodes,doc.Links,(definitions??doc.Groups??[]).Where(g=>g?.Id!=null).DistinctBy(g=>g.Id).ToDictionary(g=>g.Id),new(),0){}
  ObjectConnections(List<BlueprintNode> list,List<BlueprintLink> edges,Dictionary<string,BlueprintGroup> groups,
    Dictionary<string,Contract> contracts,int depth){
    this.groups=groups;this.contracts=contracts;this.depth=depth;
    nodes=list.Where(n=>n?.Id!=null).DistinctBy(n=>n.Id).ToDictionary(n=>n.Id);
    links=edges.Where(l=>l?.From?.Port!=null&&l.To?.Port!=null&&l.From.Node!=null&&l.To.Node!=null).ToList();
    incoming=new();
    foreach(var l in links)incoming.TryAdd((l.To.Node,l.To.Port),l);
  }

  // Read the actual definition, never the template name, port label or
  // display order. A pass-through keeps the ID of the input it aliases.
  Contract Group(BlueprintNode call){
    if(call.Key==null||depth>=12)return null;
    if(contracts.TryGetValue(call.Key,out var ready))return ready;
    var g=call.PendingGroup??groups.GetValueOrDefault(call.Key);
    if(g==null)return null;
    var sig=contracts[call.Key]=new();
    var inner=new ObjectConnections(g.Nodes,g.Links,groups,contracts,depth+1);
    foreach(var l in inner.links){
      if(!inner.nodes.TryGetValue(l.From.Node,out var start)||!inner.nodes.TryGetValue(l.To.Node,out var end))continue;
      if(start.Type=="skillSlotIn"&&l.From.Port=="slot"){
        var need=inner.Input(end,l.To.Port);
        if(need.Kind!=null){
          string key=ClockNodes.Port(start);
          if(need.Creates||!sig.Inputs.ContainsKey(key))sig.Inputs[key]=need;
        }
      }
      if(end.Type=="skillSlotOut"&&l.To.Port=="slot")
        sig.Outputs[ClockNodes.Port(end)]=inner.Trace(start,l.From.Port,null,null,out _);
    }
    return sig;
  }
  static string Created(string type)=>type switch{
    "skillHost" or "skillSpawn"=>"summon","skillZone" or "skillField"=>"field",
    "skillCycle"=>"cycle","skillGate"=>"gate","skillRealm"=>"realm",_=>null
  };
  Need Input(BlueprintNode n,string port){
    if(n.Type=="skillGroup")return Group(n)?.Inputs.GetValueOrDefault(port)??default;
    if(n.Type=="skillSurvive"&&port=="payer")return new("summon");
    if(port!="slot")return default;
    if(Created(n.Type) is {} kind)return new(kind,true);
    return new(n.Type switch{
      "skillMembers" or "skillPurge" or "skillEachMember"=>"field",
      "skillOrder" or "skillVitality" or "skillBodyAura"=>"summon","skillOpenGate"=>"gate","skillStopCycle"=>"cycle",
      _=>ClockNodes.ReadKinds.GetValueOrDefault(n.Type) is {Length:>0} k?k:null
    });
  }
  Source Output(BlueprintNode n,string port){
    if(n.Type=="skillGroup")return Group(n)?.Outputs.GetValueOrDefault(port)??default;
    if(port=="ref"&&ClockNodes.Host(n.Type))return new(Created(n.Type),"slot");
    if(n.Type=="skillObjects"&&port=="slot"&&n.Text is not (null or "all")&&ObjectNodes.Kinds.ContainsKey(n.Text)&&
       !incoming.ContainsKey((n.Id,"kind")))return new(n.Text);
    return default;
  }
  Source Trace(BlueprintNode node,string port,string toNode,string toPort,out bool loop){
    string kind=null;
    loop=false;
    var seen=new HashSet<(string,string)>();
    while(node!=null&&seen.Add((node.Id,port))){
      if(node.Type=="skillSlotIn")return new(kind,ClockNodes.Port(node));
      var src=Output(node,port);
      kind??=src.Kind;
      if(src.Via==null)break;
      if(node.Id==toNode&&src.Via==toPort){loop=true;break;}
      if(!incoming.TryGetValue((node.Id,src.Via),out var wire))break;
      node=nodes.GetValueOrDefault(wire.From.Node);port=wire.From.Port;
    }
    return new(kind);
  }
  static string Label(string kind)=>kind=="gate"?"上场限制":ObjectNodes.Kinds.GetValueOrDefault(kind,kind);
  internal string Problem(BlueprintNode from,string output,BlueprintNode to,string input){
    var need=Input(to,input);
    var src=Trace(from,output,to.Id,input,out bool loop);
    if(need.Kind!=null&&src.Kind!=null&&src.Kind!=need.Kind){
      string advice=need.Creates?need.Kind=="cycle"?"周期槽可留空。依附已有对象时，请接「依附对象」。":
        "请使用独立的"+Label(need.Kind)+"槽。":"请接入"+Label(need.Kind)+"引用。";
      return Label(src.Kind)+"引用不能接入"+Label(need.Kind)+"槽。"+advice;
    }
    if(loop)return "对象槽引用形成闭环。请断开回接，或使用独立的对象槽。";
    if(need.Creates&&from.Type=="skillObjects")return "创建对象需要固定的槽，不能使用遍历中的临时引用。";
    return null;
  }

  ILookup<string,string> flow;
  bool CreatedAfter(string cycle,string source){
    flow??=links.Where(l=>l.To.Port=="in").ToLookup(l=>l.From.Node,l=>l.To.Node);
    var seen=new HashSet<string>{cycle};
    var pending=new Queue<string>();
    pending.Enqueue(cycle);
    while(pending.TryDequeue(out string id)){
      foreach(string child in flow[id]){
        if(child==source)return true;
        if(seen.Add(child))pending.Enqueue(child);
      }
    }
    return false;
  }

  internal static void Check(BlueprintDoc doc,List<Issue> issues,List<BlueprintGroup> definitions=null){
    if(!doc.Nodes.Any(n=>n?.Type is "skillGroup" or "skillProbe" or "skillSelfAura" or "skillTouch" or "skillSlot" or "skillSlotIn" or "skillObjects"||
       n!=null&&Created(n.Type)!=null))return;
    var view=new ObjectConnections(doc,definitions);
    var writers=new Dictionary<(string type,string key),string>();
    foreach(var l in view.links){
      if(!view.nodes.TryGetValue(l.From.Node,out var from)||!view.nodes.TryGetValue(l.To.Node,out var to)||from==to)continue;
      string input=l.To.Port,output=l.From.Port;
      void Add(string code,string message,IssueLevel level=IssueLevel.Error)=>
        issues.Add(new(code,level,message,to.Id,input,l.Id));
      if(from.Type=="objects"&&output=="objects"){
        if(to.Type=="skillProbe"&&input=="objects"&&from.Text is "team" or "others" or "self" or "active" or "member" or "next" or "previous")
          Add("launch.party","「判定命中」只结算敌人。当前只有队员。请改选敌人或使用「施加角色附着」。",IssueLevel.Warning);
        if(to.Type=="skillTouch"&&input=="objects"&&from.Text=="enemies")
          Add("touch.party","零伤害受击只作用于队员。当前集合只有敌人。",IssueLevel.Warning);
        if(to.Type=="skillSelfAura"&&input=="objects"&&from.Text=="enemies")
          Add("aura.party","角色附着只作用于队员。当前集合只有敌人。",IssueLevel.Warning);
        if(to.Type=="skillCycle"&&input=="clock"){
          // The clock can be bound to a living enemy as well as a party member.
          if(from.Text=="publisher"&&view.links.Any(x=>x.To.Node==to.Id&&x.To.Port=="in"&&
            view.nodes.GetValueOrDefault(x.From.Node)?.Type=="event"))
            Add("clock.publisher","旧「事件」没有发布者，周期会跳过。计时对象可留空，或改用「当事件发生」。",IssueLevel.Warning);
        }
      }
      if(output is not ("ref" or "slot")&&!output.StartsWith("socket.",StringComparison.Ordinal))continue;
      if(view.Problem(from,output,to,input) is {} message){
        Add("object.connection",message);continue;
      }
      if(to.Type=="skillCycle"&&input=="host"&&view.Output(from,output).Kind!=null&&view.CreatedAfter(to.Id,from.Id))
        Add("clock.dependency","该对象在周期启动后才创建。若首次启动时它还不存在，周期就无法启动。请留空「依附对象」或先创建对象。",IssueLevel.Warning);
      // Separate declarations may name a shared slot. Warn rather than
      // reject: disjoint lifetimes can deliberately reuse the same key.
      if(from.Type is "skillSlot" or "skillSlotIn"&&view.Input(to,input) is {Creates:true} need){
        string key=from.Type=="skillSlot"?ObjectNodes.SlotKey(from):from.Id;
        if(string.IsNullOrEmpty(key))continue;
        if(!writers.TryAdd((from.Type,key),need.Kind)&&writers[(from.Type,key)] is {} prior&&prior!=need.Kind)
          Add("object.shared",Label(prior)+"和"+Label(need.Kind)+"共用同一对象槽，存续重叠时可能冲突。请分槽。",IssueLevel.Warning);
      }
    }
  }
}
