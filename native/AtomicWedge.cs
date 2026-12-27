namespace Rotation;

sealed partial class AtomicActors {
  const string Wedge="雷楔",WedgeEnchant="抵天雷罚",WedgePair="雷厉",WedgeOrb="苛捐",WedgeTune="调律",WedgeSix="廉贞",WedgeParticle="星斗归位 · 产球间隔";
  static void WedgeTraits(J pkg){
    TalentFlags(pkg,("a1",WedgeEnchant),("c1",WedgePair));
    var g=new SkillCanvas("玉衡之贵");
    g.Chain(g.Entry("施放天街巡游","preBurst"),GiveStat(g,"玉衡之贵 · 暴击","cr",g.Const(.15),480),
      GiveStat(g,"玉衡之贵 · 充能","er",g.Const(.15),480));
    AddTalent(pkg,"a4",g);
    g=new SkillCanvas(WedgeOrb);
    var hit=Watch(g,"damage","自身普通攻击或重击命中");
    var electric=Property(g,hit,"aura");electric.Stat="electro";
    var ready=AllTrue(g,OwnSource(g,hit),Property(g,hit,"isActive","source"),TypeIs(g,"normal","charge"),electric,g.Op("not",Has(g,WedgeOrb)));
    var draw=DrawReal(g,"产球判定");
    g.Chain(hit,g.Test(ready,"前台命中雷附着敌人且间隔结束"),draw,g.Test(g.Op("lt",draw,g.Const(.5)),"一半概率"),
      HaltStatus(g,WedgeOrb,300),g.Cmd("skillParticle","生成一枚雷元素微粒",WedgeOrb,1,configure:n=>n.Element="electro"));
    AddTalent(pkg,"c2",g);
    g=new SkillCanvas(WedgeTune);
    var reaction=Watch(g,"reaction","触发雷元素相关反应");
    BlueprintNode Match(params string[] keys)=>keys.Select(k=>g.N("eventKey",StackOptions.Reactions[k],n=>n.Key=k)).Aggregate((a,b)=>g.Op("or",a,b));
    var transformed=g.Op("and",Match("swirl","crystallize"),new AtomicEffects(g).MatchElement(reaction,"reactedElement","electro"));
    var direct=Match("overload","electrocharged","lunarcharged","superconduct","stellarconduct","quicken","aggravate");
    var onEnemy=g.Op("and",Property(g,reaction,"isEnemy"),g.Op("or",direct,transformed));
    g.Chain(reaction,g.Test(OwnSource(g,reaction)),g.Test(g.Op("or",onEnemy,Match("hyperbloom")),"与雷有关的反应"),GiveStat(g,WedgeTune,"atk%",g.Const(.25),600));
    AddTalent(pkg,"c4",g);
    g=new SkillCanvas(WedgeSix);
    foreach(var (key,name) in new[]{("preAttack","普通攻击"),("preCharge","重击"),("preSkill","元素战技"),("preBurst","元素爆发")}){
      var mod=GiveStat(g,WedgeSix+" · "+name,"electro%",g.Const(.06),480);
      g.Wire(g.Entry(name+"起手",key),key=="preSkill"?If(g,g.Op("not",InTime(g,Wedge)),"仅首次投出雷楔",mod):mod);
    }
    AddTalent(pkg,"c6",g);
  }
  static void WedgeEnergy(SkillCanvas g,BlueprintNode hit){
    var draw=DrawReal(g,"二到三枚微粒");
    var balls=g.Cmd("skillParticle","产生雷元素微粒","星斗归位",value:g.Choose(g.Op("lt",draw,g.Const(.5)),g.Const(3),g.Const(2)),configure:n=>n.Element="electro");
    FirstResponse(g,hit,Steps(g,g.Test(g.Op("not",Has(g,WedgeParticle)),"本次首个有效命中"),HaltStatus(g,WedgeParticle,36),draw,balls));
  }
  const string WedgeSpot="雷楔 · 落点",WedgeLanding="星斗归位 · 闪现终点";
  static BlueprintNode AimFrames(SkillCanvas g)=>g.Op("min",g.Const(600),g.Op("max",g.Const(0),
    Param(g,"hold","长按帧数","首次战技瞄准额外等待 0 至 600 帧，再次施放忽略。")));
  static BlueprintNode TrackStiletto(SkillCanvas g){
    var player=new AtomicEffects(g);
    var main=Members(g,"primary");
    var cm=g.Op("min",g.Const(1500),g.Op("max",g.Const(0),Param(g,"aim_cm","雷楔落点距离（厘米）","0 自动锁定主目标，1 至 1500 沿朝向放置。")));
    var metres=g.Op("divide",cm,g.Const(100),"落点距离（米）");
    BlueprintNode Aim(string axis){
      var forward=g.Op("multiply",metres,player.ActiveStat("d"+axis,"朝向 "+axis));
      var point=g.Op("add",player.ActiveStat(axis,"出发点 "+axis),forward);
      return g.Choose(g.Op("gt",cm,g.Const(0)),point,WindCoordinate(g,main,axis),"瞄准或自动选取 "+axis);
    }
    return StoreCastPoint(g,WedgeSpot,Aim("x"),Aim("y"));
  }
  static (BlueprintNode save,BlueprintNode blink) WedgeBlink(SkillCanvas g){
    var party=new AtomicEffects(g);
    var x=CastPoint(g,WedgeSpot,"X");var y=CastPoint(g,WedgeSpot,"Y");
    var dx=g.Op("subtract",party.ActiveStat("x","起点 X"),x);var dy=g.Op("subtract",party.ActiveStat("y","起点 Y"),y);
    var d=g.Op("sqrt",g.Op("add",g.Op("multiply",dx,dx),g.Op("multiply",dy,dy)),null,"距雷楔距离");
    var reach=g.Const(1.5,"接近雷楔后保留的近战距离");
    var k=g.Op("divide",reach,g.Op("max",reach,d),"停在近战范围内");
    BlueprintNode Dest(BlueprintNode goal,BlueprintNode delta)=>g.Op("add",goal,g.Op("multiply",delta,k));
    var save=StoreCastPoint(g,WedgeLanding,Dest(x,dx),Dest(y,dy));
    var move=g.N("skillMove","星斗归位 · 闪现");Target(g,move,"active");
    g.Data(CastPoint(g,WedgeLanding,"X"),move,"x");g.Data(CastPoint(g,WedgeLanding,"Y"),move,"y");
    return (save,If(g,g.Op("gt",d,reach),"雷楔在近战范围外",g.Timer(3,"消失后接近雷楔",move,"independent")));
  }
  void WedgeSkill(SkillCanvas root,BlueprintNode motion,CastData p){
    FlagInputs(root,WedgeEnchant,WedgePair);CastAnchor(root,WedgeSpot,perCast:false,shared:true);CastAnchor(root,WedgeLanding);
    var second=InTime(root,Wedge);var held=AimFrames(root);
    root.Observe("雷楔 · 剩余帧",root.Op("max",root.Query("status",Wedge),root.Const(0)));
    root.Observe("雷楔 · 横坐标",root.Choose(second,CastPoint(root,WedgeSpot,"X"),root.Const(0)));
    root.Observe("雷楔 · 纵坐标",root.Choose(second,CastPoint(root,WedgeSpot,"Y"),root.Const(0)));
    root.Data(second,motion,"followup");root.Data(second,motion,"keepCooldown");
    void Times(string slot,int first,int again)=>root.Data(root.Choose(second,root.Const(again),root.Op("add",root.Const(first),held)),motion,slot);
    Times("length",37,43);Times("queue",21,16);Times("cooldownDelay",20,0);
    root.Data(root.Choose(second,root.Const(0),root.Const(450)),motion,"cooldown");
    Times("after_attack",36,42);Times("after_skill",35,43);Times("after_dash",21,16);Times("after_jump",21,16);Times("after_swap",28,42);
    var g=root.Cue("wedge","投出雷楔或瞬移斩击",0,false,"wedge","星斗归位");
    var hold=AimFrames(g);
    var x=CastPoint(g,WedgeSpot,"X");var y=CastPoint(g,WedgeSpot,"Y");
    var first=ActionHit(g,"星斗归位 · 雷楔",p.Hits[0] with{Center="fixed"},"skill","雷楔",
      snapshotFrames:g.Op("add",g.Const(25),hold),offsetX:x,offsetY:y);
    var cut=Spell(1,0,"electro",3,16,0,2,16,kind:"slash",icd:"pair") with{IcdTag="ElementalArt",IcdGroup="Default",Center="fixed",Halt=5.4,Factor=.01};
    var main=ActionHit(g,"星斗归位 · 斩击",cut,"skill","斩击",offsetX:x,offsetY:y);WedgeEnergy(g,main);
    var extra=cut with{Kind="none",Width=2,Units=1,Halt=0,Factor=0};
    var start=ActionHit(g,"雷厉 · 起点",extra with{Center="owner",Delay=3,Snapshot=3},"hold","雷厉",rate:g.Const(.5));
    var end=ActionHit(g,"雷厉 · 终点",extra,"hold","雷厉",rate:g.Const(.5),offsetX:CastPoint(g,WedgeLanding,"X"),offsetY:CastPoint(g,WedgeLanding,"Y"));
    var (save,blink)=WedgeBlink(g);
    var mark=g.Timer(20,"投出雷楔后开启五秒窗口",Status(g,Wedge,300),"independent");
    g.Data(g.Op("add",hold,g.Const(20)),mark,"delay");
    var infuse=g.Cmd("skillInfuse","近战雷附魔",WedgeEnchant,configure:n=>{n.Duration=320;n.Hitlag=true;n.Element="electro";n.HitTag="any";});
    var follow=ChainParts(g,save,blink,If(g,Is(g,WedgePair),"一命在瞬移起终点追加攻击",Steps(g,start,end)),main,
      If(g,Is(g,WedgeEnchant),"再次施放获得雷附魔",infuse),Status(g,Wedge,0));
    If(g,InTime(g,Wedge),"有雷楔时瞬移斩击",follow,Seq(g,TrackStiletto(g),Steps(g,first,mark)));
  }
  void WedgeCharge(SkillCanvas source){
    CastAnchor(source,WedgeSpot,perCast:false,shared:true);
    var g=source.Cue("detonate","重击 · 引爆雷楔",0,false,"charged","重击 · 发射");
    BlueprintNode Pulse(int at){
      var info=Spell(1,1,"electro",2.5,at,0,2,at,kind:"slash",icd:"pair") with{IcdTag="ElementalArt",IcdGroup="Default"};
      var hit=ActionHit(g,"雷暴连斩 · "+at,info with{Center="fixed"},"skill","引爆雷楔",rate:TalentBy(g,1,1,"雷暴连斩伤害倍率"),offsetX:CastPoint(g,WedgeSpot,"X"),offsetY:CastPoint(g,WedgeSpot,"Y"));
      WedgeEnergy(g,hit);return hit;
    }
    If(g,InTime(g,Wedge),"附近存在雷楔",Steps(g,Status(g,Wedge,0),Pulse(21),Pulse(24)));
  }
}
