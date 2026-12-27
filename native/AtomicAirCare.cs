namespace Rotation;

sealed partial class AtomicActors {
  const string Care="空天疾护",CareAir="空天疾护 · 低空下落窗口",CareStop="空天疾护 · 结束次数",
    CareClock="夜魂值消耗周期",CareC1="藤典药剂的备制",CareC2="祈祷弹道的助灵",CareC4="固缚风场 · 持续时间延长",CareC6="羽结所庇的诺言",
    CareExtra="长按 · 本次连射",CareParticle="本轮秘药弹已产球",CareEnergy="藤典药剂 · 回能间隔";
  static void CareVars(SkillCanvas g){
    FlagInputs(g,CareC1,CareC2,CareC6,CareParticle,CareExtra);
    g.Resource(CareStop,999999);
  }
  static BlueprintNode CareTotal(SkillCanvas g){
    var raw=new AtomicEffects(g).Team("sum","nightPoints","全队夜魂值之和");
    var add=Scale(g,g.Op("max",g.Const(0),g.Op("subtract",raw,g.Const(60))),3,"超过六十点的部分额外计三次");
    var total=g.Choose(Is(g,CareC2),g.Op("min",g.Op("add",raw,add),g.Const(200)),g.Op("min",raw,g.Const(150)),"救援要义上限");
    return g.Choose(Night(g),total,g.Const(0),"夜魂加持期间的救援要义");
  }
  static void CareTraits(J pkg){
    TalentFlags(pkg,("c1",CareC1),("c2",CareC2),("c6",CareC6));
    var g=new SkillCanvas("场中医者视野");CareVars(g);
    var total=CareTotal(g);
    var boost=Scale(g,total,.015,"扩散与感电");
    var special=Scale(g,total,.002,"月感电与星扩散");
    var list=new List<BlueprintNode>{g.Entry("按全队实时夜魂值计算","init")};
    foreach(var k in new[]{"swirl","electrocharged","lunarcharged","directlunarcharged","reactionstellarswirl","stellarswirl"}){
      var name=ModSignature.TagLabels[k];
      list.Add(g.Cmd("skillReact",name,"救援要义 · "+name,value:k is "swirl" or "electrocharged"?boost:special,configure:n=>{n.HitTag=k;n.Who="team";}));
    }
    g.Chain([..list]);g.Observe("救援要义",total);AddTalent(pkg,"a1",g);
    var extended=new SkillCanvas("糜烂应体的置换");extended.Resource(CareC4,1);
    extended.Chain(extended.Entry("延长固缚风场","init"),extended.Set(CareC4,1));
    extended.Chain(extended.Entry("施放复合镇静域","preBurst"),GiveStat(extended,extended.Doc.Name,"em",extended.Const(100),900,"self"));
    AddTalent(pkg,"c4",extended);
    var d=new SkillCanvas("空天疾护 · 冲刺");CareVars(d);
    var m=d.Motion(9,new(){["attack"]=17,["burst"]=15,["skill"]=9});
    d.Data(d.Op("not",Night(d)),m,"defaultMove");d.Data(d.Const(0),m,"stamina");
    d.Wire(d.Entry("飞行冲刺","begin"),SpendFlight(d,13.5));
    Bind(pkg,"dash",d,23);FlightRise(pkg,false);
  }
  static BlueprintNode SpendFlight(SkillCanvas g,double amount)=>Steps(g,g.Test(Night(g),"正在飞行"),
    g.Cmd("skillNightSpend","消耗夜魂值",fallback:amount),g.Test(g.Op("lt",g.Query("nightPoints"),g.Const(.001)),"夜魂值耗尽"),g.Add(CareStop,1));
  static BlueprintNode AirLock(SkillCanvas g,bool on)=>g.Cmd("skillActionLock",on?"飞行中延后换人":"恢复换人",Care,
    configure:n=>{n.Duration=on?36000:0;n.HitTag="swap";n.WaitRecovery=true;});
  static BlueprintNode AirWait(SkillCanvas g,int f)=>g.Cmd("skillSwapWait","设置换人等待",fallback:f,configure:n=>n.Shared=true);
  static BlueprintNode AirDive(SkillCanvas g)=>AllTrue(g,Night(g),g.Op("eq",Param(g,"hold","再次施放时长按","夜魂加持中 0 点按结束，1 长按下落攻击。"),g.Const(1)));
  void CareSkill(SkillCanvas root,BlueprintNode m,CastData p){
    CareVars(root);
    m.Timing.CooldownDelay=0;
    root.Data(root.Const(0,"退出夜魂时手动开始冷却"),m,"cooldown");
    var flying=Night(root);var dive=AirDive(root);
    MotionState(root,m,dive,"plunge","skill");
    void Pick(string k,int start,int end,int fall)=>root.Data(root.Choose(dive,root.Const(fall),
      root.Choose(flying,root.Const(end),root.Const(start)),"开始飞行、结束或下落"),m,k);
    Pick("queue",5,6,44);Pick("length",631,44,69);
    Dictionary<string,int> cancel=new(){["attack"]=43,["burst"]=42,["jump"]=43,["walk"]=41,["swap"]=42,["low_plunge"]=6};
    Dictionary<string,int> landing=new(){["attack"]=50,["charge"]=49,["skill"]=39,["burst"]=49,["dash"]=44,["jump"]=58,["swap"]=55};
    foreach(string k in p.Frames.Keys.Union(cancel.Keys).Union(landing.Keys)){
      int v=k=="jump"?28:p.Frames.GetValueOrDefault(k,p.Length);m.Timing.Cancel[k]=v;
      Pick("after_"+k,v,cancel.GetValueOrDefault(k,44),landing.GetValueOrDefault(k,69));
    }
    root.Resource(FlightEnd,9999999);
    root.Chain(root.Entry("落地或结束加持","change",variable:CareStop),root.Test(Night(root),"仍处于夜魂加持"),root.Write(FlightEnd,root.Clock("frame")),AirWait(root,37),
      root.Cmd("skillNightEnd","退出夜魂加持"),root.Cmd("skillNightClear","清空夜魂值"),root.Cmd("skillUseCD","战技开始冷却","skill",450),
      root.Cmd("skillSetNormal","重置普通攻击段数",fallback:1),HaltStatus(root,CareAir,26),AirLock(root,false),StopSample(root,CareClock));
    root.Observe("夜魂值",root.Query("nightPoints"));
    var g=root.Cue("flight","飞行与落地",0,false,"flight","空天疾护");
    var cycle=Slot(g,CareClock,PulseTask(g,"每 6 帧消耗 0.8 点",4,6,36000,SpendFlight(g,.8)));
    var enter=Steps(g,g.Set(CareParticle,0),g.Cmd("skillNightLimit","夜魂值上限",fallback:80),
      g.Cmd("skillNightBegin","进入夜魂加持",fallback:80),AirLock(g,true),cycle);
    var plunge=additions.Value[id]["low_plunge"].Hits;
    var collision=ActionHit(g,"下落期间伤害",plunge[0] with{Nightsoul=true},"plunge","下落期间",rate:TalentBy(g,0,0,"下落期间倍率"));
    var impact=ActionHit(g,"低空下落攻击",plunge[1] with{Snapshot=39,Delay=39,Nightsoul=true,PlungeImpact=true},"plunge","低空坠地冲击",rate:TalentBy(g,0,1,"低空坠地倍率"));
    var optional=If(g,g.Op("gt",Param(g,"collision","下落期间碰撞","1 计入下落期间伤害。"),g.Const(0)),"下落时擦过目标",collision);
    var finish=g.Timer(39,"坠地时解除加持",Steps(g,g.Add(CareStop,1),Status(g,CareAir,0),AirWait(g,0)),"independent");
    var fall=Steps(g,Status(g,CareAir,0),Seq(g,optional,Steps(g,impact,finish)));
    If(g,Night(g),"已在飞行",If(g,AirDive(g),"长按坠地",fall,g.Add(CareStop,1)),enter);
  }
  static void CareBurstMotion(SkillCanvas root,BlueprintNode m){
    m.Timing.LiveCancel=true;
    Dictionary<string,int> air=new(){["attack"]=67,["charge"]=68,["skill"]=68,["dash"]=64};
    foreach(var (k,v) in m.Timing.Cancel)root.Data(root.Choose(Night(root),root.Const(air.GetValueOrDefault(k,79)),root.Const(v)),m,"after_"+k);
  }
}
