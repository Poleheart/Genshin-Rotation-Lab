namespace Rotation;

// The pool is also read by weapons and artifacts. Only the surf-specific
// counters live on this character. Consuming the last point requests the
// same exit as a swap or a second press of the skill.
sealed partial class AtomicActors {
  const string SurfMomentum="浪势充能",Prey="猎物标记",WaveCD="浪势充能间隔",Surf="踏鲨破浪 · 可以标记",
    SurfClock="踏鲨破浪 · 夜魂消耗",SurfExit="结束踏鲨破浪",Puffer="已产生的豚豚球",Renew="豚豚球 · 逐步回复",
    SurfOrb="鲨鲨撕咬 · 已产球",BiteCD="鲨鲨撕咬间隔",FirstBite="本次夜魂已强化巨浪",Storm="逐浪心得",
    SharkA1="耐热型淡水豚豚",SharkC1="首次巨浪强化",SharkC2="获得额外浪势",SharkC4="豚豚球回复能量",SharkC6="连续巨浪强化";
  static BlueprintNode Night(SkillCanvas g)=>g.Op("gt",g.Query("nightActive"),g.Const(0),"处于夜魂加持");
  static BlueprintNode BiteLock(SkillCanvas g,int frames)=>g.Cmd("skillActionLock",frames>0?"鲨鲨撕咬 · 间隔 1.8 秒":"解除撕咬限制",BiteCD,
    configure:n=>{n.Duration=frames;n.HitTag="attack";n.Hitlag=true;n.WaitRecovery=true;});
  static void SurfVars(SkillCanvas g){
    g.Resource(SurfMomentum,3);g.Resource(Puffer,2);g.Resource(FirstBite,1);g.Resource(SurfOrb,1);
    g.Resource(SharkC2,1);
  }
  static BlueprintNode SurfSpend(SkillCanvas g,BlueprintNode points){
    var empty=g.Op("le",g.Query("nightPoints"),g.Const(.00001),"夜魂值耗尽");
    return Steps(g,g.Cmd("skillNightSpend","消耗夜魂值",value:points),If(g,empty,"结束夜魂加持",g.Add(SurfExit,1)));
  }
  static void SurfMove(J pkg,bool jump){
    var g=new SkillCanvas(jump?"踏鲨破浪 · 跳跃":"踏鲨破浪 · 冲刺");
    g.Resource(SurfExit,999999);
    var m=jump
      ?g.Motion(4,new(){["attack"]=4,["burst"]=50,["dash"]=49,["jump"]=50,["walk"]=47,["swap"]=48})
      :g.Motion(1,new(){["attack"]=3,["skill"]=2,["burst"]=4,["jump"]=2,["walk"]=3,["swap"]=1});
    var mode=Night(g);
    g.Data(g.Op("not",mode),m,"defaultMove");
    if(!jump){
      g.Data(g.Const(0,"夜魂状态不消耗体力"),m,"stamina");
      g.Data(mode,m,"ignoreDashCD");
    }
    var cost=jump?g.Choose(g.Op("gt",g.Query("priorAction","dash"),g.Const(0)),g.Const(14),g.Const(2),"冲刺起跳或普通跳跃"):g.Const(10);
    g.Chain(g.Entry("开始移动","begin"),g.Test(mode,"夜魂加持中"),SurfSpend(g,cost));
    Bind(pkg,jump?"jump":"dash",g,jump?54:24);
  }
  static void SurfSkillMotion(SkillCanvas g){
    var surf=Night(g);
    var api=new AtomicEffects(g);
    var walk=g.Op("eq",api.Actor("motionState"),api.StateMenu("walk"),"接行走");
    var m=g.Motion(5,new(){["attack"]=5,["burst"]=6,["dash"]=15,["jump"]=18,["walk"]=19,["swap"]=65});
    void Pick(string socket,int normal,int exit,bool early=false){
      var begin=early?g.Choose(walk,g.Const(2),g.Const(normal),"行走时提前衔接"):g.Const(normal);
      g.Data(g.Choose(surf,g.Const(exit),begin,"结束或开始踏鲨破浪"),m,socket);
    }
    Pick("length",69,17);Pick("queue",5,4,true);Pick("after_attack",5,7);Pick("after_burst",6,4);
    Pick("after_dash",15,13);Pick("after_jump",18,12);Pick("after_walk",19,12,true);Pick("after_swap",65,11);
  }
  void Surfshark(J pkg){
    SurfMove(pkg,false);SurfMove(pkg,true);
    var root=new SkillCanvas(Title(1));
    SurfVars(root);
    root.Resource(SurfExit,999999);root.Resource(Surf,1);
    SurfSkillMotion(root);
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,"夜魂加持",85,Night(root)));
    var leave=root.Group("leave","结束夜魂、解除普攻限制与开始冷却");
    leave.Chain(leave.Test(Night(leave),"仍在踏鲨破浪中"),
      leave.Cmd("skillNightEnd","退出夜魂加持"),leave.Cmd("skillUseCD","开始元素战技冷却","skill",360),
      BiteLock(leave,0),leave.Set(SurfMomentum,0),leave.Set(Surf,0));
    root.Wire(root.Entry("退至后台","swap"),root.Invoke("leave"));
    root.Wire(root.Entry("夜魂值用尽","change",variable:SurfExit),root.Invoke("leave"));
    var g=root.Cue("ride","踏鲨破浪 · 施放或再按",0,true,"ride","夜魂加持");
    var spend=Steps(g,g.Set(Surf,1),SurfSpend(g,g.Const(1)));
    var stop=Slot(g,SurfClock,g.N("skillStopCycle","停止消耗夜魂"));
    var charge=If(g,Night(g),"仍在夜魂加持中",spend,stop);
    var cycle=Slot(g,SurfClock,PulseTask(g,"每 6 帧消耗 1 点夜魂值",6,6,36000,charge,true));
    var initial=g.Choose(Is(g,SharkC2),g.Const(2),g.Const(0),"二命 · 初始浪势充能");
    var enter=Steps(g,g.Cmd("skillNightLimit","设定夜魂值上限",fallback:60),g.Cmd("skillNightBegin","进入夜魂加持",fallback:60),
      g.Set(SurfOrb,0),g.Set(Puffer,0),g.Set(FirstBite,0),g.Write(SurfMomentum,initial),cycle);
    If(g,Night(g),"再次按下时退出",g.Invoke("leave"),g.Timer(2,"进入冲浪状态",enter,"character"));
    SurfContact(root);
    Bind(pkg,"skill",root,69);
    SharkTalents(pkg);SharkBurst(pkg);
  }
  void SurfContact(SkillCanvas g){
    var fields=new AtomicEffects(g);
    var state=fields.Actor("motionState");
    BlueprintNode Moving(string k)=>g.Op("eq",state,fields.StateMenu(k));
    var move=g.Op("or",Moving("walk"),g.Op("or",Moving("dash"),Moving("jump")),"行走、冲刺或跳跃");
    var filter=g.N("filterSet","接触且能获得浪势的敌人",n=>{
      n.Element="any";n.Text="player";n.Status="stable";n.Overlap=true;n.WithoutStatus=WaveCD;
    });
    var area=g.N("skillRange","鲨鲨冲浪板 · 接触范围",n=>{n.Text="box";n.BoxW=0;n.BoxL=1;n.OffsetY=.9;n.Num=0;});
    Target(g,filter,"enemies","input");g.Wire(area,filter,"area","area");
    var count=g.N("summarize","可获取浪势的目标数",n=>n.Text="count");
    g.Wire(filter,count,"objects","objects");
    var h=Spell(1,0,"physical",0,0,0,4,kind:"spear") with{Rate=[],Shape="box",Length=1,Y=.9,Factor=.01,Defense=true,Deployable=true};
    var hit=ActionHit(g,"踏鲨破浪 · 接触",h,"untyped","踏鲨破浪",rate:g.Const(0));
    var cooldown=MarkFor(g,WaveCD,42);cooldown.Hitlag=false;
    g.Respond(hit,"contact",Steps(g,g.Test(g.Op("not",TargetMark(g,WaveCD)),"每名敌人每 0.7 秒一次"),
      MarkFor(g,Prey,600),cooldown,GainWave(g)));
    g.Chain(Watch(g,"tick","每帧检查冲浪接触"),g.Test(Is(g,Surf),"已开始移动采样"),
      g.Test(HasFront(g),"角色在场"),g.Test(move,"移动中"),g.Test(g.Op("gt",count,g.Const(0)),"接触敌人"),hit);
  }
  static BlueprintNode GainWave(SkillCanvas g)=>g.Write(SurfMomentum,g.Op("min",g.Const(3),g.Op("add",g.Get(SurfMomentum),g.Const(1)),"浪势充能至多三层"));
}
