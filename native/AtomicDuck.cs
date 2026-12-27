namespace Rotation;

sealed partial class AtomicActors {
  const string DuckFull="满辉 · 强化降水",DuckFlat="精通附加降水伤害",DuckLive="鸭鸭运转中",
    DuckShare="爱诺与当前前台 · 精通提升",DuckFollow="鸭鸭追加攻击间隔",DuckEnergy="捕捉灵感 · 回复能量",DuckC6="满辉 · 反应强化";
  static BlueprintNode MoonsignFull(SkillCanvas g)=>g.Op("ge",new AtomicEffects(g).Team("sum","moonsign","队伍月兆等级"),g.Const(2),"月兆满辉");
  static BlueprintNode DuckBonus(SkillCanvas g)=>g.Choose(Is(g,DuckFlat),Scale(g,g.Query("em"),.5,"元素精通的 50%"),g.Const(0),"天赋附加值");
  static void DuckTraits(J pkg){
    TalentFlags(pkg,("a1",DuckFull),("a4",DuckFlat),("c4",DuckEnergy));
    var g=new SkillCanvas(DuckShare);
    var amount=g.Choose(Has(g,DuckShare),g.Const(80),g.Const(0),"增益期间精通提高");
    var other=g.Choose(new AtomicEffects(g).Actor("isActive"),g.Const(0),amount,"本人在场时不重复提高");
    g.Chain(g.Entry("解锁第一命","init"),GiveStat(g,DuckShare,"em",amount),GiveStat(g,DuckShare+" · 前台","em",other,0,"active"));
    foreach(var ev in new[]{"preSkill","preBurst"})g.Wire(g.Entry(ev=="preSkill"?"施放战技":"施放爆发",ev),HaltStatus(g,DuckShare,900));
    AddTalent(pkg,"c1",g);
    var six=new SkillCanvas(DuckC6);
    var gain=six.Choose(MoonsignFull(six),six.Const(.35),six.Const(.15),"满辉时额外提高 20%");
    var active=six.Choose(Has(six,DuckC6),gain,six.Const(0));
    var cmds=new List<BlueprintNode>{six.Entry("解锁第六命","init")};
    foreach(string tag in new[]{"directlunarcharged","lunarcharged","lunarbloom","directlunarcrystallize","lunarcrystallize","electrocharged","bloom","bountiful"})
      cmds.Add(six.Cmd("skillReact",ModSignature.TagLabels[tag]+"伤害提升",DuckC6+" · "+tag,value:active,configure:n=>{n.Who="active";n.HitTag=tag;}));
    six.Chain([..cmds]);six.Wire(six.Entry("释放爆发","preBurst"),HaltStatus(six,DuckC6,900));
    AddTalent(pkg,"c6",six);
  }
  void DuckFollowup(J pkg){
    var g=new SkillCanvas("鸭鸭 · 配合前台追加攻击");g.Resource(DuckFlat,1);
    DuckCount(g,DuckExtra);
    var ev=Watch(g,"hit","队友命中敌人");
    var available=AllTrue(g,Property(g,ev,"isActive","source"),g.Op("not",Property(g,ev,"isSelf","source")),
      Has(g,DuckLive),g.Op("not",Has(g,DuckFollow)));
    var h=casts.Value[id]["burst"].Hits[0] with{At=0,Center="target",ICD="none",Width=1.5,Delay=10};
    var hit=ActionHit(g,"鸭鸭 · 二命",h,"burst","额外水弹",rate:g.Const(.25),flat:g.Op("add",g.Query("em"),DuckBonus(g),"精通转化附加值"));
    g.Chain(ev,g.Test(available,"非爱诺前台攻击，间隔已过"),HaltStatus(g,DuckFollow,300),g.Add(DuckExtra,1),hit);
    AddTalent(pkg,"c2",g);
  }
  const string DuckWater="冷静一下鸭 · 发射次数",DuckExtra="额外水弹 · 发射次数",
    DuckRecharge="黄油与猫与供能法则 · 回能次数",DuckField="对点水冷域",DuckPoint="捕手落点";
  static void DuckCount(SkillCanvas g,string key){
    g.Resource(key,999999);g.Observe(key,g.Get(key));
  }
  static BlueprintNode DuckAim(SkillCanvas g)=>g.Op("min",g.Const(600),g.Op("max",g.Const(0),
    Param(g,"hold","额外瞄准帧","默认 0 点按，长按可额外瞄准 1 至 600 帧。")));
  void DuckCatch(SkillCanvas root,BlueprintNode motion,CastData p){
    root.Resource(DuckEnergy,1);DuckCount(root,DuckRecharge);CastAnchor(root,DuckPoint);
    root.Observe("黄油与猫与供能法则 · 冷却帧",root.Query("status",DuckEnergy));
    var extra=DuckAim(root);
    void Delay(string key,int f)=>root.Data(root.Op("add",extra,root.Const(f)),motion,key);
    Delay("length",p.Length);Delay("queue",p.Queue);Delay("cooldownDelay",p.CDAt);
    foreach(var (key,f) in p.Frames)Delay("after_"+key,f);
    var g=root.Cue("catch","锁定妙思捕手的落点",0,true,"aim","瞄准与投掷");
    var start=new AtomicEffects(g);var primary=Members(g,"primary");
    var cm=g.Op("min",g.Const(1000),g.Op("max",g.Const(0),Param(g,"aim_cm","投掷距离（厘米）","默认 0 自动瞄准主目标，1 至 1000 沿朝向投掷。地面投掷上限按 10 米估算。")));
    var metres=g.Op("divide",cm,g.Const(100),"手动投掷距离");
    var x=start.ActiveStat("x","起点 X");var y=start.ActiveStat("y","起点 Y");
    var dx=g.Op("subtract",WindCoordinate(g,primary,"x"),x);var dy=g.Op("subtract",WindCoordinate(g,primary,"y"),y);
    var d=g.Op("sqrt",g.Op("add",g.Op("multiply",dx,dx),g.Op("multiply",dy,dy)),null,"与主目标的距离");
    var limit=g.Const(10,"投掷上限（米，估算）");
    var scale=g.Op("divide",limit,g.Op("max",limit,d),"限制投掷距离");
    BlueprintNode Aim(string axis,BlueprintNode from,BlueprintNode delta){
      var forward=g.Op("multiply",metres,start.ActiveStat("d"+axis,"朝向 "+axis));
      return g.Op("add",from,g.Choose(g.Op("gt",cm,g.Const(0)),forward,g.Op("multiply",scale,delta),"瞄准或自动选取 "+axis));
    }
    var save=StoreCastPoint(g,DuckPoint,Aim("x",x,dx),Aim("y",y,dy));
    var tx=CastPoint(g,DuckPoint,"X");var ty=CastPoint(g,DuckPoint,"Y");
    var first=ActionHit(g,"妙思捕手 · 投出",p.Hits[0] with{Center="fixed"},"skill","投出",offsetX:tx,offsetY:ty);
    var slam=p.Hits[1] with{Kind="blunt",Poise=60,Halt=1.8,Factor=.01};
    var second=ActionHit(g,"妙思捕手 · 牵引结束",slam,"skill","牵引结束");
    DuckRefund(g,first);DuckRefund(g,second);SpellParticle(g,first,0,"hydro");SpellParticle(g,second,1,"hydro");
    var mx=g.Op("subtract",x,tx);var my=g.Op("subtract",y,ty);
    var distance=g.Op("sqrt",g.Op("add",g.Op("multiply",mx,mx),g.Op("multiply",my,my)),null,"距落点距离");
    var stop=g.Const(2,"估算近战停距（米）");
    var nearest=g.Op("divide",stop,g.Op("max",stop,distance));
    var move=g.N("skillMove","牵引至捕手附近");Target(g,move,"active");
    g.Data(g.Op("add",tx,g.Op("multiply",nearest,mx)),move,"x");g.Data(g.Op("add",ty,g.Op("multiply",nearest,my)),move,"y");
    var arrive=Seq(g,If(g,g.Op("gt",distance,stop),"远于停距",move),second);
    var a=g.Timer(p.Hits[0].At,"投出",first,"independentCharacter");
    var b=g.Timer(slam.At,"牵引结束",arrive,"independentCharacter");
    var aim=DuckAim(g);
    g.Data(g.Op("add",aim,g.Const(p.Hits[0].At)),a,"delay");
    g.Data(g.Op("add",aim,g.Const(slam.At)),b,"delay");
    Seq(g,save,Steps(g,a,b));
  }
  static void DuckRefund(SkillCanvas g,BlueprintNode hit){
    var ready=g.Op("and",Is(g,DuckEnergy),g.Op("not",Has(g,DuckEnergy)),"四命 · 十秒间隔");
    FirstResponse(g,hit,If(g,ready,"命中回能",Steps(g,HaltStatus(g,DuckEnergy,600),g.Add(DuckRecharge,1),g.Cmd("skillEnergy","恢复 10 点元素能量",DuckEnergy,10))));
  }
}
