namespace Rotation;

sealed partial class AtomicActors {
  const string GrassMode="越祓草轮",GrassA4="安心之所",GrassWide="割舍怜悯之心",GrassLong="割舍侥幸之心",
    GrassSpark="割舍封闭之心",GrassSave="割舍软弱之心",GrassGuard="割舍软弱之心 · 免死间隔",GrassBoost="割舍软弱之心 · 精通间隔";
  static void GrassParticle(SkillCanvas g,BlueprintNode hit){
    var roll=DrawReal(g,"每次攻击首次命中时独立判定");
    var drop=g.Cmd("skillParticle","获得一颗雷元素微粒","越祓草轮与雷草标",1,configure:n=>n.Element="electro");
    FirstResponse(g,hit,Steps(g,roll,If(g,g.Op("lt",roll,g.Const(.45)),"四成五概率",drop)));
  }
  void GrassTraits(J pkg){
    TalentFlags(pkg,("a4",GrassA4),("c1",GrassWide),("c2",GrassLong));
    var g=new SkillCanvas(GrassSpark);
    var ev=Watch(g,"damage","草轮期间场上角色命中");
    var active=AllTrue(g,Property(g,ev,"isActive","source"),TypeIs(g,"normal","charge","plunge"),
      InTime(g,GrassMode),g.Op("not",InTime(g,GrassSpark)));
    var h=casts.Value[id]["skill"].Hits[0] with{Delay=5,Snapshot=5,Width=2,Center="target",Poise=0,Rate=[],Kind="none",ICD="none"};
    var hit=ActionHit(g,"雷草标",h,"skill","雷草标",rate:g.Const(0),flat:Scale(g,g.Query("hp"),.097,"忍的生命上限转化"));
    g.Chain(ev,g.Test(active,"普攻、重击或下落攻击，每五秒一次"),HaltStatus(g,GrassSpark,300),hit);
    GrassParticle(g,hit);
    AddTalent(pkg,"c4",g);
    var c=new SkillCanvas(GrassSave);
    var before=Watch(c,"beforeLoss","即将受伤");
    var protect=c.Cmd("skillSurvive","承受致命伤害时保留一点生命值",fallback:1,configure:n=>n.Duration=0);
    c.Chain(before,c.Test(AllTrue(c,OwnSource(c,before),c.Op("not",InTime(c,GrassGuard))),"本人免死就绪"),
      protect,Status(c,GrassGuard,3600));
    var loss=Watch(c,"afterLoss","实际扣除生命后");
    var previous=ReadField(c,loss,"previous","扣除前生命值");
    var threshold=Scale(c,ReadField(c,loss,"maxHP","本次生命上限"),.25,"四分之一生命上限");
    var hp=new AtomicEffects(c).Actor("currentHP");
    var crossed=AllTrue(c,OwnSource(c,loss),c.Op("ge",previous,threshold),
      c.Op("lt",hp,threshold),c.Op("gt",hp,c.Const(0)),c.Op("not",InTime(c,GrassBoost)));
    c.Chain(loss,c.Test(crossed,"忍的生命值降至 25% 以下"),Status(c,GrassBoost,3600),
      GiveStat(c,GrassSave,"em",c.Const(150),900));
    AddTalent(pkg,"c6",c);
  }
  void GrassSkill(SkillCanvas root,CastData p){
    FlagInputs(root,GrassA4,GrassLong);
    var g=root.Cue("cost","越祓草轮 · 损耗生命值",0,false,"cast","施放");
    var current=new AtomicEffects(g).Actor("currentHP");
    var baseHP=Scale(g,g.Query("hp"),.2,"最低保留生命值");
    var available=g.Op("max",g.Const(0),g.Op("subtract",current,baseHP),"允许损耗的生命值");
    var loss=g.Op("min",available,Scale(g,current,.3,"当前生命值的 30%"),"实际损耗");
    var drain=g.Cmd("skillDrain","生命值损耗",GrassMode,value:loss,configure:n=>n.Who="self");
    var strike=ActionHit(g,"越祓雷草之轮",p.Hits[0],"skill",GrassMode,flat:g.Choose(Is(g,GrassA4),Scale(g,g.Query("em"),.25,"施放时精通的 25%"),g.Const(0),"安心之所"));
    Seq(g,If(g,g.Op("gt",available,g.Const(0)),"高于生命下限",drain),strike);
    g=root.Cue("ring","越祓草轮 · 跟随前台",23,false,"cast","施放");
    var a4=Is(g,GrassA4);
    var hp=g.Op("multiply",g.Query("hp"),Ratio(g,1,0,"治疗倍率"),"生命值转化");
    var bonus=g.Choose(a4,Scale(g,g.Query("em"),.75,"精通转治疗"),g.Const(0),"天赋治疗提升");
    var amount=g.Op("add",hp,Ratio(g,1,1,"固定回复"),"基础回复");
    var heal=Healing(g,"越祓草轮 · 治疗",g.Op("add",amount,bonus,"治疗量"),"active");
    var flat=g.Choose(a4,Scale(g,g.Query("em"),.25,"精通转伤害"),g.Const(0),"天赋伤害提升");
    var pulse=ActionHit(g,"越祓草轮 · 伤害",p.Hits[1] with{At=0},"skill",GrassMode,flat:flat,keepCallbacks:true);
    GrassParticle(g,pulse);
    var ring=Status(g,GrassMode,720);
    var timer=PulseTask(g,"每 90 帧伤害与治疗，含最后一轮",90,90,8,Steps(g,pulse,heal));
    var times=g.Choose(Is(g,GrassLong),g.Const(10),g.Const(8),"二命延长三秒");
    g.Data(times,timer,"count");g.Data(Scale(g,times,90,"草轮持续帧"),ring,"duration");
    g.Wire(ring,timer);
  }
  void GrassBurst(SkillCanvas root,CastData p){
    root.Resource(GrassWide,1);
    var g=root.Cue("rite","施放时按剩余生命值选取攻击段数",0,false,"rite","御咏鸣神刈山祭");
    var radius=g.Choose(Is(g,GrassWide),g.Const(6),g.Const(4),"一命扩大范围");
    var low=g.Op("le",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5),"生命值至多一半");
    var delayed=new List<BlueprintNode>();var cast=new List<BlueprintNode>();
    for(int i=0;i<12;i++){
      var hit=ActionHit(g,"结界放电 · 第 "+(i+1)+" 段",p.Hits[0] with{Delay=50+17*i},"burst","结界放电",radius:radius);
      (i<7?cast:delayed).Add(hit);
    }
    cast.Add(If(g,low,"低生命值时追加五段",Steps(g,[..delayed])));
    g.Chain([..cast]);
  }
}
