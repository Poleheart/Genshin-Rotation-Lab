namespace Rotation;

sealed partial class AtomicActors {
  const string EchoSource="夜翳的通感 · 水雷命中",EchoSeal="灵相之印",EchoMark="夜暝",EchoTrigger="显象超感 · 发动次数";
  BlueprintNode EchoSense(SkillCanvas g,bool burst){
    var enemies=EnemiesIn(g,"显象超感 · 至多四名",15,burst?"primary":"impact",4);
    enemies.Overlap=true;
    var each=Iterate(g,enemies,"对每名敌人发动显象超感");
    var extra=casts.Value[id]["burst"].Hits[0] with{Center="current",Shape="box",Width=.2,Length=.2,Y=0,Delay=12,Snapshot=12,Factor=.01,Defense=true};
    var shot=ActionHit(g,burst?"显象超感 · 六命":"显象超感",extra,"untyped","显象超感",rate:g.Const(burst?3.2:1.6));
    if(!burst){
      var increase=g.Cmd("skillHitStat","显象超感伤害提高 50%",fallback:.5,configure:n=>n.Stat="dmg%");
      g.Respond(shot,"before",If(g,TargetMark(g,EchoMark),"一命 · 命中夜暝标记",increase));
    }
    g.Wire(each,shot,"in","each");
    return Seq(g,each,g.Add(EchoTrigger,1),"完成索敌后记录一次发动");
  }

  void EchoTalents(J pkg){
    const string gain="夜翳的通感 · 获取间隔",cd="显象超感 · 间隔",refund="灵相之印 · 间隔";
    var g=new SkillCanvas("夜翳的通感");
    g.Resource(EchoTrigger,99999);g.Resource(EchoSource,10);g.Observe("夜魂值",g.Query("nightPoints"));
    g.Chain(g.Entry("设置夜魂值上限","init"),g.Cmd("skillNightLimit","夜魂值上限",fallback:80));
    g.Chain(Watch(g,"nightsoulBurst","队伍触发夜魂迸发"),g.Cmd("skillNightGive","获得夜魂值",fallback:40));
    var hit=Watch(g,"hit","队伍命中敌人");
    var valid=g.Op("or",g.N("eventElement","水元素攻击",n=>n.Element="hydro"),g.N("eventElement","雷元素攻击",n=>n.Element="electro"));
    var canGain=AllTrue(g,g.Op("not",OwnSource(g,hit)),valid,Has(g,EchoSource),g.Op("not",Has(g,gain)),g.Op("gt",g.Get(EchoSource),g.Const(0)));
    g.Chain(hit,g.Test(canGain,"战技后其他队员的水、雷攻击命中"),HaltStatus(g,gain,18),g.Cmd("skillNightGive","获得夜魂值",fallback:5),g.Add(EchoSource,-1));
    var a=g.Group("sense","消耗夜魂值并发动显象超感");
    var ready=AllTrue(a,a.Op("ge",a.Query("nightPoints"),a.Const(10)),a.Op("not",Has(a,cd)));
    var start=Steps(a,a.Cmd("skillNightBegin","以剩余夜魂值进入加持",value:a.Query("nightPoints")),
      a.Timer(360,"六秒后退出夜魂加持",a.Cmd("skillNightEnd","结束夜魂加持"),"independentCharacter"));
    a.Chain(a.Test(ready,"夜魂值充足且间隔已过"),HaltStatus(a,cd,108),
      ChainParts(a,If(a,a.Op("not",Night(a)),"首次进入夜魂加持",start),a.Cmd("skillNightSpend","消耗夜魂值",fallback:10),EchoSense(a,false)));
    var reaction=Watch(g,"reaction","发生元素反应");
    var charged=g.Op("or",g.N("eventKey","感电",n=>n.Key="electrocharged"),g.N("eventKey","月感电",n=>n.Key="lunarcharged"));
    g.Chain(reaction,g.Test(AllTrue(g,Property(g,reaction,"isEnemy"),charged),"敌人受到感电或月感电"),g.Invoke("sense"));
    var hurt=Watch(g,"damage","对敌人造成伤害");
    g.Chain(hurt,g.Test(AllTrue(g,g.Op("not",OwnSource(g,hurt)),TypeIs(g,"nightsoul")),"其他角色的夜魂性质伤害"),g.Invoke("sense"));
    AddTalent(pkg,"a1",g);

    var m=new SkillCanvas("灵相的触媒");
    m.Resource(EchoSeal,3);
    var attack=Watch(m,"hit","队伍命中敌人");
    var live=AllTrue(m,Property(m,attack,"isActive","source"),TypeIs(m,"normal","charge","plunge"),Has(m,EchoSeal),
      m.Op("not",Has(m,refund)),m.Op("gt",m.Get(EchoSeal),m.Const(0)));
    var first=m.Cmd("skillEnergy","为当前场上角色回复能量",EchoSeal,3);
    Target(m,first,"source");
    m.Chain(attack,m.Test(live,"灵相之印 · 场上角色普攻、重击或下落攻击命中"),HaltStatus(m,refund,60),
      m.Add(EchoSeal,-1),first,If(m,m.Op("not",OwnSource(m,attack)),"处于后台时额外回复",m.Cmd("skillEnergy","为自身回复能量",EchoSeal,3)));
    AddTalent(pkg,"a4",m);
    EchoChorus(pkg);
  }
  static void EchoChorus(J pkg){
    var g=new SkillCanvas("致深泉的颂赞");
    g.Resource(EchoTrigger,99999);
    // Three independent character timers. The event advances one slot even
    // if multiple enemies are hit or there is no valid enemy left.
    const string cursor="致深泉的颂赞 · 下次获得层位";
    g.Resource(cursor,2);
    var slots=Enumerable.Range(1,3).Select(i=>"致深泉的颂赞 · 第"+i+"层").ToArray();
    var next=g.Get(cursor);
    var roll=If(g,g.Op("eq",next,g.Const(0)),"第一层",Steps(g,HaltStatus(g,slots[0],539),g.Set(cursor,1)),
      If(g,g.Op("eq",next,g.Const(1)),"第二层",Steps(g,HaltStatus(g,slots[1],539),g.Set(cursor,2)),Steps(g,HaltStatus(g,slots[2],539),g.Set(cursor,0))));
    var total=slots.Select(slot=>g.Choose(Has(g,slot),g.Const(.1),g.Const(0))).Aggregate((a,b)=>g.Op("add",a,b));
    g.Wire(g.Entry("每次发动显象超感","change",variable:EchoTrigger),Seq(g,roll,GiveStat(g,g.Doc.Name,"atk%",total,540,"active")));
    AddTalent(pkg,"c6",g);
  }
}
