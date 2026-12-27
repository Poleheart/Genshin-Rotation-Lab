namespace Rotation;

sealed partial class AtomicActors {
  const string Training="标准动作",TKOpen="动能标示 · 本轮有效",TKDrain="动能标示 · 夜魂消耗",TKC1="万事从来开头难",TKC2="偷懒是健身大忌",TKC4="循序渐进是关键",TKC6="「沃陆之邦」的训教",
    TKA1="强化抗阻练习",TKA4="动能梯度测验",TKFast="雷霆飞缒 · 快速出招",TKInit="夜魂加持 · 入场点数",TKRequest="夜魂加持 · 入场序号",
    TKCost="万事从来开头难 · 累计消耗（0.1 点）",TKWait="万事从来开头难 · 回能间隔",TKBurst="动能标示",TKRestore="标准动作 · 增强回复",
    TKDelay="标准动作 · 触发间隔",TKWarm="热身效应",TKHeal="热身效应 · 治疗间隔",TKTravel="动能标示 · 移动距离",
    TKBonus="动能标示 · 攻击力提升",TKReserve="循序渐进 · 回复次数",TKUsed="循序渐进 · 本轮已触发",
    TKOverflow="动能标示 · 溢出量",TKGain="动能标示 · 本秒回复";
  static void TrainingTraits(J pkg)=>TalentFlags(pkg,("a1",TKA1),("a4",TKA4),("c1",TKC1),("c2",TKC2),("c4",TKC4),("c6",TKC6));
  static void TrainingVars(SkillCanvas g){
    FlagInputs(g,TKA1,TKA4,TKC1,TKC2,TKC4,TKC6,TKRestore,TKOpen);
    g.Resource(TKInit,54);g.Resource(TKRequest,999999);
  }
  static void TrainingMotion(SkillCanvas g,BlueprintNode m,StepData p,bool normal){
    TrainingVars(g);
    var fast=Has(g,TKFast);
    var swift=normal?fast:g.Op("or",fast,Night(g),"夜魂加持期间强化重击");
    var after=new Dictionary<string,int>{{"attack",32},{"burst",24},{"dash",30},{"jump",27},{"swap",31}};
    void Change(string key,int a,int b)=>g.Data(g.Choose(swift,g.Const(b),g.Const(a),"雷霆飞缒或常态"),m,key);
    Change("length",p.Length,33);Change("queue",p.Queue,24);
    foreach(string key in p.Frames.Keys.Union(after.Keys)){
      m.Timing.Cancel.TryAdd(key,p.Length);
      Change("after_"+key,p.Frames.GetValueOrDefault(key,p.Length),after.GetValueOrDefault(key,33));
    }
    if(normal){
      g.Data(fast,m,"normalAsCharge");g.Data(g.Op("not",fast),m,"speed");
      g.Data(g.Choose(fast,g.Const(1),g.Const(0)),m,"nextNormal");
    }else{
      g.Data(fast,m,"chargePass");
      var cost=g.Choose(fast,g.Const(0),g.Const(p.Cost),"快速出招不消耗体力");
      g.Data(cost,m,"stamina");g.Data(cost,m,"staminaNeed");
    }
  }
  BlueprintNode SwiftFlight(SkillCanvas g,BlueprintNode plain,bool normal){
    var h=Spell(1,0,"electro",2.5,25,120,1,25,"primary") with{Y=.5,Nightsoul=true,NoInfusion=true,Halt=3,Factor=.01};
    var hit=ActionHit(g,"雷霆飞缒",h,"charge","重击",rate:TalentBy(g,1,0,"雷霆飞缒倍率"),keepCallbacks:true);
    FirstResponse(g,hit,If(g,Is(g,TKA1),TKA1,HaltStatus(g,Training,900)));
    var available=normal?Has(g,TKFast):g.Op("or",Has(g,TKFast),Night(g));
    return If(g,available,"强化为雷霆飞缒",Steps(g,Status(g,TKFast,0),hit),plain);
  }
  static BlueprintNode TrainingEnter(SkillCanvas g,int amount)=>Steps(g,g.Set(TKInit,amount),g.Add(TKRequest,1));
  static BlueprintNode TrainingEnd(SkillCanvas g)=>Steps(g,g.Cmd("skillNightEnd","退出夜魂加持"),g.Cmd("skillNightClear","清空夜魂"),
    Status(g,TKBurst,0),Status(g,Training,0),g.Set(TKRestore,0),g.Set(TKOpen,0),StopSample(g,TKDrain));
  static BlueprintNode TrainingUse(SkillCanvas g,BlueprintNode cost){
    var can=AllTrue(g,Is(g,TKC1),g.Op("not",Has(g,TKWait)));
    var refund=Steps(g,g.Cmd("skillEnergy","回复 15 点元素能量",TKC1,15),g.Set(TKCost,0),HaltStatus(g,TKWait,1080));
    var count=If(g,can,TKC1,Steps(g,g.Change(TKCost,Scale(g,cost,10,"按十分之一点计数")),If(g,g.Op("ge",g.Get(TKCost),g.Const(60)),"累计消耗六点",refund)));
    var exit=If(g,g.Op("le",g.Query("nightPoints"),g.Const(.2)),"夜魂耗尽",TrainingEnd(g));
    return ChainParts(g,g.Cmd("skillNightSpend","消耗夜魂值",value:cost),count,exit);
  }
  static void TrainingPool(SkillCanvas g){
    g.Resource(TKCost,160);
    var ready=g.Entry("战技与元素爆发共用加持","change",variable:TKRequest);
    var leave=AllTrue(g,Night(g),g.Op("not",Has(g,TKBurst)));
    g.Wire(g.Entry("切换角色","swap"),If(g,leave,"无动能标示时退出加持",TrainingEnd(g)));
    var drain=Steps(g,g.Test(Night(g),"夜魂加持持续中"),TrainingUse(g,g.Const(.6)));
    var clock=Slot(g,TKDrain,PulseTask(g,"夜魂持续消耗",6,6,36000,drain,true));
    g.Chain(ready,g.Cmd("skillNightLimit","夜魂值上限",fallback:54),g.Cmd("skillNightBegin","进入夜魂加持",value:g.Get(TKInit)),clock);
    var move=Watch(g,"actionStart","冲刺与冲刺起跳");
    var kind=FieldNumber(g,move,"kind","本次动作");
    var dash=g.Op("eq",kind,g.Const(8,"冲刺"));
    var jump=g.Op("and",g.Op("eq",kind,g.Const(9,"跳跃")),g.Op("gt",g.Query("priorAction","dash"),g.Const(0)),"冲刺后跳跃");
    var cost=g.Choose(dash,g.Const(10),g.Const(6),"冲刺十点、接跳跃六点");
    g.Chain(move,g.Test(AllTrue(g,OwnSource(g,move),Night(g),g.Op("or",dash,jump)),"本人处于加持期间"),TrainingUse(g,cost));
  }
  void KineticSkill(SkillCanvas root,CastData p){
    TrainingVars(root);TrainingPool(root);
    var self=root.Choose(InTime(root,Training),root.Const(.2),root.Const(0),"标准动作 · 攻击力提高");
    var share=root.Choose(AllTrue(root,Is(root,TKC2),Is(root,TKA1),Has(root,Training)),root.Const(.3),root.Const(0),"二命 · 其他队员攻击力提高");
    var team=GiveStat(root,TKC2,"atk%",share);Target(root,team,"others");
    root.Chain(root.Entry("强化抗阻练习","init"),GiveStat(root,Training,"atk%",self),team);
    foreach(var evt in new[]{"nightsoulGenerate","nightsoulConsume"}){
      var use=Watch(root,evt,evt=="nightsoulGenerate"?"队员恢复夜魂":"队员消耗夜魂");
      var ready=AllTrue(root,Property(root,use,"isActive","source"),Has(root,Training),Is(root,TKA1),root.Op("not",Has(root,TKDelay)));
      root.Chain(use,root.Test(ready,"场上角色且间隔已过"),HaltStatus(root,TKDelay,168),root.Set(TKRestore,1));
    }
    root.Chain(Watch(root,"nightsoulBurst","队伍触发夜魂迸发"),root.Test(Is(root,TKA4),TKA4),HaltStatus(root,TKWarm,600));
    var g=root.Cue("rush",Title(1),0,false,"hits","元素战技");
    var hit=ActionHit(g,Title(1),p.Hits[0],"skill","元素战技",boxLength:SweepReach(g));
    Seq(g,Rush(g,9),hit);
    FirstResponse(g,hit,g.Cmd("skillParticle","产生四枚雷元素微粒",Title(1),4,configure:n=>n.Element="electro"));
    g.Chain(hit,HaltStatus(g,TKFast,300),g.Timer(3,"战技获得 54 点夜魂值",TrainingEnter(g,54),"independent"));
  }
}
