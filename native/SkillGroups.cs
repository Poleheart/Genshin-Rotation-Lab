using System.Text.Json.Nodes;

namespace Rotation;

// Encapsulate a linear segment of a skill chain into a reusable node group and
// expand a reference back into the canvas. Groups are inlined by SkillIr, so a
// reference behaves exactly like the nodes it replaced.
static partial class SkillGroups {
  public static string Encapsulate(BlueprintDoc doc, IEnumerable<string> selected, string name = "节点组") {
    var ids = selected.Distinct().ToHashSet();
    if (ids.Count < 2) return "至少选择两个节点。";
    var nodes = doc.Nodes.Where(n => ids.Contains(n.Id)).ToList();
    if (nodes.Count != ids.Count) return "选区包含不存在的节点。";
    if (nodes.Any(n => BehaviorGraph.RootOnly(n.Type)))
      return "入口与变量声明不能封装。";
    var boundaryIn = doc.Links.Where(l => !ids.Contains(l.From.Node) && ids.Contains(l.To.Node)).ToList();
    var boundaryOut = doc.Links.Where(l => ids.Contains(l.From.Node) && !ids.Contains(l.To.Node)).ToList();
    var exec=boundaryIn.Where(l=>l.To.Port=="in").ToList();
    if(exec.Count!=1)return "封装段需要恰好一条外部执行连线。";
    // Only the synchronous continuation is implicit. Lifecycle callbacks
    // cross the group through named execution sockets.
    // A launch continuation is conditional on accepting a valid request.
    // Expose it explicitly so a rejected attack never takes the group's exit.
    var accepted=nodes.Where(n=>n.Type=="skillLaunch"&&n.AttackVersion==2).Select(n=>n.Id).ToHashSet();
    var execOut=boundaryOut.Where(l=>l.To.Port=="in"&&l.From.Port=="then"&&!accepted.Contains(l.From.Node)).ToList();
    if(execOut.Count>1)return "请只保留一条连到外部的继续执行线。";
    var results=new List<(string id,List<BlueprintLink> edges)>();
    var inputs=new List<(LinkEnd source,BlueprintNode arg)>();
    var group = new BlueprintGroup {
      Id = "g" + Guid.NewGuid().ToString("N")[..10], Name = name,
      Nodes = nodes, Links = doc.Links.Where(l => ids.Contains(l.From.Node) && ids.Contains(l.To.Node)).ToList()
    };
    foreach(var batch in boundaryIn.Where(l=>l.To.Port!="in").GroupBy(l=>(l.From.Node,l.From.Port))){
      var src=doc.Nodes.FirstOrDefault(n=>n.Id==batch.Key.Node);
      var port=src==null?null:Blueprint.PortMap(src).Out.GetValueOrDefault(batch.Key.Port);
      if(port==null||port.Type!=PortType.Menu&&!SocketInterfaces.Scalar(port.Type)&&ClockNodes.Channel(false,port.Type)==null)
        return "此类型尚不能作为技能组输入。";
      string unit=SocketInterfaces.Unit(port.Type);
      var arg=new BlueprintNode{Type=ClockNodes.Channel(false,port.Type)??"input",Name=src.Name,Id=Blueprint.NewNodeId(),Unit=unit,MenuId=port.MenuId,Value=port.MenuId!=null?MenuCatalog.Selected(src)??src.Value:src.Value,
        X=nodes.Where(n=>ids.Contains(n.Id)).Min(n=>n.X)-285,Y=nodes.Where(n=>ids.Contains(n.Id)).Min(n=>n.Y)+inputs.Count*108};
      group.Nodes.Add(arg);inputs.Add((batch.First().From,arg));
      foreach(var link in batch)group.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(arg.Id,ClockNodes.Socket(arg.Type)),To=link.To});
    }
    foreach(var batch in boundaryOut.Except(execOut).GroupBy(l=>(l.From.Node,l.From.Port))){
      var src=nodes.First(n=>n.Id==batch.Key.Node);
      var port=Blueprint.PortMap(src).Out.GetValueOrDefault(batch.Key.Port);
      if(port==null||port.Type!=PortType.Menu&&!SocketInterfaces.Scalar(port.Type)&&ClockNodes.Channel(true,port.Type)==null)return "此类型尚不能作为技能组输出。";
      var type=ClockNodes.Channel(true,port.Type)??"output";
      var id=Blueprint.NewNodeId();
      var label=SocketInterfaces.Unique(group.Nodes.Where(n=>n.Type==type).Select(n=>n.Name),
        type!="output"||string.IsNullOrWhiteSpace(src.Name)?port.Label:src.Name);
      group.Nodes.Add(new(){Type=type,Name=label,Unit=SocketInterfaces.Unit(port.Type),MenuId=port.MenuId,Id=id,
        X=group.Nodes.Max(n=>n.X)+282,Y=src.Y});
      group.Links.Add(new(){Id=Blueprint.NewLinkId(),From=batch.First().From,To=new(id,ClockNodes.Socket(type))});
      results.Add(((type=="output"?"out.":"socket.")+id,batch.ToList()));
    }
    // Every selected node must be reachable inside the group, otherwise the
    // fragment would silently drop nodes when compiled.
    var start = group.Nodes.FirstOrDefault(n => Blueprint.HasExecIn(n.Type) &&
      !group.Links.Any(l => l.To.Node == n.Id && l.To.Port == "in"));
    if (start == null) return "封装段没有执行起点。";
    if (!Reachable(group, start, ids)) return "选区里有过路节点：请把整条链路一起封装。";

    var centre = new BlueprintNode {
      Id = Blueprint.NewNodeId(), Type = "skillGroup", Key = group.Id, Name = group.Name,
      X = nodes.Average(n => n.X), Y = nodes.Average(n => n.Y)
    };
    doc.Groups.Add(group);
    foreach (var node in nodes) doc.Nodes.Remove(node);
    foreach (var link in boundaryIn.Concat(boundaryOut)) doc.Links.Remove(link);
    doc.Links.RemoveAll(l => ids.Contains(l.From.Node) || ids.Contains(l.To.Node));
    doc.Nodes.Add(centre);
    foreach(var (source,arg) in inputs)
      doc.Links.Add(new(){Id=Blueprint.NewLinkId(),From=source,To=new(centre.Id,(arg.Type=="input"?"arg.":"socket.")+arg.Id)});
    GroupInterface.Sync(doc);
    var input = exec[0];
    doc.Links.Add(new BlueprintLink {
      Id = Blueprint.NewLinkId(), From = new(input.From.Node, input.From.Port), To = new(centre.Id, "in")
    });
    foreach(var (id,edges) in results)foreach(var consumer in edges)
      doc.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(centre.Id,id),To=consumer.To});
    if (execOut.Count == 1) {
      var output = execOut[0];
      doc.Links.Add(new BlueprintLink {
        Id = Blueprint.NewLinkId(), From = new(centre.Id, "then"), To = new(output.To.Node, output.To.Port)
      });
    }
    return null;
  }

  public static string Expand(BlueprintDoc doc, string groupNodeId) {
    var node = doc.Nodes.FirstOrDefault(n => n.Id == groupNodeId);
    if (node?.Type != "skillGroup") return "请选择一个节点组引用。";
    var group = doc.Groups.FirstOrDefault(g => g.Id == node.Key);
    if (group == null) return "节点组定义已丢失。";
    var start = group.Nodes.FirstOrDefault(n => Blueprint.HasExecIn(n.Type) &&
      !group.Links.Any(l => l.To.Node == n.Id && l.To.Port == "in"));
    if (start == null) return "节点组没有执行起点。";
    if(group.Nodes.Any(x=>ClockNodes.Boundary(x.Type)))return ExpandSockets(doc,node,group,start);
    var ends = group.Nodes.Where(n => Blueprint.HasExecIn(n.Type) &&
      !group.Links.Any(l => l.From.Node == n.Id && l.From.Port == "then")).ToList();
    if (ends.Count > 1 && doc.Links.Any(l => l.From.Node == node.Id&&l.From.Port=="then")) return "节点组有多个出口，暂时无法展开。";

    var map = new Dictionary<string,string>();
    var wires=doc.Links.Where(l=>l.To.Node==node.Id&&l.To.Port.StartsWith("arg.")).ToLookup(l=>l.To.Port[4..]);
    var clone=Blueprint.Parse(Blueprint.Serialize(new BlueprintDoc{Id=Blueprint.NewObjectId(),Nodes=group.Nodes,Links=group.Links}));
    var returns=GroupInterface.Returns(group.Nodes).Select(n=>n.Id).ToHashSet();
    foreach(var copy in clone.Nodes){
      if(returns.Contains(copy.Id))continue;
      if(copy.Type=="input"&&copy.Exposed){
        if(wires.Contains(copy.Id))continue;
        copy.Value=node.Overrides.GetValueOrDefault(copy.Id,copy.Value);
      }
      string id=Blueprint.NewNodeId();
      map[copy.Id]=id;copy.Id=id;copy.X+=40;copy.Y+=40;
      doc.Nodes.Add(copy);
    }
    foreach(var link in group.Links){
      var from=map.TryGetValue(link.From.Node,out string mapped)
        ?new LinkEnd(mapped,link.From.Port):wires[link.From.Node].First().From;
      if(returns.Contains(link.To.Node)){
        foreach(var edge in doc.Links.Where(l=>l.From.Node==node.Id&&l.From.Port=="out."+link.To.Node).ToArray())
          doc.Links.Add(new(){Id=Blueprint.NewLinkId(),From=from,To=edge.To});
      }else doc.Links.Add(new(){Id=Blueprint.NewLinkId(),From=from,To=new(map[link.To.Node],link.To.Port)});
    }

    var incoming = doc.Links.FirstOrDefault(l => l.To.Node == node.Id && l.To.Port == "in");
    var outgoing = doc.Links.FirstOrDefault(l => l.From.Node == node.Id && l.From.Port == "then");
    if (incoming != null) {
      doc.Links.Remove(incoming);
      doc.Links.Add(new BlueprintLink {
        Id = Blueprint.NewLinkId(), From = new(incoming.From.Node, incoming.From.Port), To = new(map[start.Id], "in")
      });
    }
    if (outgoing != null && ends.Count == 1) {
      doc.Links.Remove(outgoing);
      doc.Links.Add(new BlueprintLink {
        Id = Blueprint.NewLinkId(), From = new(map[ends[0].Id], "then"), To = new(outgoing.To.Node, outgoing.To.Port)
      });
    }
    doc.Links.RemoveAll(l => l.From.Node == node.Id || l.To.Node == node.Id);
    doc.Nodes.Remove(node);
    GroupInterface.Sync(doc);
    return null;
  }

  static bool Reachable(BlueprintGroup group, BlueprintNode start, HashSet<string> ids) {
    var seen = new HashSet<string>();
    var queue = new Queue<BlueprintNode>();
    queue.Enqueue(start); seen.Add(start.Id);
    while (queue.Count > 0) {
      var node = queue.Dequeue();
      foreach (var link in group.Links.Where(l => l.From.Node == node.Id))
        if (ids.Contains(link.To.Node) && seen.Add(link.To.Node))
          queue.Enqueue(group.Nodes.First(n => n.Id == link.To.Node));
    }
    foreach (var node in group.Nodes)
      if (!seen.Contains(node.Id) && !ClockNodes.Output(node.Type) && Blueprint.HasExecIn(node.Type)) return false;
    return true;
  }
}
