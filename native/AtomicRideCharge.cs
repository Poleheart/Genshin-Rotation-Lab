namespace Rotation;

// Predict the queue time from the primary target. Only the live sweep can
// deal damage. The facing and the phase origin survive segmented attacks.
sealed partial class AtomicActors {
  const string TurnPhase="上一段累计旋转帧",TurnLast="此敌人上次旋转命中帧",TurnSince="连续旋转起始帧",
    TurnStep="本段起始相位",TurnEnd="本段旋转截止相位",TurnFlag="重击连续输入",TurnSkip="首段扣除前摇",
    TurnHeading="首段旋转朝向",TurnClock="进入夜魂加持帧",TurnForce="本段强制终结",TurnFromDash="冲刺预输入重击";
  static void RideChargeVars(SkillCanvas g){
    SunVars(g);
    g.Resource(TurnHeading,540).Real=true;g.Resource(TurnPhase,1000);g.Resource(TurnSince,99999999);
    g.Resource(TurnStep,1000,0,false,true);g.Resource(TurnEnd,1000,0,false,true);
    g.Resource(TurnSkip,15,0,false,true);g.Resource(TurnForce,1,0,false,true);
  }
  static BlueprintNode FirstEnemy(SkillCanvas g){
    var p=g.N("sampleObject","当前主目标");Target(g,p,"primary");return p;
  }
  static BlueprintNode RideBearing(SkillCanvas g,BlueprintNode primary){
    var actor=new AtomicEffects(g);
    BlueprintNode Relative(string key)=>g.Op("subtract",Property(g,primary,key,"object"),actor.Actor(key),"主目标相对坐标 "+key);
    // Store a non-negative value even when the target is to the right.
    return g.Op("subtract",g.Const(360),g.Op("bearing",Relative("x"),Relative("y")),"首段朝向主目标");
  }
  static BlueprintNode TurnIntersection(SkillCanvas g,BlueprintNode target,BlueprintNode earliest,BlueprintNode origin){
    var actor=new AtomicEffects(g);
    BlueprintNode Relative(BlueprintNode point,string key)=>g.Op("subtract",Property(g,point,key,"object"),actor.Actor(key),"相对坐标 "+key);
    var sweep=g.N("orbitContact","从允许命中的第一帧开始检查圆周扫掠");
    g.Data(Relative(target,"x"),sweep,"a");g.Data(Relative(target,"y"),sweep,"b");
    g.Data(Property(g,target,"hitRadius","object"),sweep,"target");
    g.Data(g.Const(4,"转动半径"),sweep,"orbit");g.Data(g.Const(3,"碰撞半径"),sweep,"reach");
    g.Data(g.Const(1,"角速度按整度每帧取整"),sweep,"integerSpeed");
    g.Data(origin,sweep,"angle");g.Data(earliest,sweep,"start");
    foreach(var (key,value) in new[]{("q4",9),("q3",7),("q2",15),("q1",14)})g.Data(g.Const(value),sweep,key);
    return sweep;
  }
  static BlueprintNode PreviousContact(SkillCanvas g,BlueprintNode target){
    var n=g.N("property","上次命中此目标的相位",v=>{v.Text="enemyCount";v.Stat=TurnLast;});
    g.Wire(target,n,"object","object");return n;
  }
  static BlueprintNode TurnTail(SkillCanvas g,BlueprintNode end){
    var phase=g.Op("modulo",end,g.Const(45),"一圈 45 帧");
    var delta=g.Op("subtract",g.Const(10),phase);
    return g.Choose(g.Op("ge",phase,g.Const(35)),g.Op("add",delta,g.Const(45)),g.Op("max",delta,g.Const(0)),"等待终结斩可用角度");
  }
  static BlueprintNode TurnBuffer(SkillCanvas g){
    var p=new AtomicEffects(g);var state=p.Actor("motionState");
    BlueprintNode From(string key)=>g.Op("eq",state,p.StateMenu(key));
    var fast=new[]{"normal","charge","dash","burst"}.Select(From).Aggregate((a,b)=>g.Op("or",a,b));
    var skill=AllTrue(g,From("skill"),Has(g,SunReady));
    var shortWalk=g.Op("or",From("plunge"),AllTrue(g,skill,g.Op("gt",g.Query("status",SunReady),g.Const(45))));
    var skip=g.Choose(shortWalk,g.Const(13),g.Choose(g.Op("or",fast,skill),g.Const(15),g.Const(0)));
    var buffer=Param(g,"buffered","提前输入帧数","首段输入最多可减少 15 帧前摇，取决于上一动作。",15);
    var limited=g.Op("min",skip,g.Op("max",buffer,g.Const(0)),"可跳过的前摇帧");
    return g.Choose(AllTrue(g,From("dash"),Has(g,TurnFromDash)),g.Const(15),limited);
  }
  static BlueprintNode TimeUntilEmpty(SkillCanvas g){
    var elapsed=g.Op("subtract",g.Clock("frame"),g.Get(TurnClock));
    var partial=g.Op("modulo",elapsed,g.Const(6),"距上次消耗的帧数");
    var ticks=g.Op("ceil",g.Op("divide",g.Query("nightPoints"),g.Const(1.1)),null,"剩余重击消耗次数");
    return g.Op("add",g.Query("status",SunBurst),g.Op("subtract",Scale(g,ticks,6),partial),"剩余加持时间");
  }
  BlueprintNode SpinHit(SkillCanvas g,bool final){
    var h=Spell(1,final?4:3,"pyro",final?4:1,0,final?120:60,center:final?"owner":"current") with{
      Y=final?2:0,Halt=final?2.4:0,Factor=.01,Nightsoul=true,NoInfusion=true,Deployable=!final,
      ICD="pair",IcdTag="MavuikaFlamestrider",IcdGroup="Default"};
    var radius=final?g.Choose(Has(g,SunBurst),g.Const(4.5),g.Const(4)):null;
    return ActionHit(g,final?"驰轮车 · 重击终结":"驰轮车 · 重击循环",h,"charge","驰轮车重击",
      flat:SunFlat(g,3,.9),rate:TalentBy(g,1,final?4:3,final?"终结倍率":"循环倍率"),radius:radius,candidates:final?null:Members(g,"current"));
  }
  void SpinContacts(SkillCanvas g,string set){
    bool enemies=set=="enemies";
    var bodies=Iterate(g,Members(g,set),enemies?"检查当前在场的敌人":"检查可被技能选取的物件");
    var phase=g.Op("subtract",g.Clock("frame"),g.Get(TurnSince),"从首段起手算起的相位");
    var last=PreviousContact(g,bodies);
    var ready=g.Op("or",g.Op("eq",last,g.Const(0)),g.Op("ge",phase,g.Op("add",last,g.Const(42))),"同一目标相隔至少 42 帧");
    var at=TurnIntersection(g,bodies,phase,g.Get(TurnHeading));
    var contact=AllTrue(g,Property(g,bodies,"alive","object"),ready,g.Op("eq",at,phase,"此帧实际扫过"));
    var save=g.Cmd("skillEnemyCount","接触后记录本次相位",TurnLast,value:phase);Target(g,save,"current");
    g.Wire(bodies,If(g,contact,"在场、相交且间隔足够",Steps(g,save,SpinHit(g,false))),"in","each");
  }
  static BlueprintNode ResetContacts(SkillCanvas g,string set){
    var clear=g.Cmd("skillEnemyCount","首次旋转清除上轮记录",TurnLast,0);
    Target(g,clear,set);
    return clear;
  }
  static BlueprintNode SpinClock(SkillCanvas g){
    var actor=new AtomicEffects(g);
    var active=AllTrue(g,HasFront(g),Mounted(g),Has(g,TurnFlag),g.Op("eq",actor.Actor("motionState"),actor.StateMenu("charge")));
    var check=If(g,active,"本次旋转仍有效",Seq(g,g.Invoke("collisions"),g.Invoke("cores")));
    var first=g.Op("max",g.Const(1),g.Op("subtract",g.Const(35),g.Op("add",g.Get(TurnStep),g.Get(TurnSkip))),"首圈相位 35 开始扫掠");
    var len=g.Op("subtract",g.Op("subtract",g.Get(TurnEnd),g.Get(TurnStep)),g.Get(TurnSkip));
    var cycle=Slot(g,"驰轮车逐帧碰撞",PulseTask(g,"按实时位置逐帧检查",1,1,420,check));
    g.Data(first,cycle,"first");
    g.Data(g.Op("add",g.Op("subtract",len,first),g.Const(1)),cycle,"count");
    g.Data(g.Op("eq",g.Const(1),g.Const(1),"动作结束停止检测"),cycle,"cast");
    return If(g,g.Op("ge",len,first),"本段到达碰撞窗口",cycle);
  }
  void SpinFinal(SkillCanvas g){
    var p=new AtomicEffects(g);
    var allowed=AllTrue(g,Is(g,SunBike),HasFront(g),g.Op("eq",p.Actor("motionState"),p.StateMenu("charge")));
    var ending=Steps(g,g.Set(TurnPhase,0),Status(g,TurnFlag,0));
    var action=Seq(g,SpinHit(g,true),ending);
    var finish=If(g,allowed,"仍在当前重击动作内",action);
    var timer=g.Timer(45,"终结斩命中",finish,"character");
    var len=g.Op("subtract",g.Op("subtract",g.Get(TurnEnd),g.Get(TurnStep)),g.Get(TurnSkip));
    var triggered=Is(g,TurnForce);
    var impact=g.Op("add",g.Choose(triggered,g.Const(45),g.Const(46)),len);
    g.Data(impact,timer,"delay");
  }

