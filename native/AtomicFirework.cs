namespace Rotation;

sealed partial class AtomicActors {
  const string SparkLuck="连环轰隆 · 当前触发率",SparkBolt="连环轰隆",SparkDef="破破弹片",SparkExit="一触即发",SparkParty="火力全开";
  static void FireworkTraits(J pkg){BoomFirst(pkg);TalentFlags(pkg,("c2",SparkDef),("c4",SparkExit),("c6",SparkParty));}
  static void SparkInputs(SkillCanvas g){
    FlagInputs(g,SparkBolt);
    // The pre-homework model starts at zero, adds 0.08 on every miss and resets
    // to 0.10 on a proc. Keep one accumulator for all four action families.
    g.Resource(SparkLuck,2).Real=true;g.Resource(SparkProc,999999);
  }
  BlueprintNode SparkChain(SkillCanvas g,BlueprintNode delay){
    var draw=DrawReal(g,SparkBolt+" · 判定");
    var ok=g.Op("le",draw,g.Get(SparkLuck),"本次触发连环轰隆");
    var h=casts.Value[id]["burst"].Hits[0];
    var rate=Scale(g,TalentBy(g,2,0,"轰轰火花倍率"),1.2,"一命火花倍率");
    var extra=ActionHit(g,SparkBolt,h,"burst",SparkBolt,flightFrames:delay,rate:rate);
    return Steps(g,g.Test(Is(g,SparkBolt),"一命"),draw,
      If(g,ok,"追加一次火花",ChainParts(g,g.Write(SparkLuck,g.Const(.1)),If(g,AstralWitch(g),"课业 · 触发提高攻击力",g.Add(SparkProc,1)),extra),g.Change(SparkLuck,g.Const(.08,"失败后的概率增量"))));
  }
  void FireworkNormal(SkillCanvas root,StepData p,HitData h,string title,int index,BlueprintNode motion){
    if(index==0)root.Data(AllTrue(root,TwoWitches(root),Has(root,SparkActive),root.Op("ge",root.Query("asc"),root.Const(1))),motion,"keepNormal");
    SparkInputs(root);
    const string token="本段炸弹已经投出";
    root.Resource(token,1,0,false,true);
    var release=root.Group("throw","本段炸弹只投一次");
    var launch=ActionHit(release,title,h,"normal","普通攻击");
    var travel=Param(release,"travel","飞行帧数","出手至命中的帧数",10);
    Steps(release,release.Test(release.Op("not",Is(release,token)),"本段仍未投出"),release.Set(token,1),launch,Seq(release,SparkChain(release,travel),BoomExtra(root,release,index)));
    var timer=root.Timer(h.At,"普通攻击出手",root.Invoke("throw"),"character");
    // After a dash, a retained second/third attack inherits the release lag
    // but keeps the cancellation frames of its own stage.
    if(index!=0)p=p with{Shifts=new(){["at0"]=additions.Value[id]["first"].Shifts["at0"]}};
    new TimingOffsets(root,p).Connect("at0",timer,"delay",h.At);
    root.Chain(root.Entry("开始投弹","begin"),timer);
    root.Chain(root.Entry("提前衔接时投出炸弹","cancel"),root.Invoke("throw"));
  }
  void SparkChainCharge(SkillCanvas root,StepData step){
    SparkInputs(root);
    var g=root.Cue("spark","一命 · 重击起手判定",0,false,"charged","重击 · 发射");
    var h=step.Hits[0];
    var windup=new TimingOffsets(g,step){PartialCombo=true}.Frame("at0",h.At+h.Windup);
    SparkChain(g,g.Op("add",windup,Param(g,"travel","飞行帧数","重击的飞行时间",10),"重击命中时刻"));
  }
  void Jumpy(SkillCanvas g,BlueprintNode motion,CastData p){
    SparkInputs(g);FlagInputs(g,SparkDef);
    var early=g.Op("eq",Param(g,"release","等待投出","0 可在投出前转入爆发，默认 1",1),g.Const(0));
    var cancel=g.Choose(early,g.Const(5),g.Const(34),"衔接爆发的最早帧");
    g.Data(cancel,motion,"queue");g.Data(cancel,motion,"after_burst");
    g.Data(g.Const(0,"投出时才消耗次数"),motion,"cooldown");
    var count=Param(g,"bounce","弹跳命中数","0 至 3，默认 1",1);
    var hits=Param(g,"mine","诡雷命中数","0 至 8，默认 2",2);
    var at=Param(g,"mine_delay","诡雷命中帧","相对动作起手，最早在投出帧，默认 240",240);
    var panel=Part(g,"skillCaptureStats","起手时记录炸弹与诡雷面板");
    BlueprintNode Bounce(int i,int frame){
      var h=p.Hits[0] with{Delay=frame-33,Units=i==3?2:1};
      var hit=ActionHit(g,"蹦蹦炸弹 · 第 "+i+" 跳",h,"skill","弹跳",stored:panel,keepCallbacks:true);
      RollOnHit(g,hit);
      if(i==1)g.Respond(hit,"contact",If(g,FirstContact(g,hit),"首次命中产球",g.Cmd("skillParticle","产生四颗火元素微粒","弹跳",4,configure:n=>n.Element="pyro")));
      return If(g,g.Op("ge",count,g.Const(i)),"第 "+i+" 跳命中",hit);
    }
    var delay=g.Op("max",g.Const(0),g.Op("subtract",g.Op("min",g.Const(36000),at),g.Const(33)),"投出至诡雷命中");
    var mine=ActionHit(g,"蹦蹦炸弹 · 诡雷",p.Hits[1],"skill","诡雷",stored:panel,flightFrames:delay,keepCallbacks:true);
    var lower=g.Cmd("skillDefense","诡雷命中目标降低防御力",SparkDef,-.233,configure:n=>{n.Duration=600;n.Hitlag=true;});
    Target(g,lower,"current");g.Respond(mine,"contact",If(g,Is(g,SparkDef),"二命 · 破破弹片",lower));
    var mines=If(g,g.Op("gt",hits,g.Const(0)),"有诡雷命中",Repeat(g,g.Op("min",hits,g.Const(8)),mine,"逐颗结算诡雷"));
    var depart=ChainParts(g,CollectSpark(g,true),Bounce(1,71),Bounce(2,111),Bounce(3,140),mines,SparkChain(g,g.Const(38)),
      g.Cmd("skillUseCD","投出后消耗一次战技","skill",1200));
    g.Chain(g.Entry("准备投弹","begin"),panel,g.Timer(33,"投出蹦蹦炸弹，取消则不扣次数",depart));
  }
  BlueprintNode FireworkBurst(SkillCanvas root,SkillCanvas g,string field){
    SparkInputs(root);FlagInputs(root,SparkExit,SparkParty);
    var boost=GiveStat(g,SparkParty,"pyro%",g.Const(.1),1500,"team");
    var gain=g.Cmd("skillEnergy","为其余队友恢复元素能量",SparkParty,3);Target(g,gain,"others");
    var open=g.Op("not",HatFlag(g,ReadHat(g,field),"alive","轰轰火花已结束"));
    var tick=PulseTask(g,"每三秒为队友返能",326,180,3,If(g,open,"火花持续中",gain));
    var extra=GiveStat(g,"火力全开 · 自身额外火伤","pyro%",g.Choose(AstralWitch(g),g.Const(.4),g.Const(0)),1500);
    var trigger=ChainParts(g,Status(g,SparkActive,746),CollectSpark(g,true),
      If(g,Is(g,SparkParty),"六命 · 火力全开",Steps(g,boost,extra,tick)),SparkChain(g,g.Const(186)));
    var h=casts.Value[id]["burst"].Hits[0] with{Element="pyro",ICD="none",Units=2,Width=5,Center="owner"};
    var shot=ActionHit(root,SparkExit,h,"untyped","离场爆炸",rate:root.Const(5.55,"退场爆炸倍率"));
    var alive=root.Op("not",HatFlag(root,ReadHat(root,field),"alive","轰轰火花已结束"));
    const string armed="一触即发 · 本轮尚未爆炸";
    root.Resource(armed,1);
    root.Chain(root.Entry("退场结束火花","swap"),root.Test(alive),End(root,field),Status(root,SparkActive,0),root.Set(armed,0),root.Test(Is(root,SparkExit),"四命 · 退场爆炸"),shot);
    var full=ActionHit(root,SparkExit+" · 完整持续",h,"untyped","持续结束爆炸",rate:root.Const(5.55,"爆炸倍率"),keepCallbacks:true);
    root.Respond(full,"before",root.Cmd("skillHitStat","可莉在场时爆炸伤害提升",fallback:1,configure:n=>n.Stat="dmg%"));
    var finish=Steps(root,root.Test(AllTrue(root,Is(root,armed),Is(root,SparkExit),AstralWitch(root),HasFront(root)),"课业 · 仍在场上且未退场爆炸"),root.Set(armed,0),full);
    root.Chain(root.Entry("一触即发 · 开始计时","begin"),root.Set(armed,1),root.Timer(746,"轰轰火花自然结束",finish,"independent"));
    return trigger;
  }
}
