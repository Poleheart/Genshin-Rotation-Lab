namespace Rotation;

// Generate the distributable sample library without opening a user profile.
// Only fresh output directories are accepted. Existing projects are never rewritten.
static class ReleaseExport {
  internal static async Task<int> Run(bool volumes) {
    var output=Path.Combine(Environment.CurrentDirectory,"content");
    if(Directory.Exists(output)||File.Exists(output))return 2;
    var scratch=Directory.CreateTempSubdirectory("RotationContent-");
    try {
      Home=scratch.FullName;
      Directory.CreateDirectory(output);
      var db=await Bridge("catalog");
      BattleColors.Initialize(db);
      foreach(var name in new[]{"mixed.release.json","sample.replay.json","native.replay.json"}) {
        var document=ReleaseCodec.ReadFile(Path.Combine(Root,"examples","08",name)).AsObject();
        var bundle=await ReleaseCodec.Open(Home,document,db);
        var proof=await ReleaseCodec.Proof(bundle.Plan);
        if(!J.DeepEquals(proof,bundle.Proof))
          throw new InvalidDataException(name+" 帧或伤害有变化，请先核对源示例。"+ReleaseCodec.Difference(bundle.Proof,proof));
        document["environment"]=ReleaseCodec.EnvironmentId();
        ReleaseCodec.Seal(document);
        var path=Path.Combine(output,name);
        File.WriteAllText(path,document.ToJsonString(Pretty));
        await ReleaseCodec.Open(Home,ReleaseCodec.ReadFile(path),db);
        Console.WriteLine(name+"  "+proof["frames"].AsArray().Count+" 帧  "+proof["hits"]+" 次命中");
      }
      if(volumes)await ExportLibrary(output,db);
      return 0;
    }catch(Exception error){
      Console.Error.WriteLine(error);
      return 1;
    }finally{scratch.Delete(true);}
  }

  static async Task ExportLibrary(string output,J db) {
    var source=new ModCatalog(Home,db["presets"][0].Copy(),db);
    var equipment=new GearLibrary(Path.Combine(Home,"equipment"),db);
    var entries=new List<ModEntry>();
    foreach(var item in source.Search("","Native").Where(e=>e.Nodes!=null).OrderBy(e=>e.Key,StringComparer.Ordinal)) {
      var recipe=item.Nodes;
      string text;
      if(recipe.Actor!=null)text=(await recipe.Actor()).ToJsonString(Pretty);
      else {
        var d=recipe.Equipment(item,db);
        text=equipment.Register(d,d.Gear,d.Name,d.Kind).Serialize();
      }
      var file=Path.Combine(Home,"entry-"+entries.Count+".json");
      File.WriteAllText(file,text);
      entries.Add(ReleaseCodec.Describe(Home,ReleaseCodec.ReadFile(file)) with {File=file});
    }
    if(entries.Count!=AtomicCatalog.All.Count)throw new InvalidDataException("内置对象清单不完整。");
    var groups=ReleaseVolume.Divide(entries);
    Console.WriteLine(entries.Count+" 个对象，正在发布 "+groups.Count+" 卷。");
    var target=Path.Combine(Home,"library");
    var zip=await ReleaseVolume.Write(Path.Combine(output,"all-mods.zip"),new ModCatalog(target),groups,null,db);
    var incoming=await zip.Load(-1,target,db);
    if(incoming.Assets.Count<entries.Count||incoming.Notes.Any(n=>n.StartsWith("发布环境不同")))
      throw new InvalidDataException("节点库与构建环境不一致。");
    using var writer=new StreamWriter(Path.Combine(output,"all-mods.csv"),false,new UTF8Encoding(true));
    static string Field(object value)=>"\""+value.ToString().Replace("\"","\"\"")+"\"";
    writer.WriteLine("分卷,类型,名称,分卷范围,直接依赖数,修订,固定编号");
    for(int i=0;i<groups.Count;i++)foreach(var item in groups[i]){
      var row=incoming.Document["assets"].AsArray().First(x=>ReleaseKey.Read(x)==new ReleaseKey(item));
      object[] fields=[i+1,item.Type,item.Name,zip.Parts[i]["label"].Str(),row["dependencies"].AsArray().Count,item.Revision,item.Id];
      writer.WriteLine(string.Join(",",fields.Select(Field)));
    }
  }
}
