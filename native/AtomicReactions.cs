namespace Rotation;

// Reactions, team composition, and refresh policies are ordinary graph data.
// A reaction signal is distinct from a hit bearing a reaction damage tag.
sealed partial class AtomicEffects {
  BlueprintNode MoonFactor(){
    var level=Team("sum","moonsign","全队月兆等级");
    var high=Op("ge",level,Number(2,"满辉门槛"),"达到满辉");
    return When(high,Number(2,"满辉倍数"),g.Const(1),"按月兆选择倍数");
  }
  internal void AfterReaction(bool health){
    var value=health?Refined(16,4,"生命值上限"):Flat(60,15,"元素精通");
    var bonus=Op("multiply",value,MoonFactor(),"当前加成");
    var def=health?Definition(ModSignature.Panel,"hp%",AsPercent(bonus),null,true):
      Definition(ModSignature.Panel,"em",AsAmount(bonus),null,true);
    g.Wire(Own("reaction"),Grant("反应后增益",720,1,(def.Name,def)));
  }
  BlueprintNode ReactionBonus(string tags,string name,BlueprintNode value,BlueprintNode gate=null,bool live=false){
    var bonus=Definition(ModSignature.Reaction,"",value,gate,live);
    bonus.Tags=tags;bonus.Name=name;return bonus;
  }
  internal void MoonReaction(bool bloom){
    var standard=Refined(12,3,"基础反应加成");
    var ordinary=AsPercent(Op("multiply",standard,Number(4,"普通反应倍数"),"普通反应加成"));
    var moon=AsPercent(Op("multiply",standard,MoonFactor(),"月反应加成"));
    var first=ReactionBonus(bloom?"bloom":"electrocharged",bloom?"绽放":"感电",ordinary);
    var second=ReactionBonus(bloom?"lunarbloom":"lunarcharged,directlunarcharged",bloom?"月绽放":"月感电",moon,null,true);
    foreach(var def in new[]{first,second})g.Wire(def,bind,ModifierNodes.AddSlot(bind,def.Name),"effect");
  }
  internal void Missive(){
    var atk=Definition(ModSignature.Panel,"atk%",Refined(12,3,"攻击力"),null,false);
    var em=Definition(ModSignature.Panel,"em",AsAmount(Flat(48,12,"元素精通")),null,false);
    g.Wire(Own("reaction",true),Grant("反应后增益",600,1,("攻击力",atk),("元素精通",em)));
  }
  internal void Flameforged(){
    const string cd="反应回能冷却";
    string[] kinds=["electrocharged","lunarcharged","bloom","lunarbloom","crystallize","lunarcrystallize"];
    var matches=Any(kinds.Select(key=>g.N("eventKey",StackOptions.Reactions[key],n=>n.Key=key)));
    var energy=g.Cmd("skillEnergy","为持有者回能","反应回能",value:Flat(12,3,"回能点数"));
    g.Chain(Own("reaction",false,All(matches,Ready(cd))),TimerStatus(cd,900),energy);
    Timed(energy,"反应后精通",900,ModSignature.Panel,"em",AsAmount(Flat(60,15,"元素精通")));
  }
  internal void FracturedHalo(){
    const string state="攻击强化",team="全队月感电强化";
    AfterTeamReady();bind.Who="team";
    var start=TimerStatus(state,1200);
    g.Wire(Own("skill",true),start);g.Wire(Own("burst",true),start);
    Timed(start,"攻击强化",1200,ModSignature.Panel,"atk%",Refined(24,6,"攻击力"));
    var active=Op("gt",g.Query("status",state,"攻击强化剩余帧"),g.Const(0),"攻击强化生效中");
    g.Wire(Own("shield",false,active),TimerStatus(team,1200));
    var gate=Op("gt",g.Query("hasStatus",team,"月感电强化状态"),g.Const(0),"全队月感电强化中");
    var def=ReactionBonus("lunarcharged,directlunarcharged","全队月感电",Refined(40,10,"月感电加成"),gate);
    g.Wire(def,bind,ModifierNodes.AddSlot(bind,def.Name),"effect");
  }
  internal void LunarCrystal(){
    var def=ReactionBonus("lunarcrystallize,directlunarcrystallize","月结晶",Refined(64,16,"月结晶加成"));
    g.Wire(Own("skill",true),Grant("战技后月结晶",300,1,(def.Name,def)));
  }
  internal void JadeVista(){
    AfterTeamReady();
    var same=Team("sum","sameElement","同元素人数（含持有者）");
    var peers=Op("subtract",same,g.Const(1),"同元素队友人数");
    var other=Op("subtract",Team("count","element","队伍人数"),same,"异元素队友人数");
    Define(ModSignature.Panel,"em",AsAmount(Op("multiply",Flat(64,16,"每名同元素队友精通"),peers,"元素精通")));
    Define(ModSignature.Panel,"atk%",AsPercent(Op("multiply",Refined(12,3,"每名异元素队友攻击力"),other,"攻击力加成")));
  }
  internal void ChainBreaker(){
    AfterTeamReady();
    var members=g.N("objects","全队",n=>n.Text="team");
    BlueprintNode Stack(int i){
      var sample=g.N("sampleObject","第 "+(i+1)+" 位队员");
      g.Wire(members,sample,"objects","objects");g.Data(g.Const(i,"队伍序号"),sample,"index");
      var region=FromEvent("region","来自纳塔",sample,"object");region.Stat="natlan";
      var other=g.Op("not",FromEvent("sameElement","同元素",sample,"object"),null,"异元素");
      var check=All(FromEvent("alive","队员有效",sample,"object"),Op("or",region,other,"纳塔或异元素"));
      return When(check,g.Const(1),g.Const(0),"每人至多一层");
    }
    var count=Enumerable.Range(0,4).Select(Stack).Aggregate((a,b)=>Op("add",a,b,"累加人数"));
    var bonus=AsPercent(Op("multiply",Refined(4.8,1.2,"每人攻击力"),count,"攻击力加成"));
    Define(ModSignature.Panel,"atk%",bonus);
    var enough=Op("ge",count,Number(3,"精通所需人数"),"人数满足");
    Define(ModSignature.Panel,"em",AsAmount(Flat(24,6,"元素精通")),enough);
  }
  internal void Silverlight(){
    const string cd="获得精通间隔";
    var first=TimerStatus(cd,12);g.Wire(Own("skill",true,Ready(cd)),first);
    Timed(first,"战技后精通",720,ModSignature.Panel,"em",AsAmount(Flat(52,13,"每层精通")),count:2);
  }
  internal void Yaxche(){
    var hp=Op("divide",Actor("maxHP"),Number(1000,"每档生命值"),"生命值折算");
    var dmg=Op("multiply",hp,Refined(.6,.1,"每档普攻增伤"),"生命值转增伤");
    var capped=AsPercent(Op("min",dmg,Refined(16,4,"增伤上限"),"限制增伤"));
    Timed(Own("skill",true),"普攻增伤",600,ModSignature.Attack,"dmg%",capped,Tag("normal")).Hitlag=false;
  }
  internal void AlleyFlash(){
    const string cd="受伤失效";
    Define(ModSignature.Panel,"dmg%",Refined(12,3,"伤害加成"),Ready(cd));
    g.Wire(Own("hurt"),TimerStatus(cd,300));
  }
}

