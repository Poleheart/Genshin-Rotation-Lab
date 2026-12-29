namespace Rotation;

sealed partial class AtomicActors {
  const string LionTime="炎啸狮子咬",LionClock="炽鬃拳 · 触发间隔",LionKicks="焚落踢",LionCount="炽鬃拳 · 出拳次数",LionPending="焚落踢 · 已排入",LionPunchPending="炽鬃拳 · 已排入",
    LionFirst="皎洁之火铓辉灿漫",LionSecond="净沙利刃明映万乘",LionFourth="服膺誓禁恪守无失",LionSix="燎燃利爪裂帛斫金",
    LionLevel="炽鬃拳 · 暴击层数",LionArea="净焰剑狱",LionCD="净焰剑狱 · 协同间隔",LionTimeLeft="剑狱剩余帧",
    LionWait="剑狱协同冷却",LionRecast="剑域炽焰 · 已重置",LionHurt="剑狱 · 下次协同强化",
    LionSeed="净焰剑狱 · 生命值附加量",LionPosition="净焰剑狱 · 纵向位置";
  static void LionVars(SkillCanvas g){
    FlagInputs(g,LionFirst,LionSecond,LionFourth,LionSix,LionRecast,LionHurt,LionGuard);
    g.Resource(LionTimeLeft,3600);g.Resource(LionWait,150);
    g.Resource(LionCount,36);g.Resource(LionLevel,4);
    g.Resource(LionSeed,1000000).Real=true;g.Resource(LionPosition,10).Real=true;
  }
  static BlueprintNode LionBoxing(SkillCanvas g)=>g.Op("or",Has(g,LionTime),Has(g,LionKicks),"炎拳或焚落踢阶段");
  static BlueprintNode LionFlat(SkillCanvas g,bool burst,BlueprintNode ratio=null){
    var inc=g.Choose(Is(g,LionFirst),g.Const(burst?.06:.036),g.Const(0),"一命按生命值提高伤害");
    return g.Op("multiply",g.Query("hp"),ratio==null?inc:g.Op("add",ratio,inc),"生命值附加伤害");
  }
  static BlueprintNode LionNearby(SkillCanvas g,string set)=>g.Op("gt",NumberOf(g,NearbyMembers(g,LionArea,10,set),"剑狱内的对象数"),g.Const(0));
  void LionTalents(J pkg){
    LionMovement(pkg);
    TalentFlags(pkg,("a1",LionGuard),("c2",LionSecond),("c4",LionFourth));
    var c=new SkillCanvas(LionFirst);
    FlagInputs(c,LionFirst);
    c.Chain(c.Entry("一命生效","init"),c.Set(LionFirst,1),GiveStat(c,LionFirst,"hp%",c.Const(.2)));
    AddTalent(pkg,"c1",c);
    var six=new SkillCanvas(LionSix);
    FlagInputs(six,LionSix);six.Resource(LionLevel,4);
    six.Chain(six.Entry("六命生效","init"),six.Set(LionSix,1));
    var hit=Watch(six,"beforeHit","本次爆发命中前");
    var cd=Scale(six,six.Get(LionLevel),.15,"每层提高暴击伤害 15%");
    six.Chain(hit,six.Test(AllTrue(six,OwnSource(six,hit),TypeIs(six,"burst"))),
      six.Cmd("skillHitStat","暴击率提高 10%",fallback:.1,configure:n=>n.Stat="cr"),
      six.Cmd("skillHitStat","按既有层数提高暴击伤害",value:cd,configure:n=>n.Stat="cd"));
    AddTalent(pkg,"c6",six);

    var g=new SkillCanvas("净焰剑狱 · 协同攻击");
    LionVars(g);
    var damage=Watch(g,"damage","场上的敌人受到伤害");
    var ready=AllTrue(g,Has(g,LionArea),g.Op("not",Has(g,LionCD)),LionNearby(g,"target"),
      g.Op("gt",ReadField(g,damage,"amount","实际伤害"),g.Const(0)));
    var panel=Slot(g,LionArea,g.N("skillLoadPanel","剑狱放置时面板"));
    var dot=Spell(1,1,"pyro",4.5,2,50,center:"target",kind:"none") with{Factor=.01,Halt=1.2,Deployable=true};
    var strike=ActionHit(g,"净焰剑狱 · 协同攻击",dot,"skill",LionArea,stored:panel,flat:g.Get(LionSeed),rate:TalentBy(g,1,1,"协同攻击倍率"));
    StrikeNodes.Show(strike,"payload");g.Data(g.Const(213,"剑狱协同标记"),strike,"payload");
    var particle=g.Cmd("skillParticle","生成一枚火元素微粒",LionArea,1,configure:n=>n.Element="pyro");
    g.Chain(damage,g.Test(ready,"伤害发生在剑狱内且已过间隔"),Status(g,LionCD,150),panel,strike,particle,
      g.Test(Is(g,LionHurt)),g.Timer(3,"本次协同命中后消耗强化",g.Set(LionHurt,0),"independent"));
    var hurt=Watch(g,"struck","场上队员受击");
    g.Chain(hurt,g.Test(AllTrue(g,Is(g,LionSecond),Has(g,LionArea),Property(g,hurt,"isActive"),LionNearby(g,"active"))),g.Set(LionHurt,1));
    var before=Watch(g,"beforeHit","协同攻击命中前");
    g.Chain(before,g.Test(AllTrue(g,OwnSource(g,before),TypeIs(g,"skill"),g.Op("eq",FieldNumber(g,before,"attackPayload","攻击附带标记"),g.Const(213)),Is(g,LionHurt))),
      g.Cmd("skillHitStat","二命 · 协同伤害提高 50%",fallback:.5,configure:n=>n.Stat="dmg%"));
    LionBlood(g);
    AddTalent(pkg,"innate",g);
    var a=new SkillCanvas("崇诚之真");
    var loss=Watch(a,"afterLoss","角色损失生命值");
    var heal=a.Group("recovery","崇诚之真 · 生命值与冷却");
    var owner=new AtomicEffects(heal);
    var low=AllTrue(heal,heal.Op("gt",owner.Actor("currentHP"),heal.Const(0)),heal.Op("lt",owner.Actor("hpRatio"),heal.Const(.4),"生命值低于 40%"),
      heal.Op("not",InTime(heal,"崇诚之真")));
    var now=Healing(heal,"崇诚之真",Scale(heal,heal.Query("hp"),.2),"self");
    var more=Healing(heal,"崇诚之真 · 持续治疗",Scale(heal,heal.Query("hp"),.06),"self");
    heal.Chain(heal.Test(low),HaltStatus(heal,"崇诚之真",1200),now,PulseTask(heal,"每两秒继续治疗",120,120,5,more,true));
    a.Chain(loss,a.Test(AllTrue(a,Property(a,loss,"isSelf","target"),a.Op("gt",ReadField(a,loss,"actual","实际损失生命"),a.Const(0)))),a.Invoke("recovery"));
    a.Wire(a.Entry("检查初始生命值","init"),PulseTask(a,"每秒复查低生命值",1,60,36000,a.Invoke("recovery"),true));
    AddTalent(pkg,"a4",a);
  }

