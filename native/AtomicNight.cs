namespace Rotation;

sealed partial class AtomicActors {
  const string NightShield="安眠帷幕",NightStacks="如光骤现",NightFlat="勿扰沉眠",NightStrong="寐领围垣",NightRefund="归芒携信",
    NightGift="星示昭明",NightSpeed="曜光灵炬",NightCount="晚星",NightVolley="发射飞星中",NightClock="晚星生成轮次",
    NightGate="战技生成晚星间隔",NightMoon="爆发生成晚星间隔",NightRoll="飞星产球轮次",NightTask="凝聚晚星",
    NightDeep="深眠已解锁",NightLocked="本轮飞星已锁定",NightLock="飞星索敌",NightWave="飞星连射",NightDrop1="飞星产球组一",NightDrop2="飞星产球组二";
  static void NightVars(SkillCanvas g){
    FlagInputs(g,NightFlat,NightStrong,NightRefund,NightGift,NightSpeed,NightVolley,NightRoll,NightLocked,NightDeep);
    g.Resource(NightStacks,4);g.Resource(NightCount,4);g.Resource(NightClock,999999);
  }
  static BlueprintNode UnderCurtain(SkillCanvas g)=>g.Op("gt",g.Query("shieldHP",NightShield),g.Const(0),"安眠帷幕仍在");
  static BlueprintNode AddNightStar(SkillCanvas g,int count,bool moon=false){
    // Natural generation, teammate casts and Starlight Slugs use
    // separate clocks. A cast grants two stars and two stacks of Deep Sleep.
    var free=g.Op("and",UnderCurtain(g),g.Op("not",Is(g,NightVolley)),"护盾有效且未在连射");
    var added=g.Op("min",g.Const(count),g.Op("subtract",g.Const(4),g.Get(NightCount)),"实际获得晚星数");
    var stacks=g.Op("add",g.Get(NightStacks),added,"每一枚晚星增加一层深眠");
    var award=Steps(g,g.Write(NightStacks,g.Op("min",g.Const(4),stacks)),g.Add(NightCount,count));
    if(count==1&&!moon)return Steps(g,g.Test(free),award);
    string gate=moon?NightMoon:NightGate;
    var ready=g.Op("and",free,g.Op("not",InTime(g,gate)));
    return Steps(g,g.Test(ready,"对应来源的间隔已过"),Status(g,gate,moon?30:18),award);
  }
  void NightTraits(J pkg){
    TalentFlags(pkg,("a4",NightFlat),("c1",NightStrong),("c2",NightRefund));
    var g=new SkillCanvas(NightStacks);g.Resource(NightStacks,4);
    var bonus=g.N("constructMod","每层提升 6% 护盾强效",n=>{ModSignature.Select(n,ModSignature.Shield);n.Modifier.Sample="live";});
    g.Data(UnderCurtain(g),bonus,"gate");g.Data(new AtomicEffects(g).AsPercent(Scale(g,g.Get(NightStacks),.06)),bonus);
    var bind=g.N("bindMod","安眠帷幕存在期间",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    g.Wire(bonus,bind,ModifierNodes.AddSlot(bind,"护盾强效"),"effect");g.Resource(NightDeep,1);g.Chain(g.Entry("初始化","init"),g.Set(NightDeep,1),bind);
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas(NightGift);g.Resource(NightGift,1);
    g.Wire(g.Entry("飞星发射时为全队授予启明","init"),g.Set(NightGift,1));
    var attack=Watch(g,"beforeHit","队员普通攻击或重击命中前");
    var flat=g.Cmd("skillHitFlat","生命值上限的 5% 加入本击",value:Scale(g,g.Query("hp"),.05));
    var clear=MemberMark(g,NightGift,0,"source");
    g.Chain(attack,g.Test(TypeIs(g,"normal","charge")),g.Test(MarkOf(g,attack,NightGift),"本次攻击者持有启明"),flat,
      g.Timer(3,"三帧后移除这名队员的启明",clear,"independentCharacter"));
    AddTalent(pkg,"c4",g);
    g=new SkillCanvas(NightSpeed);g.Resource(NightSpeed,1);
    g.Chain(g.Entry("飞星与星光弹增伤，晚星加速","init"),g.Set(NightSpeed,1),AttackBuff(g,NightSpeed,"dmg%","burst",g.Const(.4)));
    AddTalent(pkg,"c6",g);
    g=new SkillCanvas("晚星与飞星");NightVars(g);
    g.Wire(Watch(g,"skill","队员施放元素战技"),AddNightStar(g,2));
    var timer=Slot(g,NightTask,PulseTask(g,"在护盾下持续生成晚星",90,90,20,
      If(g,UnderCurtain(g),"护盾仍在",AddNightStar(g,1),End(g,NightTask)),true));
    var interval=g.Choose(Is(g,NightSpeed),g.Const(72),g.Const(90),"晚星生成间隔");
    g.Data(interval,timer,"first");g.Data(interval,timer,"interval");
    g.Wire(g.Entry("开盾或结束一轮飞星","change",variable:NightClock),timer);
    var enemies=EnemiesIn(g,"十米内最近的敌人",10,limit:1);enemies.Overlap=true;enemies.Status="distance";
    g.Resource(NightX,1000000).Real=true;g.Resource(NightY,1000000).Real=true;
    g.Observe("已凝聚晚星",g.Choose(g.Op("or",UnderCurtain(g),Is(g,NightLocked)),g.Get(NightCount),g.Const(0)));
    g.Observe("深眠",g.Choose(g.Op("and",UnderCurtain(g),Is(g,NightDeep)),g.Get(NightStacks),g.Const(0)));
    g.Observe("护盾吸收量",g.Query("shieldHP",NightShield));
    var locked=g.Op("gt",NumberOf(g,enemies,"目标数"),g.Const(0));
    var launch=ChainParts(g,g.Set(NightLocked,1),NightTarget(g,enemies),End(g,NightLock),NightShots(g));
    var discard=Steps(g,g.Set(NightCount,0),g.Set(NightVolley,0),End(g,NightLock));
    var search=Slot(g,NightLock,PulseTask(g,"每六帧检查飞星目标",6,6,36000,
      If(g,UnderCurtain(g),"未锁定时护盾消失则清空",If(g,locked,"找到目标",launch),discard)));
    g.Chain(g.Entry("累计晚星","change",variable:NightCount),
      g.Test(AllTrue(g,g.Op("eq",g.Get(NightCount),g.Const(4)),g.Op("not",Is(g,NightVolley))),"四枚晚星齐备"),
      g.Set(NightVolley,1),g.Write(NightRoll,g.Op("subtract",g.Const(1),g.Get(NightRoll))),search);
    AddTalent(pkg,"innate",g);
  }
  const string NightX="飞星锁定横坐标",NightY="飞星锁定纵坐标";
  static BlueprintNode NightTarget(SkillCanvas g,BlueprintNode enemies){
    var target=Iterate(g,enemies,"记录飞星锁定的最近目标，无目标时沿用上次位置");
    g.Wire(target,Steps(g,g.Write(NightX,Property(g,target,"x","object")),g.Write(NightY,Property(g,target,"y","object"))),"in","each");
    return target;
  }
  BlueprintNode NightShots(SkillCanvas g){
    var star=casts.Value[id]["skill"].Hits[1] with{At=0,Center="fixed"};
    var enemies=EnemiesIn(g,"发射时选距离最近的一名敌人",10,limit:1);enemies.Status="distance";enemies.Overlap=true;
    var each=NightTarget(g,enemies);
    var flat=g.Choose(Is(g,NightFlat),Scale(g,g.Query("hp"),.015),g.Const(0),"飞星附加伤害");
    var travel=ByTier(g,g.Get(NightCount),"飞行帧数",28,30,33,35);
    var shot=ActionHit(g,"飞星",star,"skill","飞星",rate:TalentBy(g,1,2,"飞星伤害倍率"),flat:flat,
      flightFrames:travel,keepCallbacks:true,offsetX:g.Get(NightX),offsetY:g.Get(NightY));
    g.Respond(shot,"before",If(g,Is(g,NightSpeed),"六命飞星增伤",g.Cmd("skillHitStat","提升飞星伤害",fallback:.4,configure:n=>n.Stat="dmg%")));
    FirstResponse(g,shot,If(g,Is(g,NightRefund),"二命命中回复能量",g.Cmd("skillEnergy","回复一点能量",NightRefund,1)));
    BlueprintNode Drop(string key){
      var draw=DrawReal(g,"飞星产球概率");
      var count=g.Choose(g.Op("lt",draw,g.Const(.33)),g.Const(2),g.Const(1));
      var balls=g.Cmd("skillParticle","掉落一到两枚冰元素微粒",key,value:count,configure:n=>n.Element="cryo");
      return Steps(g,g.Test(g.Op("not",Has(g,key)),"本组产球间隔结束"),Status(g,key,210),draw,balls);
    }
    FirstResponse(g,shot,If(g,Is(g,NightRoll),"两组产球间隔交替计时",Drop(NightDrop1),Drop(NightDrop2)));
    var mark=If(g,g.Op("and",Is(g,NightGift),g.Op("eq",g.Get(NightCount),g.Const(4))),"首枚飞星发射",MemberMark(g,NightGift,180,"team"));
    var finish=Steps(g,g.Set(NightLocked,0),g.Set(NightVolley,0),g.Add(NightClock,1));
    var next=Steps(g,g.Add(NightCount,-1),If(g,g.Op("not",Is(g,NightCount)),"飞星全部发射",finish));
    return Slot(g,NightWave,PulseTask(g,"锁定后半秒开始，每 27 帧一枚飞星",30,27,4,ChainParts(g,mark,each,shot,next)));
  }
  void NightSkill(SkillCanvas root,CastData p){
    NightVars(root);
    var g=root.Cue("curtain","展开安眠帷幕",0,false,"stars","安眠帷幕");
    var hit=ActionHit(g,Title(1),p.Hits[0],"skill","施放伤害");
    var scale=g.Choose(Is(g,NightStrong),g.Const(1.2),g.Const(1));
    var amount=g.Op("multiply",HealthValue(g,1,0,"护盾基础量"),scale);
    var fresh=If(g,g.Op("not",UnderCurtain(g)),"全新护盾",Steps(g,g.Set(NightStacks,0),
      If(g,g.Op("not",Is(g,NightVolley)),"保留正在发射的飞星",g.Set(NightCount,0))));
    var shield=g.Cmd("skillShield",NightShield,NightShield,value:g.Choose(UnderCurtain(g),g.Query("shieldHP",NightShield),amount),
      configure:n=>{n.ShieldElement="cryo";n.Duration=720;n.FollowActive=true;});
    var cold=g.Cmd("skillSelfAura","短暂为自身附着冰元素",NightShield,1,configure:n=>{n.Who="active";n.Element="cryo";n.Duration=6;});
    var open=ChainParts(g,fresh,shield,cold,g.Add(NightClock,1));
    g.Chain(hit,g.Timer(19,"施放十九帧后开盾",open,"independentCharacter"));
  }
  void NightBurst(SkillCanvas root,CastData p){
    NightVars(root);
    const string value="星光弹施放时基础伤害";
    root.Resource(value,1000000,0,false,true).Real=true;
    var g=root.Cue("moon","星流摇床之梦 · 发射星光弹",0,false,"moon","星光弹");
    const string sphere="饰梦天球";
    var host=Slot(g,sphere,g.N("skillHost","固定在施放时前方一米",n=>{n.Text="replace";n.Duration=756;n.SpawnY=1;}));
    var capture=Part(g,"skillCaptureStats","施放时记录星光弹面板");
    var save=Slot(g,sphere,g.N("skillStorePanel","保存本次快照"));
    var load=Slot(g,sphere,g.N("skillLoadPanel","读取本次快照"));
    g.Wire(host,capture,"in","created");g.Wire(capture,save);g.Wire(capture,save,"stored","stored");
    var set=EnemiesIn(g,"饰梦天球范围内最近的敌人",12,"object",1);
    set.Status="distance";set.Overlap=true;
    var each=Iterate(g,set,"向选中的敌人发射星光弹");
    var slug=p.Hits[0];
    // Schedule the hit as soon as a target is chosen. Re-queuing at release
    // would reverse the order of same-frame Starlight Slugs and Shooting Stars.
    var travel=Param(g,"travel","星光弹飞行帧","发射后到命中的帧数，默认 22。",slug.Delay-slug.Snapshot);
    var flight=g.Op("add",g.Const(slug.Snapshot),g.Op("max",g.Const(0),travel),"前摇与飞行帧");
    var shot=ActionHit(g,"星光弹",slug with{At=0,Snapshot=0,Travel=false,Center="current",Rate=[],Scaling=null},
      "burst","星光弹",stored:load,rate:g.Const(0),flat:g.Get(value),flightFrames:flight,keepCallbacks:true);
    FirstResponse(g,shot,AddNightStar(g,1,true));
    g.Wire(each,shot,"in","each");
    var record=g.Write(value,g.Op("multiply",TalentBy(g,2,0,"星光弹生命值倍率"),g.Query("hp")));
    var timer=PulseTask(g,"每 90 帧选定一次目标",36,90,8,Steps(g,load,each));
    g.Wire(host,timer,"host","ref");g.Wire(save,timer);
    g.Chain(record,Status(g,"星流摇床之梦",756),host);
  }
}
