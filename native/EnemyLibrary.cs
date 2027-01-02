namespace Rotation;

static partial class EnemyGraph {
  internal static BlueprintDoc Template(string type){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Name=type switch{
      "empty"=>"新怪物","reinforce"=>"护卫与转阶段",_=>"血线木桩"},Kind="enemy"};
    BlueprintNode Node(string key,string op,int x,int y,string name=null,double? value=null){
      var n=new BlueprintNode{Type=op,Id=key,X=x,Y=y,Name=name??Blueprint.Title(op)};
      Init(n);
      if(name!=null)n.Name=name;
      if(value!=null)n.Value=value.Value;
      d.Nodes.Add(n);
      return n;
    }
    void Line(string from,string to,string source="then",string input="in")=>
      d.Links.Add(new(){From=new(from,source),To=new(to,input),Id="l_"+from+"_"+to});
    bool guard=type=="reinforce";
    Node("profile","enemyProfile",48,56,"生命值上限",guard?150000:10000);
    if(type=="empty")return d;
    Node("half","enemyCross",348,56,"半血");
    Node("stage","enemyStage",652,56);
    Node("ward","enemyShield",956,56,"护盾");
    Node("read","enemyRead",48,220,"本目标");
    var rate=Node("ratio","constant",348,330,"护盾比例",10);
    rate.Unit="percent";
    Node("product","multiply",652,227,"吸收量");
    Line("half","stage");Line("stage","ward");
    Line("read","product","maxHP","a");Line("ratio","product","value","b");Line("product","ward","product","value");
    if(guard){
      Node("arrive","enemyCross",48,552,"生命 75%",.75);
      Node("guard","enemyReinforce",348,552,"山岩护卫",30000);
      Node("break","enemyBreak",652,552,"破盾时");
      Node("dismiss","enemyWithdraw",956,552,"撤回护卫");
      Node("last","enemyCross",48,778,"生命 25%",.25);
      Node("stage3","enemyStage",348,778,"第三阶段");
      Node("immune","enemyImmune",652,778,"无敌",45);
      Node("move","enemyMove",956,778,"移动").OffsetX=2;
      Line("arrive","guard");Line("break","dismiss");Line("last","stage3");Line("stage3","immune");Line("immune","move");
    }
    EnemyArrangement.Generate(d.Nodes);
    return d;
  }
}

