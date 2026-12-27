namespace Rotation;

static partial class BlueprintIr {
  internal static Obj Selector(BlueprintNode node,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> incoming,IrResult result){
    BlueprintNode Source(BlueprintNode n)=>nodes[incoming[n.Id+"\u0001target"].From.Node];
    var q=node.Type=="buffQuery"?node:Source(node);
    if(q.Type=="createBuff")return new Obj{["key"]=q.Id,["pick"]="created"};
    var lookup=new Obj{["key"]=Source(q).Id,["pick"]=BuffClosure.Picks[q.Num],["index"]=q.Delay};
    var query=new Obj();
    SkillIr.Wired(query,q,nodes,incoming,result,"pick","index");
    if(query["inputs"] is {} args){
      query.Remove("inputs");lookup["queryInputs"]=args;lookup["queryNode"]=q.Id;
    }
    return lookup;
  }

  internal static Obj ClosureAction(BlueprintNode node,Dictionary<string,BlueprintNode> nodes,
    Dictionary<string,BlueprintLink> incoming,IrResult result){
    if(ModifierNodes.Handles(node.Type))return BindingAction(node,nodes,incoming,result);
    if(node.Type!="createBuff"){
      var change=Selector(node,nodes,incoming,result);
      change["op"]=node.Type[..^4];
      if(node.Type=="writeBuff"){
        change["slot"]=node.Key;
        change["value"]=Expr(node,"value",0,nodes,incoming,result);
      }else if(node.Type!="removeBuff"){
        change["frames"]=node.Duration;
        change["restart"]=node.RefreshAll;
        SkillIr.WiredNode(change,node,nodes,incoming,result,"frames","restart");
      }
      return new Obj{["type"]="changeBuff",["change"]=change};
    }
    var body=node.Formula;
    var inner=body.Nodes.ToDictionary(n=>n.Id);
    var wires=body.Links.GroupBy(l=>l.To.Node+"\u0001"+l.To.Port).ToDictionary(g=>g.Key,g=>g.First());
    var effects=new Arr();
    foreach(string slot in BuffClosure.Slots(node)){
      var source=SkillIr.ModifierAt(node,slot,nodes,incoming,result);
      if(source["kind"].Str()=="field")result.Issues.Add(new("field.owner",IssueLevel.Error,"敌方修正需要连接「绑定领域修正」。",node.Id,slot));
      var oldCall=result.Call;
      result.Call=node.Id;
      var formula=Expr(inner["result"],slot,0,inner,wires,result);
      if(source["signature"]?["sample"].Str() is "live" or "launch"&&formula is Obj direct&&direct["local"].Str()=="stored."+slot)
        direct["local"]="live."+slot;
      result.Call=oldCall;
      var caption=node.Name?.Trim()??"";
      var label=body.Nodes.FirstOrDefault(x=>x.Type=="buffContext")?.SlotLabels?.GetValueOrDefault(slot);
      if(!string.IsNullOrWhiteSpace(label)&&label!=caption)caption=caption.Length>0?caption+" · "+label:label;
      var row=new Obj{["id"]=slot,["source"]=source,["formula"]=formula};
      if(caption.Length>0&&source["signature"]!=null)row["caption"]=caption;
      effects.Add(result.Mark(row,node.Id,slot));
    }
    var args=new Obj();
    foreach(var arg in body.Nodes.Where(n=>n.Type=="capture"))args[arg.Id]=Expr(node,"arg."+arg.Id,0,nodes,incoming,result);
    var spawn=new Obj{
      ["key"]=node.Id,["duration"]=node.Duration,["span"]=node.Delay,["limit"]=node.Max,
      ["policy"]=BuffClosure.Policies[node.Num],["effects"]=effects
    };
    bool HasInput(string id)=>incoming.ContainsKey(node.Id+"\u0001"+ParameterFields.Input(node,id));
    if(!string.IsNullOrWhiteSpace(node.Exclusive))spawn["exclusive"]=node.Exclusive;
    if(!string.IsNullOrWhiteSpace(node.UniqueStatus)){
      var key=node.UniqueStatus.Trim();
      if(key.EnumerateRunes().Count()>128||key.Any(char.IsControl))result.Issues.Add(new("buff.uniqueStatus",IssueLevel.Error,"同名占用标识最长 128 字符，不能含控制字符。",node.Id));
      spawn["uniqueStatus"]=key;
      if(node.ReplaceClaim)spawn["replaceClaim"]=true;
      if(node.RefreshClaim){
        spawn["refreshClaim"]=true;
        if(node.ReplaceClaim&&!HasInput("replaceClaim")&&!HasInput("refreshClaim"))
          result.Issues.Add(new("buff.claimConflict",IssueLevel.Error,"同名替换与同名仅续时只能选择一种。",node.Id,"refreshClaim"));
        if(node.Duration<=0&&!HasInput("duration"))
          result.Issues.Add(new("buff.refreshClaim",IssueLevel.Error,"同名仅续时需要大于零的持续帧。",node.Id,"duration"));
      }
    }else if(node.ReplaceClaim||node.RefreshClaim||HasInput("replaceClaim")||HasInput("refreshClaim"))result.Issues.Add(new("buff.replaceClaim",IssueLevel.Error,"同名替换或仅续时需要填写「同名占用」标识。",node.Id));
    if(node.Shared)spawn["extra"]=true;
    if(node.BindLayer)spawn["bindLayer"]=true;
    if(node.SetCount>0)spawn["minPieces"]=node.SetCount;
    if(node.IncludeEnd)spawn["includeEnd"]=true;
    if(node.FrameAligned)spawn["frameAligned"]=true;
    if(node.RefreshOnAdd)spawn["refreshOnAdd"]=true;
    if(node.Hitlag)spawn["hitlag"]=true;
    if(args.Count>0)spawn["params"]=args;
    SkillIr.WiredNode(spawn,node,nodes,incoming,result);
    return new Obj{["type"]="createBuff",["spawn"]=spawn};
  }

