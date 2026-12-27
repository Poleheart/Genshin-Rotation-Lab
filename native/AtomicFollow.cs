namespace Rotation;

sealed partial class AtomicActors {
  // Start from the next state on the change event. Once running, sample the
  // current state on each tick. Hitting an enemy is not a prerequisite.
  // Native follow-ups check the live status before the frame's expiry
  // sweep. At that point its remaining duration can already read zero.
  static void FollowNormals(SkillCanvas g,string window,string delayKey,string wave,string gate,int interval=60,bool onActive=false){
    var p=new AtomicEffects(g);
    var motion=Watch(g,"animation","前台角色的动作状态变化");
    var normal=p.StateIs(motion,"nextState","normal");
    var delay=Property(g,motion,delayKey,"source");
    var elapsed=p.ActiveStat("motionFrames","当前动作已经过帧");
    var first=g.Op("eq",p.ActiveStat("normalCursor","当前连段计数"),g.Const(1),"普攻第一段");
    var early=g.Op("lt",elapsed,p.ActiveStat(delayKey,"当前协同延迟"),"尚在协同前摇内");
    var ready=g.Op("not",g.Op("and",first,early),null,"允许继续协同");
    var repeat=g.Op("eq",p.ActiveStat("supportOnce","前台本动作只触发一次协同"),g.Const(0),"允许在同一动作内再次协同");
    var sustain=AllTrue(g,Has(g,window),g.Op("eq",p.ActiveStat("motionState","前台动作状态"),p.StateMenu("normal"),"前台仍在普通攻击"),repeat);
    var cancel=g.N("skillStopCycle","中断本轮协同计时");
    var check=If(g,g.Op("and",sustain,ready),"继续协同",g.Invoke(wave),cancel);
    var timer=PulseTask(g,"普攻持续时每秒协同",interval,interval,36000,check);
    Target(g,timer,onActive?"active":"self","clock");
    g.Wire(timer,cancel,"slot","ref");
    var allowed=Has(g,window);
    if(gate!=null)allowed=g.Op("and",allowed,g.Op("not",Has(g,gate)),"持续且已过协同间隔");
    var begin=Steps(g,g.Test(allowed),g.Invoke(wave),timer);
    var later=g.Timer(1,"等待本次普攻的协同前摇",begin,"independent");
    g.Data(delay,later,"delay");
    g.Chain(motion,g.Test(normal,"进入普通攻击"),If(g,g.Op("gt",delay,g.Const(0)),"有协同前摇",later,begin));
  }
}