  BlueprintNode LionPlace(SkillCanvas g,BlueprintNode life){
    var host=Slot(g,LionArea,g.N("skillHost","放置净焰剑狱",n=>{n.Duration=720;n.Text="replace";n.SpawnY=.8;}));
    var live=Status(g,LionArea,720);
    g.Data(life,live,"duration");g.Data(g.Op("add",life,g.Const(1)),host,"duration");
    g.Data(g.Get(LionPosition),host,"offsetY");
    var panel=Part(g,"skillCaptureStats","记录领域面板");
    var save=Slot(g,LionArea,g.N("skillStorePanel","留存领域面板"));g.Wire(panel,save,"stored","stored");
    var value=LionFlat(g,false,TalentBy(g,1,2,"协同攻击生命倍率"));
    g.Wire(host,Steps(g,live,panel,save,g.Write(LionSeed,value),g.Set(LionTimeLeft,0)),"in","created");
    return host;
  }
  static BlueprintNode LionPickup(SkillCanvas g){
    var left=g.Op("add",g.Query("status",LionArea,"剩余帧"),g.Const(24),"回收时延长 24 帧");
    var wait=g.Op("max",g.Const(0),g.Query("status",LionCD,"剩余协同冷却"));
    var pick=Steps(g,g.Write(LionTimeLeft,left),g.Write(LionWait,wait),g.Timer(1,"回收剑狱",Steps(g,Status(g,LionArea,0),End(g,LionArea)),"independent"));
    var reduce=If(g,AllTrue(g,Is(g,LionGuard),g.Op("not",Has(g,LionGuardCD))),"回收剑狱时减轻赤鬃之血",
      Steps(g,HaltStatus(g,LionGuardCD,120),HaltStatus(g,LionGuard,360)));
    return Seq(g,reduce,pick);
  }
  BlueprintNode LionRestore(SkillCanvas g,bool swap=false){
    var place=LionPlace(g,g.Get(LionTimeLeft));
    var gate=Status(g,LionCD,1);g.Data(g.Get(LionWait),gate,"duration");
    return If(g,Is(g,LionTimeLeft),"恢复已收回的净焰剑狱",g.Timer(swap?46:1,"重新放置",
      swap?place:Steps(g,gate,place),swap?"independentCharacter":"independent"));
  }
  void LionSkill(SkillCanvas g,BlueprintNode motion,CastData p){
    LionVars(g);
    var recast=AllTrue(g,Has(g,LionArea),g.Op("not",Is(g,LionRecast)));
    var chain=g.Op("or",recast,LionBoxing(g),"本次为接续动作");
    g.Data(chain,motion,"followup");g.Data(chain,motion,"keepCooldown");
    LionTiming(g,motion,p.Length,p.Queue,recast);
    var initial=ActionHit(g,"熔铁流狱",p.Hits[0],"skill","熔铁流狱",flat:LionFlat(g,false));
    var area=LionPlace(g,g.Const(720));
    var gold=If(g,AllTrue(g,Is(g,LionGuard),g.Op("not",InTime(g,LionGoldCD))),"仅净焰昂藏赋予熔金铸躯",
      Steps(g,Status(g,LionGold,540),Status(g,LionGoldCD,1080)));
    var open=Steps(g,g.Set(LionHurt,0),g.Set(LionRecast,0),g.Write(LionPosition,g.Const(.8)),initial,Status(g,LionCD,21),
      g.Timer(21,"首次命中后一帧放置",area,"independent"));
    var load=Slot(g,LionArea,g.N("skillLoadPanel","沿用上一次剑狱面板"));
    var h=Spell(1,0,"pyro",6,40,50) with{Y=.5,Factor=.01,Halt=1.2};
    var second=ActionHit(g,"剑域炽焰",h,"skill","剑域炽焰",stored:load,flat:LionFlat(g,false));
    var size=g.Op("add",g.Get(LionTimeLeft),g.Choose(Is(g,LionSecond),g.Const(360),g.Const(0)),"二命额外延长六秒");
    var hold=Status(g,LionCD,40);g.Data(g.Op("add",g.Const(40),g.Get(LionWait)),hold,"duration");
    var renew=Steps(g,g.Set(LionRecast,1),load,second,g.Write(LionPosition,g.Const(.5)));
    var change=Steps(g,hold,g.Timer(41,"重新展开剑狱",LionPlace(g,size),"independent"));
    g.Chain(g.Entry("熔铁流狱","begin"),If(g,LionBoxing(g),"爆发时改为炎咆连打",LionHasten(g),
      If(g,recast,"剑域炽焰",Seq(g,renew,Seq(g,LionPickup(g),change)),Seq(g,gold,open))));
  }

