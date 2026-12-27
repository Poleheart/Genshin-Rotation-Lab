namespace Rotation;

sealed partial class AtomicActors {
  const string PawA4="滑稽百出的醉相",PawX="酒雾落点横坐标",PawY="酒雾落点纵坐标";
  const string PawReveal="猫爪启示",PawWatch="启示追击窗口",PawGate="启示追击间隔",PawTime="猫爪飞行帧",PawShield="猫爪冻冻",
    PawRequest="本轮猫爪命中数",PawStrength="本轮护盾量",PawOne="特调的余韵",PawTwo="摇晃的冰爪",PawFour="酒业杀手",
    PawSix="猫尾打烊之时",PawZone="猫尾特调领域",PawHealing="猫尾特调 · 治疗基础值",PawBonus="猫尾特调 · 治疗加成";
  static void PawVars(SkillCanvas g){
    g.Resource(PawReveal,1);g.Resource(PawTime,3600,10);
  }
  static BlueprintNode InMist(SkillCanvas g){
    var set=WithinRange(g,"active","身处猫尾特调范围",7,"primary");
    set.Overlap=true;
    return g.Op("gt",NumberOf(g,set,"领域内的场上角色"),g.Const(0));
  }
  static BlueprintNode PawQuick(SkillCanvas g)=>AllTrue(g,Is(g,PawFour),InTime(g,PawZone),InMist(g));
  void PawTraits(J pkg){
    var g=new SkillCanvas("启示 · 追击猫爪");PawVars(g);
    var enabled=RevelationEnabled(g);
    g.Wire(g.Entry("初始化强化规则","init"),g.Write(PawReveal,g.Choose(enabled,g.Const(1),g.Const(0))));
    var ev=Watch(g,"reaction","队伍触发超导、冰扩散及其星反应");
    var ice=g.Op("and",g.N("eventKey","扩散",n=>n.Key="swirl"),new AtomicEffects(g).MatchElement(ev,"reactedElement","cryo"));
    var reaction=g.Op("or",ThunderReaction(g),g.Op("or",ice,g.N("eventKey","星扩散",n=>n.Key="stellarswirl")));
    var allowed=AllTrue(g,Is(g,PawReveal),Has(g,PawWatch),g.Op("not",Has(g,PawGate)),Property(g,ev,"isEnemy"),reaction);
    var list=new List<BlueprintNode>{ev,g.Test(allowed,"启示生效中且间隔结束"),HaltStatus(g,PawGate,210)};
    var paw=casts.Value[id]["skill"].Hits[0] with{Travel=false};
    for(int i=0;i<3;i++){
      var delay=g.Op("add",g.Get(PawTime),g.Const(i),"飞行帧加错峰帧");
      list.Add(ActionHit(g,"启示猫爪 · 第 "+(i+1)+" 枚",paw,"skill","启示猫爪",rate:TalentBy(g,1,3,"猫爪倍率"),flightFrames:delay));
    }
    g.Chain([..list]);
    AddTalent(pkg,"innate",g);
    g=new SkillCanvas("猫尾隐藏菜单");
    var cost=g.N("constructMod","护盾下全队体力消耗降低",n=>{ModSignature.Select(n,ModSignature.Stamina);n.Modifier.Sample="live";});
    g.Data(new AtomicEffects(g).Percent(-10,"体力消耗降低"),cost);
    var protectedNow=g.Op("gt",g.Query("shieldHP",PawShield),g.Const(0),"受到猫爪护盾保护");
    g.Data(protectedNow,cost,"gate");
    var speed=GiveStat(g,"猫尾隐藏菜单 · 移动速度","movespd%",g.Choose(protectedNow,g.Const(.10),g.Const(0)),0,"team");
    var bind=g.N("bindMod","护盾下生效",n=>{n.Text="mount";n.Who="team";n.ProviderScope=true;n.Key=PawShield;n.Allowed=[];});
    g.Wire(cost,bind,ModifierNodes.AddSlot(bind,"消耗变化"),"effect");g.Chain(g.Entry("固有天赋初始化","init"),bind,speed);
    AddTalent(pkg,"a1",g);
    TalentFlags(pkg,("a4",PawA4),("c1",PawOne),("c4",PawFour));
    g=new SkillCanvas(PawTwo);g.Resource(PawTwo,1);
    g.Chain(g.Entry("提高猫爪伤害与护盾量","init"),g.Set(PawTwo,1),AttackBuff(g,PawTwo,"dmg%","skill",g.Const(.15)));
    AddTalent(pkg,"c2",g);
    g=new SkillCanvas(PawSix);FlagInputs(g,PawReveal,PawSix);
    g.Chain(g.Entry("提高生命上限，开启领域增益","init"),g.Set(PawSix,1),GiveStat(g,PawSix,"hp%",g.Choose(Is(g,PawReveal),g.Const(.25),g.Const(0))));
    AddTalent(pkg,"c6",g);
  }
  void Paws(SkillCanvas root,BlueprintNode m,CastData p){
    PawVars(root);root.Resource(PawTwo,1);
    root.Resource(PawRequest,5,0,false,true);root.Resource(PawStrength,1000000,0,false,true).Real=true;
    var hold=HeldCast(root);
    void Pair(string key,int press,int held)=>root.Data(root.Choose(hold,root.Const(held),root.Const(press)),m,key);
    Pair("length",34,49);Pair("queue",11,29);Pair("cooldown",360,900);Pair("cooldownDelay",5,29);
    Pair("after_attack",33,36);Pair("after_burst",33,37);Pair("after_dash",11,31);Pair("after_jump",11,31);Pair("after_swap",16,29);
    BowRetreat(root,29,true);
    var g=root.Cue("launch","点按两枚或长按五枚",0,false,"paws","猫爪冻冻");
    var longCast=HeldCast(g);
    var factor=g.Op("multiply",g.Choose(longCast,g.Const(1.75),g.Const(1)),g.Choose(Is(g,PawTwo),g.Const(1.15),g.Const(1)));
    var amount=g.Op("multiply",factor,HealthValue(g,1,0,"护盾吸收量"));
    var first=g.Write(PawStrength,amount);
    var travel=Param(g,"travel","飞行时间","点按首枚猫爪从起手到命中的帧数。长按额外 24 帧。",10);
    var start=g.Timer(5,"启示强化追击开始",HaltStatus(g,PawWatch,1200),"independentCharacter");
    g.Data(g.Choose(longCast,g.Const(29),g.Const(5)),start,"delay");
    var cast=new List<BlueprintNode>{first,g.Write(PawTime,travel),start};
    var held=new List<BlueprintNode>();
    for(int i=0;i<5;i++){
      var delay=g.Op("add",g.Op("add",travel,g.Const(i)),g.Choose(longCast,g.Const(24),g.Const(0)));
      var shot=ActionHit(g,"猫爪 · 第 "+(i+1)+" 枚",p.Hits[0],"skill","猫爪",flightFrames:delay);
      FirstResponse(g,shot,g.Add(PawRequest,1));
      var roll=DrawReal(g,"首击时抽取微粒");
      var drop=g.Cmd("skillParticle","产生冰元素微粒","战技产球",1,configure:n=>n.Element="cryo");
      FirstResponse(g,shot,Steps(g,roll,If(g,g.Op("lt",roll,g.Const(.8)),"八成概率",drop)));
      (i<2?cast:held).Add(shot);
    }
    cast.Add(If(g,longCast,"长按追加三枚",Steps(g,[..held])));
    g.Chain([..cast]);
    g=root;
    var shield=g.Query("shieldHP",PawShield);
    var remaining=g.Query("shieldLeft",PawShield);
    var same=g.Op("gt",g.Get(PawRequest),g.Const(1),"本轮已经命中过");
    var sameHp=g.Op("and",same,g.Op("gt",shield,g.Const(0)),"同次施放且盾仍在");
    var hp=g.Choose(sameHp,shield,g.Get(PawStrength),"继续当前盾或生成新的盾");
    var span=g.Op("floor",Scale(g,TalentBy(g,1,2,"每枚提供秒数"),60));
    var extra=g.Choose(g.Op("or",same,g.Op("eq",remaining,g.Const(0))),span,Scale(g,span,2),"重施时按本地模型追加两份时长");
    var duration=g.Op("min",g.Op("add",remaining,extra),Scale(g,span,5),"不超过五枚时长");
    var grant=g.Cmd("skillShield",PawShield,PawShield,value:hp,configure:n=>{n.ShieldElement="cryo";n.FollowActive=true;n.Duration=120;});
    g.Data(duration,grant,"duration");
    g.Wire(g.Entry("一枚猫爪命中一个或多个敌人","change",variable:PawRequest),grant);
  }
  static BlueprintNode MistGifts(SkillCanvas g){
    var high=g.Op("gt",new AtomicEffects(g).ActiveStat("hpRatio","场上角色生命值比例"),g.Const(.5));
    var share=ActiveBuff(g,PawSix+" · 元素精通","em",g.Const(200),120);
    var heal=ActiveOnly(g,g.Cmd("skillHealBonus","受治疗加成",PawSix+" · 受治疗",.3,configure:n=>{n.Duration=120;n.Hitlag=true;}));
    BlueprintNode React(string tag)=>ActiveOnly(g,g.Cmd("skillReact","提高"+ModSignature.TagLabels[tag]+"伤害",PawSix+" · "+tag,.4,configure:n=>{n.Duration=120;n.Hitlag=true;n.HitTag=tag;}));
    var electro=Steps(g,React("stellarconduct"),React("superconduct"));
    var wind=Steps(g,React("stellarswirl"),React("reactionstellarswirl"),React("swirlcryo"));
    var bonus=If(g,Has(g,"polestar"),"极星辉域",electro,If(g,Has(g,"swirl"),"星扩散领域",wind));
    return If(g,InMist(g),"场上角色位于领域内",Seq(g,If(g,high,"高于半血则提高精通，否则增加受治疗量",share,heal),If(g,Is(g,PawReveal),"解锁启示",bonus)));
  }
  void PawBurst(SkillCanvas root,CastData p){
    FlagInputs(root,PawOne,PawSix,PawReveal,PawA4);
    root.Resource(PawX,1000000).Real=true;root.Resource(PawY,1000000).Real=true;
    var locate=root.Cue("landing","记录施放时主目标位置",0,false,"mist","猫尾特调");
    var point=Iterate(locate,Members(locate,"primary"),"锁定酒雾落点");
    locate.Wire(point,Steps(locate,locate.Write(PawX,Property(locate,point,"x","object")),
      locate.Write(PawY,Property(locate,point,"y","object"))),"in","each");
    var mist=root.Group("mistEnemies","滑稽百出的醉相 · 逐次进入判定");
    var zone=Slot(mist,PawA4,mist.N("skillZone","冰气酒雾 · 敌人",n=>{n.Duration=750;n.Area=new(){Anchor="fixed",Scan=1};}));
    Target(mist,zone,"enemies");
    var range=mist.N("skillRange","酒雾范围",n=>{n.Text="circle";n.BoxW=6.5;n.Num=0;});
    mist.Data(mist.Get(PawX),range,"offsetX");mist.Data(mist.Get(PawY),range,"offsetY");
    mist.Wire(range,zone,"area","area");
    var weak=mist.Cmd("skillEnemyAtk","进入后 15 秒内攻击力降低 10%",PawA4,-.1,configure:n=>n.Duration=900);
    Target(mist,weak,"current");mist.Wire(zone,weak,"in","enter");
    root.Resource(PawHealing,1000000).Real=true;root.Resource(PawBonus,100).Real=true;
    var g=root.Cue("throw","猫尾特调 · 施放时记录伤害与治疗",0,false,"mist","猫尾特调");
    var first=ActionHit(g,Title(2),p.Hits[0],"burst","特调");
    var snap=Part(g,"skillCaptureStats","施放时的领域快照");
    var ticks=new List<BlueprintNode>{first,g.Write(PawHealing,HealthValue(g,2,0,"治疗基础值")),g.Write(PawBonus,Given(g)),Status(g,PawZone,808),snap};
    for(int i=1;i<p.Hits.Count;i++){
      var h=p.Hits[i];
      ticks.Add(ActionHit(g,"酒雾 · 第 "+i+" 轮",h with{Delay=h.At,At=0},"burst","酒雾",stored:snap));
    }
    g.Chain([..ticks]);
    g=root.Cue("ground","领域内治疗、增益与结束回能",0,false,"mist","猫尾特调");
    var heal=Healing(g,"酒雾治疗",g.Get(PawHealing),"active",g.Get(PawBonus));
    var care=PulseTask(g,"每两秒治疗",120,120,6,If(g,InMist(g),"场上角色位于酒雾内",heal));
    var enhance=PulseTask(g,"每半秒按前台生命刷新六命",30,30,25,MistGifts(g));
    var refund=g.Timer(750,"酒雾结束后回能",g.Cmd("skillEnergy",PawOne,PawOne,15),"independent");
    var open=ChainParts(g,If(g,Is(g,PawA4),PawA4,g.Invoke("mistEnemies")),care,If(g,Is(g,PawSix),"六命提供领域增益",enhance),If(g,Is(g,PawOne),"一命回复能量",refund));
    g.Timer(58,"调酒完成后独立落地",open,"independent");
  }
}