static partial class AtomicCatalog {
  static void ReactionWeapons(Action<Recipe> add){
    void Weapon(string id,string text,Action<AtomicEffects> action,bool mount=false)=>
      add(new("weapon",id,text,false,[new(text,0,action,mount)]));
    foreach(string id in new[]{"masterkey","snarehook"})
      Weapon(id,"触发元素反应提高元素精通，满辉时加倍，后台生效",a=>a.AfterReaction(false));
    Weapon("serenityscall","触发元素反应提高生命值上限，满辉时加倍，后台生效",a=>a.AfterReaction(true));
    Weapon("blackmarrowlantern","绽放与月绽放分开加成，满辉时额外提高月绽放伤害",a=>a.MoonReaction(true),true);
    Weapon("prospectorsshovel","感电与月感电分开加成，满辉时额外提高月感电伤害",a=>a.MoonReaction(false),true);
    Weapon("missivewindspear","前台触发元素反应后提高攻击力与元素精通",a=>a.Missive());
    Weapon("flameforgedinsight","感电、绽放、结晶与对应月反应后回能并提高元素精通，后台生效",a=>a.Flameforged());
    Weapon("fracturedhalo","战技或爆发后提高攻击力，期间创盾提高全队月感电伤害",a=>a.FracturedHalo(),true);
    add(new("weapon","lightbearingmoonshard","常驻防御力，施放元素战技后提高月结晶伤害",false,[
      new("防御力",0,a=>a.Define(ModSignature.Panel,"def%",a.Refined(20,5,"防御力"))),
      new("战技后月结晶增伤",0,a=>a.LunarCrystal(),false)
    ]));
    Weapon("jadevista","同元素队友提高元素精通，异元素队友提高攻击力",a=>a.JadeVista(),true);
    Weapon("chainbreaker","纳塔或异元素角色每人提供攻击力，三人起额外提高元素精通",a=>a.ChainBreaker(),true);
    Weapon("silverlight","施放战技提高元素精通，两层独立计时",a=>a.Silverlight());
    Weapon("ringofyaxche","施放战技时记录生命值上限，按比例提高普通攻击伤害",a=>a.Yaxche());
    Weapon("thealleyflash","常驻伤害加成，受到外部伤害后暂时失效",a=>a.AlleyFlash(),true);
    Weapon("ironsting","前台造成元素伤害后叠加伤害加成，共用持续时间",a=>a.IronSting(),true);
    Weapon("cloudforged","元素能量实际降低后叠加元素精通，共用持续时间",a=>a.Cloudforged(),true);
    Weapon("prototypestarglitter","施放战技叠加普攻和重击增伤，共用持续时间",a=>a.Starglitter(),true);
  }
}
