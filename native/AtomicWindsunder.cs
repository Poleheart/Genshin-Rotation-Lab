namespace Rotation;

sealed partial class AtomicActors {
  const string OdeFourth="自由的凛风 · 魔导",OdeGale="自由的凛风 · 风元素伤害提高",OdeReady="风起之时",OdeActive="暴风之眼 · 存续",OdeLong="暴风之眼 · 已延长次数",
    OdeStart="魔女的前夜礼 · 颂时风若",OdePower="颂时风若 · 暴风之眼强化",OdeCritical="抗争的暴风 · 暴击伤害";
  static void OdeMagic(SkillCanvas g,BlueprintNode init,BlueprintNode enable){
    g.Wire(init,If(g,AstralWitch(g),"完成风起之题",enable));
    var swirl=Watch(g,"reaction","场上角色触发元素反应");
    var ready=AllTrue(g,Has(g,OdeActive),MarchSwirl(g),Property(g,swirl,"isActive","source"),
      Property(g,swirl,"isEnemy"),TwoWitches(g));
    var boost=GiveStat(g,OdeStart,"dmg%",g.Const(.5),240);
    Target(g,boost,"source");
    g.Chain(swirl,g.Test(ready,"暴风之眼存在期间，前台触发扩散或星扩散"),boost,HaltStatus(g,OdePower,240));
  }
  static void OdeFourthAndSixth(J pkg){
    var g=new SkillCanvas("自由的凛风");FlagInputs(g,OdeFourth);
    var ev=Watch(g,"particle","接收微粒或晶球");
    var normal=AllTrue(g,OwnSource(g,ev),g.Op("not",AstralWitch(g)));
    g.Chain(ev,g.Test(normal,"未完成课业且温迪在场"),GiveStat(g,"自由的凛风","anemo%",g.Const(.25),600));
    var bonus=g.Choose(Has(g,OdeGale),g.Const(.25),g.Const(0),"战技或爆发后的十秒");
    var allies=g.Choose(new AtomicEffects(g).Actor("isActive"),g.Const(0),bonus,"温迪在场时不再叠加");
    g.Chain(g.Entry("解锁自由的凛风","init"),g.Set(OdeFourth,1),GiveStat(g,"魔导 · 温迪风伤","anemo%",bonus),
      GiveStat(g,"魔导 · 场上队友风伤","anemo%",allies,0,"active"));
    AddTalent(pkg,"c4",g);
    g=new SkillCanvas("抗争的暴风");FlagInputs(g,OdeEye);
    g.Chain(g.Entry("解锁抗争的暴风","init"),g.Set(OdeEye,1));
    var hit=Watch(g,"beforeHit","温迪将对敌人造成伤害");
    var marked=Property(g,hit,"gameStatus");marked.Stat=OdeCritical;
    g.Chain(hit,g.Test(AllTrue(g,OwnSource(g,hit),marked,AstralWitch(g)),"暴风之眼曾命中过此敌人"),
      g.Cmd("skillHitStat","六命 · 对命中敌人暴击伤害提高",fallback:1,configure:n=>n.Stat="cd"));
    AddTalent(pkg,"c6",g);
  }
  static BlueprintNode OdeCast(SkillCanvas g,bool burst){
    FlagInputs(g,OdeFourth);
    var bonus=If(g,Is(g,OdeFourth),"四命 · 战技或爆发提高风伤",HaltStatus(g,OdeGale,600));
    if(burst)bonus=Seq(g,bonus,If(g,Is(g,OdeShred),"二命 · 高天之歌重置并强化",
      Steps(g,g.Cmd("skillResetCD","重置高天之歌","skill"),HaltStatus(g,OdeReady,900))));
    return If(g,AstralWitch(g),"已完成魔女的课业",bonus);
  }
  static BlueprintNode OdeLengthen(SkillCanvas g){
    const string lockout="飓风箭 · 延长间隔";
    var valid=AllTrue(g,Has(g,OdeActive),g.Op("lt",g.Get(OdeLong),g.Const(2)),g.Op("not",Has(g,lockout)));
    var extend=If(g,valid,"每六帧至多一次，每轮至多两次",Steps(g,Status(g,lockout,6),g.Add(OdeLong,1),
      g.Cmd("skillExtend","风眼延长一秒",OdeActive,configure:n=>n.Duration=60),
      g.Cmd("skillExtendCD","爆发冷却延长半秒","burst",30)));
    var roll=DrawReal(g,"飓风箭命中敌人");
    return Seq(g,extend,If(g,Is(g,OdeShred),"二命 · 抽取风起之时",Steps(g,roll,
      g.Test(g.Op("lt",roll,g.Const(.25)),"25% 概率"),HaltStatus(g,OdeReady,900))));
  }
  void OdeArrows(SkillCanvas g,HitData h,BlueprintNode plain){
    const string homing="弦发的苍风 · 追踪间隔";
    var wind=h with{Element="anemo",ICD="normal",Center="owner",Y=0,Width=1,Length=20};
    var power=g.N("talent","飓风箭伤害 · 普攻倍率的百分比",n=>n.Table=[1.6,1.7,1.8,1.9,2,2.1,2.2,2.3,2.4,2.5,2.6,2.7,2.8,2.9,3]);
    g.Data(g.Query("rankAttack"),power,"level");
    var shot=ActionHit(g,"飓风箭",wind,"normal","穿透箭",coefficient:power,keepCallbacks:true);
    g.Respond(shot,"contact",OdeLengthen(g));
    var seek=h with{Element="anemo",ICD="normal",Snapshot=0,Delay=h.Delay-h.Snapshot};
    var extra=ActionHit(g,"弦发的苍风 · 追踪箭",seek,"normal","追踪箭",coefficient:Scale(g,power,.2,"每支为飓风箭的 20%"));
    var pair=g.N("skillRepeat","发射两枚追踪箭",n=>n.Num=2);g.Wire(pair,extra,"in","each");
    var fire=If(g,AllTrue(g,Is(g,OdeExtra),g.Op("not",Has(g,homing))),"一命 · 每 15 帧最多触发一次",Steps(g,Status(g,homing,15),pair));
    var at=g.Timer(h.Snapshot,"放箭时检查追踪箭",fire,"independent");
    If(g,AllTrue(g,Has(g,OdeActive),TwoWitches(g)),"暴风之眼期间发射飓风箭",Steps(g,shot,at),plain);
  }
  static BlueprintNode OdeTick(SkillCanvas g,BlueprintNode task){
    var current=g.N("add","当前触发次数");
    g.Wire(task,current,"a","ticks");g.Data(g.Const(0),current,"b");return current;
  }
}
