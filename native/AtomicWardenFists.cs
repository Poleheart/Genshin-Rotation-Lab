namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode WardenOrb(SkillCanvas g)=>g.Cmd("skillParticle","强化拳命中 · 产生冰元素微粒","寒烈的惩裁 · 产球",1,
    configure:n=>{n.Element="cryo";n.ICD=120;n.Hitlag=true;});
  static BlueprintNode WardenMore(SkillCanvas g){
    var can=AllTrue(g,Is(g,WardenC1),Has(g,WardenMode),g.Op("not",Is(g,WardenLong)));
    var extend=g.Cmd("skillExtend","寒烈的惩裁延长四秒",WardenMode,configure:n=>n.Duration=240);
    return If(g,can,"每次战技只延长一次",Steps(g,g.Set(WardenLong,1),extend));
  }
  static BlueprintNode WardenHeal(SkillCanvas g,bool star){
    var rate=star?g.Const(.3):g.Choose(Is(g,WardenC4),g.Const(.5),g.Const(.3));
    var hp=g.Op("multiply",g.Query("hp"),rate,"回复生命值");
    return Healing(g,WardenA1,hp,"self",Given(g));
  }
  static void WardenCritical(SkillCanvas g,BlueprintNode hit,BlueprintNode enabled=null){
    var cr=g.Cmd("skillHitStat","本击暴击率提高 10%",fallback:.1,configure:n=>n.Stat="cr");
    var cd=g.Cmd("skillHitStat","本击暴击伤害提高 80%",fallback:.8,configure:n=>n.Stat="cd");
    var test=enabled==null?Is(g,WardenC6):AllTrue(g,enabled,Is(g,WardenC6));
    g.Respond(hit,"before",If(g,test,WardenC6,Steps(g,cr,cd)));
  }
  static BlueprintNode WardenFactor(SkillCanvas g,bool star,bool charge){
    var ready=AllTrue(g,Is(g,WardenC2),Is(g,WardenReveal),HasAsc(g,4),WardenActive(g));
    var condition=star?g.Op("ge",g.Get(WardenCount),g.Const(5),"检偿之敕达到五层"):g.Op("not",Has(g,"polestar"));
    return g.Choose(AllTrue(g,ready,condition),g.Const(star?1.5:charge?1.3:1.25),g.Const(1),"二命 · 启示强化倍率");
  }
  static BlueprintNode WardenLast(SkillCanvas g){
    var can=AllTrue(g,Has(g,WardenMode),g.Op("not",Has(g,WardenWait)));
    var charge=If(g,can,"寒烈的惩裁生效且获取间隔结束",g.Set(WardenFree,1));
    var next=If(g,AllTrue(g,WardenStar(g),WardenActive(g)),"启示强化",HaltStatus(g,WardenToCharge,300),charge);
    return If(g,Is(g,WardenC1),"一命 · 第五段命中",next);
  }
  static void WardenContact(SkillCanvas g,BlueprintNode hit,bool last){
    const string key="寒烈的惩裁 · 生命损耗间隔";
    var pay=g.Cmd("skillDrain","消耗生命值上限的 4.5%",WardenMode,value:Scale(g,g.Query("hp"),.045),configure:n=>n.Who="self");
    var loss=If(g,g.Op("not",Has(g,key)),"每六帧最多消耗一次",Steps(g,HaltStatus(g,key,6),pay));
    var response=Steps(g,WardenOrb(g),loss);
    FirstResponse(g,hit,last?Seq(g,WardenLast(g),response):response);
  }
  void WardenNormal(SkillCanvas g,HitData h,int i,string title){
    var plain=ActionHit(g,title,h,"normal","普通攻击");
    if(i==4)FirstResponse(g,plain,WardenLast(g));
    var area=h with{Y=0,Width=i switch{2=>2.8,4=>3.4,_=>2.4},Length=3.4};
    var boost=TalentBy(g,1,0,"迅烈倾霜拳倍率系数");
    var rate=g.Op("multiply",boost,WardenFactor(g,false,false));
    var better=ActionHit(g,title+" · 寒烈的惩裁",area,"normal","强化普通攻击",coefficient:rate);
    WardenContact(g,better,i==4);
    if(i is 2 or 4){
      var outer=Scale(g,boost,i==2?.6:.8,"启示强化倍率");
      var star=WardenStrike(g,title,area,false,i==4,outer);
      better=If(g,WardenStar(g),"极星辉域中转为直接星超导",star,better);
    }else WardenCritical(g,better,WardenStar(g));
    If(g,WardenActive(g),"寒烈的惩裁且生命值高于一半",better,plain);
  }
  static BlueprintNode WardenLow(SkillCanvas g)=>AllTrue(g,Is(g,WardenA1),
    g.Op("lt",new AtomicEffects(g).Actor("hpRatio"),g.Const(.6),"生命值低于 60%"));
  static BlueprintNode WardenChargeReady(SkillCanvas g){
    var low=AllTrue(g,WardenLow(g),g.Op("not",Has(g,WardenWait)));
    return g.Op("or",low,AllTrue(g,Is(g,WardenA1),Is(g,WardenC1),Is(g,WardenFree)),"恩典之诫可用");
  }
  void WardenCharge(J pkg,StepData step){
    var root=new SkillCanvas(Title(0)+" · 重击");
    WardenInputs(root);
    root.Resource(WardenStarRate,2,shared:false,cast:true).Real=true;
    var m=root.Motion(step.Queue,new(step.Frames),step.Speed);
    m.Timing.ChargeMode="afterNormal";
    var star=AllTrue(root,WardenLow(root),WardenStar(root));
    var free=root.Op("or",star,WardenChargeReady(root));
    root.Data(root.Choose(free,root.Const(0),root.Const(step.Cost),"强化重击不消耗体力"),m,"stamina");
    pkg["actor"]["stamina"]=step.Cost;
    var g=root.Cue("charge","凌跃拳",0,false,"shots","重击");
    var h=step.Hits[0];
    var rate=WardenFactor(g,false,true);
    var plain=ActionHit(g,"凌跃拳",h,"charge","重击",coefficient:rate);
    var big=h with{Y=-.8,Width=4,Length=5,Halt=7.2};
    var punch=big with{Factor=.03};
    var amount=g.Choose(Is(g,WardenC1),g.Const(2),g.Const(.5),"斥逐 · 凌跃拳伤害加成");
    BlueprintNode Fist(string name,HitData data){
      var hit=ActionHit(g,name,data,"charge","重击",coefficient:rate);
      g.Respond(hit,"before",g.Cmd("skillHitStat","恩典之诫",value:amount,configure:n=>n.Stat="dmg%"));
      WardenCritical(g,hit);
      return hit;
    }
    var first=Fist("斥逐 · 凌跃拳",punch);
    var more=Fist("斥逐 · 凌跃拳 · 追加冰锥",punch with{Kind="none",Poise=50});
    var gate=If(g,Is(g,WardenC1),"一命缩短获取间隔",HaltStatus(g,WardenWait,150),HaltStatus(g,WardenWait,300));
    FirstResponse(g,first,ChainParts(g,gate,WardenMore(g),WardenHeal(g,false),WardenOrb(g)));
    var boosted=Steps(g,g.Set(WardenFree,0),first,If(g,Is(g,WardenC6),"六命 · 追加冰锥",more));
    var direct=WardenStrike(g,"凌跃拳",big,true,false,g.Const(1));
    var regular=If(g,WardenChargeReady(g),"恩典之诫",boosted,plain);
    If(g,AllTrue(g,WardenLow(g),WardenStar(g)),"极星辉域内生命值低于 60%",direct,regular);
    Install(pkg,"charge",root,step);
  }
  const string WardenStarRate="凌跃拳 · 起手星超导系数";
  BlueprintNode WardenStrike(SkillCanvas g,string title,HitData h,bool charge,bool last,BlueprintNode outer){
    var panel=Part(g,"skillCaptureStats","攻击时锁定面板");
    var factor=g.Op("multiply",outer,WardenFactor(g,true,charge),"启示 · 本次星超导倍率");
    var power=charge?g.Get(WardenStarRate):factor;
    var info=h with{Units=0,IgnoreDefense=1,Delay=0};
    BlueprintNode Hit(bool extra){
      var name=title+(extra?" · 追加冰锥":"");
      var hit=ActionHit(g,name,info with{Deployable=extra},"untyped","星超导",stored:panel,coefficient:extra?Scale(g,power,.6):power);
      StrikeNodes.Show(hit,"reaction");
      g.Wire(Part(g,"skillReaction","直接星超导",n=>n.Num=1),hit,"reaction","setting");
      WardenCritical(g,hit);
      return hit;
    }
    var main=Hit(false);
    if(!charge)WardenContact(g,main,last);
    if(charge){
      const string cd="启示 · 凌跃拳治疗间隔";
      var heal=If(g,g.Op("not",Has(g,cd)),"每两秒一次",Steps(g,HaltStatus(g,cd,120),WardenHeal(g,true)));
      var next=If(g,AllTrue(g,WardenStar(g),Is(g,WardenC1)),"一命 · 下次第五段伤害提升",Steps(g,HaltStatus(g,WardenToLast,300),WardenMore(g)));
      FirstResponse(g,main,Seq(g,heal,next));
    }
    if(!last&&!charge)return Steps(g,panel,main);
    var extra=Hit(true);
    if(!charge)FirstResponse(g,extra,WardenOrb(g));
    var follow=If(g,AllTrue(g,Is(g,WardenC6),WardenActive(g),WardenStar(g)),"六命 · 启示追击",extra);
    string key=charge?WardenToCharge:WardenToLast;
    var boost=g.Cmd("skillReact","启示 · 交替强化",key+" · 本帧",.5,configure:n=>{n.HitTag="stellarconduct";n.Duration=1;});
    var add=If(g,Has(g,key),"一命 · 交替强化",boost);
    FirstResponse(g,main,Status(g,key,0));
    var seq=Seq(g,add,Steps(g,main,follow));
    if(charge)seq=Steps(g,g.Write(WardenStarRate,factor),g.Timer(h.Delay,"凌跃拳命中",seq,"independentCharacter"));
    return Steps(g,panel,seq);
  }
}
