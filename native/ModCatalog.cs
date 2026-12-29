namespace Rotation;

// Read-only view over the existing package stores. Names, graph IDs, mount
// IDs and registration IDs have different lifetimes and are never aliases.
enum ModState { Published, Disabled, Draft, History, Trash, Native, Plan }
sealed record ModEntry(string Kind,string Id,int Revision,string Name,ModState State,string File,J Data){
  public bool Builtin=>State==ModState.Native;
  internal AtomicCatalog.Recipe Nodes=>Builtin?AtomicCatalog.Find(Kind,Id):null;
  public bool Registered=>State is ModState.Published or ModState.Disabled;
  public bool Equipment=>Kind is "weapon" or "set" or "modifier";
  public string Key=>Kind+"/"+Id;
  public string Type=>ModCatalog.Label(Kind);
  public string DisplayName=>Kind=="actor"?"• "+Name:Name;
  public Brush NameBrush=>B(Kind switch{
    "actor"=>Palette.GetValueOrDefault((Builtin?Data["info"]:Source)?["el"]?.Str()??"",White),
    "element"=>Builtin?Palette.GetValueOrDefault(Id,White):ElementLibrary.Color(Source),
    "reaction"=>BattleColors.Reaction(Name)??White,
    _=>White});
  public Brush StateBrush=>B(Nodes is {} recipe?(recipe.Partial?Gold:Blue):State switch{ModState.Published=>Green,ModState.Draft=>Blue,ModState.Trash or ModState.Disabled=>Gold,_=>Dim});
  public string Status=>State switch{
    ModState.Published=>"已发布",ModState.Disabled=>"已停用",ModState.Draft=>"草稿",ModState.History=>"历史版本",
    ModState.Trash=>"回收站",ModState.Native=>Nodes?.Status??"内置",_=>"当前排轴"};
  public string Version=>Revision<=0?"":"v"+Revision;
  public J Source=>Builtin?Data:Kind switch{
    "actor"=>Data["actor"],"enemy" or "rules" or "element" or "reaction" or "elementRules"=>Data["source"]??Data,
    _=>Data["graph"]??Data};
  public string Description=>Builtin?Data["description"].Str():Kind switch{
    "enemy"=>$"{(Source["enemy"]?["mounts"] as Arr)?.Count??0} 个事件组   ·   {(Source["nodes"] as Arr)?.Count??0} 个节点   {Source["enemy"]?["tags"].Str()}",
    "actor"=>$"{Source["stars"]}★   ·   {Source["normals"]} 段普攻   ·   {Data["sources"].Pairs().Count()} 处挂载",
    "element"=>$"元素数码 {Source["code"]}   ·   抗性 {Source["resistance"].D()*100:0.##}%   ·   额外冷却 {Source["cooldown"]} 帧   ·   "+(Source["formula"]==null?"未挂载公式":RuleBook.Title(Source["formula"])),
    "reaction"=>ElementLibrary.ReactionSummary(Source,RuleBook.List(Data,"elements")),
    "elementRules"=> (Source["original"] is {} book?$"原版 {RuleBook.List(book,"reactions").Count} 条   ·   {RuleBook.List(book,"products").Count} 组产物与状态   ·   ":"")+$"{RuleBook.List(Source,"elements").Count} 种扩展元素   ·   {RuleBook.List(Source,"reactions").Count} 种反应   ·   {RuleBook.List(Source,"native").Count} 条原生公式",
    "rules"=>$"{(Source["groups"] as Arr)?.Count??0} 个公式组   ·   {(Source["ports"] as Arr)?.Count??0} 个修正端口",
    _=>$"{(Source["nodes"] as Arr)?.Count??0} 个节点   ·   {(Source["gear"]?["modifiers"] as Arr)?.Count??0} 个挂载"};
}
sealed record ModUse(ModEntry Owner,string Kind,string Id,int Revision,string Location,J Value,string Slot="",bool Mount=false){
  public string Key=>Kind+"/"+Id;
  public bool Snapshot=>Owner.State==ModState.Plan;
  public string Version=>Revision>0?"v"+Revision:"";
}
sealed partial class ModCatalog {
  internal static readonly Dictionary<string,string> Kinds=new(){
    ["actor"]="角色",["weapon"]="武器",["set"]="圣遗物套装",["modifier"]="节点组",
    ["enemy"]="怪物与木桩",["rules"]="战斗规则",["skill"]="技能图",["formula"]="公式图",
    ["element"]="元素",["reaction"]="反应",["elementRules"]="元素规则集"};
  internal static string Label(string kind)=>Kinds.GetValueOrDefault(kind,"蓝图");
  internal readonly string Folder;
  internal readonly List<ModEntry> Items=[];
  internal readonly List<ModUse> References=[];
  internal readonly List<string> Errors=[];
  internal readonly ModEntry Current;
  internal IEnumerable<ModUse> Uses(ModEntry entry)=>References.Where(x=>x.Key==entry.Key);
  internal IEnumerable<ModUse> Dependencies(ModEntry entry)=>References.Where(x=>x.Owner==entry);
  internal IEnumerable<ModEntry> Search(string kind="",string state="",string text=""){
    var words=(text??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
    var deleted=Items.Where(x=>x.State==ModState.Trash).Select(x=>x.Key).ToHashSet();
    return Items.Where(e=>(kind==""||kind==e.Kind)&&
      (state==""?e.Registered||e.State==ModState.Draft&&!deleted.Contains(e.Key):state=="NodeSources"?e.Nodes is {AttributesOnly:false}:e.State.ToString()==state)&&
      words.All(word=>(e.Name+" "+e.Id+" "+e.Type+" "+e.Version+" "+e.Status+" "+(e.Kind=="enemy"?e.Description:e.Nodes?.Scope??"")).Contains(word,StringComparison.OrdinalIgnoreCase)))
      .OrderBy(e=>e.State).ThenBy(e=>e.Kind).ThenBy(e=>e.Name,StringComparer.CurrentCulture).ThenByDescending(e=>e.Revision).ThenBy(e=>e.File,StringComparer.Ordinal);
  }
  internal ModEntry Find(string kind,string id,int revision=0)=>Items
    .Where(x=>x.Kind==kind&&x.Id==id&&(x.Registered||revision>0&&x.State==ModState.History)&&(revision==0||x.Revision==revision))
    .OrderByDescending(x=>x.Revision).ThenBy(x=>x.State).FirstOrDefault();
  internal static IReadOnlyList<ModUse> PlanUses(J plan)=>new ModCatalog(plan).References;
  ModCatalog(J snapshot){
    Current=new("plan","current",0,snapshot["title"].Str(),ModState.Plan,"",snapshot);
    IndexPlan(snapshot);
  }
  internal ModCatalog(string home,J plan=null,J catalog=null){
    using var releaseGate=ReleaseStore.Enter();
    Folder=Path.GetFullPath(home);
    Load("mods","mod_*.json");
    Load("characters","labactor*.json");
    Load("blueprints","*.json");
    Load("character-drafts","labactor*.json");
    Load("enemies","enemy-*.json");
    Load("enemies","draft-*.json");
    Load("rules","*.rule.json");
    Load("rules","draft.json");
    Load("rules","draft-*.json");
    Load(ElementLibrary.Folder,"*.json");
    LoadExtra();
    if(catalog!=null)Builtins(catalog);
    foreach(var item in Items.Where(x=>x.Registered||x.State==ModState.Draft)){
      try{Index(item);}catch(Exception ex){Errors.Add(item.Name+" · "+ex.Message);}
    }
    if(plan!=null){
      Current=new("plan","current",0,plan["title"].Str(),ModState.Plan,"",plan);
      IndexPlan(plan);
    }
  }
  partial void LoadExtra();
  void Load(string name,string pattern){
    string folder=Path.Combine(Folder,name);
    if(!Directory.Exists(folder))return;
    try{
      foreach(string path in Directory.EnumerateFiles(folder,pattern).Order(StringComparer.Ordinal)){
        if(name=="rules"&&pattern=="draft-*.json"&&path.EndsWith(".rule.json"))continue;
        try{Items.Add(Read(name,path,ModJson.Tree(path)));}
        catch(Exception ex){Errors.Add(Path.GetFileName(path)+" · "+ex.Message);}
      }
    }catch(Exception ex){Errors.Add(name+" · "+ex.Message);}
  }
  internal static ModEntry Read(string section,string path,J data){
    string file=Path.GetFileName(path),kind;
    J body,meta;
    bool draft=section is "blueprints" or "character-drafts"||section=="enemies"&&file.StartsWith("draft-")||section=="rules"&&(file=="draft.json"||file.StartsWith("draft-")&&!file.EndsWith(".rule.json"));
    string expected=null;
    switch(section){
      case ElementLibrary.Folder:
        ElementLibrary.Check(data);
        draft=file.StartsWith("draft-");
        kind=ElementLibrary.Kind(data);body=meta=ElementLibrary.Source(data);
        expected=ElementLibrary.FileName(kind,RuleBook.Id(body),draft);
        break;
      case "mods":
        if(data?["format"].Str()!="genshin-rotation/equipment"||data["version"].I()!=1)throw new InvalidDataException("装备包版本无效。");
        body=data["graph"];meta=body?["gear"];kind=body?["kind"].Str();
        if(kind is not ("modifier" or "set" or "weapon")||!GearDefinition.ValidId(meta?["id"].Str()))throw new InvalidDataException("装备类型或编号无效。");
        expected=meta["id"]+".json";break;
      case "characters":case "character-drafts":
        kind="actor";body=meta=data?["actor"];
        if(data?["format"].Str()!=ActorLibrary.Format||data["version"].I()!=1||data["sources"] is not Obj||
           !Regex.IsMatch(meta?["id"].Str()??"",@"\Alabactor[0-9a-f]{32}\z"))throw new InvalidDataException("角色包或编号无效。");
        expected=meta["id"]+".json";break;
      case "enemies":
        kind="enemy";body=draft?data:data?["source"];meta=body;
        if(body?["kind"].Str()!="enemy"||!draft&&data["format"].Str()!=EnemyLibrary.Format)throw new InvalidDataException("敌人蓝图无效。");
        expected=(draft?"draft-":"enemy-")+body["id"]+".json";break;
      case "rules":
        kind="rules";body=meta=draft?data:data?["source"];
        if(body?["format"].Str()!="genshin-rotation/rules"||body["groups"] is not Arr)throw new InvalidDataException("战斗规则格式无效。");
        expected=draft?file=="draft.json"?file:RuleBook.DraftName(RuleBook.Id(body)):body["id"]+"."+body["revision"]+".rule.json";break;
      case "blueprints":
        if(data?["format"].Str()!="genshin-rotation/blueprint")throw new InvalidDataException("蓝图格式无效。");
        body=data;kind=data["kind"].Str();meta=GearDefinition.ValidId(body["gear"]?["id"].Str())?body["gear"]:body;
        break;
      default:throw new InvalidDataException("未知对象库。");
    }
    string id=meta["id"].Str();
    int rev=kind=="enemy"?data["revision"].I():meta["revision"].I();
    if(id==""||!draft&&rev<=0||expected!=null&&file!=expected)
      throw new InvalidDataException("文件名与对象编号或修订不符。");
    var state=draft?ModState.Draft:data["enabled"]!=null&&!data["enabled"].Yes()?ModState.Disabled:ModState.Published;
    return new(kind,id,rev,body["name"].Str(),state,path,data);
  }
  void Add(ModEntry owner,string kind,J value,string location,string slot="",bool mount=false,int revision=-1){
    var id=value?["id"].Str();
    if(!string.IsNullOrEmpty(id))
      References.Add(new(owner,kind,id,revision>=0?revision:value["revision"].I(),location,value,slot,mount));
  }
  void Groups(ModEntry owner,J parent,string root,int depth=0){
    if(parent?["modifiers"] is not Arr list)return;
    if(depth>=12&&list.Count>0)throw new InvalidDataException("嵌套节点组超过 12 层。");
    for(int i=0;i<list.Count;i++){
      var row=list[i];string slot=row["mount"].Str();
      var address=root+" / "+(i+1)+" "+row["name"].Str()+(slot==""?"":" ["+slot+"]");
      if(row["enabled"]!=null&&!row["enabled"].Yes())address+=" · 停用";
      Add(owner,"modifier",row,address,slot,true);
      Groups(owner,row,address,depth+1);
    }
  }
  void Index(ModEntry owner){
    if(owner.Kind==ElementLibrary.Set)ElementUses(owner,owner.Source);
    else if(owner.Kind=="reaction"){
      foreach(string id in ElementLibrary.Uses(owner.Source)){
        J el=RuleBook.Find(owner.Data,"elements",id);
        if(el!=null)Add(owner,"element",el,"反应 / "+RuleBook.Title(el));
        else References.Add(new(owner,"element",id,0,"反应 / "+ElementLibrary.Builtins.GetValueOrDefault(id,id),new Obj{["id"]=id}));
      }
    }else if(owner.Kind=="actor"){
      foreach(var (slot,source) in owner.Data["sources"].Pairs()){
        string title=ActorLayout.Label(owner.Data,slot);
        var gear=source["gear"];
        if(gear!=null)Add(owner,"modifier",gear,title+" / 源图副本",slot);
        Groups(owner,gear,title);
      }
    }else if(owner.Kind=="enemy")EnemyOrigins(owner,owner.Source);
    else if(owner.Equipment)Groups(owner,owner.Source["gear"],owner.Type);
  }
  void ElementUses(ModEntry owner,J set){
    foreach(var row in RuleBook.List(set,"elements"))Add(owner,"element",row,"元素规则集 / "+RuleBook.Title(row));
    foreach(var row in RuleBook.List(set,"reactions"))Add(owner,"reaction",row,"反应矩阵 / "+RuleBook.Title(row));
  }
  void IndexPlan(J plan){
    if(plan["team"] is Arr team)for(int i=0;i<team.Count;i++){
      var member=team[i];var avatar=member["avatar"];var host="队员 "+(i+1);
      Add(Current,"actor",avatar,host+" / 角色");
      if(avatar!=null)foreach(var (slot,rows) in avatar["traitGroups"].Pairs())
        Groups(Current,new Obj{["modifiers"]=rows?.Copy()},host+" / "+slot);
      foreach(var (id,equip) in member["equipment"].Pairs()){
        string kind=equip["kind"].Str();
        if(kind=="weapon"&&id==member["weapon"].Str())Add(Current,kind,equip,host+" / 武器");
        Groups(Current,equip,host+" / "+equip["name"].Str());
      }
      if(member["pieces"] is Arr pieces)for(int j=0;j<pieces.Count;j++){
        var piece=pieces[j];var key=piece["set"].Str();
        string loc=host+" / "+(j<5?new[]{"生之花","死之羽","时之沙","空之杯","理之冠"}[j]:"部位 "+(j+1));
        Add(Current,"set",member["equipment"]?[key],loc);
        Groups(Current,piece,loc);
      }
    }
    if(plan["enemyBlueprint"] is {} enemy){
      Add(Current,"enemy",enemy["source"],"敌人 / 首领与增援",revision:enemy["revision"].I());
      EnemyOrigins(Current,enemy["source"]);
    }else if(plan["monster"] is {} selected)
      References.Add(new(Current,"enemy","native.enemy."+selected["id"].I(),0,"原生敌人 / "+selected["difficulty"],selected));
    if(EnemyLibrary.OverlayOf(plan) is {} overlay){
      Add(Current,"enemy",overlay["source"],"敌人 / 行动方案",revision:overlay["revision"].I());
      EnemyOrigins(Current,overlay["source"]);
    }
    Add(Current,"rules",plan["rules"]?["package"]?["source"],"当前战斗规则");
    if(ElementLibrary.SetOfPlan(plan) is {} set){Add(Current,ElementLibrary.Set,set,"元素与反应");ElementUses(Current,set);}
  }
}