  static BlueprintNode LionDelay(SkillCanvas g){
    var count=g.Get(LionCount);
    return g.Choose(g.Op("le",count,g.Const(1)),g.Const(30),
      g.Choose(g.Op("eq",count,g.Const(2)),g.Const(28),g.Const(27)),"炎咆连打 · 下次出拳间隔");
  }
  static BlueprintNode LionHasten(SkillCanvas g){
    var timer=Slot(g,LionClock,g.N("skillRetime","炎咆连打 · 重排下一击"));
    g.Data(g.Choose(Has(g,LionKicks),g.Const(46),LionDelay(g)),timer,"duration");
    return timer;
  }
  static void LionTiming(SkillCanvas g,BlueprintNode motion,int length,int queue,BlueprintNode recast=null){
    var boxing=LionBoxing(g);var kick=Has(g,LionKicks);var gap=LionDelay(g);
    void Choice(string name,int ordinary,int renew,int end){
      var outside=recast==null?g.Const(ordinary):g.Choose(recast,g.Const(renew),g.Const(ordinary));
      var value=g.Choose(boxing,g.Choose(kick,g.Const(end),gap),outside,"炎咆连打 · "+name);
      g.Data(value,motion,name);
    }
    Choice("length",length,74,76);Choice("queue",queue,44,46);
    var cancel=new Dictionary<string,int>{{"skill",45},{"burst",45},{"dash",45},{"jump",49},{"swap",44}};
    var finish=new Dictionary<string,int>{{"skill",71},{"dash",73},{"jump",73},{"swap",46}};
    foreach(var k in cancel.Keys)motion.Timing.Cancel.TryAdd(k,length);
    foreach(var (key,v) in motion.Timing.Cancel)Choice("after_"+key,v,cancel.GetValueOrDefault(key,74),finish.GetValueOrDefault(key,76));
  }
  static void LionNormal(SkillCanvas g,BlueprintNode motion,StepData step){
    g.Resource(LionCount,36);
    LionTiming(g,motion,step.Length,step.Queue);
    var keep=g.Op("add",g.Query("normalIndex"),g.Const(1),"炎咆连打不推进普通攻击");
    g.Data(g.Choose(LionBoxing(g),keep,g.Const(0)),motion,"nextNormal");
    g.Chain(g.Entry("普通攻击输入","begin"),g.Test(LionBoxing(g),"炽鬃之狮期间"),LionHasten(g));
  }
  BlueprintNode LionBlow(SkillCanvas g,bool kick){
    string title=kick?LionKicks:"炽鬃拳";
    var punches=casts.Value[id]["burst"].Hits;
    var h=(kick?punches[^1]:punches[0]) with{At=0};
    var flat=LionFlat(g,true,TalentBy(g,2,kick?3:1,title+"生命倍率"));
    var launch=ActionHit(g,title,h,"burst",title,flat:flat,rate:TalentBy(g,2,kick?2:0,title+"攻击倍率"),keepCallbacks:true);
    var heal=Healing(g,LionFourth,Scale(g,g.Query("hp"),.025,"生命值上限的 2.5%"),"self");
    var four=If(g,AllTrue(g,Is(g,LionFourth),g.Op("not",Has(g,LionFourth))),"四命 · 每 12 帧一次",
      Steps(g,HaltStatus(g,LionFourth,12),g.Cmd("skillEnergy","恢复元素能量",LionFourth,1.5),heal));
    if(kick)g.Respond(launch,"contact",four);
    else{
      var crit=AllTrue(g,Is(g,LionSix),g.Op("lt",g.Get(LionLevel),g.Const(4)),g.Op("not",Has(g,LionSix)));
      var extend=g.Cmd("skillExtend","炽鬃之狮延长半秒",LionTime,configure:n=>n.Duration=30);
      var six=Steps(g,Critical(g,launch),g.Test(crit,"六命 · 暴击后至多延长四次"),HaltStatus(g,LionSix,12),g.Add(LionLevel,1),extend);
      g.Respond(launch,"contact",Seq(g,four,six));
    }
    return launch;
  }
  void LionBurst(SkillCanvas g){
    LionVars(g);
    BlueprintNode Stop()=>Slot(g,LionClock,g.N("skillStopCycle","结束炎拳计时"));
    var punch=LionBlow(g,false);
    // Retiming during a dash can move the hit beyond the input window.
    // Once scheduled it remains the finisher even after the window closes.
    g.Resource(LionPending,2);g.Resource(LionPunchPending,1);
    var gate=Status(g,LionCD,1);g.Data(g.Get(LionWait),gate,"duration");
    var early=If(g,AllTrue(g,Same(g,LionPending,2),Is(g,LionTimeLeft)),"提前焚落踢先恢复净焰剑狱",
      Steps(g,gate,LionPlace(g,g.Get(LionTimeLeft))));
    // Close the kick window before an input later in the impact frame.
    var finisher=Seq(g,early,Steps(g,g.Set(LionPending,0),Status(g,LionKicks,0),LionBlow(g,true),Stop(),LionRestore(g)));
    var last=Slot(g,LionClock,g.N("skillRetime","最后一拳后转为焚落踢"));
    g.Data(g.Const(46),last,"duration");
    var more=Steps(g,punch,If(g,Has(g,LionTime),"炽鬃之狮仍在持续",g.Add(LionCount,1),
      Steps(g,g.Set(LionPunchPending,0),g.Set(LionPending,1),HaltStatus(g,LionKicks,46),last)));
    var next=If(g,Is(g,LionPending),"焚落踢",finisher,more);
    var cycle=Slot(g,LionClock,PulseTask(g,"炽鬃拳 · 自动出拳",0,50,32,If(g,HasFront(g),"仍在前台",next,Stop())));
    var first=Steps(g,g.Set(LionPunchPending,1),g.Set(LionCount,0),g.Set(LionPending,0),HaltStatus(g,LionTime,246),cycle);
    var start=g.Timer(105,"爆发第 105 帧开始出拳",first,"independent");
    var save=If(g,Has(g,LionArea),"收回净焰剑狱",LionPickup(g));
    g.Chain(g.Entry("炎啸狮子咬","begin"),g.Set(LionLevel,0),g.Set(LionTimeLeft,0),Seq(g,save,start));
    g.Chain(g.Entry("退场","swap"),g.Set(LionPunchPending,0),g.Test(LionBoxing(g)),Status(g,LionTime,0),Stop(),LionRestore(g,true));
    var change=Watch(g,"animation","动作状态改变");
    var jump=new AtomicEffects(g).StateIs(change,"nextState","jump");
    var cancel=AllTrue(g,OwnSource(g,change),jump,Has(g,LionTime),g.Op("not",Has(g,LionJump)));
    g.Chain(change,g.Test(cancel,"跳跃提前结束爆发"),g.Set(LionPunchPending,0),Status(g,LionTime,0),Stop(),
      If(g,Is(g,LionTimeLeft),"恢复收回的净焰剑狱",LionPlace(g,g.Get(LionTimeLeft))));
  }

