namespace Rotation;

sealed partial class AtomicActors {
  const string DieWindow="玄掷玲珑",DieTrigger="络命丝 · 协同请求",DieGap="玄掷玲珑 · 普攻间隔",
    DieC2="二命 · 入彀者迷",DieC4="四命 · 数惠并宣",DieC6="六命 · 取舍随心",DieShots="特殊破局矢剩余数",
    DieMastermind="运筹帷幄",DieA4="妙转随心",DieFly="玄掷玲珑 · 飞行帧";
  static void LifelineGuard(SkillCanvas g,string running,string recovery){
    var fx=new AtomicEffects(g);
    var skill=g.Op("eq",fx.Actor("motionState"),fx.StateMenu("skill"));
    var active=AllTrue(g,HasFront(g),skill,InTime(g,recovery));
    var mod=g.N("constructMod","络命丝 · 疾走与收势的抗打断",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    g.Data(active,mod,"gate");
    var amount=g.Choose(InTime(g,running),g.Const(.8),g.Const(.4),"疾走减免八成，收势减免四成");
    g.Data(fx.AsPercent(amount),mod);
    var bind=g.N("bindMod","络命丝 · 抗打断",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    g.Wire(mod,bind,ModifierNodes.AddSlot(bind,"抗打断"),"effect");
    g.Wire(g.Entry("疾走阶段","init"),bind);
  }
  void Lifeline(J pkg){
    TraitSwitch(pkg,"a4",DieA4,DieA4);
    TraitSwitch(pkg,"c2","入彀者迷",DieC2);
    TraitSwitch(pkg,"c4","数惠并宣",DieC4);
    TraitSwitch(pkg,"c6","取舍随心",DieC6);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");

    const string count="络命丝 · 计入生命值加成的目标数",stored="络命丝 · 起手附加值";
    var root=new SkillCanvas(Title(1));
    root.Resource(Barb,1,1);root.Resource(DieTrigger,999999);root.Resource(DieC4,1);root.Resource(count,4);
    root.Resource(stored,1000000,0,false,true).Real=true;
    var m=root.Motion(40,new(){["burst"]=41,["dash"]=41,["jump"]=41,["swap"]=40});m.Timing.CooldownDelay=33;
    root.Data(root.Choose(ConsAt(root,1),root.Const(2),root.Const(1),"一命增加一次使用次数"),m,"initialCharges");
    var scaled=root.Op("multiply",root.Query("hp"),Ratio(root,1,0,"战技倍率"),"施放时生命值转伤害");
    const string running="络命丝 · 疾走",recovery="络命丝 · 收势";
    LifelineGuard(root,running,recovery);
    var input=Param(root,"hold_length","额外疾走帧数","0 为点按，额外延长 1 至 180 帧。标记、引爆、冷却与后续动作一起延后。");
    var duration=root.Op("min",root.Const(180),root.Op("max",root.Const(0),input),"疾走最长延长三秒");
    BlueprintNode At(int frame)=>root.Op("add",root.Const(frame),duration);
    root.Data(At(42),m,"length");root.Data(At(40),m,"queue");root.Data(At(33),m,"cooldownDelay");
    foreach(var (key,value) in m.Timing.Cancel)root.Data(At(value),m,"after_"+key);
    var run=Status(root,running,35);root.Data(At(35),run,"duration");
    var recover=Status(root,recovery,42);root.Data(At(42),recover,"duration");
    var meters=RushMeters(root);
    var virtualPath=root.Op("eq",meters,root.Const(0),"原地施放时只检测路径");
    var travel=Segment(root,"络命丝 · 记录沿途目标",root.Choose(virtualPath,SweepReach(root),meters),35);
    travel.TravelRadius=1.2;root.Data(virtualPath,travel,"traceOnly");
    var hold=root.Op("gt",duration,root.Const(0),"长按额外疾走");
    var moving=If(root,root.Op("not",hold),"仅点按采样直线路径",travel);
    var heldMark=root.Group("heldMark","长按 · 指定标记并引爆");
    var tapMark=root.Group("mark","点按 · 引爆沿途标记");
    var detonate=If(root,hold,"长按手填或点按路径",root.Invoke("heldMark"),root.Invoke("mark"));
    // Both branches refresh the same modifier. Two separate skillStat nodes
    // would incorrectly stack when alternating a tap and a hold.
    const string refresh="络命丝 · 本次有效标记";
    root.Resource(refresh,1,0,false,true);
    var hp=root.Cmd("skillStat","数惠并宣 · 提高生命值上限",DieC4,value:Scale(root,root.Get(count),.1,"每个目标提高 10%，至多四个"),
      configure:n=>{n.Who="team";n.Stat="hp%";n.Duration=1500;n.Hitlag=true;});
    var apply=If(root,Is(root,refresh),"本次四命标记生效",hp);
    var end=root.Timer(35,"疾走结束时结算",Seq(root,detonate,apply),"independent");
    root.Data(At(35),end,"delay");
    root.Chain(root.Entry("施放络命丝","begin"),root.Write(stored,scaled),run,recover,Seq(root,moving,end));
    foreach(bool held in new[]{false,true}){
      var g=held?heldMark:tapMark;
      var requested=Param(g,"marked","标记人数上限",TravelOptions.Marked.Help,-1);
      var autoLimit=held?g.Const(1):g.Choose(g.Op("gt",RushMeters(g),g.Const(0)),g.Const(128),g.Const(1),"移动点按默认标记全部接触目标");
      var limit=g.Choose(g.Op("eq",requested,g.Const(-1)),autoLimit,requested,"指定上限优先");
      var marked=g.Op("min",g.Const(128),g.Op("max",g.Const(0),limit));
      var selected=g.N("filterSet","按编号选取敌人",n=>{n.Status="stable";n.Text="player";n.Element="any";n.Num=1;});
      g.Wire(Members(g,held?"enemies":"travelContacts"),selected,"input","objects");g.Data(marked,selected,"limit");
      var each=Iterate(g,selected,"逐个引爆络命丝");
      var wave=Spell(1,0,"hydro",.5,1,0,snapshot:1,center:"current",kind:"none") with{Rate=[]};
      var hit=ActionHit(g,"络命丝",wave,"skill","元素战技",flat:g.Get(stored),candidates:Members(g,"current"));
      var mark=Steps(g,g.Add(count,1),HaltStatus(g,DieC4,1500));
      g.Wire(each,Seq(g,If(g,Is(g,DieC4),"四命 · 计入标记",mark),hit),"in","each");
      var reset=If(g,g.Op("not",InTime(g,DieC4)),"引爆时检查上次加成是否到期",g.Set(count,0));
      var any=g.N("summarize","实际标记目标数量",n=>{n.Text="count";});g.Wire(selected,any,"objects","objects");
      var valid=AllTrue(g,g.Op("gt",marked,g.Const(0)),g.Op("gt",any,g.Const(0)));
      var fire=Steps(g,each,g.Test(Is(g,count)),g.Write(refresh,g.Const(1)));
      g.Wire(g.Test(valid,"至少标记一名敌人"),Seq(g,reset,fire));
      var particle=g.Cmd("skillParticle","四枚水元素微粒","络命丝 · 产球间隔",4,configure:n=>{n.Element="hydro";n.ICD=18;n.Hitlag=true;});
      var draw=DrawReal(g,"每个目标分别判定破局");
      var breakthrough=If(g,g.Op("lt",draw,g.Const(.34)),"34% 概率取得破局",g.Set(Barb,1));
      var dice=If(g,Has(g,DieWindow),"爆发持续时引发协同",g.Add(DieTrigger,1));
      g.Respond(hit,"contact",Steps(g,particle,draw,Seq(g,breakthrough,dice)));
    }
    Bind(pkg,"skill",root,42,600);
  }
  BlueprintNode Mastermind(SkillCanvas g,BlueprintNode ordinary,HitData h){
    var empowered=h with{Element="hydro",ICD="charge",Shape="circle",Width=4,Length=0,Y=0,Rate=[]};
    var ratio=Scale(g,Ratio(g,0,0,"破局矢倍率"),1.56,"特殊破局矢倍率");
    var shot=ActionHit(g,"特殊破局矢",empowered,"charge","重击",flat:g.Op("multiply",g.Query("hp"),ratio,"生命值转伤害"));
    return If(g,Is(g,MastermindCast),"本段普攻替换为特殊破局矢",Steps(g,g.Add(DieShots,-1),shot),ordinary);
  }
  const string MastermindCast="本段普攻为特殊破局矢";
  static void DiceNormal(SkillCanvas g){
    g.Resource(DieShots,5);g.Resource(MastermindCast,1,0,false,true);
    var enabled=g.Op("and",InTime(g,DieMastermind),Is(g,DieShots),"持续中且尚有次数");
    g.Wire(g.Entry("普攻起手判断替换","begin"),g.Write(MastermindCast,g.Choose(enabled,g.Const(1),g.Const(0),"整段保持替换结果")));
  }
}
