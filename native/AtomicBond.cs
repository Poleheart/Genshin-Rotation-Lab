namespace Rotation;

// A bond lives on the character, so weapons, actors and healing all see the
// same balance. Use the actual, clamped delta when a passive stores a change.
sealed partial class AtomicEffects {
  BlueprintNode IssueBond(double rate){
    var amount=Op("multiply",Actor("maxHP"),Percent(rate,"生命之契比例"),"按生命值上限计算");
    return g.Cmd("skillDebt","赋予生命之契",value:amount,configure:n=>n.Who="self");
  }
  internal void Absolution(){
    var gain=Op("gt",Event("field.amount"),g.Const(0),"生命之契增加");
    RefreshLayers("获得生命之契后增伤",3,360,Own("hpDebt",false,gain),
      count=>AsPercent(Op("multiply",Refined(16,4,"每层伤害加成"),count,"叠层增伤")),"dmg%",ModSignature.Attack);
  }
  internal void CrimsonMoon(){
    const string cd="重击赋予冷却";
    g.Chain(Own("hit",true,All(Tag("charge"),Ready(cd))),TimerStatus(cd,840),IssueBond(25));
    var amount=Actor("hpDebt");
    var any=Op("gt",amount,g.Const(0),"持有生命之契");
    var high=Op("ge",amount,Op("multiply",Actor("maxHP"),Percent(30,"强化门槛"),"所需生命之契"),"达到门槛");
    Define(ModSignature.Panel,"dmg%",Refined(12,4,"基础增伤"),any);
    Define(ModSignature.Panel,"dmg%",Refined(24,8,"额外增伤"),high);
  }
  internal void Finale(){
    const string cd="战技冷却",sum="累计获得生命之契";
    var start=TimerStatus(cd,600);
    g.Wire(Own("skill",true,Ready(cd)),start);
    var bonus=Timed(start,"战技后攻击力",900,ModSignature.Panel,"atk%",Refined(12,3,"攻击力提升"));
    g.Wire(bonus,IssueBond(25));
    g.Resource(sum,10000000,0,false).Real=true;
    var ev=Own("hpDebt");
    var delta=Event("field.amount");
    var total=g.Get(sum);
    var branch=Test(ev,Op("gt",delta,g.Const(0),"实际增加"),"记录实际获得量");
    g.Wire(branch,g.Write(sum,Op("add",total,delta,"累加新获得量")));
    var ready=g.N("equipBranch","清除后结算");
    g.Wire(branch,ready,"in","else");
    g.Data(All(Op("eq",Actor("hpDebt"),g.Const(0),"生命之契已清除"),
      Op("ge",total,g.Const(.0001),"存在未结算值")),ready,"test");
    var raw=Op("multiply",total,Refined(2.4,.6,"生命之契转化比例"),"转化为攻击力");
    var cap=Op("min",raw,Flat(150,37.5,"攻击力上限"),"限制转化值");
    g.Wire(Timed(ready,"清除后提升攻击力",900,ModSignature.Panel,"atk",AsAmount(cap)),g.Set(sum,0));
    g.Observe(sum,total);
  }
  BlueprintNode GrantElements(string title,int duration,BlueprintNode amount)=>
    Grant(title,duration,1,SkillImpact.Elements.Take(7).Select(x=>
      (BlueprintPane.StatName(x+"%"),Definition(ModSignature.Panel,x+"%",amount,null,false))).ToArray());
  internal void InfusionGain(bool fire){
    var ev=Listen("selfAura");
    const string cd="附着触发冷却";
    string[] allowed=fire?["pyro"]:["hydro","cryo","electro","dendro"];
    var matches=Any(allowed.Select(el=>MatchElement(ev,"elementId",el)));
    var start=TimerStatus(cd,720);
    g.Wire(OwnEvent(ev,false,All(matches,Ready(cd))),start);
    if(fire)Timed(start,"受到火元素附着",900,ModSignature.Panel,"atk%",Refined(16,4,"攻击力提升"));
    else g.Wire(start,GrantElements("受到水、冰、雷或草元素附着",900,Refined(12,3,"全元素伤害加成")));
  }
  internal void Purity(){
    const string cd="战技冷却",sum="累计清除量",marked="战技待结算";
    g.Resource(marked,1,0,false);
    g.Resource(sum,10000000,0,false).Real=true;
    var total=g.Get(sum);
    var start=TimerStatus(cd,600);
    g.Wire(Own("skill",true,Ready(cd)),start);
    var initial=GrantElements("施放战技后增伤",900,Refined(8,2,"全元素伤害加成"));
    g.Chain(start,initial,g.Set(marked,1),IssueBond(24));
    var delta=Event("field.amount");
    var decrease=Op("lt",delta,g.Const(0),"实际清除生命之契");
    var pending=Op("eq",g.Get(marked),g.Const(1),"战技待结算");
    var save=g.Write(sum,Op("subtract",total,delta,"只累计本次清除量"));
    g.Wire(Own("hpDebt",false,All(decrease,pending)),save);
    var gate=Test(save,Op("eq",Actor("hpDebt"),g.Const(0),"生命之契已清除"),"已全部清偿");
    var units=Op("divide",total,Number(1000,"每档生命之契"),"折算档数");
    var value=Op("multiply",units,Refined(2,.5,"每档伤害加成"),"转化增伤");
    var capped=AsPercent(Op("min",value,Refined(12,3,"增伤上限"),"限制转化值"));
    g.Chain(gate,GrantElements("清除后增伤",900,capped),g.Set(marked,0),g.Set(sum,0));
    g.Observe(sum,total);
  }
}
static partial class AtomicCatalog {
  static void BondWeapons(Action<Recipe> add){
    add(new("weapon","absolution","常驻暴击伤害，获得生命之契时叠加增伤",false,[
      new("暴击伤害",0,a=>a.Define(ModSignature.Panel,"cd",a.Refined(20,5,"暴击伤害"))),
      new("获得生命之契",0,a=>a.Absolution())
    ]));
    add(new("weapon","crimsonmoonssemblance","重击命中后赋予生命之契，按当前持有量分两档增伤",false,[
      new("重击赋予与分档增伤",0,a=>a.CrimsonMoon())
    ]));
    add(new("weapon","finaleofthedeep","战技后提高攻击力并赋予生命之契，清除时转化累计获得量",false,[
      new("生命之契与攻击力",0,a=>a.Finale(),false)
    ]));
    add(new("weapon","flowingpurity","战技后提高元素伤害并赋予生命之契，分次清除按实付量累计，在清空时转化为元素增伤",false,[
      new("生命之契与元素伤害",0,a=>a.Purity(),false)
    ]));
  }
}
