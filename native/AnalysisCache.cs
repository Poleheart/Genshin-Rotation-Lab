namespace Rotation;

// Per-session validation. Split at disconnected subgraphs only. Old key
// references and duplicate declarations also form edges, even without a wire.
// Reachability and severity are always derived again from the current roots.
sealed class AnalysisCache {
  sealed record Hit(string Key,List<Issue> Diagnostics);
  Dictionary<string,Hit> entries=new();
  public int Reused {get;private set;}
  public int Checked {get;private set;}

  public List<Issue> Validate(BlueprintDoc doc){
    Checked=Reused=0;
    var components=new Dictionary<string,string>();
    foreach(var n in doc.Nodes)
      if(n==null||string.IsNullOrEmpty(n.Id)||!components.TryAdd(n.Id,n.Id))return Blueprint.CheckRaw(doc);
    string Root(string id){
      while(id!=components[id]){
        components[id]=components[components[id]];
        id=components[id];
      }
      return id;
    }
    void Join(string x,string y){
      var a=Root(x);var b=Root(y);
      if(a!=b)components[b]=a;
    }
    foreach(var l in doc.Links){
      if(l?.From?.Node==null||l.To?.Node==null||!components.ContainsKey(l.From.Node)||!components.ContainsKey(l.To.Node))
        return Blueprint.CheckRaw(doc);
      Join(l.From.Node,l.To.Node);
    }
    var symbols=new Dictionary<(string,string),string>();
    foreach(var n in doc.Nodes){
      string kind=n.Type switch{"skillVar"=>"variable","stackGroup"=>"stack",_=>null};
      string key=n.Key;
      if(StackBindings.Uses(n)&&!string.IsNullOrEmpty(n.Stack)){kind="stack";key=n.Stack;}
      if(kind!=null&&!symbols.TryAdd((kind,key),n.Id))Join(symbols[(kind,key)],n.Id);
    }
    var parts=new Dictionary<string,BlueprintDoc>();
    foreach(var n in doc.Nodes){
      string id=Root(n.Id);
      if(!parts.TryGetValue(id,out var d))parts[id]=d=new(){Kind=doc.Kind};
      d.Nodes.Add(n);
    }
    foreach(var l in doc.Links)parts[Root(l.To.Node)].Links.Add(l);
    var next=new Dictionary<string,Hit>();
    var issues=new List<Issue>();
    // Timeline callbacks and declaration uniqueness are document-level checks.
    if(doc.Tracks.Count>0||doc.Groups.Count>0)
      issues.AddRange(Blueprint.CheckRaw(new(){Kind=doc.Kind,Groups=doc.Groups,Tracks=doc.Tracks}));
    foreach(var (id,d) in parts){
      string key=Blueprint.Serialize(d)+JsonSerializer.Serialize(d.Nodes.Where(n=>n.Type=="skillGroup")
        .Select(n=>n.Arguments.Concat(n.Returns).Concat(n.Channels).Select(p=>new{p.Id,p.Name,p.Unit,p.Type})));
      if(entries.TryGetValue(id,out var hit)&&hit.Key==key)Reused+=d.Nodes.Count;
      else {hit=new(key,Blueprint.CheckLocal(d));Checked+=d.Nodes.Count;}
      next[id]=hit;
      issues.AddRange(hit.Diagnostics);
    }
    // Slot types can change inside a definition without changing its public
    // sockets. Recheck the edges against today's definitions across components.
    ObjectConnections.Check(doc,issues);
    entries=next;
    return issues;
  }
}
