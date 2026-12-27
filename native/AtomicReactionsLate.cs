namespace Rotation;

sealed partial class AtomicEffects {
  internal void Sunny(){
    var swirl=Own("reaction",true,Reactions("swirl","stellarswirl"));
    Timed(Debounce(swirl,"同帧扩散",1),"触发扩散",360,ModSignature.Panel,"em",AsAmount(Flat(120,30,"扩散元素精通")));
    Timed(Own("hit",true,Tag("skill","hold")),"战技命中",540,ModSignature.Panel,"em",AsAmount(Flat(96,24,"战技元素精通")));
    var burst=Timed(Own("hit",true,Tag("burst")),"爆发命中",1800,ModSignature.Panel,"em",AsAmount(Flat(32,8,"爆发元素精通")));
    burst.Hitlag=false;
  }

  internal void Truth(){
    const string skill="施放战技",moon="月绽放命中";
    Define(ModSignature.Panel,"cr",Refined(8,2,"暴击率"));
    var em=Flat(80,20,"元素精通");
    var cd=Refined(24,6,"暴击伤害");
    var both=Number(1.5,"同时生效时的增益倍率");
    var enhanced=When(ActiveStatus(skill),both,g.Const(1),"暴击伤害增益倍率");
    var bonus=Times(enhanced,cd,"暴击伤害");
    var other=When(ActiveStatus(moon),both,g.Const(1),"元素精通增益倍率");
    var baseEM=Times(other,em,"元素精通");
    var skillBuff=Definition(ModSignature.Panel,"em",AsAmount(baseEM),null,true);
    var moonBuff=Definition(ModSignature.Panel,"cd",AsPercent(bonus),null,true);
    g.Chain(Own("skill",true),TimerStatus(skill,720),Grant("谎言的秘语",720,1,("元素精通",skillBuff)));
    var direct=Tag("lunarbloom");
    g.Chain(Own("damage",false,direct),TimerStatus(moon,240),Grant("真相之月",240,1,("暴击伤害",moonBuff)));
    // First direct Lunar-Bloom attack gains the difference before it is copied
    // for each target. This never mutates the caster's persistent panel.
    var start=Own("beforeAttack",false,All(direct,Ready(moon)));
    var diff=Op("subtract",enhanced,g.Const(1),"额外精通比例");
    var mastery=g.Cmd("skillHitStat","为触发本次效果的一击追加精通",value:Times(diff,em,"附加精通"),configure:n=>n.Stat="em");
    var crit=g.Cmd("skillHitStat","为触发本次效果的一击追加暴击伤害",value:bonus,configure:n=>n.Stat="cd");
    g.Chain(start,mastery,crit);
  }

  internal void Frostbreath(){
    const string cd="反应触发间隔";
    var ev=Listen("reaction");
    var ordinary=Reactions("melt","frozen","shatter","superconduct","vaporize","electrocharged","bloom",
      "lunarcharged","lunarbloom","lunarcrystallize","stellarconduct","stellarswirl");
    var iceOrWater=Op("or",MatchElement(ev,"reactedElement","cryo"),MatchElement(ev,"reactedElement","hydro"),"冰或水元素参与");
    var elemental=All(Reactions("swirl","crystallize"),iceOrWater);
    var trigger=OwnEvent(ev,false,All(Ready(cd),Op("or",ordinary,elemental,"满足反应条件")));
    var mark=TimerStatus(cd,960);g.Wire(trigger,mark);
    var increase=Timed(mark,"触发水或冰相关反应",900,ModSignature.Panel,"atk%",Refined(20,5,"攻击力提升"));
    var all=g.N("forObjects","分别检查回能间隔");
    g.Wire(increase,all);g.Wire(g.N("objects","全队",n=>n.Text="team"),all,"objects","objects");
    var current=g.N("objects","当前队员",n=>n.Text="current");
    var lockout=Grant("寒息回能间隔",18,1);lockout.UniqueStatus="frostbreath-energy-icd";
    g.Wire(all,lockout,"in","each");g.Wire(current,lockout,"objects","objects");
    var energy=g.Cmd("skillEnergy","当前队员恢复元素能量","寒息",value:Flat(6,1.5,"回能点数"));
    g.Wire(lockout,energy);g.Wire(current,energy,"objects","objects");
  }

