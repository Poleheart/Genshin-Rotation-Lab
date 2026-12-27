namespace Rotation;

sealed partial class AtomicActors {
  const string FlagTrick="务守本真",FlagVariety="莫从恒蹊",FlagFast="飞身趟马",FlagBonus="诸般切末",
    FlagSpeed="庄谐并举",FlagRaise="飞云旗阵",FlagRoll="一段蓄力产球数";
  static void OperaTraits(J pkg){
    TalentFlags(pkg,("a1",FlagTrick),("a4",FlagVariety),("c1",FlagFast),("c2",FlagBonus),("c6",FlagSpeed));
    var g=new SkillCanvas("昇堂吊云");
    var ev=Watch(g,"reaction","触发结晶或月结晶");
    var yes=g.Op("or",g.N("eventKey","结晶",n=>n.Key="crystallize"),g.N("eventKey","月结晶",n=>n.Key="lunarcrystallize"));
    g.Chain(ev,g.Test(AllTrue(g,OwnSource(g,ev),Property(g,ev,"isEnemy"))),g.Test(yes),GiveStat(g,g.Doc.Name,"def%",g.Const(.2),720));
    AddTalent(pkg,"c4",g);
  }
  void OperaSkill(SkillCanvas g,BlueprintNode motion,CastData p){
    FlagInputs(g,FlagTrick,FlagFast);g.Resource(FlagRoll,3,0,false,true);
    const string guard="务守本真 · 受击窗口",rank="旋云开相 · 本次蓄力段数",step="旋云开相 · 反击起手",cost="旋云开相 · 冷却计时",resolve="旋云开相 · 伤害计时";
    g.Resource(rank,2,0,false);g.Resource(step,18,0,false);
    var choice=Param(g,"perfect","精准格挡","留空或 −1 自动判定，点按前 12 帧、长按前 18 帧受击时触发。0 禁止，1 解锁务守本真后立即反击。",-1);
    var perfect=g.Op("and",Is(g,FlagTrick),g.Op("eq",choice,g.Const(1)));
    var hold=g.Op("min",g.Const(2),g.Op("max",g.Const(0),Param(g,"hold","蓄力等级","0 点按，1 一段蓄力，2 二段蓄力。")));
    var anim=g.Choose(perfect,g.Const(0),hold,"动作等级");
    var level=g.Choose(perfect,g.Const(2),hold,"初始蓄力档位");
    var charged=g.Op("ge",anim,g.Const(1));
    BlueprintNode Phase(int a,int b,int c)=>g.Choose(g.Op("ge",anim,g.Const(2)),g.Const(c),g.Choose(charged,g.Const(b),g.Const(a)));
    motion.Timing.LiveCancel=true;
    g.Data(Phase(62,97,141),motion,"length");g.Data(Phase(48,85,129),motion,"queue");
    var offset=g.Op("subtract",g.Get(step),g.Const(1),"长按至反击的帧数");
    foreach(var (key,t) in new Dictionary<string,(int,int,int)>{{"attack",(62,96,140)},{"dash",(49,85,129)},{"jump",(48,85,129)},{"swap",(59,95,138)},
      {"burst",(62,97,141)},{"skill",(62,97,141)},{"charge",(62,97,141)},{"walk",(62,97,141)}}){
      motion.Timing.Cancel.TryAdd(key,p.Length);
      var interrupt=g.Op("add",offset,g.Const(t.Item1),"受击后转为点按动作");
      g.Data(g.Choose(Is(g,step),interrupt,Phase(t.Item1,t.Item2,t.Item3)),motion,"after_"+key);
    }
    g.Data(g.Const(0,"释放前另行启动冷却"),motion,"cooldown");
    var when=Phase(13,50,93);
    var hp=g.Op("add",g.Op("multiply",g.Query("hp"),Ratio(g,1,3,"护盾生命值比例")),Ratio(g,1,4,"固定护盾值"));
    var shield=g.Cmd("skillShield","旋云开相 · 蓄力护盾","旋云开相",value:hp,configure:n=>{n.Duration=13;n.ShieldElement="geo";});
    g.Data(when,shield,"duration");
    var fire=g.Group("flourish","旋云开相 · 按实际蓄力档位反击");
    BlueprintNode Stage(int i){
      var h=p.Hits[0] with{Width=4+i*2,Halt=3.6+i*1.8,Units=i==2?4:2,Rate=AtomicGrowth.Talent(id,1,i),Delay=0,Snapshot=0};
      var hit=ActionHit(fire,i==0?"旋云开相":"旋云开相 · "+i+" 段蓄力",h,"skill","旋云开相");
      var count=i==1?fire.Get(FlagRoll):fire.Const(i==2?3:2);
      FirstResponse(fire,hit,fire.Cmd("skillParticle","生成岩元素微粒","战技产球",value:count,configure:n=>{n.Element="geo";n.ICD=18;n.Hitlag=true;}));
      return hit;
    }
    If(fire,fire.Op("ge",fire.Get(rank),fire.Const(2)),"二段蓄力",Stage(2),If(fire,Is(fire,rank),"一段蓄力",Stage(1),Stage(0)));
    var cd=g.Group("cooldown","飞身趟马 · 启动冷却");
    cd.Cmd("skillUseCD","战技冷却","skill",value:cd.Choose(Is(cd,FlagFast),cd.Const(443),cd.Const(540)));
    BlueprintNode Schedule(BlueprintNode at,BlueprintNode ready){
      var cooldown=g.Timer(11,"启动战技冷却",g.Invoke("cooldown"),"owner",cost);
      g.Data(ready,cooldown,"delay");
      var strike=g.Timer(13,"蓄力结束时反击",g.Invoke("flourish"),"owner",resolve);
      g.Data(at,strike,"delay");return Steps(g,cooldown,strike);
    }
    var roll=DrawReal(g,"一段蓄力开始时决定微粒数");
    var draw=If(g,g.Op("eq",level,g.Const(1)),"一段蓄力",Steps(g,roll,g.Write(FlagRoll,g.Choose(g.Op("lt",roll,g.Const(.5)),g.Const(2),g.Const(3)))));
    var track=Status(g,guard,12);
    g.Data(Phase(12,18,18),track,"duration");
    var watch=If(g,AllTrue(g,Is(g,FlagTrick),g.Op("lt",choice,g.Const(0))),"受击可完成蓄力",track);
    g.Chain(g.Entry("施放旋云开相","begin"),g.Set(step,0),g.Write(rank,level),shield,
      Seq(g,draw,Seq(g,watch,Schedule(when,Phase(11,48,90)))));
    var ev=Watch(g,"incoming","格挡窗口内受击");
    var legal=AllTrue(g,InTime(g,guard),HasFront(g),Property(g,ev,"isSelf","target"));
    var age=g.Query("actionAge");
    var resize=g.Cmd("skillResizeAction","改为点按收尾",value:g.Op("add",age,g.Const(62)));
    g.Data(g.Op("add",age,g.Const(48)),resize,"icd");
    var release=Steps(g,g.Write(step,g.Op("add",age,g.Const(1))),resize,
      g.Cmd("skillSetShieldLife","命中时收盾","旋云开相",configure:n=>n.Duration=13),Schedule(g.Const(13),g.Const(11)));
    g.Chain(ev,g.Test(legal,"自身受击且仍在前台"),Status(g,guard,0),g.Set(rank,2),If(g,charged,"长按时提前反击，点按时保留原时点",release));
  }
  void OperaBurst(SkillCanvas root,CastData p){
    FlagInputs(root,FlagVariety,FlagBonus,FlagSpeed);
    var g=root.Cue("banner","飞云旗阵 · 首击与授旗",35,true,"banner","飞云旗阵");
    var first=ActionHit(g,"破嶂见旌仪",p.Hits[0],"burst","爆发首击");
    var grant=new List<BlueprintNode>{first,MemberMark(g,FlagRaise,720,"team")};
    var boost=AttackBuff(g,"二命 · 队伍普攻增伤","dmg%","normal",g.Const(.15),720,"team");
    grant.Add(If(g,Is(g,FlagBonus),"普攻伤害提升",boost));
    var hit=Watch(root,"beforeHit","普通攻击结算前");
    var owner=Property(root,hit,"id","source");
    var variety=new AtomicEffects(root).Team("distinct","element","队伍元素种类");
    var extra=ByTier(root,variety,"元素种类额外倍率",.025,.05,.075,.115);
    var rate=root.Op("add",Ratio(root,2,0,"防御力转化倍率"),root.Choose(Is(root,FlagVariety),extra,root.Const(0)));
    var amount=root.Op("multiply",root.Query("def"),rate,"云堇的实时防御力转化");
    BlueprintNode grantHit=null;
    for(int i=4;i>=1;i--){
      string key=FlagRaise+" · 队员 "+i;
      root.Resource(key,30);
      var exists=g.Op("gt",SizeOf(g,RoyalMember(g,i),"队员 "+i+" 是否在队"),g.Const(0));
      grant.Add(g.Write(key,g.Choose(exists,g.Const(30),g.Const(0))));
      root.Observe(key+"剩余次数",root.Choose(HasMemberMark(root,RoyalMember(root,i),FlagRaise),root.Get(key),root.Const(0)));
      var speed=GiveStat(g,key,"atkspd%",g.Choose(Is(g,key),g.Const(.12),g.Const(0)),720);
      g.Wire(RoyalMember(g,i),speed,"objects","objects");grant.Add(If(g,Is(g,FlagSpeed),"六命 · 提升队员攻速",speed));
      var add=root.Cmd("skillHitFlat","提高本次普攻基础伤害",value:amount);
      var use=Steps(root,root.Test(Is(root,key),"还有旗阵次数"),add,root.Add(key,-1));
      grantHit=If(root,root.Op("eq",owner,root.Const(i)),"队员 "+i,use,grantHit);
    }
    ChainParts(g,[..grant]);
    root.Chain(hit,root.Test(TypeIs(root,"normal")),root.Test(MarkOf(root,hit,FlagRaise),"命中来源持有旗阵"),grantHit);
  }
}
