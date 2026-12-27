namespace Rotation;

sealed partial class AtomicActors {
  void Raincutter(J pkg){
    var root=new SkillCanvas(Title(2));
    root.Motion(18,new(){["attack"]=33,["skill"]=33,["dash"]=33,["jump"]=33}).Timing.EnergyDelay=3;
    root.Resource(RainCount,5);root.Resource(RainC2,1);root.Resource(RainC6,1);
    var duration=root.Choose(Is(root,RainC2),root.Const(1080),root.Const(900),"二命延长三秒");
    var window=HaltStatus(root,RainWindow,933);
    root.Data(root.Op("add",duration,root.Const(33),"剑雨连携持续时间"),window,"duration");
    root.Chain(root.Entry("裁雨留虹","begin"),window,root.Set(RainCount,2),StartRainOrbit(root,duration,18,true));
    var g=root.Group("wave","剑雨连携 · 水剑");
    var count=g.Get(RainCount);
    var loop=g.N("skillRepeat","按剑雨数量发射",n=>n.Num=2);g.Data(count,loop,"count");
    var sword=Spell(2,0,"hydro",.5,20,0,center:"primary",kind:"pierce",icd:"burst");
    var hit=ActionHit(g,"裁雨留虹 · 剑雨",sword,"burst","水剑");
    StrikeNodes.Show(hit,"payload");g.Data(count,hit,"payload");
    g.Wire(loop,hit,"in","each");
    var attack=Part(g,"skillAttackRead","本次剑雨发射数量");g.Wire(hit,attack,"ref","attack");
    var fifth=g.N("eq","本轮发射五柄");g.Wire(attack,fifth,"a","payload");g.Data(g.Const(5),fifth,"b");
    // The parent event targets the attacker. The hit callback exposes
    // the struck enemy as its current item, also captured by the timer.
    var lower=Shred(g,"天青现虹","hydro",g.Const(-.15,"水元素抗性降低"),240,"current");
    var after=g.Timer(1,"命中后一帧降低抗性",lower,"independent");
    var shred=If(g,Is(g,RainC2),"二命生效",after);
    var energy=If(g,fifth,"六命强化剑雨命中",g.Cmd("skillEnergy","恢复三点元素能量",RainC6,3));
    const string single="剑雨 · 同帧只触发一次";
    g.Respond(hit,"contact",Steps(g,g.Test(g.Op("not",InTime(g,single)),"本轮首次命中"),Status(g,single,1),Seq(g,energy,shred)));
    var special=g.Op("and",g.Op("eq",count,g.Const(3)),Is(g,RainC6),"六命每第三轮强化");
    var next=g.Choose(g.Op("eq",count,g.Const(2)),g.Const(3),g.Choose(special,g.Const(5),g.Const(2),"强化剑雨"),"下一轮数量");
    g.Chain(loop,g.Write(RainCount,next),HaltStatus(g,RainGate,60));
    FollowNormals(root,RainWindow,"supportA","wave",RainGate);
    Bind(pkg,"burst",root,40,1200);
  }
}
