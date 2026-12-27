using static Rotation.RuleBook;
namespace Rotation;

sealed partial class RuleCanvas {
  sealed record RuleClip(string BookID,string GroupID,List<J> Nodes);
  static RuleClip clip;
  RuleClip SelectionCopy(IEnumerable<string> ids){
    var selected=ids.ToHashSet();
    return new(Id(Doc),Group,List(GroupDoc,"nodes").Where(n=>selected.Contains(Id(n))&&Op(n)!="param").Select(n=>n.Copy()).ToList());
  }
  internal int Copy(IEnumerable<string> ids){
    var frag=SelectionCopy(ids);if(frag.Nodes.Count>0)clip=frag;
    return frag.Nodes.Count;
  }
  internal List<string> Paste(double dx,double dy,IEnumerable<string> duplicate=null){
    var src=duplicate==null?clip:SelectionCopy(duplicate);
    if(src==null||src.Nodes.Count==0)return [];
    var ids=src.Nodes.ToDictionary(Id,_=>ID("n"));
    // Never silently bind references by display name in another book.
    if(src.Nodes.Any(n=>Op(n) is "call" or "attr" or "port" or "count" or "present"&&
        (src.BookID!=Id(Doc)||Resolve(Doc,Ref(n))==null||Op(n)=="call"&&Cyclic(Ref(n))))){
      Hint?.Invoke("复制内容包含无法绑定的对象或会循环调用的节点组。");return [];
    }
    var result=new List<string>();
    foreach(var raw in src.Nodes){
      var n=raw.Copy();
      n["id"]=ids[Id(raw)];n["name"]=Title(raw)+" · 副本";n.AsObject().Remove("probe");
      n["x"]=n["x"].D()+dx;n["y"]=n["y"].D()+dy;
      RuleGraph.RewriteNode(n,wire=>ids.ContainsKey(RuleGraph.Base(wire))?RuleGraph.Remap(wire,ids):
        src.BookID==Id(Doc)&&src.GroupID==Group&&Find(GroupDoc,"nodes",RuleGraph.Base(wire))!=null?wire:"");
      var face=Graph.Face(n);Draft.Nodes.Add(face);result.Add(face.Id);
      foreach(var (port,source) in RuleGraph.Edges(n).Where(x=>x.Source!="")){
        Draft.Links.Add(new(){Id=Blueprint.NewLinkId(),From=RuleGraph.Source(source),To=new(face.Id,port)});
      }
    }
    return result;
  }
  static J Operand(string op,string id,string name,string unit,double x,double y,double value=0)=>
    new Obj{["op"]=op,["name"]=name,["unit"]=unit,["id"]=id,["x"]=x,["y"]=y,["value"]=value};
  internal string Pack(IEnumerable<string> selected){
    var g=GroupDoc;
    var chosen=List(g,"nodes").Where(n=>Op(n)!="param"&&selected.Contains(Id(n))).ToList();
    if(chosen.Count==0){Hint?.Invoke("请选择需要成组的运算节点。");return null;}
    var ids=chosen.Select(Id).ToHashSet();
    bool Inside(string src)=>ids.Contains(RuleGraph.Base(src));
    var args=chosen.SelectMany(RuleGraph.Edges).Select(u=>u.Source).Where(src=>src!=""&&!Inside(src)).Distinct().ToList();
    var exposed=RuleGraph.Outputs(g).Select(x=>x.Wire)
      .Concat(List(g,"nodes").Where(n=>!ids.Contains(Id(n))).SelectMany(RuleGraph.Edges).Select(e=>e.Source))
      .Where(Inside).Distinct().ToList();
    if(exposed.Count==0){
      var sinks=chosen.OrderByDescending(n=>n["x"].D()).Where(n=>!chosen.SelectMany(RuleGraph.Edges).Any(e=>RuleGraph.Base(e.Source)==Id(n)));
      exposed.AddRange(sinks.Select(Id));
    }
    if(exposed.Count==0||exposed.Concat(args).Any(x=>Graph.Infer(x)=="")){
      Hint?.Invoke("请补齐输入并确认输出单位后再成组。");return null;
    }
    if(List(Doc,"groups").Count>=64||args.Count>64||exposed.Count>64||Nodes(Doc).Count()+args.Count+1>768){
      Hint?.Invoke("成组后超过规则集的组、节点或接口上限。");return null;
    }
    // A path that leaves the selection and comes back would make the
    // resulting call depend on itself. Keep the original graph in that case.
    var upstream=new Queue<string>(args.Select(RuleGraph.Base));var checkedIds=new HashSet<string>();
    while(upstream.TryDequeue(out var id)){
      if(ids.Contains(id)){Hint?.Invoke("选区外还有中间运算。请一并选中，避免组调用形成循环。");return null;}
      if(!checkedIds.Add(id)||Find(g,"nodes",id) is not {} n)continue;
      foreach(var edge in RuleGraph.Edges(n))upstream.Enqueue(RuleGraph.Base(edge.Source));
    }
    var call=ID("n");var gid=ID("g");var list=new Arr();var bindings=new Obj();var ins=new Dictionary<string,string>();
    var outs=new Dictionary<string,string>();var results=new Arr();
    string label=SocketInterfaces.Unique(List(Doc,"groups").Select(Title),"公式组");
    double left=chosen.Min(n=>n["x"].D()),top=chosen.Min(n=>n["y"].D());
    var used=new List<string>();
    string Label(string wire){
      var raw=Find(g,"nodes",RuleGraph.Base(wire));
      string baseName=Title(raw);
      if(wire.Contains('@')&&Find(Doc,"groups",Ref(raw)) is {} def)
        baseName+=" · "+Title(Find(def,"results",wire.Split('@')[1]));
      string next=SocketInterfaces.Unique(used,baseName);used.Add(next);return next;
    }
    foreach(string arg in args){
      var id=ID("p");var u=Graph.Infer(arg);
      list.Add(Operand("param",id,Label(arg),u,left-320,top,u=="factor"?1:0));
      bindings[id]=arg;ins[arg]=id;
    }
    foreach(var n in chosen){
      var copy=n.Copy();RuleGraph.RewriteNode(copy,w=>ins.GetValueOrDefault(w,w));list.Add(copy);
    }
    used.Clear();outs[exposed[0]]=call;
    var inner=new Obj{["id"]=gid,["name"]=label,["capability"]="pure",["nodes"]=list,
      ["output"]=exposed[0],["outputName"]=Label(exposed[0]),["result"]=Graph.Infer(exposed[0])};
    foreach(var wire in exposed.Skip(1)){
      var id=ID("o");outs[wire]=call+"@"+id;
      results.Add(new Obj{["source"]=wire,["id"]=id,["name"]=Label(wire),["unit"]=Graph.Infer(wire)});
    }
    if(results.Count>0)inner["results"]=results;
    var instance=new Obj{["op"]="call",["name"]=label,["ref"]=gid,["id"]=call,["x"]=left,["y"]=top};
    if(bindings.Count>0)instance["bind"]=bindings;
    Selection=call;
    Book.Edit(()=>{
      foreach(var n in chosen)g["nodes"].AsArray().Remove(n);
      RuleGraph.Rewrite(g,wire=>outs.GetValueOrDefault(wire,wire));
      g["nodes"].AsArray().Add(instance);Doc["groups"].AsArray().Add(inner);
    });
    return call;
  }

