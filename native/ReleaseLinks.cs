namespace Rotation;

// Rewrite typed references only. Public port names, display strings, formula
// nodes and mount aliases live in different namespaces from asset IDs.
static class ReleaseLinks {
  internal static string Fresh(string kind)=>kind switch{
    "actor"=>ActorLibrary.NewId(),"rules"=>RuleBook.ID("rules_"),"enemy"=>Blueprint.NewObjectId(),
    "weapon" or "set" or "modifier"=>GearDefinition.NewId(),
    "element" or "reaction" or "elementRules"=>ElementLibrary.NewId(kind),
    _=>throw new InvalidDataException("无法复制这种对象。")
  };
  internal static void Assign(ModEntry obj,ReleaseKey key){
    if(key.Kind!=obj.Kind)throw new InvalidDataException("对象类型不能在更新时改变。");
    var identity=obj.Equipment?obj.Source["gear"]:obj.Source;
    identity["id"]=key.Id;
    if(obj.Kind=="enemy"){
      obj.Data["revision"]=key.Revision;
      foreach(var part in RuleBook.List(obj.Source["enemy"],"mounts"))
        if(part["origin"].Str()==obj.Id){part["origin"]=key.Id;part["revision"]=key.Revision;}
    }else identity["revision"]=key.Revision;
  }
  static void Identity(J row,Released target){
    row["id"]=target.Key.Id;row["revision"]=target.Key.Revision;
    if(row["spec"]!=null)row["spec"]["id"]=target.Key.Id;
  }
  static bool Mounts(Arr groups,IReadOnlyDictionary<ReleaseKey,Released> map,Obj gear=null){
    if(groups==null)return false;
    bool changed=false;
    var remap=new List<(string Old,Released New)>();
    foreach(var row in GearSources.Walk(groups)){
      var key=new ReleaseKey("modifier",row);
      if(!map.TryGetValue(key,out var target)||target.Key==key)continue;
      remap.Add((GearSources.Key(row),target));Identity(row,target);changed=true;
    }
    if(changed&&gear?["sources"] is Obj sources){
      foreach(var (old,target) in remap.DistinctBy(x=>x.Old)){
        if(!sources.Remove(old))continue;
        var source=target.Item.Source.Copy();source["gear"].AsObject().Remove("sources");
        sources[GearSources.Key(target.Runtime)]=source;
      }
      // A parent may embed a private descendant's source in the same flat
      // table. Its internal rows still use their own original mount aliases.
      foreach(var (_,raw) in sources)if(raw["gear"]?["modifiers"] is Arr rows)Mounts(rows,map);
    }
    return changed;
  }
  static void Elements(ModEntry item,IReadOnlyDictionary<ReleaseKey,Released> map){
    var host=item.Kind==ElementLibrary.Set?item.Source:item.Data;
    var names=new Dictionary<string,string>();
    foreach(var el in RuleBook.List(host,"elements")){
      var key=new ReleaseKey("element",el);
      if(!map.TryGetValue(key,out var target)||key==target.Key)continue;
      names[key.Id]=target.Key.Id;Identity(el,target);
    }
    void Translate(J row,params string[] keys){
      foreach(string field in keys)if(names.TryGetValue(row[field].Str(),out string value))row[field]=value;
    }
    if(item.Kind=="reaction")Translate(item.Source,"aura","trigger","damage");
    if(item.Kind!=ElementLibrary.Set)return;
    foreach(var r in RuleBook.List(host,"reactions")){
      if(map.TryGetValue(new("reaction",r),out var target))Identity(r,target);
      Translate(r,"aura","trigger","damage");
    }
    foreach(var r in RuleBook.List(host,"routes"))Translate(r,"from","to");
  }
  internal static void Definition(ModEntry item,IReadOnlyDictionary<ReleaseKey,Released> map){
    if(item.Kind is "elementRules" or "reaction")Elements(item,map);
    foreach(var (_,graph) in ReleaseCodec.Graphs(item)){
      if(graph?["gear"] is not Obj gear)continue;
      if(item.Kind=="actor"&&map.TryGetValue(new("modifier",gear),out var mounted))Identity(gear,mounted);
      Mounts(gear["modifiers"] as Arr,map,gear);
    }
    if(item.Kind=="enemy")foreach(var part in RuleBook.List(item.Source["enemy"],"mounts")){
      var key=new ReleaseKey("enemy",part["origin"].Str(),part["revision"].I());
      if(map.TryGetValue(key,out var origin)){part["origin"]=origin.Key.Id;part["revision"]=origin.Key.Revision;}
    }
  }
  internal static J Example(J sample,IReadOnlyDictionary<ReleaseKey,Released> map,
      IReadOnlyDictionary<ReleaseKey,Released> originals,List<string> notes){
    if(sample==null)return null;
    var p=sample.Copy();
    foreach(var member in p["team"].AsArray()){
      if(member["avatar"] is {} avatar){
        var key=new ReleaseKey("actor",avatar);
        if(map.TryGetValue(key,out var target)&&target.Key!=key){
          member["id"]=target.Key.Id;Identity(avatar,target);
          foreach(var binding in RuleBook.List(p,"blueprints"))if(binding["who"].Str()==key.Id)binding["who"]=target.Key.Id;
        }
        foreach(var (_,rows) in avatar["traitGroups"].Pairs())Mounts(rows.AsArray(),map);
      }
      if(member["equipment"] is Obj equipment){
        foreach(var (id,obj) in equipment.ToList()){
          Mounts(obj["modifiers"] as Arr,map);
          var key=ReleaseKey.Read(obj);
          if(!map.TryGetValue(key,out var target)||key==target.Key)continue;
          Identity(obj,target);
          if(target.Key.Id==id)continue;
          if(equipment.ContainsKey(target.Key.Id))throw new InvalidDataException("装备副本编号与方案已有对象冲突。");
          equipment.Remove(id);equipment[target.Key.Id]=obj;
          if(member["weapon"].Str()==id)member["weapon"]=target.Key.Id;
          foreach(var piece in RuleBook.List(member,"pieces"))if(piece["set"].Str()==id)piece["set"]=target.Key.Id;
        }
      }
      foreach(var piece in RuleBook.List(member,"pieces"))Mounts(piece["modifiers"] as Arr,map);
    }
    foreach(var name in new[]{"rules","elementRules"}){
      if(p[name]?["package"]?["source"] is not {} source)continue;
      var key=new ReleaseKey(name,source);
      if(!map.TryGetValue(key,out var target)||target.Key==key)continue;
      if(!J.DeepEquals(originals[key].Item.Source,source)){
        notes.Add(key+" 示例所用规则与本包同编号修订的源图不同，保留示例快照。");continue;
      }
      p[name]["package"]=target.Runtime.Copy();
    }
    foreach(var enemy in new[]{p["enemyBlueprint"],EnemyLibrary.OverlayOf(p)}.Where(g=>g?["source"]!=null)){
      var key=new ReleaseKey("enemy",RuleBook.Id(enemy["source"]),enemy["revision"].I());
      if(map.TryGetValue(key,out var next)&&next.Key!=key){
        if(!J.DeepEquals(originals[key].Item.Source,enemy["source"])||
            !J.DeepEquals(originals[key].Item.Data["program"],enemy["program"]))
          notes.Add(key+" 示例所用敌人与本包同编号修订的源图或程序不同，保留示例快照。");
        else foreach(var field in new[]{"source","program","revision"})enemy[field]=next.Item.Data[field].Copy();
      }
    }
    return p;
  }
}
