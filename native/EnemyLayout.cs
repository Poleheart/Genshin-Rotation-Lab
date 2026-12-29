namespace Rotation;

// Enemy groups are memberships over real graph node IDs. The editor, the IR
// source map and the replay all use the same IDs. No runtime file lookup.
sealed class EnemyMount {
  public string Id {get;set;}="eg_"+Guid.NewGuid().ToString("N")[..12];
  public string Name {get;set;}="";
  public string Origin {get;set;}
  public int Revision {get;set;}
  public bool Enabled {get;set;}=true;
  public List<string> Members {get;set;}=[];
}

sealed class EnemyLayout {
  public string Tags {get;set;}="";
  public Obj Environment {get;set;}
  public List<EnemyMount> Mounts {get;set;}=[];
  internal static readonly (string Key,string Name,double Default,double Min,double Max,bool Whole)[] Fields=[
    ("enemy","等级",110,1,200,true),("targets","首领数量",1,1,5,true),
    ("res","基础抗性 %",10,-200,500,false),("freeze","冻结抗性 %",0,0,100,true),
    ("distance","初始距离 / 米",2.4,0,20,false),("radius","碰撞半径 / 米",2,.1,10,false)];
  internal static Obj Settings(J reference=null){
    Obj data=new();
    foreach(var f in Fields){
      double val=reference?[f.Key]?.D()??f.Default;
      if(f.Whole)data[f.Key]=(int)val;else data[f.Key]=val;
    }
    data["overrides"]=reference?["overrides"]?.Copy()??new Obj();
    return data;
  }
  internal static void ValidateSettings(Obj settings){
    if(settings==null)return;
    foreach(var f in Fields){
      if(settings[f.Key] is not JsonValue number||!double.TryParse(number.ToJsonString(),NumberStyles.Float,CultureInfo.InvariantCulture,out double value)||
        !double.IsFinite(value)||value<f.Min||value>f.Max||f.Whole&&Math.Truncate(value)!=value)
        throw new InvalidDataException(f.Name+" 需要 "+f.Min+" 至 "+f.Max+(f.Whole?" 的整数。":" 的数值。"));
    }
    if(settings["overrides"] is not Obj values||settings.Any(pair=>pair.Key!="overrides"&&!Fields.Any(x=>x.Key==pair.Key)))
      throw new InvalidDataException("目标设置包含无法识别的字段。");
    foreach(var (key,v) in values){
      if(key is not ("cryo" or "pyro" or "anemo" or "hydro" or "geo" or "dendro" or "electro" or "physical")||
        v==null||!double.TryParse(v.ToJsonString(),NumberStyles.Float,CultureInfo.InvariantCulture,out double n)||!double.IsFinite(n)||n< -200||n>500)
        throw new InvalidDataException("分项抗性需要 −200% 到 500% 的数值。");
    }
  }
  internal static readonly (string Key,string Name,string[] Members)[] Presets=[
    ("stage","半血转阶段与护盾",["half","stage","ward","read","ratio","product"]),
    ("reinforce","75% 召集护卫与破盾撤回",["arrive","guard","break","dismiss"]),
    ("immune","25% 转阶段与无敌移动",["last","stage3","immune","move"])];
  internal static BlueprintDoc New(string name,J settings=null){
    var doc=EnemyGraph.Template("empty");doc.Name=name;
    doc.Enemy=new(){Environment=Settings(settings)};
    return doc;
  }
  static InvalidDataException Problem(string text)=>new(text);
  internal static void Boundary(BlueprintDoc doc,IEnumerable<string> ids){
    var nodes=ids.ToHashSet();
    if(doc.Links.Any(l=>nodes.Contains(l.From.Node)!=nodes.Contains(l.To.Node)))
      throw Problem("节点组与外部还存在连线。请先断开跨组连线，或选择「解除分组」保留节点。");
  }
  internal static EnemyMount Attach(BlueprintDoc doc,BlueprintDoc source,string name,IEnumerable<string> members,string origin=null,int revision=0){
    var ids=members.ToHashSet();
    Boundary(source,ids);
    var snap=Blueprint.CopyGraph(source);
    var nodes=snap.Nodes.Where(n=>ids.Contains(n.Id)).ToList();
    var links=snap.Links.Where(l=>ids.Contains(l.From.Node)&&ids.Contains(l.To.Node)).ToList();
    if(nodes.Count==0||nodes.Any(n=>n.Type is "enemyProfile" or "sceneMain" or EnemyActions.Overlay)||!nodes.Any(n=>EnemyGraph.Entry(n.Type)||n.Type==EnemyActions.Move))
      throw Problem("请选取完整的候选招式或敌人事件入口。组内不能含有敌人定义。");
    if(doc.Nodes.Count+nodes.Count>512||doc.Links.Count+links.Count>1024)throw Problem("添加后超过 512 个节点或 1,024 条连线。");
    var map=nodes.ToDictionary(n=>n.Id,_=>Blueprint.NewNodeId());
    EnemyArrangement.Generate(nodes);
    double dx=42-nodes.Min(n=>n.X),dy=EnemyArrangement.Floor(doc.Nodes)+110-nodes.Min(n=>n.Y);
    foreach(var n in nodes){n.Id=map[n.Id];n.X+=dx;n.Y+=dy;}
    var wires=links.Select(l=>new BlueprintLink{Id=Blueprint.NewLinkId(),From=new(map[l.From.Node],l.From.Port),To=new(map[l.To.Node],l.To.Port)}).ToList();
    var group=new EnemyMount{Name=name,Origin=origin,Revision=revision,Members=nodes.Select(n=>n.Id).ToList()};
    doc.Nodes.AddRange(nodes);doc.Links.AddRange(wires);
    (doc.Enemy??=new()).Mounts.Add(group);
    return group;
  }
  internal static EnemyMount Preset(BlueprintDoc doc,string key){
    var part=Presets.Single(t=>t.Key==key);
    return Attach(doc,EnemyGraph.Template("reinforce"),part.Name,part.Members);
  }
  internal static void Detach(BlueprintDoc doc,EnemyMount part,bool keep){
    if(!keep){
      var ids=part.Members.ToHashSet();Boundary(doc,ids);
      doc.Nodes.RemoveAll(n=>ids.Contains(n.Id));
      doc.Links.RemoveAll(l=>ids.Contains(l.From.Node)||ids.Contains(l.To.Node));
    }
    doc.Enemy.Mounts.Remove(part);
  }
  internal static BlueprintDoc Effective(BlueprintDoc doc){
    var meta=doc.Enemy;
    if(meta==null)return doc;
    ValidateSettings(meta.Environment);
    if(meta.Tags==null||meta.Tags.Length>160||meta.Mounts==null||meta.Mounts.Count>128)throw Problem("请检查目标标签与节点组数量。");
    if(meta.Mounts.Count==0)return doc;
    var index=new Dictionary<string,int>();var ids=new HashSet<string>();
    var hidden=new HashSet<string>();
    for(int i=0;i<meta.Mounts.Count;i++){
      var part=meta.Mounts[i];
      if(part==null||string.IsNullOrWhiteSpace(part.Id)||!ids.Add(part.Id)||string.IsNullOrWhiteSpace(part.Name)||part.Name.Length>80||
         part.Members==null||part.Members.Count>512||part.Revision<0)throw Problem("目标节点组需要唯一编号及有效名称。");
      foreach(string id in part.Members)
        if(string.IsNullOrEmpty(id)||!index.TryAdd(id,i))throw Problem("同一节点不能同时属于多个敌人节点组。");
      if(!part.Enabled)hidden.UnionWith(part.Members);
    }
    if(doc.Nodes.Any(n=>(n.Type is "enemyProfile" or "sceneMain" or EnemyActions.Overlay)&&index.ContainsKey(n.Id)))throw Problem("敌人定义不能属于阶段节点组。");
    Boundary(doc,hidden);
    var copy=Blueprint.CopyGraph(doc);
    copy.Nodes=copy.Nodes.Where(n=>!hidden.Contains(n.Id)).OrderBy(n=>index.GetValueOrDefault(n.Id,-1)).ToList();
    copy.Links.RemoveAll(l=>hidden.Contains(l.From.Node)||hidden.Contains(l.To.Node));
    return copy;
  }
}
