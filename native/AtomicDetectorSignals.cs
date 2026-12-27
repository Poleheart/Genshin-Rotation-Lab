namespace Rotation;

sealed partial class AtomicActors {
  void DetectorSignals(J pkg){
    foreach(var (slot,key) in new[]{("a1",DetectorA1),("a4",DetectorA4),("c1",DetectorOne),("c2",DetectorTwo),("c4",DetectorFour),("c6",DetectorSix)})
      TraitSwitch(pkg,slot,key,key,false);
    var root=new SkillCanvas("星耀祝礼 · 极密协议");DetectorVars(root);
    DetectorStats(root);
    var pulse=root.Group("produce","星超导 · 初次延迟与重复生成");
    var wait=If(pulse,InTime(pulse,BeaconRate),"生成窗口内",
      pulse.Add(CreatedSignal,1),StopSample(pulse,BeaconTimer));
    var loop=Slot(pulse,BeaconTimer,PulseTask(pulse,"首枚 48 帧，随后每 90 帧",48,90,36000,wait));
    var start=If(pulse,pulse.Op("not",InTime(pulse,BeaconRate)),"仅新一轮启动周期",loop);
    var time=pulse.Choose(AllTrue(pulse,Is(pulse,DetectorA1),LoadedCore(pulse)),pulse.Const(360),pulse.Const(180),"过载且已突破延长至 6 秒");
    var window=pulse.Op("max",time,pulse.Query("status",BeaconRate),"切换稳态不会缩短已有时长");
    Seq(pulse,start,LiveTime(pulse,BeaconRate,window),"保留原有周期进度，刷新生成窗口");
    var eventNode=Watch(root,"reaction","队伍触发反应");
    root.Chain(eventNode,root.Test(root.N("eventKey","星超导",n=>n.Key="stellarconduct")),root.Invoke("produce"));
    var g=root.Group("gain","创造一枚递变信标");
    var critical=If(g,Is(g,DetectorA4),"突破 · 试剂刷新",
      Steps(g,g.Write(Reagent,g.Op("min",g.Const(4),g.Op("add",ReagentCount(g),g.Const(1)))),Status(g,DetectorA4,900)));
    var refund=If(g,AllTrue(g,Is(g,DetectorOne),g.Op("not",InTime(g,BeaconRefund))),"一命 · 每八秒一次",
      Steps(g,Status(g,BeaconRefund,480),g.Cmd("skillEnergy","信标回能",DetectorOne,10,configure:n=>n.Who="self")));
    var field=g.Cmd("skillPolestar","随前台展开极星辉域",fallback:20,configure:n=>{n.Duration=360;n.FollowActive=true;});
    var cap=g.Choose(Is(g,DetectorOne),g.Const(5),g.Const(4),"携带上限");
    var old=StoredSignals(g);
    var overflow=AllTrue(g,SteadyCore(g),g.Op("ge",old,cap,"新信标溢出"));
    var apply=If(g,overflow,"稳态 · 消耗额外的一枚",
      Seq(g,DetectorStar(g,"稳态炉心 · 信标溢出",TalentBy(g,1,4,"消耗信标伤害")),SignalSpent(g,g.Const(1))),
      g.Write(Beacon,g.Op("min",cap,g.Op("add",old,g.Const(1)),"携带新信标")));
    var refresh=LiveTime(g,Beacon,g.Choose(Is(g,DetectorA4),g.Const(600),g.Const(360),"刷新全部递变信标"));
    ChainParts(g,critical,refund,field,apply,refresh);
    root.Chain(root.Entry("收到创建请求","change",variable:CreatedSignal),root.Invoke("gain"));
    AddTalent(pkg,"innate",root);
  }
}