  internal List<string> Unpack(string id){
    var raw=Find(GroupDoc,"nodes",id);
    if(Op(raw)!="call"||Find(Doc,"groups",Ref(raw)) is not {} target||Cyclic(Ref(raw))){
      Hint?.Invoke("请选择有效的组调用。");return [];
    }
    if(raw["muted"].Yes()){Hint?.Invoke("此调用正在直通。按 "+Preferences.Shortcut("blueprint.mute")+" 恢复后可展开内部运算。");return [];}
    var g=GroupDoc;
    var inner=List(target,"nodes");
    var ids=inner.ToDictionary(Id,n=>ID("n"));
    var inserted=new List<J>();
    double dx=raw["x"].D()-inner.Select(n=>n["x"].D()).DefaultIfEmpty(0).Min(),
      dy=raw["y"].D()-inner.Select(n=>n["y"].D()).DefaultIfEmpty(0).Min();
    foreach(var param in inner.Where(n=>Op(n)=="param")){
      string pid=Id(param);
      if(raw["bind"]?[pid] is {} binding)ids[pid]=binding.Str();
      else inserted.Add(Operand("const",ids[pid],Title(param),param["unit"].Str(),param["x"].D()+dx,
        param["y"].D()+dy+120*inserted.Count,raw["defaults"]?[pid]?.D()??param["value"].D()));
    }
    bool exclusive=Uses(Doc,Id(target)).All(x=>Id(x)==id);
    string Local(string src)=>RuleGraph.Remap(src,ids);
    foreach(var t in inner.Where(n=>Op(n)!="param")){
      var copy=t.Copy();copy["id"]=ids[Id(t)];
      copy["x"]=copy["x"].D()+dx;copy["y"]=copy["y"].D()+dy;
      if(!exclusive)copy.AsObject().Remove("probe");
      RuleGraph.RewriteNode(copy,Local);inserted.Add(copy);
    }
    if(Nodes(Doc).Count()+inserted.Count-1>768){Hint?.Invoke("展开后超过规则集节点上限。");return [];}
    var outputs=RuleGraph.Outputs(target).ToDictionary(x=>id+(x.Id==RuleGraph.Main?"":"@"+x.Id),x=>Local(x.Wire));
    if(raw["probe"] is {} probe){
      var owner=inserted.FirstOrDefault(n=>Id(n)==outputs[id]);
      if(owner==null||owner["probe"]!=null){Hint?.Invoke("主结果已绑定对照步骤。请先解除调用节点上的对照步骤。");return [];}
      owner["probe"]=probe.Copy();
    }
    Book.Edit(()=>{
      g["nodes"].AsArray().Remove(raw);
      if(exclusive)foreach(var t in inner)t.AsObject().Remove("probe");
      RuleGraph.Rewrite(g,wire=>outputs.GetValueOrDefault(wire,wire));
      foreach(var n in inserted)g["nodes"].AsArray().Add(n);
    });
    return inserted.Select(Id).ToList();
  }
}
