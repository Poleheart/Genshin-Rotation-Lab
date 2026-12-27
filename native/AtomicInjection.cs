namespace Rotation;

sealed partial class AtomicActors {
  const string BubbleTier="激愈水球 · 蓄力等级",BubbleMark="激愈水球 · 本轮弹跳",BubbleHealing="激愈水球 · 触发治疗",
    BubbleRecover="应有适当的休憩 · 静养计数",BubbleWindow="应有适当的休憩",BubbleForce="激愈水球 · 施放伤害",
    BubbleLight="激愈水球 · 灵息之刺冷却",BubbleParticle="激愈水球 · 已产球";
  static BlueprintNode SyringeShield(SkillCanvas g){
    var s=g.Cmd("skillShield","二命 · 水元素护盾","激愈水球护盾",value:Scale(g,g.Query("hp"),.3,"生命值上限的 30%"),configure:n=>{
      n.Duration=900;n.ShieldElement="hydro";n.PerCast=true;n.Who="self";
    });
    return If(g,ConsAt(g,2),"二命 · 施放期间保护自身",s);
  }
  static void SyringeContact(SkillCanvas g,BlueprintNode hit){
    var lower=Shred(g,"二命 · 水元素抗性降低","hydro",g.Const(-.35),480,"current");
    g.Respond(hit,"contact",If(g,ConsAt(g,2),"二命 · 命中后减抗",lower));
  }
  static BlueprintNode BubblePick(SkillCanvas g,bool dash){
    var scan=g.N("skillObjects","收集范围内源水之滴",n=>{
      n.Text="summon";n.ObjectClass=WaterClass;n.ShareClass=true;n.ScenePickup=true;n.Num=0;n.PickOrder=dash?"firstRandom":"random";
    });
    WaterFan(g,scan);
    var take=g.N("skillDismiss","吸收源水之滴");
    g.Wire(scan,take,"in","each");g.Wire(scan,take,"slot","slot");
    var amount=Scale(g,g.Query("hp"),.1,"每枚获得生命值上限的 10%");
    g.Wire(take,g.Cmd("skillDebt","获得生命之契","源水之滴",value:amount,configure:n=>n.Who="self"));
    if(!dash)return scan;
    var count=Param(g,"pickup_droplets","拾取数量","冲刺时顺序收集范围内的源水之滴，默认 0 不拾取。");
    g.Data(g.Op("min",g.Const(256),count,"最多拾取数"),scan,"take");
    return If(g,g.Op("gt",count,g.Const(0)),"本次冲刺拾取",scan);
  }
  static void HydroDash(J pkg){
    var dash=new SkillCanvas("冲刺 · 收集源水之滴");
    dash.Motion(4,new(){["jump"]=4});
    BubblePick(dash.Cue("pickup","冲刺时拾取",0,false,"pickup","拾取与生命之契"),true);
    Bind(pkg,"dash",dash,21);
  }
  static BlueprintNode InjectionDuration(SkillCanvas g)=>g.Choose(ConsAt(g,4),g.Const(425),g.Const(241),"四命 · 持续至第 425 帧");
  static BlueprintNode InjectionTicks(SkillCanvas g){
    var raw=Param(g,"ticks","提前结束段数","默认完整施放。可在至少两段后通过冲刺、跳跃或换人提前结束。",-1);
    var limit=g.Choose(ConsAt(g,4),g.Const(14),g.Const(6),"完整施放段数");
    return g.Choose(g.Op("lt",raw,g.Const(0)),limit,g.Op("max",g.Const(2),g.Op("min",raw,limit)),"实际施放段数");
  }
  void Injection(J pkg){
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"burst");
    var root=new SkillCanvas(Title(2));
    var m=root.Motion(99,new(){["attack"]=269,["charge"]=271,["skill"]=271,["burst"]=271,["swap"]=245,["dash"]=241,["jump"]=241,["walk"]=258});
    m.Timing.CooldownDelay=1;m.Timing.EnergyDelay=5;
    var ticks=Param(root,"ticks","提前结束段数","默认完整施放。可在至少两段后通过冲刺、跳跃或换人提前结束。",-1);
    var full=root.Choose(ConsAt(root,4),root.Const(14),root.Const(6),"完整施放段数");
    var early=root.Op("and",root.Op("ge",ticks,root.Const(0)),root.Op("le",ticks,full),"按指定段数中断");
    var length=InjectionDuration(root);
    foreach(string k in new[]{"attack","charge","skill","burst","walk","aim"})root.Data(early,m,"block_"+k);
    var change=Watch(root,"animation","希格雯结束持续注射");
    var state=new AtomicEffects(root);
    var release=root.Op("or",state.StateIs(change,"nextState","dash"),state.StateIs(change,"nextState","jump"));
    root.Chain(change,root.Test(AllTrue(root,OwnSource(root,change),state.StateIs(change,"prevState","burst"),release),"冲刺或跳跃取消后摇"),
      root.Cmd("skillSwapWait","解除注射换人等待",fallback:0,configure:n=>n.Shared=true));
    var cut=root.Op("add",root.Const(99),Scale(root,root.Op("subtract",root.Op("max",root.Const(2),ticks),root.Const(1)),25),"指定段数时点");
    var last=root.Choose(early,cut,length,"最后一段或动作结束");
    root.Data(length,m,"length");
    foreach(var (k,v) in m.Timing.Cancel)
      root.Data(root.Op("add",last,root.Const(v-241),ActorOps.ActionNames[k]+"衔接"),m,"after_"+k);
    var start=root.Cue("begin","施放时的护盾",0,false,"state","施放状态");
    root.Chain(root.Entry("从施放开始限制换人","begin"),root.Cmd("skillSwapWait","结束后还需等待 4 帧",value:root.Op("add",last,root.Const(4),"最早换人时点")));
    SyringeShield(start);
    var g=root.Cue("injection","收集源水之滴与注射",99,false,"attack","元素爆发");
    var h=Spell(2,0,"hydro",4,0,0,kind:"none",icd:"pair") with{
      Shape="box",Length=10,Factor=.01,IcdTag="ElementalBurst",IcdGroup="SigewinneBurst",Rate=[]
    };
    var flat=g.Op("multiply",TalentBy(g,2,0,"元素爆发倍率"),g.Query("hp"),"生命值上限转化");
    var shot=ActionHit(g,Title(2),h,"burst","心意注射",flat:flat);
    SyringeContact(g,shot);
    var wave=PulseTask(g,"每 25 帧注射一次",0,25,6,shot);
    g.Data(InjectionTicks(g),wave,"count");g.Wire(BubblePick(g,false),wave);
    MotionPoise(root,"burst",100);
    Bind(pkg,"burst",root,241,1080);
  }
}
