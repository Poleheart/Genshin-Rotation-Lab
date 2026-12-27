namespace Rotation;

sealed partial class AtomicActors {
  const string OrbCount="本次吸收数",WaterLead="蓄力起手",WaterDelay="蓄力剩余",
    WaterLength="衡平推裁持续帧",WaterLimit="输入指定的结束帧",
    WaterC1="遗荣 · 初始层数",WaterC2="律典 · 暴击伤害",WaterC6="忿怒的报偿";

  static BlueprintNode WindupWater(SkillCanvas g){
    var p=new AtomicEffects(g);var state=p.Actor("motionState");
    var idle=new[]{"idle","dash","jump","walk","swap"}.Select(key=>g.Op("eq",state,p.StateMenu(key))).Aggregate((a,b)=>g.Op("or",a,b));
    return g.Choose(idle,g.Const(14),g.Const(0),"待机、移动或切换后的额外前摇");
  }
  static BlueprintNode ShortWater(SkillCanvas g)=>g.Op("gt",Param(g,"short","普通重击","0 衡平推裁，1 不蓄满的普通重击。"),g.Const(0),"不蓄满");
  static BlueprintNode WaterEnd(SkillCanvas g)=>g.Op("min",g.Get(WaterLength),g.Get(WaterLimit),"本次喷射结束帧");
  static void WaterFan(SkillCanvas g,BlueprintNode scan,bool extend=false){
    var area=g.N("skillRange",extend?"周围十五米":"正面扇形",n=>{
      n.Text=extend?"circle":"fan";n.BoxW=extend?15:14;n.Value=extend?360:80;n.OffsetX=n.OffsetY=0;n.Num=0;
    });
    g.Wire(area,scan,"area","area");
    if(!extend){
      var rect=g.N("skillRange","身边与后方",n=>{n.Text="box";n.BoxW=8;n.BoxL=18;n.OffsetY=-7;n.Num=0;});
      g.Wire(rect,scan,"area2","area");
    }
  }
  static BlueprintNode PickWater(SkillCanvas g,bool extend){
    var scan=g.N("skillObjects",extend?"吸收一枚延长喷射":"随机吸收至多三枚",n=>{
      n.Text="summon";n.ObjectClass=WaterClass;n.ShareClass=true;n.ScenePickup=true;n.Num=extend?1:3;n.PickOrder=extend?"born":"random";
    });
    WaterFan(g,scan,extend);
    var take=g.N("skillDismiss","吸收选中的源水之滴");
    g.Wire(scan,take,"in","each");g.Wire(scan,take,"slot","slot");
    var restore=g.Cmd("skillHealScaled","回复生命值","源水之滴",value:Scale(g,g.Query("hp"),.16,"生命值上限的 16%"),configure:n=>n.Who="self");
    var progress=extend?Steps(g,g.Add(WaterLength,60),WaterWait(g,g.Op("add",g.Query("swapCD"),g.Const(60),"延长换人等待一秒"))):g.Add(OrbCount,1);
    g.Wire(take,Seq(g,progress,g.Timer(5,"拾取五帧后回复",restore,"independentCharacter")));
    return scan;
  }
  void ShortTorrent(SkillCanvas g){
    var move=Spell(0,0,"hydro",3,27,0,kind:"pierce",snapshot:27) with{Shape="box",Length=8};
    var frames=g.Op("add",g.Get(WaterLead),g.Const(24),"收集后至普通重击命中");
    var cost=Scale(g,g.Query("chargeStaminaFactor"),50,"修正后的重击消耗");
    var spend=g.Cmd("skillSpendStamina","消耗重击体力",value:cost);
    var hit=ActionHit(g,"普通重击",move,"charge","重击",snapshotFrames:frames);
    var enough=g.Op("gt",g.Query("stamina"),cost,"体力足够");
    If(g,enough,"完成普通重击",Steps(g,spend,hit));
  }
  void Judgement(J pkg){
    var root=new SkillCanvas("重击 · 衡平推裁");
    pkg["actor"]["stamina"]=0;
    foreach(string key in new[]{OrbCount,WaterLead,WaterDelay,WaterLength,WaterLimit})root.Resource(key,3600,0,false,true);
    root.Resource(WaterC1,1);root.Resource(WaterC2,1);root.Resource(WaterC6,1);
    var after=new Dictionary<string,int>{{"attack",51},{"charge",30},{"skill",0},{"burst",0},{"dash",0},{"jump",0},{"walk",36},{"swap",27}};
    var quick=new Dictionary<string,int>{{"attack",87},{"charge",69},{"skill",26},{"burst",27},{"dash",25},{"jump",26},{"walk",61},{"swap",58}};
    var m=root.Motion(3,after);m.Timing.DirectCharge=true;
    WaterRecovery(root);
    var early=ShortWater(root);
    var wind=WindupWater(root);
    BlueprintNode Add(BlueprintNode a,int n)=>root.Op("add",a,root.Const(n));
    foreach(var (k,v) in after)root.Data(root.Choose(early,root.Const(quick[k]),root.Const(v),ActorOps.ActionNames[k]+"后摇"),m,"after_"+k);
    root.Data(root.Choose(early,Add(wind,25),Add(wind,3),"排队帧"),m,"queue");
    root.Data(root.Choose(early,Add(wind,87),root.Const(1200),"最长动作时长"),m,"length");
    var baseTime=root.Op("add",root.Get(WaterLead),root.Get(WaterDelay),"前摇与蓄力");
    var offset=root.Op("add",baseTime,WaterEnd(root),"蓄力与喷射时长");
    root.Data(root.Choose(early,root.Op("subtract",root.Get(WaterLead),root.Const(3)),offset,"实时衔接偏移"),m,"liveShift");
    var ticks=Param(root,"ticks","提前结束段数","默认持续至自然结束。正整数指定第几段后取消，后续接战技、爆发、冲刺或跳跃。",-1);
    var cut=root.Op("add",root.Const(28),Scale(root,root.Op("subtract",root.Op("min",root.Const(64),ticks),root.Const(2)),25),"第二段后每 25 帧一段");
    var target=root.Choose(root.Op("lt",ticks,root.Const(0)),root.Const(3600),root.Choose(root.Op("le",ticks,root.Const(1)),root.Const(6),cut),"输入指定上限");
    var start=root.Entry("蓄力 · 启动","begin");
    root.Chain(start,root.Set(WaterChannel,0),root.Write(WaterLead,Add(wind,3)),root.Set(WaterLength,173),root.Write(WaterLimit,target),
      If(root,root.Op("not",early),"重新蓄力时停止上次扣血",Slot(root,WaterDrain,root.N("skillStopCycle","停止上次扣血"))));
    ShortTorrent(root.Group("short","普通重击 · 消耗体力"));
    Wave(root.Group("wave","衡平推裁 · 水流伤害"));
    WaterTimers(root.Group("emit","持续喷射与生命值损耗"));
    var collect=root.Group("collect","读取范围内的源水之滴");
    var picked=PickWater(collect,false);
    var orbs=collect.Get(OrbCount);
    BlueprintNode delay=collect.Const(209,"无源水之滴");
    int[] durations=[152,98,0];
    for(int i=1;i<=3;i++)delay=collect.Choose(collect.Op("ge",orbs,collect.Const(i)),collect.Const(durations[i-1]),delay,"至少 "+i+" 枚");
    var save=collect.Write(WaterDelay,delay);
    var charge=collect.Timer(209,"蓄力至衡平推裁",collect.Invoke("emit"),"recast");
    collect.Data(collect.Get(WaterDelay),charge,"delay");
    collect.Chain(picked,If(collect,ShortWater(collect),"是否为普通重击",collect.Invoke("short"),ChainParts(collect,save,WaterBegin(collect),charge)));
    var cue=root.Cue("prepare","蓄力起手与吸收",0,true,"charge","蓄力与喷射");
    var wait=cue.Timer(3,"等待起手完成",cue.Invoke("collect"),"character");
    cue.Data(cue.Get(WaterLead),wait,"delay");
    var recovery=Add(offset,after["attack"]);
    var full=root.Op("eq",root.Query("priorArg","short","本次普通重击参数"),root.Const(0),"正在衡平推裁");
    var protectedTime=root.Op("lt",new AtomicEffects(root).Actor("motionFrames"),recovery,"计入实际喷射和收招帧");
    MotionPoise(root,"charge",50,complete:Is(root,WaterC1),window:AllTrue(root,full,protectedTime));
    Bind(pkg,"charge",root,1200,elemental:true);
    WaterTraits(pkg);
  }
}
