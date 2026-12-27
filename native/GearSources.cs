namespace Rotation;

// Embedded definitions are keyed by revision. A source may be unavailable for
// old plans, but the numeric snapshot remains executable in that case.
static class GearSources {
  internal static string Key(J group)=>group["id"].Str()+"@"+group["revision"].I();
  internal static IEnumerable<J> Walk(Arr groups){
    foreach(var group in groups){
      yield return group;
      if(group["modifiers"] is Arr children)foreach(var child in Walk(children))yield return child;
    }
  }
  internal static void Embed(GearDefinition owner,GearPackage source){
    owner.Sources??=new Obj();
    var graph=Blueprint.CopyGraph(source.Graph);
    if(graph.Gear.Sources!=null)foreach(var (key,child) in graph.Gear.Sources){
      if(!owner.Sources.ContainsKey(key))owner.Sources[key]=child.Copy();
    }
    graph.Gear.Sources=null;
    owner.Sources[Key(source.Snapshot)]=J.Parse(Blueprint.Serialize(graph));
  }
  internal static GearPackage Resolve(GearDefinition owner,J group,GearLibrary lib,ModCatalog catalog=null){
    var key=Key(group);
    if(owner?.Sources?[key] is {} raw){
      var g=Blueprint.Parse(raw.ToJsonString());
      if(g.Kind!="modifier"||g.Gear==null||g.Gear.Id!=group["id"].Str()||g.Gear.Revision!=group["revision"].I())
        throw new InvalidDataException("内嵌源图与挂载的编号或修订不匹配。");
      var source=new GearPackage{Graph=g};source.Compile();
      return source;
    }
    var latest=lib.Find(group["id"].Str());
    if(latest!=null&&latest.Graph.Kind=="modifier"&&latest.Gear.Revision==group["revision"].I())return latest;
    var previous=catalog?.Find("modifier",group["id"].Str(),group["revision"].I());
    return previous==null?null:lib.Read(previous.File);
  }
  internal static void Collect(GearDefinition owner,GearLibrary lib,ModCatalog catalog){
    var used=new HashSet<string>();
    foreach(var row in Walk(owner.Modifiers)){
      string key=Key(row);
      if(!used.Add(key)||owner.Sources?.ContainsKey(key)==true)continue;
      if(Resolve(owner,row,lib,catalog) is {} source)Embed(owner,source);
    }
    if(owner.Sources==null)return;
    foreach(var name in owner.Sources.Select(x=>x.Key).Where(x=>!used.Contains(x)).ToArray())owner.Sources.Remove(name);
    if(owner.Sources.Count==0)owner.Sources=null;
  }
  internal static GearPackage Private(BlueprintDoc draft,J db){
    var copy=Blueprint.CopyGraph(draft);
    copy.Id=Blueprint.NewObjectId();copy.Kind="modifier";copy.Gear??=new();
    copy.Gear.Id=GearDefinition.NewId();copy.Gear.Revision=1;
    var group=new GearPackage{Graph=copy};group.Compile(db);return group;
  }
}
