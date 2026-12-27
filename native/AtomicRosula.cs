namespace Rotation;

sealed partial class AtomicActors {
  const string RosulaA1="不明流通渠道",RosulaA4="互助关系网",RosulaC1="淑女的距离感守则",RosulaC2="总指挥的乘胜追击",
    RosulaC4="铭誓者的绝不姑息",RosulaC6="刺玫会长的灵活手腕",RosulaShell="裂晶弹片",RosulaUsed="本次发射时的裂晶弹片",
    RosulaFire="典仪式晶火 · 发射帧",RosulaShots="本轮命中的玫瑰晶弹",RosulaRound="礼炮 · 弹片获取间隔",
    RosulaBlade="流涌之刃 · 间隔",RosulaDamage="典仪式晶火 · 岩元素转化",RosulaPull="当前牵引帧";
  static void RosulaVars(SkillCanvas g){
    FlagInputs(g,RosulaA1,RosulaC1,RosulaC2,RosulaC4,RosulaC6);
    g.Resource(RosulaShell,6);
  }
  static void RosulaInnate(SkillCanvas g){
    const string key="月结晶 · 裂晶弹片间隔";
    g.Resource(RosulaShell,6);
    var shield=Watch(g,"shield","获得护盾");
    g.Chain(shield,TestField(g,shield,"crystallize","拾取结晶晶片获得的护盾"),g.Add(RosulaShell,1));
    var reaction=Watch(g,"reaction","队伍触发月结晶");
    var moon=g.N("eventKey","月结晶",n=>n.Key="lunarcrystallize");
    g.Chain(reaction,g.Test(AllTrue(g,moon,g.Op("not",Has(g,key))),"月结晶每秒一次"),HaltStatus(g,key,60),g.Add(RosulaShell,1));
  }
  static void RosulaTraits(J pkg){
    TalentFlags(pkg,("a1",RosulaA1),("c1",RosulaC1),("c2",RosulaC2),("c4",RosulaC4),("c6",RosulaC6));
    var g=new SkillCanvas(RosulaA4);
    var team=new AtomicEffects(g);
    var count=new[]{"pyro","electro","cryo","hydro"}.Select(e=>team.Population(e)).Aggregate((a,b)=>g.Op("add",a,b));
    var bonus=Scale(g,g.Op("min",g.Const(2),count,"至多两位符合条件的角色"),.2,"每位使攻击力提升 20%");
    g.Chain(g.Entry("队伍初始化","init"),GiveStat(g,RosulaA4,"atk%",bonus));
    AddTalent(pkg,"a4",g);
  }
  static void RosulaSnapshot(SkillCanvas g,BlueprintNode snapshot){
    var el=g.N("menuValue","不明流通渠道 · 岩元素",n=>MenuCatalog.Configure(n,"attack/element","geo"));
    g.Wire(el,snapshot,"snapshotElement","menu");g.Data(Has(g,RosulaDamage),snapshot,"snapshotWhen");
  }
  static BlueprintNode RosulaAfter(SkillCanvas g){
    var apply=Steps(g,HaltStatus(g,RosulaDamage,240),
      AttackBuff(g,"不明流通渠道 · 普通攻击","dmg%","normal",g.Const(.4),240),
      AttackBuff(g,"不明流通渠道 · 重击","dmg%","charge",g.Const(.4),240),
      AttackBuff(g,"不明流通渠道 · 下落攻击","dmg%","plunge",g.Const(.4),240));
    var count=g.Op("min",g.Get(RosulaUsed),g.Const(3),"一命 · 最多三枚");
    var refund=Steps(g,g.Cmd("skillReduce","每枚缩短一秒冷却","burst",value:Scale(g,count,60)),
      g.Cmd("skillEnergy","每枚恢复三点能量",RosulaC1,value:Scale(g,count,3)));
    var left=g.Op("max",g.Const(0),g.Op("subtract",g.Get(RosulaUsed),g.Const(3)),"六命返还超过三枚的部分");
    return ChainParts(g,If(g,Is(g,RosulaA1),RosulaA1,apply),If(g,AllTrue(g,Is(g,RosulaC1),Is(g,RosulaUsed)),RosulaC1,refund),
      g.Write(RosulaShell,g.Choose(Is(g,RosulaC6),left,g.Const(0),"结算裂晶弹片")));
  }
  static void RosulaContact(SkillCanvas g,BlueprintNode shot){
    var gain=If(g,g.Op("not",Has(g,RosulaRound)),"命中后每 2.4 秒至多获得一枚",Steps(g,HaltStatus(g,RosulaRound,144),g.Add(RosulaShell,1)));
    var lower=Shred(g,"炮击命中 · 降低岩抗","geo",g.Const(-.2),480,"current");
    g.Respond(shot,"contact",Seq(g,gain,If(g,Is(g,RosulaC4),"四命 · 本次目标",lower)));
  }
  BlueprintNode RosulaCannon(SkillCanvas g,HitData h,bool extra){
    var offset=g.N("draw","目标周围随机落点",n=>{n.Text="combatDisk";n.BoxW=0;n.BoxL=1.2;});
    var shot=ActionHit(g,extra?"火力支援 · 乘胜追击":"火力支援",h with{Center="current",Delay=extra?30:9},"burst","炮击",
      rate:TalentBy(g,2,0,"支援炮击倍率"),offset:offset,keepCallbacks:true);
    RosulaContact(g,shot);
    if(extra)return Steps(g,offset,shot);
    var miss=g.N("draw","前方四米附近随机落点",n=>{n.Text="combatDisk";n.BoxW=1;n.BoxL=6;});
    var forward=g.N("add","前方四米");g.Wire(miss,forward,"a","y");g.Data(g.Const(4),forward,"b");
    var fall=ActionHit(g,"火力支援 · 未锁定",h with{Center="owner"},"burst","炮击",offsetX:miss,offsetY:forward,keepCallbacks:true);
    RosulaContact(g,fall);
    return RandomPick(g,EnemiesIn(g,"范围内可选目标",10),"随机选择一名敌人",Steps(g,offset,shot),Steps(g,miss,fall));
  }
  void RosulaBurst(SkillCanvas root,CastData p){
    RosulaVars(root);
    var g=root.Cue("cannon",Title(2),0,false,"attack","礼炮与火力支援");
    var hit=ActionHit(g,Title(2),p.Hits[0],"burst","元素爆发");
    RosulaContact(g,hit);
    var round=root.Group("round","瞄准与炮击");
    RosulaCannon(round,p.Hits[1],false);
    var volleys=Steps(g,PulseTask(g,"首发",0,132,6,g.Invoke("round")),PulseTask(g,"第二发",42,132,6,g.Invoke("round")),
      PulseTask(g,"第三发",90,132,5,g.Invoke("round")));
    g.Chain(hit,g.Timer(154,"召唤火力支援",volleys,"independentCharacter"));
  }
}
