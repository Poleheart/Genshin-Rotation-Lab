namespace Rotation;

sealed partial class AtomicActors {
  const string BunnyA="兔兔伯爵甲",BunnyB="兔兔伯爵乙",RainArea="百发百中",ScoutEye="压制射击",
    ScoutDouble="一箭双丘丘！",ScoutManual="一触即发",ScoutCount="才不是普通的布偶",ScoutTeam="疾如野火";
  static BlueprintNode ScoutSlot(SkillCanvas g,bool create)=>FirstHat(g,create,BunnyA,BunnyB,ScoutCount);
  void ScoutBuild(J pkg,SkillCanvas root){
    root.Resource(ScoutEye,99999);root.Resource(ScoutDouble,1);root.Resource(ScoutManual,1);
    var a1=new SkillCanvas(RainArea);a1.Resource(RainArea,1);
    a1.Chain(a1.Entry("角色初始化","init"),a1.Set(RainArea,1),
      a1.Cmd("skillAttackMod","箭雨暴击率提升",RainArea,.1,configure:n=>{n.Stat="cr";n.HitTag="burst";}));
    AddTalent(pkg,"a1",a1);
    var a4=new SkillCanvas(ScoutEye);a4.Resource(ScoutEye,99999);
    var buff=a4.Cmd("skillStat","弱点命中时提升攻击力",ScoutEye,.15,configure:n=>{n.Stat="atk%";n.Duration=600;n.Hitlag=true;});
    a4.Wire(a4.Entry("瞄准射击命中弱点","change",variable:ScoutEye),buff);
    AddTalent(pkg,"a4",a4);
    TraitSwitch(pkg,"c1",ScoutDouble,ScoutDouble);
    var c2=new SkillCanvas(ScoutManual);
    c2.Resource(ScoutManual,1);
    c2.Wire(c2.Entry("解锁主动引爆","init"),c2.Set(ScoutManual,1));
    var hit=Watch(c2,"reaction","瞄准射击触发元素反应");
    var overload=c2.N("eventKey","超载",n=>n.Key="overload");
    var burgeon=c2.N("eventKey","烈绽放",n=>n.Key="burgeon");
    var accepted=AllTrue(c2,OwnSource(c2,hit),TypeIs(c2,"charge"),c2.Op("or",overload,burgeon,"超载或烈绽放"));
    var radius=c2.Choose(overload,c2.Const(3,"超载半径"),c2.Const(5,"烈绽放半径"),"爆炸判定半径");
    var radiusSq=c2.Op("multiply",radius,radius,"判定半径的平方");
    BlueprintNode Detonate(string slot){
      var body=ReadHat(c2,slot);
      BlueprintNode DeltaSq(string axis){
        var d=c2.Op("subtract",Property(c2,hit,axis),ObjectPosition(c2,body,axis,slot),"反应中心至布偶的坐标差");
        return c2.Op("multiply",d,d,"坐标差的平方");
      }
      var distanceSq=c2.Op("add",DeltaSq("x"),DeltaSq("y"),"布偶至反应中心的距离平方");
      var live=c2.Op("not",HatFlag(c2,body,"alive","布偶不在场"),null,"布偶在场");
      return If(c2,c2.Op("and",live,c2.Op("le",distanceSq,radiusSq)),slot+"在反应范围内",End(c2,slot));
    }
    var a=Detonate(BunnyA);var b=Detonate(BunnyB);
    c2.Chain(hit,c2.Test(accepted,"自身瞄准射击触发范围反应"),
      If(c2,ScoutSlot(c2,false),"按生成先后分别判定",Seq(c2,a,b),Seq(c2,b,a)));
    AddTalent(pkg,"c2",c2);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"burst");
    TraitSwitch(pkg,"c4",ScoutCount,ScoutCount);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");
    TraitSwitch(pkg,"c6",ScoutTeam,ScoutTeam);
    BunnySkill(pkg);FieryRain(pkg);
  }
  BlueprintNode ScoutShot(SkillCanvas g,BlueprintNode hit,HitData h,BlueprintNode weak,int level){
    var pass=g.Op("and",weak,FirstContact(g,hit),"本箭首次命中弱点");
    g.Wire(hit,If(g,pass,ScoutEye,g.Add(ScoutEye,1)),"in","contact");
    var second=ActionHit(g,"瞄准射击 · 追加箭矢",h with{Snapshot=h.Snapshot+9,Delay=h.Delay+9},"charge","追加箭矢",weak:weak,
      coefficient:g.Const(.2,"额外箭矢比例"));
    g.Wire(hit,If(g,Is(g,ScoutDouble),"一命追加箭矢",second));
    if(level==0)return hit;
    var aim=Param(g,"bunny","射击兔兔伯爵","二命后设为 1，满蓄力射击最早的兔兔伯爵，箭矢不再直接命中敌人。");
    var manual=g.Op("and",Is(g,ScoutManual),g.Op("gt",aim,g.Const(0)),"二命且瞄准布偶");
    var pop=If(g,ScoutSlot(g,false),"选择最早放置的一只",End(g,BunnyA),End(g,BunnyB));
    var delay=g.Timer(h.Delay,"命中布偶时引爆",pop,"independent");
    g.Data(g.Op("add",g.Const(h.Snapshot),Param(g,"travel","飞行帧数","射出到引爆的飞行帧数",10)),delay,"delay");
    return If(g,manual,"瞄准敌人或布偶",delay,hit);
  }
  void BunnySkill(J pkg){
    var root=new SkillCanvas(Title(1));root.Resource(ScoutCount,1);
    var m=root.Motion(5,new(){["attack"]=32,["burst"]=32,["dash"]=8,["jump"]=8,["swap"]=23});
    BlueprintNode Time(SkillCanvas g,int value)=>g.Op("add",g.Const(value),g.Op("max",g.Const(0),Param(g,"hold","长按帧数","投掷前额外等待的帧数，不改变落点")),"加上长按帧数");
    root.Data(Time(root,33),m,"length");root.Data(Time(root,5),m,"queue");root.Data(Time(root,5),m,"cooldownDelay");
    foreach(var (key,f) in m.Timing.Cancel)root.Data(Time(root,f),m,"after_"+key);
    var unlocked=Is(root,ScoutCount);
    root.Data(root.Choose(unlocked,root.Const(2),root.Const(1),"四命额外使用一次"),m,"initialCharges");
    root.Data(root.Choose(unlocked,root.Const(720),root.Const(900),"四命缩短冷却"),m,"cooldown");
    // The flight timer keeps this cast's coordinates even when a second
    // C4 throw has already started. Only live bunnies need separate slots.
    const string landing="兔兔伯爵 · 落点";
    CastAnchor(root,landing);
    var cast=root.Cue("throw","投掷兔兔伯爵",0,false,"bunny","投掷与生效");
    var g=root.Group("land","兔兔伯爵落地");
    var cm=Param(cast,"aim_cm","指定前方距离","投出时前方 0 至 1500 厘米。默认 140，飞行 40 帧后落地。",140);
    var distance=cast.Op("divide",cast.Op("min",cast.Const(1500),cast.Op("max",cast.Const(0),cm)),cast.Const(100),"投掷距离 · 米");
    var party=new AtomicEffects(cast);
    BlueprintNode Point(string axis)=>cast.Op("add",party.ActiveStat(axis,SharedNodes.Properties[axis]),
      cast.Op("multiply",party.ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]),distance),"锁定投出时的落点");
    var save=StoreCastPoint(cast,landing,Point("x"),Point("y"));
    var fly=cast.Timer(40,"投出至落地",cast.Invoke("land"),"independent");
    var release=cast.Timer(5,"额外长按结束后投出",Seq(cast,save,fly),"independent");
    cast.Data(Time(cast,5),release,"delay");
    BlueprintNode Host(string slot,string id){
      var part=root.Group(id,"登记与引爆 · "+slot);
      var host=Slot(part,slot,part.N("skillHost",slot,n=>{n.Text="replace";n.Duration=484;n.ElementRadius=1;n.PullWeight=50;}));
      var move=Slot(part,slot,part.N("skillRelocate","按投出时的落点放置",n=>n.Shared=true));
      foreach(var axis in new[]{"X","Y"})part.Data(CastPoint(part,landing,axis),move,"offset"+axis);
      var capture=Part(part,"skillCaptureStats","落地时记录面板");
      var write=Slot(part,slot,part.N("skillStorePanel","写入布偶面板"));
      var frost=Slot(part,slot,part.N("skillBodyAura","受击时可附着冰元素",n=>{n.Element="cryo";n.RetainElement=true;n.Value=0;n.Duration=484;}));
      part.Wire(host,move,"in","created");part.Wire(move,frost);part.Wire(frost,capture);part.Wire(capture,write);part.Wire(capture,write,"stored","stored");
      var load=Slot(part,slot,part.N("skillLoadPanel","读取布偶面板"));
      part.Wire(host,load,"in","finish");
      var fire=ActionHit(part,Title(1),Spell(1,0,"pyro",3,1,260,2,center:"object"),"skill","兔兔伯爵爆炸",stored:load,keepCallbacks:true);
      part.Wire(load,fire);
      var manual=part.Op("not",HatFlag(part,ReadHat(part,slot),"dismissed","自然到期或替换"));
      var bonus=part.Cmd("skillHitStat","主动引爆增加伤害",value:part.Const(2,"伤害加成 200%"),configure:n=>n.Stat="dmg%");
      part.Wire(fire,If(part,manual,"布偶被主动引爆",bonus),"in","before");
      var energy=part.Cmd("skillParticle","生成火元素微粒","爆炸产球",4,configure:n=>n.Element="pyro");
      part.Wire(fire,If(part,FirstContact(part,fire),"每只布偶产球一次",energy),"in","contact");
      return g.Invoke(id);
    }
    If(g,ScoutSlot(g,true),"选择兔兔伯爵的槽位",Host(BunnyA,"a"),Host(BunnyB,"b"));
    Bind(pkg,"skill",root,33,900);
  }
  void FieryRain(J pkg){
    var root=new SkillCanvas(Title(2));root.Resource(RainArea,1);root.Resource(ScoutTeam,1);
    var m=root.Motion(57,new(){["dash"]=57,["jump"]=58,["walk"]=62,["swap"]=60});
    m.Timing.EnergyDelay=59;m.Timing.CooldownDelay=56;
    var g=root.Cue("rain","分组安排箭雨",0,false,"rain","箭雨范围与时序");
    var radius=g.Choose(Is(g,RainArea),g.Const(2.6,"突破后"),g.Const(2,"基础范围"),"箭雨半径");
    var snapshot=Part(g,"skillCaptureStats","起手时保存面板");
    BlueprintNode Volley(int gap,int count,bool ring){
      var loop=g.N("skillRepeat","每 "+gap+" 帧一轮",n=>n.Num=count);
      var point=g.N("draw",ring?"沿圆周选点":"在圆内选点",n=>{n.Text="combatDisk";n.BoxW=ring?2:.1;n.BoxL=2;});
      if(ring)g.Data(radius,point,"min");
      g.Data(radius,point,"max");
      var time=g.Op("add",g.Const(72,"准备帧"),Scale(g,loop,gap,"落箭间隔"),"本箭命中帧");
      var arrow=ActionHit(g,Title(2),Spell(2,0,"pyro",2,0,0,center:"primary",kind:"pierce",icd:"rain"),"burst","箭雨",
        stored:snapshot,flightFrames:time,offset:point,radius:radius);
      g.Wire(loop,point,"in","each");g.Wire(point,arrow);
      return loop;
    }
    var buff=g.Cmd("skillStat","施放箭雨提高全队攻击力",ScoutTeam,.15,configure:n=>{n.Stat="atk%";n.Duration=900;n.Hitlag=true;n.Who="team";});
    g.Chain(snapshot,Volley(24,5,true),Volley(36,3,true),Volley(12,10,false),If(g,Is(g,ScoutTeam),"第六命生效",buff));
    Bind(pkg,"burst",root,111,720);
  }
}
