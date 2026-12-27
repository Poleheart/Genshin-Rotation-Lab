namespace Rotation;

sealed partial class AtomicActors {
  // These effects belong only to the Gosoythoth quest encounter. The
  // permanent upgrades and the ordinary Nightsoul kit work independently.
  BlueprintNode FlameThrone(SkillCanvas g){
    var trial=g.Op("eq",g.Query("startArg","gosoythoth","对抗古斯托特"),g.Const(1),"特殊剧情战");
    BlueprintNode Enabled(int level)=>g.Op("and",trial,ConsAt(g,level));
    BlueprintNode Live(double n)=>g.Choose(Night(g),g.Const(n),g.Const(0),"仅在夜魂加持期间生效");
    var guard=Steps(g,GiveStat(g,"流光的星火 · 攻击力","atk%",Live(.4)),
      GiveStat(g,"流光的星火 · 减伤","taken%",Live(-.4)),StancePoise(g,"流光的星火",50,Night(g)));
    const string last="长明的烛火 · 上次刷新第一层";
    var hit=Watch(g,"damage","火元素攻击命中");
    var allow=AllTrue(g,Enabled(2),Night(g),OwnSource(g,hit),g.N("eventElement","火元素",n=>n.Element="pyro"));
    var second=Steps(g,MarkFor(g,last,0,"target"),Shred(g,"长明的烛火 · 第二层","pyro",g.Const(-.2),360));
    var first=Steps(g,MarkFor(g,last,360,"target"),Shred(g,"长明的烛火 · 第一层","pyro",g.Const(-.2),360));
    g.Chain(hit,g.Test(allow,"本人在夜魂加持期间造成火元素伤害"),If(g,TargetMark(g,last,"target"),"按敌人轮替减抗层数",second,first));
    var burst=Watch(g,"burst","施放灼火燎原");
    var recover=PulseTask(g,"十秒内每秒恢复元素能量",60,60,10,g.Cmd("skillEnergy","恢复 4 点元素能量","燎灼的烈火",4));
    g.Chain(burst,g.Test(g.Op("and",Enabled(4),OwnSource(g,burst))),g.Cmd("skillHealPercent","队伍恢复 40% 生命值","燎灼的烈火",.4,configure:n=>n.Who="team"),recover);
    var cost=g.N("constructMod","体力消耗降低 30%",n=>{ModSignature.Select(n,ModSignature.Stamina);n.Modifier.Sample="live";});
    g.Data(new AtomicEffects(g).Percent(-30,"体力消耗降低"),cost);
    g.Data(Night(g),cost,"gate");
    var bind=g.N("bindMod","永燃的圣火 · 体力消耗",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    g.Wire(cost,bind,ModifierNodes.AddSlot(bind,"体力消耗"),"effect");
    foreach(string signal in new[]{"normal","charge"}){
      var act=Watch(g,signal,signal=="normal"?"普通攻击时":"重击时");
      var h=new HitData("pyro","none","none","box","owner",0,12,12,0,0,0,0,2.5,8,360,0,0,0,1,[],false,true,false,false,Nightsoul:true);
      g.Chain(act,g.Test(AllTrue(g,Enabled(6),Night(g),OwnSource(g,act))),
        ActionHit(g,"永燃的圣火 · 流火",h,"untyped","流火",rate:g.Const(.96,"流火倍率")));
    }
    return ChainParts(g,If(g,Enabled(1),"对抗古斯托特 · 一命",guard),
      If(g,Enabled(3),"三命",GiveStat(g,"燧传的烽火 · 火元素伤害加成","pyro%",g.Const(.4))),
      If(g,Enabled(5),"五命",Steps(g,GiveStat(g,"不灭的薪火 · 暴击率","cr",g.Const(.2)),GiveStat(g,"不灭的薪火 · 暴击伤害","cd",g.Const(.4)))),
      If(g,Enabled(6),"六命",Steps(g,GiveStat(g,"永燃的圣火 · 移动速度","movespd%",Live(.2)),bind)));
  }
}
