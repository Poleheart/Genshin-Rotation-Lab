namespace Rotation;

sealed partial class AtomicActors {
  const string Spark="爆裂火花",SparkEnergy="火花无限",Seals="丹火印",SealLimit="额外丹火印上限",
    SealCheap="额外重击减耗",SealConsumed="本次消耗的丹火印",SealBlaze="灼灼法眼";
  static BlueprintNode Critical(SkillCanvas g,BlueprintNode launch){
    var result=Part(g,"skillResultRead","本次命中的结算结果");
    g.Wire(launch,result,"ref","result");
    var test=g.N("skillTest","本目标受到暴击");g.Wire(result,test,"test","critical");
    return test;
  }
  static void SparkCharge(SkillCanvas g,BlueprintNode motion){
    FlagInputs(g,SparkEnergy,SparkParty);
    g.Data(g.Choose(SparkAvailable(g),g.Const(0),g.Const(50),"持有爆裂火花时不消耗体力"),motion,"stamina");
  }
  static void SparkHit(SkillCanvas g,BlueprintNode launch,BlueprintNode damage){
    g.Data(g.Choose(SparkAvailable(g),g.Const(.5),g.Const(0),"爆裂火花 · 快照增伤"),damage,"bonus");
    // The charge cost and the spark consumed on launch are sampled at different frames.
    g.Wire(launch,If(g,SparkAvailable(g),"取样后消耗爆裂火花",SpendSpark(g)),"in","ready");
    const string cd="火花无限回能间隔";
    var energy=g.Cmd("skillEnergy","全队恢复元素能量","火花无限",value:g.Const(2),configure:n=>n.Who="team");
    var effect=Steps(g,Critical(g,launch),g.Test(Is(g,SparkEnergy),"解锁火花无限"),
      g.Test(g.Op("not",Has(g,cd)),"回能就绪"),HaltStatus(g,cd,36),energy);
    g.Wire(launch,effect,"in","contact");
  }
  static void SealDeclarations(SkillCanvas g){
    g.Resource(Seals,4).Exposed=true;
    g.Resource(SealLimit,1);
  }
  static BlueprintNode SealMax(SkillCanvas g)=>g.Op("add",g.Const(3),g.Get(SealLimit),"丹火印上限");
  static BlueprintNode SealNow(SkillCanvas g)=>g.Choose(Has(g,Seals),g.Get(Seals),g.Const(0),"有效丹火印数");
  static void SealNormal(SkillCanvas g,BlueprintNode launch){
    var more=g.Op("min",SealMax(g),g.Op("add",g.Get(Seals),g.Const(1)),"丹火印增加一枚");
    var hit=Steps(g,g.Test(FirstContact(g,launch),"一次普攻最多获得一枚"),g.Test(HasFront(g),"烟绯在场"),
      g.Write(Seals,more),HaltStatus(g,Seals,600));
    g.Wire(launch,hit,"in","contact");
  }
  static void SealCharge(SkillCanvas g,BlueprintNode motion){
    SealDeclarations(g);
    g.Resource(SealCheap,1);g.Resource(SealBlaze,1);g.Resource(SealConsumed,4);
    var cost=g.Choose(Is(g,SealCheap),g.Const(.25),g.Const(.15),"每枚体力减耗比例");
    var rate=g.Op("subtract",g.Const(1),g.Op("multiply",cost,SealNow(g)),"剩余消耗比例");
    g.Data(Scale(g,rate,50,"重击体力消耗"),motion,"stamina");
    var clear=Steps(g,g.Set(Seals,0),Status(g,Seals,0));
    g.Chain(g.Entry("重击开始","preCharge"),g.Write(SealConsumed,SealNow(g)),
      g.Timer(1,"下一帧消耗丹火印",clear,"independent"));
    g.Chain(g.Entry("退场清除丹火印","swap"),g.Set(Seals,0),Status(g,Seals,0));
    var fallen=Watch(g,"fallen","队伍角色倒下");
    g.Chain(fallen,g.Test(Property(g,fallen,"isSelf"),"烟绯倒下"),g.Set(Seals,0),Status(g,Seals,0));
  }
  void SealScaling(SkillCanvas g,BlueprintNode range,BlueprintNode damage){
    var count=g.Get(SealConsumed);
    var radius=g.Op("min",g.Const(4),g.Op("add",g.Const(2.5),Scale(g,count,.5)),"印数决定重击半径");
    g.Data(radius,range,"width");
    var value=Ratio(g,0,0,"无印重击倍率");
    for(int i=1;i<=4;i++){
      value=g.Choose(g.Op("eq",count,g.Const(i)),Ratio(g,0,i,i+" 枚丹火印倍率"),value,"使用 "+i+" 枚丹火印");
    }
    g.Data(value,damage);
  }
  static void SealCritical(SkillCanvas g,BlueprintNode launch){
    const string used="灼灼法眼本击已生效";
    var area=g.N("skillRange","法眼作用范围",n=>{n.Text="circle";n.BoxW=3.5;});
    var probe=Part(g,"skillProbe","以本次暴击目标为中心");
    g.Wire(area,probe,"area","area");
    g.Wire(Part(g,"skillCenter","命中目标的位置",n=>n.Text="target"),probe,"center","setting");
    var damage=Part(g,"skillDamage",SealBlaze,n=>{n.Text=SealBlaze;n.HitTag="charge";n.Element="pyro";});
    g.Data(g.Const(.8,"额外攻击倍率"),damage);
    var attack=Part(g,"skillLaunch","发射灼灼法眼");
    g.Wire(probe,attack,"probe","probe");g.Wire(damage,attack,"damage","damage");
    g.Wire(Part(g,"skillAura","火元素附着",n=>{n.Shared=true;n.Value=1;}),attack,"aura","aura");
    StrikeNodes.Show(attack,"snapshot");StrikeNodes.Show(attack,"halt");StrikeNodes.Show(attack,"flight");
    g.Wire(Part(g,"skillFlight","取样后立即命中",n=>{n.Text="travel";n.Delay=0;}),attack,"flight","setting");
    g.Wire(Part(g,"skillSnapshot","十帧后取样",n=>n.Delay=10),attack,"snapshot","setting");
    g.Wire(Part(g,"skillHalt","命中停顿",n=>{n.OffsetY=.05;n.Shared=true;}),attack,"halt","setting");
    var extra=Steps(g,Critical(g,launch),g.Test(Is(g,SealBlaze),"已解锁灼灼法眼"),
      g.Test(HasFront(g),"烟绯在场"),g.Test(g.Op("not",Has(g,used)),"本次重击仅触发一次"),Status(g,used,1),attack);
    g.Wire(launch,extra,"in","contact");
  }
  static void SealTraits(J pkg){
    TraitSwitch(pkg,"c1","占理不饶人",SealCheap);
    TraitSwitch(pkg,"c6","是额外条款",SealLimit);
    TraitSwitch(pkg,"a4",SealBlaze,SealBlaze);
    var g=new SkillCanvas("关联条款");
    g.Resource(SealConsumed,4);
    var bonus=g.Cmd("skillStat","按消耗丹火印数量提高火元素伤害","关联条款",
      value:Scale(g,g.Get(SealConsumed),.05,"每枚提升 5%"),configure:n=>{n.Duration=360;n.Hitlag=true;n.Stat="pyro%";});
    g.Chain(g.Entry("施放重击时","preCharge"),bonus);
    ActorLayout.Definition(pkg,"a1")["name"]=g.Doc.Name;Bind(pkg,"a1",g);
  }
}
