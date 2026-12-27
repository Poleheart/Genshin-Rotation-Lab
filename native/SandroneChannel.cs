namespace Rotation;

static partial class SandroneBlueprint {
 // Measure forward from the player to the near surface of a target.
 // Resolve range at emission, including for a delayed C6 hit.
 internal const double ShotWidth=3,ShotOffsetY=0;
 // Sweep and C6 use the decoding estimate pending separate measurements.
 internal const double BeamLength=20,SweepLength=20,OverdriveLength=14,ClusterLength=20;
 internal static double ShotLength(bool beam,bool overdrive=false)=>beam?BeamLength:overdrive?OverdriveLength:SweepLength;
 static SkillCanvas Charge(){
   var g=new SkillCanvas("重击 · 解算模式");
   Shared(g,Power,Mode,Shots,Divisor,Limit,Tactics);
   var timing=g.Motion(20,new(){["attack"]=2,["charge"]=28,["skill"]=0,["burst"]=0,["dash"]=0,["jump"]=0,["walk"]=16,["swap"]=1});
   timing.Timing.Channel=true;
   g.Data(g.Get(Limit),timing,"limit");g.Data(g.Op("eq",g.Get(Mode),g.Const(3,"过载待机")),timing,"alternate");
   g.Chain(g.Entry("重击起手","begin"),g.Set(Shots,0));
   g.Chain(g.Entry("韧性耗尽 · 结束本轮解算","poiseBreak"),g.Set(Shots,0));
   g.Chain(g.Entry("进入解算"),g.Set(Mode,1));
   g.Chain(g.Entry("过载射击"),g.Period(0,true),g.Set(Mode,2));
   foreach(var ev in new[]{"end","cancel"}){
     var idle=g.Choose(g.Op("ge",g.Get(Mode),g.Const(2)),g.Const(3,"过载待机"),g.Const(0,"待机"));
     g.Chain(g.Entry(ev=="end"?"解算结束":"解算中断",ev),g.Write(Mode,idle));
   }
   g.Chain(g.Entry("空闲散热","global",30),g.Test(g.Op("eq",g.Get("casting"),g.Const(0)),"未在施放"),g.Period(30),
     g.Change(Power,g.Choose(g.N("skillActive","角色在场"),g.Const(-25,"在场散热"),g.Const(-75,"后台散热"))));
   BlueprintNode Gate(int m)=>g.Test(g.Op("eq",g.Get(Mode),g.Const(m)),m==1?"处于解算":"处于过载");
   var sweep=g.Group("sweep","扫射");
   sweep.Launch("扫射",Talent(sweep,"chargeSweep","扫射倍率"),"charge","cryo",new(){ICD="sweep"},ShotWidth,SweepLength,ShotOffsetY);
   g.Chain(g.Entry("扫射起点"),Gate(1),g.Period(0,false,string.Join(",",g.Doc.Ability.SweepIntervals)),g.Invoke("sweep"));
   var over=g.Group("over","功率过载");
   over.Launch("重击·功率过载",Talent(over,"chargeOverdrive","过载倍率"),"charge","cryo",new(){ICD="sweep"},ShotWidth,OverdriveLength,ShotOffsetY,10);
   g.Chain(g.Entry("过载起点"),Gate(2),g.Period(24,true),g.Invoke("over"));
   BlueprintNode Gain(int amount)=>g.Change(Power,g.Op("divide",g.Const(amount),g.Get(Divisor),"命座修正"));
   g.Chain(g.Entry("持续升温","start",12),Gate(1),g.Period(12),Gain(32));
   var beam=g.Group("beam","冷凝射线");
   var kind=beam.Query("radiance");
   var mult=Stars(beam,kind,Talent(beam,"chargeBeam","射线倍率"),Talent(beam,"chargeBeamSSC","星超导倍率"),Talent(beam,"chargeBeamSSw","星扩散倍率"));
   beam.Launch("重击·冷凝射线",mult,"charge","cryo",new(){ICD="beam",Poise=45,Blunt=true},ShotWidth,BeamLength,ShotOffsetY,0,kind,true,Particle(beam));
   g.Chain(g.Entry("冷凝射线","start",60),Gate(1),g.Period(60),g.Add(Shots,1),g.Invoke("beam"),Gain(170),
     g.Test(g.Op("eq",g.Get(Shots),g.Get(Limit)),"最后一束"),g.Test(g.Op("lt",g.Get(Power),g.Const(1000)),"尚未满值"),
     g.Timer(15,"延时补满 · 战技提前结算",g.Set(Power,1000),"skill","force"));
   var awake=g.Test(g.Op("eq",g.Get(Mode),g.Const(1)),"正在解算",true);
   var held=g.Test(g.N("skillHeld","指定持续帧"),"保持长按",true);
   g.Chain(g.Entry("过载阈值","change",variable:Power),g.Test(g.Op("ge",g.Get(Power),g.Const(995,"99.5 点"))),
     g.Test(g.Op("lt",g.Get(Mode),g.Const(2))),awake,g.Set(Mode,2),held,
     g.Cmd("skillPhase","延时转入过载","second",configure:n=>n.Duration=21));
   g.Wire(awake,g.Set(Mode,3),"in","else");
   g.Wire(held,g.Timer(1,"次帧结束",g.N("skillEnd","结束重击")),"in","else");
   g.Chain(g.Entry("退出过载","change",variable:Power),
     g.Test(g.Op("eq",g.Get(Mode),g.Const(3,"过载待机"))),g.Test(g.Op("le",g.Get(Power),g.Const(500,"50 点"))),g.Set(Mode,0));
   g.Observe("解算功率",g.Op("divide",g.Get(Power),g.Const(10)));
   g.Observe("解算模式",g.Choose(g.Op("eq",g.Get(Mode),g.Const(1)),g.Const(1),g.Const(0)));
   g.Observe("功率过载",g.Choose(g.Op("ge",g.Get(Mode),g.Const(2)),g.Const(1),g.Const(0)));
   g.Observe("本轮冷凝射线",g.Get(Shots));g.Observe("改进战术",g.Get(Tactics));
   g.Observe("改进战术剩余帧",g.Query("status",Life,"改进战术剩余帧"));
   return g;
 }
}