  void RideCharge(J pkg,StepData step){
    var g=new SkillCanvas("驰轮车 · 连续重击与终结斩");
    RideChargeVars(g);pkg["actor"]["stamina"]=step.Cost;
    var mode=Mounted(g);
    var actor=new AtomicEffects(g);
    var segment=AllTrue(g,Has(g,TurnFlag),g.Op("eq",actor.Actor("motionState"),actor.StateMenu("charge")));
    var prev=g.Choose(segment,g.Get(TurnPhase),g.Const(0),"首段从零开始");
    var skip=g.Choose(segment,g.Const(0),TurnBuffer(g),"仅首段允许预输入");
    var final=g.Op("eq",Param(g,"final","直接终结","1 直接进入终结斩，0 等待主目标下一次命中。"),g.Const(1));
    var hold=Param(g,"hold","维持旋转帧数","连续重击从第二段起，可指定本段保持的帧数，最多一圈。");
    var partial=AllTrue(g,segment,g.Op("gt",hold,g.Const(0)));
    var primary=FirstEnemy(g);
    var last=PreviousContact(g,primary);
    var after=g.Choose(g.Op("gt",last,g.Const(0)),g.Op("add",last,g.Const(42)),g.Const(35));
    var first=g.Choose(segment,g.Op("max",g.Op("add",prev,g.Const(1)),after),g.Const(35));
    var heading=RideBearing(g,primary);
    var hit=TurnIntersection(g,primary,first,g.Choose(segment,g.Get(TurnHeading),heading));
    var target=g.Choose(g.Op("lt",hit,g.Const(0)),g.Op("add",prev,g.Const(17)),hit,"无可达目标时使用最短动作");
    var limit=g.Op("min",g.Const(375),g.Op("add",prev,TimeUntilEmpty(g)),"旋转时间上限");
    var end=g.Op("min",limit,g.Choose(partial,g.Op("add",prev,g.Op("min",hold,g.Const(45))),target));
    var force=g.Op("ge",end,limit,"耗尽夜魂或达到最长旋转时间");
    var auto=g.Op("add",end,TurnTail(g,end),"转至终结斩角度");
    var direct=g.Choose(segment,g.Op("add",prev,TurnTail(g,prev)),g.Const(50),"指定终结斩起始帧");
    var spin=g.Op("subtract",end,g.Op("add",prev,skip));
    var net=g.Choose(final,g.Op("subtract",direct,prev),g.Op("subtract",auto,g.Op("add",prev,skip)));
    var fin=g.Op("or",final,force);
    var queue=g.Choose(fin,g.Op("add",net,g.Const(45)),spin,"松开或再次输入时机");
    var timing=new Dictionary<string,int>(step.Frames);
    foreach(string key in new[]{"charge","skill","burst","jump","dash","swap"})timing.TryAdd(key,step.Length);
    var motion=g.Motion(step.Queue,timing);
    motion.Timing.ChargeMode="free";
    g.Data(g.Choose(mode,g.Const(0),g.Const(step.Cost)),motion,"stamina");
    g.Data(AllTrue(g,mode,segment),motion,"segmented");
    void Pick(string key,BlueprintNode value,int ordinary)=>g.Data(g.Choose(mode,value,g.Const(ordinary)),motion,key);
    Pick("length",g.Op("add",net,g.Const(74)),step.Length);Pick("queue",queue,step.Queue);
    foreach(var (key,baseFrames) in timing){
      var frame=key switch{
        "walk"=>g.Op("add",net,g.Const(73)),
        "attack"=>g.Op("add",net,g.Const(74)),
        "charge"=>g.Choose(fin,g.Op("add",net,g.Const(74)),spin),
        _=>queue
      };
      Pick("after_"+key,frame,baseFrames);
    }
    SpinContacts(g.Group("collisions","旋转扫掠 · 逐个目标"),"enemies");
    SpinContacts(g.Group("cores","旋转扫掠 · 场上受击体"),"enemyGadgets");
    SpinFinal(g.Group("final","终结斩与动作清理"));
    var basic=g.Group("charge0","双手剑重击");
    ActionHit(basic,"普通重击",step.Hits[0],"charge","重击");
    var prepare=Steps(g,g.Write(TurnStep,prev),g.Write(TurnSkip,skip),g.Write(TurnForce,g.Choose(fin,g.Const(1),g.Const(0))),
      g.Write(TurnEnd,g.Choose(final,g.Op("add",direct,skip),auto)));
    var marker=If(g,g.Op("not",segment),"首次旋转记录朝向和起始帧",
      Steps(g,g.Write(TurnSince,g.Op("subtract",g.Clock("frame"),skip)),g.Write(TurnHeading,heading),
        ResetContacts(g,"enemies"),ResetContacts(g,"enemyGadgets")));
    var active=Steps(g,g.Write(TurnPhase,g.Choose(final,g.Const(0),end)),Status(g,TurnFlag,420));
    var begin=ChainParts(g,prepare,marker,active,SpinClock(g),g.Invoke("final"));
    g.Wire(g.Entry("重击起手","begin"),If(g,mode,"驰轮车或双手剑",begin,g.Invoke("charge0")));
    Install(pkg,"charge",g,step);
  }
}
