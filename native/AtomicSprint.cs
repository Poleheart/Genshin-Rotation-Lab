namespace Rotation;

sealed partial class AtomicActors {
  const string RushMode="突驰烈进",RushTime="突驰烈进 · 本次占用帧数";
  static BlueprintNode SprintRate(SkillCanvas g)=>g.Choose(Is(g,FieryC1),g.Const(7),g.Const(10),"每帧消耗的九十分之一点数 · 一命降低 30%");
  static BlueprintNode SprintLength(SkillCanvas g){
    var cap=Param(g,"sprint_frames","突驰烈进帧数","正数进入突驰烈进并限制帧数，长按时填 0 跑至耗尽。");
    var hold=Param(g,"hold","长按战技","1 进入突驰烈进，持续消耗夜魂。额外战技次数仅可点按。");
    var limited=g.Op("gt",cap,g.Const(0));
    var held=g.Op("or",limited,g.Op("gt",hold,g.Const(0)));
    var available=g.Op("min",g.Const(40),g.Op("add",g.Query("nightPoints"),g.Const(20)),"计入起手恢复的夜魂值");
    var units=g.Op("subtract",Scale(g,available,90),g.Const(.000001,"消除浮点误差"));
    var length=g.Op("ceil",g.Op("divide",units,SprintRate(g)),null,"向上取整 · 平地消耗估算");
    var n=g.Choose(limited,g.Op("min",length,cap),length,"依夜魂余量限制时长");
    return g.Choose(held,n,g.Const(0),"点按无需持续奔跑");
  }
  static void SprintGuard(SkillCanvas g){
    var sprint=Has(g,RushMode);var apex=Has(g,FieryApex);
    var follow=g.Op("or",Has(g,FieryFollow),apex);
    MotionPoise(g,"charge",100);
    g.Chain(g.Entry("初始化逐击和极限驱动抗打断","init"),
      StancePoise(g,RushMode,80,sprint),StancePoise(g,"逐击或极限驱动",85,AllTrue(g,g.Op("not",sprint),follow)),
      StancePoise(g,"二命 · 极限驱动",100,AllTrue(g,Is(g,FieryC2),apex)));
  }
  static BlueprintNode SprintRun(SkillCanvas g){
    var step=Scale(g,SprintRate(g),1.0/90,"逐帧消耗");
    var close=g.Op("le",g.Query("nightPoints"),g.Op("add",step,g.Const(.00000001)),"最后一帧消耗剩余夜魂");
    var amount=g.Choose(close,g.Query("nightPoints"),step);
    var spend=g.Cmd("skillNightSpend","突驰烈进 · 消耗夜魂",value:amount);
    var cycle=PulseTask(g,"突驰烈进 · 逐帧结算",1,1,600,spend,true);
    g.Data(g.Get(RushTime),cycle,"count");
    var frame=g.N("add","已奔跑帧数");g.Wire(cycle,frame,"a","ticks");g.Data(g.Const(0),frame,"b");
    var last=g.Op("or",g.Op("ge",frame,g.Get(RushTime)),g.Op("le",g.Query("nightPoints"),g.Const(0)));
    g.Wire(spend,If(g,last,"到达指定帧或夜魂耗尽",Steps(g,Status(g,RushMode,0),g.Cmd("skillNightEnd","退出突驰烈进"))));
    var enter=Steps(g,HaltStatus(g,RushMode,600),g.Cmd("skillNightBegin","进入突驰烈进",value:g.Query("nightPoints")),cycle);
    return If(g,Is(g,RushTime),"长按时持续消耗夜魂",Seq(g,If(g,Night(g),"消耗即结束炽热激情",FieryEnd(g)),enter));
  }
}
