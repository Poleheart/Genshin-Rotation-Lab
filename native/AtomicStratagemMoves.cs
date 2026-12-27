namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode StratagemSpend(SkillCanvas g,bool skill){
    var ready=AllTrue(g,Is(g,StratagemC2),Has(g,Strategy),g.Op("not",InTime(g,BladeWait)));
    var arm=If(g,ready,"每 4 秒至多获得一次破邪之刃",Steps(g,Status(g,BladeWait,240),Status(g,BladeReady,240)));
    var refill=Steps(g,g.Set(Longer,1),g.Set(Joy,100));
    var normal=skill?Steps(g,g.Set(Joy,0),g.Set(Contest,0)):g.Set(Contest,0);
    if(skill){
      var extend=If(g,AllTrue(g,Is(g,Longer),g.Op("not",InTime(g,LongerWait))),"六命 · 下一次命中延长奇谋",
        Steps(g,g.Cmd("skillExtend","延长 1.25 秒",Strategy,configure:n=>n.Duration=75),Status(g,LongerWait,420)));
      refill=Seq(g,extend,refill);
    }
    var half=g.Op("ge",Scale(g,g.Get(ContestSpent),2),ContestCap(g),"争胜达到上限一半");
    var rite=If(g,AllTrue(g,TwoWitches(g),half),"魔导秘仪 · 争胜结算",
      g.Add(StratagemMagic,1));
    return ChainParts(g,rite,arm,If(g,AllTrue(g,Is(g,StratagemC6),Has(g,Strategy)),"六命 · 保留争胜并回满欢悦",refill,normal));
  }
  BlueprintNode StratagemCut(SkillCanvas g,bool skill){
    var baseRate=skill?StratagemRate(g,17,"镂骨彻心倍率"):TalentBy(g,2,1,"裁罚遂成倍率");
    var bonus=skill?StratagemRate(g,18,"每点争胜增幅"):TalentBy(g,2,2,"每点争胜增幅");
    var total=g.Op("multiply",baseRate,g.Op("add",g.Const(1),g.Op("multiply",bonus,g.Get(ContestSpent))),"计入争胜的伤害倍率");
    var shot=Hit(g,skill?"镂骨彻心":"元素爆发",skill?"skill":"burst","cryo",total);
    var buff=skill?Is(g,StratagemC6):AllTrue(g,Is(g,StratagemC6),Is(g,StanceAtStart));
    g.Respond(shot,"before",If(g,buff,"六命 · 本次伤害",g.Cmd("skillHitStat","暴击伤害提高 175%",fallback:1.75,configure:n=>n.Stat="cd")));
    return shot;
  }
  static BlueprintNode StratagemRestore(SkillCanvas g)=>g.Cmd("skillEnergy","恢复 15 点元素能量","爱若流光",15);
  void StratagemSkill(J pkg){
    var g=Move(Title(1)+" · 积攒欢悦",43);StratagemVars(g);
    g.Resource(ContestSpent,300,0,false,true);g.Resource(ContestPaid,1,0,false,true);
    var motion=g.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var active=AllTrue(g,Has(g,Strategy),CanSlash(g),g.Op("ge",g.Get(Joy),g.Const(100),"欢悦已满"));
    g.Data(active,motion,"followup");
    g.Data(g.Query("status",Pause,"接续冷却剩余帧"),motion,"followupCD");
    var length=g.Choose(active,g.Const(45),g.Const(43),"本次动作总帧");
    g.Data(length,motion,"length");g.Data(g.Op("subtract",length,g.Const(1)),motion,"queue");
    var panel=new AtomicEffects(g);
    var recover=If(g,Is(g,StratagemC4),"四命 · 进入奇谋",
      If(g,g.Op("lt",panel.Actor("energy"),panel.Actor("maxEnergy")),"能量未满立即恢复",StratagemRestore(g),Status(g,StratagemRefund,900)));
    var start=Steps(g,g.Set(Stage,0),g.Set(Contest,0),g.Set(Joy,0),g.Set(Longer,0),HaltStatus(g,Strategy,Fixed(1,12)*60),recover);
    g.Chain(g.Entry("战技起手","begin"),Status(g,Pause,60),If(g,active,"欢悦已满时接续镂骨彻心",g.Add(Stage,1),start));
    var q=g.Group("repeat","镂骨彻心");
    var hit=StratagemCut(q,true);
    var sample=If(q,q.Op("not",Is(q,ContestPaid)),"首次命中前采样争胜",q.Write(ContestSpent,ContestPayment(q)));
    If(q,Is(q,Stage),"战技接续中",Seq(q,sample,hit));
    FirstResponse(q,hit,Steps(q,q.Test(q.Op("not",Is(q,ContestPaid)),"每次施放仅结算一次"),q.Set(ContestPaid,1),StratagemSpend(q,true)));
    for(int i=0;i<4;i++)g.CallAt("repeat","镂骨彻心 "+(i+1),12+i*6,true,"repeat","接续");
    Bind(pkg,"skill",g,43,Fixed(1,19)*60);
  }
  void StratagemBurst(J pkg){
    var g=Move(Title(2),85);StratagemVars(g);
    g.Doc.Nodes.Single(n=>n.Type=="skillMotion").Timing.EnergyDelay=5;
    g.Resource(ContestSpent,300,0,false,true);g.Resource(StanceAtStart,1,0,false,true);
    var active=If(g,Has(g,Strategy),"奇谋中施放",
      Steps(g,g.Set(StanceAtStart,1),g.Cmd("skillExtend","延长奇谋 1.65 秒",Strategy,configure:n=>n.Duration=99),
        If(g,Is(g,StratagemC4),"四命 · 争胜积满",g.Write(Contest,ContestCap(g)))));
    var pay=g.Write(ContestSpent,g.Choose(AllTrue(g,Is(g,StanceAtStart),Is(g,StratagemC4)),ContestCap(g),ContestPayment(g),"锁定六次伤害使用的争胜"));
    var refund=If(g,InTime(g,StratagemRefund),"四命 · 满能后施放爆发",Steps(g,Status(g,StratagemRefund,0),g.Timer(6,"扣除能量后恢复",StratagemRestore(g),"independent")));
    g.Wire(g.Entry("裁罚遂成","begin"),ChainParts(g,active,pay,StratagemSpend(g,false),refund));
    StratagemCut(g.Group("strike","裁罚遂成"),false);
    for(int i=0;i<6;i++)g.CallAt("strike","裁罚遂成 "+(i+1),45+i*6);
    Bind(pkg,"burst",g,85,Fixed(2,3)*60);
  }
}
