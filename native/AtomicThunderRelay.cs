namespace Rotation;

sealed partial class AtomicActors {
  const string BladeA1="转瞬的迅雷",BladeA4="回响的轰雷",BladeC1="丰穰的春雷",BladeC2="震怒的苍雷",BladeC4="难测的云雷",BladeC6="撼世的神雷";
  const string BladeRound="已触发威光落雷次数",BladeBonus="强化威光落雷待返还",BladeWide="上次强化落雷未命中",BladeStrong="本次强化威光落雷";
  const string TideA1="遍宇灵光",TideLevel="捉浪 · 已格挡次数",TideGuard="捉浪 · 自动格挡中";
  const string TideC1="鱼龙沉四方",TideC2="赫赫雷涌起",TideC6="北斗祓幽孽",TideA4="霹雳连霄",TidePain="牵星觅乡岸";
  static void ThunderTraits(J pkg,bool captain){
    if(!captain){
      TalentFlags(pkg,("a1",BladeA1),("a4",BladeA4),("c1",BladeC1),("c2",BladeC2),("c4",BladeC4),("c6",BladeC6));
      return;
    }
    TalentFlags(pkg,("a1",TideA1),("a4",TideA4),("c1",TideC1),("c2",TideC2),("c6",TideC6));
    var g=new SkillCanvas(TidePain);
    var hurt=Watch(g,"incoming","自身受到攻击，包括零伤害接触");
    g.Chain(hurt,g.Test(AllTrue(g,HasFront(g),Property(g,hurt,"isSelf","target")),"前台受击"),HaltStatus(g,TidePain,600));
    AddTalent(pkg,"c4",g);
  }
  void TideExtra(SkillCanvas g,BlueprintNode attack){
    var bolt=Spell(2,1,"electro",.2,1,0,center:"current",kind:"none",icd:"burst");
    var fire=ActionHit(g,"牵星觅乡岸 · 追加雷伤",bolt,"untyped","追加伤害",rate:g.Const(.2),candidates:Members(g,"current"));
    g.Respond(attack,"contact",If(g,Has(g,TidePain),"受击后十秒内",fire));
  }
  void Tidecaller(SkillCanvas root,CastData p){
    FlagInputs(root,TideA1,TideA4);
    root.Resource(TideLevel,2);
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    BlueprintNode Extra(SkillCanvas b)=>b.Op("min",b.Const(180),b.Op("max",b.Const(0),
      Param(b,"hold","长按额外帧","在基础 23 帧外继续格挡 0 至 180 帧。长按期间每次受击升一档，至多两档。")));
    var hold=Extra(root);
    BlueprintNode Offset(int frame)=>root.Op("add",root.Const(frame),hold);
    root.Data(Offset(p.Length),motion,"length");root.Data(Offset(p.Queue),motion,"queue");
    root.Data(Offset(p.CDAt),motion,"cooldownDelay");
    foreach(var (key,n) in p.Frames)root.Data(Offset(n),motion,"after_"+key);
    var contact=Watch(root,"incoming","捉浪期间受击");
    var perfect=AllTrue(root,Is(root,TideA1),root.Op("lt",root.Query("actionAge"),root.Const(20),"起手 20 帧内"));
    root.Chain(contact,root.Test(AllTrue(root,InTime(root,TideGuard),HasFront(root),Property(root,contact,"isSelf","target")),"格挡窗口内"),
      If(root,perfect,TideA1,root.Set(TideLevel,2),root.Add(TideLevel,1)));
    var g=root.Cue("counter","捉浪 · 反击档位与护盾",0,false,"counter","格挡与反击");
    var forced=Param(g,"counter","指定反击档位","省略或 -1 由实际受击判定。0、1、2 分别锁定为零档、一档和满档。",-1);
    var extra=Extra(g);
    var delay=g.Op("add",g.Const(23),extra,"挥剑帧");
    var level=g.Get(TideLevel);
    var hp=g.Op("add",g.Op("multiply",g.Query("hp"),TalentBy(g,1,2,"生命值倍率")),TalentBy(g,1,3,"固定吸收量"));
    var shield=g.Cmd("skillShield","捉浪 · 护盾","捉浪",value:hp,configure:n=>{n.Duration=23;n.ShieldElement="electro";});
    g.Data(delay,shield,"duration");
    var active=Status(g,TideGuard,23);
    g.Data(delay,active,"duration");
    var aura=g.Cmd("skillSelfAura","施放瞬间为自身附着雷元素","捉浪",1,configure:n=>{n.Who="self";n.Element="electro";n.Duration=120;});
    var begin=If(g,g.Op("lt",forced,g.Const(0)),"按实际受击判定",Steps(g,g.Set(TideLevel,0),active),
      Steps(g,Status(g,TideGuard,0),g.Write(TideLevel,g.Op("min",g.Const(2),forced))));
    BlueprintNode Hit(int i){
      var h=p.Hits[0] with{Delay=0,Snapshot=0,Width=6+i,Halt=i==2?9:5.4,Poise=100*(i+1)};
      var rate=i==0?null:g.Op("add",TalentBy(g,1,0,"基础倍率"),Scale(g,TalentBy(g,1,1,"每档附加倍率"),i));
      var shot=ActionHit(g,"捉浪 · "+i+" 档",h,"skill","捉浪",rate:rate);
      FirstResponse(g,shot,g.Cmd("skillParticle","生成雷元素微粒","捉浪",2+i,configure:n=>{n.Element="electro";n.ICD=24;n.Hitlag=true;}));
      return shot;
    }
    var basic=Hit(0);var first=Hit(1);var full=Hit(2);
    var speed=GiveStat(g,TideA4,"atkspd%",g.Const(.15),600);
    var buffs=Steps(g,AttackBuff(g,TideA4+" · 普攻","dmg%","normal",g.Const(.15),600),
      AttackBuff(g,TideA4+" · 重击","dmg%","charge",g.Const(.15),600),speed,HaltStatus(g,TideA4+" · 重击提速",600));
    var counter=Seq(g,If(g,Is(g,TideA4),"满档反击后强化",buffs),full);
    var fire=If(g,g.Op("ge",level,g.Const(2)),"满档反击",counter,If(g,g.Op("gt",level,g.Const(0)),"受击一次",first,basic));
    var release=g.Timer(23,"结束格挡时取反击档位",fire,"independent");
    g.Data(delay,release,"delay");
    g.Chain(shield,aura,Seq(g,begin,release));
  }
  void StormPickup(SkillCanvas g){
    FlagInputs(g,BladeC4,BladeA1,BladeA4);StormVars(g);
    var holder=g.N("sampleObject","拾取时的场上角色");Target(g,holder,"active");
    var low=g.Op("lt",Property(g,holder,"energy","object"),Scale(g,Property(g,holder,"maxEnergy","object"),.35),"元素能量低于 35%");
    var amount=g.Op("multiply",g.Get(StormNumber),TalentBy(g,1,1,"每枚恢复能量"));
    var charge=g.Choose(AllTrue(g,Is(g,BladeC4),low),Scale(g,amount,2),amount,"低能量时回复加倍");
    var recover=ActiveOnly(g,g.Cmd("skillEnergy","勾玉回复元素能量",StormNumber,value:charge));
    var er=g.Choose(Is(g,BladeA4),Scale(g,new AtomicEffects(g).Actor("nonExtra","er"),.1),g.Const(0));
    var share=ActiveBuff(g,"丰穰勾玉","er",g.Op("add",er,g.Const(.2)),360,true);
    var cut=g.Cmd("skillReduce","队友每拾取一枚减少 90 帧冷却","skill",value:Scale(g,g.Get(StormNumber),90));
    var ally=If(g,AllTrue(g,Is(g,BladeA1),g.Op("not",HasFront(g))),"队友拾取",cut);
    g.Chain(g.Entry("拾取丰穰勾玉","change",variable:StormLoot),recover,Seq(g,ally,share));
  }
  void LightningBlades(SkillCanvas root,CastData p){
    const string count="丰穰勾玉 · 本次生成数量";
    FlagInputs(root,BladeC1,BladeC4,BladeA1,BladeA4);
    root.Resource(count,3,0,false,true);
    var g=root.Cue("amulets","雷影剑 · 生成勾玉并拾取",0,false,"attacks","元素战技 · 发射");
    var max=Param(g,"max_amulets","拾取勾玉上限","每次施放至多两枚，第一命后至多三枚。0 表示放弃拾取。",3);
    var limit=g.Op("min",max,g.Choose(Is(g,BladeC1),g.Const(3),g.Const(2)),"本次可生成数");
    var delay=Param(g,"amulet_delay","勾玉拾取帧","相对起手帧，最早第 107 帧拾取。",107);
    var hits=Param(g,"hits","雷影剑命中数","向主目标发射的剑数，可填 0 至 3。",1);
    var blade=ActionHit(g,"雷影剑",p.Hits[0],"skill","雷影剑",keepCallbacks:true);
    FirstResponse(g,blade,g.Cmd("skillParticle","每柄剑首次命中产生一枚微粒","雷影剑",1,configure:n=>n.Element="electro"));
    g.Respond(blade,"contact",If(g,g.Op("lt",g.Get(count),limit),"未达生成上限",g.Add(count,1)));
    var launch=Repeat(g,g.Op("min",hits,g.Const(3)),blade,"依次发射雷影剑");
    StormVars(root);
    var loot=Steps(g,g.Test(Is(g,count),"场上仍有勾玉"),TakeAmulets(g,g.Get(count)));
    var timer=g.Timer(107,"由当前前台拾取",loot,"independent");
    g.Data(g.Op("max",delay,g.Const(107)),timer,"delay");
    g.Wire(launch,timer);
  }
  // Both listeners sample the attacker at damage time and use the original
  // cast's snapshot. Their cooldowns, hit patterns and effects are separate.
  void ThunderRelay(SkillCanvas g,CastData p,bool captain){
    string field=captain?"斫雷 · 雷兽之盾":"雷轰电转 · 雷威之护",cd=field+"触发间隔";
    int duration=captain?900:720;
    if(captain)FlagInputs(g,TideC1,TideC2,TideC6);
    else {FlagInputs(g,BladeC2,BladeC6);g.Resource(BladeRound,3);FlagInputs(g,BladeBonus,BladeWide,BladeStrong);}
    var h=g.Cue("thunder","施放与快照",0,false,"attacks","元素爆发 · 发射");
    var initial=ActionHit(h,Title(2),p.Hits[0],"burst","元素爆发");
    var host=Slot(h,field,h.N("skillHost",field,n=>{n.Duration=duration+12;n.Text="replace";}));
    var capture=Part(h,"skillCaptureStats","爆发时记录角色面板");
    var save=Slot(h,field,h.N("skillStorePanel","保存协同面板"));h.Wire(capture,save,"stored","stored");
    h.Chain(initial,host,capture,save,Status(h,field,duration));
    if(captain){
      var live=InTime(g,field);
      var incoming=Watch(g,"incoming","雷兽之盾 · 前台受击");
      var exclude=TypeIs(g,"bloom","bountiful","burgeon","hyperbloom");
      var can=AllTrue(g,live,Property(g,incoming,"isActive"),g.Op("not",exclude));
      var guard=g.Cmd("skillHitTaken","雷兽之盾 · 减免本次伤害",value:Scale(g,TalentBy(g,2,2,"斫雷减伤比例"),-1));
      g.Chain(incoming,g.Test(can,"持续期间，排除草原核自伤"),guard);
      var resist=g.N("constructMod","斫雷 · 抗打断",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
      g.Data(live,resist,"gate");g.Data(new AtomicEffects(g).Percent(50,"削韧降低 50%"),resist);
      var grant=g.N("bindMod","雷兽之盾 · 跟随场上角色",n=>{n.Text="mount";n.Who="active";n.Allowed=[];});
      g.Wire(resist,grant,ModifierNodes.AddSlot(grant,"抗打断"),"effect");
      g.Chain(g.Entry("登记雷兽之盾防护","init"),grant);
      var one=g.Cue("shield",TideC1,0,false,"defense","护盾和抗性");
      var shield=one.Cmd("skillShield","斫雷护盾",TideC1,value:Scale(one,one.Query("hp"),.16),
        configure:n=>{n.Duration=900;n.ShieldElement="electro";n.FollowActive=true;});
      If(one,Is(one,TideC1),"一命 · 生成随场护盾",shield);
      var six=g.Cue("resist",TideC6,0,false,"defense","护盾和抗性");
      var enemies=Iterate(six,EnemiesIn(six,"前台周围五米",5),"逐个降低雷元素抗性");
      six.Wire(enemies,Shred(six,TideC6,"electro",six.Const(-.15),90,"current"),"in","each");
      If(six,Is(six,TideC6),"六命 · 扫描附近敌人",PulseTask(six,"每半秒一次",30,30,30,enemies));
    }
    var ev=Watch(g,"damage","前台角色普通攻击或重击造成伤害");
    var open=captain?Has(g,field):InTime(g,field);
    var gate=captain?Has(g,cd):InTime(g,cd);
    var test=AllTrue(g,open,g.Op("not",gate),Property(g,ev,"isActive","source"),Property(g,ev,"isEnemy"),TypeIs(g,"normal","charge"));
    var load=Slot(g,field,g.N("skillLoadPanel","使用施放时面板"));
    var fire=captain?ChainLightning(g,load,1):FallingThunder(g,load);
    g.Chain(ev,g.Test(test,"允许触发协同攻击"),Status(g,cd,captain?60:30),load,fire);
  }
  BlueprintNode ChainLightning(SkillCanvas g,BlueprintNode panel,int index){
    var h=Spell(2,1,"electro",.2,1,0,center:index==1?"victim":"current",kind:"none",icd:"burst");
    var bolt=ActionHit(g,"斫雷 · 第 "+index+" 次闪雷",h,"burst","闪雷",stored:panel,
      keepCallbacks:true,candidates:index==1?null:Members(g,"current"));
    if(index==5)return bolt;
    var choices=EnemiesIn(g,"上次命中目标周围 8 米",8,"current");
    var valid=g.N("combineSet","排除本次目标",n=>n.Text="except");
    g.Wire(choices,valid,"left","objects");g.Wire(Members(g,"current"),valid,"right","objects");
    var next=RandomPick(g,valid,"随机弹射到另一目标",ChainLightning(g,panel,index+1));
    if(index==3)next=If(g,Is(g,TideC2),"二命 · 额外弹射两次",next);
    g.Respond(bolt,"contact",next);
    return bolt;
  }
  BlueprintNode FallingThunder(SkillCanvas g,BlueprintNode panel){
    var everyThird=AllTrue(g,Is(g,BladeC6),g.Op("ge",g.Get(BladeRound),g.Const(2)));
    var previous=g.Write(BladeWide,g.Get(BladeBonus));
    var strong=g.Write(BladeStrong,g.Choose(everyThird,g.Const(1),g.Const(0)));
    var count=If(g,Is(g,BladeStrong),"第 3 次强化",Steps(g,g.Set(BladeRound,0),g.Set(BladeBonus,1)),g.Add(BladeRound,1));
    var h=Spell(2,1,"electro",2,1,0,center:"target",kind:"none",icd:"burst");
    var radius=g.Choose(Is(g,BladeWide),g.Const(2.5),g.Const(2),"上次强化未命中时扩大范围");
    var factor=g.Choose(Is(g,BladeStrong),g.Const(2),g.Const(1),"第六命 · 威光落雷倍率翻倍");
    var lightning=ActionHit(g,"威光落雷",h,"burst","威光落雷",stored:panel,coefficient:factor,keepCallbacks:true,radius:radius);
    var energy=ActiveOnly(g,g.Cmd("skillEnergy","落雷命中时恢复能量","威光落雷",value:TalentBy(g,2,2,"命中回能")));
    var shred=If(g,Is(g,BladeC2),"二命 · 降低雷元素抗性",Shred(g,BladeC2,"electro",g.Const(-.15),480,"current"));
    var bonus=ActiveOnly(g,g.Cmd("skillEnergy","强化落雷追加回能",BladeC6,1));
    var extra=If(g,Is(g,BladeBonus),"强化落雷仅返还一次",Steps(g,bonus,g.Set(BladeBonus,0)));
    g.Respond(lightning,"contact",Steps(g,energy,Seq(g,shred,extra)));
    return Steps(g,previous,strong,Seq(g,count,lightning));
  }
}
