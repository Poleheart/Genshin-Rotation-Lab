namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode TeamOf(SkillCanvas g,string el,int limit=0){
    var only=g.N("filterSet",ActorOps.AuraName(el)+"角色",n=>{n.Num=limit;n.Text="player";n.Status="stable";n.Element=el;});
    g.Wire(Members(g,"team"),only,"input","objects");return only;
  }
  static BlueprintNode NumberOf(SkillCanvas g,BlueprintNode input,string name){
    var count=g.N("summarize",name,n=>{n.Text="count";n.Key="element";});
    g.Wire(input,count,"objects","objects");return count;
  }
  static BlueprintNode MeleeActive(SkillCanvas g){
    var member=g.N("sampleObject","读取场上角色");Target(g,member,"active");
    return new AtomicEffects(g).WeaponIn(Property(g,member,"weapon","object"),"SWORD_ONE_HAND","CLAYMORE","POLE");
  }
  void SevenTools(SkillCanvas g){
    var p=new AtomicEffects(g);
    var multiplier=g.Choose(Is(g,RobotSkill("hydro")),g.Const(1.2),g.Const(1),"水元素队友提高治疗量");
    BlueprintNode Heal(int row,string title){
      var amount=g.Op("multiply",g.Query("atk"),Ratio(g,2,row,"治疗倍率"),"攻击力转化");
      var total=g.Op("add",amount,Ratio(g,2,row+1,"基础治疗量"),"基础回复量");
      return g.Cmd("skillHealScaled",title,title,value:g.Op("multiply",total,multiplier,"治疗量"),configure:n=>n.Who="active");
    }
    var active=Heal(0,"回复场上角色的生命值");
    var extra=Heal(2,"为生命值比例最低的队员额外治疗");
    var low=g.N("filterSet","生命值比例最低的一名队员",n=>{n.Text="player";n.Status="lowRatio";n.Num=1;n.Element="any";});
    Target(g,low,"team","input");g.Wire(low,extra,"objects","objects");
    var gain=GiveStat(g,RobotGift,"em",g.Const(100),360);
    g.Wire(Members(g,"active"),gain,"objects","objects");
    var eligible=g.Op("gt",p.ActiveStat("hpRatio","场上角色生命值比例"),g.Const(.7),"高于 70%");
    var bonus=Seq(g,If(g,Is(g,RobotGift),"突破四阶",gain),extra);
    var tick=Seq(g,If(g,eligible,"触发额外治疗",bonus),active,"结算本轮治疗");
    // First scheduled pulse is resolved immediately by the field at frame 12.
    PulseTask(g,"协同治疗",0,87,9,tick);
  }
}
