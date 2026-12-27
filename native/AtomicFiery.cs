namespace Rotation;

sealed partial class AtomicActors {
  // Timings, ranges and level tables follow varesa/attack.go and fieryAttack.
  static readonly double[][] FieryRates=[
    [0.544072,0.584877,0.625683,0.68009,0.720895,0.761701,0.816108,0.870515,0.924922,0.97933,1.033737,1.088144,1.156153,1.224162,1.292171],
    [0.520288,0.55931,0.598331,0.65036,0.689382,0.728403,0.780432,0.832461,0.88449,0.936518,0.988547,1.040576,1.105612,1.170648,1.235684],
    [0.735864,0.791054,0.846244,0.91983,0.97502,1.03021,1.103796,1.177382,1.250969,1.324555,1.398142,1.471728,1.563711,1.655694,1.747677]
  ];
  const string FieryFree="夜魂加持 · 首次冲撞免冷却";
  void FieryRush(SkillCanvas root,BlueprintNode motion,CastData p){
    FlagInputs(root,FieryC1,FieryC2);root.Resource(RushTime,600,0,false,true);
    SprintGuard(root);
    var sprint=SprintLength(root);
    var tap=root.Op("eq",sprint,root.Const(0));
    var mode=FieryMode(root);
    root.Chain(root.Entry("记录突驰烈进时长","begin"),root.Write(RushTime,sprint));
    BlueprintNode WithRun(BlueprintNode v)=>root.Op("add",v,sprint,"计入突驰烈进时长");
    root.Data(WithRun(root.Const(p.Queue)),motion,"queue");
    root.Data(AllTrue(root,mode,tap,Has(root,FieryFree)),motion,"followup");
    root.Data(root.Op("gt",root.Const(1),root.Const(0)),motion,"keepCooldown");
    root.Data(WithRun(root.Choose(mode,root.Const(52),root.Const(p.Length),"冲撞动作时长")),motion,"length");
    foreach(var (key,after) in new Dictionary<string,int>{{"attack",23},{"charge",23},{"skill",22},{"burst",22},{"dash",38},{"jump",39},{"swap",21},{"walk",52}}){
      int basic=p.Frames.GetValueOrDefault(key,p.Length);
      motion.Timing.Cancel.TryAdd(key,basic);
      root.Data(WithRun(root.Choose(mode,root.Const(after),root.Const(basic),"按夜魂加持选择取消帧")),motion,"after_"+key);
    }
    var g=root.Cue("rush","冲撞",0,false,"attacks","元素战技 · 发射");
    var h=p.Hits[0];
    var fiery=h with{Delay=2,Snapshot=2,Rate=[1.064,1.1438,1.2236,1.33,1.4098,1.4896,1.596,1.7024,1.8088,1.9152,2.0216,2.128,2.261,2.394,2.527]};
    BlueprintNode Rush(string name,HitData data,bool particles){
      var hit=ActionHit(g,name,data,"skill","元素战技",boxLength:SweepReach(g));
      if(particles)SpellParticle(g,hit,0,"electro");
      var step=If(g,g.Op("not",Is(g,RushTime)),"只处理点按冲撞",this.Rush(g,data.Delay));
      return Seq(g,step,hit);
    }
    var free=Steps(g,Status(g,FieryFree,0),Rush("夜魂加持 · 首次冲撞",fiery,false));
    var charged=If(g,AllTrue(g,Has(g,FieryFree),g.Op("not",Is(g,RushTime))),"首次点按冲撞不产球",free,Rush("夜魂加持 · 冲撞",fiery,true));
    g.Chain(Status(g,FieryApex,0),HaltStatus(g,FieryRainbow,300),HaltStatus(g,FieryFollow,300),If(g,FieryMode(g),"按夜魂加持选择冲撞",charged,Rush("常态冲撞",h,true)));
    var gain=root.Cue("soul","恢复夜魂值",5,true,"prepare","施放与状态");
    gain.Chain(gain.Cmd("skillNightLimit","设定夜魂值上限",fallback:40),gain.Cmd("skillNightGive","恢复夜魂值",fallback:20),SprintRun(gain));
  }
  static BlueprintNode FieryLead(SkillCanvas g){
    var p=new AtomicEffects(g);
    var state=p.Actor("motionState");
    BlueprintNode From(string prior)=>g.Op("eq",state,p.StateMenu(prior));
    var chain=From("normal");
    return g.Choose(chain,g.Const(0),g.Choose(From("burst"),g.Const(4),g.Const(6),"飞踢后减少四帧"),"普攻衔接不减帧");
  }
  const string FieryFollow="冲撞 · 可追击";
  static readonly Dictionary<string,int> FieryCancels=new(){
    ["attack"]=142,["skill"]=141,["burst"]=141,["dash"]=142,["walk"]=141,["swap"]=138,["high_plunge"]=81
  };
  static StepData RushCharge=>additions.Value["varesa"]["charge"];
  static BlueprintNode RushFrame(SkillCanvas g,string key,BlueprintNode active,BlueprintNode quick){
    var step=RushCharge;
    BlueprintNode Value(int a,int b)=>a==b?g.Const(a):g.Choose(active,g.Const(b),g.Const(a),"夜魂加持下的重击");
    int basic=step.Frames.GetValueOrDefault(key,step.Length);
    var cancel=Value(basic,FieryCancels.GetValueOrDefault(key,step.Length));
    return key=="high_plunge"?g.Choose(quick,Value(basic-57,FieryCancels[key]-58),cancel,"追击后可提前下落"):cancel;
  }
  BlueprintNode RushBlow(SkillCanvas g,bool fromNormal){
    var h=RushCharge.Hits[0];
    var fiery=h with{Poise=120,Rate=[0.9264,0.99588,1.06536,1.158,1.22748,1.29696,1.3896,1.48224,1.57488,1.66752,1.76016,1.8528,1.9686,2.0844,2.2002]};
    var mark=fromNormal?g.Const(11):g.Choose(Has(g,FieryFollow),g.Const(11),g.Const(h.Delay),"追击提前命中");
    BlueprintNode Fire(string title,HitData hit){
      var result=ActionHit(g,title,hit,"charge","重击",snapshotFrames:mark);
      g.Wire(result,Status(g,FieryFollow,0));
      return result;
    }
    return If(g,FieryMode(g),"夜魂加持或常态",Fire("夜魂加持 · 重击",fiery),Fire("重击",h));
  }
  void RushChargeAction(J pkg,StepData step){
    var g=new SkillCanvas(Title(0)+" · 重击");
    var motion=g.Motion(step.Queue,new(step.Frames));
    motion.Timing.ChargeMode=step.Gate;
    var quick=Has(g,FieryFollow);var active=FieryMode(g);
    g.Data(g.Choose(quick,g.Const(11),g.Const(step.Queue),"追击起手"),motion,"queue");
    g.Data(g.Choose(quick,g.Const(0),g.Const(step.Cost),"追击免体力"),motion,"stamina");
    foreach(var k in step.Frames.Keys.Union(FieryCancels.Keys)){
      motion.Timing.Cancel.TryAdd(k,step.Length);
      g.Data(RushFrame(g,k,active,quick),motion,"after_"+k);
    }
    pkg["actor"]["stamina"]=step.Cost;
    RushBlow(g.Cue("charge","重击或冲撞追击",0,false,"charged","重击 · 发射"),false);
    Install(pkg,"charge",g,step);
  }
  static int FieryMark(int i)=>i switch{0=>17,1=>29,_=>37};
  static void FieryMotion(SkillCanvas g,BlueprintNode motion,StepData step,int i){
    int mark=FieryMark(i),length=i switch{0=>39,1=>47,_=>63};
    var active=FieryMode(g);var lead=FieryLead(g);
    var quick=i==0?Has(g,FieryFollow):null;
    if(quick!=null){
      g.Data(quick,motion,"normalAsCharge");
      g.Data(g.Choose(active,g.Const(23),g.Const(34),"剑雨协同起始延迟"),motion,"supportA");
      g.Data(g.Choose(active,g.Const(5),g.Const(4),"玄掷玲珑协同起始延迟"),motion,"supportB");
    }
    if(quick!=null)g.Data(g.Choose(quick,g.Const(1),g.Const(0),"追击不推进普攻段数"),motion,"nextNormal");
    var frames=new Dictionary<(int,int),BlueprintNode>();
    void Set(string port,int basic,int fiery){
      if(!frames.TryGetValue((basic,fiery),out var value)){
        var adjusted=g.Op("subtract",g.Const(fiery),lead,"扣除起手缩短帧");
        frames[(basic,fiery)]=value=g.Choose(active,adjusted,g.Const(basic),"按夜魂加持选取时长");
      }
      if(quick!=null){
        var follow=port switch{
          "length"=>g.Const(RushCharge.Length),"queue"=>g.Const(11),
          _=>RushFrame(g,port["after_".Length..],active,quick)
        };
        value=g.Choose(quick,follow,value,"战技后以追击替代普攻");
      }
      g.Data(value,motion,port);
    }
    Set("length",step.Length,length);
    Set("queue",step.Queue,i==1?25:mark);
    var keys=step.Frames.Keys.Append("attack").Distinct();
    if(quick!=null)keys=keys.Union(FieryCancels.Keys);
    foreach(var key in keys){
      int basic=step.Frames.GetValueOrDefault(key,step.Length);
      int fiery=key switch{
        "attack"=>i switch{0=>29,1=>39,_=>length},
        "charge"=>i switch{0=>31,1=>25,_=>37},
        "walk" or "high_plunge"=>length,_=>mark
      };
      motion.Timing.Cancel.TryAdd(key,basic);
      Set("after_"+key,basic,fiery);
    }
  }
  void FieryHit(SkillCanvas g,int i,HitData h,BlueprintNode ordinary){
    var mark=g.Op("subtract",g.Const(FieryMark(i)),FieryLead(g),"夜魂加持 · 普攻命中帧");
    var data=h with{Shape=i==0?"circle":"box",Width=i==0?2.5:4,Length=i switch{0=>0,1=>4,_=>4.5},
      Angle=360,Y=i==0?1:-.5,Factor=.01,Halt=1.8,Rate=[..FieryRates[i]]};
    var enhanced=ActionHit(g,"夜魂加持 · 普通攻击第 "+(i+1)+" 段",data,"normal","普通攻击",snapshotFrames:mark);
    var normal=If(g,FieryMode(g),"夜魂加持或常态",enhanced,ordinary);
    if(i==0)If(g,Has(g,FieryFollow),"战技后普通攻击转为追击",RushBlow(g,true),normal);
  }
}
