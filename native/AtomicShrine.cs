namespace Rotation;

sealed partial class AtomicActors {
  const string WisdomOne="净善摄受明论",WisdomShare="摩耶之殿 · 共享精通",WisdomDomain="摩耶之殿";
  BlueprintNode ShrinePower(SkillCanvas g,string element,int row){
    var people=new AtomicEffects(g).Population(element);
    var count=g.Op("add",people,g.Get(KarmaC1),"一命 · "+ActorOps.AuraName(element)+"角色额外计一人");
    return g.Choose(g.Op("ge",count,g.Const(2)),TalentBy(g,2,row+1,"至少两人"),
      g.Choose(g.Op("gt",count,g.Const(0)),TalentBy(g,2,row,"一人"),g.Const(0)),"队伍"+ActorOps.AuraName(element)+"增益");
  }
  void WisdomBurst(SkillCanvas root){
    FlagInputs(root,WisdomOne,KarmaC1,KarmaC6);
    root.Resource(KarmaCharges,6);root.Resource(WisdomShare,250).Real=true;
    var g=root.Cue("shrine","展开摩耶之殿",66,false,"field","摩耶之殿");
    var em=g.N("summarize","排除二次转化 · 队伍最高精通",n=>{n.Text="max";n.Key="nonExtra";n.Stat="em";});
    g.Wire(Members(g,"team"),em,"objects","objects");
    var value=g.Op("min",Scale(g,em,.25,"共享比例"),g.Const(250),"精通上限");
    var buff=g.Cmd("skillStat",WisdomOne,WisdomOne,value:g.Get(WisdomShare),
      configure:n=>{n.Who="active";n.Stat="em";n.Shared=true;n.Duration=60;});
    var effect=Steps(g,HaltStatus(g,KarmaWindow,60),If(g,Is(g,WisdomOne),"共享精通",buff));
    var live=g.N("le","场上角色位于殿内");g.Wire(ReadHat(g,WisdomDomain),live,"a","distance");g.Data(g.Const(20),live,"b");
    var cycle=PulseTask(g,"每半秒检查场上角色",30,30,30,Steps(g,g.Test(live),effect));
    cycle.KeepOrder=true;
    var seconds=g.Op("add",g.Const(15),ShrinePower(g,"hydro",4),"基础持续与水元素延长");
    var life=g.Op("floor",Scale(g,seconds,60),null,"摩耶之殿持续帧");
    var temple=Slot(g,WisdomDomain,g.N("skillHost",WisdomDomain,n=>{n.Duration=901;n.SpawnY=1;n.Text="replace";}));
    g.Data(g.Op("add",life,g.Const(1),"包含末帧的检查"),temple,"duration");
    g.Data(g.Op("floor",g.Op("divide",life,g.Const(30)),null,"领域检查次数"),cycle,"count");
    g.Wire(temple,cycle,"host","ref");
    g.Wire(temple,cycle,"in","created");
    var charges=Steps(g,HaltStatus(g,KarmaOblivion,600),g.Set(KarmaCharges,6),Status(g,KarmaGate,0));
    g.Chain(g.Write(WisdomShare,value),temple,If(g,Is(g,KarmaC6),"六命 · 开启业障除",charges));
  }
  void ShrineTalents(J pkg){
    TalentFlags(pkg,("a1",WisdomOne),("c1",KarmaC1));
    WisdomMarks(pkg);
    var four=new SkillCanvas("慧明缘觉智论");
    four.Resource(KarmaExtra,800).Real=true;
    BlueprintNode Update(){
      var extra=four.Op("subtract",four.Query("em"),four.Const(200),"元素精通超过二百的部分");
      return four.Write(KarmaExtra,four.Op("min",four.Const(800),four.Op("max",four.Const(0),extra),"至多转化八百精通"));
    }
    four.Chain(four.Entry("角色初始化","init"),Update(),PulseTask(four,"每半秒更新灭净三业加成",30,30,36000,Update()));
    AddTalent(pkg,"a4",four);
    var c=new SkillCanvas("比量现行之茎");
    var nearby=EnemiesIn(c,"附近的蕴种印目标",30,limit:4);nearby.WithStatus=KarmaMark;nearby.Overlap=true;
    var count=NumberOf(c,nearby,"至多四名目标");
    var em=c.Op("add",c.Const(80),Scale(c,count,20),"按受标记敌人数量提高元素精通");
    var amount=c.Choose(c.Op("gt",count,c.Const(0)),em,c.Const(0),"附近无人持印时不生效");
    c.Wire(c.Entry("初始化精通加成","init"),GiveStat(c,c.Doc.Name,"em",amount));
    AddTalent(pkg,"c4",c);
    var two=new SkillCanvas("正等善见之根");
    var eventNode=Watch(two,"reaction","触发激化反应");
    var catalyze=new[]{"quicken","aggravate","spread"}.Select(k=>two.N("eventKey",k,n=>n.Key=k)).Aggregate((x,y)=>two.Op("or",x,y));
    var shred=two.Cmd("skillDefense","防御力降低 30%",two.Doc.Name,-.3,configure:n=>{n.Duration=480;n.Hitlag=true;});
    Target(two,shred,"target");
    two.Chain(eventNode,two.Test(AllTrue(two,TargetMark(two,KarmaMark,"target"),catalyze),"持印敌人触发原激化、超激化或蔓激化"),shred);
    var before=Watch(two,"beforeHit","伤害结算前检查蕴种印");
    var kinds=TypeIs(two,"burning","bloom","hyperbloom","burgeon","bountiful");
    var cr=two.Cmd("skillHitStat","反应暴击率提升",fallback:.2,configure:n=>n.Stat="cr");
    var crit=two.Op("subtract",two.Const(1),FieldNumber(two,before,"snapshotCD","当前暴击伤害"));
    var cd=two.Cmd("skillHitStat","反应暴击伤害设为 100%",value:crit,configure:n=>n.Stat="cd");
    var moon=Steps(two,two.Cmd("skillHitStat","月绽放暴击率提升",fallback:.1,configure:n=>n.Stat="cr"),
      two.Cmd("skillHitStat","月绽放暴击伤害提升",fallback:.2,configure:n=>n.Stat="cd"));
    two.Chain(before,two.Test(TargetMark(two,KarmaMark,"target"),"目标带有蕴种印"),
      If(two,kinds,"燃烧或绽放相关反应",Steps(two,cr,cd),If(two,TypeIs(two,"lunarbloom"),"月绽放伤害",moon)));
    AddTalent(pkg,"c2",two);
  }
}
