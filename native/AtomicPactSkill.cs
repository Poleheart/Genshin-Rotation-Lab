namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode PactStart(SkillCanvas g,bool burst){
    int duration=burst?712:379;
    var activate=Steps(g,g.Set(PactDash,0),HaltStatus(g,PactEye,84));
    var pulse=Steps(g,g.Test(Has(g,Pact),"启途誓使仍在持续"),activate);
    var timer=Slot(g,PactClock,PulseTask(g,PactClock,burst?328:265,234,burst?6:1,pulse,true));
    var share=If(g,AllTrue(g,PactStar(g),Is(g,PactC1)),"极星辉域中的偕日共升",
      Steps(g,HaltStatus(g,PactShare,duration),PactStackChange(g,new AtomicEffects(g).Actor("id"),true)));
    return ChainParts(g,PactEnd(g),HaltStatus(g,Pact,duration),g.Set(PactExtension,burst?0:2),
      ChainParts(g,If(g,Is(g,PactPower),"开启末途真眼周期",timer),share));
  }
  static BlueprintNode PactEnd(SkillCanvas g)=>Steps(g,g.Set(PactEnergy,0),g.Set(PactBolts,0),
    Status(g,PactEye,0),Status(g,PactFeather,0));
  static BlueprintNode PactGain(SkillCanvas g){
    var reset=If(g,g.Op("not",InTime(g,PactFeather)),"豺祭到期后从零开始",g.Set(PactBolts,0));
    return If(g,AllTrue(g,Is(g,PactC6),Is(g,PactPower)),"羽仪 · 获得四层豺祭",
      Seq(g,reset,Steps(g,HaltStatus(g,PactFeather,480),g.Add(PactBolts,4))));
  }
  static BlueprintNode PactKeep(SkillCanvas g,int frame){
    var left=g.Query("status",Pact);
    var test=AllTrue(g,g.Op("gt",left,g.Const(0)),g.Op("lt",left,g.Const(frame)));
    var carry=If(g,Has(g,PactShare),"同步延长立仪",HaltStatus(g,PactShare,frame+1));
    return If(g,test,"维持至本次命中后",Steps(g,HaltStatus(g,Pact,frame+1),carry));
  }
  static void PactBurst(SkillCanvas g){
    PactVars(g);
    var enabled=RevelationEnabled(g);
    var state=InTime(g,Pact);
    g.Observe("启途誓使剩余帧",g.Query("status",Pact));
    g.Observe("末途真眼剩余帧",g.Choose(state,g.Query("status",PactEye),g.Const(0)));
    g.Observe("豺祭",g.Choose(g.Op("and",state,InTime(g,PactFeather)),g.Get(PactBolts),g.Const(0)));
    g.Observe("巡仪回能次数",g.Choose(state,g.Get(PactEnergy),g.Const(0)));
    g.Observe("令仪雷伤层数",g.Choose(InTime(g,PactAT),g.Get(PactCharges),g.Const(0)));
    var own=new AtomicEffects(g).Actor("id");
    var stars=Enumerable.Range(1,4).Select(i=>g.Choose(g.Op("eq",own,g.Const(i)),g.Get(PactStars+i),g.Const(0))).Aggregate((a,b)=>g.Op("add",a,b));
    g.Observe("令仪星超导层数",g.Choose(InTime(g,PactShare),stars,g.Const(0)));
    var em=GiveStat(g,"启途誓使 · 元素精通","em",g.Choose(InTime(g,Pact),g.Const(100),g.Const(0)));
    g.Chain(g.Entry("初始化启示强化","init"),StancePoise(g,Pact),g.Write(PactReveal,g.Choose(enabled,g.Const(1),g.Const(0))),em);
    g.Chain(g.Entry("切换角色","swap"),Status(g,Pact,0),PactEnd(g));
    var speed=If(g,Is(g,PactC1),"立仪 · 提高普攻速度",HaltStatus(g,PactSpeed,600));
    g.Chain(g.Entry("施放元素爆发","begin"),ChainParts(g,PactStart(g,true),speed,PactGain(g)));
    var prev=Is(g,PactSlide);
    var reset=If(g,AllTrue(g,prev,g.Op("not",Has(g,Pact))),"退出变身后常态普攻从首段恢复",g.Cmd("skillSetNormal","恢复首段",value:g.Const(1)));
    g.Wire(g.Entry("普通攻击前检查形态","preAttack"),Seq(g,reset,g.Write(PactSlide,g.Choose(Has(g,Pact),g.Const(1),g.Const(0)))));
  }
  static BlueprintNode PactParticles(SkillCanvas g,bool enhanced){
    var on=g.Test(g.Op("not",Has(g,PactParticle)),"本轮首次产球");
    BlueprintNode Orb(BlueprintNode n)=>g.Cmd("skillParticle","产生雷元素微粒",PactParticle,value:n,configure:x=>x.Element="electro");
    var lockout=HaltStatus(g,PactParticle,30);
    if(!enhanced)return Steps(g,on,lockout,Orb(g.Const(3)));
    var roll=DrawReal(g,"冥祭 · 微粒数判定");
    var count=g.Choose(g.Op("lt",roll,g.Const(.33)),g.Const(2),g.Const(1));
    return Steps(g,on,lockout,roll,Orb(count));
  }
  static BlueprintNode PactFlat(SkillCanvas g,double k)=>g.Choose(Is(g,PactEM),Scale(g,g.Query("em"),k),g.Const(0),"九弓的执命");
  BlueprintNode PactBolt(SkillCanvas g,bool sixth){
    int delay=sixth?0:28;
    var spec=Spell(1,0,"electro",.3,delay,0,1,delay,"primary","slash","pair") with{
      Deployable=sixth,IcdTag="ElementalArt",IcdGroup=sixth?"Default":"CynoBolt"};
    var plain=ActionHit(g,"渡荒之雷",spec,"hold","渡荒之雷",rate:g.Const(1),flat:PactFlat(g,2.5));
    var star=ActionHit(g,"渡荒之雷 · 星超导",spec with{Units=0,IgnoreDefense=1,Deployable=false,ICD="none"},
      "untyped","星超导",rate:g.Const(2),flat:PactFlat(g,6));
    StrikeNodes.Show(star,"reaction");g.Wire(Part(g,"skillReaction","直接星超导",n=>n.Num=1),star,"reaction","setting");
    if(!sixth){
      FirstResponse(g,plain,PactParticles(g,true));FirstResponse(g,star,PactParticles(g,true));
    }
    return If(g,sixth?Has(g,PactShare):PactStar(g),"启示强化的渡荒之雷",star,plain);
  }
  void PactSkill(SkillCanvas root,BlueprintNode m,CastData p){
    PactVars(root);
    var mode=Has(root,Pact);
    root.Data(mode,m,"followup");root.Data(mode,m,"keepCooldown");root.Data(root.Const(180,"冥祭冷却帧"),m,"parallelCD");
    void Timing(string port,int a,int b)=>root.Data(root.Choose(mode,root.Const(b),root.Const(a),"按启途誓使切换"),m,port);
    Timing("length",43,34);Timing("queue",31,30);Timing("cooldownDelay",17,26);
    Timing("after_dash",31,30);Timing("after_jump",32,31);Timing("after_swap",42,33);
    var g=root.Cue("rite",Title(1),0,false,"hits","元素战技");
    var plain=ActionHit(g,"律渊渡魂",p.Hits[0],"skill","元素战技",boxLength:SweepReach(g));
    FirstResponse(g,plain,PactParticles(g,false));
    var init=Seq(g,Rush(g,21),Steps(g,plain,If(g,Is(g,PactReveal),"启示 · 进入启途誓使",PactStart(g,false))));
    var spec=Spell(1,0,"electro",6,28,75,snapshot:28) with{Y=1.5,Factor=.01,Halt=1.8};
    var enhanced=ActionHit(g,"冥祭",spec,"skill","冥祭");
    FirstResponse(g,enhanced,PactParticles(g,true));
    var buff=AttackBuff(g,PactPower+" · 冥祭","dmg%","skill",g.Const(.35),60);
    var refresh=If(g,Has(g,PactSpeed),"刷新立仪",HaltStatus(g,PactSpeed,600));
    var extra=If(g,Has(g,PactEye),"末途真眼 · 裁定",ChainParts(g,buff,refresh,PactGain(g)));
    var bolts=If(g,Has(g,PactEye),"发射三道渡荒之雷",Repeat(g,g.Const(3),PactBolt(g,false),"渡荒之雷 × 3"));
    BlueprintNode Extend(string key)=>g.Cmd("skillExtend","延长四秒 · "+key,key,configure:n=>n.Duration=240);
    var extend=If(g,g.Op("lt",g.Get(PactExtension),g.Const(2)),"冥祭至多延长两次",Steps(g,Extend(Pact),Extend(PactShare),g.Add(PactExtension,1)));
    If(g,Has(g,Pact),"按起手时形态选择战技",ChainParts(g,extra,enhanced,bolts,extend,PactKeep(g,28)),init);
  }
}
