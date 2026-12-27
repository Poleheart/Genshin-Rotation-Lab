namespace Rotation;

// Analyze the whole document for editing, but compile only the enabled entry
// points and their dependencies. An execution edge is followed forwards, a
// data/reference edge backwards. Screen position and list order are irrelevant.
sealed class GraphAnalysis {
  internal HashSet<string> Live {get;}=new(StringComparer.Ordinal);
  internal List<Issue> Issues {get;}=new();
  internal HashSet<string> Groups {get;}=new(StringComparer.Ordinal);
  internal readonly Dictionary<string,List<string>> Dependencies=new();
  internal readonly Dictionary<string,List<string>> Dependents=new();

  internal BlueprintDoc Effective { get; }
  public GraphAnalysis(BlueprintDoc doc,bool equipment=false,AnalysisCache cache=null){
    if(doc.Groups.Count>0)GroupInterface.Sync(doc);
    Effective=doc=ParameterGraph.Resolve(NodeMute.Effective(doc),Issues);
    var raw=cache?.Validate(doc)??Blueprint.CheckRaw(doc);
    // Global stable order keeps primary and related locations identical on
    // incremental and cold paths, including disjoint users of a missing key.
    var order=doc.Nodes.Where(n=>n?.Id!=null).Select((n,i)=>(n.Id,i)).ToLookup(x=>x.Id,x=>x.i);
    raw=raw.OrderBy(i=>order[i.NodeId].DefaultIfEmpty(-1).First()).ThenBy(i=>i.Code,StringComparer.Ordinal).ToList();
    if(raw.Any(i=>i.Code is "node.id" or "node.duplicate" or "link.empty")){
      Issues.AddRange(raw);return;
    }
    var nodes=doc.Nodes.ToDictionary(n=>n.Id);
    var ports=doc.Nodes.ToDictionary(n=>n.Id,Blueprint.PortMap);
    var refs=new StackBindings(doc);
    var requests=new Queue<string>();
    void Add(string id){ if(id!=null && Live.Add(id))requests.Enqueue(id); }
    void Depends(string from,string to){
      if(!Dependencies.TryGetValue(from,out var edges))Dependencies[from]=edges=new();
      if(!Dependents.TryGetValue(to,out var rev))Dependents[to]=rev=new();
      edges.Add(to);rev.Add(from);
    }
    var inbound=new HashSet<string>();
    var links=new Dictionary<string,BlueprintLink>();
    foreach(var l in doc.Links){
      if(l.Id!=null)links[l.Id]=l;
      if(l.To.Port=="in")inbound.Add(l.To.Node);
      bool exec=ports.TryGetValue(l.From.Node,out var p) && p.Out.GetValueOrDefault(l.From.Port)?.Type==PortType.Exec
         || ports.TryGetValue(l.To.Node,out var q) && q.In.GetValueOrDefault(l.To.Port)?.Type==PortType.Exec;
      if(exec)Depends(l.From.Node,l.To.Node);else Depends(l.To.Node,l.From.Node);
    }
    foreach(var (id,decl) in refs.Targets)Depends(id,decl.Id);
    bool skill=doc.Kind=="skill";
    foreach(var n in doc.Nodes){
      if(n.Type is "listen" or "exposeBuff" or "event" or "skillEntry" or "skillVar" or "skillRealm" or "skillPowerRules" or "skillMotion" or "skillReadout")Add(n.Id);
      if(!skill&&(n.Type=="buff"&&!n.RequireExec&&!inbound.Contains(n.Id)
        || n.Type=="output"&&!equipment))Add(n.Id);
    }
    foreach(var track in doc.Tracks.Where(t=>!t.Disabled))
      foreach(var e in track.Events){
        Add(e.Id);
        if(e.Clip!=null)foreach(var h in e.Clip.Hooks)Groups.Add(h.Group);
        if(!string.IsNullOrEmpty(e.Group))Groups.Add(e.Group);
      }
    while(requests.TryDequeue(out var id)){
      if(nodes.TryGetValue(id,out var n)&&n.Type=="skillGroup")Groups.Add(n.Key);
      if(Dependencies.TryGetValue(id,out var children))foreach(var child in children)Add(child);
    }
    foreach(var n in doc.Nodes.Where(n=>n.Type=="createBuff"||n.Type=="buff"&&n.RequireExec)){
      if(!inbound.Contains(n.Id)) Issues.Add(new("buff.detached",IssueLevel.Warning,"执行口未连接，未创建实例。",n.Id,"in"));
    }
    if(Groups.Count!=0)GroupInterface.Reachable(doc,Groups,Issues);
    // Do not turn a single broken reference into a separate error per consumer.
    var roots=new Dictionary<(string key,IssueLevel level),int>();
    foreach(var issue in raw){
      var i=issue;
      bool active=i.NodeId==null || Live.Contains(i.NodeId) ||
        i.Code is "stack.duplicate" or "group.duplicate" or "skill.var" or "node.type";
      if(i.LinkId!=null&&links.TryGetValue(i.LinkId,out var edge))
        active=Live.Contains(edge.To.Node)||Live.Contains(edge.From.Node)&&Blueprint.IsExec(doc,edge);
      if(!active)i=i with {Level=IssueLevel.Warning,Message="草稿 · "+i.Message};
      if(i.Code=="stack.unknown"&&refs.Missing.TryGetValue(i.NodeId,out var key)){
        if(roots.TryGetValue((key,i.Level),out int idx)){
          var primary=Issues[idx];
          Issues[idx]=primary with {Related=[..primary.Related??[],i.NodeId]};
          continue;
        }
        roots[(key,i.Level)]=Issues.Count;
      }
      Issues.Add(i);
    }
  }

  // Keep the editable document intact, including all unused draft fragments.
  internal BlueprintDoc Program()=>ProgramOf(Effective);
  BlueprintDoc ProgramOf(BlueprintDoc doc)=>new(){
    Id=string.IsNullOrWhiteSpace(doc.Id)?"bp_ir":doc.Id,Name=doc.Name,Kind=doc.Kind,Ability=doc.Ability,Gear=doc.Gear,
    Nodes=doc.Nodes.Where(n=>Live.Contains(n.Id)).ToList(),
    Links=doc.Links.Where(l=>Live.Contains(l.From.Node)&&Live.Contains(l.To.Node)).ToList(),
    Tracks=doc.Tracks.Where(t=>!t.Disabled).ToList(),
    Groups=doc.Groups.Where(g=>Groups.Contains(g.Id)).ToList()
  };
}
