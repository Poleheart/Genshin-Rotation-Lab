namespace Rotation;

sealed partial class AtomicActors {
  void TurboField(J pkg,CastData p){
    var root=new SkillCanvas(Title(2));
    root.Resource(DrillRequest,999999);root.Resource(DrillC2,1);
    var motion=root.Motion(p.Queue,new(p.Frames)).Timing;
    motion.CooldownDelay=p.CDAt;motion.EnergyDelay=p.EnergyAt;
    var g=root.Cue("recall","恢复夜魂值并召回冲天转转",0,true,"field","领域");
    var request=If(g,Night(g),"已有冲天转转",g.Cmd("skillNightGive","恢复 20 点夜魂值",fallback:20),g.Add(DrillRequest,1));
    var center=Slot(g,DrillCenter,g.N("skillHost","记录这次领域的中心",n=>{n.Duration=960;n.Text="replace";}));
    var recall=If(g,Night(g),"召回至身边",RecallDrill(g));
    Seq(g,If(g,Is(g,DrillC2),"二命 · 恢复或召唤",request),Steps(g,center,recall));
    var begin=root.Cue("field","展开超级钻钻领域",35,true,"field","领域");
    HaltStatus(begin,DrillZone,720);
    var hit=root.Cue("burst","冲击大地",0,false,"hit","命中与出伤");
    ActionHit(hit,Title(2),p.Hits[0],"burst","元素爆发");
    Bind(pkg,"burst",root,p.Length,p.CD);
  }
  static void DrillDefense(J pkg){
    var g=new SkillCanvas("敌人越多，越要小心");
    var origin=ReadHat(g,DrillCenter);
    var inside=g.N("le","场上角色仍在领域内");
    g.Wire(origin,inside,"a","distance");
    var radius=g.Const(5.2,"领域半径");
    g.Data(radius,inside,"b");
    var area=g.N("skillRange","施放位置周围的圆形区域",n=>{n.Text="circle";n.BoxW=5.2;n.Num=0;});
    g.Data(radius,area,"width");g.Wire(origin,area,"offsetX","x");g.Wire(origin,area,"offsetY","y");
    var filter=g.N("filterSet","超级钻钻领域内的敌人",n=>{n.Element="any";n.Text="fixed";n.Status="stable";n.Overlap=true;});
    Target(g,filter,"enemies","input");g.Wire(area,filter,"area","area");
    var count=g.N("summarize","领域内敌人数量",n=>n.Text="count");g.Wire(filter,count,"objects","objects");
    var valid=g.Op("and",Has(g,DrillZone),g.Op("and",inside,g.Op("gt",count,g.Const(0))),"角色和敌人均处于领域中");
    var bonus=Scale(g,g.Op("add",g.Op("min",count,g.Const(4)),g.Const(1)),.04,"按敌人数量提升防御力");
    var amount=g.Choose(valid,bonus,g.Const(0),"防御力提升 8% 至 20%");
    g.Chain(g.Entry("解锁时生效","init"),Stat(g,"超级钻钻领域 · 防御力","def%",amount,who:"active"));
    AddTalent(pkg,"c4",g);
  }
  void DrillTalents(J pkg){
    var a=new SkillCanvas("山的回声");
    var bonus=a.Cmd("skillStat","岩元素伤害加成提升","山的回声",.2,configure:n=>{n.Stat="geo%";n.Duration=720;n.Hitlag=true;});
    a.Chain(Watch(a,"nightsoulBurst","队伍触发夜魂迸发"),bonus);
    AddTalent(pkg,"a1",a);TraitSwitch(pkg,"a4",DrillA4,DrillA4);
    var g=new SkillCanvas(DrillC1);
    g.Resource(DrillC1,1);g.Chain(g.Entry("解锁拾取晶片","init"),g.Set(DrillC1,1));
    const string cd="一命 · 回能间隔";
    var energy=g.Group("energy","获取晶片或触发月结晶时回复元素能量");
    energy.Chain(energy.Test(energy.Op("not",InTime(energy,cd)),"回能就绪"),HaltStatus(energy,cd,300),
      energy.Cmd("skillEnergy","恢复 3 点元素能量",DrillC1,3));
    g.Wire(Watch(g,"shardPickup","队伍获取晶片"),g.Invoke("energy"));
    g.Chain(Watch(g,"reaction","队伍触发元素反应"),g.Test(g.N("eventKey","月结晶",n=>n.Key="lunarcrystallize")),g.Invoke("energy"));
    AddTalent(pkg,"c1",g);TraitSwitch(pkg,"c2",DrillC2,DrillC2);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");ActorLayout.AddCons(pkg,5);Plus(pkg,5,"burst");
    DrillDefense(pkg);
    var v=new SkillCanvas("这一次，我一定要赢");
    const string lockKey="六命 · 反击间隔";
    var counter=v.Group("counter","护盾消失后造成岩元素范围伤害");
    var h=Spell(1,0,"geo",5,0,100) with{Scaling="def",NoInfusion=true};
    var strike=ActionHit(counter,v.Doc.Name,h,"untyped","护盾反击",rate:counter.Const(2,"防御力的 200%"));
    counter.Chain(counter.Test(counter.Op("not",InTime(counter,lockKey)),"反击就绪"),HaltStatus(counter,lockKey,300),strike);
    var replace=Watch(v,"shield","生成护盾");
    var broken=Watch(v,"shieldBreak","护盾破裂或结束");
    v.Chain(replace,TestField(v,replace,"overwritten","替换已有护盾"),v.Test(Property(v,replace,"isActive"),"保护场上角色"),v.Invoke("counter"));
    v.Chain(broken,v.Test(Property(v,broken,"isActive"),"保护场上角色"),v.Invoke("counter"));
    AddTalent(pkg,"c6",v);
  }
}
