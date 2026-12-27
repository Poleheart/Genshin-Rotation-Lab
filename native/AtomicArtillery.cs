namespace Rotation;

sealed partial class AtomicActors {
  const string Momentum="冲击势能",OrderKey="攻斥指令",ArtShield="蓄雷护盾",ArtSalvo="雷霰重弹",ArtSpent="指令消耗势能",
    ArtAdvance="徐进弹幕已获取",ArtOverflow="护盾已转化势能",ArtFirst="已使用首次战技",ArtRefund="时序回能冷却",
    ArtA1="与徐进弹幕为伴",ArtA4="向防线缺口突击",ArtC1="持续压制的时序",ArtC2="伴随冲阵的队型",ArtC4="不惧折损的韧性",ArtC6="穿透敌阵的威能";
  static void ArtilleryVars(SkillCanvas g){
    foreach(var key in new[]{ArtA4,ArtC1,ArtC2,ArtC4,ArtC6,ArtFirst})g.Resource(key,1).Exposed=false;
    foreach(var key in new[]{Momentum,ArtSpent,ArtAdvance,ArtOverflow}){
      var r=g.Resource(key,key==ArtOverflow?20:key==ArtAdvance?104:130);
      r.Real=true;r.Exposed=false;
    }
    g.Resource(OrderKey,15).Exposed=false;
  }
  static BlueprintNode GainMomentum(SkillCanvas g,BlueprintNode gain){
    var limit=g.Choose(Is(g,ArtC4),g.Const(130),g.Const(100),"冲击势能上限");
    var total=g.Op("add",g.Get(Momentum),gain,"本次获得后");
    var over=g.Op("subtract",total,limit,"溢出的冲击势能");
    var available=g.Op("subtract",g.Const(20),g.Get(ArtOverflow),"本面护盾可转化余量");
    var convert=g.Op("min",available,over,"实际转化点数");
    var valid=AllTrue(g,Is(g,ArtC2),g.Op("gt",convert,g.Const(0)),g.Op("gt",g.Query("shieldHP",ArtShield),g.Const(0)));
    var amount=g.Op("multiply",g.Query("atk"),Scale(g,convert,.08,"每点提升攻击力的 8%"));
    var add=g.Cmd("skillBoostShield","仅增加原护盾吸收量",ArtShield,value:amount);
    var boost=If(g,valid,"二命 · 存续护盾至多转化 20 点",Steps(g,add,g.Change(ArtOverflow,convert)));
    return Seq(g,boost,g.Write(Momentum,g.Op("min",total,limit)),"先结算溢出再存储势能");
  }
  static BlueprintNode ArtilleryEnhance(SkillCanvas g,BlueprintNode shot){
    g.Respond(shot,"before",If(g,Is(g,ArtC6),"六命 · 仅强化抵近轰击和重弹",
      g.Cmd("skillHitStat","本击伤害加成 100%",fallback:1,configure:n=>n.Stat="dmg%")));
    g.Respond(shot,"contact",If(g,Is(g,ArtC6),"六命 · 分别标记命中目标",MarkFor(g,ArtC6,420)));
    return shot;
  }
  void ArtilleryOrders(J pkg){
    var g=new SkillCanvas("攻斥指令 · 场上角色逐敌消耗");
    ArtilleryVars(g);
    var ev=Watch(g,"beforeHit","每个敌人结算伤害前");
    var radiant=Has(g,"polestar");
    var direct=TypeIs(g,"stellarconduct");
    var normal=TypeIs(g,"normal","charge","plunge","skill","hold","burst");
    var eligible=g.Op("or",g.Op("and",radiant,direct,"辉映时仅限直接星超导"),
      g.Op("and",g.Op("not",radiant),normal,"未辉映时仅限常规攻击"));
    var baseRate=g.Choose(radiant,TalentBy(g,0,8,"星超导反应伤害增加"),TalentBy(g,0,7,"雷元素伤害增加"));
    var step=g.Choose(radiant,g.Const(.009),g.Const(.003),"每点消耗追加倍率");
    var increase=g.Choose(Is(g,ArtA4),g.Op("multiply",step,g.Get(ArtSpent)),g.Const(0),"突破 · 依据本轮消耗强化");
    var flat=g.Op("multiply",g.Op("add",baseRate,increase),g.Query("atk"),"按瓦列里当前攻击力计算");
    var pay=If(g,AllTrue(g,Property(g,ev,"isActive","source"),InTime(g,OrderKey),Is(g,OrderKey),eligible),"场上角色符合指令",
      Steps(g,g.Cmd("skillHitFlat","攻斥指令 · 本击基础伤害附加值",value:flat),g.Add(OrderKey,-1)));
    var marked=AllTrue(g,Is(g,ArtC6),TargetMark(g,ArtC6,"target"));
    var cr=g.Cmd("skillHitStat","本次雷伤暴击率提高 10%",fallback:.1,configure:n=>n.Stat="cr");
    var cd=g.Cmd("skillHitStat","直接星超导暴击伤害提高 40%",fallback:.4,configure:n=>n.Stat="cd");
    var crit=If(g,marked,"命中具有六命标记的敌人",Steps(g,cr,If(g,direct,"星超导",cd)));
    g.Chain(ev,g.Test(g.N("eventElement","雷元素伤害",n=>n.Element="electro")),Seq(g,pay,crit));
    g.Observe(OrderKey,g.Choose(InTime(g,OrderKey),g.Get(OrderKey),g.Const(0)));
    g.Observe(ArtSpent,g.Choose(InTime(g,OrderKey),g.Get(ArtSpent),g.Const(0)));
    foreach(var key in new[]{ArtAdvance,ArtOverflow,Momentum})g.Observe(key,g.Get(key));
    foreach(var key in new[]{OrderKey,ArtSalvo,ArtRefund})g.Observe(key==ArtRefund?key:key+"剩余帧",g.Op("max",g.Const(0),g.Query("status",key)));
    Bind(pkg,"innate",g);
    g=new SkillCanvas(ArtA1);ArtilleryVars(g);
    var attack=Watch(g,"damage","徐进弹幕 · 队友前台雷伤命中");
    var active=AllTrue(g,InTime(g,ArtSalvo),Property(g,attack,"isActive","source"),g.Op("not",OwnSource(g,attack)),
      g.N("eventElement","实际造成雷元素伤害",n=>n.Element="electro"));
    var cap=g.Choose(Is(g,ArtC4),g.Const(104),g.Const(80),"本轮获取上限");
    var advance=g.Op("min",g.Op("subtract",cap,g.Get(ArtAdvance)),g.Choose(Is(g,ArtC4),g.Const(6.5),g.Const(5)),"本次获得");
    g.Chain(attack,g.Test(AllTrue(g,active,g.Op("gt",advance,g.Const(0)))),
      Seq(g,GainMomentum(g,advance),g.Change(ArtAdvance,advance)));
    AddTalent(pkg,"a1",g);
    foreach(var (slot,key) in new[]{("a4",ArtA4),("c1",ArtC1),("c2",ArtC2),("c4",ArtC4),("c6",ArtC6)})
      TraitSwitch(pkg,slot,key,key,false);
  }
}
