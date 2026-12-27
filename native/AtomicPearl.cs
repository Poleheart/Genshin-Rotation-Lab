namespace Rotation;

sealed partial class AtomicActors {
  const string PearlC6="六命 · 触发水元素伤害加成",PearlC4="四命 · 命中回能间隔";
  static void PearlVars(SkillCanvas g)=>g.Resource(PearlC6,999999);
  static void PearlSix(J pkg){
    var g=new SkillCanvas("珊瑚一心");PearlVars(g);
    var boost=g.Cmd("skillStat","水元素伤害加成提高 40%","珊瑚一心",.4,configure:n=>{n.Stat="hydro%";n.Duration=240;n.Shared=true;});
    g.Chain(g.Entry("仪来羽衣 · 治疗后","change",variable:PearlC6),boost);
    AddTalent(pkg,"c6",g);
  }
  void PearlHit(SkillCanvas g,BlueprintNode hit,BlueprintNode range,BlueprintNode damage,bool normal){
    g.Data(PearlBonus(g,normal?3:4),damage,"flat");
    g.Data(g.Choose(InTime(g,Pearl),g.Const(normal?1.2:4),g.Const(normal?.7:3.5),"仪来羽衣扩大范围"),range,"width");
    var team=Iterate(g,Members(g,"team"),"逐个计算治疗量");
    var percent=Property(g,team,"hpRatio","object");
    var low=g.Op("and",ConsAt(g,2),g.Op("le",percent,g.Const(.5)),"二命 · 队员生命值不超过一半");
    var extra=g.Choose(low,Scale(g,g.Query("hp"),.006),g.Const(0),"二命补充治疗");
    var amount=g.Op("add",HealthValue(g,2,1,"仪来羽衣 · 基础治疗"),extra);
    var heal=Healing(g,"仪来羽衣 · 全队治疗",amount,"self");Target(g,heal,"current");g.Wire(team,heal,"in","each");
    var high=g.Op("ge",new AtomicEffects(g).Team("max","hpRatio","全队最高生命值比例"),g.Const(.8),"治疗后达到 80%");
    var boost=If(g,g.Op("and",ConsAt(g,6),high),"六命 · 珊瑚一心",g.Add(PearlC6,1));
    var after=boost;
    if(normal){
      var restore=If(g,g.Op("and",ConsAt(g,4),g.Op("not",Has(g,PearlC4))),"四命 · 普攻命中回能",
        Steps(g,HaltStatus(g,PearlC4,12),g.Cmd("skillEnergy","命中恢复元素能量",PearlC4,.8)));
      after=Seq(g,boost,restore,"治疗后检查回能");
    }
    g.Respond(hit,"contact",Steps(g,g.Test(FirstContact(g,hit),"每次攻击只回复一次"),g.Test(InTime(g,Pearl),"仪来羽衣仍有效"),
      Seq(g,team,after,"先完成治疗")));
  }
  void PearlFish(SkillCanvas g,BlueprintNode hit,HitData h){
    var fish=ActionHit(g,"决水于溪 · 游鱼",h with{Rate=[],ICD="none",Width=1.2},"untyped","游鱼",flat:Scale(g,g.Query("hp"),.3));
    g.Respond(hit,"then",If(g,g.Op("and",ConsAt(g,1),InTime(g,Pearl)),"一命 · 末段放出游鱼",fish));
  }
}
