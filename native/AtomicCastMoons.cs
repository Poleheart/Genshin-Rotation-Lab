namespace Rotation;

sealed partial class AtomicActors {
  static void MoonLightning(J pkg){
    var a=new SkillCanvas("满辉 · 月感电伤害提高");
    var rise=a.Choose(MoonsignFull(a),a.Const(.2),a.Const(0),"满辉时提高 20%");
    BlueprintNode Gain(string tag)=>a.Cmd("skillReact",ActorOps.Filters[tag],a.Doc.Name+" · "+tag,value:rise,
      configure:n=>{n.HitTag=tag;n.Who="self";n.Duration=0;});
    a.Chain(a.Entry("队伍初始化","init"),Gain("lunarcharged"),Gain("directlunarcharged"));
    AddTalent(pkg,"a1",a);
    var g=new SkillCanvas("月感电返还元素能量");
    g.Resource(LanternC1,1);g.Wire(g.Entry(LanternC1,"init"),g.Set(LanternC1,1));
    var ev=Watch(g,"reaction","队伍触发月感电");
    var ready=AllTrue(g,g.N("eventKey","月感电",n=>n.Key="lunarcharged"),Property(g,ev,"isEnemy"),g.Op("not",Has(g,g.Doc.Name)));
    g.Chain(ev,g.Test(ready,"一命 · 每 5.5 秒一次"),HaltStatus(g,g.Doc.Name,330),g.Cmd("skillEnergy","返还 8 点元素能量","一命 · 返能",8));
    AddTalent(pkg,"c1",g);
    var m=new SkillCanvas("满辉 · 降低雷元素抗性");
    m.Resource(LanternC2,1);m.Wire(m.Entry(LanternC2,"init"),m.Set(LanternC2,1));
    var hit=Watch(m,"damage","自身在场造成雷元素伤害");
    var valid=AllTrue(m,OwnSource(m,hit),Property(m,hit,"isActive","source"),MoonsignFull(m),m.N("eventElement","雷元素命中",n=>n.Element="electro"));
    m.Chain(hit,m.Test(valid,"二命 · 满辉"),Shred(m,m.Doc.Name,"electro",m.Const(-.25),420));
    AddTalent(pkg,"c2",m);
  }
  static string VoidMark(int i)=>"死河渡刻 · 队员 "+i;
  static BlueprintNode Crossing(SkillCanvas g){
    var count=Enumerable.Range(1,4).Select(i=>g.Choose(Has(g,VoidMark(i)),g.Const(1),g.Const(0),"该队员的层数"));
    return count.Aggregate((a,b)=>g.Op("add",a,b,"死河渡刻层数"));
  }
  static void VoidCrossing(J pkg){
    var g=new SkillCanvas("死河渡刻");
    var ev=Watch(g,"hit","队友以对应元素命中");
    var element=Property(g,ev,"element","source");
    BlueprintNode Same(string el){
      var match=g.N("eventElement","队员角色元素",n=>n.Element=el);g.Data(element,match,"elementId");
      return g.Op("and",match,g.N("eventElement","命中元素",n=>n.Element=el));
    }
    var test=g.Test(AllTrue(g,g.Op("not",OwnSource(g,ev)),g.Op("or",Same("hydro"),Same("cryo"))),"水或冰元素相符");
    var index=Property(g,ev,"id","source");
    var cases=Enumerable.Range(1,4).Select(i=>If(g,g.Op("eq",index,g.Const(i)),VoidMark(i),HaltStatus(g,VoidMark(i),1200)));
    g.Chain(ev,test,cases.Aggregate((a,b)=>Seq(g,a,b)));
    AddTalent(pkg,"a4",g);
    var c=new SkillCanvas("死河渡刻 · 攻击力提升");
    var amount=ByTier(c,Crossing(c),"攻击力提升",.1,.2,.4);
    c.Chain(c.Entry("角色初始化","init"),GiveStat(c,c.Doc.Name,"atk%",amount));
    AddTalent(pkg,"c4",c);
  }
}
