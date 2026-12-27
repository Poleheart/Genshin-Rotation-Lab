namespace Rotation;

sealed partial class AtomicActors {
  const string OpalStorm="霜陨风暴",OpalDrain="黑曜星魔 · 夜魂消耗",OpalEnd="黑曜星魔 · 加持期限",
    OpalTime="加持编号",OpalWake="检查白燧状态",OpalOn="白燧状态",OpalWard="白曜护盾",OpalBlade="星刃",
    OpalA4="精通强化冰风暴和霜陨风暴",OpalC1="星刃已解锁",OpalC2="强化水火减抗",OpalC4="追加灵髑",
    OpalC6="原动天的密契",OpalStacks="秘律之数",OpalIcd="融化冻结恢复间隔",OpalC4Icd="追加灵髑间隔",OpalBladeIcd="星刃恢复间隔";
  static void OpalVars(SkillCanvas g){
    foreach(var key in new[]{OpalOn,OpalA4,OpalC1,OpalC2,OpalC4,OpalC6})g.Resource(key,1);
    g.Resource(OpalTime,999999);g.Resource(OpalWake,999999);g.Resource(OpalStacks,40).Real=true;g.Resource(OpalBlade,9999);
  }
  static BlueprintNode OpalGain(SkillCanvas g,int value)=>Steps(g,g.Cmd("skillNightGive","获得夜魂值",fallback:value),g.Add(OpalWake,1));
  static BlueprintNode OpalBonus(SkillCanvas g,double ratio)=>g.Choose(Is(g,OpalA4),Scale(g,g.Query("em"),ratio),g.Const(0),"突破四 · 精通转基础伤害");
  static BlueprintNode OpalStop(SkillCanvas g)=>ChainParts(g,g.Set(OpalOn,0),StopSample(g,OpalStorm),StopSample(g,OpalDrain));
  void OpalEngine(J pkg){
    var g=new SkillCanvas("伊兹帕帕 · 黑曜星魔");
    OpalVars(g);
    g.Chain(g.Entry("初始化夜魂","init"),g.Cmd("skillNightLimit","夜魂值上限",fallback:100));
    var storm=g.Group("storm","霜陨风暴与灵髑");
    var h=Spell(1,2,"cryo",6,0,0,kind:"none",icd:"pair") with{
      Nightsoul=true,Factor=.01,IcdTag="CitlaliFrostfallStorm",IcdGroup="CitlaliFrostfallStorm"
    };
    var hit=ActionHit(storm,OpalStorm,h,"skill",OpalStorm,flat:OpalBonus(storm,.9),rate:TalentBy(storm,1,2,"霜陨风暴倍率"),keepCallbacks:true);
    var extra=Spell(1,2,"cryo",3.5,0,0,center:"origin",kind:"none") with{Rate=[],Nightsoul=true};
    var skull=ActionHit(storm,"宿灵之髑·黑星",extra,"untyped","灵髑",flat:Scale(storm,storm.Query("em"),18));
    var bonus=AllTrue(storm,Is(storm,OpalC4),storm.Op("not",InTime(storm,OpalC4Icd)));
    var explode=storm.Timer(57,"宿灵之髑·黑星爆炸时恢复夜魂与能量",Steps(storm,
      storm.Cmd("skillNightGive","获得 16 点夜魂值",fallback:16),storm.Add(OpalWake,1),
      storm.Cmd("skillEnergy","恢复 8 点能量",OpalC4,8),skull),"independent");
    Target(storm,explode,"current","landing");
    FirstResponse(storm,hit,Steps(storm,storm.Test(bonus,"四命与触发间隔"),HaltStatus(storm,OpalC4Icd,480),explode));
    var spent=g.Group("drain","夜魂值与秘律之数");
    var amount=spent.Op("min",spent.Query("nightPoints"),spent.Const(.8),"这次实际消耗");
    var stacks=If(spent,Is(spent,OpalC6),"六命 · 累积点数",spent.Change(OpalStacks,amount));
    var empty=AllTrue(spent,spent.Op("not",Is(spent,OpalC6)),spent.Op("lt",spent.Query("nightPoints"),spent.Const(.001)));
    Seq(spent,stacks,Steps(spent,spent.Cmd("skillNightSpend","持续消耗夜魂值",fallback:.8),
      If(spent,empty,"夜魂耗尽",OpalStop(spent))));
    var test=AllTrue(g,Night(g),g.Op("not",Is(g,OpalOn)),
      g.Op("or",Is(g,OpalC6),g.Op("ge",g.Query("nightPoints"),g.Const(50))));
    var attack=Slot(g,OpalStorm,PulseTask(g,"每 59 帧发起一次风暴",59,59,36000,g.Invoke("storm"),true));
    var drain=Slot(g,OpalDrain,PulseTask(g,"每六帧消耗夜魂",6,6,36000,g.Invoke("drain"),true));
    g.Chain(g.Entry("获得夜魂或进入加持","change",variable:OpalWake),g.Test(test,"满足进入条件"),g.Set(OpalOn,1),attack,drain);
    var end=ChainParts(g,g.Cmd("skillNightEnd","退出夜魂加持"),g.Set(OpalStacks,0),g.Set(OpalBlade,0),OpalStop(g));
    g.Wire(g.Entry("刷新加持期限","change",variable:OpalTime),Slot(g,OpalEnd,PulseTask(g,"加持持续二十秒",1200,1200,1,end,true)));
    g.Observe("夜魂值",g.Query("nightPoints"));g.Observe(OpalOn,g.Get(OpalOn));
    g.Observe(OpalBlade,g.Get(OpalBlade));g.Observe(OpalStacks,g.Get(OpalStacks));
    g.Observe("宿灵之髑·黑星 · 冷却帧",g.Op("max",g.Const(0),g.Query("status",OpalC4Icd)));
    g.Observe("星刃 · 恢复冷却帧",g.Op("max",g.Const(0),g.Query("status",OpalBladeIcd)));
    AddTalent(pkg,"innate",g);
  }
  void OpalTraits(J pkg){
    OpalEngine(pkg);
    var a=new SkillCanvas("融化冻结 · 水与火元素减抗");
    OpalVars(a);
    static BlueprintNode React(SkillCanvas x)=>x.Op("or",x.N("eventKey","融化",n=>n.Key="melt"),x.N("eventKey","冻结",n=>n.Key="frozen"));
    var gain=If(a,a.Op("not",InTime(a,OpalIcd)),"每八秒一次",ChainParts(a,HaltStatus(a,OpalIcd,480),OpalGain(a,16)));
    var debuff=a.Choose(Is(a,OpalC2),a.Const(-.4),a.Const(-.2));
    a.Chain(Watch(a,"reaction","敌人发生反应"),a.Test(React(a)),a.Test(Night(a)),
      Seq(a,gain,Steps(a,Shred(a,"水元素减抗","hydro",debuff,720),Shred(a,"火元素减抗","pyro",debuff,720))));
    AddTalent(pkg,"a1",a);
    var b=new SkillCanvas("夜魂迸发与精通转化");
    OpalVars(b);
    b.Wire(b.Entry("突破四","init"),b.Set(OpalA4,1));
    b.Wire(Watch(b,"nightsoulBurst","队伍触发夜魂迸发"),OpalGain(b,4));
    AddTalent(pkg,"a4",b);
    var one=new SkillCanvas("星刃 · 前台队友附加伤害");
    OpalVars(one);
    one.Wire(one.Entry("第一命","init"),one.Set(OpalC1,1));
    one.Chain(Watch(one,"reaction","队伍触发冻结或融化"),one.Test(React(one)),one.Test(Night(one)),
      one.Test(one.Op("not",InTime(one,OpalBladeIcd))),HaltStatus(one,OpalBladeIcd,480),one.Add(OpalBlade,3));
    var ev=Watch(one,"beforeHit","前台队友命中结算前");
    var team=AllTrue(one,one.Op("not",OwnSource(one,ev)),Property(one,ev,"isActive","source"));
    var hit=TypeIs(one,"normal","charge","skill","hold","burst","plunge");
    one.Chain(ev,one.Test(team),one.Test(hit),one.Test(Is(one,OpalBlade)),
      one.Cmd("skillHitFlat","精通转化为基础伤害附加值",value:Scale(one,one.Query("em"),2)),one.Add(OpalBlade,-1));
    AddTalent(pkg,"c1",one);
    var two=new SkillCanvas("自身与前台队友的元素精通");
    OpalVars(two);
    var other=two.Op("not",new AtomicEffects(two).Actor("isActive"));
    var shield=two.Op("gt",two.Query("shieldHP",OpalWard),two.Const(0));
    var pass=AllTrue(two,other,two.Op("or",Night(two),shield));
    two.Chain(two.Entry("第二命","init"),two.Set(OpalC2,1),GiveStat(two,"自身精通","em",two.Const(125)),
      GiveStat(two,"其他前台角色精通","em",two.Choose(pass,two.Const(250),two.Const(0)),0,"active"));
    AddTalent(pkg,"c2",two);
    TraitSwitch(pkg,"c4",OpalC4,OpalC4);
    var six=new SkillCanvas("原动天的密契 · 消耗夜魂提高伤害");
    OpalVars(six);
    BlueprintNode TeamBonus(string field,string name){
      return GiveStat(six,name,field,Scale(six,six.Get(OpalStacks),.015),0,"team");
    }
    six.Chain(six.Entry("第六命","init"),six.Set(OpalC6,1),TeamBonus("hydro%","全队水伤"),TeamBonus("pyro%","全队火伤"),
      AttackBuff(six,"自身增伤","dmg%","any",Scale(six,six.Get(OpalStacks),.025)));
    AddTalent(pkg,"c6",six);
  }
  void OpalCast(SkillCanvas root,bool burst){
    OpalVars(root);
    if(burst){
      OpalGain(root.Cue("points","元素爆发恢复夜魂",115,true,"blessing","夜魂加持"),24);
      return;
    }
    var blade=If(root,Is(root,OpalC1),"一命 · 重置星刃",root.Set(OpalBlade,10));
    var deploy=Steps(root,root.Write(OpalStacks,root.Query("nightPoints")),
      root.Cmd("skillNightSpend","消耗已有的夜魂值",value:root.Query("nightPoints")));
    root.Wire(root.Entry("施放战技","begin"),Seq(root,blade,If(root,Is(root,OpalC6),"六命 · 获得秘律之数",deploy)));
    var g=root.Cue("blessing","进入加持并附着冰元素",18,true,"blessing","夜魂加持");
    var amount=g.Op("add",g.Const(24),g.Query("nightPoints"));
    Steps(g,g.Cmd("skillNightBegin","进入夜魂加持",value:amount),g.Add(OpalTime,1),g.Add(OpalWake,1),
      g.Cmd("skillSelfAura","为场上角色附着冰元素",OpalWard,1,configure:n=>{n.Who="active";n.Duration=6;n.Element="cryo";}));
    var s=root.Cue("shield","白曜护盾",37,true,"blessing","夜魂加持");
    var baseHP=s.Op("multiply",s.Query("em"),TalentBy(s,1,0,"护盾精通倍率"));
    var shield=s.Op("add",baseHP,TalentBy(s,1,1,"固定吸收量"));
    s.Cmd("skillShield",OpalWard,OpalWard,value:shield,configure:n=>{n.Duration=1200;n.FollowActive=true;n.ShieldElement="cryo";});
  }
}
