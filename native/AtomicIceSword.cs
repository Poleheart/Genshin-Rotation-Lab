namespace Rotation;

sealed partial class AtomicActors {
  const string ColdHeart="冷酷之心",ColdSpent="冰潮的涡旋 · 消耗层数",ColdStack="冷酷之心 · 层数",
    IceRime="潮卷冰削",IceSpring="战欲涌现",IceWave="光潮的幻象",IceTide="海沫的少女",
    IceEdge="自卑者的逞强",IceGrace="高贵者的义务",SwordTime="光降之剑 · 等待引爆",
    SwordCD="光降之剑 · 层数间隔",SwordPower="光降之剑 · 能量层数";
  static void IceSwordTraits(J pkg)=>TalentFlags(pkg,("a1",IceRime),("a4",IceSpring),("c1",IceWave),("c2",IceTide),("c4",IceEdge),("c6",IceGrace));
  static void IceSwordInputs(SkillCanvas g){
    FlagInputs(g,IceGrace,IceEdge,SwordTime);
    g.Resource(ColdStack,2);g.Resource(SwordPower,30);
  }
  static BlueprintNode HeartLevel(SkillCanvas g)=>g.Choose(Has(g,ColdHeart),g.Get(ColdStack),g.Const(0),"未到期的冷酷之心");
  static BlueprintNode GainHeart(SkillCanvas g)=>Steps(g,g.Write(ColdStack,g.Op("add",HeartLevel(g),g.Const(1))),HaltStatus(g,ColdHeart,1080));
  static void SwordGuard(SkillCanvas g){
    // 抗打断和消耗仍能读到到期帧，面板修正在这一帧已移除。
    var amount=Scale(g,g.Choose(InTime(g,ColdHeart),g.Get(ColdStack),g.Const(0)),.30,"每层提高 30% 防御力");
    var def=GiveStat(g,ColdHeart,"def%",amount);
    var mount=g.N("bindMod","冷酷之心与光降之剑",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    var fx=new AtomicEffects(g);
    void Guard(string key,BlueprintNode gate,int value){
      var mod=g.N("constructMod",key,n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
      g.Data(gate,mod,"gate");g.Data(fx.Percent(value,"受到削韧降低"),mod);
      g.Wire(mod,mount,ModifierNodes.AddSlot(mount,key),"effect");
    }
    Guard("冷酷之心 · 第一层",g.Op("ge",HeartLevel(g),g.Const(1)),50);
    Guard("冷酷之心 · 第二层",g.Op("ge",HeartLevel(g),g.Const(2)),50);
    Guard("光降之剑存在期间",Is(g,SwordTime),100);
    g.Chain(g.Entry("冷酷之心 · 防御与抗打断","init"),def,mount);
  }
  static void IceEdgeBonus(SkillCanvas g,BlueprintNode sword){
    var enemy=g.N("sampleObject","光降之剑本次命中的敌人");Target(g,enemy,"current");
    var low=g.Op("lt",Property(g,enemy,"hpRatio","object"),g.Const(.5),"目标生命值低于一半");
    var eligible=AllTrue(g,Is(g,IceEdge),Property(g,enemy,"healthPool","object"),low);
    var bonus=g.Cmd("skillHitStat","光降之剑增伤 25%",fallback:.25,configure:n=>n.Stat="dmg%");
    g.Respond(sword,"before",If(g,eligible,IceEdge,bonus));
  }
  static BlueprintNode ChargeSword(SkillCanvas g,BlueprintNode positive){
    var ready=AllTrue(g,positive,Is(g,SwordTime),new AtomicEffects(g).Actor("isActive"),g.Op("not",Has(g,SwordCD)));
    var draw=DrawReal(g,"额外积蓄一层的概率");
    var extra=Steps(g,draw,If(g,g.Op("lt",draw,g.Const(.5)),"50% 概率",g.Add(SwordPower,1)));
    return Steps(g,g.Test(ready,"在场并造成伤害"),Status(g,SwordCD,6),g.Add(SwordPower,1),If(g,Is(g,IceGrace),IceGrace,extra));
  }
  static void SwordContact(SkillCanvas g,BlueprintNode hit){
    var read=Part(g,"skillResultRead","本次命中实际伤害");g.Wire(hit,read,"ref","result");
    var positive=g.N("gt","命中造成伤害");g.Wire(read,positive,"a","damage");g.Data(g.Const(0),positive,"b");
    // On the same hit the extra particle draw happens before the C6 roll.
    g.Respond(hit,"contact",ChargeSword(g,positive));
  }
  void Icetide(SkillCanvas root,CastData p,BlueprintNode motion){
    IceSwordInputs(root);FlagInputs(root,IceRime,IceWave,IceTide);
    root.Resource(ColdSpent,2);SwordGuard(root);
    BlueprintNode Held(SkillCanvas c)=>c.Op("gt",Param(c,"hold","长按战技","填 1 消耗冷酷之心，每层转化为一柄冰涡之剑。"),c.Const(0));
    var hold=Held(root);
    void Option(string key,int normal,int other)=>root.Data(root.Choose(hold,root.Const(other),root.Const(normal)),motion,key);
    Option("length",48,100);Option("queue",29,75);Option("cooldownDelay",16,46);
    motion.Timing.Cancel.TryAdd("walk",48);
    foreach(var (key,frame) in motion.Timing.Cancel)
      Option("after_"+key,frame,key switch{"attack" or "burst"=>77,"dash" or "jump" or "walk"=>75,_=>100});
    root.Data(root.Choose(AllTrue(root,hold,root.Op("not",Is(root,IceTide))),root.Const(600),root.Const(240),"二命 · 长按冷却缩短"),motion,"cooldown");
    var g=root.Cue("icetide","冰潮的涡旋",0,false,"icetide","冷酷之心");
    var tap=ActionHit(g,"冰潮的涡旋 · 点按",p.Hits[0],"skill","点按");
    DrawParticles(g,tap,"cryo",1,.5,18);
    FirstResponse(g,tap,GainHeart(g));
    SwordContact(g,tap);
    var holdHit=Spell(1,0,"cryo",5.5,49,150,snapshot:49) with{Halt=7.2,Factor=.01,Defense=true,Y=1};
    var slash=ActionHit(g,"冰潮的涡旋 · 长按",holdHit,"skill","长按");
    DrawParticles(g,slash,"cryo",2,.5,30);SwordContact(g,slash);
    var value=g.Get(ColdSpent);
    var consume=g.Write(ColdSpent,HeartLevel(g));
    var damage=GiveStat(g,IceWave,"phys%",g.Const(.3),720);
    g.Data(Scale(g,g.Op("add",value,g.Const(1)),360,"每层额外延长 6 秒"),damage,"duration");
    var buff=If(g,AllTrue(g,Is(g,IceWave),Is(g,ColdSpent)),IceWave,damage);
    BlueprintNode IceWhirl(bool second){
      int due=second?0:79;
      var data=Spell(1,1,"cryo",3.5,due,0,snapshot:due,kind:"none",icd:"skill");
      var hit=ActionHit(g,"冰涡之剑 · "+(second?"第二柄":"第一柄"),data,"skill","冰涡之剑");
      var reduction=Scale(g,Ratio(g,1,2,"冰元素与物理抗性降低比例"),-1);
      var cryo=Shred(g,"冰涡之剑 · 冰抗降低","cryo",reduction,420,"current");
      var physical=Shred(g,"冰涡之剑 · 物抗降低","physical",reduction,420,"current");
      g.Respond(hit,"contact",Steps(g,cryo,physical));
      SwordContact(g,hit);
      return second?g.Timer(92,"第二柄冰涡之剑",hit,"independentCharacter"):hit;
    }
    var strike=If(g,Is(g,ColdSpent),"消耗第一层",IceWhirl(false));
    var two=Same(g,ColdSpent,2);
    var follow=If(g,two,"消耗第二层",IceWhirl(true));
    var remnant=Spell(2,0,"physical",6.5,58,180,snapshot:58) with{Y=2};
    var half=Scale(g,TalentBy(g,2,0,"光降之剑基础倍率"),.5,"残缺光降之剑基础倍率");
    var shard=ActionHit(g,"残缺光降之剑",remnant,"burst",IceRime,rate:half);
    SwordContact(g,shard);IceEdgeBonus(g,shard);
    var talent=If(g,AllTrue(g,two,Is(g,IceRime)),IceRime,g.Timer(50,"长按命中下一帧生成残剑",shard,"independentCharacter"));
    var full=ChainParts(g,consume,g.Set(ColdStack,0),Status(g,ColdHeart,0),buff,slash,strike,follow,talent);
    If(g,Held(g),"长按时消耗所有冷酷之心",full,tap);
  }
  void Lightfall(SkillCanvas root,CastData p){
    IceSwordInputs(root);FlagInputs(root,IceSpring);
    var g=root.Cue("sword","凝浪之光剑",0,false,"mechanics","引爆与层数");
    var cryo=ActionHit(g,"冰潮斩击",p.Hits[0],"burst","冰元素斩击");
    var ready=g.Write(SwordPower,g.Choose(Is(g,IceGrace),g.Const(5),g.Const(0),"六命 · 初始五层"));
    var explode=root.Group("explode","光降之剑 · 引爆");
    var mult=explode.Op("add",TalentBy(explode,2,0,"基础倍率"),
      explode.Op("multiply",explode.Get(SwordPower),TalentBy(explode,2,1,"每层倍率")),"引爆倍率");
    var blast=ActionHit(explode,"光降之剑",p.Hits[1],"burst","光降之剑",rate:mult);
    IceEdgeBonus(explode,blast);
    explode.Chain(explode.Test(Is(explode,SwordTime),"光降之剑尚未引爆"),explode.Set(SwordTime,0),blast);
    var reset=If(g,Is(g,IceSpring),IceSpring,Seq(g,GainHeart(g),g.Cmd("skillResetCD","重置冰潮的涡旋冷却","skill")));
    g.Chain(ready,cryo,g.Timer(117,"开始累积能量",g.Set(SwordTime,1),"independent"),
      g.Timer(565,"自动引爆",g.Invoke("explode"),"independent"),reset);
    root.Wire(root.Entry("退场时提前引爆","swap"),root.Invoke("explode"));
    var contact=Watch(root,"damage","普通攻击造成伤害时积蓄能量");
    var normal=AllTrue(root,OwnSource(root,contact),TypeIs(root,"normal"),root.Op("gt",FieldNumber(root,contact,"amount","实际伤害"),root.Const(0)));
    root.Wire(contact,ChargeSword(root,normal));
  }
}
