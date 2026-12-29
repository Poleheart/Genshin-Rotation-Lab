namespace Rotation;

sealed partial class AtomicActors {
  const string Vigil="夜巡",VigilStorm="破夜的明焰",VigilGift="契令的酬偿",VigilTwo="长夜中谨守的明誓",
    VigilSix="决意的余响",VigilThorn="流涌之刃",VigilIllusion="明烛之影",VigilLimit="明烛之影 · 剩余次数",
    VigilPower="夜巡 · 双暴",VigilParticle="夜巡 · 产球间隔",VigilChain="上一段普攻为驰猎";
  static BlueprintNode VigilDebt(SkillCanvas g)=>new AtomicEffects(g).Actor("hpDebt");
  static BlueprintNode VigilFull(SkillCanvas g)=>g.Op("ge",VigilDebt(g),g.Query("hp"),"生命之契达到生命值上限");
  static BlueprintNode VigilParticleDrop(SkillCanvas g)=>g.Cmd("skillParticle","夜巡命中生成雷元素微粒",VigilParticle,1,
    configure:n=>{n.Element="electro";n.ICD=120;n.Hitlag=true;});
  static BlueprintNode VigilElectro(SkillCanvas g)=>AllTrue(g,TypeIs(g,"normal"),g.N("eventElement","雷元素普通攻击",n=>n.Element="electro"));
  HitData VigilEcho(int delay)=>Spell(1,0,"electro",8,delay,0,snapshot:delay,center:"primary",kind:"slash",icd:"pair") with{
    IcdTag="NormalAttack",IcdGroup="ClorindeElementalArt",NoInfusion=true
  };
  void VigilTalents(J pkg){
    TalentFlags(pkg,("c2",VigilTwo),("c6",VigilSix));
    var g=new SkillCanvas(VigilStorm);
    FlagInputs(g,VigilTwo);
    // Three independent expiries. Replace the oldest slot only when full.
    const string next="明焰 · 下一层";
    g.Resource(next,2);
    var reaction=Watch(g,"reaction","队伍触发雷元素相关反应");
    var arm=If(g,g.Op("eq",g.Get(next),g.Const(0)),"第一层",HaltStatus(g,VigilStorm+"1",900),
      If(g,g.Op("eq",g.Get(next),g.Const(1)),"第二层",HaltStatus(g,VigilStorm+"2",900),HaltStatus(g,VigilStorm+"3",900)));
    var advance=g.Choose(g.Op("eq",g.Get(next),g.Const(2)),g.Const(0),g.Op("add",g.Get(next),g.Const(1)),"轮换层数");
    g.Chain(reaction,g.Test(ElectroReaction(g,reaction),"雷元素相关反应"),Seq(g,arm,g.Write(next,advance)));
    var hit=Watch(g,"beforeHit","雷元素普攻或元素爆发命中前");
    var count=Enumerable.Range(1,3).Select(i=>g.Choose(InTime(g,VigilStorm+i),g.Const(1),g.Const(0))).Aggregate((a,b)=>g.Op("add",a,b,"有效层数"));
    var full=AllTrue(g,Is(g,VigilTwo),g.Op("eq",count,g.Const(3),"三层明焰"));
    g.Wire(g.Entry("明焰 · 抗打断","init"),StancePoise(g,VigilTwo,70,full));
    var rate=g.Choose(Is(g,VigilTwo),g.Const(.3),g.Const(.2),"明焰每层倍率");
    var cap=g.Choose(Is(g,VigilTwo),g.Const(2700),g.Const(1800),"明焰伤害上限");
    var extra=g.Op("multiply",g.Op("multiply",FieldNumber(g,hit,"snapshotAtk","本击快照攻击力"),rate),count);
    var valid=AllTrue(g,OwnSource(g,hit),g.Op("or",VigilElectro(g),TypeIs(g,"burst")),g.Op("gt",count,g.Const(0)));
    g.Chain(hit,g.Test(valid,"明焰生效"),g.Cmd("skillHitFlat","明焰提高基础伤害",value:g.Op("min",extra,cap)));
    AddTalent(pkg,"a1",g);

    var a=new SkillCanvas(VigilGift);
    const string turn="酬偿 · 下一层";
    FlagInputs(a,turn);
    var debt=Watch(a,"hpDebt","克洛琳德的生命之契变化");
    var delta=FieldNumber(a,debt,"amount","本次生命之契变化量");
    var previous=a.Op("subtract",FieldNumber(a,debt,"current","变化后的生命之契"),delta,"变化前的生命之契");
    var changed=a.Op("or",a.Op("lt",delta,a.Const(-.0000001)),a.Op("gt",delta,a.Const(.0000001)),"发生有效变化");
    var eligible=AllTrue(a,OwnSource(a,debt),a.Op("ge",previous,a.Query("hp")),changed);
    a.Chain(debt,a.Test(eligible,"变化前生命之契达生命值上限"),If(a,Is(a,turn),"两层分别计时",
      Steps(a,GiveStat(a,VigilGift+"2","cr",a.Const(.1),900),a.Set(turn,0)),
      Steps(a,GiveStat(a,VigilGift+"1","cr",a.Const(.1),900),a.Set(turn,1))));
    AddTalent(pkg,"a4",a);

    const string echo="夜巡之影";
    var c=new SkillCanvas(echo);
    var ev=Watch(c,"damage","夜巡期间的雷元素普攻命中");
    var shade=VigilEcho(1) with{Center="owner",Y=-3,Width=4,Factor=.01};
    var slash=ActionHit(c,echo,shade,"normal",echo,rate:c.Const(.3,"攻击力的 30%"));
    FirstResponse(c,slash,VigilParticleDrop(c));
    c.Chain(ev,c.Test(AllTrue(c,Has(c,Vigil),OwnSource(c,ev),VigilElectro(c),c.Op("not",Has(c,echo))),"夜巡之影就绪"),
      Status(c,echo,72),Repeat(c,c.Const(2),slash,"协同攻击两次"));
    AddTalent(pkg,"c1",c);

    var b=new SkillCanvas("残光将终 · 生命之契增伤");
    var before=Watch(b,"beforeHit","元素爆发每次命中前");
    var ratio=b.Op("divide",VigilDebt(b),b.Query("hp"),"当前生命之契比例");
    var bonus=b.Op("min",b.Const(2),Scale(b,ratio,2),"增伤上限 200%");
    b.Chain(before,b.Test(AllTrue(b,OwnSource(b,before),TypeIs(b,"burst"))),b.Cmd("skillHitStat","按当前生命之契提高伤害",value:bonus,configure:n=>n.Stat="dmg%"));
    AddTalent(pkg,"c4",b);
  }
  static BlueprintNode VigilMotion(SkillCanvas g,StepData step,int index){
    int hit=index==2?9:8;
    var form=new TimingForm(index switch{0=>18,1=>17,_=>20},hit,new(){
      ["aim"]=hit,["skill"]=index==1?10:11,["burst"]=index==2?11:10,["jump"]=hit,["swap"]=hit,["dash"]=hit});
    var mode=Has(g,Vigil);
    var m=FormMotion(g,mode,new(step.Length,step.Queue,step.Frames),form,true);
    if(index==0){
      g.Data(g.Choose(mode,g.Const(10),g.Const(14)),m,"supportA");
      g.Data(g.Choose(mode,g.Const(5),g.Const(4)),m,"supportB");
    }
    if(index==2)g.Data(g.Choose(mode,g.Const(1),g.Const(0),"第三段后重新开始驰猎"),m,"nextNormal");
    return m;
  }
  void VigilNormal(SkillCanvas g,int index,int part,BlueprintNode ordinary){
    if(part>0){g.Wire(g.Test(g.Op("not",Has(g,Vigil)),"仅常态普通攻击"),ordinary);return;}
    int fire=index==2?9:8;
    var blade=Spell(1,5,"electro",4.5,42,0,units:0,snapshot:42,center:"primary",kind:"spear") with{Factor=.01,Defense=true,Polarity="ousia"};
    var arkhe=ActionHit(g,VigilThorn,blade,"skill",VigilThorn,rate:TalentBy(g,1,5,"流涌之刃倍率"));
    var shoot=If(g,g.Op("not",Has(g,VigilThorn)),"流涌之刃就绪",Steps(g,HaltStatus(g,VigilThorn,600),arkhe));
    var gain=g.Cmd("skillDebt","驰猎 · 获得生命之契","驰猎",value:Scale(g,g.Query("hp"),.35,"生命值上限的 35%"),configure:n=>n.Who="self");
    BlueprintNode Shot(bool pierce){
      string name=pierce?"驰猎 · 穿透射击":"驰猎 · 普通射击";
      var h=Spell(1,0,"electro",pierce?2:.6,0,0,kind:"none",center:"primary",icd:"normal") with{Shape=pierce?"box":"circle",Length=pierce?14:0,NoInfusion=true};
      var shot=ActionHit(g,name,h,"normal",name,rate:TalentBy(g,1,pierce?1:0,"按战技等级读取射击倍率"));
      FirstResponse(g,shot,VigilParticleDrop(g));
      var body=Steps(g,shot,pierce?Seq(g,shoot,gain):shoot);
      return g.Timer(fire,name,body,"independentCharacter");
    }
    If(g,Has(g,Vigil),"夜巡中改为驰猎",If(g,VigilFull(g),"起手时生命之契已满",Shot(false),Shot(true)),ordinary);
  }
  void VigilCast(SkillCanvas g,BlueprintNode motion,CastData p){
    FlagInputs(g,VigilSix);
    g.Resource(VigilLimit,6);
    // The pistol and sword have separate counters. Read the actual status
    // at the next input so hitlag and leaving the field cannot race a timer.
    g.Resource(VigilChain,1);
    var reset=If(g,AllTrue(g,Is(g,VigilChain),g.Op("not",Has(g,Vigil))),"夜巡结束后重新起剑",
      g.Cmd("skillSetNormal","恢复常态第一段",fallback:1));
    g.Wire(g.Entry("普攻前检查夜巡","preAttack"),Seq(g,reset,g.Write(VigilChain,g.Choose(Has(g,Vigil),g.Const(1),g.Const(0)))));
    var mode=Has(g,Vigil);
    g.Data(mode,motion,"followup");g.Data(mode,motion,"keepCooldown");
    var after=new Dictionary<string,int>{{"attack",24},{"skill",24},{"burst",24},{"dash",25},{"jump",25},{"swap",42}};
    foreach(string key in after.Keys)motion.Timing.Cancel.TryAdd(key,p.Length);
    void Choice(string name,int a,int b)=>g.Data(g.Choose(mode,g.Const(b),g.Const(a),"夜巡中改为贯夜"),motion,name);
    Choice("length",p.Length,43);Choice("queue",p.Queue,24);
    foreach(var (key,t) in motion.Timing.Cancel)Choice("after_"+key,t,after.GetValueOrDefault(key,43));
    var cr=GiveStat(g,VigilPower+" · 暴击率","cr",g.Const(.1),720);cr.Hitlag=false;
    var cd=GiveStat(g,VigilPower+" · 暴击伤害","cd",g.Const(.7),720);cd.Hitlag=false;
    var convert=g.Cmd("skillHealToDebt","夜巡 · 治疗转化",Vigil,value:g.Choose(HasAsc(g),g.Const(1),g.Const(.8),"突破四阶提高转化比例"),
      configure:n=>{n.Duration=456;n.Hitlag=true;n.Shared=false;n.Who="self";});
    var activate=Steps(g,HaltStatus(g,Vigil,456),convert,If(g,Is(g,VigilSix),"六命",Steps(g,g.Set(VigilLimit,6),
      g.Test(g.Op("not",Has(g,VigilPower)),"强化就绪"),HaltStatus(g,VigilPower,720),cr,cd)));
    var off=g.Cmd("skillEndHealToDebt","夜巡 · 结束治疗转化",Vigil,configure:n=>n.Who="self");
    g.Chain(g.Entry("退场结束夜巡","swap"),Status(g,Vigil,0),off);
    var guard=AllTrue(g,Is(g,VigilSix),Has(g,Vigil),g.Op("or",Is(g,VigilLimit),InTime(g,VigilIllusion),"仍有次数或末次明烛尚未满一秒"));
    var taken=GiveStat(g,VigilSix+" · 所受伤害降低","taken%",g.Choose(guard,g.Const(-.8),g.Const(0)));
    g.Chain(g.Entry("明烛 · 保护","init"),taken,StancePoise(g,VigilSix,100,guard));
    var phantom=ActionHit(g,VigilIllusion,VigilEcho(0),"normal",VigilIllusion,rate:g.Const(2));
    var extra=Steps(g,g.Test(AllTrue(g,Is(g,VigilLimit),Has(g,Vigil),g.Op("not",InTime(g,VigilIllusion))),"明烛之影就绪"),
      Status(g,VigilIllusion,60),g.Add(VigilLimit,-1),phantom);
    var incoming=Watch(g,"incoming","受到攻击前");
    g.Chain(incoming,g.Test(HasFront(g),"克洛琳德在场"),extra);
    var later=If(g,Is(g,VigilLimit),"仍可唤出明烛之影",g.Timer(37,"贯夜后追加明烛之影",extra,"independentCharacter"));
    BlueprintNode Impale(int tier){
      string title="贯夜 · "+new[]{"无契","未满","满契"}[tier];
      var h=Spell(1,2+tier,"electro",tier==0?.6:.8,11,0,snapshot:11,center:"primary",kind:"slash",icd:"normal") with{Factor=.01,NoInfusion=true};
      var strike=ActionHit(g,title,Sweep(h,tier==0?1.2:1.6),"normal",title,boxLength:SweepReach(g));
      FirstResponse(g,strike,VigilParticleDrop(g));
      if(tier==0)return strike;
      var amount=Scale(g,VigilDebt(g),tier==2?1.1:1.04,"按生命之契计算治疗量");
      var restore=Healing(g,"贯夜治疗",amount,"self");
      restore.Shared=true; // Only this heal pays debt instead of creating it.
      var heal=g.Timer(6,"贯夜治疗",restore,"independentCharacter");
      if(tier==1)return Steps(g,strike,heal);
      return Seq(g,Repeat(g,g.Const(3),strike,"贯夜三段伤害"),Steps(g,heal,later));
    }
    var lunge=If(g,VigilFull(g),"满契贯夜",Impale(2),If(g,g.Op("gt",VigilDebt(g),g.Const(0)),"持有生命之契",Impale(1),Impale(0)));
    g.Chain(g.Entry("狩夜之巡","begin"),If(g,mode,"夜巡期间施放贯夜",Seq(g,Rush(g,11),lunge),activate));
  }
}
