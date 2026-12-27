namespace Rotation;

sealed partial class AtomicActors {
  const string ShogunEye="雷罚恶曜之眼",ShogunLock="雷罚恶曜之眼 · 攻击间隔",ShogunOrb="雷罚恶曜之眼 · 产球间隔",
    ShogunWill="诸愿百眼之轮 · 愿力",ShogunSpent="梦想一心 · 已消耗愿力",ShogunMode="梦想一心",ShogunEnd="誓奉常道 · 等待结束",
    ShogunGift="梦想一心 · 回能次数",ShogunWait="梦想一心 · 回能间隔",ShogunCut="负愿前行 · 减冷却次数",ShogunDelay="负愿前行 · 减冷却间隔",
    ShogunA4="殊胜之御体",ShogunC1="恶曜卜词",ShogunC4="誓奉常道",ShogunC6="负愿前行";
  static void ShogunVars(SkillCanvas g){
    FlagInputs(g,ShogunA4,ShogunC1,ShogunC4,ShogunC6,ShogunEnd);
    g.Resource(ShogunWill,60).Real=true;g.Resource(ShogunSpent,60).Real=true;
    g.Resource(ShogunGift,5);g.Resource(ShogunCut,5);
  }
  static BlueprintNode ShogunSurplus(SkillCanvas g)=>g.Op("max",g.Const(0),
    g.Op("subtract",new AtomicEffects(g).Actor("nonExtra","er"),g.Const(1)),"超过 100% 的元素充能效率");
  static void ShogunTalents(J pkg){
    TalentFlags(pkg,("c1",ShogunC1),("c4",ShogunC4),("c6",ShogunC6));
    // Evaluate per impact so a weapon attack landing after the cast also
    // receives C2, even if its snapshot was taken before Musou Isshin.
    var two=new SkillCanvas(SecretArt);
    var attack=Watch(two,"beforeHit","雷电将军造成伤害前");
    var active=two.Op("or",Has(two,ShogunMode),TypeIs(two,"burst"),"梦想一心或以刀起手的末段攻击");
    two.Chain(attack,two.Test(AllTrue(two,OwnSource(two,attack),active),"仅自身命中"),
      two.Cmd("skillHitIgnore","斩铁断金 · 无视 60% 防御力",fallback:.6));
    AddTalent(pkg,"c2",two);
    var a=new SkillCanvas("万千的愿望");
    a.Resource(ShogunWill,60).Real=true;
    const string gate="万千的愿望 · 触发间隔";
    a.Chain(Watch(a,"particle","队伍获得微粒或晶球"),a.Test(a.Op("not",InTime(a,gate)),"每三秒一次"),
      Status(a,gate,180),a.Add(ShogunWill,2));
    AddTalent(pkg,"a1",a);
    var g=new SkillCanvas(ShogunA4);
    const string boost="殊胜之御体 · 雷元素伤害加成";
    g.Resource(ShogunA4,1);g.Resource(boost,100).Real=true;
    var set=g.Group("sample","充能效率转化为雷元素伤害加成");
    set.Write(boost,Scale(set,ShogunSurplus(set),.4,"每超过 1% 提高 0.4% 雷元素伤害"));
    var grant=GiveStat(g,boost,"electro%",g.Get(boost));grant.Shared=true;
    var poll=PulseTask(g,"每半秒重新取样",30,30,36000,g.Invoke("sample"),true);
    g.Chain(g.Entry("初始化","init"),g.Set(ShogunA4,1),g.Invoke("sample"),grant,Slot(g,boost,poll));
    AddTalent(pkg,"a4",g);
  }
  void ShogunSkill(SkillCanvas root,CastData p){
    var g=root.Cue("eye",Title(1),0,false,"start","开眼");
    var hit=ActionHit(g,Title(1),p.Hits[0] with{Delay=0,Snapshot=0},"skill","元素战技");
    var mult=TalentBy(g,1,1,"每点能量上限对应的伤害加成");
    List<BlueprintNode> apply=[MemberMark(g,ShogunEye,1500,"team")];
    for(int i=1;i<=4;i++){
      var slot=RoyalMember(g,i);
      var cost=g.N("summarize","队员 "+i+" 的能量上限",n=>{n.Text="max";n.Key="maxEnergy";});
      g.Wire(slot,cost,"objects","objects");
      var bonus=AttackBuff(g,ShogunEye+" · 队员 "+i,"dmg%","burst",g.Op("multiply",mult,cost),1500);
      g.Wire(slot,bonus,"objects","objects");apply.Add(bonus);
    }
    g.Chain(g.Timer(51,"判定命中时读取梦想一心",hit,"independent"),g.Timer(66,"授予全队雷罚恶曜之眼",Steps(g,[..apply]),"independent"));
    var ev=Watch(root,"damage","受雷罚恶曜之眼影响的角色造成伤害");
    var self=AllTrue(root,OwnSource(root,ev),TypeIs(root,"skill"),TypeIs(root,"slash"));
    var excluded=TypeIs(root,"electrocharged","burning","swirlhydro");
    var ready=AllTrue(root,MarkOf(root,ev,ShogunEye),root.Op("not",InTime(root,ShogunLock)),
      root.Op("not",root.Op("or",self,excluded)),root.Op("gt",FieldNumber(root,ev,"amount","实际伤害"),root.Const(0)));
    var follow=ActionHit(root,ShogunEye+" · 协同攻击",Spell(1,0,"electro",4,0,0,snapshot:0,center:"target",kind:"slash",icd:"skill"),"skill","协同攻击");
    root.Chain(ev,root.Test(ready,"非自身协同攻击且间隔结束"),Status(root,ShogunLock,54),root.Timer(5,"五帧后在命中位置发出协同攻击",follow,"independent"));
    var orb=root.Cmd("skillParticle","生成雷元素微粒",ShogunOrb,1,configure:n=>n.Element="electro");
    var roll=DrawReal(root,"产球判定");
    FirstResponse(root,follow,Steps(root,root.Test(root.Op("not",Has(root,ShogunOrb)),"产球间隔结束"),HaltStatus(root,ShogunOrb,48),roll,
      root.Test(root.Op("lt",roll,root.Const(.5)),"50% 概率"),orb));
  }
  void ShogunBurst(SkillCanvas root,CastData p){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,ShogunMode,100));
    ShogunVars(root);
    root.Observe("愿力",root.Get(ShogunWill));
    root.Observe("上次消耗愿力",root.Get(ShogunSpent));
    root.Observe("梦想一心剩余帧",root.Query("status",ShogunMode));
    root.Observe("梦想一心回能次数",root.Get(ShogunGift));
    root.Observe("负愿前行触发次数",root.Get(ShogunCut));
    var cost=Watch(root,"energyLoss","队员消耗元素能量");
    var electro=root.N("eventElement","消耗者为雷元素角色",n=>n.Element="electro");
    root.Data(Property(root,cost,"element","source"),electro,"elementId");
    var c1=root.Choose(Is(root,ShogunC1),root.Choose(electro,root.Const(1.8),root.Const(1.2)),root.Const(1),"恶曜卜词加成");
    var points=root.Op("multiply",FieldNumber(root,cost,"amount","消耗的元素能量"),TalentBy(root,2,2,"每点元素能量积攒愿力"));
    root.Chain(cost,TestField(root,cost,"burstCost","由元素爆发消耗"),root.Test(root.Op("not",OwnSource(root,cost)),"由其他队员消耗"),
      root.Change(ShogunWill,root.Op("multiply",points,c1,"积攒愿力")));
    var expire=root.Group("end","结束梦想一心");
    var atk=GiveStat(expire,ShogunC4,"atk%",expire.Const(.3),600);Target(expire,atk,"others");
    expire.Chain(expire.Test(Is(expire,ShogunEnd),"尚未结束"),expire.Set(ShogunEnd,0),expire.Test(Is(expire,ShogunC4),"解锁誓奉常道"),atk);
    root.Chain(root.Entry("切换角色","swap"),root.Test(Has(root,ShogunMode),"梦想一心期间离场"),
      Status(root,ShogunMode,0),root.Invoke("end"));
    root.Chain(root.Entry("进入梦想一心","begin"),HaltStatus(root,ShogunMode,518),root.Set(ShogunEnd,1),
      root.Set(ShogunGift,0),root.Set(ShogunCut,0),Status(root,ShogunDelay,0),Status(root,ShogunWait,0),
      root.Timer(518,"梦想一心自然结束",root.Invoke("end"),"independentCharacter"));
    // Enqueue on cast, before any later damage-over-time reactions that
    // also settle on frame 98. Sample Resolve when the strike goes out.
    var g=root.Cue("slash","梦想一刀",0,false,"cast","消耗愿力");
    var h=p.Hits[0];
    var baseRate=g.N("talent","梦想一刀基础倍率",n=>n.Table=[..h.Rate]);
    var slash=ActionHit(g,"梦想一刀",h,"burst","元素爆发",rate:ShogunRate(g,baseRate,true));
    var spend=Steps(g,g.Write(ShogunSpent,g.Get(ShogunWill)),g.Set(ShogunWill,0),slash);
    g.Chain(g.Timer(h.At,"梦想一刀 · 出手时消耗愿力",spend,"independent"));
  }
  BlueprintNode ShogunRate(SkillCanvas g,BlueprintNode basic,bool first=false){
    var bonus=g.Op("multiply",g.Get(ShogunSpent),TalentBy(g,2,first?0:1,"每层愿力提高倍率"));
    return g.Op("add",basic,bonus,"计入本次消耗的愿力");
  }
}
