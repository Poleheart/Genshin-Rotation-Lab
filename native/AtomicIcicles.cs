namespace Rotation;

// Each unmodified target contact has a separate timer. A missed icicle
// never reaches the attack, so it cannot trigger effects or advance ICD.
sealed partial class AtomicActors {
  const string ColdBlood="冷血之剑",ColdParticle="冰渊之心",ColdFrozen="本次冻结追加微粒数",
    Waltz="凛冽轮舞持续时间",WaltzExtensions="凛冽轮舞延长次数",WaltzExtra="轮旋的冰凌";
  static void WaltzTraits(J pkg){
    TalentFlags(pkg,("a1",ColdBlood),("a4",ColdParticle),("c6",WaltzExtra));
    var one=new AtomicEffects("卓越的血脉",true);
    var cold=one.Op("or",one.Aura("cryo"),one.Enemy("frozen"),"目标处于冰附着或冻结");
    one.Attack("cr",15,0,one.All(cold,one.Tag("normal","charge")));
    ActorLayout.AddCons(pkg,1);ActorLayout.Definition(pkg,"c1")["name"]="卓越的血脉";BindSource(pkg,"c1",one.Graph());
    var two=new SkillCanvas("无尽的霜舞");
    two.Resource(WaltzExtensions,3);
    two.Chain(two.Entry("每轮重新计数","preBurst"),two.Set(WaltzExtensions,0),Status(two,Waltz,534));
    var extra=two.Cmd("skillExtend","延长冰棱持续时间",Waltz,configure:n=>n.Duration=150);
    two.Data(two.Choose(Same(two,WaltzExtensions,2),two.Const(120),two.Const(150),"第三次只延长两秒"),extra,"duration");
    two.Chain(Watch(two,"exit","敌人死亡"),two.Test(InTime(two,Waltz)),two.Test(two.Op("lt",two.Get(WaltzExtensions),two.Const(3))),
      extra,two.Add(WaltzExtensions,1));
    AddTalent(pkg,"c2",two);
    var four=new SkillCanvas("极寒的轻吻");
    const string hold="极寒的轻吻冷却";
    var shield=four.Cmd("skillShield",four.Doc.Name,four.Doc.Name,value:Scale(four,four.Query("hp"),.3),configure:n=>{n.Duration=1200;n.ShieldElement="cryo";});
    var trigger=Steps(four,four.Test(four.Op("lt",new AtomicEffects(four).Actor("hpRatio"),four.Const(.2)),"生命值不足两成"),
      four.Test(four.Op("not",InTime(four,hold)),"每分钟触发一次"),Status(four,hold,3600),shield);
    foreach(var key in new[]{"hurt","drain"}){
      var lost=Watch(four,key,key=="hurt"?"受击扣血":"生命消耗");
      four.Chain(lost,four.Test(OwnSource(four,lost),"自身损失生命值"),trigger);
    }
    AddTalent(pkg,"c4",four);
  }
  void Frostgnaw(SkillCanvas g,CastData p){
    FlagInputs(g,ColdBlood,ColdParticle);g.Resource(ColdFrozen,2,0,false,true);
    var hit=ActionHit(g,"霜袭",p.Hits[0],"skill","霜袭");
    var saved=Part(g,"skillAttackRead","命中的攻击数据");g.Wire(hit,saved,"ref","attack");
    var baseHeal=g.N("multiply","本击攻击力的 15%");g.Wire(saved,baseHeal,"a","atk");g.Data(g.Const(.15),baseHeal,"b");
    var healing=If(g,Is(g,ColdBlood),"每次命中分别治疗",Healing(g,ColdBlood,baseHeal,"active"));
    var draw=DrawReal(g,"抽取第三枚微粒");
    var count=g.Choose(g.Op("lt",draw,g.Const(.67)),g.Const(3),g.Const(2));
    var balls=g.Cmd("skillParticle","生成冰元素微粒","霜袭",value:count,configure:n=>{n.Element="cryo";n.ICD=18;n.Hitlag=true;});
    var main=If(g,FirstContact(g,hit),"首次命中产球",Steps(g,draw,balls));
    var frozen=g.N("summarize","实际命中的敌人被冻结",n=>{n.Key="frozen";n.Text="max";});Target(g,frozen,"current");
    var more=g.Cmd("skillParticle","每个冻结目标追加一枚",ColdParticle,1,configure:n=>n.Element="cryo");
    var unlocked=AllTrue(g,Is(g,ColdParticle),g.Op("lt",g.Get(ColdFrozen),g.Const(2)),g.Op("gt",frozen,g.Const(0)));
    g.Respond(hit,"contact",ChainParts(g,healing,main,If(g,unlocked,"每次最多两枚",Steps(g,g.Add(ColdFrozen,1),more))));
    g.Wire(g.Entry("霜袭起手","begin"),hit);
  }
  void LongerWaltz(SkillCanvas root,HitData first){
    var g=root.Cue("longer","击败敌人后继续旋转",0,false,"attacks","冰棱接触");
    var panel=Part(g,"skillCaptureStats","施放时保存面板");
    var hit=ActionHit(g,"凛冽轮舞 · 延长",first,"burst","凛冽轮舞",stored:panel);
    var six=Is(g,WaltzExtra);
    var step=g.Choose(six,g.Const(30),g.Const(40),"每次接触的间隔");
    var clock=PulseTask(g,"超过原时长后继续判定",573,40,14,If(g,InTime(g,Waltz),"延长时间仍在",hit));
    g.Data(g.Op("add",g.Const(533),step),clock,"first");g.Data(step,clock,"interval");
    g.Wire(panel,clock);
  }
  void IcicleContacts(SkillCanvas root,CastData p){
    root.Resource(WaltzExtra,1);
    LongerWaltz(root,p.Hits[0]);
    var first=p.Hits[0];
    int end=p.Hits[^1].At;
    for(int i=0;i<17;i++){
      string label=root.Doc.Name+" · 第 "+(i+1)+" 击";
      var g=root.Cue("shot"+i,label,0,false,"attacks","冰棱接触");
      var extra=Is(g,WaltzExtra);
      int normal=i<p.Hits.Count?p.Hits[i].At:0;
      int sixth=first.At+i*30;
      var at=g.Choose(extra,g.Const(sixth),g.Const(normal),"冰棱数量决定接触帧");
      var arg=Param(g,"ice"+(i+1),"第 "+(i+1)+" 次接触帧","填 0 跳过这次接触，正数为爆发起手后的帧数。留空按命座计算。",-1);
      var useDefault=g.Op("lt",arg,g.Const(0),"沿用冰棱转速");
      var due=g.Choose(useDefault,at,arg,"接触帧");
      var valid=g.Op("gt",due,g.Const(0),"本次接触目标");
      if(normal==0)valid=g.Op("and",extra,valid,"六命追加接触");
      var panel=Part(g,"skillCaptureStats","施放时保存面板");
      var launch=ActionHit(g,label,first,"burst","凛冽轮舞",stored:panel);
      var timer=g.Timer(normal>0?normal:sixth,"等待冰棱转到目标",launch,"independent");
      g.Data(g.Op("min",due,g.Const(end),"不晚于冰棱结束帧"),timer,"delay");
      g.Wire(panel,If(g,valid,"冰棱命中",timer));
    }
    var refund=root.Cue("icyEnergy","轮旋的冰凌 · 回能",52,false,"energy","元素能量");
    If(refund,Is(refund,WaltzExtra),"六命",refund.Cmd("skillEnergy","回复 15 点元素能量","轮旋的冰凌",15));
  }
}
