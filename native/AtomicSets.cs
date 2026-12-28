namespace Rotation;

static partial class AtomicCatalog {
  static void Sets(Action<Recipe> add){
    var pieces=new Dictionary<string,List<Part>>();
    void Put(string id,int count,string label,Action<AtomicEffects> build,bool mount=true){
      if(!pieces.TryGetValue(id,out var list))pieces[id]=list=[];
      list.Add(new($"{count} 件 · {label}",count,build,mount));
    }
    void Panel(string stat,double amount,params string[] sets){
      foreach(string id in sets)Put(id,2,BlueprintPane.StatName(stat),a=>a.Panel(stat,amount));
    }
    void Bonus(string id,string name,double amount,params string[] tags)=>
      Put(id,2,name,a=>a.Attack("dmg%",amount,0,a.Tag(tags)));
    Panel("atk%",18,"epochaladvent","adaycarvedfromrisingwinds","braveheart","disenchantmentindeepshadow","echoesofanoffering",
      "fragmentofharmonicwhimsy","gladiatorsfinale","heartofthefurnace","nighttimewhispersintheechoingwoods",
      "resolutionofsojourner","scarletproof","shimenawasreminiscence","unfinishedreverie","vermillionhereafter");
    Panel("hp",1000,"adventurer");
    Panel("def",100,"luckydog");
    Put("travelingdoctor",2,"受治疗加成",a=>a.Define(ModSignature.Received,"",a.Percent(20,"受治疗加成")));
    Put("travelingdoctor",4,"施放元素爆发治疗自身",a=>a.DoctorBurst(),false);
    Put("tinymiracle",2,"七种元素抗性",a=>{
      foreach(string el in SkillImpact.Elements.Take(7))a.Panel(el+"_res",20);
    });
    Put("tinymiracle",4,"受到元素伤害后提高对应抗性",a=>a.Miracle(),false);
    foreach(var (id,el) in EarlySets.Circlets)
      Put(id,1,ActorOps.AuraName(el)+"附着时间缩短",a=>a.Panel(el+"_duration_reduction",40));
    Panel("hp%",20,"tenacityofthemillelith","vourukashasglow");
    Panel("def%",30,"defenderswill","huskofopulentdreams");
    Panel("em",80,"aubadeofmorningstarandmoon","flowerofparadiselost","gildeddreams","instructor",
      "nightoftheskysunveiling","wandererstroupe");
    Panel("er",20,"empyreansojourn","celestialgift","emblemofseveredfate","scholar","silkenmoonsserenade","theexile");
    Panel("cr",12,"berserker");
    Panel("heal",15,"maidenbeloved","oceanhuedclam","songofdayspast");
    Panel("geo%",15,"archaicpetra");
    Panel("cryo%",15,"blizzardstrayer","finaleofthedeepgalleries");
    Panel("pyro%",15,"crimsonwitchofflames");
    Panel("dendro%",15,"deepwoodmemories");
    Panel("anemo%",15,"desertpavilionchronicle","viridescentvenerer");
    Panel("hydro%",15,"heartofdepth","nymphsdream");
    Panel("electro%",15,"thunderingfury");
    Panel("phys%",25,"bloodstainedchivalry","paleflame");
    Bonus("noblesseoblige","元素爆发增伤",20,"burst");
    Bonus("longnightsoath","下落攻击增伤",25,"plunge");
    Bonus("goldentroupe","元素战技增伤",20,"skill","hold");
    Bonus("gambler","元素战技增伤",20,"skill");
    foreach(var id in new[]{"martialartist","marechausseehunter"})Bonus(id,"普攻与重击增伤",15,"normal","charge");
    Put("scrolloftheheroofcindercity",2,"队伍触发夜魂迸发时回能",a=>a.RestoreEnergy(a.Listen("nightsoulBurst"),6),false);
    Put("obsidiancodex",2,"夜魂加持且在场时增伤",a=>
      a.Define(ModSignature.Panel,"dmg%",a.Percent(15,"伤害加成"),a.All(a.Actor("isActive"),a.Actor("nightsoul"))));

    foreach(var (id,dur,amount) in new[]{("heartofdepth",900,30),("martialartist",480,25)})
      Put(id,4,"施放战技后普攻与重击增伤",a=>
        a.Timed(a.Own("skill"),"强化普通攻击与重击",dur,ModSignature.Attack,"dmg%",a.Percent(amount,"增伤"),a.Tag("normal","charge")),false);
    Put("flowerofparadiselost",4,"绽放、超绽放、烈绽放及月绽放的反应加成与独立叠层",a=>a.Paradise());
    Put("vourukashasglow",4,"战技与爆发增伤、受击后各层独立到期",a=>{
      var tag=a.Tag("skill","hold","burst");
      a.Attack("dmg%",10,0,tag,"常驻增伤");
      a.Timed(a.Own("hurt"),"受击追加增伤",300,ModSignature.Attack,"dmg%",a.Percent(8,"每层增伤"),tag,count:5);
    });
    Put("oceanhuedclam",4,"累积治疗与溢出治疗，海染泡沫到期造成范围伤害",a=>a.Foam(),false);
    Put("maidenbeloved",4,"战技与爆发后全队受治疗加成",a=>{
      var buff=a.Timed(a.Own("skill"),"全队受治疗加成",600,ModSignature.Received,"",a.Percent(20,"受治疗加成"),target:"team");
      a.ReplaceShared(buff,"maiden-4pc");
      a.Then(a.Own("burst"),buff);
    },false);
    Put("goldentroupe",4,"战技增伤与后台加成延迟移除",a=>{
      var elapsed=a.Actor("sinceEntry");
      var recent=a.All(a.Op("ge",elapsed,a.Number(0,"切入帧"),"已切入"),
        a.Op("lt",elapsed,a.Number(120,"前台保留帧"),"保留时间内"));
      var off=a.Op("not",a.Actor("isActive"),null,"当前在后台");
      var keep=a.Op("or",off,recent,"后台或刚切入");
      var match=a.Tag("skill","hold");
      a.Attack("dmg%",25,0,match,"常规战技增伤");
      a.Attack("dmg%",25,0,a.All(match,keep),"后台额外增伤");
    });
    Put("gladiatorsfinale",4,"近战武器普攻增伤",a=>
      a.Attack("dmg%",35,0,a.All(a.Class("SWORD_ONE_HAND","CLAYMORE","POLE"),a.Tag("normal"))));
    Put("wandererstroupe",4,"弓与法器重击增伤",a=>
      a.Attack("dmg%",35,0,a.All(a.Class("BOW","CATALYST"),a.Tag("charge"))));
    Put("resolutionofsojourner",4,"重击暴击率",a=>a.Attack("cr",30,0,a.Tag("charge")));
    Put("berserker",4,"低生命值暴击率",a=>
      a.Attack("cr",24,0,a.Op("le",a.Actor("hpRatio"),a.Percent(70,"生命值门槛"),"不高于门槛")));
    Put("braveheart",4,"目标高生命值增伤",a=>
      a.Attack("dmg%",30,0,a.All(a.Enemy("healthPool"),a.Op("gt",a.Enemy("hpRatio"),a.Percent(50,"生命值门槛"),"目标高于门槛"))));
    Put("emblemofseveredfate",4,"充能效率转爆发增伤",a=>{
      var gain=a.Op("multiply",a.Actor("nonExtra","er"),a.Percent(25,"转化比例"),"按充能效率转化");
      var capped=a.Op("min",gain,a.Percent(75,"增伤上限"),"限制伤害加成");
      a.Define(ModSignature.Attack,"dmg%",a.AsPercent(capped),a.Tag("burst"),true);
    });
    Put("blizzardstrayer",4,"冰附着与冻结暴击率",a=>{
      var baseCrit=a.When(a.Aura("cryo"),a.Percent(20,"附着时暴击率"),a.Percent(0,"无附着"),"检查冰附着");
      var crit=a.When(a.Enemy("frozen"),a.Percent(40,"冻结时暴击率"),baseCrit,"冻结优先");
      var bonus=a.AsPercent(crit);
      a.Define(ModSignature.Attack,"cr",bonus,null,true);
      a.Define(ModSignature.Contributor,"cr",bonus,null,true);
    });
    Put("disenchantmentindeepshadow",4,"超导、星超导反应加成，攻击物理抗性降低的目标时提高暴击率",a=>a.Shadow());
    Put("retracingbolide",2,"护盾强效",a=>a.Define(ModSignature.Shield,"",a.Percent(35,"护盾强效")));
    Put("retracingbolide",4,"护盾庇护下普攻与重击增伤",a=>
      a.Attack("dmg%",40,0,a.All(a.Actor("shielded"),a.Tag("normal","charge"))));
    Panel("pyro_res",40,"lavawalker");
    Panel("electro_res",40,"thundersoother");
    Put("defenderswill",4,"按队伍不同元素提高对应抗性，同元素只计一次",a=>a.Defender());
    foreach(var (id,el) in new[]{("lavawalker","pyro"),("thundersoother","electro")}){
      Put(id,4,ActorOps.AuraName(el)+"附着时增伤",a=>a.Attack("dmg%",35,0,a.Aura(el)));
    }
    Put("marechausseehunter",4,"前台生命值实际变化后提高暴击率",a=>a.Marechaussee());
    Put("fragmentofharmonicwhimsy",4,"生命之契实际变化后叠加伤害加成",a=>a.Whimsy());
    Put("obsidiancodex",4,"前台累计消耗夜魂值后提高暴击率",a=>a.Obsidian(),false);
    Put("gildeddreams",4,"触发反应后按同元素与异元素队友提高攻击力和元素精通",a=>a.Gilded(),false);
    Put("gambler",4,"前台击败敌人后重置战技冷却",a=>a.Gambler(),false);
    Put("adaycarvedfromrisingwinds",4,"普攻、重击、战技或爆发命中后提高攻击力，魔导角色额外提高暴击率",a=>a.RisingWinds(),false);
    Put("shimenawasreminiscence",4,"战技后延迟消耗元素能量，强化普攻、重击和下落攻击",a=>a.Reminiscence(),false);
    Put("desertpavilionchronicle",4,"重击命中后提高普攻攻速与普攻、重击、下落攻击伤害",a=>a.Desert(),false);
    Put("paleflame",4,"战技命中提高攻击力，满层提高物理伤害",a=>a.PaleFlame());
    Put("nymphsdream",4,"五种命中方式各自计时，按层数提高攻击力与水元素伤害",a=>a.Nymph());
    Put("crimsonwitchofflames",4,"火元素相关反应加成，战技叠加火元素伤害",a=>a.Witch());
    Put("thunderingfury",4,"雷元素相关反应强化，前台触发反应缩短战技冷却",a=>a.Thunder());
    Put("scarletproof",4,"触发星扩散后提高暴击率和星扩散伤害",a=>a.Scarlet(),false);
    Put("heartofthefurnace",4,"触发星反应或造成星反应伤害后提升攻击力与队伍星反应伤害",a=>a.Furnace(),false);
    Put("aubadeofmorningstarandmoon",4,"后台月反应增伤，按月兆追加，切入保留三秒",a=>a.Aubade());
    Put("deepwoodmemories",4,"战技或爆发命中后逐个降低敌人草元素抗性",a=>a.Deepwood(),false);
    Put("instructor",4,"前台触发元素反应后提高全队元素精通",a=>a.Instructor(),false);
    Put("tenacityofthemillelith",4,"战技命中后提高队伍攻击力与护盾强效，分开计时",a=>a.Tenacity(),false);
    Put("finaleofthedeepgalleries",4,"零能量时普攻与爆发强化，命中后暂停另一类增益",a=>a.Galleries());
    Put("scholar",4,"场上接收微粒时为全队弓与法器角色回能",a=>a.Scholar(),false);
    Put("longnightsoath",4,"三类命中各有触发间隔，逐层强化下落攻击",a=>a.LongNight(),false);
    Put("vermillionhereafter",4,"爆发后按持有者损失生命值强化，退场清除",a=>a.Vermillion());
    Put("unfinishedreverie",4,"按附近燃烧状态增减伤害加成层数",a=>a.Reverie());
    Put("noblesseoblige",4,"爆发后提高全队攻击力，部分角色自身延迟一帧",a=>a.Noblesse(),false);
    Put("theexile",4,"爆发后为其他队员独立回能三次，队伍内不可叠加",a=>a.Exile(),false);
    Put("echoesofanoffering",4,"普攻命中按未触发次数提高概率，生效窗口内提高基础伤害",a=>a.Echoes());
    Put("huskofopulentdreams",4,"前台岩伤与后台周期叠层，六秒未获得后逐层失去",a=>a.Husk());
    Put("viridescentvenerer",4,"强化扩散与星扩散，按扩散元素逐个降低敌人抗性",a=>a.Viridescent());
    Put("archaicpetra",4,"拾取晶片后全队获得对应元素伤害加成，月结晶获得水伤加成",a=>a.Petra(),false);
    Put("nightoftheskysunveiling",4,"持有者在场时，队伍触发月反应后按月兆提高自身暴击率并强化全队月反应",a=>a.Gleaming(true),false);
    Put("silkenmoonsserenade",4,"造成元素伤害后按月兆提高全队精通与月反应伤害",a=>a.Gleaming(false),false);
    Put("bloodstainedchivalry",4,"前台击败敌人后重击不消耗体力并提高重击伤害",a=>a.Bloodstained(),false);
    Put("scrolloftheheroofcindercity",4,"与持有者元素相关的反应提高全队对应元素伤害，夜魂加持额外计时",a=>a.Scroll(),false);
    Put("celestialgift",4,"魔导角色施放战技后为全队强化本元素，魔导秘仪下兼顾切入角色的元素",a=>a.Celestial(),false);
    Put("songofdayspast",4,"全队共同记录持有者的治疗量，六秒后按次提高前台角色的基础伤害",a=>a.Song(),false);
    Put("nighttimewhispersintheechoingwoods",4,"施放战技提高岩伤，结晶护盾或附近月笼提供额外加成，失效后保留一秒",a=>a.Whispers(),false);
    Put("empyreansojourn",4,"元素战技和元素爆发伤害提升",a=>a.Attack("dmg%",25,0,a.Tag("skill","hold","burst")));
    Put("epochaladvent",4,"星火 · 施放战技、爆发或普通攻击时获得，按前台时间消耗，提升冰伤和星烁冰伤的暴击率",a=>a.Epochal());
    foreach(var (id,parts) in pieces){
      string gap=parts.Count<2&&!EarlySets.Exploration(id)&&!EarlySets.Crown(id)?"4 件效果待补":"";
      string scope=string.Join("，",parts.Select(p=>p.Name))+(gap==""?"":"。"+gap);
      if(EarlySets.Exploration(id))scope+="。4 件只涉及探索，战斗中不触发";
      if(EarlySets.Crown(id))scope+="。仅限理之冠，不改变敌人身上的附着";
      add(new("set",id,scope,gap!="",[..parts]));
    }
  }
}
