namespace Rotation;

// Muting is an edit on the authored graph. Lower only a private copy. The
// renderer uses the very same routing decision as analysis, preview and IR.
static class NodeMute {
  internal static bool Can(BlueprintNode n)=>n!=null&&!SocketInterfaces.IsPanel(n)
    &&n.Type is not ("buffContext" or "buffEnd" or "skillVar" or "capture" or "output" or "enemyProfile" or "enemyOverlay" or "sceneMain");
  internal static bool HasMutedEntry(BlueprintDoc d)=>d.Nodes.Any(n=>n?.Muted==true&&
    n.Type is "event" or "listen" or "skillEntry" or "buff" or "exposeBuff" or "skillReadout" or "skillRealm");

  internal static Dictionary<string,string> Routes(BlueprintNode n,Func<string,bool> connected){
    var (ins,outs)=Blueprint.Ports(n);
    var result=new Dictionary<string,string>();
    foreach(var output in outs){
      if(output.Type==PortType.Exec){
        var main=outs.FirstOrDefault(p=>p.Type==PortType.Exec&&p.Id is "then" or "next")
          ??outs.First(p=>p.Type==PortType.Exec);
        if(output!=main)continue;
      }
      var match=ins.FirstOrDefault(p=>p.Type==output.Type&&connected(p.Id));
      if(match==null&&output.Type==PortType.Exec)match=ins.FirstOrDefault(p=>p.Type==PortType.Exec);
      if(match!=null)result[output.Id]=match.Id;
    }
    return result;
  }
  internal static string Describe(BlueprintNode n,Func<string,bool> wired){
    var (ins,outs)=Blueprint.Ports(n);
    var routes=Routes(n,wired);
    var list=new List<string>();
    foreach(var p in outs){
      if(routes.TryGetValue(p.Id,out var src))list.Add(ins.First(x=>x.Id==src).Label+" → "+p.Label);
      else list.Add(p.Label+" "+(p.Type switch{
        PortType.RuleFactor=>"= 1",PortType.RuleAmount=>"= 0",PortType.RuleAny=>"按连线推断",PortType.Boolean=>"= 假",PortType.Exec=>"不触发",PortType.BuffEffect or PortType.ModDefinition or PortType.ModBinding=>"不应用",
        _ when SocketInterfaces.Scalar(p.Type)=>"= 0",_=>"不提供"}));
    }
    return list.Count==0?"跳过此操作":string.Join("　",list);
  }

