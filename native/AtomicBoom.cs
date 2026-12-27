namespace Rotation;

sealed partial class AtomicActors {
  const string SparkSecond="爆裂火花 · 第二朵",SparkThird="爆裂火花 · 第三朵",
    BoomN="轰轰勋章 · 普通攻击",BoomE="轰轰勋章 · 元素战技",BoomQ="轰轰勋章 · 元素爆发",
    SparkActive="轰轰火花 · 普攻追加",SparkBoost="连环轰隆 · 攻击力加成",SparkProc="连环轰隆 · 魔导触发次数";
  static void BoomRite(SkillCanvas g,BlueprintNode init,BlueprintNode enable){
    g.Wire(init,If(g,AstralWitch(g),"完成火花叶之题",enable));
    var hit=Watch(g,"damage","获得对应攻击类别的轰轰勋章");
    var valid=AllTrue(g,OwnSource(g,hit),TwoWitches(g),g.Op("gt",FieldNumber(g,hit,"amount","实际伤害"),g.Const(0)));
    var badge=If(g,TypeIs(g,"normal"),"普攻造成伤害",HaltStatus(g,BoomN,1200),
      If(g,TypeIs(g,"skill","hold"),"战技造成伤害",HaltStatus(g,BoomE,1200),
        If(g,TypeIs(g,"burst"),"爆发造成伤害",HaltStatus(g,BoomQ,1200))));
    g.Chain(hit,g.Test(valid,"自身伤害且激活魔导秘仪"),badge);
  }
  static void BoomFirst(J pkg){
    var g=new SkillCanvas(SparkBolt);SparkInputs(g);
    var chance=g.Const(.1,"连环轰隆 · 初始触发概率 10%");
    g.Chain(g.Entry("解锁连环轰隆","init"),g.Set(SparkBolt,1),g.Write(SparkLuck,chance));
    g.Chain(g.Entry("每次触发连环轰隆","change",variable:SparkProc),GiveStat(g,SparkBoost,"atk%",g.Const(.6),720));
    AddTalent(pkg,"c1",g);
  }
  static BlueprintNode SparkAvailable(SkillCanvas g)=>g.Op("or",Has(g,Spark),g.Op("or",Has(g,SparkSecond),Has(g,SparkThird)),"持有爆裂火花");
  static BlueprintNode CollectSpark(SkillCanvas g,bool cast){
    var next=If(g,g.Op("not",Has(g,SparkThird)),"第三朵尚空",HaltStatus(g,SparkThird,1800));
    next=If(g,Has(g,SparkSecond),"第二朵已满",next,HaltStatus(g,SparkSecond,1800));
    if(!cast)next=If(g,AstralWitch(g),"完成课业后上限三朵",next);
    next=If(g,Has(g,Spark),"第一朵已满",next,HaltStatus(g,Spark,1800));
    return cast?If(g,AllTrue(g,AstralWitch(g),g.Op("ge",g.Query("asc"),g.Const(1))),"砰砰礼物 · 施放时获得",next):next;
  }
  static BlueprintNode SpendSpark(SkillCanvas g){
    BlueprintNode Left(string key)=>g.Choose(Has(g,key),g.Query("status",key),g.Const(36001),key+" · 剩余帧");
    var a=Left(Spark);var b=Left(SparkSecond);var c=Left(SparkThird);
    var spend=If(g,g.Op("le",a,g.Op("min",b,c)),"消耗最先到期的火花",Status(g,Spark,0),
      If(g,g.Op("le",b,c),"第二朵更早到期",Status(g,SparkSecond,0),Status(g,SparkThird,0)));
    var roll=DrawReal(g,"火力全开 · 是否保留火花");
    return If(g,AllTrue(g,Is(g,SparkParty),TwoWitches(g)),"六命魔导秘仪",Steps(g,roll,
      If(g,g.Op("ge",roll,g.Const(.5)),"50% 概率保留，其余消耗",spend)),spend);
  }
  static BlueprintNode BoomScale(SkillCanvas g){
    BlueprintNode Badge(string s)=>g.Choose(Has(g,s),g.Const(1),g.Const(0),s);
    var count=g.Op("add",g.Op("add",Badge(BoomN),Badge(BoomE)),Badge(BoomQ),"三枚勋章独立计时");
    var multiple=g.Choose(g.Op("eq",count,g.Const(3)),g.Const(1.5),
      g.Choose(g.Op("eq",count,g.Const(2)),g.Const(1.3),
        g.Choose(g.Op("eq",count,g.Const(1)),g.Const(1.15),g.Const(1))),"火花魔法 · 嘭嘭轰击倍率");
    return g.Choose(SparkAvailable(g),multiple,g.Const(1),"普通重击不计入勋章");
  }
  BlueprintNode BoomExtra(SkillCanvas root,SkillCanvas g,int index){
    FlagInputs(root,SparkEnergy,SparkParty);
    var h=additions.Value[id]["charge"].Hits[0];
    var rate=g.N("talent","嘭嘭轰击 · 重击倍率",n=>n.Table=[..h.Rate]);g.Data(g.Query("rankAttack"),rate,"level");
    var strike=ActionHit(g,"嘭嘭轰击",h,"charge","嘭嘭轰击",rate:g.Op("multiply",rate,BoomScale(g)),keepCallbacks:true);
    var available=AllTrue(g,TwoWitches(g),Has(g,SparkActive),SparkAvailable(g));
    BlueprintNode fire=strike;
    if(index!=2){
      var draw=DrawReal(g,"火力全开 · 普攻追击");
      fire=Steps(g,g.Test(Is(g,SparkParty),"六命解锁"),draw,g.Test(g.Op("lt",draw,g.Const(.4)),"40% 概率追加重击"),strike);
    }
    return If(g,available,index==2?"第三段 · 追加嘭嘭轰击":"爆发期间持有爆裂火花",fire);
  }
}
