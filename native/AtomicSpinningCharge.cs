namespace Rotation;

sealed partial class AtomicActors {
  // The full channel length is sampled once. Payment is deferred to each
  // tick and the last strike uses the same count even if stamina changes.
  void SpinningCharge(J pkg,StepData step){
    const string loops="本次重击循环次数";
    var root=new SkillCanvas(Title(0)+" · 持续重击");
    int maximum=id=="diluc"?16:10;
    root.Resource(loops,maximum,0,false,true);
    var motion=root.Motion(step.Queue,new(step.Frames));
    motion.Timing.ChargeMode="free";
    if(id=="razor")root.Data(root.Op("not",Has(root,Fang),null,"雷牙期间无法使用重击"),motion,"canStart");
    pkg["actor"]["stamina"]=0;
    var hint=id=="diluc"?"持续重击段数，1 至 10。解锁永不休止后上限为 16。":"持续重击段数，1 至 10。";
    var n=Param(root,"hits","循环次数",hint+"每次消耗半秒体力，结束时额外施放终结斩。",1);
    var cap=root.Const(10,"五秒重击");
    if(id=="diluc")cap=root.Choose(HasAsc(root,1),root.Const(maximum),cap,"永不休止 · 最长八秒");
    var count=root.Op("min",cap,root.Op("max",root.Const(1),root.Op("floor",n)),"持续时间允许的循环数");
    BlueprintNode BaseCost(SkillCanvas g){
      var cost=g.Const(20,"每半秒基础体力");
      if(id=="xinyan")cost=g.Choose(ConsAt(g,6),Scale(g,cost,.7,"地狱里摇摆 · 体力消耗降低 30%"),cost);
      if(id=="diluc")cost=g.Choose(HasAsc(g,1),Scale(g,cost,.5,"永不休止"),cost);
      return cost;
    }
    // The player scales the admission requirement once. Budget and manual
    // debits use the adjusted cost, evaluated when each operation runs.
    BlueprintNode Cost(SkillCanvas g,BlueprintNode basic)=>g.Op("multiply",basic,g.Query("chargeStaminaFactor"),"半秒重击消耗");
    var need=BaseCost(root);
    var cost=Cost(root,need);
    var affordable=root.Op("floor",root.Op("divide",root.Query("stamina"),root.Op("max",cost,root.Const(.001))));
    var limit=root.Choose(root.Op("gt",cost,root.Const(0)),affordable,count,"体力可维持次数");
    var actual=root.Op("min",count,limit,"实际循环次数");
    if(id=="danica"){
      AnchorValues(root);
      root.Data(root.Op("or",root.Op("not",InTime(root,Anchor)),InTime(root,CleanOrder)),motion,"canStart");
      need=root.Choose(InTime(root,CleanOrder),root.Const(0),need,"御令不消耗体力");
    }
    root.Data(need,motion,"staminaNeed");
    // The normal-attack stat also includes buffs restricted to normals.
    // Only effects explicitly granting charged-attack speed apply here.
    const string opening="持续重击 · 起手帧",stride="持续重击 · 间隔帧";
    bool timed=id is "beidou" or "xinyan";
    var begin=root.Entry("起手锁定段数","begin");
    var save=root.Write(loops,actual);
    root.Wire(begin,save);
    BlueprintNode length;
    if(timed){
      root.Resource(opening,30,0,false,true);
      root.Resource(stride,30,0,false,true);
      var on=Has(root,id=="beidou"?TideA4+" · 重击提速":RaveHaste);
      var bonus=root.Const(id=="beidou"?.15:.12,"重击攻击速度提升");
      var gap=root.Choose(on,AdjustAttackTime(root,root.Const(30),bonus),root.Const(30),"本次重击间隔");
      var first=gap;
      if(id=="beidou"){
        var input=Param(root,"windup","霹雳连霄起手帧","满档捉浪且已解锁霹雳连霄时，重击首段延迟 1 至 30 帧，默认暂估 15 帧。",15);
        var delay=root.Op("min",root.Const(30),root.Op("max",root.Const(1),root.Op("floor",input)));
        first=root.Choose(on,delay,gap,"霹雳连霄缩短准备时间");
      }
      root.Chain(save,root.Write(opening,first),root.Write(stride,gap));
      length=root.Op("add",LastSpin(root,actual,first,gap),root.Const(50,"终结斩与收招"));
    }else length=root.Op("add",Scale(root,actual,30,"每段 30 帧"),root.Const(50,"终结斩与收招"));
    if(id=="danica")length=root.Choose(InTime(root,CleanOrder),root.Const(78),length,"御令转换为荡除");
    root.Data(length,motion,"length");root.Data(length,motion,"queue");
    var g=root.Cue("spin","循环发射与终结斩",0,false,"channel","持续重击");
    BlueprintNode Radius(int i)=>id=="kaveh"?g.Choose(Has(g,Dome),g.Const(i==0?3.1:3.6),g.Const(step.Hits[i].Width),"天穹扩大重击范围"):null;
    var hit=ActionHit(g,"持续重击",step.Hits[0] with{Delay=0,Snapshot=0},"charge","持续重击",radius:Radius(0),keepCallbacks:id=="beidou");
    var end=ActionHit(g,"终结斩",step.Hits[1] with{Delay=0,Snapshot=0},"charge","终结斩",radius:Radius(1),keepCallbacks:id=="beidou");
    var pay=g.Cmd("skillSpendStamina","按段消耗体力",value:Cost(g,BaseCost(g)));
    var debit=PulseTask(g,"首击前 12 帧扣体力",18,30,maximum,pay);
    var cycle=PulseTask(g,"持续挥击",30,30,maximum,hit);
    var total=g.Get(loops);
    g.Data(total,debit,"count");g.Data(total,cycle,"count");
    var final=g.Timer(66,"终结帧",end);
    BlueprintNode last;
    if(timed){
      var first=g.Get(opening);
      var interval=g.Get(stride);
      g.Data(first,cycle,"first");
      g.Data(g.Op("max",g.Const(1),g.Op("subtract",first,g.Const(12))),debit,"first");
      g.Data(interval,debit,"interval");g.Data(interval,cycle,"interval");
      last=LastSpin(g,total,first,interval);
    }else last=Scale(g,total,30);
    g.Data(g.Op("add",last,g.Const(36,"最后一段到终结斩间隔")),final,"delay");
    if(id=="danica")If(g,InTime(g,CleanOrder),"清扫御令",AnchorSweep(g,true),Steps(g,debit,cycle,final));
    else g.Chain(debit,cycle,final);
    Install(pkg,"charge",root,step);
  }
  static BlueprintNode LastSpin(SkillCanvas g,BlueprintNode count,BlueprintNode first,BlueprintNode gap)=>
    g.Op("add",first,g.Op("multiply",g.Op("subtract",count,g.Const(1)),gap),"最后一段命中帧");
}
