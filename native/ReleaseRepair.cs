namespace Rotation;

// The placeholders work on JSON, before deserialization can discard any
// fields that a newer editor added. They are never passed to the engine.
sealed record ReleasePlaceholder(string Path,string Type,J Node,List<string> Wires);
sealed class ReleaseRepair(J original,List<ReleasePlaceholder> nodes):Exception("含有不受支持的节点，请检查待修复入口。"){
  internal readonly J Original=original;
  internal readonly List<ReleasePlaceholder> Nodes=nodes;
  internal readonly List<string> Blocked=[];
  internal int Volume=-1;
  internal Obj Remaining;
  static bool Known(J graph,string op){
    if(graph["version"].I()==1)return Blueprint.LegacyTypes.Contains(op);
    return Blueprint.Types.Contains(op)||graph["kind"].Str()=="enemy"&&EnemyGraph.Parts.ContainsKey(op);
  }
  static void Inspect(J raw,string path,List<ReleasePlaceholder> missing){
    if(raw is Arr list){
      foreach(var item in list)Inspect(item,path,missing);
      return;
    }
    if(raw is not Obj obj)return;
    bool graph=obj["format"].Str()==Blueprint.Format;
    if(graph){
      if(obj["name"].Str() is string name&&name!=""&&!path.EndsWith(" · "+name,StringComparison.Ordinal))path+=" / "+name;
      if(obj["nodes"] is Arr nodes)foreach(var n in nodes){
        var type=n["type"].Str();
        if(Known(obj,type))continue;
        var wires=new List<string>();var id=n["id"].Str();
        if(obj["links"] is Arr links)foreach(var link in links){
          var a=link["from"];var b=link["to"];
          if(a?["node"].Str()==id||b?["node"].Str()==id)
            wires.Add(a?["node"]+"."+a?["port"]+"   →   "+b?["node"]+"."+b?["port"]);
        }
        missing.Add(new(path,type,n,wires));
      }
    }
    if(obj["format"].Str()==ReleaseCodec.Rules)foreach(var group in RuleBook.List(obj,"groups")){
      var nodes=RuleBook.List(group,"nodes");
      foreach(var n in nodes){
        var op=RuleBook.Op(n);if(FormulaNames.Ops.ContainsKey(op))continue;
        var id=RuleBook.Id(n);var wires=new List<string>();
        foreach(var node in nodes)foreach(var edge in RuleGraph.Edges(node)){
          if(RuleBook.Id(node)==id||RuleGraph.Base(edge.Source)==id)
            wires.Add(edge.Source+"   →   "+RuleBook.Id(node)+"."+edge.Port);
        }
        foreach(var output in RuleGraph.Outputs(group))if(RuleGraph.Base(output.Wire)==id)wires.Add(output.Wire+"   →   "+output.Label);
        missing.Add(new(path+" / "+group["name"],op,n,wires));
      }
    }
    foreach(var (key,value) in obj){
      if(value is not (Obj or Arr)||key is "spec" or "runtime" or "program" or "links")continue;
      Inspect(value,path,missing);
    }
  }

  // Rebuild a fresh candidate with only independently usable, reachable
  // roots. The normal version, lock, compile and conflict checks run AGAIN
  // before a user can confirm this subset. Never inherit an unverified plan.
  internal static ReleaseRepair Check(J raw){
    var errors=new List<ReleasePlaceholder>();
    var repair=new ReleaseRepair(raw,errors);
    if(raw["format"].Str()!=ReleaseCodec.Format){
      Inspect(raw,"旧文件",errors);
      return errors.Count==0?null:repair;
    }
    var rows=raw["assets"].AsArray();
    var blocked=new HashSet<ReleaseKey>();
    foreach(var row in rows){
      int before=errors.Count;
      Inspect(row["definition"],ModCatalog.Label(row["kind"].Str())+" · "+row["name"],errors);
      if(errors.Count!=before)blocked.Add(ReleaseKey.Read(row));
    }
    if(errors.Count==0)return null;
    var entries=rows.ToDictionary(ReleaseKey.Read);
    var children=new Dictionary<ReleaseKey,List<ReleaseKey>>();
    var parents=new Dictionary<ReleaseKey,List<ReleaseKey>>();
    foreach(var (id,row) in entries){
      if(ReleaseCodec.Digest(row["definition"])!=row["sha256"].Str()||
         ReleaseCodec.Digest(row["runtime"])!=row["runtimeSha256"].Str())
        throw new InvalidDataException(id+" 的源图或运行快照摘要不匹配。");
      var deps=children[id]=[];
      foreach(var dep in row["dependencies"].AsArray()){
        if(dep["snapshotOnly"].Yes())continue;
        var child=ReleaseKey.Read(dep);
        if(!entries.ContainsKey(child))throw new InvalidDataException("找不到清单中的依赖 "+child);
        deps.Add(child);
        if(!parents.TryGetValue(child,out var parent))parents[child]=parent=[];
        parent.Add(id);
      }
    }
    var frontier=new Queue<ReleaseKey>(blocked);
    while(frontier.TryDequeue(out var id)){
      repair.Blocked.Add(entries[id]["name"]+"   ·   "+id);
      if(parents.TryGetValue(id,out var refs))foreach(var parent in refs)if(blocked.Add(parent))frontier.Enqueue(parent);
    }
    var roots=raw["roots"].AsArray().Select(ReleaseKey.Read).Where(id=>!blocked.Contains(id)).ToList();
    if(roots.Count==0)return repair;
    var keep=new HashSet<ReleaseKey>();frontier=new(roots);
    while(frontier.TryDequeue(out var id)){
      if(!keep.Add(id))continue;
      if(!children.TryGetValue(id,out var deps))throw new InvalidDataException("找不到清单中的对象 "+id);
      foreach(var child in deps)frontier.Enqueue(child);
    }
    var doc=new Obj();
    foreach(var name in new[]{"format","version","mode","environment","requires"})doc[name]=raw[name]?.Copy();
    doc["roots"]=new Arr(roots.Select(x=>(J)x.Describe()).ToArray());
    doc["assets"]=new Arr(rows.Where(x=>keep.Contains(ReleaseKey.Read(x))).Select(x=>x.Copy()).ToArray());
    doc["notes"]=new Arr("部分导入。未载入原包示例。原包摘要 "+raw["sha256"]);
    foreach(var line in repair.Blocked)doc["notes"].AsArray().Add("已隔离 "+line);
    ReleaseCodec.Seal(doc);
    repair.Remaining=doc;return repair;
  }
}
