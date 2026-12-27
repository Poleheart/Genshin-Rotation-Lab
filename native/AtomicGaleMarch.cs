namespace Rotation;

sealed partial class AtomicActors {
  const string MarchRush="狂飙突进",MarchTwin="晓风的行军 · 共鸣倍率",MarchChoice="狂飙突进 · 武器元素",
    MarchStacks="苍牙之誓 · 层数",MarchBuff="苍牙之誓",MarchICD="风帜的先引 · 叠层冷却",
    MarchPower="四风将起 · 首击加倍",MarchHit="四风将起 · 已缩减次数",MarchC1="来吧，朋友，让我们在月下共舞",
    MarchC2="待天光破晓，我们便要踏上征途",MarchC6="我心爱的蒙德呀，依然屹立如初",
    MarchFreeSkill="四风将起 · 无需次数",MarchFreeCharge="狂飙突进 · 重击无需次数";
  static readonly string[] MarchKinds=["pyro","hydro","electro","cryo"];
  static void MarchValues(SkillCanvas g){
    g.Resource(MarchChoice,7);g.Resource(MarchTwin,3,1).Real=true;g.Resource(MarchHit,15);g.Resource(MarchStacks,4);
    FlagInputs(g,MarchPower,MarchC1,MarchC2,MarchC6);
  }
  static BlueprintNode MarchConverted(SkillCanvas g)=>g.Op("not",Same(g,MarchChoice,7),null,"队中有火、水、雷、冰元素角色");
  static BlueprintNode MarchForm(SkillCanvas g)=>AllTrue(g,Has(g,MarchRush),MarchConverted(g));
  static BlueprintNode MarchBoost(SkillCanvas g)=>g.Choose(Has(g,MarchBuff),Scale(g,g.Get(MarchStacks),.075),g.Const(0),"风帜的先引 · 每层 7.5%");
  static BlueprintNode MarchSwirl(SkillCanvas g)=>g.Op("or",g.N("eventKey","扩散",n=>n.Key="swirl"),
    g.N("eventKey","星扩散",n=>n.Key="stellarswirl"),"扩散或星扩散");
  static void MarchElement(SkillCanvas g){
    var el=g.Const(7,"物理");
    foreach(var k in MarchKinds.Reverse()){
      var count=NumberOf(g,TeamOf(g,k),ActorOps.AuraName(k)+"元素队员数");
      el=g.Choose(g.Op("gt",count,g.Const(0)),g.Const(Array.IndexOf(SkillImpact.Elements,k),ActorOps.AuraName(k)),el,"优先"+ActorOps.AuraName(k));
    }
    g.Wire(g.Entry("队伍中火、水、雷、冰依次优先","init"),g.Write(MarchChoice,el));
  }
  static void MarchTraits(J pkg){
    TalentFlags(pkg,("c1",MarchC1),("c2",MarchC2));
    var g=new SkillCanvas("晓风的行军");MarchValues(g);
    const string rate="晓风的行军 · 元素伤害加成";
    g.Resource(rate,1).Real=true;
    BlueprintNode Double(string k)=>g.Op("ge",NumberOf(g,TeamOf(g,k),ActorOps.AuraName(k)+"角色数"),g.Const(2));
    var two=Double("anemo");
    var same=MarchKinds.Select(Double).Aggregate((a,b)=>g.Op("or",a,b));
    var coefficient=g.Choose(g.Op("and",two,same),g.Const(2.2),g.Choose(g.Op("or",two,same),g.Const(1.4),g.Const(1)),"双风与同元素队员");
    BlueprintNode Refresh()=>g.Write(rate,g.Op("min",Scale(g,g.Query("nonExtraAtk"),.0001),g.Const(.25),"每千点攻击力提高 10%，上限 25%"));
    var mods=new List<BlueprintNode>{g.Entry("开始行军","init"),g.Write(MarchTwin,coefficient),Refresh(),
      PulseTask(g,"每秒重新取样",60,60,36000,Refresh(),true),GiveStat(g,"晓风 · 风伤","anemo%",g.Choose(MarchConverted(g),g.Get(rate),g.Const(0)))};
    foreach(var k in MarchKinds){
      var value=g.Choose(Same(g,MarchChoice,Array.IndexOf(SkillImpact.Elements,k)),g.Get(rate),g.Const(0));
      mods.Add(GiveStat(g,"晓风 · "+ActorOps.AuraName(k),k+"%",value));
    }
    g.Chain([..mods]);AddTalent(pkg,"a1",g);
    g=new SkillCanvas("风帜的先引");MarchValues(g);
    var rx=Watch(g,"reaction","任意队员触发扩散");
    var open=AllTrue(g,MarchSwirl(g),Property(g,rx,"isEnemy"),g.Op("not",MarkOf(g,rx,MarchICD)));
    var next=g.Choose(Has(g,MarchBuff),g.Op("add",g.Get(MarchStacks),g.Const(1)),g.Const(1));
    g.Chain(rx,g.Test(open,"每名队员每秒一次"),MemberMark(g,MarchICD,60,"source"),g.Write(MarchStacks,next),HaltStatus(g,MarchBuff,480));
    g.Chain(g.Entry("普通攻击与重击增伤","init"),AttackBuff(g,MarchBuff+" · 普攻","dmg%","normal",MarchBoost(g)),
      AttackBuff(g,MarchBuff+" · 重击","dmg%","charge",MarchBoost(g)));
    AddTalent(pkg,"a4",g);
    g=new SkillCanvas("因为无人能夺去我们歌唱的自由");
    rx=Watch(g,"reaction","自身触发扩散时");
    var first=g.Test(AllTrue(g,OwnSource(g,rx),Property(g,rx,"isEnemy"),MarchSwirl(g)),"四命 · 扩散");
    var party=GiveStat(g,"四命 · 风元素伤害加成","anemo%",g.Const(.2),600,"team");
    g.Chain(rx,first,party);
    foreach(var k in MarchKinds){
      var hit=new AtomicEffects(g).MatchElement(rx,"reactedElement",k);
      if(k=="cryo")hit=g.Op("or",hit,g.N("eventKey","星扩散",n=>n.Key="stellarswirl"));
      g.Respond(party,"then",If(g,hit,"扩散"+ActorOps.AuraName(k),GiveStat(g,"四命 · "+ActorOps.AuraName(k),k+"%",g.Const(.2),600,"team")));
    }
    AddTalent(pkg,"c4",g);
    g=new SkillCanvas(MarchC6);MarchValues(g);
    g.Chain(g.Entry("每层提高 20% 暴击伤害","init"),g.Set(MarchC6,1),GiveStat(g,"风帜 · 暴击伤害","cd",g.Choose(Has(g,MarchBuff),Scale(g,g.Get(MarchStacks),.2),g.Const(0))));
    AddTalent(pkg,"c6",g);
  }
}
