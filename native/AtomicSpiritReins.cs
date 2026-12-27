namespace Rotation;

sealed partial class AtomicActors {
  const string SpiritFall="灵缰追影 · 下落窗口",SpiritEnd="灵缰追影 · 降落帧",SpiritStart="灵缰追影 · 起手帧",
    SpiritStop="灵缰追影 · 降落次数",SpiritClock="灵缰追影 · 夜魂消耗",SpiritOrb="本轮追影弹已产球",SpiritAir="起手时已处于夜魂加持",
    SpiritAim="追影弹 · 装填中",SpiritForce="提前击发次数",SpiritLead="多重瞄准 · 前摇",SpiritNow="多重瞄准 · 蓄力帧",
    SpiritCount="多重瞄准 · 已装填",SpiritLoad="多重瞄准 · 瞬发",SpiritFast="枪弹速装",SpiritIcd="枪弹速装 · 触发间隔",
    SpiritFlare="多重瞄准 · 已引爆";
  static readonly Dictionary<string,int> SpiritLand=new(){["attack"]=38,["aim"]=38,["low_plunge"]=2,["burst"]=39,["walk"]=38,["swap"]=37};
  static void SpiritVars(SkillCanvas g){
    FlagInputs(g,SpiritOrb,SpiritAim);
    foreach(var key in new[]{SpiritEnd,SpiritForce,SpiritStop})g.Resource(key,9999999);
  }
  static BlueprintNode SpendReins(SkillCanvas g,double value)=>Steps(g,g.Test(Night(g),"加持中"),
    g.Cmd("skillNightSpend","消耗夜魂值",fallback:value),g.Test(g.Op("lt",g.Query("nightPoints"),g.Const(.001)),"夜魂值耗尽"),g.Add(SpiritStop,1));
  static void SpiritDash(J pkg){
    var g=new SkillCanvas("灵缰追影 · 冲刺");
    var m=g.Motion(1,new());g.Data(g.Op("not",Night(g)),m,"defaultMove");
    SpiritRecovery(g,m,"dash",22,22,new(),new(){["jump"]=3},22,1);
    g.Wire(g.Entry("飞行中冲刺","begin"),SpendReins(g,13.3));
    Bind(pkg,"dash",g,22);FlightRise(pkg,true);
  }
  // A flight may end during the current action. Only the branch that started
  // airborne switches to landing recovery. Grounded actions retain their timing.
  static void SpiritRecovery(SkillCanvas g,BlueprintNode m,string action,int length,int queue,Dictionary<string,int> ground,
    Dictionary<string,int> air,int airLength,int airQueue,Func<string,BlueprintNode> grounded=null,Func<string,BlueprintNode> flying=null){
    SpiritVars(g);
    g.Resource(SpiritStart,9999999,0,false,true);g.Resource(SpiritAir,1,0,false,true);
    var night=Night(g);bool toggle=action=="skill";
    var entering=toggle?g.Op("not",night):night;
    var init=g.Entry("保存起手状态","begin");
    g.Chain(init,g.Write(SpiritStart,g.Clock("frame")),g.Write(SpiritAir,g.Choose(entering,g.Const(1),g.Const(0))));
    var decision=Is(g,SpiritAir);
    BlueprintNode Ground(string k)=>grounded?.Invoke(k)??g.Const(k=="length"?length:k=="queue"?queue:ground.GetValueOrDefault(k,length));
    BlueprintNode Flight(string k)=>flying?.Invoke(k)??g.Const(k=="length"?airLength:k=="queue"?airQueue:air.GetValueOrDefault(k,airLength));
    foreach(string k in new[]{"length","queue"})g.Data(g.Choose(entering,Flight(k),Ground(k),"空中或地面"),m,k);
    m.Timing.LiveCancel=true;g.Data(decision,m,"waitPastEnd");
    var elapsed=g.Op("max",g.Const(0),g.Op("subtract",g.Get(SpiritEnd),g.Get(SpiritStart)),"本次动作至退出加持的帧数");
    foreach(string k in ground.Keys.Union(air.Keys).Union(SpiritLand.Keys).Union(["dash","skill","jump","charge"])){
      m.Timing.Cancel[k]=ground.GetValueOrDefault(k,length);
      var fall=g.Op("add",elapsed,g.Const(SpiritLand.GetValueOrDefault(k,40)+(action=="aim"?29:0)),"降落衔接");
      g.Data(g.Choose(decision,g.Choose(night,Flight(k),fall,"飞行或中途降落"),Ground(k)),m,"after_"+k);
    }
  }
  static BlueprintNode SpiritWindup(SkillCanvas g){
    var f=new AtomicEffects(g);
    var state=f.Actor("motionState");
    return g.Choose(g.Op("or",g.Op("eq",state,f.StateMenu("normal")),g.Op("eq",state,f.StateMenu("aim"))),
      g.Const(0),g.Const(5),"普攻或瞄准后不加前摇");
  }
  static BlueprintNode SpiritNormal(SkillCanvas root,StepData p){
    var m=root.Motion(p.Queue,new(p.Frames));
    const string key="迷羽流击 · 前摇";
    root.Resource(key,5,0,false,true);
    var windup=SpiritWindup(root);
    root.Wire(root.Entry("地面普攻前摇","begin"),root.Write(key,windup));
    BlueprintNode Ground(string k){
      if(k is "length" or "queue")return root.Op("add",root.Const((k=="length"?p.Length:p.Queue)-5),windup);
      return root.Op("add",AdjustNormalTime(root,root.Const(p.Frames.GetValueOrDefault(k,p.Length)-5)),root.Get(key));
    }
    Dictionary<string,int> air=new(){["attack"]=34,["skill"]=31,["burst"]=11,["dash"]=11};
    BlueprintNode Fly(string k)=>k is "length" or "queue"?root.Const(k=="length"?39:1):AdjustNormalTime(root,root.Const(air.GetValueOrDefault(k,39)));
    SpiritRecovery(root,m,"normal",p.Length,p.Queue,p.Frames,air,39,1,Ground,Fly);
    var on=Night(root);
    root.Data(root.Choose(on,root.Const(1),root.Const(0)),m,"nextNormal");
    root.Data(root.Choose(on,root.Const(5),root.Const(12)),m,"supportA");
    root.Data(root.Choose(on,root.Const(0),root.Const(5)),m,"supportB");
    return m;
  }
  void SpiritTap(SkillCanvas g,HitData h,BlueprintNode normal){
    var tap=h with{Element="anemo",Travel=false,Delay=0,Snapshot=0,Nightsoul=true,Shape="fan",Width=8,
      Y=-3,Angle=120,Kind="none",ICD="pair",IcdTag="ChascaTap",IcdGroup="Default"};
    var launch=ActionHit(g,"多重瞄准 · 点按",tap,"normal","点按",rate:TalentBy(g,1,2,"战技等级 · 点按倍率"));
    var timer=g.Timer(11,"点按命中前确认夜魂加持",If(g,Night(g),"夜魂未耗尽",launch),"independentCharacter");
    g.Data(g.Choose(new AtomicEffects(g).Actor("normalState"),g.Const(11),g.Const(18),"连续点按无前摇"),timer,"delay");
    If(g,Night(g),"夜魂加持 · 改为多重瞄准",timer,normal);
  }
  void SpiritSkill(SkillCanvas root,BlueprintNode m,CastData p){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,"夜魂加持",70,Night(root)));
    m.Timing.CooldownDelay=0;root.Data(root.Const(0),m,"cooldown");
    SpiritRecovery(root,m,"skill",40,2,SpiritLand,new(p.Frames){["jump"]=6},p.Length,p.Queue);
    var idle=new AtomicEffects(root);
    var wait=root.Choose(root.Op("eq",idle.Actor("motionState"),idle.StateMenu("idle")),root.Const(37),root.Const(0),"空闲时计入坠落");
    var closing=Steps(root,root.Write(SpiritEnd,root.Clock("frame")),root.Cmd("skillNightEnd","退出夜魂加持"),
      root.Cmd("skillNightClear","清空夜魂值"),root.Cmd("skillUseCD","开始战技冷却","skill",390),
      root.Cmd("skillSetNormal","重置普通攻击",fallback:1),HaltStatus(root,SpiritFall,26),
      root.Cmd("skillSwapWait","解除换人限制",value:wait,configure:n=>n.Shared=true));
    var partial=If(root,Is(root,SpiritAim),"已有装填",root.Add(SpiritForce,1));
    root.Chain(root.Entry("退出夜魂加持","change",variable:SpiritStop),root.Test(Night(root)),ChainParts(root,closing,partial,StopSample(root,SpiritClock)));
    root.Observe("夜魂值",root.Query("nightPoints"));
    var g=root.Cue("ride",Title(1),0,false,"source","灵缰追影");
    var hit=ActionHit(g,Title(1),p.Hits[0],"skill","灵缰追影");
    var tick=Slot(g,SpiritClock,PulseTask(g,"每六帧消耗 0.8 点",6,6,100,SpendReins(g,.8)));
    var enter=Steps(g,hit,g.Set(SpiritOrb,0),g.Cmd("skillSetNormal","从第一段开始",fallback:1),
      g.Cmd("skillNightLimit","夜魂值上限",fallback:80),g.Cmd("skillNightBegin","进入夜魂加持",fallback:80),AirWait(g,1200),tick);
    If(g,Night(g),"再次施放时落地",g.Add(SpiritStop,1),enter);
  }
}
