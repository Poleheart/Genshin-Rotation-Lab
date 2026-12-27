namespace Rotation;

sealed partial class AtomicActors {
  bool FlameTraveler=>id is "aetherpyro" or "luminepyro";
  const string FlameA1="夜魂充足时扩大范围",FlameA4="前台火反应返能",FlameC2="反应补充夜魂",FlameC6="流火 · 夜魂强化近战",
    FlameCount="本轮反应补充次数",FlamePulse="焰烈之槛",FlameFollow="灼火之槛",FlameWait="灼火之槛触发间隔",
    FlameSpend="流火 · 夜魂消耗",FlameLimit="流火 · 夜魂计时";
  static BlueprintNode PyroEvent(SkillCanvas g,BlueprintNode ev){
    BlueprintNode Match(string key)=>g.N("eventKey",key,n=>n.Key=key);
    var ordinary=new[]{"burning","vaporize","melt","overload","burgeon"}.Select(Match).Aggregate((a,b)=>g.Op("or",a,b));
    var carried=g.Op("and",g.Op("or",Match("swirl"),Match("crystallize")),new AtomicEffects(g).MatchElement(ev,"reactedElement","pyro"));
    return g.Op("or",ordinary,carried,"发生火元素相关反应");
  }
  static void FlameTraits(J pkg){
    TalentFlags(pkg,("a1",FlameA1));
    var a=new SkillCanvas("火元素反应与夜魂迸发返能");
    var reaction=Watch(a,"reaction","队伍触发反应");
    var ready=AllTrue(a,PyroEvent(a,reaction),Property(a,reaction,"isActive","source"),Night(a),a.Op("not",InTime(a,FlameA4)));
    a.Chain(reaction,a.Test(ready,"前台触发且间隔已过"),HaltStatus(a,FlameA4,720),a.Cmd("skillEnergy","回复五点能量",FlameA4,5));
    a.Wire(Watch(a,"nightsoulBurst","夜魂迸发"),a.Cmd("skillEnergy","回复四点能量","夜魂迸发",4));
    AddTalent(pkg,"a4",a);
    var one=new SkillCanvas("前台角色伤害提升");
    var front=one.N("summarize","前台处于夜魂加持",n=>{n.Text="max";n.Key="nightsoul";});
    Target(one,front,"active");
    var active=one.Choose(one.Op("gt",front,one.Const(0)),one.Const(.15),one.Const(.06),"夜魂加持时额外提升");
    var amount=one.Choose(Night(one),active,one.Const(0),"旅行者处于夜魂加持");
    one.Wire(one.Entry("解锁第一命","init"),AttackBuff(one,"流火 · 伤害提升","dmg%","any",amount,0,"active"));
    AddTalent(pkg,"c1",one);

    var two=new SkillCanvas(FlameC2);two.Resource(FlameCount,2);
    two.Chain(two.Entry("施放战技","preSkill"),two.Set(FlameCount,0),HaltStatus(two,FlameC2,720));
    var react=Watch(two,"reaction","触发反应");
    var recover=AllTrue(two,InTime(two,FlameC2),two.Op("lt",two.Get(FlameCount),two.Const(2)),PyroEvent(two,react));
    two.Chain(react,two.Test(recover,"每次战技至多两次"),two.Add(FlameCount,1),two.Cmd("skillNightGive","恢复 14 点夜魂值",fallback:14));
    AddTalent(pkg,"c2",two);
    OpeningStat(pkg,"c4","preBurst","爆发后提升火元素伤害","pyro%",.2,540);

    var six=new SkillCanvas(FlameC6);six.Resource(FlameC6,1);
    var before=Watch(six,"beforeHit","夜魂性质近战命中");
    var melee=AllTrue(six,Night(six),Property(six,before,"isSelf","source"),TypeIs(six,"normal","charge","plunge"),TypeIs(six,"nightsoul"));
    six.Wire(six.Entry("六命 · 火元素转化","init"),six.Set(FlameC6,1));
    six.Chain(before,six.Test(melee),six.Cmd("skillHitStat","本击暴击伤害提升",fallback:.4,configure:n=>n.Stat="cd"));
    AddTalent(pkg,"c6",six);
  }
  static void FlameMelee(SkillCanvas g,BlueprintNode label,BlueprintNode damage){
    var active=g.Op("and",Is(g,FlameC6),Night(g),"夜魂加持期间转为火元素");
    g.Data(g.Choose(active,g.Const(Array.IndexOf(SkillImpact.Elements,"pyro"),"火"),
      g.Const(Array.IndexOf(SkillImpact.Elements,"physical"),"物理")),damage,"element");
    g.Data(active,damage,"ignoreInfusion");
    g.Data(active,label,"nightsoul");g.Wire(label,damage,"labels","setting");
  }
  BlueprintNode FlameShot(SkillCanvas g,bool hold){
    string name=hold?FlameFollow:FlamePulse;
    var high=g.Op("gt",g.Query("nightPoints"),g.Const(20),"夜魂值超过 20 点");
    var radius=g.Choose(g.Op("and",Is(g,FlameA1),high),g.Const(hold?4:3),g.Const(hold?1.5:.5),"突破一 · 扩大范围");
    int delay=hold?12:0;
    var h=Spell(1,hold?2:0,"pyro",.5,delay,0,snapshot:delay,kind:"none",icd:"pair") with{
      Nightsoul=true,IcdTag=hold?"TravelerScorchingThreshold":"TravelerBlazingThreshold",IcdGroup="Default"
    };
    var hit=ActionHit(g,name,h,"skill",name,radius:radius,rate:TalentBy(g,1,hold?2:0,name+"倍率"));
    SpellParticle(g,hit,0,"pyro");return hit;
  }
  void FlameSkill(SkillCanvas root,CastData p){
    root.Resource(FlameA1,1);
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var input=Param(root,"hold","流火剑长按","0 点按，1 长按。");
    var hold=root.Op("eq",input,root.Const(1));
    root.Data(root.Op("or",hold,root.Op("eq",input,root.Const(0)),"点按或长按"),motion,"canStart");
    void Timing(string port,int tap,int pressed)=>root.Data(root.Choose(hold,root.Const(pressed),root.Const(tap)),motion,port);
    Timing("length",p.Length,81);Timing("queue",p.Queue,59);Timing("cooldownDelay",p.CDAt,48);
    foreach(var (key,value) in new Dictionary<string,int>{{"attack",61},{"burst",59},{"skill",77},{"dash",60},{"jump",61},{"swap",59}}){
      motion.Timing.Cancel.TryAdd(key,p.Length);
      Timing("after_"+key,motion.Timing.Cancel[key],value);
    }

    var exit=root.Group("extinguish","结束夜魂加持");
    ChainParts(exit,exit.Cmd("skillNightEnd","退出夜魂加持"),exit.Cmd("skillNightClear","清空夜魂值"),
      Status(exit,FlameFollow,0),StopSample(exit,FlamePulse),StopSample(exit,FlameSpend),StopSample(exit,FlameLimit));
    var enter=root.Group("enter","进入夜魂加持 · 每六帧消耗");
    var limit=Slot(enter,FlameLimit,PulseTask(enter,"最长持续十二秒",720,720,1,enter.Invoke("extinguish"),true));
    var empty=enter.Op("le",enter.Query("nightPoints"),enter.Const(.00001),"夜魂已耗尽");
    var pay=Steps(enter,enter.Cmd("skillNightSpend","消耗 0.7 点夜魂值",fallback:.7),If(enter,empty,"夜魂耗尽",enter.Invoke("extinguish")));
    var drain=Slot(enter,FlameSpend,PulseTask(enter,"每六帧扣除夜魂值",6,6,120,pay,true));
    var start=enter.Op("add",enter.Const(42),enter.Choose(Night(enter),enter.Const(0),enter.Query("nightPoints")),"继承非加持期间积累的夜魂");
    enter.Chain(enter.Cmd("skillNightLimit","夜魂上限",fallback:80),enter.Cmd("skillNightBegin","进入夜魂加持",value:start),limit,drain);

    var tap=root.Group("tap","点按 · 焰烈之槛");
    var shoot=Slot(tap,FlamePulse,PulseTask(tap,"焰烈之槛 · 每 66 帧",24,66,12,If(tap,Night(tap),"仍在加持期间",FlameShot(tap,false)),true));
    tap.Chain(Status(tap,FlameFollow,0),tap.Timer(19,"进入夜魂加持",tap.Invoke("enter"),"independentCharacter"),shoot);
    var held=root.Group("hold","长按 · 灼火之槛");
    var h=Spell(1,1,"pyro",3,50,0,snapshot:50,kind:"none",center:"primary",icd:"pair") with{Nightsoul=true,IcdTag="TravelerHoldDMG",IcdGroup="Default"};
    held.Chain(HaltStatus(held,FlameFollow,769),held.Timer(48,"进入夜魂加持",held.Invoke("enter"),"independentCharacter"),ActionHit(held,"流火剑 · 长按",h,"skill","长按"));
    root.Wire(root.Entry("施放流火剑","begin"),If(root,hold,"选择攻击方式",root.Invoke("hold"),root.Invoke("tap")));
    var damage=Watch(root,"damage","敌人受到伤害");
    var water=root.Op("and",TypeIs(root,"swirl"),root.N("eventElement","水元素",n=>n.Element="hydro"));
    var excluded=root.Op("or",water,TypeIs(root,"burning"),"排除水扩散和燃烧");
    var pass=AllTrue(root,Night(root),Property(root,damage,"isActive","source"),Has(root,FlameFollow),root.Op("not",InTime(root,FlameWait)),root.Op("not",excluded),
      root.Op("gt",ReadField(root,damage,"amount","实际伤害"),root.Const(0)));
    root.Chain(damage,root.Test(pass,"灼火之槛就绪"),HaltStatus(root,FlameWait,180),FlameShot(root,true));
    root.Observe("夜魂值",root.Query("nightPoints"));
  }
  static void FlameBurst(SkillCanvas root){
    var g=root.Cue("embers","元素爆发 · 四次恢复夜魂值",0,true,"soul","夜魂值");
    var restore=new List<BlueprintNode>{g.Cmd("skillNightLimit","夜魂上限",fallback:80)};
    foreach(int f in new[]{42,94,153,212})
      restore.Add(g.Timer(f,"第 "+f+" 帧恢复夜魂",g.Cmd("skillNightGive","获得 7 点夜魂值",fallback:7),"independentCharacter"));
    g.Chain([..restore]);
  }
}
