namespace Rotation;

sealed record ModChoice(ModUse Link,GearPackage Replacement=null); // null means unmount

static class ModReferences {
  // Check stable input identifiers as well as the public Buff protocol. Two
  // blue ports with different engine units are not interchangeable.
  static IEnumerable<J> Walk(J node){
    if(node is Obj obj){
      yield return obj;
      foreach(var (_,child) in obj)
        if(child is Obj or Arr)foreach(var value in Walk(child))yield return value;
    }else if(node is Arr list)foreach(var child in list)
        if(child is Obj or Arr)foreach(var value in Walk(child))yield return value;
  }
  static IEnumerable<string> Ports(J group){
    foreach(var row in Walk(group?["spec"])){
      if(row["access"] is {} a)yield return "in "+a.ToJsonString();
      if(row["exports"] is Arr list)foreach(var p in list){
        var fields=new[]{"name","client","slot","unit","version","write","disabled"};
        yield return "out "+string.Join("|",fields.Select(k=>p[k].Str()));
      }
    }
  }
  internal static bool SamePorts(J old,J next)=>Ports(old).Order().SequenceEqual(Ports(next).Order());
  internal static void Compatible(J old,J next){
    if(old?["kind"].Str()!="modifier"||next?["kind"].Str()!="modifier")throw new InvalidDataException("请选择一个节点组。");
    foreach(var input in old["inputs"].AsArray()){
      var match=next["inputs"].AsArray().SingleOrDefault(p=>p["id"].Str()==input["id"].Str());
      if(match==null||match["unit"].Str()!=input["unit"].Str()||match["integer"].Yes()!=input["integer"].Yes()||
         !J.DeepEquals(match["choices"],input["choices"]))
        throw new InvalidDataException("公开输入「"+input["name"]+"」编号、单位或菜单类型不兼容。");
      if(match["min"]!=null&&input["value"].D()<match["min"].D()||match["max"]!=null&&input["value"].D()>match["max"].D())
        throw new InvalidDataException("公开输入「"+input["name"]+"」的当前值超出可用范围。");
    }
    if(!SamePorts(old,next))
      throw new InvalidDataException("公开效果端口、权限或跨修改器读写契约不一致。");
    if(old["modifiers"] is Arr children)foreach(var child in children){
      var other=(next["modifiers"] as Arr)?.FirstOrDefault(x=>x["mount"].Str()==child["mount"].Str()&&x["id"].Str()==child["id"].Str());
      if(other==null)throw new InvalidDataException("替换会丢失原子组的挂载或独立参数。");
      Compatible(child,other);
    }
  }
  internal static void Optional(J row,J container){
    string mount=row["mount"].Str();
    if(Walk(row).Any(o=>o["exports"] is Arr{Count:>0})||mount!=""&&Walk(container)
      .Any(o=>o["access"]?["host"].Str()==mount||o["exports"] is Arr set&&set.Any(x=>x["client"].Str()==mount)))
       throw new InvalidDataException("不能直接移除跨组读写所需的挂载 "+mount+"，请保留独立快照或先更改连线。");
  }
  // Derive the concrete position from the captured tree. Old packages may
  // legitimately have no mount alias, or the same group at several positions.
  static J Locate(J original,J copy,J node){
    if(node==original)return copy;
    if(node.Parent==null)throw new InvalidDataException("挂载已经移动，请刷新对象列表。");
    var parent=Locate(original,copy,node.Parent);
    return node.Parent is Arr list?parent[list.IndexOf(node)]:parent[node.GetPropertyName()];
  }
  internal static List<ModStorage.Update> Prepare(ModEntry target,IReadOnlyList<ModChoice> actions,J db){
    var result=new List<ModStorage.Update>();
    if(actions.Select(x=>x.Link.Value).Distinct().Count()!=actions.Count)throw new InvalidDataException("同一挂载只能处理一次。");
    foreach(var group in actions.GroupBy(x=>x.Link.Owner)){
      var owner=group.Key;
      if(!target.Registered||target.Kind!="modifier"||!owner.Equipment||!owner.Registered&&owner.State!=ModState.Draft)
        throw new InvalidDataException("只允许变更装备和节点组的可编辑挂载。");
      var content=owner.Data.Copy();
      var edits=group.Select(x=>(Item:x,Row:Locate(owner.Data,content,x.Link.Value))).ToList();
      foreach(var (choice,row) in edits){
        if(choice.Link.Key!=target.Key||!choice.Link.Mount||row["id"].Str()!=target.Id||row.Parent is not Arr siblings)
          throw new InvalidDataException("引用已改变。请刷新后再试。");
        var next=choice.Replacement;
        if(next==null){
          Optional(row,content);siblings.Remove(row);continue;
        }
        if(!next.Enabled||next.Graph.Kind!="modifier"||next.Gear.Id==target.Id)throw new InvalidDataException("替换目标无效或已被停用。");
        Compatible(row,next.Snapshot);
        if(Walk(next.Snapshot).Any(x=>x["kind"].Str()=="modifier"&&x["id"].Str()==target.Id))
          throw new InvalidDataException("替代组仍然依赖将被删除的节点组。");
        siblings[siblings.IndexOf(row)]=GearDefinition.Upgrade(row,next.Snapshot);
      }
      var gear=(owner.Registered?content["graph"]:content)["gear"];
      var sources=gear["sources"] as Obj??new Obj();
      foreach(var change in group){
        if(change.Replacement is not {} pkg)continue;
        var raw=J.Parse(Blueprint.Serialize(pkg.Graph));raw["gear"].AsObject().Remove("sources");
        sources[GearSources.Key(pkg.Snapshot)]=raw;
        foreach(var (name,child) in pkg.Gear.Sources.Pairs())sources[name]=child.Copy();
      }
      var used=GearSources.Walk(gear["modifiers"].AsArray()).Select(GearSources.Key).ToHashSet();
      foreach(var key in sources.Select(x=>x.Key).Where(k=>!used.Contains(k)).ToArray())sources.Remove(key);
      if(sources.Count==0)gear.AsObject().Remove("sources");else if(gear["sources"]==null)gear["sources"]=sources;
      if(owner.Registered){
        content["graph"]["gear"]["revision"]=checked(owner.Revision+1);
        var pkg=content.Deserialize<GearPackage>(GearDefinition.Options);
        pkg.Compile(db);
      }else{
        var d=Blueprint.Parse(content.ToJsonString());var model=d.Gear.Clone();
        if(!GearDefinition.ValidId(model.Id))model.Id=GearDefinition.NewId();
        model.Revision=Math.Max(1,model.Revision);model.Validate(d.Kind);
      }
      result.Add(new(owner,content));
    }
    return result;
  }
}
