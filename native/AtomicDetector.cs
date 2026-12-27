namespace Rotation;

sealed partial class AtomicActors {
  const string Detector="侦测炉心形态",DetectionTime="侦测炉心",SwitchTime="炉心切换窗口",SwitchWait="炉心切换冷却",
    Beacon="递变信标",CreatedSignal="累计创造信标",BeaconRate="信标生成",BeaconTimer="递变信标周期",BeaconRefund="信标回能冷却",
    DetectorA1="基准承压测验",DetectorA4="超限易爆试剂",DetectorOne="缺位寻踪的观察者",DetectorTwo="惰性之外的沉寂物",
    DetectorFour="衰变相生的同位素",DetectorSix="元素阶跃的理之门",IsotopeCount="同位素计数",Reagent="试剂层数",
    Firing="递变聚爆连射",Gradient="递变聚爆";
  static void DetectorVars(SkillCanvas g){
    foreach(var key in new[]{DetectorA1,DetectorA4,DetectorOne,DetectorTwo,DetectorFour,DetectorSix,Firing})g.Resource(key,1).Exposed=false;
    g.Resource(Detector,2).Exposed=false;g.Resource(CreatedSignal,999999).Exposed=false;
    g.Resource(Beacon,5).Exposed=false;g.Resource(IsotopeCount,9).Exposed=false;g.Resource(Reagent,4).Exposed=false;
  }
  static BlueprintNode SteadyCore(SkillCanvas g)=>g.Op("eq",g.Get(Detector),g.Const(1),"炉心 · 稳态");
  static BlueprintNode LoadedCore(SkillCanvas g)=>g.Op("eq",g.Get(Detector),g.Const(2),"炉心 · 过载");
  static BlueprintNode StoredSignals(SkillCanvas g)=>g.Choose(InTime(g,Beacon),g.Get(Beacon),g.Const(0),"仍携带的信标");
  static BlueprintNode CanDetonate(SkillCanvas g)=>AllTrue(g,LoadedCore(g),g.Op("gt",StoredSignals(g),g.Const(0)));
  static BlueprintNode ReagentCount(SkillCanvas g)=>g.Choose(InTime(g,DetectorA4),g.Get(Reagent),g.Const(0),"仍在持续的试剂层数");
  static BlueprintNode CoreFactor(SkillCanvas g)=>g.Choose(AllTrue(g,Is(g,DetectorSix),SteadyCore(g)),g.Const(1.15),g.Const(1),"六命 · 稳态炉心倍率");
  static BlueprintNode DetectorStar(SkillCanvas g,string name,BlueprintNode rate,bool core=true){
    var mult=core?g.Op("multiply",rate,CoreFactor(g),"炉心精通倍率"):rate;
    var power=g.Op("multiply",g.Query("em"),mult,"按元素精通计算");
    var hit=Shot(g,name,"electro",core?"skill":"charge",g.Const(0),power,radius:4,primary:true);
    StrikeNodes.Show(hit,"reaction");
    g.Wire(Part(g,"skillReaction","直接星超导",n=>n.Num=1),hit,"reaction","setting");
    return hit;
  }
  static BlueprintNode SignalSpent(SkillCanvas g,BlueprintNode n){
    var extra=DetectorStar(g,DetectorFour,g.Const(3,"四命 · 元素精通的 300%"));
    var trigger=If(g,g.Op("ge",g.Get(IsotopeCount),g.Const(5)),"每五枚信标一次",
      Steps(g,g.Add(IsotopeCount,-5),extra));
    return If(g,AllTrue(g,Is(g,DetectorFour),Is(g,Detector)),"四命 · 仅统计实际消耗",
      Steps(g,g.Change(IsotopeCount,n),trigger));
  }
  void DetectorStats(SkillCanvas g){
    var basis=Scale(g,g.Query("em"),.00028,"每点元素精通提高 0.028%");
    var baseBonus=g.Cmd("skillBaseBonus","星耀祝礼 · 星超导基础伤害","极密协议",value:g.Op("min",basis,g.Const(.14)),
      configure:n=>{n.HitTag="stellarconduct";n.Who="team";});
    var elevation=g.Cmd("skillElevation","六命 · 星超导擢升",DetectorSix,value:Scale(g,g.Get(DetectorSix),.2),
      configure:n=>{n.HitTag="stellarconduct";n.Who="team";});
    var count=g.Choose(Is(g,DetectorA1),StoredSignals(g),g.Const(0));
    var em=g.Op("add",Scale(g,count,30,"每枚提升 30 点精通"),Scale(g,g.Get(DetectorTwo),123,"二命全队精通"));
    var team=GiveStat(g,"稳态 · 全队精通","em",g.Choose(SteadyCore(g),em,g.Const(0)),0,"team");
    var active=GiveStat(g,"过载 · 前台精通","em",g.Choose(AllTrue(g,LoadedCore(g),Is(g,DetectorTwo)),g.Const(234),g.Const(0)),0,"active");
    var cd=GiveStat(g,"一命 · 前台暴击伤害","cd",g.Choose(AllTrue(g,Is(g,DetectorOne),Is(g,Detector)),g.Const(.4),g.Const(0)),0,"active");
    var cr=GiveStat(g,"超限易爆试剂 · 暴击率","cr",Scale(g,ReagentCount(g),.05));
    g.Chain(g.Entry("星耀祝礼 · 极密协议","init"),g.Cmd("skillEnable","启用星超导","stellarconduct"),
      g.Cmd("skillEnable","改由信标展开极星辉域","manualPolestar"),baseBonus,elevation,team,active,cd,cr,StancePoise(g,Gradient,70,Is(g,Firing)));
    var ev=Watch(g,"beforeHit","命中极星辉域内的敌人");
    var eligible=AllTrue(g,Is(g,DetectorTwo),Is(g,Detector),TargetMark(g,"polestar-field-phys-shred","target"));
    g.Chain(ev,g.Test(eligible,"二命 · 存在炉心且目标处于辉域"),
      Shred(g,"惰性之外 · 冰抗","cryo",g.Const(-.2),1),Shred(g,"惰性之外 · 雷抗","electro",g.Const(-.2),1));
    BlueprintNode Left(string key)=>g.Op("max",g.Const(0),g.Query("status",key));
    g.Observe(Detector,g.Get(Detector));g.Observe("侦测炉心剩余帧",Left(DetectionTime));
    g.Observe("切换窗口剩余帧",Left(SwitchTime));g.Observe("切换冷却",Left(SwitchWait));
    g.Observe(Beacon,StoredSignals(g));g.Observe("信标剩余帧",g.Choose(Is(g,Beacon),Left(Beacon),g.Const(0)));
    g.Observe("信标生成剩余帧",Left(BeaconRate));g.Observe(DetectorA4,ReagentCount(g));
    g.Observe(BeaconRefund,Left(BeaconRefund));g.Observe(Firing,g.Get(Firing));g.Observe(IsotopeCount,g.Get(IsotopeCount));
  }
}
