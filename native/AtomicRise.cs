namespace Rotation;

sealed partial class AtomicActors {
  const string FlightStart="抬升 · 起始帧",FlightEnd="空天疾护 · 降落帧";
  static void FlightRise(J pkg,bool spirit){
    var g=new SkillCanvas("夜魂加持 · 抬升");
    var end=spirit?SpiritEnd:FlightEnd;
    var stop=spirit?SpiritStop:CareStop;
    g.Resource(FlightStart,9999999,0,false,true);g.Resource(end,9999999);g.Resource(stop,spirit?9999999:999999);
    var requested=Param(g,"rise","抬升帧数","仅夜魂加持期间生效，1 至 120 帧，默认 15。",15);
    var duration=g.Op("min",g.Const(120),g.Op("max",g.Const(1),requested),"抬升时长");
    var mode=Param(g,"diagonal","抬升方向","0 垂直，1 斜上，2 视角朝上。地面时按普通跳跃。");
    var rate=g.Choose(g.Op("eq",mode,g.Const(1)),g.Const(27),
      g.Choose(g.Op("eq",mode,g.Const(2)),g.Const(7.75),g.Const(13)),"每秒额外消耗，不重复扣除悬浮开销");
    var m=g.Motion(1,new());
    g.Data(g.Op("not",Night(g)),m,"defaultMove");g.Data(duration,m,"length");
    m.Timing.LiveCancel=true;g.Data(g.Op("not",Night(g)),m,"waitPastEnd");
    var elapsed=g.Op("max",g.Const(0),g.Op("subtract",g.Get(end),g.Get(FlightStart)),"抬升至夜魂耗尽");
    Dictionary<string,int> land=spirit?SpiritLand:new(){["attack"]=43,["burst"]=42,["jump"]=43,["walk"]=41,["swap"]=42,["low_plunge"]=6};
    foreach(var k in land.Keys.Union(["skill","dash","aim","charge","jump"])){
      m.Timing.Cancel[k]=15;
      var fall=g.Op("add",elapsed,g.Const(land.GetValueOrDefault(k,spirit?40:44)));
      g.Data(g.Choose(Night(g),duration,fall,"抬升或中途坠落"),m,"after_"+k);
    }
    var spend=Steps(g,g.Test(Night(g),"仍处于夜魂加持"),
      g.Cmd("skillNightSpend","抬升消耗",value:Scale(g,rate,1.0/60)),
      g.Test(g.Op("lt",g.Query("nightPoints"),g.Const(.001)),"夜魂耗尽"),g.Add(stop,1));
    var clock=PulseTask(g,"抬升期间逐帧消耗",1,1,120,spend);
    g.Data(duration,clock,"count");
    g.Chain(g.Entry("开始抬升","begin"),g.Write(FlightStart,g.Clock("frame")),clock);
    Bind(pkg,"jump",g,15);
  }
}
