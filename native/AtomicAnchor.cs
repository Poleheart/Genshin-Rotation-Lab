namespace Rotation;

sealed partial class AtomicActors {
  const string Anchor="准雷定锚",Intent="涤尘的心意",Sweeps="荡除之志次数",Guard="女仆·御前护卫",Cleaner="女仆·清扫者",
    GuardWait="护持之志冷却",LinkWait="协同攻击冷却",PointWait="心意获取冷却",CleanOrder="清扫御令",
    EverSummoned="已召唤过定锚",Purify="净世卫仪强化",FullOnce="本轮已补满心意",AnchorA1="准雷定锚减抗",AnchorA4="女仆姿态强化",
    AnchorC1="冰宫殿的奉侍",AnchorC2="御令与祝歌",AnchorC4="苦寒地的护持",AnchorC6="守卫的誓言";
  const string GuardBonus="净世卫仪施放时的攻击力加成";
  static void AnchorValues(SkillCanvas g){
    g.Resource(GuardBonus,1000).Real=true;
    g.Resource(Intent,100);g.Resource(Sweeps,5);g.Resource(SongReset,999999);
    foreach(var name in new[]{EverSummoned,FullOnce,AnchorA1,AnchorA4,AnchorC1,AnchorC2,AnchorC4,AnchorC6})g.Resource(name,1);
  }
  static BlueprintNode AllTrue(SkillCanvas g,params BlueprintNode[] checks)=>checks.Aggregate((a,b)=>g.Op("and",a,b));
  static BlueprintNode ChainParts(SkillCanvas g,params BlueprintNode[] actions)=>actions.Aggregate((a,b)=>Seq(g,a,b));
  // 达妮卡的状态遵守 [起始帧, 到期帧)。冷却归零的当帧已经可以再次触发。
  static BlueprintNode CanSweep(SkillCanvas g)=>AllTrue(g,InTime(g,Anchor),g.Op("not",InTime(g,Guard)),g.Op("ge",g.Get(Intent),g.Const(100),"心意已满"));
  static BlueprintNode EarlyGuard(SkillCanvas g)=>AllTrue(g,Is(g,AnchorC2),g.Op("not",Is(g,EverSummoned)),g.Op("not",InTime(g,Anchor)));
  static BlueprintNode CanGuard(SkillCanvas g)=>g.Op("or",EarlyGuard(g),AllTrue(g,InTime(g,Anchor),g.Op("ge",g.Get(Intent),g.Const(100)),
    g.Op("not",InTime(g,Cleaner)),g.Op("not",InTime(g,GuardWait))),"满足换入护持条件");
  static BlueprintNode AnchorRefill(SkillCanvas g)=>If(g,AllTrue(g,InTime(g,Cleaner),InTime(g,Purify),g.Op("not",Is(g,FullOnce))),
    "本轮强化首次清扫",Steps(g,g.Set(FullOnce,1),g.Set(Intent,100)));
  static BlueprintNode AnchorRefund(SkillCanvas g){
    const string interval="冰宫殿的奉侍 · 触发间隔";
    return If(g,AllTrue(g,Is(g,AnchorC1),g.Op("not",InTime(g,interval))),"一命 · 十四秒内一次",
      Steps(g,Status(g,interval,840),g.Cmd("skillEnergy","恢复 20 点能量",AnchorC1,20,configure:n=>n.Who="self")));
  }
  static BlueprintNode RestoreAnchorResistance(SkillCanvas g,string el,string who){
    var cmd=g.Cmd("skillRevoke","恢复"+ActorOps.AuraName(el)+"抗性","准雷定锚 · "+el);
    Target(g,cmd,who);
    return cmd;
  }
  static BlueprintNode AnchorReset(SkillCanvas g){
    return Steps(g,Status(g,Anchor,0),Status(g,Guard,0),Status(g,Cleaner,0),Status(g,CleanOrder,0),
      g.Set(Intent,0),g.Set(Sweeps,0),g.Cmd("skillDismissShield","收回护盾","御卫护盾"),RestoreAnchorResistance(g,"electro","enemies"),RestoreAnchorResistance(g,"cryo","enemies"));
  }
  static BlueprintNode AnchorBegin(SkillCanvas g){
    var timer=g.Timer(1500,"定锚到期并清除姿态",AnchorReset(g),"owner","定锚到期");
    return Steps(g,Status(g,Anchor,1500),g.Set(EverSummoned,1),g.Add(SongReset,1),timer);
  }
  BlueprintNode AnchorShield(SkillCanvas g){
    var value=g.Op("add",g.Op("multiply",g.Query("atk"),TalentBy(g,1,4,"护盾攻击力倍率")),TalentBy(g,1,5,"护盾固定值"));
    var shield=g.Cmd("skillShield","御卫护盾","御卫护盾",value:value,configure:n=>{n.ShieldElement="electro";n.Duration=1451;n.FollowActive=true;});
    g.Data(g.Op("max",g.Query("status",Anchor),g.Const(1)),shield,"duration");
    return shield;
  }
  static void AnchorEnergy(SkillCanvas g,BlueprintNode hit)=>
    FirstResponse(g,hit,g.Cmd("skillParticle","命中产生微粒","定锚产球",5,configure:n=>{n.Element="electro";n.ICD=960;}));
  BlueprintNode AnchorBlow(SkillCanvas g,string name,int row,double radius,int delay=0,bool order=false,bool burst=false){
    var h=Spell(burst?2:1,row,"electro",radius,delay,0,units:0,snapshot:delay) with{IgnoreDefense=1,NoInfusion=true};
    var rate=TalentBy(g,burst?2:1,row,"星超导倍率");
    if(order)rate=Scale(g,rate,1.5,"御令强化");
    var hit=ActionHit(g,name,h,burst?"burst":"skill",name,rate:rate);
    StrikeNodes.Show(hit,"reaction");
    g.Wire(Part(g,"skillReaction","直接星超导",n=>n.Num=1),hit,"reaction","setting");
    if(!burst&&row==2){StrikeNodes.Show(hit,"payload");g.Data(g.Const(206,"荡除标记"),hit,"payload");}
    if(!burst)AnchorEnergy(g,hit);
    return hit;
  }
  BlueprintNode AnchorSweep(SkillCanvas g,bool order){
    var first=g.Op("not",InTime(g,Cleaner),null,"首次进入清扫者");
    var init=Steps(g,Status(g,Cleaner,1500),Status(g,Guard,0),Status(g,CleanOrder,0));
    var shield=If(g,Is(g,AnchorC4),"四命护盾",AnchorShield(g));
    var refill=AnchorRefill(g);
    var start=ChainParts(g,init,shield,refill,AnchorBlow(g,"荡除之志",2,5,45,order));
    var next=Seq(g,AnchorRefill(g),AnchorBlow(g,"荡除之志",2,5,43,order));
    var select=If(g,first,"首次切换或再次荡除",start,next);
    var end=If(g,g.Op("ge",g.Get(Sweeps),g.Const(5)),"第五次荡除后收回定锚",g.Timer(44,"命中下一帧结束",AnchorReset(g),"independent"));
    var sweep=ChainParts(g,Steps(g,g.Set(Intent,0),g.Add(Sweeps,1)),AnchorRefund(g),select,end);
    var ready=Steps(g,PhaseMark(g,"涤尘准锚 · 荡除之志","荡除"),sweep);
    return order?Steps(g,g.Cmd("skillDismissShield","清扫御令解除护盾","御卫护盾"),g.Add(SongReset,1),ready):ready;
  }
  void AnchorSkill(SkillCanvas root,BlueprintNode motion){
    AnchorValues(root);
    var entry=root.Op("gt",root.Query("entrySkill"),root.Const(0),"换人完成后触发");
    var guard=root.Op("gt",Param(root,"guard","主动护持","二命且未召唤过定锚时可填 1。"),root.Const(0));
    var sweep=root.Op("gt",Param(root,"sweep","指定荡除","填 1 时，须已满 100 点心意且不处于护卫姿态。"),root.Const(0));
    var early=AllTrue(root,guard,EarlyGuard(root));
    var isGuard=root.Op("or",entry,early);
    var ready=CanSweep(root);
    root.Data(CanGuard(root),motion,"entrySkill");
    root.Data(ready,motion,"followup");
    root.Data(root.Choose(early,root.Const(0),root.Const(1080)),motion,"cooldown");
    root.Data(root.Op("or",entry,root.Op("or",AllTrue(root,early,root.Op("not",sweep)),AllTrue(root,root.Op("not",guard),root.Op("or",ready,root.Op("not",sweep))))),motion,"canStart");
    var recovery=root.Choose(InTime(root,Cleaner),root.Const(85),root.Const(78),"荡除收招");
    var length=root.Choose(isGuard,FastRecovery(root,78,58),root.Choose(ready,recovery,root.Const(36)),"本次战技动作长度");
    root.Data(length,motion,"length");root.Data(length,motion,"queue");
    var start=root.Group("summon","召唤定锚与首次伤害");
    var call=ActionHit(start,"涤尘准锚 · 召唤",Spell(1,0,"electro",4.5,0,0) with{NoInfusion=true},"skill","召唤");
    AnchorEnergy(start,call);
    var create=If(start,start.Op("not",InTime(start,Anchor)),"已有定锚不延长持续时间",AnchorBegin(start));
    start.Chain(start.Set(EverSummoned,1),start.Timer(28,"第 28 帧先召唤再命中",Seq(start,create,call),"independent"));
    var protect=root.Group("guard","御前护卫 · 重置定锚与护盾");
    var earlyOrder=If(protect,EarlyGuard(protect),"首次提前护持",Status(protect,CleanOrder,360));
    var hit=If(protect,AllTrue(protect,InTime(protect,Guard),InTime(protect,Anchor)),"护持仍在持续",
      Steps(protect,AnchorShield(protect),AnchorBlow(protect,"护持之志",1,4.5)));
    var guardMotion=Status(protect,GuardMotion,78);
    protect.Data(FastRecovery(protect,78,58),guardMotion,"duration");
    ChainParts(protect,earlyOrder,AnchorBegin(protect),Steps(protect,PhaseMark(protect,"涤尘准锚 · 护持之志","护持"),Status(protect,Guard,1500),guardMotion,Status(protect,GuardWait,960),protect.Set(Intent,0)),
      AnchorRefund(protect),protect.Timer(49,"护盾与伤害同时生效",hit,"independent"));
    AnchorSweep(root.Group("sweep","清扫者 · 荡除之志"),false);
    root.Chain(root.Entry("战技分支选择","begin"),If(root,isGuard,"主动或入场护持",root.Invoke("guard"),
      If(root,ready,"心意已满",root.Invoke("sweep"),root.Invoke("summon"))));
  }
  const string SongReset="祝歌重置次数",GuardMotion="护持之志动作";
  void AnchorSongs(SkillCanvas g){
    const string song="祝歌";
    var fresh=g.Entry("建立定锚或使用清扫御令","change",variable:SongReset);
    var hit=Watch(g,"beforeHit","直接星超导 · 逐人消耗祝歌");
    var idOfSource=Property(g,hit,"id","source");
    var self=new AtomicEffects(g).Actor("id");
    var mine=OwnSource(g,hit);
    var cleaner=AllTrue(g,mine,InTime(g,Cleaner));
    var use=new List<BlueprintNode>();
    BlueprintNode left=g.Const(0);
    var grants=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      string k=song+" · 队员 "+i;
      g.Resource(k,10);
      grants.Add(g.Set(k,10));
      var ally=g.N("combineSet","第 "+i+" 位非自身队员",n=>n.Text="except");
      var member=g.N("objects","队员 "+i,n=>{n.Text="member";n.Num=i-1;});
      g.Wire(member,ally,"left","objects");Target(g,ally,"self","right");
      g.Observe(k,g.Get(k),ally,song);
      var ready=AllTrue(g,g.Op("eq",idOfSource,g.Const(i)),Is(g,k));
      left=g.Choose(g.Op("eq",self,g.Const(i)),g.Get(k),left);
      var doubleUse=AllTrue(g,cleaner,g.Op("ge",g.Get(k),g.Const(2)));
      var mult=g.Choose(cleaner,g.Const(5),g.Const(.8),"清扫者消耗至多两层，按五倍攻击力计算");
      var flat=g.Cmd("skillHitFlat","祝歌 · 追加基础伤害",value:g.Op("multiply",g.Query("atk"),mult));
      use.Add(If(g,ready,"队员 "+i+" 有剩余祝歌",Steps(g,flat,g.Change(k,g.Choose(doubleUse,g.Const(-2),g.Const(-1))))));
    }
    g.Chain(fresh,g.Test(Is(g,AnchorC2),"已解锁二命"),Steps(g,[..grants]));
    g.Observe(song,left);
    g.Observe("冰宫殿的奉侍冷却帧",g.Query("status","冰宫殿的奉侍 · 触发间隔"));
    g.Observe("苦寒地的护持冷却帧",g.Query("status","苦寒地的护持 · 触发间隔"));
    var sweep=AllTrue(g,cleaner,g.Op("eq",FieldNumber(g,hit,"attackPayload","攻击附带标记"),g.Const(206,"荡除标记")));
    var scale=g.Op("min",Scale(g,g.Query("atk"),.002,"每 500 攻击力一档"),g.Const(4));
    var crit=g.Cmd("skillHitStat","荡除 · 提高本击暴击率",value:Scale(g,scale,.025),configure:n=>n.Stat="cr");
    var dmg=g.Cmd("skillHitStat","荡除 · 提高本击暴击伤害",value:Scale(g,scale,.25),configure:n=>n.Stat="cd");
    var enhance=If(g,AllTrue(g,Is(g,AnchorC6),InTime(g,Anchor),sweep),"六命 · 强化荡除",Steps(g,crit,dmg));
    var burst=g.Op("multiply",TalentBy(g,2,7,"荡除反应增伤"),g.Choose(Is(g,AnchorC1),g.Const(2.2),g.Const(1),"一命提高至 220%"));
    var bonus=g.Cmd("skillReact","净世卫仪 · 荡除反应增伤","净世卫仪 · 荡除",value:burst,
      configure:n=>{n.HitTag="stellarconduct";n.Duration=1;});
    var buff=If(g,AllTrue(g,sweep,InTime(g,Purify)),"净世卫仪期间的荡除",bonus);
    g.Chain(hit,g.Test(TypeIs(g,"stellarconduct"),"直接星超导"),ChainParts(g,ChainParts(g,[..use]),enhance,buff));

