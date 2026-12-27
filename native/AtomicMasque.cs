namespace Rotation;

sealed partial class AtomicActors {
  const string BloodDebt="血偿勒令",BloodDue="血偿勒令 · 结清",DebtCap="血偿勒令 · 尚可获得的生命之契",DebtLimit="血偿勒令 · 获得限制",
    DebtPart="回收 · 本次生命之契",DebtGate="红死之宴 · 消耗间隔",DebtBoost="唯苦痛可偿还",DebtC1="红死之宴 · 一命",
    DebtC2="厄月血火",DebtC4="回收 · 减少冷却与回复能量",DebtC6="共飨新生",DebtHeal="厄月将升 · 治疗";
  static void DebtInputs(SkillCanvas g){
    FlagInputs(g,"红死之宴",DebtBoost,DebtC2,DebtC4,DebtC6);
    foreach(var k in new[]{DebtCap,DebtPart})g.Resource(k,9999999).Real=true;
  }
  static BlueprintNode DebtAmount(SkillCanvas g)=>new AtomicEffects(g).Actor("hpDebt");
  static BlueprintNode MasqueActive(SkillCanvas g)=>Is(g,"红死之宴");
  static BlueprintNode DebtDamage(SkillCanvas g,BlueprintNode rate){
    var product=g.Op("multiply",rate,DebtAmount(g),"倍率乘以当前生命之契");
    return g.Op("multiply",g.Op("divide",product,g.Query("hp"),"换算为攻击力倍率"),g.Query("atk"),"生命之契提供基础伤害附加值");
  }
  static BlueprintNode AllResistance(SkillCanvas g,BlueprintNode ratio,string prefix,int duration){
    var keys=new[]{"pyro","hydro","electro","cryo","dendro","geo","anemo","physical"};
    return Steps(g,keys.Select(k=>GiveStat(g,prefix+" · "+(k=="physical"?"物理":ActorOps.AuraName(k))+"抗性",k+"_res",ratio,duration)).ToArray());
  }
  void MasqueTalents(J pkg){
    TalentFlags(pkg,("c2",DebtC2),("c4",DebtC4),("c6",DebtC6));
    var resilience=new SkillCanvas("唯力量可守护");
    var extra=resilience.Op("max",resilience.Const(0),resilience.Op("subtract",resilience.Query("atk"),resilience.Const(1000)),"超过 1000 的攻击力");
    var gain=resilience.Op("min",Scale(resilience,extra,.0001,"每 100 点提升 1%"),resilience.Const(.2,"20% 上限"));
    resilience.Wire(resilience.Entry("按当前攻击力计算抗性","init"),AllResistance(resilience,gain,"唯力量可守护",0));
    AddTalent(pkg,"a4",resilience);
    var one=new SkillCanvas(DebtC1);FlagInputs(one,"红死之宴",DebtC1);
    var effects=new AtomicEffects(one);
    var state=effects.Actor("motionState");
    var attacking=one.Op("or",one.Op("eq",state,effects.StateMenu("normal")),one.Op("eq",state,effects.StateMenu("charge")),"普通攻击或重击");
    var guard=one.N("constructMod","红死之宴 · 抗打断",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    one.Data(AllTrue(one,MasqueActive(one),attacking),guard,"gate");one.Data(effects.Percent(100,"降低所受削韧"),guard);
    var bind=one.N("bindMod","红死之宴普攻与重击期间生效",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    one.Wire(guard,bind,ModifierNodes.AddSlot(bind,"红死之宴 · 抗打断"),"effect");
    one.Chain(one.Entry("一命 · 提升红死之宴","init"),one.Set(DebtC1,1),bind);
    AddTalent(pkg,"c1",one);
    var g=new SkillCanvas("唯厄月可知晓");
    FlagInputs(g,"红死之宴");
    var restrict=g.Cmd("skillRestrictHeal","仅接受自己的厄月将升治疗",g.Doc.Name,configure:n=>{n.Duration=0;n.Text=DebtHeal;});
    g.Chain(g.Entry("战斗中限制治疗并提高火元素伤害","init"),restrict,GiveStat(g,"火元素伤害加成","pyro%",g.Const(.4)));
    var ev=Watch(g,"hpDebt","生命之契发生变化");
    var ready=g.Op("ge",DebtAmount(g),Scale(g,g.Query("hp"),.3,"生命值上限的 30%"),"进入红死之宴");
    g.Chain(ev,g.Test(OwnSource(g,ev),"自己的生命之契发生变化"),If(g,ready,"检查生命之契比例",g.Set("红死之宴",1),g.Set("红死之宴",0)));
    AddTalent(pkg,"innate",g);
    g=new SkillCanvas(DebtBoost);DebtInputs(g);
    g.Chain(g.Entry("血偿勒令可以升级","init"),g.Set(DebtBoost,1));
    var defeat=Watch(g,"exit","带有血偿勒令的敌人被击败");
    var check=g.Test(TargetMark(g,BloodDebt,"target"),"击败前仍有血偿勒令");
    var remove=g.Cmd("skillMarkEnemy","移除倒下目标的勒令",BloodDebt,configure:n=>n.Duration=0);Target(g,remove,"target");
    g.Chain(defeat,check,Seq(g,CollectDebt(g,g.Const(1.3,"击败目标获得生命之契")),remove));
    AddTalent(pkg,"a1",g);
  }
  static BlueprintNode CollectDebt(SkillCanvas g,BlueprintNode rate){
    var amount=g.Op("multiply",g.Query("hp"),rate,"按生命值上限计算生命之契");
    var take=g.Choose(Has(g,DebtLimit),g.Op("min",amount,g.Get(DebtCap),"同次战技获取上限"),amount);
    return Steps(g,g.Write(DebtPart,take),g.Cmd("skillDebt","获得生命之契",value:g.Get(DebtPart)),
      g.Write(DebtCap,g.Op("max",g.Const(0),g.Op("subtract",g.Get(DebtCap),g.Get(DebtPart)),"扣除本次获取量")));
  }
  BlueprintNode HarvestDebt(SkillCanvas g){
    var targets=EnemiesIn(g,"前方三米处，半径 6.5 米",6.5,y:3);
    var each=Iterate(g,targets,"逐个回收血偿勒令");
    var due=TargetMark(g,BloodDue);
    var rate=g.Choose(due,g.Const(1.3),g.Const(.65),"血偿勒令 · 结清时翻倍");
    var four=If(g,AllTrue(g,Is(g,DebtC4),g.Op("not",Has(g,DebtC4))),"每十秒至多一次",
      Steps(g,HaltStatus(g,DebtC4,600),g.Cmd("skillReduce","元素爆发冷却时间缩短 2 秒","burst",120),g.Cmd("skillEnergy","恢复 15 点能量",DebtC4,15)));
    var h=Spell(1,0,"pyro",6.5,50,0,snapshot:50,kind:"none",center:"primary") with{Y=3};
    var flame=ActionHit(g,DebtC2,h,"untyped",DebtC2,rate:g.Const(9,"攻击力的 900%"));
    var two=If(g,AllTrue(g,Is(g,DebtC2),Is(g,DebtBoost),due,g.Op("not",Has(g,DebtC2))),"回收结清且二命就绪",ChainParts(g,HaltStatus(g,DebtC2,600),AllResistance(g,g.Const(.2,"所有元素与物理抗性提高 20%"),DebtC2,900),flame));
    var collect=ChainParts(g,CollectDebt(g,rate),MarkFor(g,BloodDebt,0),four,two,MarkFor(g,BloodDue,0));
    g.Wire(each,If(g,TargetMark(g,BloodDebt),"仍有血偿勒令",collect),"in","each");
    return each;
  }
  void MasqueStrike(SkillCanvas g,HitData h,int i,string label){
    var enhanced=h with{Element="pyro",NoInfusion=true,Width=i switch{0=>1.9,1=>3.1,2=>3.4,3=>3.3,4=>2.8,_=>3.7},Length=i switch{0=>4.2,2=>5.6,_=>h.Length}};
    var plain=ActionHit(g,label,h,"normal","普通攻击");
    var rate=g.Op("add",TalentBy(g,0,0,"红死之宴伤害提升"),g.Choose(Is(g,DebtC1),g.Const(1),g.Const(0),"一命额外提升 100%"));
    var fire=ActionHit(g,label+" · 红死之宴",enhanced,"normal","强化普通攻击",flat:DebtDamage(g,rate));
    var use=Steps(g,g.Test(AllTrue(g,MasqueActive(g),g.Op("not",Has(g,DebtGate))),"一次多目标命中只消耗一次"),HaltStatus(g,DebtGate,2),
      g.Cmd("skillDebt","消耗当前生命之契的 7.5%",value:Scale(g,DebtAmount(g),-.075)),g.Cmd("skillReduce","万相化灰冷却时间缩短 0.8 秒","skill",48));
    g.Respond(fire,"contact",use);g.Respond(plain,"contact",use);
    If(g,MasqueActive(g),"出手时检查红死之宴",fire,plain);
  }
  BlueprintNode MasqueMelee(SkillCanvas g,HitData h,string tag,BlueprintNode normal,string title){
    var fire=ActionHit(g,title+" · 红死之宴",h with{Element="pyro",NoInfusion=true},tag,title);
    return If(g,MasqueActive(g),"红死之宴 · 转为无法覆盖的火元素伤害",fire,normal);
  }
}
