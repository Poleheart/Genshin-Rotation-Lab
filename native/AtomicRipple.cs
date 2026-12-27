namespace Rotation;

sealed partial class AtomicActors {
  const string Tide="引力涟漪",GravityPeriod="引力积累",GravityLast="最近一次月曜反应",GravityActive="引力积累中",
    GravityType="引力干涉类型",GravityC1="一命 · 额外引力干涉",GravityC2="二命 · 引力效率",GravityC4="四命 · 引力干涉回能",
    GravityA1="突破一阶 · 引力干涉暴击率",GravityCount="引力干涉 · 暴击率层数",GravityBoost="二命 · 当前强化类型";
  static string Graviton(int i)=>"引力 · "+MoonTypes[i];
  static BlueprintNode GravitySum(SkillCanvas g)=>g.Op("add",g.Get(Graviton(0)),g.Op("add",g.Get(Graviton(1)),g.Get(Graviton(2))),"当前引力");
  static BlueprintNode GravityClear(SkillCanvas g)=>Steps(g,g.Set(Graviton(0),0),g.Set(Graviton(1),0),g.Set(Graviton(2),0));

  static void TideTalent(J pkg){
    var g=new SkillCanvas("月兆 · 月曜反应基础伤害与擢升");
    var hp=g.Op("min",Scale(g,g.Query("hp"),.000002),g.Const(.07),"每千点生命提高 0.2%，至多 7%");
    var start=new List<BlueprintNode>{g.Entry("角色初始化","init"),g.Cmd("skillEnable","提供一级月兆","moonsign")};
    for(int i=0;i<3;i++)start.Add(g.Cmd("skillEnable","启用"+MoonTypes[i],MoonKeys[i]));
    BlueprintNode rise=g.Const(0);
    double[] percent=[0,.015,.085,.1,.115,.13,.20];
    for(int rank=1;rank<=6;rank++)rise=g.Choose(ConsAt(g,rank),g.Const(percent[rank]),rise,"第 "+rank+" 命 · 擢升");
    foreach(string tag in LunarKinds()){
      start.Add(MoonBoost(g,ActorOps.Filters[tag]+"基础加成",tag,hp));
      start.Add(g.Cmd("skillElevation",ActorOps.Filters[tag]+"擢升","擢升 · "+tag,value:rise,
        configure:n=>{n.Who="team";n.HitTag=tag;n.Duration=0;}));
    }
    g.Chain(start.ToArray());
    AddTalent(pkg,"innate",g);
    TraitSwitch(pkg,"a1","引力干涉提高暴击率",GravityA1);
    TraitSwitch(pkg,"c1","施放战技额外触发引力干涉",GravityC1);
    TraitSwitch(pkg,"c2","引力积累效率与生命值上限提升",GravityC2);
    TraitSwitch(pkg,"c4","引力干涉回复元素能量与基础伤害提升",GravityC4);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");
    MoonDewTalent(pkg);
    MoonTideC6(pkg);
  }

  void Ripple(J pkg){
    TideTalent(pkg);
    var g=new SkillCanvas(Title(1));
    foreach(string key in new[]{GravityActive,GravityC1,GravityC2,GravityC4,GravityA1})g.Resource(key,1);
    foreach(string key in new[]{GravityLast,GravityType,GravityCount,GravityBoost})g.Resource(key,3);
    for(int i=0;i<3;i++)g.Resource(Graviton(i),61).Real=true;
    var m=g.Motion(26,new(){["attack"]=41,["charge"]=40,["skill"]=28,["burst"]=28,["dash"]=27,["jump"]=32,["swap"]=26,["walk"]=41});
    m.Timing.CooldownDelay=20;
    g.Observe("引力",GravitySum(g));
    for(int i=0;i<3;i++)g.Observe(Graviton(i),g.Get(Graviton(i)));
    GravityShots(g);
    GravityWatch(g);
    RippleDot(g.Group("pulse",Tide+" · 水元素伤害"));
    var b=g.Cue("start","万古潮汐 · 战技命中与引力涟漪",21,true);
    var hit=ActionHit(b,"万古潮汐",Spell(1,0,"hydro",6,0,0,kind:"none") with{Scaling="hp"},"skill","元素战技");
    var prepare=Seq(b,GravityClear(b),b.Timer(117,"首次触发受命中停顿影响",b.Invoke("pulse"),"character"));
    var fresh=If(b,b.Op("not",Has(b,Tide)),"刷新涟漪不重置引力和触发间隔",prepare);
    var c1=b.Op("and",Is(b,GravityC1),b.Op("not",Has(b,GravityC1)),"一命每十五秒触发一次");
    var extra=If(b,c1,"额外引力干涉",Steps(b,b.Invoke("interference"),HaltStatus(b,GravityC1,900)));
    b.Chain(hit,Seq(b,fresh,Steps(b,HaltStatus(b,Tide,1500),extra)));
    Bind(pkg,"skill",g,41,1020);
  }
  void RippleDot(SkillCanvas g){
    const string cd="引力涟漪 · 微粒冷却",slot=Tide+" · 周期";
    var hit=ActionHit(g,Tide+" · 持续伤害",Spell(1,1,"hydro",4,0,0,kind:"none") with{Scaling="hp"},
      "skill","元素战技",radius:g.Choose(FullMoon(g),g.Const(6),g.Const(4),"满辉时扩大范围"),keepCallbacks:true);
    var roll=DrawReal(g,"水元素微粒数量");
    var count=g.Choose(g.Op("lt",roll,g.Const(.67)),g.Const(1),g.Const(2),"67% 一枚，否则两枚");
    var drop=g.Cmd("skillParticle","产生水元素微粒","战技产球",value:count,configure:n=>{n.Element="hydro";n.ICD=0;});
    var grant=Steps(g,g.Test(g.Op("not",Has(g,cd)),"三秒产球间隔"),Status(g,cd,180),roll,drop);
    g.Wire(hit,grant,"in","contact");
    var stop=Slot(g,slot,g.N("skillStopCycle","涟漪结束时停止"));
    var tick=If(g,Has(g,Tide),"涟漪仍在持续",hit,stop);
    var cycle=Slot(g,slot,PulseTask(g,"每 117 帧结算",117,117,36000,tick));
    g.Chain(g.Test(Has(g,Tide)),cycle,hit);
  }
}
