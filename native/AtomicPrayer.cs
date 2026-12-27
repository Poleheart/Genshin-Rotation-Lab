namespace Rotation;

sealed partial class AtomicActors {
  const string Feather="流羽交护",HeronGuard="苍鹭庇卫 · 可提前完成蓄力",HeronLead="苍鹭庇卫 · 提前帧数",HeronHP="苍鹭庇卫 · 起手生命值上限";
  const string Prayer="赤冕祝祷",PrayerLong="延长赤冕祝祷",PrayerWave="水波冲击次数",PrayerSix="额外水波冲击",
    PrayerBonus="生命值转化普攻增伤",PrayerHealth="命中提升生命值上限",PrayerFast="长按冷却与点按相同";
  static void PrayerTraits(J pkg)=>TalentFlags(pkg,("a1",Feather),("a4",PrayerBonus),("c1",PrayerLong),("c2",PrayerHealth),("c4",PrayerFast),("c6",PrayerSix));
  void PrayerSkill(SkillCanvas root,CastData p){
    FlagInputs(root,PrayerHealth,PrayerFast,Feather);
    root.Resource(HeronLead,55,0,false);
    root.Resource(HeronHP,9999999,0,false).Real=true;
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var choice=Param(root,"perfect","精准格挡","省略或 -1 在长按受击时自动触发。0 禁止自动触发。1 长按并在已解锁流羽交护时立即反击。",-1);
    var forced=root.Op("gt",choice,root.Const(0));
    var hold=root.Op("or",forced,HeldCast(root),"蓄力盾击");
    var perfect=AllTrue(root,forced,Is(root,Feather));
    var release=root.Choose(perfect,root.Const(55),root.Const(0),"立即格挡缩短前摇");
    BlueprintNode Frame(int press,int held)=>root.Choose(hold,root.Op("subtract",root.Const(held),release),root.Const(press));
    root.Data(Frame(26,113),motion,"length");root.Data(Frame(25,110),motion,"queue");
    root.Data(Scale(root,root.Get(HeronLead),-1,"受击格挡提前衔接"),motion,"liveShift");
    root.Data(root.Choose(hold,root.Const(0),root.Const(360)),motion,"cooldown");
    foreach(var (key,t) in new Dictionary<string,int>{{"attack",112},{"burst",112},{"jump",111},{"swap",110},{"dash",113},{"charge",113}}){
      motion.Timing.Cancel.TryAdd(key,p.Length);
      root.Data(Frame(motion.Timing.Cancel[key],t),motion,"after_"+key);
    }
    var hitmark=Frame(16,91);
    var shieldHP=root.Op("add",root.Op("multiply",root.Query("hp"),Ratio(root,1,2,"护盾生命值比例")),Ratio(root,1,3,"固定护盾值"));
    var shield=root.Cmd("skillShield","持盾防御","圣仪 · 苍鹭庇卫",value:shieldHP,configure:n=>{n.ShieldElement="hydro";n.Duration=16;});
    root.Data(hitmark,shield,"duration");
    var health=root.Group("health","二命 · 提高生命值上限");
    GiveStat(health,PrayerHealth,"hp%",health.Const(.2),900);
    BlueprintNode Shot(SkillCanvas g,bool charged){
      var h=p.Hits[0];
      if(charged)h=h with{Shape="circle",Y=.3,Width=4,Length=0,Angle=360,Poise=300,Delay=0,Snapshot=0};
      var name=charged?"蓄力反击":"盾击";
      var flat=g.Op("multiply",g.Get(HeronHP),Ratio(g,1,charged?1:0,name+"生命值倍率"));
      var hit=ActionHit(g,name,h with{Rate=[],Scaling=null},"skill",name,flat:flat);
      FirstResponse(g,hit,If(g,Is(g,PrayerHealth),"二命 · 提高生命值上限",g.Invoke("health")));
      FirstResponse(g,hit,g.Cmd("skillParticle","生成水元素微粒","战技产球",charged?3:2,configure:n=>{n.Element="hydro";n.ICD=30;n.Hitlag=true;}));
      return hit;
    }
    const string resolve="苍鹭庇卫 · 反击",spend="苍鹭庇卫 · 启动冷却";
    var end=root.Group("counter","收回护盾并反击");
    Shot(end,true);
    var cd=root.Group("cost","长按冷却");
    cd.Cmd("skillUseCD","蓄力结束后进入冷却","skill",value:cd.Choose(Is(cd,PrayerFast),cd.Const(360),cd.Const(540)));
    BlueprintNode Schedule(BlueprintNode delay){
      var cost=root.Timer(89,"命中前两帧起算冷却",root.Invoke("cost"),"owner",spend);
      root.Data(root.Op("subtract",delay,root.Const(2)),cost,"delay");
      var hit=root.Timer(91,"持盾结束时反击",root.Invoke("counter"),"owner",resolve);
      root.Data(delay,hit,"delay");
      return Steps(root,cost,hit);
    }
    var can=AllTrue(root,Is(root,Feather),root.Op("lt",choice,root.Const(0)));
    var watch=If(root,can,"受击可完成蓄力",Status(root,HeronGuard,55));
    var held=Seq(root,watch,Schedule(hitmark));
    root.Chain(root.Entry("施放战技","begin"),root.Set(HeronLead,0),root.Write(HeronHP,root.Query("hp")),shield,
      If(root,hold,"蓄力或点按",held,Shot(root,false)));
    var ev=Watch(root,"incoming","流羽交护 · 长按期间受击");
    var legal=AllTrue(root,InTime(root,HeronGuard),HasFront(root),Property(root,ev,"isSelf","target"));
    var age=root.Query("actionAge");
    var resize=root.Cmd("skillResizeAction","调整本次反击收尾帧",value:root.Op("add",age,root.Const(58)));
    root.Data(root.Op("add",age,root.Const(55)),resize,"icd");
    root.Chain(ev,root.Test(legal,"仅首次受击提前反击"),Status(root,HeronGuard,0),
      root.Write(HeronLead,root.Op("subtract",root.Const(55),age)),resize,
      root.Cmd("skillSetShieldLife","收盾与反击使用同一结束帧","圣仪 · 苍鹭庇卫",configure:n=>n.Duration=36),Schedule(root.Const(36)));
  }
  static BlueprintNode ElementalNormal(SkillCanvas g)=>g.Op("and",TypeIs(g,"normal"),
    g.Op("not",g.N("eventElement","物理伤害",n=>n.Element="physical")),"造成元素伤害的普通攻击");
  void PrayerBurst(SkillCanvas root,CastData p){
    FlagInputs(root,PrayerBonus,PrayerLong,PrayerSix);
    root.Resource(PrayerWave,3);
    var h=p.Hits[0] with{Rate=[],Scaling=null};
    BlueprintNode Strike(string name,HitData info,BlueprintNode multiplier)=>
      ActionHit(root,name,info,"burst",name,flat:root.Op("multiply",root.Query("hp"),multiplier,"生命值上限转伤害"));
    var start=HaltStatus(root,Prayer,540);
    root.Data(root.Choose(Is(root,PrayerLong),root.Const(720),root.Const(540)),start,"duration");
    var g=root.Group("infuse","为近战武器赋予水元素附魔");
    var infuse=g.Cmd("skillInfuse","覆盖普通攻击、重击和下落攻击",Prayer,configure:n=>{n.Duration=60;n.Element="hydro";n.HitTag="any";});
    Target(g,infuse,"active");
    var cycle=Slot(g,"祝祷附魔",PulseTask(g,"每半秒刷新",0,30,26,If(g,Has(g,Prayer),"祝祷持续",infuse),true));
    If(g,MeleeActive(g),"近战武器",cycle,StopSample(g,"祝祷附魔"));
    var first=Strike("赤冕祝祷",h,Ratio(root,2,0,"爆发初次伤害倍率"));
    root.Chain(root.Entry("施放元素爆发","begin"),root.Set(PrayerWave,3),first,
      root.Timer(33,"开启祝祷",Steps(root,start,root.Invoke("infuse")),"independent"));
    var wave=h with{Delay=1,Snapshot=1};
    root.Chain(Watch(root,"swapIn","切换至新角色"),root.Test(Has(root,Prayer),"祝祷持续"),root.Invoke("infuse"),
      root.Test(Is(root,PrayerWave),"仍有水波冲击次数"),root.Add(PrayerWave,-1),Strike("水波冲击",wave,TalentBy(root,2,1,"水波冲击倍率")));
    var more=root.Choose(Is(root,PrayerBonus),Scale(root,root.Query("hp"),.000005,"每千点生命值提高 0.5%"),root.Const(0));
    root.Chain(Watch(root,"beforeHit","普通攻击命中前"),root.Test(Has(root,Prayer)),root.Test(ElementalNormal(root)),
      root.Cmd("skillHitStat","元素普攻伤害加成",value:root.Op("add",root.Const(.2),more),configure:n=>n.Stat="dmg%"));
    var damage=Watch(root,"damage","前台队友造成元素普攻伤害");
    var pass=AllTrue(root,Is(root,PrayerSix),Has(root,Prayer),root.Op("not",Has(root,PrayerSix)),
      Property(root,damage,"isActive","source"),root.Op("not",Property(root,damage,"isSelf","source")),
      ElementalNormal(root),root.Op("gt",ReadField(root,damage,"amount","实际伤害"),root.Const(0)));
    root.Chain(damage,root.Test(pass,"六命额外水波就绪"),HaltStatus(root,PrayerSix,138),Strike(PrayerSix,wave with{Factor=0},root.Const(.15)));
  }
}
