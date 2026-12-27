namespace Rotation;

sealed partial class AtomicActors {
  const string ClearDrops="无染的澈水 · 本次生成数",ClearGate="源水之滴 · 生成间隔",SurgeBoost="澄明的净水 · 附加值",
    DripFlat="充盈 · 本次露滴附加值",DripGate="充盈 · 损耗间隔",WaterWard="倾落的迸水 · 水元素护盾",WardGate="露滴 · 补充护盾间隔",
    SpiritGate="灵息之刺 · 冷却";
  void RisingWaters(SkillCanvas root,HitData h){
    var g=root.Cue("waters","扬水制流 · 移动的浮水泡沫",0,false,"waves","元素爆发");
    var snapshot=Part(g,"skillCaptureStats","施放时保存角色面板");
    var input=Param(g,"bubble_radius","浮水泡沫接触半径","单位厘米，1 至 500。默认暂取 250，沿施放方向每 30 帧检查一次。",250);
    var cm=g.Op("min",g.Const(500),g.Op("max",g.Const(1),input),"限定接触半径");
    var radius=Scale(g,cm,.01);
    var c2=ConsAt(g,2);
    var count=g.Choose(c2,g.Const(14),g.Const(8),"二命 · 泡沫持续次数");
    var speed=g.Choose(c2,g.Const(1.05),g.Const(1.5),"每半秒移动距离");
    var loop=g.N("skillRepeat","逐次安排浮水泡沫");g.Data(count,loop,"count");
    var index=g.Op("subtract",loop,g.Const(1),"已移动次数");
    var delay=g.Op("add",g.Const(h.Delay),Scale(g,index,30),"本次结算帧");
    var y=g.Op("add",g.Const(h.Y),g.Op("multiply",speed,index),"沿施放方向移动");
    var hit=ActionHit(g,Title(2),h,"burst","浮水泡沫",stored:snapshot,flightFrames:delay,offsetY:y,radius:radius);
    g.Wire(loop,hit,"in","each");g.Wire(snapshot,loop);
  }
  static void GatherDrops(J pkg,bool male){
    var root=new SkillCanvas("冲刺 · 无染的澈水");
    int jump=male?2:4;
    root.Motion(jump,new(){["jump"]=jump});
    var g=root.Cue("pickup","拾取源水之滴",0,false,"pickup","冲刺与治疗");
    var amount=Param(g,"pickup_droplets","拾取数量","按生成顺序拾取己方公开的源水之滴。默认 0 不拾取。");
    var scan=g.N("skillObjects","按生成顺序查找源水之滴",n=>{
      n.Text="summon";n.ObjectClass=WaterClass;n.ShareClass=true;n.ScenePickup=true;n.PickOrder="born";n.Num=1;
    });
    g.Data(g.Op("min",amount,g.Const(256),"至多拾取 256 枚"),scan,"take");
    var take=g.N("skillDismiss","吸收一枚源水之滴");g.Wire(scan,take,"in","each");g.Wire(scan,take,"slot","slot");
    var heal=Healing(g,"无染的澈水",Scale(g,g.Query("hp"),.07,"生命值上限的 7%"),"self");
    var energy=g.Cmd("skillEnergy","恢复 2 点元素能量","一命 · 微澜的湖水",2,configure:n=>n.Who="self");
    var ally=g.Cmd("skillHealPercent","治疗生命值比例最低的角色","六命 · 公义的潮水",.06);
    var low=g.N("filterSet","生命值比例最低的一名队员",n=>{n.Text="player";n.Status="lowRatio";n.Num=1;n.Element="any";});
    Target(g,low,"team","input");g.Wire(low,ally,"objects","objects");
    g.Chain(take,heal,Seq(g,If(g,ConsAt(g,1),"一命 · 回复元素能量",energy),If(g,ConsAt(g,6),"六命 · 额外治疗",ally)));
    If(g,g.Op("and",HasAsc(g,1),g.Op("gt",amount,g.Const(0))),"拾取请求",scan);
    Bind(pkg,"dash",root,male?21:20);
  }
  static BlueprintNode DripAmount(SkillCanvas g){
    var hold=Param(g,"hold","长按水纹剑","1 持续至最长时间，优先于指定露滴数。");
    var ticks=Param(g,"hold_ticks","露滴数","0 点按，1 至 22 按指定数量发射露滴，每增加一枚延长 15 帧。");
    return g.Choose(g.Op("eq",hold,g.Const(1)),g.Const(22),g.Op("max",g.Const(0),g.Op("min",g.Const(22),ticks)),"实际发射露滴数");
  }
  static Func<int,int,string,BlueprintNode> WaterTime(SkillCanvas g,BlueprintNode ticks){
    var extra=Scale(g,g.Op("subtract",ticks,g.Const(1)),15,"长按额外帧数");
    var held=g.Op("gt",ticks,g.Const(0),"是否长按");
    return (tap,one,label)=>g.Choose(held,g.Op("add",g.Const(one),extra),g.Const(tap),label);
  }
  void TorrentSurge(J pkg){
    var male=id=="aetherhydro";
    GatherDrops(pkg,male);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");
    var root=new SkillCanvas(Title(1));
    root.Resource(ClearDrops,4,0,false,true);
    root.Resource(DripFlat,1000000,0,false,true).Real=true;
    root.Resource(SurgeBoost,5000,0,false,true).Real=true;
    var move=root.Motion(40,new(){["attack"]=44,["burst"]=44,["skill"]=45,["dash"]=40,["jump"]=41,["walk"]=44,["swap"]=43});
    var frame=WaterTime(root,DripAmount(root));
    int length=male?45:44;
    void Motion(string port,int tap,int one,string title)=>root.Data(frame(tap,one,title),move,port);
    Motion("length",length,length+45,"动作总帧");Motion("queue",40,male?74:73,"排队帧");
    Motion("cooldownDelay",24,56,"冷却起算");
    Motion("after_attack",length-1,81,"接普通攻击");Motion("after_burst",44,81,"接元素爆发");
    Motion("after_skill",length,81,"接元素战技");Motion("after_dash",male?40:41,74,"接冲刺");
    Motion("after_jump",male?41:40,male?74:73,"接跳跃");Motion("after_walk",44,male?81:80,"接行走");
    Motion("after_swap",43,length+45,"切换角色");
    const string aim="水纹剑 · 长按瞄准";
    root.Wire(root.Entry("长按瞄准抗打断","init"),StancePoise(root,aim,50,InTime(root,aim)));
    var guard=root.Group("waterShield","四命 · 水元素护盾");
    guard.Cmd("skillShield",WaterWard,WaterWard,value:Scale(guard,guard.Query("hp"),.1,"生命值上限的 10%"),configure:n=>{
      n.Duration=900;n.Who="self";n.PerCast=true;n.ShieldElement="hydro";
    });
    var g=root.Cue("waterStart","水纹剑 · 点按与长按",0,false,"water","元素战技");
    var ticks=DripAmount(g);
    var timing=WaterTime(g,ticks);
    var shield=If(g,ConsAt(g,4),"四命 · 施放时生成护盾",g.Invoke("waterShield"));
    var guardTime=HaltStatus(g,aim,57);
    g.Data(timing(0,57,"长按至喷发激流"),guardTime,"duration");
    var drops=If(g,g.Op("gt",ticks,g.Const(0)),"长按时发射露滴",Steps(g,guardTime,Dripping(g,ticks)));
    var h=Spell(1,0,"hydro",1.2,0,0,kind:"none") with{Shape="box",Length=15};
    var hit=ActionHit(g,"喷发激流",h,"skill","喷发激流",flat:g.Get(SurgeBoost));
    DrawParticles(g,hit,"hydro",3,.33,18);
    var surge=g.Timer(25,"本次长按结算后发出喷发激流",hit,"independentCharacter");
    g.Data(timing(male?25:26,57,"喷发激流命中帧"),surge,"delay");
    var thorn=Spell(1,3,"hydro",1.2,0,0,units:0,kind:"pierce") with{Shape="box",Length=15,Polarity="pneuma",Defense=true};
    var stab=ActionHit(g,"灵息之刺",thorn,"skill","灵息之刺",snapshotFrames:timing(70,103,"灵息之刺命中帧"));
    var spear=If(g,g.Op("not",Has(g,SpiritGate)),"芒性攻击冷却完毕",Steps(g,HaltStatus(g,SpiritGate,540),stab));
    Seq(g,shield,Seq(g,drops,Steps(g,surge,spear)));
    Bind(pkg,"skill",root,length,600);
  }
}
