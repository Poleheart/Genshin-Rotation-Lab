namespace Rotation;

// The catalog offers factories for new documents, never references to shared
// mutable drafts. The normal workshop/compiler remains the only publish path.
static partial class AtomicCatalog {
  internal sealed record Part(string Name,int Count,Action<AtomicEffects> Build,bool Mount=true);
  internal sealed record Recipe(string Kind,string Id,string Scope,bool Partial,Part[] Parts,Func<Task<J>> Actor=null){
    public bool AttributesOnly=>Kind=="weapon"&&Parts.Length==0;
    public string Status=>AttributesOnly?"仅属性":Partial?"部分节点":"已搭建";
    public BlueprintDoc Equipment(ModEntry item,J db){
      if(!item.Builtin||Kind!=item.Kind||Id!=item.Id||Kind is not ("weapon" or "set"))
        throw new InvalidDataException("节点来源与内置对象不符。");
      var gear=new GearDefinition();
      if(Kind=="weapon"){
        var w=item.Data["info"];
        gear.Type=w["type"].Str();gear.Star=w["star"].I();gear.Curve=Id;
      }else{
        gear.CircletOnly=EarlySets.Crown(Id);
        bool small=FourStar.Contains(Id)||gear.CircletOnly||Id=="tinymiracle";
        bool low=EarlySets.ThreeStar(Id);
        gear.MinStar=low?1:small?3:4;gear.Star=low?3:small?4:5;
      }
      foreach(var part in Parts){
        var nodes=new AtomicEffects(part.Name,part.Mount);
        part.Build(nodes);
        var group=GearSources.Private(nodes.Graph(),db);
        GearSources.Embed(gear,group);
        var row=GearDefinition.Instance(group.Snapshot);
        if(Kind=="set")row["minPieces"]=part.Count;
        gear.Modifiers.Add(row);
      }
      return new BlueprintDoc{Id=Blueprint.NewObjectId(),Name=item.Name+(AttributesOnly?" · 属性副本":Partial?" · 部分节点":" · 节点"),Kind=Kind,Gear=gear};
    }
  }
  static readonly HashSet<string> FourStar=["berserker","braveheart","defenderswill","gambler","instructor","martialartist",
    "resolutionofsojourner","scholar","theexile"];
  // Reviews are authoring metadata. A package has no runtime dependency on
  // them. Its test matrix is checked against the current export by atom-results.
  sealed record Review(string Focus,string Boundary,Dictionary<string,int> Checks);
  static readonly Lazy<Dictionary<string,Review>> reviews=new(()=>{
    using var stream=typeof(AtomicCatalog).Assembly.GetManifestResourceStream("Rotation.AtomicReviews.json");
    return JsonSerializer.Deserialize<Dictionary<string,Review>>(stream);
  });
  internal static bool Reviewed(string id)=>reviews.Value.ContainsKey(id);
  internal static readonly Dictionary<string,Recipe> All=Build();
  internal static Recipe Find(string kind,string id)=>All.GetValueOrDefault(kind+"/"+id);
  static Dictionary<string,Recipe> Build(){
    var rows=new Dictionary<string,Recipe>();
    void Add(Recipe item){
      if(item.Kind=="actor"&&reviews.Value.TryGetValue(item.Id,out var reviewed)){
        item=item with{Partial=false,Scope=item.Scope+reviewed.Boundary};
      }
      rows.Add(item.Kind+"/"+item.Id,item);
    }
    Add(new("actor","furina","普攻、重击、下落、战技、爆发、天赋与命座。重施普世欢腾时清除上一轮的气氛值和延迟入账。",false,[],()=>Rebuild(FurinaBlueprint.Create)));
    Add(new("actor","sandrone","普攻、重击、下落、战技、爆发、天赋与命座。可展开解算功率和过载流程。",false,[],()=>Rebuild(SandroneBlueprint.Create)));
    foreach(string key in new[]{"apprenticesnotes","beginnersprotector","dullblade","huntersbow","ironpoint",
      "oldmercspal","pocketgrimoire","seasonedhuntersbow","silversword","wastergreatsword"})
      Add(new("weapon",key,"仅基础属性，原武器没有被动效果。",false,[]));
    Add(new("actor","valeriy","三段普攻、抵近轰击、攻斥指令按目标消耗、蓄雷护盾、雷霰重弹与辉映·星超导，含突破与六命座。重弹按单体近似 13 次，支持 shells 校准，出手帧与范围待实测。",true,[],AtomicActors.Valeriy));
    Add(new("actor","mitya","三段普攻、侦测炉心切换、信标连射、稳态溢出和退场引爆、极星辉域与全套突破命座。出手帧、连射间隔和领域半径按估算。",true,[],AtomicActors.Mitya));
    Add(new("actor","lohen","奇谋换式、欢悦、队友争胜、镂骨彻心、裁罚遂成、乘兴和各命座。退场清空，逐帧可查。出手帧、产球和范围沿用估算。"+AtomicActors.PolearmScope("lohen",27),true,[],AtomicActors.Lohen));
    Add(new("actor","vesna","巡风列装、风翎与剑气、整肃独立计时、翔风剑与六命变移、灵剑星扩散、突破与各命座。下落风翎数、剑气上限和具体动作帧待实测。",true,[],AtomicActors.Vesna));
    AtomicActors.AddNormals(Add);
    Weapons(Add);ScalingWeapons(Add);TimedWeapons(Add);DerivedAttacks(Add);WeaponSeries(Add);SupportWeapons(Add);ReactionWeapons(Add);PulseWeapons(Add);BondWeapons(Add);ConversionWeapons(Add);CombatWeapons(Add);ProcWeapons(Add);ClockWeapons(Add);WindowWeapons(Add);MorePassives(Add);CountWeapons(Add);HealthWeapons(Add);MotionWeapons(Add);MarkWeapons(Add);LateReactions(Add);RefreshWeapons(Add);FinalWeapons(Add);Sets(Add);
    return rows;
  }
  static async Task<J> Rebuild(Func<Task<J>> make){
    var pkg=await make();
    foreach(var (slot,raw) in pkg["sources"].Pairs().ToArray()){
      var d=Blueprint.Parse(raw.ToJsonString());
      if(StrikeMigration.Has(d))ActorLibrary.Bind(pkg,slot,StrikeMigration.Template(d));
    }
    var migrated=await ModifierMigration.PreviewActor(pkg);
    if(migrated.Graphs.Count==0)return pkg;
    if(migrated.Ready)return migrated.Copy;
    throw new InvalidDataException(string.Join("，",migrated.Graphs.SelectMany(x=>x.Change.Errors)));
  }
  static void Weapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool partial=false)=>
      add(new("weapon",id,scope,partial,[new(scope,0,build)]));
    void Element(string id,double first,double increment,params string[] elements){
      string scope=string.Join("或",elements.Select(ActorOps.AuraName))+"附着时增伤";
      Weapon(id,scope,a=>a.Attack("dmg%",first,increment,a.Aura(elements)));
    }
    Element("coolsteel",12,3,"hydro","cryo");
    Element("bloodtaintedgreatsword",12,3,"pyro","electro");
    Element("ravenbow",12,3,"hydro","pyro");
    Element("lionsroar",20,4,"electro","pyro");
    Element("dragonsbane",20,4,"hydro","pyro");
    Element("rainslasher",20,4,"hydro","electro");
    Element("magicguide",12,3,"hydro","electro");
    Weapon("blacktassel","对史莱姆类敌人造成的伤害提高",a=>a.Attack("dmg%",40,10,a.Enemy("slime")));
    add(new("weapon","talkingstick","承受火元素附着后提高攻击力，水、冰、雷、草附着后提高所有元素伤害，独立冷却",false,[
      new("火元素附着",0,a=>a.InfusionGain(true),false),
      new("水、冰、雷、草元素附着",0,a=>a.InfusionGain(false),false)
    ]));
    Weapon("whitetassel","普通攻击伤害加成",a=>a.Attack("dmg%",24,6,a.Tag("normal")));
    Weapon("thestringless","元素战技与元素爆发伤害加成",a=>a.Attack("dmg%",24,6,a.Tag("skill","hold","burst")));
    Weapon("rust","普攻增伤与重击减伤",a=>{
      a.Attack("dmg%",40,10,a.Tag("normal"),"普攻增伤");
      a.Attack("dmg%",-10,0,a.Tag("charge"),"重击伤害变化");
    });
    void Double(string id,string label,params string[] tags)=>Weapon(id,label+"伤害与暴击率",a=>{
      var match=a.Tag(tags);a.Attack("dmg%",16,4,match);a.Attack("cr",6,1.5,match);
    });
    Double("festeringdesire","元素战技","skill","hold");
    Double("thecatch","元素爆发","burst");
    Weapon("harbingerofdawn","生命值比例与暴击率",a=>{
      var threshold=a.Op("ge",a.Actor("hpRatio"),a.Percent(90,"生命值门槛"),"达到生命值门槛");
      a.Define(ModSignature.Panel,"cr",a.Refined(14,3.5,"暴击率"),threshold);
    });
    Weapon("ferrousshadow","低生命值时提升重击伤害与抗打断能力",a=>{
      var low=a.Op("le",a.Actor("hpRatio"),a.Refined(70,5,"生命值门槛"),"达到低血量条件");
      a.Attack("dmg%",30,5,a.All(low,a.Tag("charge")));
      var charging=a.Op("eq",a.Actor("motionState"),a.StateMenu("charge"),"正在进行重击");
      a.Define(ModSignature.Poise,"",a.Percent(50,"受到削韧降低"),a.All(low,charging),true);
    });
    Weapon("hamayumi","能量充满时普攻与重击加成翻倍",a=>{
      var full=a.Op("eq",a.Actor("energy"),a.Actor("maxEnergy"),"能量已满");
      var factor=a.When(full,a.Number(2,"满能倍率"),a.Number(1,"平时倍率"),"本击倍率");
      void Hit(string tag,string name,int first,int step){
        var amount=a.Op("multiply",a.Refined(first,step,name),factor,name);
        a.Define(ModSignature.Attack,"dmg%",a.AsPercent(amount),a.Tag(tag),true);
      }
      Hit("normal","普通攻击",16,4);Hit("charge","重击",12,3);
    });
  }
}