// Each registered file is a self-contained source + compiled snapshot. Plans
// never depend on this directory. Editing a draft cannot change a saved run.
sealed class EnemyLibrary {
  internal const string Format="genshin-rotation/enemy";
  readonly string folder;
  internal readonly Dictionary<string,J> Registered=new();
  internal readonly Dictionary<string,BlueprintDoc> Drafts=new();
  internal readonly List<string> Errors=[];
  internal readonly BlueprintSession Session;
  internal string Error {get;private set;}="";
  internal event Action Opened;
  internal event Action CatalogChanged;
  static string Id(string id)=>Regex.IsMatch(id??"","\\A[a-zA-Z0-9_-]{1,64}\\z")?id:throw new InvalidDataException("敌人编号只允许字母、数字、下划线和短横线。");
  string FileFor(string prefix,string id)=>Path.Combine(folder,prefix+"-"+Id(id)+".json");
  bool resetting;
  internal static bool Active(J pkg)=>pkg!=null&&(pkg["enabled"]==null||pkg["enabled"].Yes());
  internal IEnumerable<J> Options=>Registered.Values.Where(Active);
  internal EnemyLibrary(string path){
    folder=path;
    Directory.CreateDirectory(path);
    var start=Reload()??EnemyGraph.Template("half");
    Session=new(folder,Blueprint.CopyGraph(start)){Embedded=true};
    Session.Changed+=_=>{if(!resetting)SaveDraft();};
  }
  internal BlueprintDoc Reload(){
    using var releaseGate=ReleaseStore.Enter();
    Registered.Clear();Drafts.Clear();Errors.Clear();
    var recent=new List<(DateTime time,BlueprintDoc doc)>();
    foreach(var file in Directory.EnumerateFiles(folder,"*.json").Order()){
      try{
        string key=Path.GetFileNameWithoutExtension(file);
        if(key.StartsWith("enemy-")){
          var pkg=J.Parse(File.ReadAllText(file));
          var doc=Unpack(pkg);
          if(key!="enemy-"+Id(doc.Id))throw new InvalidDataException("编号与文件名不一致。");
          Registered[doc.Id]=pkg;
        }else if(key.StartsWith("draft-")){
          var doc=Blueprint.Parse(File.ReadAllText(file));
          if(doc.Kind!="enemy"||key!="draft-"+Id(doc.Id))throw new InvalidDataException("草稿编号不一致。");
          Drafts[doc.Id]=doc;recent.Add((File.GetLastWriteTimeUtc(file),doc));
        }
      }catch(Exception ex){Errors.Add(Path.GetFileName(file)+" · "+ex.Message);}
    }
    CatalogChanged?.Invoke();
    return recent.OrderByDescending(x=>x.time).FirstOrDefault().doc;
  }
  internal void Detached(string id){
    if(Session.Doc.Id!=id)return;
    resetting=true;
    try{Session.LoadTemplate(EnemyGraph.Template("empty"));}
    finally{resetting=false;}
    Error="";Opened?.Invoke();
  }
  internal void StoreDraft(BlueprintDoc doc){
    if(doc.Kind!="enemy"||string.IsNullOrWhiteSpace(doc.Name))throw new InvalidDataException("请填写敌人名称。");
    string saved=Blueprint.Serialize(doc,true);
    var copy=Blueprint.Parse(saved);
    Atomic(FileFor("draft",doc.Id),saved);
    Drafts[doc.Id]=copy;
    // Session edits already notify all open graph and list views.
    if(doc!=Session.Doc)CatalogChanged?.Invoke();
  }
  internal void SaveDraft(){
    try{
      StoreDraft(Session.Doc);
      Error="";
    }catch(Exception ex){Error="草稿未写入 · "+ex.Message;}
  }
  internal void Open(BlueprintDoc doc){
    if(doc.Kind!="enemy")throw new InvalidDataException("请打开敌人蓝图。");
    Id(doc.Id);
    Session.LoadTemplate(Blueprint.CopyGraph(doc));
    Opened?.Invoke();
  }
  internal static BlueprintDoc Copy(BlueprintDoc original){
    var d=Blueprint.CopyGraph(original);
    d.Id=Blueprint.NewObjectId();d.Name=original.Name[..Math.Min(70,original.Name.Length)]+" · 副本";
    return d;
  }
  internal static J CompileSource(BlueprintDoc doc){
    var copy=Blueprint.CopyGraph(doc);
    copy.PanX=copy.PanY=0;copy.Zoom=1;
    return J.Parse(Blueprint.Serialize(copy));
  }
  internal static J Package(BlueprintDoc doc,int revision=1){
    Id(doc.Id);
    var ir=EnemyGraph.Compile(doc);
    if(!ir.Ok)throw new InvalidDataException(ir.Issues.FirstOrDefault(i=>i.Level==IssueLevel.Error)?.Message??"敌人无法编译。");
    return new Obj{["format"]=Format,["version"]=1,["revision"]=revision,
      ["source"]=CompileSource(doc),["program"]=ir.Spec};
  }
  internal static BlueprintDoc Unpack(J pkg){
    if(pkg?["format"].Str()!=Format||pkg["version"].I()!=1||pkg["revision"].I()<1||
        pkg["source"] is not Obj src||pkg["program"] is not Obj ir)
      throw new InvalidDataException("此文件不是受支持的敌人发布包。");
    var doc=Blueprint.Parse(src.ToJsonString());
    var generated=Package(doc);
    if(!J.DeepEquals(ir,generated["program"]))throw new InvalidDataException("敌人程序与源图不一致，已取消导入。");
    return doc;
  }
  internal J Register(BlueprintDoc doc){
    using var releaseGate=ReleaseStore.Enter();
    var file=FileFor("enemy",doc.Id);
    var old=Registered.GetValueOrDefault(doc.Id);
    int revision=old?["revision"].I()??ModStorage.LastRevision(folder,"enemy",doc.Id);
    var pkg=Package(doc,checked(revision+1));
    if(old!=null&&!Active(old))pkg["enabled"]=false;
    if(File.Exists(file)){
      if(old==null||!J.DeepEquals(old,J.Parse(File.ReadAllText(file))))
        throw new InvalidDataException("磁盘上的敌人已有改动，请先另存副本。");
      if(J.DeepEquals(old["source"],pkg["source"]))return old.Copy();
      Atomic(file+".bak",old.ToJsonString(Pretty));
    }else if(old!=null)throw new InvalidDataException("原注册文件已移走，请先另存副本。");
    ModStorage.Publish(file,pkg.ToJsonString(Pretty));
    Registered[doc.Id]=pkg;
    CatalogChanged?.Invoke();
    return pkg.Copy();
  }
  internal J Import(J pkg){
    var doc=Unpack(pkg);
    if(Registered.ContainsKey(doc.Id)||Drafts.ContainsKey(doc.Id)||File.Exists(FileFor("enemy",doc.Id)))doc=Copy(doc);
    var saved=Register(doc);
    Open(doc);
    return saved;
  }
  internal static int TargetCount(J p){
    int bosses=p["targets"].I();
    if(p["enemyBlueprint"]?["program"]?["events"] is not Arr events)return bosses;
    if(events.Any(e=>e["actions"].AsArray().Any(a=>a["op"].Str()=="spawn")))return 5*bosses;
    return bosses*(1+events.Sum(e=>e["actions"].AsArray().Count(a=>a["op"].Str()=="reinforce")));
  }
  // Keep a bound native preset's geometry, resistance overrides and number
  // of targets together, even across successive blueprint changes.
  static readonly string[] NativeSettings=["targets","enemy","res","overrides","freeze","radius","distance","dummyAuras","dummyLayout","enemyBehavior"];
  internal static J OverlayOf(J p)=>p?["enemyBehavior"]?["graph"];
  internal static void RemoveOverlay(J p){
    if(OverlayOf(p) is not {} active)return;
    if(active["previousSettings"] is Obj before)p["enemyBehavior"]=before.Copy();
    else p.AsObject().Remove("enemyBehavior");
  }
  static void EnableActions(J p){
    p["enemyBehavior"]??=new Obj();
    if(p["enemyBehavior"]["mode"].Str()!="fixed")p["enemyBehavior"]["mode"]="auto";
  }
  internal static void Bind(J p,J pkg){
    var environment=Unpack(pkg).Enemy?.Environment;
    var units=pkg["program"]?["scene"]?["units"] as Arr;
    var active=p["enemyBlueprint"];
    var target=pkg.Copy();
    target.AsObject().Remove("enabled");
    target.AsObject().Remove("previousMonster");
    target.AsObject().Remove("previousSettings");
    if(pkg["program"]["overlay"].Yes()){
      if(active?["program"]?["behaviors"]!=null)throw new InvalidDataException("当前敌人已有内嵌行动。请在「怪物工坊」筛选「排轴快照」，直接编辑其行动节点。");
      if(pkg["program"]["behaviors"].AsArray().Any(a=>a["slot"].I()>p["targets"].I()))throw new InvalidDataException("行动主体编号超出当前目标数。请先切到相应敌人或修改成员编号。");
      var old=OverlayOf(p);
      var before=old!=null?old["previousSettings"]:p["enemyBehavior"];
      if(before!=null)target["previousSettings"]=before.Copy();
      EnableActions(p);p["enemyBehavior"]["graph"]=target;
      return;
    }
    RemoveOverlay(p);
    if(p["monster"] is {} native)target["previousMonster"]=native.Copy();
    else if(active?["previousMonster"] is {} previous)target["previousMonster"]=previous.Copy();
    if(active?["previousSettings"] is {} saved)target["previousSettings"]=saved.Copy();
    else if(p["monster"]!=null||environment!=null||units!=null||p["dummyLayout"]!=null||pkg["program"]["behaviors"]!=null){
      var settings=new Obj();
      foreach(var key in NativeSettings)if(p[key]!=null)settings[key]=p[key].Copy();
      target["previousSettings"]=settings;
    }
    p.AsObject().Remove("dummyLayout");
    if(environment!=null)foreach(var (key,value) in environment)p[key]=value.Copy();
    if(units!=null){
      bool same=active?["program"]?["id"].Str()==target["program"]["id"].Str();
      if(same&&active["rehearsal"]!=null)target["rehearsal"]=active["rehearsal"].Copy();
      if(active?["program"]?["scene"]!=null){
        if(active["previousPlacement"]!=null)target["previousPlacement"]=active["previousPlacement"].Copy();
        if(active["previousHurtEnemy"]!=null)target["previousHurtEnemy"]=active["previousHurtEnemy"].Copy();
      }else{
        if(p["interactive"]?["placement"] is {} pos)target["previousPlacement"]=pos.Copy();
        target["previousHurtEnemy"]=p["hurtEnemy"].I();
      }
      if(p["interactive"] is Obj track)track.Remove("placement");
      p.AsObject().Remove("dummyAuras");
      p["targets"]=units.Count;
      if(p["hurtEnemy"].I()>units.Count)p["hurtEnemy"]=0;
    }else if(active?["program"]?["scene"]!=null){
      PreviousSpace(p,active);
    }
    p.AsObject().Remove("monster");
    p["enemyBlueprint"]=target;
    if(pkg["program"]["behaviors"]!=null)EnableActions(p);
  }
  static void PreviousSpace(J p,J bound){
    if(bound?["previousPlacement"] is {} original&&p["interactive"] is Obj t)t["placement"]=original.Copy();
    if(bound?["previousHurtEnemy"] is {} hurt)p["hurtEnemy"]=hurt.I()<=p["targets"].I()?hurt.I():0;
  }
  internal static void Restore(J p){
    if(OverlayOf(p)!=null){RemoveOverlay(p);return;}
    var bound=p["enemyBlueprint"];
    if(bound?["previousMonster"] is {} original)p["monster"]=original.Copy();
    if(bound?["previousSettings"] is Obj settings)foreach(var key in NativeSettings){
      if(settings[key]!=null)p[key]=settings[key].Copy();
      else p.AsObject().Remove(key);
    }
    PreviousSpace(p,bound);
    p.AsObject().Remove("enemyBlueprint");
  }
}
