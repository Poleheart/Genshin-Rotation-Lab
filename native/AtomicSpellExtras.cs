namespace Rotation;

sealed partial class AtomicEffects {
  internal BlueprintNode Population(string element)=>Summarize(ElementMembers(g.N("objects","全队",n=>n.Text="team"),element,"队员"),"count","","","符合条件的队员人数");
}

sealed partial class AtomicActors {
  const string QuillStorm="箓灵 · 领域",WindPrayer="祈风之赐",BannerRefresh="大将旗指物 · 刷新",BannerQ="大将威仪 · 持续";
  void Banner(J pkg){
    var g=new SkillCanvas("大将旗指物与大将威仪 · 共用加成");
    g.Resource(BannerRefresh,100000);
    var level=Ratio(g,1,0,"战技防御力提升");g.Data(g.Query("rankSkill"),level,"level");
    var grant=ActiveBuff(g,"大将旗指物 · 防御力","def",level,120);
    var geo=ActiveBuff(g,"大将旗指物 · 岩元素伤害","geo%",g.Const(.15),120);
    var count=new AtomicEffects(g).Population("geo");
    var check=If(g,g.Op("ge",count,g.Const(3)),"摧碎",geo);
    const string guard="大将旗指物 · 难破";
    var two=If(g,g.Op("ge",count,g.Const(2)),"难破",MemberMark(g,guard,120,"active"));
    g.Chain(g.Entry("刷新强化效果","change",variable:BannerRefresh),grant,Seq(g,two,check,"检查双岩与三岩"));
    var mod=g.N("constructMod","难破 · 抗打断",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    g.Data(HasMemberMark(g,Members(g,"active"),guard),mod,"gate");
    g.Data(new AtomicEffects(g).Percent(50,"削韧降低 50%"),mod);
    var mount=g.N("bindMod","检查场上角色是否仍有难破",n=>{n.Text="mount";n.Who="active";n.Allowed=[];});
    g.Wire(mod,mount,ModifierNodes.AddSlot(mount,"抗打断"),"effect");
    g.Wire(g.Entry("登记难破","init"),mount);
    AddTalent(pkg,"innate",g);
  }
  static void Hurricane(J pkg){
    var g=new SkillCanvas("七窟遗智");
    const string key="护风之佑 · 冷却";
    var hit=Watch(g,"beforeHit","每次伤害结算前");
    var air=g.N("eventElement","风元素命中",n=>n.Element="anemo");
    var ok=g.Op("and",MarkOf(g,hit,WindPrayer),g.Op("not",Has(g,key)),"拥有祈风之赐且已就绪");
    var kind=new AtomicEffects(g).Tag("normal","charge","plunge","skill","hold","burst");
    var check=g.Op("and",ok,g.Op("and",air,kind),"符合攻击条件");
    var bonus=Scale(g,new AtomicEffects(g).Actor("stat","base_atk"),.32,"珐露珊的基础攻击力转化");
    g.Chain(hit,g.Test(check,"护风之佑"),g.Cmd("skillHitFlat","附加本击伤害",value:bonus),Status(g,key,48));
    AddTalent(pkg,"a4",g);
  }
}
