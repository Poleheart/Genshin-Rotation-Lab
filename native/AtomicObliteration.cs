namespace Rotation;

sealed partial class AtomicActors {
  BlueprintNode SeverBlows(SkillCanvas g,bool counter){
    var rate=counter?g.Const(1.8,"反击倍率"):Scale(g,VoidScale(g,false),1.8,"普攻协同倍率");
    BlueprintNode Strike(int i){
      var h=Spell(1,0,"cryo",5,3*i,0,1,3*i,kind:"slash",icd:counter?"charge":"normal");
      return ActionHit(g,"至源 · "+(counter?"受击反击":"普通攻击协同")+" "+i,h,counter?"charge":"normal","至源",rate:rate);
    }
    return Steps(g,Strike(1),Strike(2),Strike(3));
  }
  void ObliterationBoost(SkillCanvas g){
    var ev=Watch(g,"beforeHit","普通攻击即将命中");
    var valid=AllTrue(g,OwnSource(g,ev),TypeIs(g,"normal"),Is(g,VoidNext),Has(g,VoidFast),g.Op("not",Has(g,VoidGate)));
    var value=Ratio(g,2,3,"未吸收时普通攻击加成");
    for(int i=1;i<=3;i++)value=g.Choose(Same(g,VoidStore,i),Ratio(g,2,i+3,"吸收 "+i+" 个时普通攻击加成"),value,"按吸收数选择倍率");
    var boost=g.Cmd("skillHitStat","提高本次普通攻击伤害",value:value,configure:n=>n.Stat="dmg%");
    g.Chain(ev,g.Test(valid,"极恶技 · 尽，每 0.1 秒一次"),HaltStatus(g,VoidGate,6),g.Add(VoidNext,-1),boost);
  }
  void Obliteration(SkillCanvas root,BlueprintNode m,CastData p){
    VoidInputs(root);ObliterationBoost(root);
    var next=Watch(root,"actionStart","下一动作开始时结束吸收");
    root.Chain(next,root.Test(Has(root,VoidWind),"已提前衔接下一个动作"),Status(root,VoidWind,0));
    var mode=Has(root,VoidFlash);
    var sufficient=root.Op("ge",root.Get(VoidSS),root.Const(50),"至少五十点蛇之狡谋");
    root.Data(root.Op("or",mode,sufficient,"七相一闪期间不要求蛇之狡谋"),m,"burstReady");
    AlternateTiming(root,m,p,mode,41,39,new(){["attack"]=39,["charge"]=39,["dash"]=40,["jump"]=40,["swap"]=39});
    var g=root.Cue("obliteration",Title(2),0,false,"start","元素爆发");
    var cap=g.Choose(Is(g,VoidC2),g.Const(22),g.Const(12),"二命提高计入爆发的上限");
    var stock=g.Op("subtract",g.Get(VoidSS),g.Const(50),"超过基础消耗的点数");
    var overrideValue=Param(g,"surplus","额外蛇之狡谋","未填时按实际资源计算，非负值仅覆盖本次伤害计算的额外点数。",-1);
    var extra=g.Choose(g.Op("lt",overrideValue,g.Const(0)),stock,overrideValue,"使用实际值或测试输入");
    var amount=g.Op("min",cap,g.Op("max",g.Const(0),extra),"本次增幅点数");
    var rise=g.Op("multiply",amount,Ratio(g,2,2,"每点额外倍率"));
    var factor=VoidScale(g,true);
    BlueprintNode Rate(int row)=>g.Op("multiply",factor,g.Op("add",Ratio(g,2,row,"基础倍率"),rise),"计入蛇之狡谋与死河渡刻");
    var slash=Rate(0);var final=Rate(1);
    var blows=p.Hits.Select((h,i)=>ActionHit(g,i==5?"极恶技 · 灭 · 终结":"极恶技 · 灭 · 第 "+(i+1)+" 斩",
      h,"burst","元素爆发",rate:i==5?final:slash)).ToArray();
    var h=Spell(2,0,"cryo",5,12,0,1,12,kind:"none",icd:"burst");
    var sever=ActionHit(g,"至源 · 元素爆发协同",h,"burst","至源",rate:Scale(g,factor,7.5));
    var count=VoidCount(g,true);
    var use=If(g,g.Op("gt",count,g.Const(0)),"消耗全部至源",Seq(g,Repeat(g,count,sever,"按层数追加伤害"),VoidClear(g,true)));
    var cost=g.Timer(7,"清空蛇之狡谋",g.Set(VoidSS,0),"independent");
    var ruin=Steps(g,[..blows,cost,use]);
    var buff=g.Timer(39,"坠渊 · 施放结束后提高攻击力",Status(g,VoidTwo,750),"independentCharacter");
    var extinction=Steps(g,Status(g,VoidFast,750),g.Set(VoidNext,10),g.Write(VoidStore,VoidCount(g,false)),g.Add(VoidGather,1),
      HaltStatus(g,VoidWind,41),If(g,Is(g,VoidC2),VoidC2,buff));
    If(g,Has(g,VoidFlash),"七相一闪期间替换为特殊爆发",extinction,ruin);
  }
}
