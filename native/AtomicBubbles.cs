namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode HoldBubble(SkillCanvas g)=>Param(g,"hold","蓄力等级","0 点按，1 短按蓄力，2 完整蓄力。");
  static Func<int,int,int,string,BlueprintNode> BubbleTiming(SkillCanvas g){
    var stage=HoldBubble(g);
    var large=g.Op("eq",stage,g.Const(2),"二级蓄力");
    var medium=g.Op("eq",stage,g.Const(1),"一级蓄力");
    return (a,b,c,title)=>g.Choose(large,g.Const(c),g.Choose(medium,g.Const(b),g.Const(a)),title);
  }
  static BlueprintNode BubbleDrops(SkillCanvas g){
    BlueprintNode One(int i)=>SpawnWater(g,i,Disk(g,"源水之滴 · 生成位置 "+(i+1),.3,1),g.Const(0),g.Const(1.5),2,
      k=>"源水之滴 · 水疗 "+(k+1));
    return Seq(g,One(0),One(1),"产生两枚源水之滴");
  }
  void BubbleTreatment(J pkg){
    HydroDash(pkg);Injection(pkg);Convalescence(pkg);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");
    var root=new SkillCanvas(Title(1));
    root.Resource(BubbleRecover,64);root.Resource(BubbleHealing,999999);
    root.Resource(BubbleTier,2,0,false,true);root.Resource(BubbleParticle,1,0,false,true);
    root.Resource(BubbleForce,10000000,0,false,true).Real=true;
    var m=root.Motion(39,new(){["attack"]=39,["charge"]=40,["walk"]=40});
    var t=BubbleTiming(root);
    root.Data(t(41,56,89,"动作总帧"),m,"length");root.Data(t(39,56,89,"排队帧"),m,"queue");
    root.Data(t(16,40,66,"冷却起算"),m,"cooldownDelay");
    root.Data(t(39,56,89,"接普通攻击"),m,"after_attack");root.Data(t(40,56,89,"接蓄力攻击"),m,"after_charge");
    root.Data(t(40,56,86,"接行走"),m,"after_walk");
    var g=root.Cue("bounce","弹跳水疗法 · 发射与弹跳",0,false,"bubbles","元素战技");
    var tick=BubbleTiming(g);
    var panel=Part(g,"skillCaptureStats","施放时保存角色面板");
    var amount=g.Op("multiply",g.Query("hp"),TalentBy(g,1,0,"激愈水球伤害倍率"),"水球附加伤害");
    var spawn=g.Timer(20,"施放后生成源水之滴",BubbleDrops(g),"independent");
    g.Data(tick(20,44,70,"生成帧"),spawn,"delay");
    var skill=Spell(1,0,"hydro",1,0,0,kind:"none",icd:"pair",center:"primary") with{
      Rate=[],IcdTag="ElementalArt",IcdGroup="Sigewinne",Factor=.02
    };
    var hit=ActionHit(g,"激愈水球",skill,"skill","激愈水球",stored:panel,flat:g.Get(BubbleForce));
    StrikeNodes.Show(hit,"payload");g.Data(g.Get(BubbleTier),hit,"payload");
    var particle=g.Cmd("skillParticle","首次命中产生 4 枚微粒","弹跳水疗法",4,configure:n=>n.Element="hydro");
    FirstResponse(g,hit,If(g,g.Op("not",Is(g,BubbleParticle)),"尚未产球",Steps(g,g.Set(BubbleParticle,1),particle)));
    SyringeContact(g,hit);
    var spike=Spell(1,3,"hydro",3,40,0,units:0,kind:"pierce",center:"primary",snapshot:40) with{Rate=[],Factor=.01,Polarity="pneuma"};
    var thorn=ActionHit(g,"灵息之刺",spike,"skill","灵息之刺",flat:g.Op("multiply",TalentBy(g,1,3,"灵息之刺倍率"),g.Query("hp")));
    var pneuma=If(g,g.Op("not",Has(g,BubbleLight)),"芒性攻击就绪",Steps(g,HaltStatus(g,BubbleLight,600),thorn));
    var clock=g.N("skillCycle","水球每 107 帧弹跳",n=>{n.Delay=35;n.Num=107;n.Max=5;n.Duration=0;n.Text="replace";});
    var count=g.Choose(ConsAt(g,1),g.Const(8),g.Const(5),"一命 · 增加三次弹跳");
    g.Data(count,clock,"count");g.Data(tick(35,66,90,"首次弹跳帧"),clock,"first");
    var ordinal=g.N("add",BubbleMark);g.Wire(clock,ordinal,"a","ticks");g.Data(g.Const(0),ordinal,"b");
    var gain=g.Op("add",Given(g),Scale(g,g.Get(BubbleTier),.05,"每级提高 5%"),"本次治疗加成");
    var care=Healing(g,"激愈水球 · 队友",HealthValue(g,1,1,"队友治疗量"),"self",gain);
    Target(g,care,"others");
    var restore=Healing(g,"激愈水球 · 最后一次",Scale(g,g.Query("hp"),.5,"自身生命值上限的 50%"),"self",gain);
    var others=If(g,g.Op("gt",Count(g,"others"),g.Const(0)),"为队友治疗",Steps(g,care,g.Add(BubbleHealing,1)));
    var extra=If(g,ConsAt(g,1),"一命 · 补充一次静养",g.Add(BubbleRecover,1));
    var diminish=If(g,g.Op("or",g.Op("not",ConsAt(g,1)),g.Op("gt",ordinal,g.Const(3))),"缩小激愈水球",g.Add(BubbleTier,-1));
    var last=If(g,g.Op("ge",ordinal,count),"最后一跳治疗自身",Steps(g,restore,g.Add(BubbleHealing,1)),diminish);
    g.Wire(clock,Steps(g,hit,Seq(g,pneuma,Seq(g,others,Seq(g,extra,last)))),"in","pulse");
    var bonus=g.Cmd("skillAttackMod","静养期间水元素伤害提高",BubbleWindow,.08,configure:n=>{n.Stat="hydro%";n.Duration=1080;n.Hitlag=true;});
    var prepare=If(g,HasAsc(g,1),"解锁应有适当的休憩",Steps(g,HaltStatus(g,BubbleWindow,1080),g.Set(BubbleRecover,10),bonus));
    g.Chain(panel,g.Write(BubbleForce,amount),g.Write(BubbleTier,tick(0,1,2,"水球初始等级")),spawn,
      Seq(g,prepare,Seq(g,SyringeShield(g),clock)));
    MotionPoise(root,"skill",50,true);
    Bind(pkg,"skill",root,41,1080);
  }
}
