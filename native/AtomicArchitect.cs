namespace Rotation;

sealed partial class AtomicActors {
  const string Dome="繁绘隅穹",DomeMastery="工艺家的奇想",DomeLayers="工艺家的奇想 · 叠层",DomePulse="天园的理想",
    DomeSpeed="御驿的径迹",DomeCare="高门的谒礼",DomeHeal="营造者的担当";
  static void ArchitectTraits(J pkg){
    TalentFlags(pkg,("c1",DomeCare),("c2",DomeSpeed),("a4",DomeMastery),("c6",DomePulse));
    var a=new SkillCanvas(DomeHeal);
    var struck=Watch(a,"incoming","草原核伤害结算前");
    var can=AllTrue(a,Property(a,struck,"isSelf"),a.Op("not",Has(a,DomeHeal)),TypeIs(a,"bloom","burgeon","hyperbloom"));
    var heal=Healing(a,DomeHeal,Scale(a,a.Query("em"),3,"自身精通的三倍"),"self",Given(a));
    a.Chain(struck,a.Test(can,"自身受击，每半秒至多回复一次"),HaltStatus(a,DomeHeal,30),heal);
    AddTalent(pkg,"a1",a);
    var c=new SkillCanvas("百柱的酣宴");
    c.Chain(c.Entry("初始化绽放加成","init"),c.Cmd("skillReact","提升自身草原核迸发伤害",c.Doc.Name,.6,configure:n=>n.HitTag="bloom"));
    AddTalent(pkg,"c4",c);
  }
  static BlueprintNode RipenSeeds(SkillCanvas g,bool onEnemy=false){
    var area=ScreenSet(g,"cores",onEnemy?4:5,"范围内的普通草原核",true);
    if(onEnemy)area.Text="victim";
    var op=g.Cmd("skillSetCoreLife","下一次草原核更新时迸发",configure:n=>n.Duration=1);
    g.Wire(area,op,"objects","objects");return op;
  }
  void ArchitectSkill(SkillCanvas root,CastData p){
    FlagInputs(root,DomeCare);
    var g=root.Cue("scan","梅赫拉克 · 扫描",0,false,"attacks","元素战技");
    var shot=ActionHit(g,Title(1),p.Hits[0],"skill","画则巧施");
    SpellParticle(g,shot,0,"dendro");
    var heal=GiveStat(g,DomeCare,"heal",g.Const(.25),180);
    g.Chain(shot,g.Timer(33,"一命 · 提高治疗加成",If(g,Is(g,DomeCare),"高门的谒礼",heal),"independent"),
      g.Timer(38,"命中三帧后扫描草原核",RipenSeeds(g),"independent"));
  }
  void ArchitectBurst(SkillCanvas g,CastData p){
    FlagInputs(g,DomeMastery,DomePulse,DomeSpeed);g.Resource(DomeLayers,4);
    var on=InTime(g,Dome);
    var em=GiveStat(g,DomeMastery,"em",g.Choose(on,Scale(g,g.Get(DomeLayers),25),g.Const(0)));
    var speed=GiveStat(g,DomeSpeed,"atkspd%",g.Choose(AllTrue(g,on,Is(g,DomeSpeed)),g.Const(.15),g.Const(0)));
    g.Chain(g.Entry("初始化","init"),StancePoise(g,Dome),em,speed);
    var begin=g.Cue("dome","繁绘隅穹 · 草元素附魔",0,false,"attacks","施放与引爆");
    var attack=ActionHit(begin,Title(2),p.Hits[0],"burst",Dome);
    const string sharing="繁绘隅穹 · 未离场";
    g.Resource(sharing,1);
    // Each recipient extends the bonus by their own hitlag, independently of the wielder.
    var increase=begin.Choose(Is(begin,sharing),TalentBy(begin,2,0,"全队草原核迸发伤害提高"),begin.Const(0));
    var seeds=begin.Cmd("skillReact","提高全队绽放伤害",Dome,value:increase,configure:n=>{n.Who="team";n.HitTag="bloom";n.Duration=720;n.Hitlag=true;});
    var burst=Steps(begin,RipenSeeds(begin),HaltStatus(begin,Dome,720),begin.Set(sharing,1),seeds);
    begin.Chain(begin.Set(DomeLayers,0),attack,begin.Timer(36,"展开天穹",burst,"independent"));
    g.Chain(g.Entry("换人结束天穹","swap"),Status(g,Dome,0),g.Set(DomeLayers,0),g.Set(sharing,0));
    var ev=Watch(g,"hit","强化期间普通攻击、重击与下落攻击命中");
    var gate=AllTrue(g,OwnSource(g,ev),Has(g,Dome),TypeIs(g,"normal","charge","plunge"));
    var stack=AllTrue(g,Is(g,DomeMastery),g.Op("lt",g.Get(DomeLayers),g.Const(4)),g.Op("not",Has(g,DomeMastery)));
    var raise=If(g,stack,"每六帧至多一层",Steps(g,HaltStatus(g,DomeMastery,6),g.Add(DomeLayers,1)));
    var art=Spell(2,0,"dendro",4,18,0,center:"target",kind:"none") with{Factor=.01,Halt=5.4};
    var additional=ActionHit(g,DomePulse,art,"untyped","天园的理想",rate:g.Const(.618));
    var pulse=Steps(g,Status(g,DomePulse,180),additional,g.Timer(18,"攻击目标附近的草原核",RipenSeeds(g,true),"independentCharacter"));
    var trigger=If(g,AllTrue(g,Is(g,DomePulse),g.Op("not",Has(g,DomePulse))),"三秒至多一次",pulse);
    g.Chain(ev,g.Test(gate,"持有者命中且天穹仍在"),Seq(g,trigger,raise));
  }
  static void DomeSnapshot(SkillCanvas g,BlueprintNode snapshot){
    var el=g.N("menuValue","繁绘隅穹 · 草元素",n=>MenuCatalog.Configure(n,"attack/element","dendro"));
    g.Wire(el,snapshot,"snapshotElement","menu");g.Data(Has(g,Dome),snapshot,"snapshotWhen");
  }
}
