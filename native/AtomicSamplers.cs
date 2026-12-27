namespace Rotation;

sealed partial class AtomicActors {
  const string PlayGeo="岩元素采样 · 周期",BenchTime="源音采样 · 强化期间",SlideLong="永夜的祝福 · 延长计时",
    RollStarted="刃轮巡猎 · 开始次数";
  static BlueprintNode SampleInParty(SkillCanvas g,string el){
    if(el=="geo")return g.Op("lt",Converted(g),g.Const(3),"存在未转化的岩元素采样");
    return g.Op("gt",NumberOf(g,TeamOf(g,el),"相应元素队员数"),g.Const(0),"存在"+ActorOps.AuraName(el)+"采样");
  }
  BlueprintNode PlaySample(SkillCanvas g,string el){
    var amount=Scale(g,TalentBy(g,1,1,"抗性降低比例"),-1,"转为负值");
    var key=Samples+" · "+ActorOps.AuraName(el);
    var apply=g.Cmd("skillResist",key,key,value:amount,configure:n=>{n.Element=el;n.Duration=60;n.Hitlag=true;n.Shared=true;});
    g.Wire(ScreenSet(g,"enemies",10,"中心在 10 米内的敌人"),apply,"objects","objects");
    var play=SampleInParty(g,el);
    if(el=="geo")play=g.Op("and",play,g.Op("not",Is(g,RollC2)),"二命岩采样由常驻周期维护");
    return If(g,play,"激活"+ActorOps.AuraName(el)+"采样",apply);
  }
  static BlueprintNode StopSample(SkillCanvas g,string slot)=>Slot(g,slot,g.N("skillStopCycle","停止"+slot));
  void SampleConcert(SkillCanvas root){
    var all=root.Group("all","对每一种激活的采样各降低一次抗性");
    var changes=new[]{"geo","cryo","hydro","electro","pyro"}.Select(k=>PlaySample(all,k)).ToList();
    changes.Aggregate((a,b)=>Seq(all,a,b,"下一种采样"));
    var repeat=root.Group("play","立即更新并跟随当前场上角色计时");
    var emit=If(repeat,Has(repeat,Samples),"激活期间更新抗性",repeat.Invoke("all"),StopSample(repeat,RollMusic));
    var clock=PulseTask(repeat,"在场队员的 18 帧",18,18,51,emit);
    Target(repeat,clock,"active","clock");
    repeat.Chain(repeat.Invoke("all"),Slot(repeat,RollMusic,clock));
    root.Chain(root.Entry("满额激活","change",variable:Concert),Status(root,Samples,900),root.Invoke("play"));
    root.Chain(Watch(root,"swapIn","换人后立即采样"),root.Test(Has(root,Samples),"激活期间"),root.Invoke("play"));
    var geo=root.Group("geo","刃轮巡猎 · 岩元素采样");
    var enabled=geo.Op("and",Night(geo),geo.Op("not",Has(geo,Samples)),"常规采样未接管");
    var pulse=If(geo,enabled,"保持岩采样",PlaySample(geo,"geo"),StopSample(geo,PlayGeo));
    var start=Slot(geo,PlayGeo,PulseTask(geo,"岩采样 · 每 18 帧",18,18,90,pulse,true));
    geo.Chain(geo.Test(enabled),geo.Test(geo.Op("not",Is(geo,RollC2)),"未解锁二命"),
      geo.Test(SampleInParty(geo,"geo")),Seq(geo,PlaySample(geo,"geo"),start));
  }
  static BlueprintNode SlideUse(SkillCanvas g,double amount){
    var cost=g.Choose(Is(g,RollC1),g.Const(amount*.7),g.Const(amount),"一命 · 消耗降低 30%");
    var state=new AtomicEffects(g);
    var move=state.Actor("motionState");
    var striking=new[]{"normal","plunge"}.Select(k=>g.Op("eq",move,state.StateMenu(k))).Aggregate((a,b)=>g.Op("or",a,b,"正在普攻或下落"));
    return Steps(g,g.Test(Night(g)),g.Test(g.Op("not",Has(g,Carnival)),"夜魂消耗未暂停"),
      g.Cmd("skillNightSpend","消耗夜魂值",value:cost),g.Test(g.Op("not",CanSkate(g)),"耗尽夜魂值"),
      g.Test(g.Op("not",striking),"攻击中延后结束"),g.Add(SlideStop,1));
  }
  static void SlideLifecycle(SkillCanvas root){
    var exit=root.Group("exit","结束刃轮巡猎 · 恢复自然回复并重置普攻");
    exit.Chain(exit.Test(Night(exit),"处于夜魂加持"),exit.Cmd("skillNightEnd","退出夜魂加持"),
      exit.Cmd("skillNightClear","清空夜魂值"),exit.Cmd("skillUseCD","元素战技开始冷却","skill",420),
      exit.Cmd("skillSetNormal","重置普攻段数",fallback:1),exit.Cmd("skillStamRelease","解除体力恢复限制",Slide),
      Status(exit,Carnival,0),exit.Set(SlideLong,0),StopSample(exit,SlideClock));
    // Animation removal follows hitlag and attack speed. The nominal end of
    // the attack timeline may occur several frames earlier.
    var removed=Watch(root,"animation","实际普攻动作结束");
    root.Chain(removed,root.Test(OwnSource(root,removed)),root.Test(new AtomicEffects(root).StateIs(removed,"prevState","normal")),
      root.Test(root.Op("not",CanSkate(root)),"夜魂耗尽"),root.Invoke("exit"));
    root.Wire(root.Entry("换人退场","swap"),root.Invoke("exit"));
    root.Wire(root.Entry("动作结束或耗尽","change",variable:SlideStop),root.Invoke("exit"));
    root.Chain(root.Entry("下一段普通攻击前","preAttack"),root.Test(root.Op("not",CanSkate(root)),"已无法刃轮巡猎"),root.Invoke("exit"));
    var limit=root.Group("deadline","检查夜魂值时间限制");
    var state=new AtomicEffects(limit);
    var moving=state.Actor("motionState");
    var inside=limit.Op("or",limit.Op("eq",moving,state.StateMenu("normal")),limit.Op("eq",moving,state.StateMenu("plunge")),"攻击中延后结束");
    limit.Chain(limit.Test(Night(limit)),If(limit,inside,"等待本次攻击结束",limit.Cmd("skillNightClear","耗尽剩余夜魂值"),limit.Invoke("exit")));
    var check=root.Group("timeout","检查永夜的祝福是否暂停计时");
    check.Chain(check.Test(Night(check)),If(check,Is(check,SlideLong),"延后五秒",check.Timer(300,"永夜的祝福结束",check.Invoke("deadline"),"character"),check.Invoke("deadline")));
    var start=root.Group("enter","突进、切换刃轮并进入夜魂加持");
    var minimum=start.Op("subtract",start.Const(15),start.Query("stamina"),"补足至 15 点");
    var gain=start.Choose(start.Op("ge",start.Query("stamina"),start.Const(15)),start.Const(5),minimum,"体力回复");
    var duration=start.Timer(540,"夜魂值时间限制",start.Invoke("timeout"),"character");
    start.Data(start.Choose(Is(start,RollC1),start.Const(783),start.Const(540),"一命 · 延长 45%"),duration,"delay");
    var periodic=Slot(start,SlideClock,PulseTask(start,"每 6 帧消耗夜魂值",6,6,200,SlideUse(start,.5),true));
    var lockSkill=start.Cmd("skillActionLock","战技再按间隔","音火锻淬",configure:n=>{n.HitTag="skill";n.Duration=61;n.Hitlag=true;n.WaitRecovery=true;});
    start.Chain(lockSkill,start.Cmd("skillStamina","音火锻淬 · 回复体力",value:gain),start.Cmd("skillStamHold","暂停体力自然回复",Slide),
      start.Cmd("skillSetNormal","从第一段开始",fallback:1),start.Cmd("skillNightLimit","设置夜魂值上限",fallback:90),
      start.Cmd("skillNightBegin","进入夜魂加持",fallback:45),duration,periodic,start.Add(RollStarted,1),start.Invoke("geo"));
  }
  static void SlideOtherActions(J pkg){
    var g=new SkillCanvas(Slide+" · 冲刺与腾跃");
    g.Resource(SlideStop,999999);g.Resource(RollC1,1);
    var m=g.Motion(3,new(){["jump"]=3});
    g.Data(g.Op("not",CanSkate(g)),m,"defaultMove");
    g.Data(g.Const(0,"夜魂加持期间不消耗体力"),m,"stamina");
    g.Chain(g.Entry("开始冲刺","begin"),g.Test(CanSkate(g)),SlideUse(g,5));
    // Keep the common jump and airborne-state handler. Only a jump that
    // actually followed a dash costs additional Nightsoul points.
    var ev=Watch(g,"animation","动作切换");
    var p=new AtomicEffects(g);
    var jump=g.Op("and",p.StateIs(ev,"prevState","dash"),p.StateIs(ev,"nextState","jump"),"冲刺后腾跃");
    g.Chain(ev,g.Test(OwnSource(g,ev)),g.Test(jump),g.Test(CanSkate(g)),SlideUse(g,20));
    Bind(pkg,"dash",g,22);
  }
  void RollerSkates(J pkg){
    RollerFourth(pkg);
    SlideOtherActions(pkg);
    var root=new SkillCanvas(Title(1));
    foreach(string k in new[]{RollC1,RollC2,SlideLong})root.Resource(k,1);
    foreach(string k in new[]{RollStarted,Concert,SlideStop})root.Resource(k,999999);
    FormMotion(root,Night(root),new(20,15,new(){["attack"]=19,["dash"]=15,["jump"]=15,["swap"]=19}),new(1,1,new()));
    SampleConcert(root);
    SlideLifecycle(root);
    var g=root.Cue("slide","切换刃轮或结束加持",0,true,"skate","刃轮巡猎");
    var h=Spell(1,0,"geo",.8,6,0,snapshot:6,icd:"skill",kind:"pierce") with{
      Y=1,Center="ownerImpact",Scaling="def",Nightsoul=true,Factor=.01,Deployable=true,Defense=true};
    var hit=ActionHit(g,Title(1),h,"skill","元素战技");
    var particle=g.Cmd("skillParticle","岩元素微粒",Slide,4,configure:n=>{n.Hitlag=true;n.ICD=30;n.Element="geo";});
    g.Respond(hit,"contact",particle);
    If(g,Night(g),"再次按下时结束",g.Invoke("exit"),Seq(g,Rush(g,6,.4),Steps(g,hit,g.Invoke("enter"))));
    Bind(pkg,"skill",root,20);
    RollerTraits(pkg);
  }
}
