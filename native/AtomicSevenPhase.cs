namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode VoidScale(SkillCanvas g,bool burst){
    var tier=Crossing(g);
    var bonus=burst?ByTier(g,tier,"死河渡刻 · 爆发倍率提升",.05,.15,.6):ByTier(g,tier,"死河渡刻 · 普攻倍率提升",.1,.2,.7);
    return g.Op("add",g.Const(1),bonus,"万流归寂 · 乘区");
  }
  static BlueprintNode VoidLock(SkillCanvas g,int duration)=>g.Cmd("skillActionLock",duration>0?"七相一闪期间禁止再次使用战技":"解除七相一闪限制",VoidFlash,configure:n=>{n.Duration=duration;n.HitTag="skill";});
  static BlueprintNode VoidEnd(SkillCanvas g)=>Steps(g,g.Test(Has(g,VoidFlash),"仍在七相一闪中"),Status(g,VoidTwo,0),Status(g,VoidFlash,0),
    Status(g,VoidFast,0),VoidLock(g,0),g.Cmd("skillUseCD","退出七相一闪 · 冷却八秒","skill",480),g.Set(VoidSS,0));
  static BlueprintNode VoidHoldTime(SkillCanvas g){
    var frames=Param(g,"hold","长按帧数","点按填 0。长按填 1 至 184，超过时按 184 帧处理。");
    return g.Op("min",g.Const(184),g.Op("max",frames,g.Const(0)),"实际长按帧数");
  }
  static void SevenPhaseDash(J pkg){
    var g=new SkillCanvas("七相一闪 · 冲刺");
    var m=g.Motion(4,new(){["jump"]=4});
    g.Data(g.Op("not",Has(g,VoidFlash)),m,"defaultMove");
    g.Data(g.Const(11,"快速冲刺结束时扣除"),m,"dashCostDelay");
    PhaseMark(g.Cue("dash","七相一闪 · 快速冲刺",0,false,"movement","移动"),"冲刺");
    Bind(pkg,"dash",g,11);
  }
  void SevenPhase(SkillCanvas root,BlueprintNode motion,CastData p){
    VoidInputs(root);
    var start=root.Query("startArg","start_energy","开局资源输入");
    var assigned=root.Op("gt",root.Query("hasStartArg","start_energy"),root.Const(0));
    var typed=root.Op("gt",root.Query("hasStartArg","start_serpents_subtlety"),root.Const(0));
    var initial=root.Choose(typed,root.Query("startArg","start_serpents_subtlety"),root.Get(VoidSS),"独立参数或资源初值");
    var init=root.Write(VoidSS,root.Choose(assigned,start,initial,"开局能量栏优先于角色参数"));
    var bonus=GiveStat(root,VoidC2,"atk%",root.Choose(AllTrue(root,Has(root,VoidFlash),InTime(root,VoidTwo)),root.Const(.7),root.Const(0)));
    var guard=AllTrue(root,Has(root,VoidFlash),root.Op("gt",VoidCount(root,true),root.Const(0)));
    var shield=GiveStat(root,"至源 · 受击减伤","taken%",root.Choose(guard,root.Const(-.8),root.Const(0)));
    root.Chain(root.Entry("开局资源与命座强化","init"),StancePoise(root,VoidFlash,70),StancePoise(root,VoidHold,80),init,bonus,shield);
    root.Observe("虚境裂隙",VoidCount(root,false));root.Observe("至源",VoidCount(root,true));
    var hurt=Watch(root,"struck","受到伤害后");
    var valid=AllTrue(root,guard,Property(root,hurt,"isSelf"),root.Op("gt",FieldNumber(root,hurt,"amount","实际扣除生命值"),root.Const(0)));
    root.Chain(hurt,root.Test(valid,"本次确实受到伤害"),Seq(root,VoidPop(root),SeverBlows(root,true)));
    var ev=Watch(root,"damage","冰元素伤害");
    var cryo=AllTrue(root,OwnSource(root,ev),Property(root,ev,"isEnemy"),root.N("eventElement","冰元素命中",n=>n.Element="cryo"),root.Op("not",Has(root,VoidOrb)));
    root.Chain(ev,root.Test(cryo,"本人造成冰元素伤害，每十五秒一次"),Status(root,VoidOrb,900),
      root.Cmd("skillParticle","生成四枚冰元素微粒",VoidOrb,4,configure:n=>n.Element="cryo"));
    var hold=VoidHoldTime(root);var held=root.Op("gt",hold,root.Const(0));
    var extra=root.Op("max",root.Const(0),root.Op("subtract",hold,root.Const(1)),"长按延长帧");
    void Pick(string key,int a,int b)=>root.Data(root.Choose(held,root.Op("add",root.Const(b),extra),root.Const(a),"长按或点按"),motion,key);
    Pick("length",p.Length,18);Pick("queue",p.Queue,15);
    foreach(var (key,t) in p.Frames)Pick("after_"+key,t,key=="swap"?15:18);
    root.Data(root.Choose(held,root.Const(480),root.Const(0),"点按在状态结束时冷却"),motion,"cooldown");
    root.Data(root.Choose(held,root.Op("add",extra,root.Const(18)),root.Const(0)),motion,"cooldownDelay");
    root.Wire(root.Entry("换人","swap"),VoidEnd(root));
    var g=root.Cue("flash",Title(1),0,false,"start","战技形态");
    BlueprintNode Gain()=>g.Change(VoidSS,g.Choose(Is(g,VoidC2),g.Const(55),g.Const(45),"二命额外获得十点"));
    var cost=g.Change(VoidSS,g.Const(-1.4,"每 0.2 秒消耗 1.4 点"));
    var drain=Steps(g,g.Test(AllTrue(g,Has(g,VoidFlash),g.Op("not",Is(g,VoidPause))),"加持期间且没有暂停"),
      cost,If(g,g.Op("not",Is(g,VoidSS)),"蛇之狡谋耗尽",VoidEnd(g)));
    var pulse=PulseTask(g,"蛇之狡谋持续消耗",12,12,63,drain);
    var tap=g.Timer(19,"进入七相一闪",Steps(g,Status(g,VoidFlash,754),VoidLock(g,754),Gain(),pulse,g.Timer(754,"本次七相一闪达到时限",VoidEnd(g),"recast")),"independentCharacter");
    var duration=VoidHoldTime(g);
    var state=HaltStatus(g,VoidHold,1);
    g.Data(g.Op("max",g.Const(0),g.Op("subtract",duration,g.Const(1))),state,"duration");
    var gather=g.Timer(18,"长按恢复资源并吸收裂隙",Steps(g,Gain(),g.Add(VoidGather,1)),"independentCharacter");
    If(g,g.Op("gt",duration,g.Const(0)),"长按吸收或点按变身",Steps(g,state,gather),tap);
  }
}
