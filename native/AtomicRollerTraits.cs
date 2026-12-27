namespace Rotation;

sealed partial class AtomicActors {
  void RollerTraits(J pkg){
    TraitSwitch(pkg,"a1",Echo,Echo);
    var a=new SkillCanvas(Armor);
    a.Resource(Armor,1);
    a.Chain(a.Entry("解锁满额迸发","init"),a.Set(Armor,1));
    var def=a.Cmd("skillStat","夜魂迸发后防御力提高",Armor,.2,configure:n=>{n.Stat="def%";n.Hitlag=true;n.Duration=900;});
    a.Wire(Watch(a,"nightsoulBurst","队伍触发夜魂迸发"),def);
    AddTalent(pkg,"a4",a);
    TraitSwitch(pkg,"c1",RollC1,RollC1);
    Quintet(pkg);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");
    Glory(pkg);
    EternalNight(pkg);
  }
  // A single target set for each element. Party size and element diversity
  // are different queries: two Cryo members enable the healing branch but
  // apply a single Cryo resistance reduction to each enemy.
  void Quintet(J pkg){
    var g=new SkillCanvas(RollC2);
    g.Resource(RollC2,1);g.Resource(Concert,999999);
    g.Chain(g.Entry("解锁五重奏","init"),g.Set(RollC2,1));
    var geo=g.Group("geo","岩元素采样常驻");
    var key=Samples+" · 岩";
    var apply=geo.Cmd("skillResist","降低岩元素抗性",key,value:Scale(geo,TalentBy(geo,1,1,"抗性降低比例"),-1),
      configure:n=>{n.Element="geo";n.Duration=60;n.Hitlag=true;n.Shared=true;});
    geo.Wire(ScreenSet(geo,"enemies",10,"中心在 10 米内的敌人"),apply,"objects","objects");
    var buff=g.Cmd("skillAttackMod","岩元素角色伤害加成",RollC2,.5,configure:n=>{n.Stat="dmg%";n.HitTag="any";n.Duration=0;});
    g.Wire(TeamOf(g,"geo"),buff,"objects","objects");
    g.Chain(Watch(g,"begin","队伍就绪后判断岩采样"),g.Test(SampleInParty(g,"geo")),buff,g.Invoke("geo"),
      PulseTask(g,"每 18 帧更新岩抗",18,18,36000,g.Invoke("geo"),true));
    var other=g.Group("other","向火、水、冰角色施加对应加成");
    var boosts=new[]{("pyro","atk%",.45),("hydro","hp%",.45),("cryo","cd",.6)}.Select(v=>{
      var title=RollC2+" · "+ActorOps.AuraName(v.Item1);
      var b=other.Cmd("skillStat",title,title,v.Item3,configure:n=>{n.Hitlag=true;n.Duration=60;n.Stat=v.Item2;});
      other.Wire(TeamOf(other,v.Item1),b,"objects","objects");return b;
    }).ToList();
    other.Chain(boosts.ToArray());
    var refresh=If(g,Has(g,BenchTime),"采样仍在生效",g.Invoke("other"),StopSample(g,RollBonus));
    var clock=Slot(g,RollBonus,PulseTask(g,"每 18 帧刷新元素加成",18,18,51,refresh,true));
    var energy=g.Cmd("skillEnergy","雷元素队员恢复能量",RollC2,25);
    var cd=g.Cmd("skillReduce","雷元素队员爆发冷却缩短","burst",360);
    var electro=TeamOf(g,"electro");
    g.Wire(electro,energy,"objects","objects");g.Wire(electro,cd,"objects","objects");
    g.Chain(g.Entry("源音采样激活","change",variable:Concert),HaltStatus(g,BenchTime,900),clock,energy,cd);
    AddTalent(pkg,"c2",g);
  }
  static void Glory(J pkg){
    var g=new SkillCanvas("献予午后的花之梦");
    g.Resource(RollStarted,999999);
    var begin=g.Entry("施放战技","change",variable:RollStarted);
    var hit=Watch(g,"beforeHit","队伍成员即将命中");
    var source=Property(g,hit,"id","source");
    var choose=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      string k=RollC4+" · 队员 "+i;
      g.Resource(k,6);
      var reset=g.Set(k,6);
      g.Chain(begin,reset);begin=reset;
      var active=g.Op("and",g.Op("eq",source,g.Const(i),"命中来自队员 "+i),Is(g,k),"队员 "+i+" 仍有可用次数");
      choose.Add(If(g,active,"队员 "+i+" 消耗一次",Steps(g,g.Cmd("skillHitFlat","荣花之赐 · 本击基础伤害附加值",
        value:Scale(g,g.Query("def"),.65,"防御力的 65%")),g.Add(k,-1))));
    }
    g.Wire(begin,HaltStatus(g,RollC4,900));
    g.Chain(hit,g.Test(Has(g,RollC4)),g.Test(TypeIs(g,"normal","charge","plunge"),"普通攻击、重击或下落攻击"),
      choose.Aggregate((a,b)=>Seq(g,a,b,"按攻击者检查剩余次数")));
    AddTalent(pkg,"c4",g);
  }
  static void EternalNight(J pkg){
    const string cd="永夜的祝福 · 触发间隔";
    var g=new SkillCanvas("献予永夜的狂欢舞");
    g.Resource(SlideLong,1);
    var heal=g.Group("heal","防御力转化为全队治疗");
    var restore=heal.Cmd("skillHeal","全队回复生命值",Carnival,value:Scale(heal,heal.Query("def"),1.2),configure:n=>n.Who="team");
    heal.Chain(heal.Test(Has(heal,Carnival),"永夜的祝福期间"),restore);
    var start=g.Group("start","进入永夜的祝福");
    var heals=new[]{90,180,270}.Select(t=>start.Timer(t,"第 "+t+" 帧治疗",start.Invoke("heal"),"independent")).ToList();
    start.Chain(start.Test(Night(start),"处于夜魂加持"),start.Test(start.Op("not",Has(start,cd)),"祝福间隔已结束"),
      HaltStatus(start,cd,900),HaltStatus(start,Carnival,300),start.Set(SlideLong,1),heals.Aggregate((a,b)=>Seq(start,a,b)));
    foreach(string key in new[]{"normal","dash","plunge"}){
      var ev=Watch(g,key,"普通攻击、冲刺或下落攻击");
      g.Chain(ev,g.Test(OwnSource(g,ev),"自身执行"),g.Invoke("start"));
    }
    AddTalent(pkg,"c6",g);
  }
}
