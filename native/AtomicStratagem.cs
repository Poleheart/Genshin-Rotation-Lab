namespace Rotation;

sealed partial class AtomicActors {
  const string Strategy="奇谋",Joy="欢悦",Contest="争胜",RideHigh="乘兴",RideWait="乘兴 · 冷却",JoyWait="欢悦 · 命中间隔",
    RivalWait="争胜 · 队友独立间隔",BladeReady="破邪之刃",BladeWait="破邪之刃 · 冷却",StratagemRefund="欢歌 · 待返还能量",
    Longer="下一次镂骨彻心延长奇谋",LongerWait="欢悦 · 延长冷却",ContestSpent="本次争胜",ContestPaid="本次命中已结算",
    StratagemBladeShare="破邪之刃触发次数",StratagemMagic="魔导秘仪触发次数",StratagemA1="禁问的训诫",StratagemC1="往昔微风",StratagemC2="凡飞翔者",StratagemC4="爱若流光",StratagemC6="身沦魂销";
  static void StratagemVars(SkillCanvas g){
    g.Resource(StratagemBladeShare,99999);g.Resource(StratagemMagic,99999);
    g.Resource(Joy,100);g.Resource(Contest,300);g.Resource(Stage,5);
    FlagInputs(g,Longer,StratagemC1,StratagemC2,StratagemC4,StratagemC6);
    foreach(var n in g.Doc.Nodes.Where(n=>n.Type=="skillVar"&&n.Shared))n.Exposed=false;
  }
  static BlueprintNode ContestCap(SkillCanvas g)=>g.Choose(Is(g,StratagemC1),g.Const(300),g.Const(100),"争胜上限");
  static BlueprintNode CanSlash(SkillCanvas g)=>g.Op("lt",g.Get(Stage),g.Choose(Is(g,StratagemC6),g.Const(5),g.Const(3),"本次奇谋次数上限"));
  static BlueprintNode InStrategy(SkillCanvas g,string key)=>g.Choose(Has(g,Strategy),g.Get(key),g.Const(0),"离开奇谋清零");
  static BlueprintNode ContestPayment(SkillCanvas g){
    var manual=Param(g,"points","争胜校准","留空或填 0 自动读取争胜。正数覆盖本次读数，最多取上限。");
    return g.Choose(g.Op("gt",manual,g.Const(0)),g.Op("min",manual,ContestCap(g)),InStrategy(g,Contest),"按当前争胜或校准值结算");
  }
  const string RideRank="本次攻击的战技等级";
  static BlueprintNode StratagemRank(SkillCanvas g){
    var rank=g.Op("add",g.Query("rankSkill"),g.Choose(InTime(g,RideHigh),g.Const(1),g.Const(0)),"乘兴期间战技等级提高一级");
    return g.Op("min",rank,g.Const(15));
  }
  BlueprintNode StratagemRate(SkillCanvas g,int row,string name,bool cast=false){
    var rate=Ratio(g,1,row,name);
    g.Data(cast?g.Get(RideRank):StratagemRank(g),rate,"level");return rate;
  }
  void StratagemContact(SkillCanvas g,BlueprintNode launch,string tag){
    var award=g.Change(Joy,StratagemRate(g,tag=="charge"?14:13,tag=="charge"?"重击获得欢悦":"普通攻击获得欢悦"));
    var ready=AllTrue(g,CanSlash(g),g.Op("not",InTime(g,JoyWait)));
    var joy=If(g,ready,"每 6 帧至多获得一次欢悦",Steps(g,Status(g,JoyWait,6),award));
    var hit=Shot(g,BladeReady,"cryo","untyped",g.Const(5,"攻击力的 500%"),radius:2.5,primary:true);
    var blade=If(g,InTime(g,BladeReady),"触发破邪之刃",Steps(g,Status(g,BladeReady,0),hit,g.Add(StratagemBladeShare,1)));
    const string particle="奇谋 · 冰元素微粒";
    var drop=g.Cmd("skillParticle","命中生成冰元素微粒",particle,value:Expose(g,"微粒数量",1),configure:n=>{n.Element="cryo";n.Duration=0;});
    var give=If(g,g.Op("not",InTime(g,particle)),"每 120 帧至多产球一次",Steps(g,Status(g,particle,120),drop));
    FirstResponse(g,launch,Steps(g,g.Test(Has(g,Strategy),"仍处于奇谋"),ChainParts(g,give,joy,blade)));
  }
  static BlueprintNode StancePoise(SkillCanvas g,string name,int percent=50,BlueprintNode gate=null){
    var mount=g.N("bindMod",name+" · 抗打断",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    var mod=g.N("constructMod",name+" · 受到削韧降低",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    g.Data(gate??Has(g,name),mod,"gate");g.Data(new AtomicEffects(g).Percent(percent,"受到削韧降低"),mod);
    g.Wire(mod,mount,ModifierNodes.AddSlot(mount,name),"effect");
    return mount;
  }
  static void StratagemTalents(J pkg){
    foreach(var (slot,key) in new[]{("a1",StratagemA1),("c1",StratagemC1),("c2",StratagemC2),("c4",StratagemC4),("c6",StratagemC6)})
      TraitSwitch(pkg,slot,key,key,false);
    Plus(pkg,3,"skill");Plus(pkg,5,"burst");
    var g=new SkillCanvas("兴尽且去来 · 奇谋与争胜");StratagemVars(g);g.Resource(StratagemA1,1).Exposed=false;
    var enable=If(g,AstralWitch(g),"魔女的课题",g.Cmd("skillEnable","计入魔导角色","hexerei"));
    g.Chain(g.Entry("常驻能力","init"),StancePoise(g,Strategy),enable);
    // A single timed modifier per recipient. An E and a Q with separate
    // attack nodes would otherwise stack instead of refreshing the timer.
    g.Chain(g.Entry("战技与爆发共同刷新魔导秘仪","change",variable:StratagemMagic),
      AttackBuff(g,"魔导秘仪 · 普通攻击","dmg%","normal",g.Const(.4),360),
      AttackBuff(g,"魔导秘仪 · 重击","dmg%","charge",g.Const(.4),360));
    var em=GiveStat(g,BladeReady+" · 其他角色元素精通","em",g.Const(200),480);
    Target(g,em,"others");
    g.Wire(g.Entry("普攻与重击共同刷新精通","change",variable:StratagemBladeShare),em);
    var damage=Watch(g,"damage","队友造成伤害");
    var amount=FieldNumber(g,damage,"amount","实际伤害值");
    var valid=AllTrue(g,Has(g,Strategy),g.Op("not",OwnSource(g,damage)),g.Op("gt",amount,g.Const(0)),
      g.Op("not",g.Op("gt",MarkOf(g,damage,RivalWait,true),g.Const(0))));
    var mark=MemberMark(g,RivalWait,6,"source");mark.Hitlag=false;
    BlueprintNode Enough(double factor)=>g.Op("ge",amount,Scale(g,g.Query("baseAtk"),factor),"不少于基础攻击力的 "+factor+" 倍");
    var gain=g.Choose(Enough(10),g.Const(20),g.Const(1),"伤害档位");
    var extra=g.Choose(AllTrue(g,Is(g,StratagemA1),Enough(30)),g.Const(60),g.Const(0),"禁问的训诫 · 额外争胜");
    var points=g.Op("multiply",g.Op("add",gain,extra),g.Choose(Is(g,StratagemC1),g.Const(5),g.Const(1)),"一命 · 获得量提高");
    g.Chain(damage,g.Test(valid,"奇谋期间每位队友每 6 帧至多一次"),mark,
      g.Write(Contest,g.Op("min",ContestCap(g),g.Op("add",g.Get(Contest),points),"争胜不超过上限")));
    g.Chain(g.Entry("退场解除奇谋","swap"),Status(g,Strategy,0),g.Set(Joy,0),g.Set(Contest,0),g.Set(Stage,0),g.Set(Longer,0));
    foreach(string key in new[]{Joy,Contest,Stage})g.Observe(key,InStrategy(g,key));
    foreach(string key in new[]{Strategy,RideHigh})g.Observe(key+"剩余帧",g.Op("max",g.Const(0),g.Query("status",key)));
    var self=g.Query("rankSkill");
    BlueprintNode Matches(string prop){
      var rank=g.N("summarize","队友最高"+SharedNodes.Properties[prop],n=>{n.Text="max";n.Key=prop;});
      Target(g,rank,"others");
      return g.Op("ge",g.Op("add",rank,g.Const(1),"等级索引换算为等级"),self);
    }
    var equal=AllTrue(g,g.Op("gt",Count(g,"others"),g.Const(0)),g.Op("or",Matches("normal"),g.Op("or",Matches("skill"),Matches("burst"))));
    var ride=Status(g,RideHigh,540);
    g.Data(g.Choose(equal,g.Const(900),g.Const(540),"队友任一天赋达到条件则延长 6 秒"),ride,"duration");
    g.Chain(g.Entry("施放战技","preSkill"),g.Test(g.Op("not",InTime(g,RideWait)),"每 18 秒至多一次"),Status(g,RideWait,1080),ride);
    AddTalent(pkg,"innate",g);
    var four=new SkillCanvas("戏言的杰作");
    var rx=Watch(four,"reaction","队友触发冰元素相关反应");
    BlueprintNode Ice(string port){
      var match=four.N("eventElement","参与反应的元素为冰",n=>n.Element="cryo");four.Wire(rx,match,"elementId","field."+port);return match;
    }
    var teammate=GiveStat(four,"戏言的杰作 · 队友","atk%",four.Const(.15),480);Target(four,teammate,"source");
    four.Chain(rx,four.Test(AllTrue(four,Has(four,Strategy),four.Op("not",OwnSource(four,rx)),four.Op("or",Ice("bonusElementA"),Ice("bonusElementB"))),"奇谋期间由其他角色触发"),
      teammate,GiveStat(four,"戏言的杰作 · 自身","atk%",four.Const(.15),480));
    AddTalent(pkg,"a4",four);
  }
}
