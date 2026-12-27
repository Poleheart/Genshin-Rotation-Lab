namespace Rotation;

// A single construct survives mounting, dismounting and recalling. Its
// personal clock sends an order to that same instance for each impact.
sealed partial class AtomicActors {
  const string DrillRide="搭乘冲天转转",DrillSlot="冲天转转",DrillClock="冲天转转 · 自动冲击周期",
    DrillMove="冲天转转 · 累计行进帧",DrillRequest="二命 · 召唤次数",DrillExit="冲天转转 · 耗尽次数",
    DrillZone="超级钻钻领域",DrillCenter="超级钻钻领域中心",DrillA4="坚岩之重",DrillC1="晶片，也是一种宝石",
    DrillC2="不能少了…冲天转转",DrillOrb="冲天转转 · 产球间隔";
  static int DrillMark(int i)=>i switch{0=>38,1=>36,2=>35,_=>34};
  static BlueprintNode DrillMotion(SkillCanvas g,StepData p,int i){
    g.Resource(DrillRide,1);g.Resource(DrillExit,999999);g.Resource(DrillA4,1);
    int t=DrillMark(i),length=i==0?51:i==1?47:46;
    var after=new[]{"aim","skill","burst","dash","jump","swap"}.ToDictionary(s=>s,_=>t);
    return FormMotion(g,Is(g,DrillRide),new(p.Length,p.Queue,p.Frames),new(length,t,after),true);
  }
  static BlueprintNode SpendDrill(SkillCanvas g,int cost){
    var empty=g.Op("le",g.Query("nightPoints"),g.Const(.001),"夜魂值耗尽");
    return Steps(g,g.Test(Night(g),"仍在夜魂加持中"),g.Cmd("skillNightSpend","消耗夜魂值",fallback:cost),
      If(g,empty,"结束冲天转转",g.Add(DrillExit,1)));
  }
  BlueprintNode DrillImpact(SkillCanvas g,int i=-1){
    bool mounted=i>=0;
    int t=mounted?DrillMark(i):0;
    string title=mounted?"冲天转转 · 搭乘冲击 "+(i+1):"冲天转转 · 独立冲击";
    var h=Spell(1,mounted?0:1,"geo",4,t,mounted?100:75,snapshot:t,center:mounted?"owner":"object",icd:"skill")
      with{Scaling="def",NoInfusion=true,Nightsoul=true};
    var radius=g.Choose(Has(g,DrillZone),g.Const(5.2),g.Const(4),"超级钻钻领域 · 冲击范围");
    var bonus=g.Choose(Is(g,DrillA4),Scale(g,g.Query("def"),.2,"防御力的 20%"),g.Const(0),"坚岩之重");
    var hit=ActionHit(g,title,h,"skill","元素战技",flat:bonus,rate:TalentBy(g,1,mounted?0:1,title+"倍率"),radius:radius,keepCallbacks:!mounted);
    var draw=DrawReal(g,"冲击产球判定");
    var produce=g.Cmd("skillParticle","产生一颗岩元素微粒",DrillSlot,1,configure:n=>n.Element="geo");
    g.Respond(hit,"contact",Steps(g,g.Test(g.Op("not",Has(g,DrillOrb)),"首次命中且产球就绪"),HaltStatus(g,DrillOrb,12),
      draw,g.Test(g.Op("lt",draw,g.Const(2.0/3)),"三分之二概率"),produce));
    // One payment for a strike, even on a miss. An attack can hit many enemies.
    var spend=SpendDrill(g,10);
    return Steps(g,hit,mounted?g.Timer(t,"冲击落地时消耗夜魂值",spend,"independent"):spend);
  }
  void DrillOrNormal(SkillCanvas g,int i,int j,BlueprintNode ordinary){
    if(j==0)If(g,Is(g,DrillRide),"搭乘时改为冲击",DrillImpact(g,i),ordinary);
    else g.Wire(g.Test(g.Op("not",Is(g,DrillRide)),"未搭乘时执行多段普攻"),ordinary);
  }
  static BlueprintNode StopDrill(SkillCanvas g)=>Slot(g,DrillClock,g.N("skillStopCycle","停止独立冲击"));
  static BlueprintNode DrillAuto(SkillCanvas g,int first){
    var order=Slot(g,DrillSlot,g.N("skillOrder","令冲天转转冲击地面"));
    return Slot(g,DrillClock,PulseTask(g,"独立冲击 · 角色计时",first,118,36000,order,true));
  }
  static BlueprintNode RecallDrill(SkillCanvas g)=>Slot(g,DrillSlot,g.N("skillRelocate","召回至身边"));
  static BlueprintNode GatherDrill(SkillCanvas g){
    var ready=ScreenSet(g,"readyShards",6,"附近可拾取的晶片");
    var take=g.N("skillTakeShard","拾取结晶晶片");
    g.Wire(ready,take,"objects","objects");
    return If(g,Is(g,DrillC1),"一命 · 搭乘或脱离时拾取",take);
  }
  void DrillSummon(SkillCanvas root){
    var g=root.Group("summon","召唤冲天转转，登记岩造物与独立冲击");
    var host=Slot(g,DrillSlot,g.N("skillHost","登记冲天转转",n=>{n.Duration=36000;n.Text="replace";}));
    var construct=Slot(g,DrillSlot,g.N("skillConstruct","不占用岩造物数量上限",n=>{
      n.Text="kachina";n.Shared=false;n.RefreshAll=false;n.Max=1;
    }));
    g.Wire(host,construct,"in","created");
    g.Wire(host,DrillImpact(g),"in","order");
    g.Chain(g.Set(DrillMove,0),host,If(g,Is(g,DrillRide),"搭乘或独立行动",GatherDrill(g),DrillAuto(g,143)));
    var leave=root.Group("leave","耗尽夜魂值 · 停止独立冲击并离场");
    leave.Chain(leave.Set(DrillRide,0),leave.Cmd("skillNightEnd","退出夜魂加持"),Seq(leave,StopDrill(leave),End(leave,DrillSlot)));
    root.Wire(root.Entry("耗尽夜魂值","change",variable:DrillExit),root.Invoke("leave"));
    var dis=root.Group("dismount","脱离冲天转转");
    dis.Chain(dis.Set(DrillRide,0),RecallDrill(dis),DrillAuto(dis,30),GatherDrill(dis));
    root.Chain(root.Entry("切换队员","swap"),root.Test(Is(root,DrillRide),"正在搭乘"),root.Invoke("dismount"));
    root.Chain(root.Entry("二命 · 未施放战技时召唤","change",variable:DrillRequest),
      root.Cmd("skillNightLimit","设定夜魂值上限",fallback:60),root.Cmd("skillNightBegin","二命 · 进入夜魂加持",fallback:20),
      root.Set(DrillRide,0),root.Invoke("summon"));
    var (dash,walk)=MovingFrom(root);
    root.Chain(Watch(root,"tick","搭乘期间每帧检查"),root.Test(Is(root,DrillRide),"正在搭乘"),RecallDrill(root),
      root.Test(root.Op("or",dash,walk),"行走或冲刺"),root.Add(DrillMove,1),
      root.Test(root.Op("ge",root.Get(DrillMove),root.Const(65)),"累计移动 65 帧"),root.Set(DrillMove,0),SpendDrill(root,1));
  }
  void GoGoTwirly(J pkg){
    var d=new SkillCanvas("搭乘冲天转转 · 冲刺");
    d.Resource(DrillRide,1);
    var dash=d.Motion(4,new(){["jump"]=4});
    d.Data(d.Op("not",Is(d,DrillRide)),dash,"defaultMove");
    d.Data(d.Const(0,"搭乘时不消耗体力"),dash,"stamina");
    PhaseMark(d.Cue("start","开始冲刺",0,false,"movement","移动"),"搭乘冲刺");
    Bind(pkg,"dash",d,21);
    var root=new SkillCanvas(Title(1));
    foreach(string key in new[]{DrillRide,DrillA4,DrillC1})root.Resource(key,1);
    root.Resource(DrillRequest,999999);root.Resource(DrillExit,999999);root.Resource(DrillMove,65);
    var active=Night(root);
    var motion=FormMotion(root,active,new(733,30,new(){["attack"]=56,["burst"]=30,["skill"]=51,["dash"]=55,["jump"]=57,["walk"]=45,["swap"]=44}),new(30,30,new()));
    motion.Timing.CooldownDelay=10;
    root.Data(active,motion,"followup");root.Data(active,motion,"keepCooldown");
    root.Data(root.Choose(active,root.Const(0),root.Const(1200),"仅首次施放进入冷却"),motion,"cooldown");
    var again=root.Op("gt",Param(root,"recast","仅再按","设为 1 时，须已有冲天转转且不长按。"),root.Const(0));
    var tap=root.Op("le",Param(root,"hold","搭乘","长按直接搭乘，点按切换搭乘状态。"),root.Const(0));
    root.Data(root.Op("or",root.Op("not",again),root.Op("and",active,tap)),motion,"canStart");
    DrillSummon(root);
    var g=root.Cue("skill","首次施放或再次搭乘",0,true,"ride","搭乘");
    var hold=g.Op("gt",Param(g,"hold","搭乘","长按直接搭乘，点按切换搭乘状态。"),g.Const(0));
    var mount=Steps(g,g.Set(DrillRide,1),RecallDrill(g),Seq(g,StopDrill(g),GatherDrill(g)));
    var toggle=If(g,Is(g,DrillRide),"正在搭乘",If(g,g.Op("not",hold),"点按脱离",g.Invoke("dismount")),mount);
    var start=Steps(g,g.Cmd("skillNightLimit","设定夜魂值上限",fallback:60),g.Cmd("skillNightBegin","进入夜魂加持",fallback:60),
      g.Write(DrillRide,g.Choose(hold,g.Const(1),g.Const(0),"长按直接搭乘")),g.Invoke("summon"));
    If(g,Night(g),"切换搭乘状态或召唤",toggle,start);
    Bind(pkg,"skill",root,733,1200);
    DrillTalents(pkg);
  }
}
