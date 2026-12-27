namespace Rotation;

sealed partial class AtomicActors {
  const string RideJump="驰轮车腾跃";
  void RideMovement(J pkg){
    var g=new SkillCanvas("驰轮车 · 冲刺");
    SunVars(g);
    var motion=g.Motion(6,new(){["attack"]=18,["charge"]=20,["skill"]=20,["burst"]=20,["jump"]=6,["swap"]=6});
    g.Data(g.Op("not",Mounted(g)),motion,"defaultMove");g.Data(g.Const(0),motion,"stamina");
    var collision=g.Op("not",g.Op("eq",Param(g,"collision","冲刺碰撞","0 关闭冲刺碰撞，1 开启。",1),g.Const(0)));
    var input=Param(g,"travel","冲刺碰撞帧","6 至 24 帧。关闭碰撞时按 2 帧衔接。",6);
    var at=g.Choose(collision,g.Op("max",g.Const(6),g.Op("min",g.Const(24),input)),g.Const(2));
    g.Data(at,motion,"queue");g.Data(at,motion,"after_jump");g.Data(at,motion,"after_swap");
    g.Data(g.Op("max",g.Const(18),at),motion,"after_attack");
    var window=g.Op("max",g.Const(20),at);
    foreach(var key in new[]{"skill","burst"})g.Data(window,motion,"after_"+key);
    g.Resource(TurnSince,99999999);
    var elapsed=g.Op("subtract",g.Op("subtract",g.Clock("frame"),g.Get(TurnSince)),g.Const(79));
    var locked=AllTrue(g,Has(g,TurnFlag),g.Op("ge",elapsed,g.Const(0)),g.Op("lt",g.Op("modulo",elapsed,g.Const(45)),g.Const(9)));
    var early=AllTrue(g,g.Op("gt",Param(g,"charge_cancel","冲刺提前衔接重击","1 允许用冲刺中断旋转后立即接重击。"),g.Const(0)),g.Op("not",locked));
    g.Data(g.Choose(early,at,window),motion,"after_charge");
    var h=Spell(1,2,"pyro",1.2,0,75) with{Y=1,Nightsoul=true,Deployable=true,ICD="pair",IcdTag="MavuikaFlamestrider",IcdGroup="Default"};
    var hit=ActionHit(g,"驰轮车 · 冲刺碰撞",h,"untyped","冲刺",rate:TalentBy(g,1,2,"战技等级 · 冲刺碰撞倍率"));
    var timer=g.Timer(6,"冲刺移动后检测碰撞",hit,"independentCharacter");g.Data(at,timer,"delay");
    g.Wire(g.Entry("开始冲刺","begin"),ChainParts(g,If(g,early,"进入重击取消",HaltStatus(g,TurnFromDash,24)),If(g,collision,"允许碰撞",timer),SunDrainBy(g,g.Const(10))));
    Bind(pkg,"dash",g,24);

    var jump=new SkillCanvas("驰轮车 · 行走后腾跃");
    SunVars(jump);
    var actor=new AtomicEffects(jump);
    var walking=jump.Op("eq",actor.Actor("motionState"),actor.StateMenu("walk"),"当前为行走状态");
    var enabled=AllTrue(jump,Mounted(jump),walking,jump.Op("not",actor.Actor("jumpAssist")));
    var arc=jump.Motion(16,new(){["low_plunge"]=16});
    jump.Data(jump.Op("not",enabled),arc,"defaultMove");
    jump.Chain(jump.Entry("开启低空下落窗口","begin"),HaltStatus(jump,RideJump,41));
    Bind(pkg,"jump",jump,42);
  }
  void RidePlunge(J pkg,string slot,StepData step,bool high){
    var g=new SkillCanvas("驰轮车 · "+ActorLibrary.SlotName(slot));
    SunVars(g);
    var after=new Dictionary<string,int>{{"attack",60},{"charge",60},{"skill",41},{"burst",61},{"dash",41},{"jump",76},{"swap",75}};
    if(high)foreach(var key in after.Keys.ToArray())after[key]+=key=="dash"?4:3;
    var riding=high?Mounted(g):Night(g);
    var motion=FormMotion(g,riding,new(step.Length,step.Queue,step.Frames),new(high?80:77,high?45:41,after));
    motion.Timing.RequireAir=true;
    if(!high)g.Data(Has(g,RideJump),motion,"airPass");
    var check=g.Cue("collision","下落期间",0,false,"fall","下落期间");
    var pass=check.Op("gt",Param(check,"collision","下落期间碰撞","1 允许常态下落时追加碰撞。"),check.Const(0));
    var physical=check.Op("not",high?Mounted(check):Night(check));
    If(check,AllTrue(check,pass,physical),"仅常规下落碰撞",ActionHit(check,"下落期间伤害",step.Hits[0],"plunge","下落期间"));
    var land=g.Cue("impact","坠地冲击",0,false,"land","坠地冲击");
    var ordinary=ActionHit(land,ActorLibrary.SlotName(slot)+" · 坠地冲击",step.Hits[^1],"plunge","下落攻击");
    int mark=high?41:37;
    var h=Spell(1,5,"pyro",5,mark,150,snapshot:mark) with{Y=1,Factor=.1,Nightsoul=true,ICD="pair",IcdTag="MavuikaFlamestrider",IcdGroup="Default"};
    var strike=ActionHit(land,"驰轮车 · 坠地冲击",h,"plunge","下落攻击",rate:TalentBy(land,1,5,"战技等级 · 驰轮车下落倍率"));
    If(land,high?Mounted(land):Night(land),"夜魂加持时的下落攻击",strike,ordinary);
    Install(pkg,slot,g,step);
  }
}
