namespace Rotation;

// Pure groups have a socket for each distinct boundary value. They retain
// nested output identifiers all the way through preview and both IR emitters.
static class FormulaGroups {
  internal static bool CanWrap(BlueprintNode n)=>n.Type=="formulaGroup"||
    FormulaOps.IsPure(n.Type)&&n.Type!="output"&&n.Unit!="text";

  internal static string Wrap(BlueprintDoc doc,HashSet<string> ids,out string id){
    id=null;
    var nodes=doc.Nodes.Where(x=>ids.Contains(x.Id)).ToList();
    if(nodes.Count==0||nodes.Any(n=>!CanWrap(n)))return "请选中纯计算节点，保留接口节点在组外。";
    var group=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="formulaGroup",
      Name=SocketInterfaces.Unique(doc.Nodes.Select(t=>t.Name),"公式组"),
      X=nodes.Average(x=>x.X),Y=nodes.Average(x=>x.Y)};
    var body=group.Formula=new(){Id=Blueprint.NewObjectId(),Name=group.Name,Kind="formula",Nodes=nodes.ToList(),
      Links=doc.Links.Where(l=>ids.Contains(l.From.Node)&&ids.Contains(l.To.Node)).ToList()};
    var edges=new List<BlueprintLink>();
    foreach(var batch in doc.Links.Where(l=>!ids.Contains(l.From.Node)&&ids.Contains(l.To.Node)).GroupBy(l=>(l.From.Node,l.From.Port))){
      var n=doc.Nodes.FirstOrDefault(t=>t.Id==batch.Key.Node);
      var p=n==null?null:Blueprint.PortMap(n).Out.GetValueOrDefault(batch.Key.Port);
      if(p==null||!SocketInterfaces.Scalar(p.Type))return "输入边界需要数值、整数、百分比或布尔连线。";
      var arg=SocketInterfaces.Declare(body,"input",p.Type,SocketInterfaces.GuessName(n,p),group);
      if(n.Type is "input" or "constant")arg.Value=n.Value;
      edges.Add(new(){Id=Blueprint.NewLinkId(),From=batch.First().From,To=new(group.Id,"arg."+arg.Id)});
      foreach(var l in batch)BuffClosure.Link(body,arg.Id,"value",l.To.Node,l.To.Port);
    }
    var exits=doc.Links.Where(l=>ids.Contains(l.From.Node)&&!ids.Contains(l.To.Node)).ToLookup(l=>(l.From.Node,l.From.Port));
    var sinks=exits.Select(b=>b.Key).ToList();
    if(sinks.Count==0){
      foreach(var t in nodes.Where(t=>!body.Links.Any(l=>l.From.Node==t.Id)))
        foreach(var port in Blueprint.Ports(t).Out.Where(p=>SocketInterfaces.Scalar(p.Type)))sinks.Add((t.Id,port.Id));
    }
    foreach(var key in sinks){
      var n=nodes.First(t=>t.Id==key.Node);
      var p=Blueprint.PortMap(n).Out.GetValueOrDefault(key.Port);
      if(p==null||!SocketInterfaces.Scalar(p.Type))return "只能公开数值类的输出。";
      var result=SocketInterfaces.Declare(body,"output",p.Type,SocketInterfaces.GuessName(n,p),group);
      BuffClosure.Link(body,n.Id,p.Id,result.Id,"value");
      foreach(var l in exits[key])edges.Add(new(){Id=l.Id,From=new(group.Id,result.ResultSocket),To=l.To});
    }
    // Normalize the local layout independently of the position of its parent.
    // External declarations are displayed in the two panels.
    if(FormulaOps.Problem(body) is {} problem)return problem;
    var depends=doc.Links.Where(l=>!ids.Contains(l.To.Node)&&!ids.Contains(l.From.Node)).ToLookup(l=>l.From.Node,l=>l.To.Node);
    var visited=new HashSet<string>();
    var next=new Queue<string>(edges.Where(l=>l.From.Node==group.Id).Select(l=>l.To.Node));
    while(next.TryDequeue(out var current)){
      if(visited.Add(current))foreach(string child in depends[current])next.Enqueue(child);
    }
    if(edges.Any(l=>l.To.Node==group.Id&&visited.Contains(l.From.Node)))return "该选区在组外仍有中间计算。请将这些节点一起选中，避免形成回路。";
    double dx=380-nodes.Min(x=>x.X),dy=90-nodes.Min(x=>x.Y);
    foreach(var n in body.Nodes){n.X+=dx;n.Y+=dy;}
    SocketInterfaces.Prepare(body);
    body.Panels.Input.Y=body.Panels.Output.Y=90;
    doc.Nodes.RemoveAll(t=>ids.Contains(t.Id));
    doc.Links.RemoveAll(l=>ids.Contains(l.From.Node)||ids.Contains(l.To.Node));
    doc.Nodes.Add(group);doc.Links.AddRange(edges);id=group.Id;
    return null;
  }
  internal static string Unwrap(BlueprintDoc doc,BlueprintNode group,out List<string> expanded){
    expanded=[];
    if(FormulaOps.Problem(group.Formula) is {} problem)return problem;
    var body=Blueprint.Parse(Blueprint.Serialize(group.Formula));
    var args=doc.Links.Where(l=>l.To.Node==group.Id).ToLookup(l=>l.To.Port,l=>l.From);
    var results=FormulaOps.Results(body).ToDictionary(x=>x.key,x=>x.node);
    var remap=new Dictionary<string,string>();
    var bypass=new Dictionary<string,LinkEnd>();
    var place=new List<BlueprintNode>();
    foreach(var node in body.Nodes.Where(n=>n.Type!="output")){
      if(node.Type=="input"&&node.Exposed){
        var external=args["arg."+node.Id].FirstOrDefault();
        if(external!=null){bypass[node.Id]=external;continue;}
        node.Type="constant";node.Value=group.Overrides.GetValueOrDefault(node.Id,node.Value);
      }
      string next=Blueprint.NewNodeId();remap[node.Id]=next;node.Id=next;
      place.Add(node);expanded.Add(next);
    }
    LinkEnd Source(LinkEnd local)=>bypass.TryGetValue(local.Node,out var port)?new(port.Node,port.Port):new(remap[local.Node],local.Port);
    List<BlueprintLink> links=new();
    foreach(var edge in body.Links.Where(l=>remap.ContainsKey(l.To.Node))){
      if(!remap.ContainsKey(edge.From.Node)&&!bypass.ContainsKey(edge.From.Node))return "组内有失效的输入。";
      links.Add(new(){Id=Blueprint.NewLinkId(),From=Source(edge.From),To=new(remap[edge.To.Node],edge.To.Port)});
    }
    foreach(var edge in doc.Links.Where(l=>l.From.Node==group.Id)){
      if(!results.TryGetValue(edge.From.Port,out var result))return "输出已被移除，请先断开对应连线。";
      var local=body.Links.FirstOrDefault(l=>l.To.Node==result.Id&&l.To.Port=="value")?.From;
      if(local==null||!remap.ContainsKey(local.Node)&&!bypass.ContainsKey(local.Node))return "输出缺少组内来源。";
      links.Add(new(){Id=edge.Id,From=Source(local),To=edge.To});
    }
    if(place.Count>0){
      double dx=group.X-place.Average(t=>t.X),dy=group.Y-place.Average(t=>t.Y);
      foreach(var n in place){n.X+=dx;n.Y+=dy;}
    }
    doc.Nodes.Remove(group);doc.Links.RemoveAll(l=>l.From.Node==group.Id||l.To.Node==group.Id);
    doc.Nodes.AddRange(place);doc.Links.AddRange(links);
    return null;
  }
}