  static bool Any(IEnumerable<BlueprintNode> nodes)=>nodes?.Any(n=>n!=null&&(n.Muted||Needed(n.Formula)))==true;
  static bool Needed(BlueprintDoc d)=>d!=null&&(Any(d.Nodes)||d.Groups?.Any(g=>Any(g?.Nodes))==true);
  internal static BlueprintDoc Effective(BlueprintDoc source){
    if(!Needed(source))return source;
    var d=Blueprint.CopyGraph(source);
    if(d.Groups.Count>0)GroupInterface.Sync(d);
    Lower(d);
    return d;
  }
  static void Lower(BlueprintDoc d){
    foreach(var g in d.Groups??[]){
      if(g==null||!Any(g.Nodes))continue;
      LowerScope(new(){Kind="skill",Nodes=g.Nodes,Links=g.Links},true);
    }
    LowerScope(d,false);
    if(d.Groups.Count>0)GroupInterface.Sync(d);
  }
  static void LowerScope(BlueprintDoc d,bool group){
    if(d.Nodes==null||d.Links==null||d.Nodes.Any(n=>string.IsNullOrEmpty(n?.Id))||
       d.Nodes.DistinctBy(n=>n.Id).Count()!=d.Nodes.Count||d.Links.Any(l=>l?.From?.Node==null||l.To?.Node==null)){
      // Preserve malformed input for the normal structural diagnostics.
      if(d.Nodes!=null)foreach(var item in d.Nodes)if(item!=null)item.Muted=false;
      return;
    }
    foreach(var item in d.Nodes)if(Needed(item.Formula))Lower(item.Formula);
    var muted=d.Nodes.Where(n=>n.Muted&&Can(n)).Select(n=>n.Id).ToHashSet();
    foreach(var item in d.Nodes)item.Muted=false;
    if(muted.Count==0)return;
    var nodes=d.Nodes.ToDictionary(n=>n.Id);
    var incoming=d.Links.ToLookup(l=>l.To.Node);
    var outgoing=d.Links.ToLookup(l=>l.From.Node);
    var roots=group?d.Nodes.Where(n=>Blueprint.HasExecIn(n.Type)&&!incoming[n.Id].Any(l=>l.To.Port=="in")).ToArray():[];
    var routes=muted.ToDictionary(id=>id,id=>Routes(nodes[id],p=>incoming[id].Any(l=>l.To.Port==p)));
    var slots=new Dictionary<string,HashSet<string>>();

    // An opaque reference cannot be replaced by a number. Skip commands
    // requiring it. Never silently widen a missing target to the whole team.
    var queue=new Queue<string>(muted);
    void Skip(string id){
      if(!nodes.ContainsKey(id)||!muted.Add(id))return;
      routes[id]=Routes(nodes[id],p=>incoming[id].Any(l=>l.To.Port==p));
      queue.Enqueue(id);
    }
    if(d.Nodes.Any(n=>n.Type=="stackGroup"&&muted.Contains(n.Id)))
      foreach(var (id,source) in new StackBindings(d).Targets)if(muted.Contains(source.Id))Skip(id);
    while(queue.TryDequeue(out var id)){
      var ports=Blueprint.PortMap(nodes[id]).Out;
      foreach(var l in outgoing[id]){
        if(!ports.TryGetValue(l.From.Port,out var p)||p.Type==PortType.Exec||
           SocketInterfaces.Scalar(p.Type)||routes[id].ContainsKey(p.Id)||!nodes.TryGetValue(l.To.Node,out var dest))continue;
        // Memory only narrows the candidate. Muting this optional rule must
        // not drop the move or turn a required follow-up into a free opener.
        if(p.Type==PortType.EnemyMemory&&dest.Type==EnemyActions.Move&&l.To.Port=="memory")continue;
        if(p.Type is PortType.BuffEffect or PortType.ModDefinition&&(dest.Type=="bindMod"||dest.Type=="createBuff"&&dest.Formula!=null)){
          if(!slots.TryGetValue(dest.Id,out var removed))slots[dest.Id]=removed=[];
          if(!removed.Add(l.To.Port))continue;
          // A removed slot has no value or write target. Other slots keep
          // their stable identifiers, even when the first slot was muted.
          foreach(var dep in d.Nodes){
            if(ModifierNodes.UsesRef(dep.Type)&&dep.Key==l.To.Port&&ModifierNodes.Declaration(d,dep)?.Id==dest.Id)Skip(dep.Id);
            if(dep.Type=="exposeBuff"&&dep.Binding?.Slot==l.To.Port&&
               incoming[dep.Id].Any(e=>e.To.Port=="target"&&e.From.Node==dest.Id))Skip(dep.Id);
            if(dep.Type is "readBuff" or "writeBuff"&&dep.Key==l.To.Port&&
               BuffClosure.Declaration(d,dep)?.Id==dest.Id)Skip(dep.Id);
          }
          if(BuffClosure.Slots(dest).All(removed.Contains))Skip(dest.Id);
        }else Skip(dest.Id);
      }
    }
    foreach(var (owner,removed) in slots)
      if(!muted.Contains(owner))foreach(var slot in removed){if(nodes[owner].Type=="bindMod")nodes[owner].Allowed.Remove(slot);else OmitSlot(nodes[owner].Formula,slot);}

    var keep=new List<BlueprintLink>();
    var zeroes=new Dictionary<(string,PortType),BlueprintNode>();
    var used=nodes.Keys.ToHashSet();
    foreach(var l in d.Links){
      if(muted.Contains(l.To.Node))continue;
      var src=l.From;
      var path=new HashSet<string>();
      while(src!=null&&muted.Contains(src.Node)){
        var id=src.Node;
        if(!path.Add(id)){src=null;break;}
        if(routes[id].TryGetValue(src.Port,out var port)){
          // More than one event may enter the same execution input.
          var before=incoming[id].Where(edge=>edge.To.Port==port).Select(edge=>edge.From).ToList();
          if(before.Count>1){ConnectMultiple(l,before,keep,incoming,routes);src=null;break;}
          src=before.FirstOrDefault();
          continue;
        }
        var def=Blueprint.PortMap(nodes[id]).Out.GetValueOrDefault(src.Port);
        if(def!=null&&SocketInterfaces.Scalar(def.Type)){
          if(!zeroes.TryGetValue((id,def.Type),out var zero)){
            zero=Zero(used,def.Type);
            zeroes[(id,def.Type)]=zero;
          }
          src=new(zero.Id,"value");
        }else src=null;
      }
      if(src!=null){l.From=src;keep.Add(l);}
    }
    d.Links.Clear();d.Links.AddRange(keep);
    d.Nodes.RemoveAll(n=>muted.Contains(n.Id)&&!(n.Type=="input"&&n.Exposed));
    d.Nodes.AddRange(zeroes.Values);
    if(group&&roots.Length==1)KeepGroupExit(d,roots[0].Id,outgoing,routes,muted,used);
  }