  const string LionJump="炎咆连打 · 冲刺后腾跃",LionGuard="不吝佑助",LionGuardCD="不吝佑助 · 触发间隔",
    LionRed="赤鬃之血",LionPain="赤鬃之血 · 周期",LionLoss="赤鬃之血 · 正在结算",LionTicks="赤鬃之血 · 分摊剩余次数",LionGold="熔金铸躯",LionGoldCD="熔金铸躯 · 触发间隔";
  void LionMovement(J pkg){
    var d=new SkillCanvas("炽鬃之狮 · 冲刺");
    var move=d.Motion(7,new(){["jump"]=7});
    var boxing=Has(d,LionTime);
    var delay=d.Choose(boxing,d.Const(7),d.Const(22),"炎拳期间冲刺后允许提前腾跃");
    d.Data(delay,move,"queue");d.Data(delay,move,"after_jump");
    d.Chain(d.Entry("冲刺","begin"),d.Test(boxing),Status(d,LionJump,17));
    Bind(pkg,"dash",d,22);
    var j=new SkillCanvas("炽鬃之狮 · 腾跃转焚落踢");
    var kick=j.Motion(46,new(){["skill"]=71,["dash"]=73,["jump"]=73,["swap"]=46});
    var able=AllTrue(j,Has(j,LionTime),Has(j,LionJump));
    j.Data(j.Op("not",able),kick,"defaultMove");
    var clock=Slot(j,LionClock,j.N("skillRetime","转为焚落踢"));j.Data(j.Const(46),clock,"duration");
    j.Resource(LionPending,2);j.Resource(LionPunchPending,1);
    j.Chain(j.Entry("冲刺后跳跃","begin"),j.Set(LionPunchPending,0),j.Set(LionPending,2),Status(j,LionTime,0),Status(j,LionJump,0),HaltStatus(j,LionKicks,46),clock);
    Bind(pkg,"jump",j,76);
  }
  void LionBlood(SkillCanvas g){
    g.Resource(LionRed,10000000).Real=true;FlagInputs(g,LionLoss);g.Resource(LionTicks,10);
    var inside=AllTrue(g,InTime(g,LionArea),LionNearby(g,"active"));
    var baseGuard=StancePoise(g,LionArea,30,inside);baseGuard.Who="active";
    var shield=StancePoise(g,LionGold,100,AllTrue(g,inside,InTime(g,LionGold)));shield.Who="active";
    g.Chain(g.Entry("登记领域内前台抗打断","init"),baseGuard,shield);
    g.Observe("赤鬃之血 · 待承担伤害",g.Get(LionRed));
    g.Observe("赤鬃之血 · 剩余次数",g.Get(LionTicks));
    foreach(var (key,label) in new[]{(LionArea,"净焰剑狱 · 剩余帧"),(LionGold,"熔金铸躯 · 剩余帧"),("崇诚之真","崇诚之真 · 冷却帧")})
      g.Observe(label,g.Op("max",g.Const(0),g.Query("status",key)));
    var loss=Watch(g,"beforeLoss","外来伤害扣除生命前");
    var amount=ReadField(g,loss,"amount","减免前的实际受伤量");
    var rate=TalentBy(g,1,3,"承伤比例");
    var valid=AllTrue(g,Property(g,loss,"isActive"),Has(g,LionArea),g.Op("not",Is(g,LionLoss)),LionNearby(g,"active"),
      g.Op("gt",amount,g.Const(0)),g.Op("lt",g.Get(LionRed),Scale(g,g.Query("hp"),2)));
    var start=g.Test(valid,"剑狱有效且未达赤鬃之血累计上限");
    var add=g.Change(LionRed,g.Op("multiply",amount,rate,"本次承伤量"));
    var mitigate=g.Cmd("skillMitigate","净焰剑狱分担伤害",value:rate);
    var renew=g.Set(LionTicks,10);
    var stop=Slot(g,LionPain,g.N("skillStopCycle","赤鬃之血结束"));
    var burst=AllTrue(g,HasFront(g),g.Op("eq",new AtomicEffects(g).Actor("motionState"),new AtomicEffects(g).StateMenu("burst"),"正在施放元素爆发"));
    var tick=g.Op("divide",g.Get(LionRed),g.Op("max",g.Const(1),g.Get(LionTicks)),"待承担伤害均分至剩余次数");
    var reduced=g.Choose(Has(g,LionGuard),Scale(g,tick,.4),tick,"不吝佑助 · 伤害降低 60%");
    var hurt=g.Cmd("skillDrain",LionRed,LionRed,value:reduced,configure:n=>{n.Shared=true;n.Who="self";});
    var take=If(g,g.Op("not",burst),"爆发无敌期间免伤",Steps(g,g.Set(LionLoss,1),hurt,g.Set(LionLoss,0)));
    var settle=Steps(g,g.Change(LionRed,Scale(g,tick,-1)),g.Add(LionTicks,-1),g.Test(g.Op("not",Is(g,LionTicks)),"十次结清"),stop);
    var pulse=Slot(g,LionPain,PulseTask(g,"受击后第 6 帧开始，每秒一次",6,60,36000,Seq(g,take,settle),true));
    var clock=If(g,g.Op("not",Is(g,LionTicks)),"首次承伤时启动周期",pulse);
    g.Chain(loss,TestField(g,loss,"external","外来伤害"),start,add,mitigate,Seq(g,clock,renew));
  }
}
