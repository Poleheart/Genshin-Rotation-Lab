namespace Rotation;

sealed partial class AtomicActors {
  void FieldTraits(J pkg){
    if(id=="ororon")EchoTalents(pkg);
    if(id=="prune")Oathhammer(pkg);
    if(id=="flins")MoonLightning(pkg);
    if(id=="skirk")VoidCrossing(pkg);
    if(id=="alyosha"){
      HunterPrecision(pkg);
      const string window="一命 · 雷元素相关反应返能间隔";
      var g=new SkillCanvas("雷元素相关反应返还元素能量");
      var ev=Watch(g,"reaction","队伍触发元素反应");
      BlueprintNode Match(string key)=>g.N("eventKey",key,n=>n.Key=key);
      var related=new[]{"overload","electrocharged","lunarcharged","superconduct","stellarconduct","hyperbloom","quicken","aggravate"}
        .Select(Match).Aggregate((a,b)=>g.Op("or",a,b));
      var carried=g.Op("and",g.Op("or",Match("swirl"),Match("crystallize")),new AtomicEffects(g).MatchElement(ev,"reactedElement","electro"));
      g.Chain(ev,g.Test(AllTrue(g,Property(g,ev,"isEnemy"),g.Op("or",related,carried),g.Op("not",Has(g,window))),"一命 · 返能就绪"),
        HaltStatus(g,window,1080),g.Cmd("skillEnergy","回复 15 点元素能量","一命 · 返能",15));
      AddTalent(pkg,"c1",g);
    }
    if(id=="aratakiitto")OniTraits(pkg);
    if(id=="odette")SwanTraits(pkg);
    if(id=="nilou")LotusTalents(pkg);
    if(id=="yaoyao")RadishTalents(pkg);
  }
  static void OniRefund(SkillCanvas root){
    var g=root.Cue("geoRefund","纠集众人，斗倒御岳 · 返还元素能量与冷却",9,false,"mechanics","状态与资源");
    var total=g.Op("min",g.Const(3),new AtomicEffects(g).Population("geo"),"至多三人");
    g.Chain(g.Test(ConsAt(g,2),"二命"),g.Cmd("skillEnergy","恢复元素能量","纠集众人，斗倒御岳",value:Scale(g,total,6)),
      g.Cmd("skillReduce","缩短爆发冷却","burst",value:Scale(g,total,90)));
  }
  void Omen(SkillCanvas root){
    const string bubble=OmenBubble,omen=OmenMark;
    AstralInputs(root);
    root.Wire(root.Entry("魔导 · 爆发后首轮重击","begin"),If(root,AstralWitch(root),"魔导角色",Status(root,OmenSure,300)));
    var g=root.Cue("bubble","泡影与到期判定",0,true,"mechanics","状态与资源");
    var initial=Spell(2,0,"hydro",10,107,0,kind:"none",icd:"burst") with{Rate=[]};
    var mark=ActionHit(g,"虚影泡沫",initial,"untyped","泡影",skipStats:true);
    var param=Param(g,"pop","泡影破裂帧","附着后等待上限 1 至 480 帧，默认 480 帧。提前受击时按目标独立破裂。",480);
    var wait=g.Op("min",g.Const(480),g.Op("max",g.Const(1),param));
    const string firstEC="泡影附着 · 首次感电";
    var grace=MarkFor(g,firstEC,11);grace.Hitlag=false;
    var before=Watch(root,"beforeHit","逐击查询泡影与星异");
    var exposed=root.Op("or",TargetMark(root,bubble,"target"),TargetMark(root,omen,"target"));
    BlueprintNode HitStat(string label,string stat,BlueprintNode value)=>root.Cmd("skillHitStat",label,value:value,configure:n=>n.Stat=stat);
    var buff=HitStat("星异伤害提升","dmg%",TalentBy(root,2,2,"伤害加成"));
    var crit=HitStat("星异 · 暴击率","cr",root.Const(.15));
    var damage=HitStat("星异 · 魔导角色暴击伤害","cd",root.Const(.15));
    var hex=If(root,root.Op("and",AstralWitch(root),Property(root,before,"hexerei","source")),"魔导角色",damage);
    root.Chain(before,root.Test(AllTrue(root,exposed,TypeIs(root,"attackModified")),"当前目标受星异影响"),buff,If(root,Is(root,OmenFourth),"四命",Steps(root,crit,hex)));
    var ev=Watch(root,"damage","受击或到期时逐目标破裂");
    var bang=root.Group("blast","泡影破裂与施加星异");
    var remove=MarkFor(bang,bubble,0);var add=MarkFor(bang,omen,300);
    bang.Data(Scale(bang,TalentBy(bang,2,1,"星异持续秒数"),60),add,"duration");
    var blast=Spell(2,0,"hydro",10,1,0,units:2,snapshot:1,kind:"none",icd:"burst",center:"current");
    var shot=ActionHit(bang,"泡影破裂",blast,"burst","泡影破裂",candidates:Members(bang,"current"));
    var grant=If(bang,AstralWitch(bang),"每名敌人最多延长四次",OmenCounter(bang,bang.Const(4)));
    var active=bang.Test(TargetMark(bang,bubble),"此目标的泡影仍在");
    bang.Wire(active,ChainParts(bang,remove,add,grant,shot));
    var each=Iterate(root,Members(root,"target"),"本次受击目标");
    root.Wire(each,root.Invoke("blast"),"in","each");
    var timer=g.Timer(480,"泡影随命中敌人计时",g.Invoke("blast"),"independentEnemy");
    g.Data(wait,timer,"delay");
    g.Respond(mark,"contact",Steps(g,MarkFor(g,bubble,481),grace,timer));
    var initialTick=AllTrue(root,OwnSource(root,ev),TypeIs(root,"electrocharged"),TargetMark(root,firstEC,"target"));
    var blocked=root.Op("or",TypeIs(root,"noImpulse"),initialTick,"无冲击或泡影附着触发的首跳感电");
    var pop=If(root,AllTrue(root,TargetMark(root,bubble,"target"),root.Op("not",blocked)),"受有冲击的攻击或到期",each);
    root.Wire(ev,Seq(root,AstralExtend(root,ev),pop,"先检查已有星异，再处理泡影破裂"));
  }
  (BlueprintNode,BlueprintNode) Lamp(SkillCanvas g,BlueprintNode heal,BlueprintNode energy){
    var flight=Param(g,"c2_travel","灯灵炮飞行帧","治疗时发射，默认 10 帧",10);
    var h=Spell(2,0,"electro",1,10,0,icd:"pair",center:"primary",kind:"none") with{IcdTag="DoriC2",IcdGroup="Default"};
    var shot=ActionHit(g,"灯灵炮",h,"untyped","二命追击",rate:g.Const(.5),flightFrames:flight);
    var tick=Seq(g,If(g,Is(g,GenieTwo),"二命 · 治疗时发射灯灵炮",shot),Steps(g,heal,energy));
    var active=g.N("sampleObject","当前场上角色");Target(g,active,"active");
    var lowHp=g.Op("lt",Property(g,active,"hpRatio","object"),g.Const(.5));
    var lowEnergy=g.Op("lt",Property(g,active,"energy","object"),Scale(g,Property(g,active,"maxEnergy","object"),.5));
    var aid=g.Cmd("skillHealBonus","灯灵 · 提高受治疗加成","灯灵 · 受治疗",.5,configure:n=>{n.Duration=48;n.Hitlag=true;});
    Target(g,aid,"active");
    var recharge=GiveStat(g,"灯灵 · 元素充能效率","er",g.Const(.3),48,"active");
    Target(g,recharge,"active");
    var buffs=Seq(g,If(g,lowHp,"生命值不足一半",aid),If(g,lowEnergy,"元素能量不足一半",recharge));
    return (tick,buffs);
  }
  void Witchlure(SkillCanvas root,CastData p){
    const string stacks=BellTier,window=BellWindow;
    root.Resource(stacks,8);
    var g=root.Cue("chime","猎钟",0,false,"attacks","爆发与持续攻击");
    var start=ActionHit(g,root.Doc.Name,p.Hits[0],"burst","爆发伤害");
    var pulse=ActionHit(g,"诱巫饵铃",p.Hits[1] with{Center="current"},"burst","诱巫饵铃伤害");
    StrikeNodes.Show(pulse,"payload");
    g.Data(g.Const(BellTag,"诱巫饵铃标记"),pulse,"payload");
    var two=ConsAt(g,2);var six=ConsAt(g,6);
    g.Respond(pulse,"contact",If(g,AllTrue(g,two,Has(g,window)),"二命 · 命中时增加一档",g.Add(stacks,1)));
    var time=g.Choose(six,g.Const(996),g.Const(756),"六命延长四秒");
    var stat=GiveStat(g,"二命 · 猎钟攻击力提升","atk%",Scale(g,g.Get(stacks),.05),756);
    var active=Status(g,window,756);
    g.Data(time,stat,"duration");g.Data(time,active,"duration");
    var setup=g.Timer(57,"猎钟生效",Steps(g,active,If(g,two,"二命 · 初始提升 10%",Steps(g,g.Set(stacks,2),stat))),"independentCharacter");
    // Keep the field alive for the last hit's contact callback.
    const string bellClock="猎钟 · 自动攻击";
    var nearest=EnemiesIn(g,"十米内最接近角色的敌人",10,limit:1);nearest.Status="distance";
    var seek=Iterate(g,nearest,"锁定猎钟的攻击目标");
    g.Wire(seek,pulse,"in","each");
    var stop=Slot(g,bellClock,g.N("skillStopCycle","找不到目标时结束诱巫饵铃"));
    var launch=If(g,g.Op("gt",SizeOf(g,nearest,"范围内目标数"),g.Const(0)),"猎钟有目标",seek,stop);
    var clock=Slot(g,bellClock,PulseTask(g,"每 117 帧攻击一次",p.Hits[1].At,p.Hits[2].At-p.Hits[1].At,0,
      Steps(g,g.Test(Has(g,window),"猎钟仍生效"),launch)));
    clock.Duration=813;
    g.Data(g.Op("add",time,g.Const(57),"含生效前摇的总时长"),clock,"duration");
    g.Chain(start,setup,clock);
  }
}