  static void ConnectMultiple(BlueprintLink last,List<LinkEnd> starts,List<BlueprintLink> keep,
      ILookup<string,BlueprintLink> inbound,Dictionary<string,Dictionary<string,string>> routes){
    var seen=new HashSet<(string,string)>();
    var todo=new Queue<LinkEnd>(starts);
    while(todo.TryDequeue(out var src)){
      if(!seen.Add((src.Node,src.Port)))continue;
      if(routes.TryGetValue(src.Node,out var map)){
        if(map.TryGetValue(src.Port,out var port))
          foreach(var item in inbound[src.Node].Where(x=>x.To.Port==port))todo.Enqueue(item.From);
        continue;
      }
      keep.Add(new(){Id=last.Id+"_via_"+keep.Count,From=src,To=last.To});
    }
  }
  static string Unused(HashSet<string> used,string name){
    for(int k=0;;k++)if(used.Add(name+k))return name+k;
  }
  static BlueprintNode Zero(HashSet<string> used,PortType unit)=>
    new(){Id=Unused(used,"mute_"),Name="禁用值",Type="constant",Unit=SocketInterfaces.Unit(unit)};
  static void OmitSlot(BlueprintDoc body,string id){
    var used=body.Nodes.Select(n=>n.Id).ToHashSet();
    BlueprintNode zero=null;
    foreach(var l in body.Links.Where(l=>l.From.Node=="context"&&l.From.Port.EndsWith("."+id,StringComparison.Ordinal))){
      if(l.To.Node=="result"&&l.To.Port==id)continue;
      if(zero==null){zero=Zero(used,PortType.Number);body.Nodes.Add(zero);}
      l.From=new(zero.Id,"value");
    }
    BuffClosure.Remove(body,id);
  }
  // Execution fragments have one implicit entry. Dropping an inactive arm
  // must not accidentally turn its first command into a second entry.
  static void KeepGroupExit(BlueprintDoc d,string root,ILookup<string,BlueprintLink> edges,
      Dictionary<string,Dictionary<string,string>> routes,HashSet<string> muted,HashSet<string> ids){
    var reach=new HashSet<string>();
    var todo=new Queue<string>();todo.Enqueue(root);
    while(todo.TryDequeue(out var id)){
      if(!reach.Add(id))continue;
      foreach(var l in edges[id].Where(l=>l.To.Port=="in"&&(!muted.Contains(id)||routes[id].ContainsKey(l.From.Port))))
        todo.Enqueue(l.To.Node);
    }
    var dropped=d.Nodes.Where(n=>Blueprint.HasExecIn(n.Type)&&!reach.Contains(n.Id)).Select(n=>n.Id).ToHashSet();
    d.Nodes.RemoveAll(n=>dropped.Contains(n.Id));
    d.Links.RemoveAll(l=>dropped.Contains(l.From.Node)||dropped.Contains(l.To.Node));
    if(!d.Nodes.Any(n=>Blueprint.HasExecIn(n.Type)))
      d.Nodes.Add(new(){Id=Unused(ids,"mute_"),Type="skillSequence",Name="空执行组"});
  }
}
