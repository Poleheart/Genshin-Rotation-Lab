namespace Rotation;

sealed partial class AtomicActors {
  const string OmenClock="厄运的修辞 · 一秒计时",OmenNear="附近存在星异",OmenRun="厄运的修辞 · 计时中",
    OmenDash="虚实流动 · 进入潜行",OmenSource="托付于命运 · 水元素加成";
  static BlueprintNode AstralDashState(SkillCanvas g){
    var p=new AtomicEffects(g);
    return g.Op("and",p.Actor("isActive"),g.Op("eq",p.Actor("motionState"),p.StateMenu("dash")),"莫娜正在潜行");
  }
  void AstrologerTraits(J pkg){
    var a=new SkillCanvas("「老太婆来抓我啊！」");
    var dash=Watch(a,"animation","进入潜行时检查虚影");
    var data=casts.Value[id]["skill"].Hits[4] with{Delay=0};
    var rate=a.N("talent","虚影破裂倍率",n=>n.Table=[..data.Rate]);a.Data(a.Query("rankSkill"),rate,"level");
    var explode=ActionHit(a,"虚实流动 · 虚影破裂",data,"skill","虚影",rate:Scale(a,rate,.5));
    const string scan="潜行 · 虚影生成";
    var near=NumberOf(a,EnemiesIn(a,"周围十五米",15),"附近敌人数");
    var place=If(a,a.Op("gt",near,a.Const(0)),"附近存在敌人",a.Timer(120,"两秒后破裂",explode,"independent"));
    var test=If(a,AstralDashState(a),"每两秒检查一次潜行",place,StopSample(a,scan));
    var sample=Slot(a,scan,PulseTask(a,"潜行计时",120,120,36000,test));
    a.Chain(dash,a.Test(AllTrue(a,OwnSource(a,dash),new AtomicEffects(a).StateIs(dash,"nextState","dash"))),sample);
    AddTalent(pkg,"a1",a);
    var hydro=new SkillCanvas("「托付于命运吧！」");
    hydro.Resource(OmenSource,10).Real=true;
    BlueprintNode Sample()=>hydro.Write(OmenSource,Scale(hydro,new AtomicEffects(hydro).Actor("nonExtra","er"),.2,"元素充能效率的 20%"));
    var buff=GiveStat(hydro,"充能转化为水元素伤害","hydro%",hydro.Get(OmenSource));buff.Shared=true;
    hydro.Chain(hydro.Entry("突破四","init"),Sample(),buff,PulseTask(hydro,"每秒重读元素充能效率",60,60,36000,Sample(),true));
    AddTalent(pkg,"a4",hydro);

    var one=new SkillCanvas("沉没的预言");
    var landed=Watch(one,"damage","对星异敌人造成伤害");
    var source=one.N("eventData","正在结算的伤害来源",n=>n.Text="source");
    var off=one.Op("and",AstralWitch(one),one.Op("not",Property(one,source,"isActive","value")),"后台魔导强化");
    var amount=one.Choose(off,one.Const(.24),one.Const(.15),"反应伤害提升");
    BlueprintNode Enhance(string key){
      var mod=one.Cmd("skillReact",ModSignature.TagLabels[key],one.Doc.Name+key,value:amount,configure:n=>{n.HitTag=key;n.Duration=480;n.Hitlag=true;});
      Target(one,mod,"source");return mod;
    }
    string[] reactions=["swirlhydro","electrocharged","lunarcharged","directlunarcharged","lunarcrystallize","directlunarcrystallize","vaporize"];
    var grant=Steps(one,[..reactions.Select(Enhance)]);
    one.Chain(landed,one.Test(TargetMark(one,OmenMark,"target")),one.Timer(1,"下一帧赋予伤害来源",grant,"independent"));
    AddTalent(pkg,"c1",one);

    var two=new SkillCanvas(OmenSecond);
    AstralInputs(two);
    two.Wire(two.Entry("解锁星月的连珠","init"),two.Set(OmenSecond,1));
    var mastery=GiveStat(two,"星月的连珠 · 共享精通","em",two.Const(80),720,"team");
    two.Wire(two.Entry("手动与自动重击共享增益","change",variable:OmenRelay),mastery);
    var ev=Watch(two,"damage","普通攻击命中触发重击");
    var ready=two.Group("auto","二命 · 冷却与自动重击");
    var ca=additions.Value[id]["charge"].Hits[0] with{Center="current",Delay=53,Snapshot=53};
    var extra=ActionHit(ready,"星月的连珠 · 追加重击",ca,"charge","重击",rate:NormalTalent(ready,ca));
    ready.Chain(ready.Test(ready.Op("not",Has(ready,OmenExtra)),"冷却结束"),Status(ready,OmenSure,0),HaltStatus(ready,OmenExtra,300),extra);
    var rng=DrawReal(two,"每次普攻命中独立取样");
    var random=Steps(two,rng,If(two,two.Op("le",rng,two.Const(.2)),"20% 概率",two.Invoke("auto")));
    var proc=If(two,Has(two,OmenSure),"爆发后首次必定触发",two.Invoke("auto"),random);
    var each=Iterate(two,Members(two,"target"),"锁定普攻目标");
    two.Chain(ev,two.Test(AllTrue(two,OwnSource(two,ev),TypeIs(two,"normal"))),each);two.Wire(each,proc,"in","each");
    AddTalent(pkg,"c2",two);
    var four=new SkillCanvas(OmenFourth);
    four.Resource(OmenFourth,1);
    four.Wire(four.Entry("解锁四命 · 星异暴击","init"),four.Set(OmenFourth,1));
    var lunar=Watch(four,"beforeReaction","月反应额外暴击");
    var crit=four.Cmd("skillHitStat","月反应暴击率",fallback:.15,configure:n=>n.Stat="cr");
    var damage=four.Cmd("skillHitStat","魔导角色月反应暴击伤害",fallback:.15,configure:n=>n.Stat="cd");
    var hex=AllTrue(four,AstralWitch(four),Property(four,lunar,"hexerei","source"));
    four.Chain(lunar,four.Test(OmenOnTarget(four)),crit,If(four,hex,"属于魔导角色",damage));
    AddTalent(pkg,"c4",four);
    AstralCharge(pkg);
    AstralDive(pkg);
  }
  static BlueprintNode NormalTalent(SkillCanvas g,HitData data){
    var ratio=g.N("talent","重击倍率",n=>n.Table=[..data.Rate]);
    g.Data(g.Query("rankAttack"),ratio,"level");return ratio;
  }
  void AstralCharge(J pkg){
    var g=new SkillCanvas(OmenSixth);
    AstralInputs(g);
    FlagInputs(g,OmenNear,OmenRun,OmenDash);
    var start=g.Group("gather","每秒积攒重击增伤");
    var clean=If(start,start.Op("not",Has(start,OmenWindow)),"上次增伤已到期",start.Set(OmenLayers,0));
    var gain=Seq(start,clean,Steps(start,start.Add(OmenLayers,1),HaltStatus(start,OmenWindow,480)));
    var add=If(start,HasFront(start),"仅在场上积攒",gain);
    var end=Steps(start,start.Set(OmenRun,0),StopSample(start,OmenClock));
    var tick=If(start,start.Op("or",AstralDashState(start),Is(start,OmenNear)),"潜行或附近存在星异",add,end);
    var count=Slot(start,OmenClock,PulseTask(start,"第一层 59 帧，之后每秒一层",59,60,36000,tick,true));
    start.Chain(start.Test(start.Op("not",Is(start,OmenRun)),"尚未开始计时"),start.Set(OmenRun,1),count);
    var ev=Watch(g,"beforeHit","重击分目标结算");
    var data=additions.Value[id]["charge"].Hits[0];
    var twice=g.Cmd("skillHitRate","星异目标重击倍率翻倍",value:NormalTalent(g,data));
    g.Chain(ev,g.Test(AllTrue(g,AstralWitch(g),OwnSource(g,ev),TypeIs(g,"charge"),OmenOnTarget(g))),twice);
    BlueprintNode Mark(string key){
      var targets=EnemiesIn(g,key,15);targets.WithStatus=key;
      return g.Op("gt",NumberOf(g,targets,"目标数"),g.Const(0));
    }
    var nearby=g.Op("or",Mark(OmenBubble),Mark(OmenMark),"十五米内存在星异");
    var stop=If(g,g.Op("not",AstralDashState(g)),"结束计时",Steps(g,g.Set(OmenRun,0),StopSample(g,OmenClock)));
    var sample=If(g,nearby,"每 18 帧检查一次",Steps(g,g.Set(OmenNear,1),g.Invoke("gather")),Steps(g,g.Set(OmenNear,0),stop));
    var scan=PulseTask(g,"星异目标取样",18,18,36000,sample,true);
    var amount=g.Choose(Has(g,OmenWindow),Scale(g,g.Get(OmenLayers),.6),g.Const(0),"每层 60%");
    var bonus=AttackBuff(g,OmenWindow,"dmg%","charge",amount);
    g.Chain(g.Entry("解锁厄运的修辞","init"),g.Set(OmenSixth,1),bonus,If(g,AstralWitch(g),"魔导 · 附近的星异目标也能叠层",scan));
    g.Wire(g.Entry("潜行时积攒层数","change",variable:OmenDash),g.Invoke("gather"));
    var removed=Watch(g,"animation","潜行结束");
    var left=AllTrue(g,OwnSource(g,removed),new AtomicEffects(g).StateIs(removed,"prevState","dash"),g.Op("not",Is(g,OmenNear)));
    g.Chain(removed,g.Test(left),g.Set(OmenRun,0),StopSample(g,OmenClock));
    AddTalent(pkg,"c6",g);
  }
  void AstralDive(J pkg){
    var root=new SkillCanvas("虚实流动");
    root.Resource(OmenDash,1);
    var m=FreeSprint(root,20);
    var extra=Param(root,"f","潜行帧数","额外潜行时间，默认 0 帧。");
    foreach(var (key,time) in new Dictionary<string,int>{{"attack",42},{"charge",36},{"skill",35},{"burst",21},{"dash",30},{"swap",34}}){
      m.Timing.Cancel[key]=time;
      root.Data(root.Op("add",extra,root.Const(time)),m,"after_"+key);
    }
    root.Data(root.Op("add",extra,root.Const(500)),m,"length");
    root.Data(root.Op("add",extra,root.Const(20)),m,"queue");
    root.Data(root.Const(19),m,"dashCostDelay");
    var g=root.Cue("dash","潜行与现身",0,false,"movement","冲刺");
    var h=new HitData("hydro","none","dash","circle","owner",0,20,20,0,0,0,.1,2,0,360,0,0,0,1,[],false,false,false,false);
    var delay=g.Op("add",Param(g,"f","潜行帧数","额外潜行时间，默认 0 帧。"),g.Const(20));
    var shot=ActionHit(g,"虚实流动 · 现身",h,"untyped","现身附着",snapshotFrames:delay);
    g.Wire(g.Write(OmenDash,g.Op("subtract",g.Const(1),g.Get(OmenDash))),shot);
    Bind(pkg,"dash",root,500,elemental:true);
  }
}
