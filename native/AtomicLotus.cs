namespace Rotation;

sealed partial class AtomicEffects {
  internal void TargetStacks(string key,double per){
    AfterTeamReady();bind.Who="team";
    var live=Property(true,"gameStatus","目标仍持有"+key,key);
    var count=Property(true,"enemyCount","目标累计层数",key);
    Define(ModSignature.Attack,"dmg%",AsPercent(Op("multiply",count,Percent(per,"每层提高"),"按目标层数增伤")),live,true);
  }
}

sealed partial class AtomicActors {
  const string Flake="唯此一心",FlakeReady="霜华矢暴击提升",LotusField="天地交泰",FlakePierce="饮露",
    LotusCount="获麟",LotusDamage="西狩",LotusInstant="履虫",LotusCharge="免蓄力霜华矢",
    Shower="降众天华",RainLock="降众天华选敌间隔",FlakePaid="霜华矢回能次数";
  void LotusBuild(J pkg,SkillCanvas root){
    root.Resource(Flake,1);root.Resource(FlakePierce,1);
    TraitSwitch(pkg,"a1",Flake,Flake);
    TraitSwitch(pkg,"a4",LotusField,LotusField);
    TraitSwitch(pkg,"c1",FlakePierce,FlakePierce);
    TraitSwitch(pkg,"c2",LotusCount,LotusCount);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"burst");
    var bonus=new AtomicEffects(LotusDamage,true);
    bonus.TargetStacks(LotusDamage,5);
    ActorLayout.Definition(pkg,ActorLayout.AddCons(pkg,4))["name"]=LotusDamage;
    BindSource(pkg,"c4",bonus.Graph());
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");
    TraitSwitch(pkg,"c6",LotusInstant,LotusInstant);
    LotusSkill(pkg);CelestialShower(pkg);
  }
  static BlueprintNode LotusSkip(SkillCanvas g)=>
    g.Choose(Has(g,LotusCharge),g.Const(83),g.Const(0),"六命 · 下次二段蓄力缩短");
  BlueprintNode LotusShot(SkillCanvas g,StepData p,BlueprintNode weak){
    var boost=g.Choose(g.Op("and",Has(g,FlakeReady),Is(g,Flake)),g.Const(.2),g.Const(0),"发射时记录本箭暴击提升");
    var rate=Part(g,"skillCaptureStats","霜华矢与霜华绽发共用发射面板");
    BlueprintNode Arrow(int i){
      var title=i==0?"霜华矢":"霜华绽发";
      var hit=ActionHit(g,title,p.Hits[i],"charge",title,index:i,stored:rate,weak:i==0?weak:null);
      StrikeNodes.Show(hit,"payload");g.Data(boost,hit,"payload");
      var read=Part(g,"skillAttackRead","发射时的暴击加成");g.Wire(hit,read,"ref","attack");
      var cr=g.Cmd("skillHitStat","本次暴击率提升",configure:n=>n.Stat="cr");
      g.Wire(read,cr,"value","payload");g.Wire(hit,cr,"in","before");
      var lower=g.Cmd("skillResist","降低本次目标的冰抗",FlakePierce,-.15,configure:n=>{n.Duration=300;n.Hitlag=true;n.Element="cryo";});
      Target(g,lower,"current");
      var paid=g.N("skillCounterRead","本支箭已返还能量",n=>{n.Text="cast";n.Key=FlakePaid;});
      var record=g.N("skillCounterWrite","记录本支箭已回能",n=>{n.Text="cast";n.Key=FlakePaid;n.Value=1;});
      var action=Steps(g,g.Test(Is(g,FlakePierce),"第一命生效"),lower,g.Test(g.Op("eq",paid,g.Const(0)),"主箭与绽发共用一次回能"),
        record,g.Cmd("skillEnergy","恢复两点能量",FlakePierce,2));
      g.Wire(hit,action,"in","contact");
      return hit;
    }
    g.Chain(rate,Arrow(0),Arrow(1),Status(g,FlakeReady,300));
    var wait=g.Timer(p.Hits[0].At,"射出霜华矢",rate,"independent");
    g.Data(g.Op("subtract",g.Const(p.Hits[0].At),LotusSkip(g),"霜华矢实际射出帧"),wait,"delay");
    g.Wire(wait,Status(g,LotusCharge,0));
    return wait;
  }
  void LotusSkill(J pkg){
    var root=new SkillCanvas(Title(1));root.Resource(LotusInstant,1);root.Resource(LotusCount,1);
    var motion=root.Motion(27,new(){["swap"]=27});motion.Timing.CooldownDelay=10;
    root.Data(root.Choose(Is(root,LotusCount),root.Const(2),root.Const(1),"二命增加使用次数"),motion,"initialCharges");
    BowRetreat(root,13);
    StationaryCast(root,"冰莲",4,13,360);
    var g=root.Cue("lotus","冰莲生成与爆炸",0,false,"ice","冰莲");
    var capture=Part(g,"skillCaptureStats","施放时保存面板");
    BlueprintNode Flower(string title,int at){
      var launch=ActionHit(g,title,Spell(1,0,"cryo",4,at,0,kind:"none"),"skill","冰莲",stored:capture);
      var particle=g.Cmd("skillParticle","生成冰元素微粒",title,2,configure:n=>n.Element="cryo");
      g.Wire(launch,If(g,FirstContact(g,launch),"本次首次命中",particle),"in","contact");
      return launch;
    }
    g.Chain(capture,Flower("冰莲生成",13),Flower("冰莲爆炸",373),
      If(g,Is(g,LotusInstant),"六命刷新免蓄力",Status(g,LotusCharge,1800)));
    Bind(pkg,"skill",root,28,600);
  }
  void CelestialShower(J pkg){
    var root=new SkillCanvas(Title(2));root.Resource(LotusField,1);
    root.Motion(122,new(){["attack"]=124,["aim"]=124,["skill"]=124,["swap"]=122}).Timing.EnergyDelay=3;
    var g=root.Cue("snow","生成落冰",0,false,"shower","降众天华");
    // The cycle owns the cast point. Let the 900-frame field run to
    // expiry, including the final 18 frames after the 50th pulse.
    var cycle=Slot(g,Shower,g.N("skillCycle","每 18 帧落冰",n=>{n.Duration=1022;n.Delay=122;n.Num=18;n.Max=0;n.Text="replace";n.KeepOrder=true;n.ParallelCycle=true;}));
    var capture=Part(g,"skillCaptureStats","保存爆发时角色面板");
    // A new burst can start 122 frames before the old one has finished.
    // Each clock retains its own panel through the capture's callback.
    g.Chain(capture,cycle);
    var zone=Slot(g,Shower+" · 领域",g.N("skillZone",Shower,n=>{n.Duration=900;n.Area=new(){Anchor="host",Bind=true,Scan=1};}));
    Target(g,zone,"active");
    g.Wire(g.N("skillRange","以施放点为中心",n=>{n.Text="circle";n.BoxW=10;n.Num=0;}),zone,"area","area");
    var first=g.N("eq","首次落冰时展开领域");g.Wire(cycle,first,"a","ticks");g.Data(g.Const(1),first,"b");
    var show=If(g,first,"展开降众天华",zone);
    var candidates=EnemiesIn(g,"范围内未被锁定的敌人",10,"object");candidates.WithoutStatus=RainLock;
    var copy=g.N("snapshotSet","本轮锁定候选");g.Wire(candidates,copy,"input","objects");
    var count=g.N("summarize","候选数量",n=>{n.Text="count";n.Key="element";});
    g.Wire(copy,count,"objects","objects");
    var index=g.N("draw","随机选取一名敌人",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
    g.Data(g.Op("subtract",count,g.Const(1),"最大下标"),index,"max");
    var each=Iterate(g,copy,"查找被选中目标");
    var chosen=g.N("eq","选中当前目标");g.Wire(each,chosen,"a","index");g.Data(index,chosen,"b");
    var mark=g.Cmd("skillMarkEnemy","接下来 87 帧不能再次被选中",RainLock,configure:n=>{n.Duration=87;n.Hitlag=true;});
    Target(g,mark,"current");
    var h=Spell(2,0,"cryo",2.5,8,0,center:"current",kind:"none",icd:"burst");
    var aimed=ActionHit(g,"降众天华 · 追踪落冰",h,"burst","追踪落冰",stored:capture);
    g.Wire(each,If(g,chosen,"记录目标后落冰",Steps(g,mark,aimed)),"in","each");
    var random=g.N("draw","在领域中抽取落点",n=>{n.Text="combatDisk";n.BoxW=.5;n.BoxL=9.5;});
    var other=ActionHit(g,"降众天华 · 随机落冰",h with{Center="object"},"burst","随机落冰",stored:capture,offset:random);
    var pick=If(g,g.Op("gt",count,g.Const(0)),"有可选目标",Steps(g,index,each),Steps(g,random,other));
    var buff=g.Cmd("skillStat","为当前场上角色提供冰伤加成",LotusField,.2,configure:n=>{n.Duration=60;n.Hitlag=true;n.Stat="cryo%";});
    Target(g,buff,"active");
    var near=WithinRange(g,"active","降众天华范围内的前台角色",10,"object");
    var inside=g.Op("gt",NumberOf(g,near,"范围内前台人数"),g.Const(0));
    var field=If(g,AllTrue(g,Is(g,LotusField),inside),"范围内刷新天地交泰",buff);
    g.Wire(cycle,Seq(g,show,Steps(g,copy,Seq(g,pick,Seq(g,field,ShowerStacks(g,cycle),"天赋与领域层数"),"选敌后处理领域效果"))),"in","pulse");
    Bind(pkg,"burst",root,125,900);
  }
  static BlueprintNode ShowerStacks(SkillCanvas g,BlueprintNode cycle){
    var each=Iterate(g,EnemiesIn(g,"领域内所有敌人",10,"object"),"按目标分别叠层");
    var pulse=g.N("subtract","第几次落冰 · 从零起算");
    g.Wire(cycle,pulse,"a","ticks");g.Data(g.Const(1),pulse,"b");
    var due=g.Op("eq",g.Op("modulo",pulse,g.Const(10)),g.Const(0),"第一轮及以后每十轮叠层");
    var count=g.N("property","此目标受到西狩的层数",n=>{n.Text="enemyCount";n.Stat=LotusDamage;});
    g.Wire(each,count,"object","object");
    var live=g.N("property","此目标的西狩仍有效",n=>{n.Text="gameStatus";n.Stat=LotusDamage;});
    g.Wire(each,live,"object","object");
    var kept=g.Choose(live,count,g.Const(0),"仅保留未过期层数");
    var next=g.Op("min",g.Const(5),g.Op("add",kept,g.Choose(due,g.Const(1),g.Const(0),"本轮应叠层")),"西狩最多五层");
    var add=g.Cmd("skillEnemyCount","更新此敌人的层数",LotusDamage,value:next);
    var renew=g.Cmd("skillMarkEnemy","刷新西狩剩余时间",LotusDamage,configure:n=>{n.Duration=180;n.Hitlag=true;});
    Target(g,add,"current");Target(g,renew,"current");
    g.Wire(each,Seq(g,add,renew),"in","each");
    return If(g,g.Op("ge",new AtomicEffects(g).Actor("cons"),g.Const(4)),"第四命生效",each);
  }
}
