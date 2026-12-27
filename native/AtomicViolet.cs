namespace Rotation;

sealed partial class AtomicActors {
  const string ConductCharge="诱导余震",ConductDanger="静电场力场",ConductReturn="无限的电回路",ConductDef="空间电势结界",
    ConductGuard="苍雷蓄力阶段",RosePlasma="如雨的电浆",RoseLast="前一次放电数",RoseRound="雷光轮次",RoseRefund="长按已返还次数";
  static string ArcSlot(int i)=>"lisa-conductive-stacks-"+i;
  static BlueprintNode ConductLeft(SkillCanvas g,int i){
    var n=g.N("property","此敌人第 "+i+" 层引雷的剩余帧",x=>{x.Text="gameStatusLeft";x.Stat=ArcSlot(i);});
    g.Wire(g.N("eventData","此敌人",q=>q.Text="current"),n,"object","value");return n;
  }
  static BlueprintNode ArcMark(SkillCanvas g,int i,bool apply=true,string to="current"){
    var n=g.Cmd("skillMarkEnemy",(apply?"施加":"清除")+"第 "+i+" 层引雷",ArcSlot(i),configure:q=>q.Duration=apply?900:0);
    Target(g,n,to);return n;
  }
  static BlueprintNode Conduct(SkillCanvas g){
    var a=ConductLeft(g,1);var b=ConductLeft(g,2);var c=ConductLeft(g,3);
    return If(g,g.Op("le",a,g.Op("min",b,c)),"优先使用空层或最早到期的引雷",ArcMark(g,1),
      If(g,g.Op("le",b,c),"第 2 层剩余时间更短",ArcMark(g,2),ArcMark(g,3)));
  }
  static void VioletTraits(J pkg){
    TalentFlags(pkg,("a1",ConductCharge),("a4",ConductDanger),("c1",ConductReturn),("c2",ConductDef),("c4",RosePlasma));
    var g=new SkillCanvas("脉冲的魔女");
    var foes=EnemiesIn(g,"中心位于五米内的敌人",5);
    var enter=g.Entry("切换上场","arrive");
    var full=Steps(g,ArcMark(g,1),ArcMark(g,2),ArcMark(g,3));
    var each=Iterate(g,foes,"每名敌人施加三层引雷");g.Wire(each,full,"in","each");
    g.Chain(enter,g.Test(g.Op("not",InTime(g,g.Doc.Name)),"入场间隔五秒"),Status(g,g.Doc.Name,300),each);
    AddTalent(pkg,"c6",g);
    var a=new SkillCanvas("苍雷 · 蓄力抗打断");a.Resource(ConductDef,1);
    var bonus=a.N("constructMod","蓄力阶段降低受到的削韧",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    var reduction=a.Choose(Is(a,ConductDef),a.Const(.9),a.Const(.8),"二命使剩余削韧再减半");
    a.Data(InTime(a,ConductGuard),bonus,"gate");a.Data(new AtomicEffects(a).AsPercent(reduction),bonus);
    var bind=a.N("bindMod","随角色挂载",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    a.Wire(bonus,bind,ModifierNodes.AddSlot(bind,"抗打断"),"effect");a.Wire(a.Entry("初始化","init"),bind);
    a.Observe("苍雷蓄力剩余帧",a.Query("status",ConductGuard));
    a.Observe("脉冲的魔女冷却帧",a.Query("status",g.Doc.Name));
    var main=Members(a,"primary");
    BlueprintNode count=a.Const(0);
    for(int slot=1;slot<=3;slot++){
      string name="引雷"+"一二三"[slot-1]+"剩余帧";
      var left=a.N("summarize","主目标 · "+name,n=>{n.Text="max";n.Key="gameStatusLeft";n.Stat=ArcSlot(slot);});
      a.Wire(main,left,"objects","objects");
      a.Observe(name,left);
      count=a.Op("add",count,a.Choose(a.Op("gt",left,a.Const(0)),a.Const(1),a.Const(0)));
    }
    a.Observe("主目标引雷层数",count);
    AddTalent(pkg,"innate",a);
  }
  void VioletArc(SkillCanvas g,BlueprintNode m,CastData p){
    FlagInputs(g,ConductReturn,ConductDef);
    g.Resource(RoseRefund,5,0,false,true);
    var held=g.Op("eq",Param(g,"hold","长按苍雷","1 为长按消耗引雷，0 为点按施加引雷。"),g.Const(1));
    void T(string key,int tap,int hold){
      if(key.StartsWith("after_"))m.Timing.Cancel.TryAdd(key[6..],tap);
      g.Data(g.Choose(held,g.Const(hold),g.Const(tap)),m,key);
    }
    T("length",40,143);T("queue",20,116);T("cooldown",60,960);T("cooldownDelay",17,114);
    T("after_attack",37,143);T("after_charge",38,138);T("after_burst",40,138);T("after_dash",35,116);T("after_jump",20,117);T("after_swap",20,117);
    var tap=ActionHit(g,"苍雷 · 点按",p.Hits[0],"skill","苍雷");
    // Only the initial orb deals damage. Each other direct contact and
    // each eligible reaction produces a single, non-recursive status radius.
    const int arc=17;
    StrikeNodes.Show(tap,"payload");g.Data(g.Const(arc,"点按苍雷标记"),tap,"payload");
    BlueprintNode Spread(string center,double radius,string title){
      var nearby=EnemiesIn(g,title,radius,center);nearby.Overlap=true;
      var spread=Iterate(g,nearby,"逐个施加引雷");
      g.Wire(spread,Conduct(g),"in","each");return spread;
    }
    var primary=g.N("containsObject","直接选中的主目标");
    g.Wire(Members(g,"primary"),primary,"objects","objects");
    g.Wire(g.N("eventData","当前命中目标",n=>n.Text="current"),primary,"object","value");
    var bounce=If(g,g.Op("not",primary),"副目标传导一次",Spread("current",1,"副目标周围 1 米"));
    g.Respond(tap,"contact",If(g,g.N("skillActive","丽莎在场"),"点按施加引雷",Seq(g,Conduct(g),bounce)));
    var ev=Watch(g,"reaction","点按触发元素反应");
    var fromArc=g.Op("eq",FieldNumber(g,ev,"attackPayload","来源攻击标记"),g.Const(arc,"点按苍雷标记"));
    var reaction=g.Op("or",g.N("eventKey","超载",n=>n.Key="overload"),g.N("eventKey","超导",n=>n.Key="superconduct"));
    var valid=AllTrue(g,OwnSource(g,ev),fromArc,reaction,Property(g,ev,"isEnemy"),g.N("skillActive","丽莎仍在场"));
    g.Chain(ev,g.Test(valid,"仅点按苍雷触发的超载或超导"),Spread("victim",3,"反应范围内 3 米"));
    var foes=EnemiesIn(g,"开始长按时中心位于十米内的敌人",10);
    var each=Iterate(g,foes,"对每名目标分别施放");
    var h=p.Hits[0] with{Delay=117,ICD="none",IcdTag=null,IcdGroup=null,Units=2,Center="current",Width=.2};
    var hold=ActionHit(g,"苍雷 · 长按",h,"skill","苍雷",rate:g.Const(0,"命中时按各目标引雷层数取倍率"),keepCallbacks:true);
    var stacks=Enumerable.Range(1,3).Select(i=>g.Choose(g.Op("gt",ConductLeft(g,i),g.Const(0)),g.Const(1),g.Const(0))).Aggregate((a,b)=>g.Op("add",a,b));
    BlueprintNode rate=TalentBy(g,1,1,"零层倍率");
    for(int i=1;i<=3;i++)rate=g.Choose(g.Op("ge",stacks,g.Const(i)),TalentBy(g,1,i+1,i+" 层倍率"),rate);
    var mult=g.Cmd("skillHitRate","按引雷层数结算本次苍雷",value:rate);
    g.Respond(hold,"before",Steps(g,mult,ArcMark(g,1,false),ArcMark(g,2,false),ArcMark(g,3,false)));
    var recover=g.Timer(24,"0.4 秒后回能",If(g,g.N("skillActive","丽莎仍在前台"),"前台领取",g.Cmd("skillEnergy","回复两点元素能量",ConductReturn,2)),"independentCharacter");
    var quota=AllTrue(g,Is(g,ConductReturn),g.Op("lt",g.Get(RoseRefund),g.Const(5)));
    var extra=If(g,quota,"一命至多回复十点能量",Steps(g,g.Add(RoseRefund,1),recover));
    var ball=g.Cmd("skillParticle","长按五枚雷微粒","苍雷",5,configure:n=>{n.Element="electro";n.Hitlag=true;n.ICD=12;});
    g.Respond(hold,"contact",Seq(g,extra,ball));g.Wire(each,hold,"in","each");
    var guard=GiveStat(g,ConductDef,"def%",g.Const(.25),126);guard.Hitlag=false;
    var longCast=Steps(g,Status(g,ConductGuard,117),Seq(g,If(g,Is(g,ConductDef),"二命增加防御",guard),each));
    g.Wire(g.Entry("准备苍雷","begin"),If(g,held,"选择长按或点按",longCast,tap));
  }
  static BlueprintNode CaptureOrder(SkillCanvas g,BlueprintNode items,string label,bool shuffled=false){
    var take=g.N("snapshotSet",label,n=>n.Rotate=shuffled);g.Wire(items,take,"input","objects");return take;
  }
  static BlueprintNode SizeOf(SkillCanvas g,BlueprintNode collection,string label){
    var n=g.N("summarize",label,x=>{x.Text="count";x.Key="element";});
    g.Wire(collection,n,"objects","objects");return n;
  }
  static BlueprintNode RoseBolts(SkillCanvas g,BlueprintNode targets,BlueprintNode strike){
    var enemies=CaptureOrder(g,targets,"敌人随机顺序",true);
    var fewer=g.Op("lt",SizeOf(g,enemies,"范围内敌人数"),g.Const(3));
    var other=WithinRange(g,"enemyGadgets","范围内可选取的战斗物件",7);
    var props=CaptureOrder(g,other,"战斗物件随机顺序",true);
    var all=g.N("combineSet","敌人优先，不足时由战斗物件补足",n=>n.Text="union");
    g.Wire(enemies,all,"left","objects");g.Wire(props,all,"right","objects");
    var size=SizeOf(g,all,"候选数量");var prev=g.Get(RoseLast);
    var first=Same(g,RoseRound,0);
    var draw=DrawReal(g,"放电数量抽样");
    var two=g.Choose(g.Op("lt",draw,g.Choose(first,g.Const(.6),g.Const(.15))),g.Const(1),g.Const(2),"两个候选");
    var initial=g.Choose(g.Op("lt",draw,g.Const(.55)),g.Const(1),g.Const(2),"首轮至多放出两道雷电");
    var cut1=ByTier(g,prev,"只放一道的概率",.2,.25,.5);
    var cut2=ByTier(g,prev,"至多放两道的概率",.7,.75,1);
    var follow=g.Choose(g.Op("lt",draw,cut1),g.Const(1),g.Choose(g.Op("lt",draw,cut2),g.Const(2),g.Const(3)),"根据前轮计算放电数");
    var many=g.Choose(g.Op("or",first,Same(g,RoseLast,0)),initial,follow);
    var choose=If(g,g.Op("ge",size,g.Const(2)),"有多个候选时进行抽样",
      Steps(g,draw,g.Write(RoseLast,g.Choose(g.Op("eq",size,g.Const(2)),two,many))),g.Write(RoseLast,size));
    var each=Iterate(g,all,"按抽取顺序放出闪电");var use=g.N("lt","不超过本次放电数");
    g.Wire(each,use,"a","index");g.Data(g.Get(RoseLast),use,"b");
    g.Wire(each,If(g,use,"放出本轮闪电",strike),"in","each");
    return Steps(g,enemies,ChainParts(g,If(g,fewer,"不足三个敌人",props),choose,g.Add(RoseRound,1),each));
  }
  void LightningRose(SkillCanvas g,CastData p){
    FlagInputs(g,ConductDanger,RosePlasma);g.Resource(RoseLast,3);g.Resource(RoseRound,30,0,false,true);
    var open=ActionHit(g,"蔷薇的雷光 · 展开",p.Hits[0],"burst","展开");
    var saved=Part(g,"skillCaptureStats","展开前一帧记录面板");
    var hit=ActionHit(g,"蔷薇的雷光 · 放电",p.Hits[1] with{Center="current"},"burst","放电",stored:saved,keepCallbacks:true);
    var weaken=g.Cmd("skillDefense","蔷薇的雷光 · 降低该目标防御力",ConductDanger,-.15,configure:n=>{n.Duration=600;n.Hitlag=true;});
    Target(g,weaken,"current");g.Respond(hit,"contact",If(g,Is(g,ConductDanger),"静电场力场",weaken));
    var targets=EnemiesIn(g,"蔷薇雷光的七米范围",7);
    var pulse=If(g,Is(g,RosePlasma),"四命多重放电",RoseBolts(g,targets,hit),RandomPick(g,targets,"随机选择一个敌人",hit));
    var clock=PulseTask(g,"每半秒放电",64,30,30,pulse);
    // Each discharge retains its order ahead of later Electro-Charged ticks.
    clock.KeepOrder=true;
    g.Observe("如雨的电浆上次放电数",g.Get(RoseLast));
    g.Chain(saved,clock);
    g.Chain(g.Entry("施放蔷薇的雷光","begin"),open,g.Timer(55,"放电面板快照",saved,"independent"));
  }
}
