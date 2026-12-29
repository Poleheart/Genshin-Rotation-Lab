namespace Rotation;

// Source migrations operate on copies only. Frozen plans deliberately do not
// enter this path: their executable programs and chosen parameters are facts.
static partial class ReleaseCodec {
  internal static J MigrateGraph(J raw,List<string> report,string path){
    var graph=Blueprint.Parse(raw.ToJsonString());
    bool changed=false;
    if(graph.Version==1||graph.Nodes.Any(n=>StackBindings.Uses(n)&&!string.IsNullOrEmpty(n.Stack))){
      var legacy=new StackBindings(graph);
      if(legacy.Missing.Count!=0)throw new InvalidDataException(path+" 待修复的叠层引用（缺少或不唯一） "+
        string.Join("、",legacy.Missing.Select(pair=>pair.Key+" → "+pair.Value)));
      StackBindings.ImportLegacy(graph);
      report.Add(path+" 源图 v"+raw["version"]+" → v2，按原图唯一键绑定 "+legacy.Targets.Count+" 项");
      foreach(var (node,target) in legacy.Targets)report.Add(path+" / "+node+" → "+target.Id);
      changed=true;
    }
    if(StrikeMigration.Has(graph)){
      var migration=StrikeMigration.Preview(graph);
      if(!migration.Ready)throw new InvalidDataException(path+" 攻击迁移冲突 "+string.Join("、",migration.Conflicts));
      graph=migration.Copy;changed=true;
      report.AddRange(migration.Report.Select(s=>path+" / "+s));
    }
    if(ModifierMigration.Count(graph)>0){
      var implicitEffects=BlueprintTemplates.Permanent(graph).Select(n=>n.Id).ToHashSet();
      var migration=ModifierMigration.Preview(graph);
      if(migration.Errors.Count>0)throw new InvalidDataException(path+" 修正迁移冲突 "+string.Join("、",migration.Errors));
      report.AddRange(migration.Keep.Select(s=>path+" 保留兼容节点 · "+s));
      if(migration.Ready){
        graph=migration.Copy;changed=true;
        foreach(var entry in graph.Nodes.Where(n=>n.Type=="event"&&n.Event=="equip"))
          foreach(var link in graph.Links.Where(l=>l.From.Node==entry.Id&&implicitEffects.Contains(l.To.Node)))
            report.Add(path+" / "+link.To.Node+" 旧常驻效果 → 装备生效入口 "+entry.Id);
        foreach(var m in migration.Changes)report.Add(path+" / "+m.Graph+" / "+m.Node+" → "+m.Definition+"  "+m.Label+" · "+m.Step);
      }
    }
    return changed?J.Parse(Blueprint.Serialize(graph)):raw.Copy();
  }
  static async Task<ReleaseBundle> Legacy(string home,J original,J db){
    var notes=new List<string>{"旧文件已在副本上适配，保留原件。"};
    var data=original.Copy();
    if(data?["team"] is Arr&&data["version"].Str()=="1"){
      if(data["enemyBlueprint"]?["source"]!=null)EnemyLibrary.Unpack(data["enemyBlueprint"]);
      if(EnemyLibrary.OverlayOf(data) is {} act)EnemyLibrary.Unpack(act);
      var example=await Example(data,true);
      notes.Add("旧方案按计算快照只读回放。对照值是本次试算生成的。");
      return new(BundleDocument(new(),[],example,notes,true),new(),notes){Original=original.Copy()};
    }
    bool regenerate=false;
    switch(data?["format"].Str()){
      case Blueprint.Format:
        var graph=MigrateGraph(data,notes,RuleBook.Title(data));
        var doc=Blueprint.Parse(graph.ToJsonString());
        if(doc.Kind=="enemy")data=EnemyLibrary.Package(doc);
        else if(doc.Kind is "modifier" or "weapon" or "set"){
          doc.Gear??=new();
          if(doc.Gear.Id=="")doc.Gear.Id=GearDefinition.NewId();
          if(doc.Gear.Revision==0)doc.Gear.Revision=1;
          data=J.Parse(new GearPackage{Graph=doc}.Serialize());
        }else if(doc.Kind is "skill" or "character" or "formula"){
          // These have no independent registration slot.
          var id=Blueprint.NewObjectId();graph["id"]=id;
          string file=Path.Combine(home,"blueprints",id+".json");
          var drafts=new ReleaseBundle(null,new(),notes){Original=original.Copy()};
          drafts.Drafts.Add(ModCatalog.Read("blueprints",file,graph));
          notes.Add("独立技能或公式保存为可编辑草稿，在对应对象中挂载后再发布。");
          return drafts;
        }else throw new InvalidDataException("未识别的旧蓝图类型。");
        break;
      case Equipment:
        data["graph"]=MigrateGraph(data["graph"],notes,RuleBook.Title(data["graph"]));break;
      case ActorLibrary.Format:
        foreach(var (slot,raw) in data["sources"].Pairs().ToList())data["sources"][slot]=MigrateGraph(raw,notes,slot);
        break;
      case EnemyLibrary.Format:break;
      case Rules:
        data=new Obj{["source"]=data};regenerate=true;break;
      case ElementLibrary.SetFormat:
        data=ElementLibrary.Wrap(ElementLibrary.Set,data);regenerate=true;break;
      case ElementLibrary.Format:
        regenerate=data["kind"].Str()==ElementLibrary.Set&&data["hash"]==null&&data["code"]==null;break;
      case "" when (data["source"]?["format"].Str()==ElementLibrary.SetFormat):
        data["kind"]=ElementLibrary.Set;data["format"]=ElementLibrary.Format;data["version"]=1;data["elements"]??=new Arr();break;
      case "" when (data["source"]?["format"].Str()==Rules):break;
      default:throw new InvalidDataException("请选择发布包、旧方案、角色、装备、节点组、怪物、元素或规则文件。");
    }
    var converted=await Compile(home,data,db,regenerate);
    // Portable legacy packages cannot silently acquire an unrelated graph
    // from the recipient. In particular old compiled mounts stay read-only.
    var empty=new ModCatalog(Path.Combine(home,"mod-storage","staging-"+Guid.NewGuid().ToString("N")));
    var bundle=await Build(empty,[converted.Item],null,false,db);
    bundle.Original=original.Copy();bundle.Notes.AddRange(notes);
    return bundle;
  }
}
