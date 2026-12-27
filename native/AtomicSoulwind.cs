namespace Rotation;

sealed partial class AtomicActors {
  const string RimeA1="速射牵制",RimeA4="地貌测绘",RimeC1="遇合的因缘",RimeC2="伴行的旅路",
    RimeC4="晴霜的祝念",RimeC6="依随的策援",RimeWind="灵风",RimePlume="鹰翎",RimeDet="侦明 · 当前层数",
    RimeReady="地貌测绘 · 已触发",RimeUsed="晴霜的祝念 · 剩余回能次数";
  static void RimeVars(SkillCanvas g){
    FlagInputs(g,RimeA1,RimeA4,RimeC1,RimeC2,RimeC4,RimeC6,RimeReady);
    g.Resource(RimeDet,5);
  }
  static BlueprintNode RimeGain(SkillCanvas g){
    var limit=g.Op("add",g.Const(3),g.Op("add",g.Get(RimeA4),g.Get(RimeC6)),"侦明层数上限");
    return g.Write(RimeDet,g.Op("min",limit,g.Op("add",g.Get(RimeDet),g.Const(1)),"获得一层侦明"));
  }
  static void RimeTraits(J pkg){
    TalentFlags(pkg,("a1",RimeA1),("c1",RimeC1),("c2",RimeC2),("c4",RimeC4),("c6",RimeC6));
    var g=new SkillCanvas(RimeA4);RimeVars(g);
    g.Chain(g.Entry("额外一层侦明上限","init"),g.Set(RimeA4,1));
    var damage=Watch(g,"damage","场上角色造成暴击");
    var can=AllTrue(g,Property(g,damage,"isActive","source"),MarkOf(g,damage,RimeWind),Has(g,RimePlume),g.Op("not",Is(g,RimeReady)));
    g.Chain(damage,g.Test(can,"同时处于灵风与鹰翎，每次战技一次"),TestField(g,damage,"crit","伤害暴击"),
      g.Set(RimeReady,1),RimeGain(g));
    AddTalent(pkg,"a4",g);
  }
  BlueprintNode Soulwind(SkillCanvas g){
    var speed=GiveStat(g,RimeWind,"atkspd%",TalentBy(g,1,0,"攻击速度提升"),720,"team");
    var phys=GiveStat(g,RimeA1,"phys%",Scale(g,g.Get(RimeDet),.1,"每层侦明提高 10% 物理伤害"),720,"active");
    var crit=AttackBuff(g,RimeC6,"cd","hitphysical",g.Const(.6),720,"active");
    return Steps(g,g.Set(RimeReady,0),g.Set(RimeDet,0),MemberMark(g,RimeWind,720,"team"),speed,
      Seq(g,If(g,Is(g,RimeA1),"解锁速射牵制",phys),If(g,Is(g,RimeC6),"物理伤害暴击伤害提高",crit)));
  }
  BlueprintNode RimeFlare(SkillCanvas g){
    var h=Spell(1,1,"cryo",1,15,0,snapshot:12,center:"primary",kind:"pierce",icd:"skill") with{Single=true};
    var main=ActionHit(g,"冰星信标",h,"skill","冰星信标");
    var area=EnemiesIn(g,"周围十米的敌人",10);area.Overlap=true;
    var candidates=g.N("combineSet","排除信标命中的目标",n=>n.Text="except");
    g.Wire(area,candidates,"left","objects");Target(g,candidates,"primary","right");
    var frozen=CaptureOrder(g,candidates,"随机排列其余目标",true);
    var each=Iterate(g,frozen,"选取至多三个不同目标");
    var valid=g.N("lt","前三名敌人");g.Wire(each,valid,"a","index");g.Data(g.Const(3),valid,"b");
    var shard=Spell(1,2,"cryo",1,46,0,center:"current",kind:"pierce",icd:"skill");
    var follow=ActionHit(g,"冰星破片",shard,"skill","冰星破片",candidates:Members(g,"current"));
    FirstResponse(g,follow,If(g,Is(g,RimeA1),"破片命中获得侦明",RimeGain(g)));
    g.Wire(each,If(g,valid,"发射破片",follow),"in","each");
    FirstResponse(g,main,Steps(g,frozen,each));
    return main;
  }
  void RimeSkill(SkillCanvas root,BlueprintNode motion,CastData p){
    RimeVars(root);
    var hold=HeldCast(root);
    BlueprintNode Frame(int press,int aim)=>root.Choose(hold,root.Const(aim),root.Const(press));
    root.Data(Frame(p.Length,46),motion,"length");
    root.Data(Frame(p.Queue,30),motion,"queue");
    root.Data(Frame(p.CDAt,12),motion,"cooldownDelay");
    foreach(var (action,time) in new Dictionary<string,int>{{"attack",38},{"burst",37},{"dash",30},{"jump",30},{"walk",30},{"swap",46}}){
      motion.Timing.Cancel.TryAdd(action,p.Length);
      root.Data(Frame(motion.Timing.Cancel[action],time),motion,"after_"+action);
    }
    var g=root.Cue("cast","星霜的流旋",0,false,"arrows","点按与长按");
    var shot=ActionHit(g,"流霜箭",p.Hits[0],"skill","流霜箭");
    var pierce=AllTrue(g,Is(g,RimeA1),g.Op("not",FirstContact(g,shot)));
    g.Respond(shot,"contact",If(g,pierce,"每多穿透一名敌人获得一层",RimeGain(g)));
    var aimed=RimeFlare(g);
    foreach(var arrow in new[]{shot,aimed}){
      SpellParticle(g,arrow,0,"cryo");
      FirstResponse(g,arrow,If(g,AllTrue(g,Is(g,RimeA1),Is(g,RimeC2)),"二命 · 首次命中获得侦明",RimeGain(g)));
    }
    var pressed=HeldCast(g);
    var timer=g.Timer(16,"灵风生效",Soulwind(g),"independentCharacter");
    g.Data(g.Choose(pressed,g.Const(12),g.Const(16)),timer,"delay");
    Seq(g,If(g,pressed,"瞄准施放冰星信标",aimed,shot),timer);
  }
  void RimeBurst(SkillCanvas root){
    FlagInputs(root,RimeC1,RimeC4);root.Resource(RimeUsed,5);
    var g=root.Cue("plume","全队治疗与鹰翎",0,false,"heal","苍翎的颂愿");
    var first=Healing(g,Title(2),HealthValue(g,2,0,"施放治疗量"),"team",Given(g));
    g.Timer(51,"施放后第 51 帧",Steps(g,first,g.Set(RimeUsed,5),Status(g,RimePlume,900)),"independentCharacter");
    const string gate="鹰翎 · 治疗间隔";
    var hit=Watch(root,"damage","普通攻击造成伤害");
    var pass=AllTrue(root,Has(root,RimePlume),TypeIs(root,"normal"),root.Op("not",MarkOf(root,hit,gate)));
    var rate=root.Op("subtract",root.Const(1),TalentBy(root,1,0,"灵风的攻击速度提升"));
    var icd=root.Op("floor",Scale(root,rate,150),null,"缩短治疗间隔，向下取整");
    var mark=MemberMark(root,gate,150,"source");
    root.Data(root.Choose(Is(root,RimeC1),icd,root.Const(150)),mark,"duration");
    var heal=Healing(root,RimePlume,HealthValue(root,2,2,"鹰翎治疗量"),"self",Given(root));
    Target(root,heal,"source");
    var refund=AllTrue(root,Is(root,RimeC4),Is(root,RimeUsed));
    root.Chain(hit,root.Test(pass,"按普通攻击的来源独立计时"),mark,heal,root.Test(refund,"四命 · 每次爆发至多五次"),
      root.Add(RimeUsed,-1),root.Cmd("skillEnergy","恢复三点元素能量",RimeC4,3));
  }
}
