namespace Rotation;

// Catalog IDs are independent of editor document IDs and display names.
// A saved plan embeds only the compiled equipment it uses.
sealed class GearDefinition {
  public string Id {get;set;} = "";
  public int Revision {get;set;}
  public string Type {get;set;} = "CATALYST";
  public int Star {get;set;} = 5;
  public int MinStar {get;set;} = 4;
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool CircletOnly {get;set;}
  public string[] Parts {get;set;} = ["生之花","死之羽","时之沙","空之杯","理之冠"];
  public Arr Modifiers {get;set;} = new();
  // Editable dependencies belong to the object file, never to the simulation.
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public Obj Sources {get;set;}
  public string Curve {get;set;} = "";
  public string Substat {get;set;} = "cd";
  public double[] Attack {get;set;} = [44,110,187,225,263,301,339,377];
  public double[] Secondary {get;set;} = [19.2,33.9,49.4,57.2,65,72.7,80.4,88.2];
  public double[] Ascension {get;set;} = [0,31,62,93,124,155,186];
  public static readonly string[] Types=["SWORD_ONE_HAND","CLAYMORE","POLE","BOW","CATALYST"];
  public static readonly string[] Stats=["","atk%","hp%","def%","cr","cd","er","em","phys%"];
  public static string NewId()=>"mod_"+Guid.NewGuid().ToString("N");
  public static bool ValidId(string id)=>id!=null && Regex.IsMatch(id,@"\Amod_[a-f0-9]{32}\z");
  internal static readonly JsonSerializerOptions Options=new(Pretty){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
  internal GearDefinition Clone()=>JsonSerializer.Deserialize<GearDefinition>(JsonSerializer.Serialize(this))!;
  internal static J Instance(J snapshot){
    var row=ReleaseInputs.NewMount(snapshot.Copy());row["mount"]="m_"+Guid.NewGuid().ToString("N")[..12];
    return row;
  }
  internal static J Upgrade(J current,J snapshot){
    var next=ReleaseInputs.NewMount(snapshot.Copy());
    next["enabled"]=current["enabled"].Copy();
    if(current["mount"]!=null)next["mount"]=current["mount"].Copy();
    if(current["minPieces"]!=null)next["minPieces"]=current["minPieces"].Copy();
    ReleaseInputs.Merge(current,next,current["name"].Str());
    if(next["modifiers"] is Arr children && current["modifiers"] is Arr existing)
      for(int i=0;i<children.Count;i++){
        var child=children[i];
        string id=child["mount"].Str();
        var old=existing.FirstOrDefault(x=>id!=""&&x["mount"].Str()==id&&x["id"].Str()==child["id"].Str());
        if(old!=null)children[i]=Upgrade(old,child);
      }
    return next;
  }
  public static void CheckGroup(J m)=>CheckTree(new Arr(m?.Copy()),new(),0);
  static void CheckTree(Arr rows,HashSet<string> parents,int depth){
    if(rows==null||rows.Count>128||depth>12)throw new Exception("节点组列表缺失或超出 12 层 / 每层 128 项。");
    var mounted=new HashSet<string>();
    foreach(var m in rows){
      CheckRow(m);
      if(depth>1&&m["minPieces"]!=null)throw new InvalidDataException("件数门槛只能用在首层挂载。");
      var mount=m["mount"].Str();
      if(!string.IsNullOrEmpty(mount)&&(!SharedNodes.Identifier(mount)||!mounted.Add(mount)))
        throw new Exception("挂载编号无效或同级重复 "+mount);
      var id=m["id"].Str();
      if(!parents.Add(id))throw new Exception("节点组循环引用 "+m["name"]+" · "+id);
      if(m["modifiers"] is Arr children)CheckTree(children,parents,depth+1);
      parents.Remove(id);
    }
  }
  static void CheckRow(J m){
    if(m?["kind"].Str()!="modifier" || !ValidId(m["id"].Str()) || m["spec"]?["id"].Str()!=m["id"].Str()
      || m["inputs"] is not Arr inputs || m["modifiers"]!=null && m["modifiers"] is not Arr || m["revision"].I()<1 || m["enabled"]?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
      throw new Exception("节点组快照无效。");
    if(m["minPieces"] is {} gate&&(gate.GetValueKind()!=JsonValueKind.Number||gate.I() is <1 or >5||gate.I()!=gate.D()))
      throw new InvalidDataException("套装门槛应为 1 至 5 件。");
    var ids=new HashSet<string>();
    foreach(var p in inputs){
      if(string.IsNullOrEmpty(p?["id"].Str())||!ids.Add(p["id"].Str())||p["unit"].Str() is not ("number" or "percent")
        || p["default"]?.GetValueKind()!=JsonValueKind.Number || p["value"]?.GetValueKind()!=JsonValueKind.Number
        || !double.TryParse(p["value"].Str(),CultureInfo.InvariantCulture,out double v)||!double.IsFinite(v)
        || p["integer"]?.GetValue<bool>()==true&&(v!=Math.Truncate(v)||v<p["min"].D()||v>p["max"].D()))
        throw new Exception("节点组公开参数无效。");
    }
  }
  public void Validate(string kind) {
    if (!ValidId(Id) || Revision<=0 || Revision>=int.MaxValue) throw new Exception("装备编号或修订号无效。");
    CheckTree(Modifiers,new HashSet<string>{Id},1);
    if (kind!="set"&&Modifiers.Any(m=>m["minPieces"]!=null))throw new InvalidDataException("请在套装的挂载上设置件数门槛。");
    if (CircletOnly&&(kind!="set"||Modifiers.Any(m=>m["minPieces"].I()>1)))
      throw new InvalidDataException("仅限理之冠的套装只能挂载一件即可生效的节点组。");
    if (kind=="modifier")return;
    if (Star is <1 or >5) throw new Exception("星级应为 1 至 5。");
    if (kind=="set") {
      if (MinStar<1 || MinStar>Star || Parts?.Length!=5 || Parts.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>48))
        throw new Exception("请检查套装星级范围，并填写五个部位名称。");
    } else if (kind=="weapon") {
      if(!Types.Contains(Type)||!Stats.Contains(Substat)||Curve==null)throw new Exception("请检查武器类型与副属性。");
      static bool Bad(double[] a,int count,double min)=>a?.Length!=count || a.Any(x=>!double.IsFinite(x)||x<min||x>100000);
      if(Bad(Attack,8,1)||Bad(Secondary,8,0)||Bad(Ascension,7,0))throw new Exception("请检查等级曲线与累计突破加成。");
    } else throw new Exception("仅支持武器、圣遗物套装和装备节点组。");
  }
}

sealed class GearPackage {
  [System.Text.Json.Serialization.JsonRequired] public string Format {get;set;}="genshin-rotation/equipment";
  [System.Text.Json.Serialization.JsonRequired] public int Version {get;set;}=1;
  public bool Enabled {get;set;}=true;
  public BlueprintDoc Graph {get;set;}
  [System.Text.Json.Serialization.JsonIgnore] public GearDefinition Gear=>Graph.Gear;
  [System.Text.Json.Serialization.JsonIgnore] public Obj Snapshot {get;private set;}
  public string Serialize()=>JsonSerializer.Serialize(this,GearDefinition.Options);
  // Editors may change the graph returned by Import/Register before publishing.
  // Keep the library's comparison baseline isolated, including nested snapshots.
  internal GearPackage Detached()=>new(){
    Format=Format,Version=Version,Enabled=Enabled,
    Graph=Blueprint.CopyGraph(Graph),Snapshot=Snapshot?.DeepClone().AsObject()
  };
  public void Compile(J db=null) {
    if(Format!="genshin-rotation/equipment"||Version!=1||Graph?.Gear==null)throw new Exception("装备文件格式或版本不支持。");
    Graph=Blueprint.Parse(Blueprint.Serialize(Graph));
    if(string.IsNullOrWhiteSpace(Graph.Name)||Graph.Name.Length>64)throw new Exception("请填写 1 至 64 个字符的装备名称。");
    Gear.Validate(Graph.Kind);
    if(Graph.Kind=="weapon" && Gear.Curve!="" && db!=null &&
       db["weapons"]?[Gear.Curve]?["type"].Str()!=Gear.Type)throw new Exception("找不到对应类型的武器成长曲线。");
    if(Graph.Tracks.Any(t=>!t.Disabled&&t.Events.Count>0))
      throw new Exception("动作时间轴需要角色动作。挂载到装备时，请改用战斗事件、定时或周期。");
    Obj spec;
    Arr inputs=new();
    if((Graph.Kind!="modifier"||Gear.Modifiers.Count>0) && Graph.Nodes.Count==0 && Graph.Links.Count==0) spec=new Obj();
    else {
      var ir=BlueprintIr.Compile(Graph,true);
      if(!ir.Ok)throw new Exception(string.Join("，",ir.Issues.Where(i=>i.Level==IssueLevel.Error).Select(i=>i.Message)));
      spec=ir.Spec;
      foreach(var input in ir.Inputs.Values)inputs.Add(input);
    }
    spec["id"]=Gear.Id;spec["name"]=Graph.Name;
    Snapshot=Graph.Kind=="modifier"? new Obj{["id"]=Gear.Id,["revision"]=Gear.Revision,["enabled"]=true}
      :JsonSerializer.SerializeToNode(Gear,GearDefinition.Options).AsObject();
    if(Graph.Kind=="modifier"&&Gear.Modifiers.Count>0)Snapshot["modifiers"]=Gear.Modifiers.Copy();
    Snapshot.Remove("sources");
    Snapshot["inputs"]=inputs;
    Snapshot["kind"]=Graph.Kind;Snapshot["name"]=Graph.Name;Snapshot["spec"]=spec;
  }
}

sealed class GearLibrary {
  readonly string folder;
  readonly J db;
  public List<GearPackage> Items {get;}=new();
  public List<string> Errors {get;}=new();
  public GearLibrary(string path,J catalog=null){folder=path;db=catalog;Reload();}
  public GearPackage Find(string id)=>Items.FirstOrDefault(x=>x.Gear.Id==id);
  public GearPackage Read(string file) {
    var item=ModJson.Read<GearPackage>(file,GearDefinition.Options)
      ??throw new Exception("装备文件为空。");
    item.Compile(db);
    return item;
  }
  public void Reload(){
    using var releaseGate=ReleaseStore.Enter();
    Items.Clear();Errors.Clear();
    if(!Directory.Exists(folder))return;
    foreach(var file in Directory.EnumerateFiles(folder,"mod_*.json").OrderBy(x=>x)){
      try{
        var item=Read(file);
        if(Path.GetFileNameWithoutExtension(file)!=item.Gear.Id)throw new Exception("文件名与装备编号不一致。");
        Items.Add(item);
      }catch(Exception e){Errors.Add(Path.GetFileName(file)+"  "+e.Message);}
    }
  }
  void Write(GearPackage item) {
    using var releaseGate=ReleaseStore.Enter();
    item.Compile(db);
    string file=Path.Combine(folder,item.Gear.Id+".json");
    if(Find(item.Gear.Id) is {} live){
      if(!File.Exists(file))throw new Exception("装备文件已移走，请先刷新。");
      var disk=Read(file);
      if(disk.Enabled!=live.Enabled||disk.Serialize()!=live.Serialize())throw new Exception("磁盘上的装备已更新，请先刷新。");
      if(item.Gear.Revision>live.Gear.Revision)ModStorage.Publish(file,item.Serialize());else Atomic(file,item.Serialize());
    }else{
      if(File.Exists(file))throw new Exception("其他窗口已使用此编号，请刷新后重试。");
      Atomic(file,item.Serialize());
    }
    Items.RemoveAll(x=>x.Gear.Id==item.Gear.Id);
    Items.Add(item.Detached());
  }
  public GearPackage Register(BlueprintDoc source,GearDefinition gear,string name,string kind,bool copy=false){
    var graph=Blueprint.Parse(Blueprint.Serialize(source));
    graph.Name=name.Trim();graph.Kind=kind;graph.Gear=gear.Clone();
    var def=graph.Gear;
    var old=Find(def.Id);
    if(copy||old==null){
      if(copy||!GearDefinition.ValidId(def.Id)||def.Revision!=0)def.Id=GearDefinition.NewId();
      def.Revision=1;
    }
    else {
      if(old.Graph.Kind!=kind || old.Gear.Revision!=def.Revision)throw new Exception("类型或版本不一致，请注册副本或重新打开最新版。");
      def.Revision++;
    }
    var item=new GearPackage{Graph=graph,Enabled=copy||old==null||old.Enabled};
    Write(item);return item;
  }
  public void Toggle(GearPackage current) {
    var item=new GearPackage{Graph=current.Graph,Enabled=!current.Enabled};
    if(Find(current.Gear.Id)?.Gear.Revision!=current.Gear.Revision)throw new Exception("请先刷新已更新的装备。");
    Write(item);
  }
  public GearPackage Import(string file){
    var item=Read(file);
    if(Find(item.Gear.Id)!=null){
      item.Graph.Name=item.Graph.Name.Length>57?item.Graph.Name[..57]+" · 副本":item.Graph.Name+" · 副本";
      item.Gear.Id=GearDefinition.NewId();item.Gear.Revision=1;
    }
    item.Enabled=true;Write(item);return item;
  }
  public static void Select(J member,string key,Obj snapshot,int part=-1){
    if(part>=0&&part!=4&&(EarlySets.Crown(key)||snapshot?["circletOnly"].Yes()==true))
      throw new InvalidDataException("此套装只可装备在理之冠。");
    if(snapshot?["circletOnly"].Yes()==true&&member["pieces"].AsArray().Take(4).Any(p=>p["set"].Str()==key))
      throw new InvalidDataException("请先更换其他部位的同编号套装。新版仅限理之冠。");
    if(snapshot!=null){
      if(member["equipment"] is not Obj)member["equipment"]=new Obj();
      member["equipment"][key]=snapshot.Copy();
    }
    if(part<0)member["weapon"]=key;
    else member["pieces"][part]["set"]=key;
    if(member["equipment"] is Obj data){
      var used=member["pieces"].AsArray().Select(x=>x["set"].Str()).Append(member["weapon"].Str()).ToHashSet();
      foreach(var k in data.Select(x=>x.Key).Where(k=>!used.Contains(k)).ToArray())data.Remove(k);
      if(data.Count==0)member.AsObject().Remove("equipment");
    }
  }
}
