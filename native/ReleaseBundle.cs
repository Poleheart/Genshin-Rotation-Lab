namespace Rotation;

sealed record ReleaseEdge(ReleaseKey Key,J Definition,J Embedded,string Location,bool Mount=false);
sealed record ReleaseBundle(J Document,Dictionary<ReleaseKey,Released> Assets,List<string> Notes) {
  internal J Original;
  internal ReleaseActorCache VerifiedActors;
  internal readonly List<ModEntry> Drafts=[];
  internal J Plan=>Document?["example"]?["plan"];
  internal J Proof=>Document?["example"]?["proof"];
  internal bool Replay=>Document?["mode"].Str()=="replay";
}

static partial class ReleaseCodec {
  internal static IEnumerable<(string Path,J Graph)> Graphs(ModEntry entry){
    if(entry.Equipment)yield return (entry.Name,entry.Source);
    if(entry.Kind=="actor")foreach(var (slot,graph) in entry.Data["sources"].Pairs())yield return (entry.Name+" / "+slot,graph);
    if(entry.Kind=="enemy")yield return (entry.Name,entry.Source);
  }
  internal static IEnumerable<ReleaseEdge> Edges(ModEntry entry){
    foreach(var (path,graph) in Graphs(entry)){
      var gear=graph?["gear"];
      if(gear?["modifiers"] is not Arr groups)continue;
      foreach(var row in GearSources.Walk(groups)){
        var group=gear["sources"]?[GearSources.Key(row)];
        var key=new ReleaseKey("modifier",row);
        string location=path+" / "+row["name"]+" ["+row["mount"]+"]";
        J embedded=null;
        if(group!=null){
          if(group["kind"].Str()!="modifier"||new ReleaseKey("modifier",group["gear"])!=key)
            throw new InvalidDataException(location+" 内嵌源图的编号或修订不符。");
          embedded=new Obj{["format"]=Equipment,["version"]=1,["enabled"]=true,["graph"]=group.Copy()};
          // Sources on disk are flat. Restore just the descendants of this
          // group, never all of the parent's siblings.
          if(group["gear"]?["modifiers"] is Arr children){
            var sources=new Obj();
            foreach(var child in GearSources.Walk(children)){
              var k=GearSources.Key(child);
              if(gear["sources"]?[k] is {} def)sources[k]=def.Copy();
            }
            if(sources.Count>0)embedded["graph"]["gear"]["sources"]=sources;
          }
        }
        yield return new(key,row,embedded,location,true);
      }
    }
    if(entry.Kind==ElementLibrary.Set){
      var elements=RuleBook.List(entry.Source,"elements");
      foreach(var el in elements)yield return new(new("element",el),el,ElementLibrary.Wrap("element",el),entry.Name+" / 元素 "+el["name"]);
      foreach(var reaction in RuleBook.List(entry.Source,"reactions")){
        var ids=ElementLibrary.Uses(reaction).ToHashSet();
        yield return new(new("reaction",reaction),reaction,ElementLibrary.Wrap("reaction",reaction,elements.Where(e=>ids.Contains(RuleBook.Id(e)))),
          entry.Name+" / 反应 "+reaction["name"]);
      }
    }else if(entry.Kind=="reaction"){
      foreach(string id in ElementLibrary.Uses(entry.Source).Where(id=>!ElementLibrary.Builtins.ContainsKey(id))){
        var el=RuleBook.Find(entry.Data,"elements",id)??throw new InvalidDataException(entry.Name+" 缺少元素依赖 "+id);
        yield return new(new("element",el),el,ElementLibrary.Wrap("element",el),entry.Name+" / 元素 "+id);
      }
    }
  }
  internal static void Seal(Obj document){
    document.Remove("sha256");document["sha256"]=Digest(document);
  }
  internal static void VerifySeal(J document){
    string expected=document["sha256"].Str();
    if(expected!=Digest(document,true))throw new InvalidDataException("文件内容摘要不匹配，文件可能不完整或已改变。");
  }
  static Arr Requirements()=>new(Capabilities.Select(c=>(J)c).ToArray());
  static Obj Locked(Released asset){
    var item=asset.Key.Describe();
    item["sha256"]=Digest(asset.Item.Data);
    item["runtimeSha256"]=Digest(asset.Runtime);
    item["minimum"]=asset.Item.Kind switch{"rules"=>"rules-v1","element" or "elementRules" or "reaction"=>"elements-v1",_=>"blueprint-ir-v1"};
    return item;
  }
  static Arr Dependencies(ModEntry parent,IReadOnlyDictionary<ReleaseKey,Released> assets,List<string> notes){
    var rows=new Arr();
    foreach(var edge in Edges(parent)){
      Obj dep;
      if(assets.TryGetValue(edge.Key,out var child)){
        if(edge.Mount){
          if(!J.DeepEquals(edge.Definition["spec"],child.Runtime["spec"]))
            throw new InvalidDataException(edge.Location+" 同一编号和修订的程序不同，请拆分副本。");
        }else if(!J.DeepEquals(edge.Definition,child.Item.Source))
          throw new InvalidDataException(edge.Location+" 包含同编号但内容不同的元素或反应。");
        dep=Locked(child);
      }else{
        if(!edge.Mount||edge.Embedded!=null)throw new InvalidDataException(edge.Location+" 缺少锁定依赖 "+edge.Key);
        dep=edge.Key.Describe();dep["snapshotOnly"]=true;
        dep["runtimeSha256"]=Digest(edge.Definition);
        notes.Add(edge.Location+" 缺少对应源图，仅保留内嵌计算快照 "+edge.Key);
      }
      dep["at"]=edge.Location;
      rows.Add(dep);
    }
    return rows;
  }
  static Obj BundleDocument(Dictionary<ReleaseKey,Released> assets,IEnumerable<ReleaseKey> roots,J example,List<string> notes,bool replay){
    var rows=new Arr();
    foreach(var asset in assets.Values.OrderBy(x=>x.Key.ToString(),StringComparer.Ordinal)){
      var row=Locked(asset);
      row["name"]=asset.Item.Name;
      row["definition"]=asset.Item.Data.Copy();row["runtime"]=asset.Runtime.Copy();
      row["dependencies"]=Dependencies(asset.Item,assets,notes);
      rows.Add(row);
    }
    var doc=new Obj{["format"]=Format,["version"]=1,["mode"]=replay?"replay":"editable",
      ["requires"]=Requirements(),["environment"]=EnvironmentId(),
      ["roots"]=new Arr(roots.Distinct().Select(k=>(J)k.Describe()).ToArray()),
      ["assets"]=rows,["example"]=example,["notes"]=new Arr(notes.Distinct().Select(v=>(J)v).ToArray())};
    Seal(doc);return doc;
  }
  internal static async Task<ReleaseBundle> Build(ModCatalog catalog,IEnumerable<ModEntry> selected,J plan,bool replay,J db,IProgress<string> progress=null){
    var roots=replay?[]:selected.DistinctBy(x=>new ReleaseKey(x)).ToList();
    if(roots.Count==0&&plan==null)throw new InvalidDataException(replay?"仅回放包需要一份可试算的方案。":"请选择要发布的对象或附上示例排轴。");
    var assets=new Dictionary<ReleaseKey,Released>();var notes=new List<string>();
    var waiting=new Queue<J>();
    foreach(var entry in roots){
      if(!entry.Registered&&entry.State!=ModState.History)throw new InvalidDataException("仅能发布已注册或历史修订。");
      waiting.Enqueue(Portable(entry));
    }
    while(waiting.TryDequeue(out var body)){
      var item=Describe(catalog.Folder,body);var key=new ReleaseKey(item);
      if(assets.ContainsKey(key))continue;
      if(assets.Count>=MaxObjects)throw new InvalidDataException("一次最多发布 "+MaxObjects+" 个对象。");
      progress?.Report("核对 "+(assets.Count+1)+"   "+item.Type+" · "+item.Name);
      var asset=await Compile(catalog.Folder,body,db);
      assets.Add(key,asset);
      foreach(var edge in Edges(item)){
        if(assets.ContainsKey(edge.Key))continue;
        var dep=edge.Embedded;
        if(dep==null&&catalog.Find(edge.Key.Kind,edge.Key.Id,edge.Key.Revision) is {} installed)
          dep=Portable(installed);
        if(dep!=null)waiting.Enqueue(dep);
      }
    }
    ValidateClosure(assets,roots.Select(x=>new ReleaseKey(x)));
    if(plan!=null)progress?.Report("正在固定种子，生成逐帧对照…");
    var example=plan==null?null:await Example(plan,replay);
    var document=BundleDocument(assets,roots.Select(x=>new ReleaseKey(x)),example,notes,replay);
    return new(document,assets,notes);
  }
  internal static List<ReleaseKey> ValidateClosure(IReadOnlyDictionary<ReleaseKey,Released> assets,IEnumerable<ReleaseKey> roots){
    var visiting=new HashSet<ReleaseKey>();var visited=new HashSet<ReleaseKey>();
    var order=new List<ReleaseKey>();
    void Visit(ReleaseKey key){
      if(visited.Contains(key))return;
      if(!assets.TryGetValue(key,out var item))throw new InvalidDataException("找不到清单中的对象 "+key);
      if(!visiting.Add(key)||visiting.Count>32)throw new InvalidDataException("依赖循环或嵌套过深 "+key);
      foreach(var edge in Edges(item.Item))if(edge.Embedded!=null||!edge.Mount||assets.ContainsKey(edge.Key))Visit(edge.Key);
      visiting.Remove(key);visited.Add(key);order.Add(key);
    }
    foreach(var root in roots)Visit(root);
    if(visited.Count!=assets.Count)throw new InvalidDataException("发布包中存在未被清单引用的额外对象。");
    return order;
  }
}
