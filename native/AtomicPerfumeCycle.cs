namespace Rotation;

sealed partial class AtomicActors {
  static void AromaBurn(SkillCanvas g){
    var area=EnemiesIn(g,"二十米内的燃烧目标",20);
    var each=Iterate(g,area,"寻找燃烧中的敌人");
    var can=AllTrue(g,Property(g,each,"burning","object"),g.Op("not",Has(g,AromaCD)));
    var gain=Steps(g,g.Add(AromaScent,1),HaltStatus(g,AromaCD,120),HaltStatus(g,AromaReset,480));
    g.Wire(each,If(g,can,"每两秒生成一份香韵",gain),"in","each");
  }
  void AromaCollect(SkillCanvas g){
    var expired=AllTrue(g,g.Op("not",Has(g,AromaReset)),Same(g,AromaLevel,2));
    var reset=If(g,expired,"八秒未收集时退回一阶",Steps(g,g.Set(AromaLevel,1),g.Set(AromaScent,0)));
    var hit=Spell(1,0,"dendro",3,18,0,snapshot:18,center:"primary",kind:"none");
    var bloom=ActionHit(g,"清露香氛",hit,"untyped","清露香氛",rate:g.Const(6,"攻击力的 600%"),keepCallbacks:true);
    var bonus=g.Cmd("skillHitStat","淡香浸析 · 清露香氛伤害",fallback:.2,configure:n=>n.Stat="dmg%");
    g.Respond(bloom,"before",If(g,Is(g,AromaC1),"一命 · 伤害提高",bonus));
    PerfumeContact(g,bloom);
    var use=If(g,Is(g,AromaA1),AromaA1,Steps(g,g.Add(AromaScent,-2),bloom));
    var up=Steps(g,g.Set(AromaLevel,2),g.Add(AromaScent,-2));
    var collect=If(g,g.Op("ge",g.Get(AromaScent),g.Const(2)),"已收集两份香韵",If(g,Same(g,AromaLevel,1),"升阶或释放清露香氛",up,use));
    Seq(g,reset,collect);
  }
  void AromaFire(SkillCanvas g,HitData shot){
    BlueprintNode Drop(int level,bool second=false){
      var delay=g.Get(AromaTravel);
      if(second)delay=g.Op("add",delay,g.Const(18),"第二枚香露晚 18 帧");
      var h=shot with{TravelSnapshot=false};
      var label=level==1?"一阶柔灯之匣":second?"二阶柔灯之匣 · 第二枚":"二阶柔灯之匣 · 第一枚";
      var hit=ActionHit(g,label,h,"skill",label,rate:TalentBy(g,1,level-1,"香露倍率"),snapshotFrames:delay,keepCallbacks:true);
      AromaParticle(g,hit);
      return hit;
    }
    If(g,Same(g,AromaLevel,2),"二阶每轮发射两枚香露",Steps(g,Drop(2),Drop(2,true)),Drop(1));
  }
  void AromaCycle(SkillCanvas root,HitData shot){
    AromaBurn(root.Group("burn","燃烧生成香韵"));
    AromaCollect(root.Group("collect","收集、升阶与清露香氛"));
    AromaFire(root.Group("shoot","按柔灯之匣阶级发射香露"),shot);
    var tick=root.Group("tick","柔灯之匣 · 每半秒检查");
    // 每第三轮先按当前阶级发射，再在同一帧收集。
    var shoot=Steps(tick,tick.Set(AromaStep,0),tick.Invoke("shoot"),tick.Invoke("collect"));
    var step=If(tick,Same(tick,AromaStep,3),"每 90 帧发射一次",shoot);
    tick.Chain(tick.Add(AromaStep,1),ChainParts(tick,step,tick.Invoke("burn"),tick.Invoke("collect")));
    var cycle=Slot(root,AromaClock,PulseTask(root,"一、二阶柔灯之匣",30,30,44,root.Invoke("tick"),true));
    var stop=Slot(root,AromaClock,root.N("skillDismiss","进入三阶时暂停原有攻击"));
    var change=root.Entry("柔灯之匣放置或恢复","change",variable:AromaState);
    root.Chain(change,If(root,Same(root,AromaLevel,3),"已升至三阶",stop,Steps(root,root.Set(AromaStep,0),cycle)));
  }
}
