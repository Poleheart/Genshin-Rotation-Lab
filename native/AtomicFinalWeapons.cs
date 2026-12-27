namespace Rotation;

sealed partial class AtomicEffects {
  internal void Atlas(){
    const string cd="浮游四方冷却";
    var eligible=Own("damage",true,All(Tag("normal"),Ready(cd)));
    var draw=g.N("draw","符合条件的普通攻击命中时取样",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
    var threshold=Op("subtract",g.Const(1),Percent(50,"触发概率"),"抽样下界");
    var proc=Test(draw,Op("ge",draw,threshold,"抽样达到下界"),"获得高天流云的青睐");
    var panel=StrikePart("skillCaptureStats","触发时保存持有者面板");
    var cycle=WorldClock("流云每隔 147 帧选敌",147,6);
    var each=Nearest(15);
    var shot=FollowUp("天空之卷","weapon",Flat(1.6,.4,"流云攻击力倍率"),null,"current",1.2,delay:10,
      flightDelay:WeaponArg("travel",10,"飞行帧数"),stored:panel);
    g.Wire(eligible,draw);
    g.Chain(proc,TimerStatus(cd,1800),panel,cycle);
    g.Wire(cycle,each,"in","pulse");g.Wire(each,shot,"in","each");
  }
  internal void GreatMagic(){
    Attack("dmg%",16,4,Tag("charge"));
    var same=Team("sum","sameElement","同元素人数（含持有者）");
    var gimmick=Op("min",same,Number(3,"手法上限"),"手法层数");
    var gain=AsPercent(Times(gimmick,Refined(16,4,"每层手法攻击力"),"手法攻击力提升"));
    Define(ModSignature.Panel,"atk%",gain,null,true);
    g.Observe("手法层数",gimmick);
    var other=Op("subtract",Team("count","element","队伍人数"),same,"异元素人数");
    var layers=Op("min",other,Number(3,"演技上限"),"演技层数");
    var extra=Op("subtract",layers,g.Const(1),"超过第一层的演技");
    var speed=AsPercent(Op("add",Refined(4,2,"首层移动速度"),Times(extra,Percent(3,"额外每层移动速度"),"额外移动速度"),"演技移动速度"));
    Define(ModSignature.Panel,"movespd%",speed,Op("gt",layers,g.Const(0),"获得演技"),true);
    g.Observe("演技层数",layers);
  }
}

static partial class AtomicCatalog {
  static void FinalWeapons(Action<Recipe> add){
    add(new("weapon","skywardatlas","全元素伤害加成，流云保存面板后六次独立选敌与追击",false,[
      new("全元素伤害",0,a=>a.AllElements(a.Refined(12,3,"全元素伤害加成"))),
      new("浮游四方",0,a=>a.Atlas(),false)]));
    add(new("weapon","thefirstgreatmagic","重击伤害、同元素手法攻击力及异元素演技移动速度",false,[
      new("重击、手法与演技",0,a=>a.GreatMagic())]));
  }
}
