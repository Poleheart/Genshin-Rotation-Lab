namespace Rotation;

sealed partial class AtomicActors {
  const string RainWindow="剑雨连携",RainOrbit="雨帘剑环绕",RainClock="雨帘剑 · 正在检查",RainGate="剑雨连携 · 触发间隔",
    RainCount="下次剑雨数量",RainC2="二命 · 天青现虹",RainC4="四命 · 孤舟斩蛟",RainC6="六命 · 万文集此";
  void Rainscreen(J pkg){
    TraitSwitch(pkg,"a1",RainLev,RainLev);
    TraitSwitch(pkg,"c1",RainOne,RainOne);
    TraitSwitch(pkg,"c2","天青现虹",RainC2);
    TraitSwitch(pkg,"c4","孤舟斩蛟",RainC4);
    TraitSwitch(pkg,"c6","万文集此",RainC6);
    foreach(int level in new[]{3,5}){ActorLayout.AddCons(pkg,level);Plus(pkg,level,level==3?"burst":"skill");}
    var g=new SkillCanvas(Title(1));
    g.Motion(31,new(){["skill"]=65,["dash"]=31,["jump"]=34}).Timing.CooldownDelay=10;
    g.Resource(RainC4,1);RainDefense(g);
    const string empowered="施放时已获得孤舟斩蛟";
    g.Resource(empowered,1,0,false,true);
    var cast=g.Entry("施放时判断剑雨连携","begin");
    g.Chain(cast,g.Write(empowered,g.Choose(g.Op("and",Is(g,RainC4),InTime(g,RainWindow)),g.Const(1),g.Const(0),"孤舟斩蛟")),StartRainOrbit(g,g.Const(900),43,false));
    for(int i=0;i<2;i++){
      var h=g.Cue("slash"+i,"画雨笼山 · 第 "+(i+1)+" 击",i==0?12:31);
      var shape=Spell(1,i,"hydro",i==0?3:3.5,0,0,kind:"slash") with{
        Shape=i==0?"circle":"box",Length=i==0?0:4.5,Y=i==0?.8:-1.5,Factor=.01,Halt=1.2,Defense=true
      };
      var boost=h.Choose(Is(h,empowered),h.Const(1.5),h.Const(1),"孤舟斩蛟 · 战技倍率");
      var hit=ActionHit(h,Title(1)+" · 第 "+(i+1)+" 击",shape,"skill","元素战技",rate:h.Op("multiply",Ratio(h,1,i,"战技倍率"),boost));
      var particle=h.Cmd("skillParticle","生成五枚水元素微粒","画雨笼山 · 产球间隔",5,configure:n=>{n.Element="hydro";n.ICD=60;n.Hitlag=true;});
      h.Respond(hit,"contact",particle);
    }
    Bind(pkg,"skill",g,67,1260);
    Raincutter(pkg);
  }
  const string RainSwords="雨帘剑 · 剩余柄数",RainOne="重帘留香",RainLev="生水要诀",RainUnbroken="虹剑势 · 不破碎",RainCD="雨帘剑 · 破碎间隔",
    RainTaken="雨帘剑 · 减伤快照",RainQ="虹剑势 · 减伤快照",RainNoSwap="施放爆发后尚未切人";
  static void RainVars(SkillCanvas g){
    g.Resource(RainOne,1);g.Resource(RainLev,1);g.Resource(RainNoSwap,1);g.Resource(RainSwords,4);
    g.Resource(RainTaken,1).Real=true;g.Resource(RainQ,1).Real=true;
  }
  static BlueprintNode RestoreRain(SkillCanvas g,BlueprintNode amount){
    var life=Scale(g,g.Query("hp"),.06,"每柄按行秋生命值上限的 6% 治疗");
    var restore=Healing(g,RainLev,g.Op("multiply",life,amount),"active");
    return If(g,Is(g,RainLev),"解锁生水要诀",restore);
  }
  static void RainDefense(SkillCanvas g){
    var live=AllTrue(g,Is(g,RainSwords),InTime(g,RainOrbit));
    var locked=InTime(g,RainUnbroken);
    var reduction=g.Choose(AllTrue(g,locked,Is(g,RainNoSwap)),g.Get(RainQ),g.Get(RainTaken),"首次切换前优先用虹剑势的减伤");
    var incoming=Watch(g,"incoming","场上角色受击结算前");
    var exclude=TypeIs(g,"bloom","bountiful","burgeon","hyperbloom");
    var guard=AllTrue(g,live,Property(g,incoming,"isActive"),g.Op("not",exclude));
    var shield=g.Cmd("skillHitTaken","雨帘剑 · 场上角色减伤",value:Scale(g,reduction,-1));
    g.Chain(incoming,g.Test(guard,"排除草原核对自身的伤害"),shield);
    var resist=g.N("constructMod","雨帘剑 · 抗打断",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    g.Data(live,resist,"gate");g.Data(new AtomicEffects(g).Percent(70,"削韧降低 70%"),resist);
    var grant=g.N("bindMod","雨帘剑 · 跟随场上角色",n=>{n.Text="mount";n.Who="active";n.Allowed=[];});
    g.Wire(resist,grant,ModifierNodes.AddSlot(grant,"抗打断"),"effect");
    g.Chain(g.Entry("登记雨帘剑防护","init"),grant);
    g.Wire(Watch(g,"swapIn","切换角色"),g.Set(RainNoSwap,0));
    var hit=Watch(g,"struck","受到伤害，包括护盾吸收");
    var valid=AllTrue(g,live,Property(g,hit,"isActive"),g.Op("gt",ReadField(g,hit,"beforeShield","盾前伤害"),g.Const(0)),
      g.Op("not",locked),g.Op("not",InTime(g,RainCD)));
    g.Chain(hit,g.Test(valid,"非虹剑势，距离上次破碎至少 90 帧"),Status(g,RainCD,90),g.Add(RainSwords,-1),RestoreRain(g,g.Const(1)));
  }
  static BlueprintNode RenewRain(SkillCanvas g,BlueprintNode duration,bool burst){
    var rank=g.Op("min",g.Query("rankSkill"),g.Const(10),"战技减伤在十级封顶");
    var baseRatio=Scale(g,g.Op("add",rank,g.Const(19)),.01,"天赋减伤");
    var hydro=new AtomicEffects(g).Actor("nonExtra","hydro%");
    var extra=g.Op("min",g.Const(.24),Scale(g,g.Op("max",g.Const(0),hydro),.20),"水元素伤害加成转化，最多额外减伤 24%");
    var amount=g.Op("add",g.Const(3),g.Get(RainOne),"雨帘剑上限");
    var cmds=new List<BlueprintNode>{g.Write(RainSwords,amount),g.Write(RainTaken,g.Op("add",baseRatio,extra,"创建时锁定减伤"))};
    if(burst){
      var keep=HaltStatus(g,RainUnbroken,900);g.Data(duration,keep,"duration");
      cmds.AddRange([keep,g.Set(RainNoSwap,1),g.Write(RainQ,g.Get(RainTaken))]);
    }else{
      cmds.Add(g.Cmd("skillSelfAura","施放瞬间为行秋施加潮湿",RainOrbit,1,configure:n=>{n.Who="self";n.Element="hydro";n.Duration=6;}));
    }
    var expire=Steps(g,g.Test(AllTrue(g,g.Op("not",InTime(g,RainOrbit)),Is(g,RainSwords)),"期间没有重施且仍有雨帘剑"),
      Seq(g,RestoreRain(g,g.Get(RainSwords)),g.Set(RainSwords,0),"剩余雨帘剑一并治疗并退场"));
    var timer=g.Timer(900,"持续时间结束",expire,"independentCharacter");g.Data(duration,timer,"delay");
    cmds.Add(timer);
    return Steps(g,[..cmds]);
  }
  BlueprintNode StartRainOrbit(SkillCanvas g,BlueprintNode span,int first,bool burst){
    RainVars(g);
    var duration=burst?span:g.Op("max",span,g.Query("status",RainUnbroken),"不得缩短虹剑势的保护");
    g.Resource(RainClock,1);
    var apply=HaltStatus(g,RainOrbit,900);g.Data(duration,apply,"duration");
    // E and Q renew the same orbit. Reapplication must not restart its phase.
    var stop=g.N("skillStopCycle","结束近身附着");
    var done=Steps(g,g.Set(RainClock,0),stop);
    var touch=Orbit(g,"雨帘剑 · 近身附着",1.2,"none",1);
    var next=If(g,AllTrue(g,InTime(g,RainOrbit),Is(g,RainSwords)),"雨帘剑持续中",touch,done);
    var timer=PulseTask(g,"每 135 帧检查近身敌人",first,135,36000,next,true);
    g.Wire(timer,stop,"slot","ref");
    return Seq(g,RenewRain(g,duration,burst),Steps(g,apply,g.Test(g.Op("not",Is(g,RainClock)),"没有正在运行的环绕"),g.Set(RainClock,1),timer),"防护与近身附着");
  }
}
