namespace Rotation;

// Storage in sources is keyed by action entry. Edits move the action, its
// attached source and its cross-slot references together in one transaction.
static class ActorLayout {
  internal static IEnumerable<string> PassiveKeys(J pkg)=>pkg["actor"]?["traitSlots"] is Arr slots
    ?slots.Select(x=>x["id"].Str()):ActorLibrary.Passives;
  internal static bool IsTrait(J pkg,string slot)=>PassiveKeys(pkg).Contains(slot);
  internal static J Definition(J pkg,string slot)=>(pkg["actor"]?["traitSlots"] as Arr)?.FirstOrDefault(x=>x["id"].Str()==slot);
  internal static string Label(J pkg,string slot){
    if(Definition(pkg,slot) is not {} row)return ActorLibrary.SlotName(slot);
    return (row["cons"].I()>0?row["cons"]+" 命":row["ascension"].I()==0?"常驻":"突破 "+row["ascension"]+" 阶")+" · "+row["name"];
  }
  static J Row(string id,string name,int asc=0)=>new Obj{
    ["id"]=id,["name"]=name,["ascension"]=asc,["cons"]=id.StartsWith('c')?id[1]-'0':0};
  internal static Arr Traits(J pkg){
    var a=pkg["actor"];
    if(a["traitSlots"] is Arr rows)return rows;
    if(a["traitSlots"]!=null)throw new InvalidDataException("天赋与命之座的列表格式无效。");
    var data=new Arr();
    // Keep the pre-existing runtime subscription order.
    foreach(var slot in new[]{"innate","a1","a4","c1","c2","c3","c4","c5","c6"}){
      string name=pkg["sources"][slot]?["name"].Str()??"";
      if(name=="")name=slot switch{"innate"=>"常驻天赋","a1"=>"固有天赋一","a4"=>"固有天赋二",_=>"第 "+slot[^1]+" 命"};
      data.Add(Row(slot,name,slot=="a1"?1:slot=="a4"?4:0));
    }
    a["traitSlots"]=data;return data;
  }
  internal static string AddPassive(J pkg,int asc=0){
    string id="p"+Guid.NewGuid().ToString("N")[..12];
    Traits(pkg).Add(Row(id,"新固有天赋",asc));return id;
  }
  internal static string AddCons(J pkg,int level){
    string key="c"+level;
    if(level is <1 or >6||IsTrait(pkg,key))throw new InvalidDataException("该命之座层级已定义，请选择空缺层。");
    Traits(pkg).Add(Row(key,"第 "+level+" 命"));return key;
  }
  internal static void RemoveTrait(J pkg,string slot){
    var entry=Traits(pkg).FirstOrDefault(x=>x["id"].Str()==slot)??throw new InvalidDataException("该天赋或命座不存在。");
    var refs=UsedBy(pkg,slot);
    if(refs.Count>0)throw new InvalidDataException("请先解除以下读写引用  "+string.Join("、",refs));
    entry.Parent.AsArray().Remove(entry);
    ActorLibrary.Bind(pkg,slot,null);
  }
  internal static void MoveCons(J pkg,string old,int level){
    if(level is <1 or >6||old is not {Length:2}||!old.StartsWith('c'))throw new InvalidDataException("请指定 1 到 6 命。");
    var row=Definition(pkg,old)??throw new InvalidDataException("请先选择命之座。");
    string key="c"+level;if(key==old)return;
    if(IsTrait(pkg,key))throw new InvalidDataException("该层已有定义，请先选择空缺层。");
    var sources=pkg["sources"].AsObject();
    if(sources[old]!=null){sources[key]=sources[old].Copy();sources.Remove(old);}
    foreach(var (_,source) in sources)Rewrite(source,new(){{old,key}});
    if(row["name"].Str()=="第 "+old[1]+" 命")row["name"]="第 "+level+" 命";
    row["cons"]=level;row["id"]=key;Sync(pkg);
  }
  static IEnumerable<J> Each(J data){
    if(data is Obj obj){
      yield return obj;
      foreach(var (_,child) in obj)
        if(child is Arr or Obj)foreach(var row in Each(child))yield return row;
    }else if(data is Arr list)foreach(var child in list)
       if(child is Arr or Obj)foreach(var row in Each(child))yield return row;
  }
  internal static List<string> UsedBy(J pkg,string slot){
    return pkg["sources"].Pairs().Where(x=>x.Key!=slot&&Each(x.Value).Any(o=>o["host"].Str()=="skill."+slot))
      .Select(x=>Label(pkg,x.Key)).ToList();
  }
  static void Rewrite(J graph,Dictionary<string,string> map){
    foreach(var o in Each(graph)){
      if(o["host"] is not JsonValue value||!value.Str().StartsWith("skill.",StringComparison.Ordinal))continue;
      string old=value.Str()[6..];
      if(map.TryGetValue(old,out string updated)&&old!=updated)o["host"]="skill."+updated;
    }
  }
  static void Sync(J pkg)=>pkg["bindings"]=new Arr(pkg["sources"].Pairs().Select(kv=>(J)kv.Key).ToArray());
  static J FreshNormal(J actor,int n)=>new Obj{
    ["name"]="普通攻击·第"+n+"段",["frames"]=30,["hit"]=10,["ratio"]=70+10*n,["growth"]=5,
    ["element"]=actor["el"].Str(),["units"]=1,["cd"]=0,["recovery"]=0};
  internal static void Resize(J pkg,int count){
    int old=pkg["actor"]["normals"].I();
    Reorder(pkg,Enumerable.Range(1,count).Select(i=>i<=old?i:0).ToList());
  }
  internal static void Reorder(J pkg,IReadOnlyList<int> from){
    var actor=pkg["actor"];int n=actor["normals"].I();
    if(actor["base"].Str()!=""||from.Count is <1 or >6||from.Any(i=>i<0||i>n))
      throw new InvalidDataException("独立角色可保留 1 到 6 段普攻。");
    var prev=actor["moves"];var raw=pkg["sources"].AsObject();
    var moves=prev.Copy().AsObject();var sources=raw.Copy().AsObject();
    var map=new Dictionary<string,string>();
    for(int i=1;i<=6;i++){moves.Remove("attack"+i);sources.Remove("attack"+i);}
    for(int i=0;i<from.Count;i++){
      if(from[i]!=0)map.TryAdd("attack"+from[i],"attack"+(i+1));
    }
    for(int i=1;i<=n;i++){
      var slot="attack"+i;
      if(map.ContainsKey(slot))continue;
      var refs=raw.Where(kv=>(!kv.Key.StartsWith("attack")||map.ContainsKey(kv.Key))&&Each(kv.Value).Any(o=>o["host"].Str()=="skill."+slot)).ToList();
      if(refs.Count>0)throw new InvalidDataException("第 "+i+" 段被 "+string.Join("、",refs.Select(x=>Label(pkg,x.Key)))+" 引用，请先解除读写。");
    }
    var ids=new Arr();var seen=new HashSet<int>();
    for(int i=0;i<from.Count;i++){
      int prior=from[i];string key="attack"+(i+1),old="attack"+prior;
      bool duplicate=prior!=0&&!seen.Add(prior);
      string stable=duplicate||prior==0?"":(pkg["normalIds"] as Arr)?.At(prior-1).Str()??"";
      ids.Add(stable==""?"segment_"+Guid.NewGuid().ToString("N")[..12]:stable);
      var move=prior==0?FreshNormal(actor,i+1):prev[old].Copy();
      if(move["name"].Str()=="普通攻击·第"+prior+"段")move["name"]="普通攻击·第"+(i+1)+"段";
      else if(duplicate){var name=move["name"].Str();move["name"]=name[..Math.Min(53,name.Length)]+" · 副本";}
      moves[key]=move;
      if(prior==0||raw[old]==null)continue;
      var graph=raw[old].Copy();
      if(duplicate)graph["id"]=Blueprint.NewObjectId();
      sources[key]=graph;
    }
    foreach(var (_,source) in sources)Rewrite(source,map);
    actor["moves"]=moves;actor["normals"]=from.Count;
    pkg["normalIds"]=ids;pkg["sources"]=sources;Sync(pkg);
  }
}
