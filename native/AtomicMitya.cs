namespace Rotation;

sealed partial class AtomicActors {
  internal static Task<J> Mitya()=>new AtomicActors("mitya").CreateMitya();
  async Task<J> CreateMitya(){
    var pkg=await AtomicGrowth.Create(id,true);
    pkg["actor"]["stamina"]=Fixed(0,5);
    Basic(pkg,"electro",7);
    DetectorSignals(pkg);DetectorSkill(pkg);DetectorBurst(pkg);GradientCharge(pkg);
    Plus(pkg,3,"skill");Plus(pkg,5,"attack");
    return pkg;
  }
  void DetectorSkill(J pkg){
    const string kind="本次创造的炉心形态",cycle="稳态炉心间歇攻击";
    var root=Move(Title(1)+" · 侦测炉心",43);DetectorVars(root);
    root.Resource(kind,2,0,false,true);
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var hold=root.Op("eq",Param(root,"hold","长按战技","0 点按创建稳态炉心，1 长按创建过载炉心。窗口内再次点按切换形态。"),root.Const(1));
    var canSwitch=AllTrue(root,Is(root,Detector),InTime(root,SwitchTime),root.Op("not",hold));
    root.Data(canSwitch,motion,"followup");
    root.Data(canSwitch,motion,"skillToggle");
    root.Data(root.Op("max",root.Const(0),root.Query("status",SwitchWait)),motion,"followupCD");
    root.Data(root.Choose(canSwitch,root.Const(20),root.Const(43)),motion,"length");
    root.Data(root.Choose(canSwitch,root.Const(19),root.Const(42)),motion,"queue");
    var retire=root.Group("retire","稳态炉心 · 到期或替换引爆");
    var old=StoredSignals(retire);
    var coeff=retire.Op("multiply",old,Ratio(retire,1,5,"每枚信标引爆倍率"));
    var blast=DetectorStar(retire,"稳态炉心 · 引爆",coeff);
    var pay=ChainParts(retire,blast,SignalSpent(retire,old),retire.Set(Beacon,0),Status(retire,Beacon,0));
    var auto=If(retire,AllTrue(retire,SteadyCore(retire),retire.Op("gt",old,retire.Const(0))),"只有稳态引爆剩余信标",pay);
    Seq(retire,auto,retire.Set(Detector,0),"引爆后收回旧炉心");
    var g=root.Group("cycle","稳态 · 跟随目标间歇攻击");
    var rate=g.Op("multiply",Ratio(g,1,3,"稳态攻击倍率"),CoreFactor(g));
    var hit=Shot(g,"稳态炉心","electro","skill",rate,radius:4,primary:true,icdTag:"ElementalArt",icdGroup:"EveryOtherFiveSeconds");
    If(g,SteadyCore(g),"仅稳态发射",hit);
    var life=Fixed(1,6)*60;
    var periodic=Slot(root,cycle,PulseTask(root,"每 90 帧检测当前形态",90,90,(life-1)/90,root.Invoke("cycle")));
    var expiry=root.Timer(life,"侦测炉心到期",root.Invoke("retire"),"owner","侦测炉心退场");
    var create=Steps(root,root.Invoke("retire"),root.Write(kind,root.Choose(hold,root.Const(2),root.Const(1),"创造过载或稳态")),
      root.Write(Detector,root.Get(kind)),Status(root,DetectionTime,life),Status(root,SwitchTime,360),Status(root,SwitchWait,90),
      periodic,expiry,If(root,Is(root,DetectorOne),"一命 · 仅初次施放创造",root.Add(CreatedSignal,1)));
    var toggle=Steps(root,root.Set(kind,0),root.Write(Detector,root.Op("subtract",root.Const(3),root.Get(Detector),"稳态与过载互换")),Status(root,SwitchWait,90));
    root.Chain(root.Entry("战技起手","begin"),If(root,canSwitch,"六秒内点按切换，不刷新炉心寿命",toggle,create));
    var cast=root.Cue("release","创造炉心 · 起手命中",18);
    var power=cast.Choose(cast.Op("eq",cast.Get(kind),cast.Const(2)),Ratio(cast,1,2,"长按战技倍率"),Ratio(cast,1,1,"点按战技倍率"));
    var attack=Shot(cast,Title(1),"electro","skill",power,radius:4,primary:true);
    FirstResponse(cast,attack,cast.Cmd("skillParticle","首次命中生成五枚雷元素微粒","侦测炉心",5,configure:n=>n.Element="electro"));
    If(cast,Is(cast,kind),"切换形态不再造成起手伤害",attack);
    Bind(pkg,"skill",root,43,Fixed(1,7)*60);
  }
  void DetectorBurst(J pkg){
    var root=Move(Title(2)+" · 创造递变信标",85);DetectorVars(root);
    root.Doc.Nodes.Single(n=>n.Type=="skillMotion").Timing.EnergyDelay=5;
    var q=root.Cue("burst","伤害结算后逐枚创造",45);
    var flat=q.Op("multiply",q.Query("em"),Ratio(q,2,2,"精通倍率"));
    var hit=Shot(q,Title(2),"electro","burst",Ratio(q,2,1,"攻击力倍率"),flat,radius:4,primary:true);
    var aura=q.Doc.Groups.Single(x=>x.Id=="burst").Nodes.Single(n=>n.Type=="skillAura");aura.Value=2;aura.Name="强雷附着 2U";
    q.Chain(hit,Repeat(q,Ratio(q,2,3,"创造数量"),q.Add(CreatedSignal,1),"逐枚结算溢出与回能"));
    Bind(pkg,"burst",root,85,Fixed(2,4)*60);
  }
}
