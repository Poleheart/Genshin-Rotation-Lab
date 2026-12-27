namespace Rotation;

sealed partial class AtomicActors {
  const string Pinion="凤缕随翦舞 · 后跃",PinionRing="翦月环 · 投掷次数",PinionColor="翦月环 · 转化元素",
    PinionWing="凤缕护盾",PinionGuard="凤缕护盾 · 元素",PinionRestore="凤缕护盾 · 恢复",PinionAsk="凤缕护盾 · 更新次数",PinionCast="后跃时投环",PinionOrb="翦月环 · 已产球",
    PinionA1="四戈封刀灵卜",PinionA4="苍翎镇邪敕符",PinionC1="若有人兮云之际",PinionC2="舞袂翩兮扬玉霓",PinionWait="舞袂翩兮扬玉霓 · 间隔";
  static readonly TimingForm RingFrames=new(41,37,new(){["attack"]=37,["burst"]=39,["dash"]=38,["jump"]=39});
  static BlueprintNode PinionNormal(SkillCanvas g,StepData p){
    g.Resource(PinionRing,999999);g.Resource(PinionCast,1);
    var mode=Has(g,Pinion);
    var m=FormMotion(g,mode,new(p.Length,p.Queue,p.Frames),RingFrames,p.Speed);
    g.Data(mode,m,"normalAsSkill");if(p.Speed)g.Data(g.Op("not",mode),m,"speed");
    g.Chain(g.Entry("后跃时普攻改为翦月环","begin"),g.Test(mode),g.Add(PinionRing,1));
    return m;
  }
  static BlueprintNode PinionCharge(SkillCanvas g)=>g.Op("min",g.Const(610),g.Op("max",g.Const(0),
    Param(g,"hold","长按帧数","0 点按，长按最多 610 帧。投出翦月环时忽略。")));
  static void PinionMotion(SkillCanvas g,BlueprintNode m,CastData p){
    var leap=Has(g,Pinion);g.Data(leap,m,"followup");g.Data(leap,m,"keepCooldown");
    var hold=PinionCharge(g);
    BlueprintNode After(int f)=>g.Op("add",hold,g.Const(f),"含长按时间");
    g.Data(After(p.CDAt),m,"cooldownDelay");
    var mode=Is(g,PinionCast);
    g.Data(g.Choose(mode,g.Const(RingFrames.Length),After(p.Length)),m,"length");
    g.Data(g.Choose(mode,g.Const(RingFrames.Queue),After(p.Queue)),m,"queue");
    // 首次出手排队后，碰撞与后跃的结束仍会改变可衔接帧。二次出手沿用独立动作表。
    m.Timing.LiveCancel=true;
    foreach(var (k,v) in p.Frames){
      int hit=k switch{"attack" or "skill"=>33,"burst" or "jump"=>79,"dash"=>77,_=>80};
      var opening=g.Op("add",hold,g.Choose(leap,g.Const(hit),g.Const(v),"撞击或落空"));
      g.Data(g.Choose(mode,g.Const(RingFrames.After.GetValueOrDefault(k,41)),opening,"投环或突进"),m,"after_"+k);
    }
  }
  static BlueprintNode PinionRequest(SkillCanvas g,bool restore=false)=>
    Steps(g,g.Set(PinionRestore,restore?1:0),g.Add(PinionAsk,1));
  void PinionShield(SkillCanvas g){
    FlagInputs(g,PinionRestore);g.Resource(PinionAsk,999999);
    var restore=Is(g,PinionRestore);
    var cap=g.Op("add",g.Op("multiply",g.Query("atk"),TalentBy(g,1,0,"护盾攻击力倍率")),TalentBy(g,1,1,"护盾固定值"),"护盾吸收量上限");
    var hp=g.Choose(restore,g.Op("min",cap,g.Op("add",g.Query("shieldHP",PinionWing),Scale(g,cap,.4)),"恢复四成吸收量"),cap);
    var shield=g.Cmd("skillShield","创建或恢复凤缕护盾",PinionWing,value:hp,
      configure:n=>{n.Duration=750;n.FollowActive=true;n.ShieldElement="anemo";});
    g.Data(g.Get(PinionGuard),shield,"shieldElement");
    g.Data(g.Choose(restore,g.Query("shieldLeft",PinionWing),g.Const(750),"恢复时保持原到期帧"),shield,"duration");
    g.Wire(g.Entry("同一护盾槽更新","change",variable:PinionAsk),shield);
  }
  void PinionSkill(SkillCanvas root,BlueprintNode m,CastData p){
    FlagInputs(root,PinionCast,PinionA1,PinionA4,PinionC1,PinionC2,PinionOrb);
    root.Resource(PinionRing,999999);root.Resource(PinionGuard,7);root.Resource(PinionColor,7);
    foreach(string kind in new[]{"preAttack","preSkill"})root.Chain(root.Entry("起手时检查后跃",kind),
      root.Write(PinionCast,root.Choose(Has(root,Pinion),root.Const(1),root.Const(0))));
    PinionMotion(root,m,p);PinionShield(root);
    var jump=root.Group("rebound","触及敌人 · 起盾并反弹");
    var area=jump.N("skillRange","自身周围四米",n=>{n.Text="circle";n.BoxW=4;});
    var found=SampleAuras(jump,area,["pyro","hydro","electro","cryo"],(el,i)=>jump.Set(PinionColor,Array.IndexOf(SkillImpact.Elements,el)+1));
    var convert=If(jump,Is(jump,PinionA1),"接触时转化元素",found);
    var grant=Steps(jump,jump.Write(PinionGuard,jump.Choose(Is(jump,PinionColor),jump.Get(PinionColor),jump.Const(5,"风元素"))),PinionRequest(jump));
    var a=TravelOptions.Rebound;
    var meters=Metres(jump,Param(jump,a.Key,"后跃水平距离（厘米）",a.Help),500);
    var bounce=If(jump,AllTrue(jump,HasFront(jump),jump.Op("gt",meters,jump.Const(0))),"沿突进反方向后跃",
      Segment(jump,"接触后反弹",jump.Op("negate",meters),18));
    var shield=jump.Timer(11,"碰撞后生成凤缕护盾",grant,"independent");
    jump.Chain(HaltStatus(jump,Pinion,66),Seq(jump,convert,Steps(jump,shield,bounce)));
    var g=root.Cue("dash","突进或接续投环",0,false,"pinion","凤缕随翦舞");
    var hold=PinionCharge(g);
    var at=g.Op("add",g.Const(7),hold,"突进判定帧");
    var aiming=g.Op("gt",hold,g.Const(0));
    var distance=g.Op("min",RushMeters(g),g.Choose(aiming,g.Const(12),g.Const(10)),"突进距离");
    var dash=Segment(g,"触敌时结束突进",distance,7,.4);
    g.Data(hold,dash,"travelDelay");g.Data(g.Choose(aiming,AimAngle(g),g.Const(0)),dash,"travelAngle");
    var selected=g.N("filterSet","最先接触的目标",n=>{n.Status="stable";n.Text="player";n.Element="any";n.Num=1;});
    g.Wire(Members(g,"travelContacts"),selected,"input","objects");
    var each=Iterate(g,selected,"处理首次接触");
    var touch=ActionHit(g,"凤缕随翦舞 · 碰撞",p.Hits[0] with{Shape="circle",Width=.1,Length=0,Delay=0,Snapshot=0,Center="currentVictim"},"untyped","突进");
    g.Wire(each,touch,"in","each");FirstResponse(g,touch,g.Invoke("rebound"));
    var contact=g.Timer(7,"读取本次突进的接触",each,"independent");g.Data(at,contact,"delay");
    var detect=ActionHit(g,"凤缕随翦舞 · 原地碰撞",p.Hits[0],"untyped","突进",snapshotFrames:at);
    FirstResponse(g,detect,g.Invoke("rebound"));
    var probe=If(g,g.Op("gt",distance,g.Const(0)),"突进或原地检测",Steps(g,dash,contact),detect);
    var fallback=Steps(g,g.Test(g.Op("eq",g.Query("shieldHP",PinionWing),g.Const(0)),"未持有凤缕护盾"),
      g.Set(PinionGuard,5),PinionRequest(g));
    var miss=g.Timer(22,"判定后十五帧补盾",fallback,"independent");
    g.Data(g.Op("add",at,g.Const(15)),miss,"delay");
    If(g,Is(g,PinionCast),"后跃中",g.Add(PinionRing,1),Steps(g,g.Set(PinionOrb,0),g.Set(PinionColor,0),Seq(g,probe,miss)));
    var ev=Watch(root,"hit","前台普攻命中敌人");
    var cond=AllTrue(root,Is(root,PinionC2),Property(root,ev,"isActive","source"),Property(root,ev,"isEnemy"),TypeIs(root,"normal"),
      root.Op("gt",root.Query("shieldHP",PinionWing),root.Const(0)),root.Op("not",Has(root,PinionWait)));
    root.Chain(ev,root.Test(cond,"二命 · 仍持盾且已过两秒"),HaltStatus(root,PinionWait,120),PinionRequest(root,true));
    var normal=root.Group("ring","翦月环 · 三次弹射");RingTargets(normal,false);
    var extra=root.Group("double","一命 · 额外的翦月环");RingTargets(extra,true);
    root.Chain(root.Entry("投掷翦月环","change",variable:PinionRing),Status(root,Pinion,0),root.Invoke("ring"),
      root.Test(AllTrue(root,Is(root,PinionC1),Is(root,PinionColor)),"一命且发生元素转化"),root.Invoke("double"));
  }
  void RingTargets(SkillCanvas g,bool second){
    var main=Iterate(g,Members(g,"primary"),"从主目标开始");
    g.Wire(main,Resolve(0),"in","each");
    BlueprintNode Resolve(int i){
      int f=i==0?38:i==1?(second?64:62):(second?90:85);
      var choices=EnemiesIn(g,"上次目标周围八米",8,"current");
      var other=g.N("combineSet","排除上次目标",n=>n.Text="except");
      g.Wire(choices,other,"left","objects");g.Wire(Members(g,"current"),other,"right","objects");
      BlueprintNode roll;
      if(i<2){
        var next=Resolve(i+1);
        roll=RandomPick(g,other,"随机弹射，无其他目标时弹回",next,next);
      }else{
        // 原模型在末段也执行一次索敌，保持后续暴击和反应的随机顺序。
        var count=NumberOf(g,other,"末段后周围目标数");
        var draw=g.N("draw","末段索敌",n=>{n.Text="combatInt";n.BoxL=1;});
        g.Data(g.Op("subtract",count,g.Const(1)),draw,"max");
        roll=Steps(g,g.Test(g.Op("gt",count,g.Const(0))),draw);
      }
      BlueprintNode Shot(bool mixed){
        string icd="LanyanRingAttack"+(mixed?"Mix":"");
        var h=Spell(1,2,mixed?"pyro":"anemo",.2,f,0,snapshot:f,center:"current",kind:"none",icd:"pair")
          with{Factor=.01,Defense=true,IcdTag=icd,IcdGroup=icd};
        var flat=g.Choose(Is(g,PinionA4),Scale(g,g.Query("em"),3.09),g.Const(0),"苍翎镇邪敕符");
        var rate=TalentBy(g,1,2,"翦月环伤害");
        var element=mixed?g.Op("subtract",g.Get(PinionColor),g.Const(1),"转化的伤害元素"):null;
        var hit=ActionHit(g,(second?"一命 · ":"")+"翦月环"+(mixed?" · 转化":""),h,"skill","翦月环",
          rate:mixed?Scale(g,rate,.5):rate,flat:flat,candidates:Members(g,"current"),keepCallbacks:true,elementChoice:element);
        var orb=g.Cmd("skillParticle","产生三颗风元素微粒",PinionOrb,3,configure:n=>n.Element="anemo");
        FirstResponse(g,hit,Steps(g,g.Test(g.Op("not",Is(g,PinionOrb)),"本轮首次命中"),g.Set(PinionOrb,1),orb));
        return hit;
      }
      return Steps(g,Shot(false),Seq(g,If(g,Is(g,PinionColor),"附加转化元素伤害",Shot(true)),roll));
    }
  }
}