  // A reference to a stored or initial value does not require calculating
  // that effect. Only live inputs that read final values create dependencies.
  internal static void CheckLiveCycles(Obj spec,IrResult result){
    static IEnumerable<Obj> Objects(JsonNode value){
      if(value is Obj o){
        yield return o;
        foreach(var p in o)foreach(var child in Objects(p.Value))yield return child;
      }else if(value is Arr a)foreach(var item in a)foreach(var child in Objects(item))yield return child;
    }
    var edges=new Dictionary<(string,string),List<(string,string)>>();
    var processed=new HashSet<string>();
    foreach(var spawn in Objects(spec).Where(o=>o["spawn"]?["effects"] is Arr).Select(o=>o["spawn"])){
      var sources=spawn["effects"].AsArray().ToDictionary(e=>e["id"].Str());
      if(processed.Add(spawn["key"].Str()))RuleOffer.CheckSlots(spawn,sources,result);
      foreach(var (id,e) in sources){
        var key=(spawn["key"].Str(),id);
        if(edges.ContainsKey(key))continue;
        var list=edges[key]=new();
        foreach(var local in Objects(e["formula"]).Select(o=>o["local"]?.Str()).Where(f=>f?.StartsWith("live.")==true)){
          foreach(var query in Objects(sources[local[5..]]["source"]["value"]).Select(o=>o["lookup"]).Where(q=>q?["field"]?.Str().StartsWith("final.")==true))
            list.Add((query["key"].Str(),query["field"].Str()[6..]));
        }
      }
    }
    var path=new List<(string,string)>();
    var done=new HashSet<(string,string)>();
    void Visit((string,string) item){
      int at=path.IndexOf(item);
      if(at>=0){
        var chain=path.Skip(at).Append(item).ToList();
        result.Issues.Add(new("closure.recursive",IssueLevel.Error,"Buff 最终值循环依赖 "+string.Join(" → ",chain.Select(x=>x.Item1+"/"+x.Item2)),item.Item1,item.Item2,Related:chain.Skip(1).Select(x=>x.Item1).Distinct().ToArray()));
        return;
      }
      if(!done.Add(item)||!edges.TryGetValue(item,out var list))return;
      path.Add(item);
      foreach(var next in list)Visit(next);
      path.RemoveAt(path.Count-1);
    }
    foreach(var key in edges.Keys)Visit(key);
  }
}
