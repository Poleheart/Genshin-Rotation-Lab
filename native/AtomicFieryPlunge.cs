namespace Rotation;

sealed partial class AtomicActors {
  const string FieryApex="极限驱动",FieryRainbow="重击突袭 · 落地加成",FieryAttack="每六帧采样的攻击力";
  const string FieryTimeout="夜魂加持 · 计时",FieryExit="强化下落 · 衔接后退出";
  const string FieryC1="下落强化与特殊飞踢刷新",FieryC2="常态下落获得极限驱动",FieryC4="飞踢与下落攻击强化",FieryC6="极限驱动回能与暴击提升";
  const string FieryNext="下一次坠地冲击附加伤害";
  static BlueprintNode FieryMode(SkillCanvas g)=>AllTrue(g,Night(g),g.Op("not",Has(g,FieryExit)));
  static BlueprintNode FieryEnd(SkillCanvas g)=>Steps(g,Status(g,FieryExit,0),Status(g,FieryFree,0),Status(g,FieryTimeout,0),g.Cmd("skillNightEnd","退出夜魂加持"));
  static void FieryTraits(J pkg){
    var a=new SkillCanvas("重击突袭！ · 攻击力采样");
    a.Resource(FieryAttack,1000000).Real=true;
    a.Wire(a.Entry("突破一","init"),PulseTask(a,"每 6 帧更新",6,6,36000,a.Write(FieryAttack,a.Query("atk")),true));
    AddTalent(pkg,"a1",a);
    TraitSwitch(pkg,"c1",FieryC1,FieryC1);
    TraitSwitch(pkg,"c2",FieryC2,FieryC2);
    var four=new SkillCanvas(FieryC4);
    FlagInputs(four,FieryC4);
    var live=four.Choose(four.Op("or",Night(four),Has(four,FieryApex)),four.Const(1),four.Const(0),"夜魂加持或极限驱动下提高 100%");
    four.Chain(four.Entry("第四命","init"),four.Set(FieryC4,1),AttackBuff(four,"飞踢伤害提高","dmg%","burst",live));
    AddTalent(pkg,"c4",four);
    var six=new SkillCanvas(FieryC6);
    FlagInputs(six,FieryC6);
    six.Chain(six.Entry("第六命","init"),six.Set(FieryC6,1),
      AttackBuff(six,"飞踢暴击率","cr","burst",six.Const(.1)),AttackBuff(six,"飞踢暴击伤害","cd","burst",six.Const(1)));
    AddTalent(pkg,"c6",six);
  }
  static BlueprintNode FieryCrit(SkillCanvas g,int frames)=>Steps(g,g.Test(Is(g,FieryC6),"已解锁第六命"),
    AttackBuff(g,"坠地冲击暴击率","cr","plunge",g.Const(.1),frames),AttackBuff(g,"坠地冲击暴击伤害","cd","plunge",g.Const(1),frames));
  static BlueprintNode FieryGain(SkillCanvas g,int points){
    // A later entry has its own 15 s timer. An old callback must not cancel it.
    var timeout=If(g,AllTrue(g,g.Op("not",Has(g,RushMode)),g.Op("not",InTime(g,FieryTimeout))),"检查是否续期",FieryEnd(g));
    var arm=Steps(g,HaltStatus(g,FieryFree,900),HaltStatus(g,FieryTimeout,900),
      g.Cmd("skillNightBegin","进入夜魂加持",fallback:40),g.Timer(900,"十五秒后退出夜魂加持",timeout,"independentCharacter"));
    var full=g.Op("ge",g.Query("nightPoints"),g.Const(40),"夜魂值达到上限");
    return Steps(g,g.Cmd("skillNightLimit","设定夜魂值上限",fallback:40),g.Cmd("skillNightGive","恢复夜魂值",fallback:points),
      If(g,AllTrue(g,full,g.Op("not",Night(g))),"首次达到上限",arm));
  }
  static BlueprintNode RainbowFlat(SkillCanvas g,bool landing){
    var power=g.Choose(g.Op("or",Is(g,FieryC1),Night(g)),g.Const(1.8),g.Const(.5),"夜魂加持或第一命提高附加值");
    var locked=g.Op("multiply",g.Get(FieryAttack),power,"按最近一次攻击力采样折算");
    var rainbow=g.Choose(AllTrue(g,HasAsc(g,1),Has(g,FieryRainbow)),locked,g.Const(0),"突破一 · 本次附加值");
    if(!landing)return rainbow;
    var extra=g.Op("min",Scale(g,g.Query("atk"),5),g.Const(20000),"至多 20000");
    return g.Op("add",rainbow,g.Choose(Has(g,FieryNext),extra,g.Const(0),"第四命 · 仅坠地冲击生效"),"起手锁定附加值");
  }
  static BlueprintNode AfterCharge(SkillCanvas g){
    var fields=new AtomicEffects(g);
    return g.Op("eq",fields.Actor("motionState"),fields.StateMenu("charge"),"从重击或追击转入下落");
  }
  static void FieryPlunge(SkillCanvas root,BlueprintNode motion,StepData step,bool high){
    FlagInputs(root,FieryC1,FieryC2,FieryC6);root.Resource(FieryAttack,1000000).Real=true;
    var after=high?AfterCharge(root):null;
    if(high)root.Data(after,motion,"airPass");
    var active=Night(root);
    BlueprintNode Select(int xy,int follow,int xyHot,int followHot){
      BlueprintNode Which(int fromJump,int fromCharge)=>!high||fromJump==fromCharge?root.Const(fromJump):
        root.Choose(after,root.Const(fromCharge),root.Const(fromJump),"按腾空方式选择");
      return root.Choose(active,Which(xyHot,followHot),Which(xy,follow),"按加持状态选择");
    }
    root.Data(Select(step.Length,72,91,90),motion,"length");
    root.Data(Select(step.Queue,40,40,40),motion,"queue");
    string[] keys=["attack","charge","skill","burst","dash","jump","swap","walk"];
    int[] follow=[40,47,40,40,40,51,37,72],hot=[47,46,47,47,40,79,45,90];
    int[] jump=high?[47,47,47,47,40,77,46,91]:[46,45,45,46,40,76,46,91];
    for(int i=0;i<keys.Length;i++){
      string key=keys[i];
      root.Data(Select(step.Frames[key],follow[i],jump[i],hot[i]),motion,"after_"+key);
    }
    var begin=root.Cue("apex","极限驱动与夜魂收支",0,false,"prepare","施放与状态");
    var gain=begin.Timer(step.Queue,"落地时恢复夜魂值",FieryGain(begin,25),"independentCharacter");
    if(high)begin.Data(begin.Choose(AfterCharge(begin),begin.Const(37),begin.Const(38)),gain,"delay");
    var spend=begin.Timer(2,"强化下落扣除全部夜魂值",Steps(begin,begin.Cmd("skillNightSpend","消耗全部夜魂值",value:begin.Query("nightPoints")),HaltStatus(begin,FieryExit,300)),"independentCharacter");
    var enter=Steps(begin,HaltStatus(begin,FieryApex,140),If(begin,Is(begin,FieryC6),"第六命 · 进入极限驱动回能",begin.Cmd("skillEnergy","恢复 30 点能量",FieryC6,30)));
    Seq(begin,If(begin,Night(begin),"强化下落扣除夜魂，常态落地恢复",spend,gain),
      If(begin,begin.Op("or",Night(begin),Is(begin,FieryC2)),"夜魂加持或第二命",enter));
    // A collision at frame 31 has zero gauge and must not benefit from C6.
    var crit=root.Cue("impactCrit","坠地冲击暴击强化",32,false,"prepare","施放与状态");
    FieryCrit(crit,16);
    var change=Watch(root,"animation","下一动作开始");
    var pass=new AtomicEffects(root).StateIs(change,"nextState","burst");
    root.Chain(change,root.Test(AllTrue(root,Has(root,FieryExit),root.Op("not",pass)),"仅普通爆发可保留加持"),FieryEnd(root));
    root.Chain(root.Entry("下落自然结束","end"),root.Test(Has(root,FieryExit)),FieryEnd(root));
  }
  BlueprintNode FieryImpact(SkillCanvas g,HitData h,bool high,string name){
    var delay=high?g.Choose(AfterCharge(g),g.Const(37),g.Const(38)):g.Const(37);
    var fieryDelay=high?g.Choose(AfterCharge(g),g.Const(41),g.Const(40)):g.Const(40);
    var hot=h with{Rate=high?[2.794334,3.021779,3.249225,3.574148,3.801593,4.061531,4.418946,4.776361,5.133776,5.523683,5.91359,6.303497,6.693404,7.083311,7.473218]:[2.23716,2.419254,2.601349,2.861484,3.043578,3.251686,3.537834,3.823983,4.110131,4.422293,4.734455,5.046617,5.358778,5.67094,5.983102]};
    BlueprintNode Strike(string label,HitData data,BlueprintNode mark){
      var hit=ActionHit(g,label,data,"plunge",name,flat:RainbowFlat(g,true),snapshotFrames:mark,keepCallbacks:true);
      var info=Part(g,"skillHitRead","当前目标序号");g.Wire(hit,info,"ref","hit");
      var first=g.N("eq","只处理首个命中");g.Wire(info,first,"a","ordinal");g.Data(g.Const(1),first,"b");
      var refund=If(g,Is(g,FieryC2),"第二命 · 恢复元素能量",g.Cmd("skillEnergy","恢复 11.5 点能量",FieryC2,11.5));
      g.Respond(hit,"contact",Steps(g,g.Test(first),Status(g,FieryRainbow,0),Status(g,FieryNext,0),refund));
      return hit;
    }
    var basic=Strike(name+" · 坠地冲击",h,delay);
    return If(g,Night(g),"按起手时夜魂状态选择冲击",Strike(name+" · 强化坠地冲击",hot,fieryDelay),basic);
  }
  void FieryBurst(SkillCanvas root,BlueprintNode motion,CastData p){
    FlagInputs(root,FieryC1,FieryC4,FieryC6);root.Resource(FieryAttack,1000000).Real=true;
    var quick=Has(root,FieryApex);
    root.Data(quick,motion,"burstFollowup");root.Data(quick,motion,"burstAsPlunge");
    void Timing(string key,int basic,int special)=>root.Data(root.Choose(quick,root.Const(special),root.Const(basic),"按极限驱动选择"),motion,key);
    Timing("energyCost",70,30);Timing("energyAt",p.EnergyAt,0);Timing("length",p.Length,47);Timing("queue",p.Queue,42);
    foreach(var (key,value) in p.Frames)Timing("after_"+key,value,key switch{"attack"=>46,"skill"=>45,"dash"=>43,"swap"=>42,_=>47});
    var g=root.Cue("flyingKick","飞踢形态与落地强化",0,false,"attacks","元素爆发 · 发射");
    var h=p.Hits[0];
    var basic=ActionHit(g,"飞踢",h,"burst","元素爆发");
    var hot=ActionHit(g,"夜魂加持 · 飞踢",h with{Rate=[5.752,6.1834,6.6148,7.19,7.6214,8.0528,8.628,9.2032,9.7784,10.3536,10.9288,11.504,12.223,12.942,13.661],Poise=150},"burst","元素爆发");
    var gain=g.Timer(3,"飞踢补满夜魂值",FieryGain(g,40),"independentCharacter");
    var prepare=If(g,AllTrue(g,Is(g,FieryC4),g.Op("not",Night(g))),"第四命 · 下一次坠地冲击",HaltStatus(g,FieryNext,900));
    var regular=Seq(g,prepare,Steps(g,gain,If(g,Night(g),"按起手时夜魂加持选择飞踢",hot,basic)));
    var kablam=h with{Poise=75,Delay=42,Snapshot=42,ICD="pair",IcdTag="VaresaCombatCycle",IcdGroup="Default",Rate=[4.0264,4.32838,4.63036,5.033,5.33498,5.63696,6.0396,6.44224,6.84488,7.24752,7.65016,8.0528,8.5561,9.0594,9.5627]};
    var special=ActionHit(g,"极限驱动 · 特殊飞踢",kablam,"plunge","元素爆发",flat:RainbowFlat(g,false),keepCallbacks:true);
    g.Respond(special,"contact",Status(g,FieryRainbow,0));
    var one=If(g,Is(g,FieryC1),"第一命 · 刷新固有天赋",HaltStatus(g,FieryRainbow,300));
    var four=If(g,Is(g,FieryC4),"第四命 · 特殊飞踢增伤",AttackBuff(g,"特殊飞踢伤害提高","dmg%","plunge",g.Const(1),47));
    var release=g.Timer(42,"攻击后清除极限驱动",Status(g,FieryApex,0),"independent");
    var shortCast=Seq(g,one,Seq(g,four,Seq(g,FieryCrit(g,47),Steps(g,special,release))));
    If(g,Has(g,FieryApex),"极限驱动下改为特殊飞踢",shortCast,regular);
  }
}
