namespace Rotation;

// Input node IDs are a group's stable interface. Parameter labels can change
// without invalidating wires, per-call values or timeline event overrides.
static class GroupInterface {
  internal static IEnumerable<BlueprintNode> Exposed(IEnumerable<BlueprintNode> nodes)=>
    nodes.Where(n=>n?.Type=="input"&&n.Exposed&&n.Unit!="text"&&!string.IsNullOrWhiteSpace(n.Id)).DistinctBy(n=>n.Id);
  internal static IEnumerable<BlueprintNode> Returns(IEnumerable<BlueprintNode> nodes)=>
    nodes.Where(n=>n?.Type=="output"&&n.Unit!="text"&&!string.IsNullOrWhiteSpace(n.Id)).DistinctBy(n=>n.Id);
  internal static void Sync(BlueprintDoc d){
    var groups=d.Groups.ToLookup(g=>g.Id);
    foreach(var n in d.Nodes.Concat(d.Groups.SelectMany(g=>g.Nodes)).Where(n=>n?.Type=="skillGroup")){
      var def=groups[n.Key].FirstOrDefault();
      n.Channels=def?.Nodes.Where(p=>ClockNodes.Boundary(p.Type)).ToList()??[];
      n.Arguments=def==null?[]:Exposed(def.Nodes).ToList();
      n.Returns=def==null?[]:Returns(def.Nodes).ToList();
    }
  }
  internal static void Reachable(BlueprintDoc d,HashSet<string> live,List<Issue> issues){
    var all=d.Groups.ToLookup(g=>g.Id);
    var visiting=new HashSet<string>();
    // A shared descendant may be visited first from a shallower root.
    // Recheck it if the new caller consumes more of the nesting budget.
    var deepest=new Dictionary<string,int>();
    var path=new List<string>();
    void Visit(string key,string caller,int depth){
      var g=all[key].FirstOrDefault();
      if(g==null)return;
      if(depth>12||!visiting.Add(key)){
        if(!issues.Any(i=>i.Code=="group.recursion"&&i.NodeId==caller)){
          var message=depth>12?"执行组嵌套不能超过 12 层。":"执行组存在递归调用。";
          issues.Add(new("group.recursion",IssueLevel.Error,message+string.Join(" → ",path.Append(key)),caller));
        }
        return;
      }
      if(deepest.GetValueOrDefault(key)<depth){
        deepest[key]=depth;path.Add(key);
        live.Add(key);
        foreach(var n in g.Nodes.Where(n=>n.Type=="skillGroup"))Visit(n.Key,n.Id,depth+1);
        path.RemoveAt(path.Count-1);
      }
      visiting.Remove(key);
    }
    foreach(var key in live.ToArray())Visit(key,null,1);
  }

  internal static void Overrides(IEnumerable<BlueprintNode> args,Dictionary<string,double> values,string id,List<Issue> issues){
    var ports=args.ToDictionary(p=>p.Id);
    if(values==null){issues.Add(new("group.values",IssueLevel.Error,"节点组参数列表缺失。",id));return;}
    foreach(var (key,v) in values){
      if(!ports.TryGetValue(key,out var p))
        issues.Add(new("group.removed",IssueLevel.Warning,"组输入已移除，保留原覆盖值。",id,"arg."+key));
      else if(!FormulaOps.Valid(p.Unit,v)||!MenuCatalog.Valid(p.MenuId,v))
        issues.Add(new("group.unit",IssueLevel.Error,"组参数「"+p.Name+"」的值与类型不符。",id,"arg."+key));
    }
  }
}