  internal void Hakushin(){
    var amount=Refined(10,2.5,"对应元素伤害加成");
    var team=g.N("objects","全队",n=>n.Text="team");
    var ev=Listen("reaction");
    var lightning=MatchElement(ev,"reactedElement","electro");
    var lithic=All(Reactions("crystallize"),lightning);
    var wind=All(Reactions("swirl"),lightning);
    var pairs=new (string,BlueprintNode)[]{
      ("hydro",Reactions("electrocharged","lunarcharged")),("pyro",Reactions("overload")),
      ("cryo",Reactions("superconduct","stellarconduct")),("dendro",Reactions("quicken","aggravate","hyperbloom")),
      ("geo",lithic),("anemo",wind)
    };
    var start=OwnEvent(ev,true,Any(pairs.Select(x=>x.Item2)));
    var seq=g.N("skillSequence","雷元素与另一元素分别冷却");g.Wire(start,seq);
    void GrantElement(string el,BlueprintNode before,string port){
      string title=ActorOps.AuraName(el),key=title+"触发间隔";
      var ready=g.N("equipBranch",title+"触发就绪");
      g.Wire(before,ready,"in",port);g.Data(Ready(key),ready,"test");
      var def=Definition(ModSignature.Panel,el+"%",amount,null,false);
      var grant=Grant("对应元素队员 · "+title,360,1,(title+"伤害",def));
      ReplaceShared(grant,"hakushin-"+el+"-buff");
      g.Wire(ElementMembers(team,el,"队员"),grant,"objects","objects");
      g.Chain(ready,grant,TimerStatus(key,60));
    }
    GrantElement("electro",seq,"first");
    BlueprintNode last=null;
    foreach(var (el,condition) in pairs){
      var which=g.N("equipBranch",ActorOps.AuraName(el)+"参与本次反应");
      g.Data(condition,which,"test");g.Wire(last??seq,which,"in",last==null?"then":"else");
      GrantElement(el,which,"then");last=which;
    }
  }

  internal void Queller(){
    const string key="圆顿层数";
    AllElements(Refined(12,3,"全元素伤害加成"));
    g.Resource(key,6,0,false);
    var add=HolderClock("每秒提升一层",60,6);add.Text="ignore";
    var expire=HolderClock("持续时间结束时清零",1200);
    g.Chain(Own("skill",true),expire,add);
    g.Wire(add,g.Add(key,1),"in","pulse");g.Wire(expire,g.Set(key,0),"in","pulse");
    var factor=When(Actor("isActive"),g.Const(1),Number(2,"后台倍率"),"前后台系数");
    var value=Times(g.Get(key),Refined(3.2,.8,"每层攻击力提升"),"攻击力提升");
    Define(ModSignature.Panel,"atk%",AsPercent(Times(factor,value,"前后台攻击力加成")),null,true);
    g.Observe(key,g.Get(key));
  }
}

sealed partial class AtomicEffects {
  internal void Melody(){
    const string key="轮换编号",cd="反复段间隔";
    g.Resource(key,2,0,false);
    var n=g.Get(key);
    BlueprintNode Wrap(BlueprintNode x)=>Op("modulo",x,g.Const(3),"在三种增益中循环");
    var start=g.Write(key,Wrap(WeaponArg("buff_type",0,"起始编号 · 攻击 0 精通 1 星反应 2")));
    var cycle=HolderClock("每十秒轮换",600,1200);
    g.Chain(Listen("begin"),start,cycle);
    var next=g.Write(key,Wrap(Op("add",n,g.Const(1),"下一编号")));
    g.Wire(cycle,next,"in","pulse");
    var atk=Refined(18,4.5,"攻击力加成");
    var em=AsAmount(Flat(120,30,"元素精通"));
    var star=Refined(28,7,"星反应加成");
    void Play(bool extra,BlueprintNode source){
      string name=extra?"反复段":"轮换段";
      int duration=extra?720:600;
      var attack=Test(source,Op("eq",n,g.Const(0),"选择攻击力"),name+" · 攻击力");
      if(!extra)g.Wire(next,attack);
      var mastery=OtherBranch(attack,Op("eq",n,g.Const(1),"选择精通"),name+" · 元素精通");
      Timed(attack,name+"攻击力",duration,ModSignature.Panel,"atk%",atk);
      Timed(mastery,name+"精通",duration,ModSignature.Panel,"em",em);
      var effect=ReactionBonus("stellar",name+"星反应",star);
      g.Wire(mastery,Grant(name+"星反应",duration,1,("星反应伤害",effect)),"in","else");
    }
    Play(false,cycle);
    var trigger=Own("reaction",false,All(Reactions("stellarconduct","stellarswirl"),Ready(cd)));
    var repeat=TimerStatus(cd,720);g.Wire(trigger,repeat);
    Play(true,repeat);g.Observe(key,n);
  }
}

static partial class AtomicCatalog {
  static void LateReactions(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=false)=>add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    Weapon("sunnymorningsleepin","扩散、战技和爆发命中分别提升元素精通",a=>a.Sunny());
    Weapon("reliquaryoftruth","暴击率、战技与月绽放双向强化，攻击分发前补足触发当击",a=>a.Truth(),true);
    Weapon("frostbreath","水或冰相关反应提升攻击力，按队员分别检查回能冷却",a=>a.Frostbreath());
    Weapon("hakushinring","雷相关反应匹配两种元素队员，逐元素冷却与同名增益替换",a=>a.Hakushin());
    Weapon("calamityqueller","全元素增伤与战技后逐秒提升攻击力，后台翻倍",a=>a.Queller(),true);
    Weapon("forgedbythegoldenmelody","攻击力、精通与星反应增益轮换，触发星反应时另行保留一份",a=>a.Melody());
  }
}