    var damage=Watch(g,"damage","护盾存在时场上角色造成星超导伤害");
    const string icd="苦寒地的护持 · 触发间隔";
    var eligible=AllTrue(g,Is(g,AnchorC4),InTime(g,Anchor),Property(g,damage,"isActive","source"),TypeIs(g,"stellarconduct"),
      g.Op("gt",FieldNumber(g,damage,"amount","实际伤害"),g.Const(0)),
      g.Op("gt",g.Query("shieldHP","御卫护盾"),g.Const(0)),g.Op("not",InTime(g,icd)));
    var off=g.N("combineSet","场上角色以外的队友",n=>n.Text="except");
    Target(g,off,"team","left");Target(g,off,"active","right");
    var energy=g.Cmd("skillEnergy","后台队员回能","苦寒地的护持",3);g.Wire(off,energy,"objects","objects");
    g.Chain(damage,g.Test(eligible,"每 210 帧至多一次"),Status(g,icd,210),energy);
  }
  static BlueprintNode StarBlessing(SkillCanvas g,bool swirl){
    var bonus=g.Op("min",g.Const(.14),Scale(g,g.Query("atk"),.00007,"每 100 点攻击力提高 0.7%"),"星反应基础伤害至多提高 14%");
    var mod=g.Cmd("skillBaseBonus","提高星反应基础伤害","星反应基础伤害",value:bonus,configure:n=>{n.HitTag=swirl?"stellar":"stellarconduct";n.Who="team";});
    var enable=g.Cmd("skillEnable","开启星超导","stellarconduct");
    return swirl?Steps(g,enable,g.Cmd("skillEnable","开启星扩散","stellarswirl"),mod):Steps(g,enable,mod);
  }
  void AnchorTraits(J pkg){
    TraitSwitch(pkg,"a1","准雷定锚 · 雷冰抗性降低",AnchorA1);
    TraitSwitch(pkg,"a4","护卫与清扫者强化",AnchorA4);
    TraitSwitch(pkg,"c1",AnchorC1,AnchorC1);TraitSwitch(pkg,"c2",AnchorC2,AnchorC2);
    TraitSwitch(pkg,"c4",AnchorC4,AnchorC4);TraitSwitch(pkg,"c6",AnchorC6,AnchorC6);
    var g=new SkillCanvas("准雷定锚 · 心意、协同、姿态与星超导");
    AnchorValues(g);
    var spd=g.Choose(AllTrue(g,InTime(g,Cleaner),Is(g,AnchorA4)),Scale(g,g.Op("min",g.Get(Sweeps),g.Const(3)),.2,"每次荡除提升 20% 攻速"),g.Const(0));
    var atk=g.Choose(AllTrue(g,InTime(g,Guard),Is(g,AnchorA4)),g.Const(.2),g.Const(0),"御前护卫提高攻击力");
    var team=g.Get(GuardBonus);
    var shared=g.Choose(AllTrue(g,InTime(g,Guard),InTime(g,Purify)),g.Choose(Is(g,AnchorC1),Scale(g,team,2),team),g.Const(0));
    var bonus=g.Cmd("skillStat","净世卫仪 · 全队攻击力","净世卫仪护持",value:shared,configure:n=>{n.Who="team";n.Stat="atk";n.Shared=true;});
    var lvl=g.Choose(AllTrue(g,Is(g,AnchorC6),InTime(g,Anchor)),g.Const(.15),g.Const(0));
    var rise=g.Cmd("skillElevation","六命 · 星超导擢升","定锚擢升",value:lvl,configure:n=>{n.Who="team";n.HitTag="stellarconduct";});
    var buff=g.Choose(AllTrue(g,Is(g,AnchorC6),InTime(g,Guard)),g.Op("min",g.Const(.4),Scale(g,g.Query("atk"),.0001)),g.Const(0));
    var react=g.Cmd("skillReact","六命 · 护卫状态下场上角色增伤","御前护卫",value:buff,configure:n=>{n.Who="active";n.HitTag="stellarconduct";});
    var setup=Steps(g,Stat(g,"护卫攻击力","atk%",atk),Stat(g,"清扫者攻速","atkspd%",spd),bonus,rise,react);
    g.Wire(g.Entry("角色初始化","init"),Seq(g,StarBlessing(g,false),setup));
    g.Chain(g.Entry("退场时解除御令","swap"),Status(g,CleanOrder,0),If(g,InTime(g,Cleaner),"清扫者退场",g.Cmd("skillDismissShield","退场解除护盾","御卫护盾")));
    var ev=Watch(g,"damage","场上其他角色造成雷或冰伤害");
    var electric=g.N("eventElement","雷元素伤害",n=>n.Element="electro");
    var ice=g.N("eventElement","冰元素伤害",n=>n.Element="cryo");
    var active=AllTrue(g,InTime(g,Anchor),Property(g,ev,"isActive","source"),g.Op("not",OwnSource(g,ev)),g.Op("or",electric,ice));
    var gain=If(g,AllTrue(g,g.Op("not",InTime(g,Cleaner)),g.Op("not",InTime(g,PointWait))),"每 6 帧最多获得一次心意",
      Steps(g,Status(g,PointWait,6),g.Add(Intent,50)));
    var linked=Spell(1,3,"electro",3,20,0,snapshot:20,center:"target") with{NoInfusion=true};
    var travel=g.Choose(g.Op("gt",g.Query("hasStartArg","link_travel"),g.Const(0)),
      g.Op("min",g.Const(120),g.Op("max",g.Const(0),g.Query("startArg","link_travel","协同攻击命中延迟帧"))),g.Const(20),"协同攻击飞行帧");
    var strike=ActionHit(g,"准雷定锚 · 协同攻击",linked,"skill","协同攻击",snapshotFrames:travel,rate:TalentBy(g,1,3,"协同倍率"));
    var wait=Status(g,LinkWait,110);
    g.Data(g.Op("add",travel,g.Const(90),"命中后再计 90 帧"),wait,"duration");
    var link=If(g,g.Op("not",InTime(g,LinkWait)),"协同攻击就绪",Steps(g,wait,strike));
    g.Chain(ev,g.Test(active,"定锚生效且伤害来源和元素符合"),Seq(g,gain,link));
    var before=Watch(g,"beforeHit","逐个目标检查减抗");
    var field=Has(g,"polestar");
    // At contact only update the enemy that was hit. Leaving the radius
    // must revoke this anchor's old debuff before the new hit is resolved.
    var nearby=WithinRange(g,"target","当前受击目标在定锚周围 10 米内",10);
    var inside=g.Op("gt",NumberOf(g,nearby,"在范围内的受击目标数"),g.Const(0));
    BlueprintNode Resist(string element,BlueprintNode amount){
      var debuff=Shred(g,"准雷定锚 · "+element,element,amount,1500,"target");
      debuff.Hitlag=false;g.Data(g.Query("status",Anchor),debuff,"duration");return debuff;
    }
    var lower=Steps(g,Resist("electro",g.Choose(field,g.Const(-.30),g.Const(-.15),"雷元素减抗")),
      If(g,field,"辉域内额外降低冰抗",Resist("cryo",g.Const(-.30)),RestoreAnchorResistance(g,"cryo","target")));
    var clear=Steps(g,RestoreAnchorResistance(g,"electro","target"),RestoreAnchorResistance(g,"cryo","target"));
    g.Chain(before,g.Test(AllTrue(g,InTime(g,Anchor),Is(g,AnchorA1)),"解锁突破一并拥有定锚"),
      If(g,inside,"本次受击目标在减抗范围内",lower,clear));
    g.Observe(Intent,g.Get(Intent));g.Observe(Sweeps,g.Get(Sweeps));g.Observe("御卫护盾吸收量",g.Query("shieldHP","御卫护盾"));
    foreach(var key in new[]{Anchor,CleanOrder,Purify,GuardMotion})g.Observe(key+"剩余帧",g.Query("status",key));
    foreach(var key in new[]{GuardWait,LinkWait})g.Observe(key+"帧",g.Query("status",key));
    foreach(var key in new[]{Guard,Cleaner})g.Observe(key,g.Choose(InTime(g,key),g.Const(1),g.Const(0)));
    AnchorSongs(g);
    AddTalent(pkg,"innate",g);
  }
  void AnchorBurst(SkillCanvas g,BlueprintNode motion){
    AnchorValues(g);
    var length=FastRecovery(g,182,104);
    g.Data(length,motion,"length");g.Data(length,motion,"queue");
    var param=Param(g,"tutorial","试用教学切换","教学中处于御前护卫状态时填 1。清除定锚与冷却，并在扣能同帧回满能量。");
    var training=g.Op("eq",param,g.Const(1));
    g.Data(g.Op("or",g.Op("eq",param,g.Const(0)),AllTrue(g,training,InTime(g,Guard),InTime(g,Anchor))),motion,"canStart");
    g.Data(g.Choose(training,g.Const(0),g.Const(1080)),motion,"cooldown");
    var reset=Steps(g,PhaseMark(g,"净世卫仪 · 试用教学切换","教学Q"),Status(g,Purify,0),Status(g,GuardWait,0),Status(g,LinkWait,0),Status(g,"定锚产球",0),g.Cmd("skillResetCD","重置战技冷却","skill"),
      g.Timer(7,"扣能后回满",g.Cmd("skillEnergy","试用教学回能","教学",60,configure:n=>n.Who="self"),"independent"));
    var enhance=If(g,Has(g,"polestar"),"极星辉域内施放",Steps(g,g.Write(GuardBonus,g.Op("min",TalentBy(g,2,6,"攻击力增益上限"),g.Op("multiply",new AtomicEffects(g).NonExtraTotal("atk"),TalentBy(g,2,5,"攻击力转化率")))),Status(g,Purify,1200),g.Set(FullOnce,0),AnchorRefill(g)));
    g.Wire(g.Entry("净世卫仪起手","begin"),If(g,training,"教学切换或常规爆发",Seq(g,AnchorReset(g),reset),enhance));
  }
  static void AnchorMotion(SkillCanvas g,BlueprintNode motion,StepData step,int index){
    AnchorValues(g);
    int[] marks=[21,21,41,30],lengths=[38,47,64,65];
    var on=InTime(g,Anchor);
    g.Chain(g.Entry("锚击名称","begin"),If(g,on,"处于定锚期间",PhaseMark(g,"准雷定锚 · 第"+(index+1)+"段","锚击")));
    if(index==0){
      var floor=g.Op("min",g.Op("add",g.Get(Sweeps),g.Const(1)),g.Const(4));
      g.Data(g.Choose(InTime(g,Cleaner),floor,g.Const(0),"清扫者的最低普攻段"),motion,"minimumNormal");
    }
    motion.Timing.Speed=false;
    BlueprintNode Frame(int normal,int special)=>AdjustNormalTime(g,g.Choose(on,g.Const(special),g.Const(normal),"定锚改变动作帧"));
    var ready=Frame(step.Queue,marks[index]);
    var length=Frame(step.Length,lengths[index]);
    g.Data(length,motion,"length");g.Data(ready,motion,"queue");
    foreach(var (key,time) in step.Frames){
      var value=key=="skill"?g.Choose(on,g.Op("min",length,g.Op("add",ready,g.Const(index==2?3:18))),ready,"锚击接战技"):ready;
      g.Data(value,motion,"after_"+key);
    }
  }
  static BlueprintNode AdjustNormalTime(SkillCanvas g,BlueprintNode frame){
    return AdjustAttackTime(g,frame,new AtomicEffects(g).Actor("stat","atkspd%"));
  }
  static BlueprintNode AdjustAttackTime(SkillCanvas g,BlueprintNode frame,BlueprintNode bonus){
    var speed=g.Op("min",g.Const(.6),bonus,"攻速上限");
    var above=g.Op("add",g.Const(.1),Scale(g,g.Op("subtract",speed,g.Const(.1)),.5),"超过 10% 部分折半");
    var cut=g.Op("floor",g.Op("multiply",g.Op("min",speed,above),frame));
    return g.Op("subtract",frame,cut,"按攻速调整帧数");
  }
  void AnchorNormal(SkillCanvas g,int index,int j,BlueprintNode normal,HitData h){
    int[] at=[21,21,23,30];
    int frame=j==0?at[index]:41;
    var mark=AdjustNormalTime(g,g.Const(frame,"锚击帧"));
    var charged=ActionHit(g,"准雷定锚 · 第 "+(index+1)+" 段",h with{Element="electro",NoInfusion=true,Delay=frame,Snapshot=frame},
      "normal","锚击",rate:TalentBy(g,1,6+index,"按战技等级计算锚击倍率"),snapshotFrames:mark);
    if(j==0){
      var plus=Scale(g,g.Op("min",g.Get(Sweeps),g.Const(3)),25,"每次荡除的额外心意");
      var count=g.Op("add",g.Const(25),g.Choose(Is(g,AnchorA4),plus,g.Const(0)));
      var valid=AllTrue(g,InTime(g,Anchor),g.Op("not",InTime(g,Guard)),new AtomicEffects(g).Actor("isActive"));
      FirstResponse(g,charged,If(g,valid,"锚击每段只获得一次心意",g.Change(Intent,count)));
    }
    If(g,InTime(g,Anchor),"锚击或常规普攻",charged,normal);
  }
}
