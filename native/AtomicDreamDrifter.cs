namespace Rotation;

sealed partial class AtomicActors {
  const string Dream="梦浮",DreamFly="梦浮 · 攻击飞行时间",DreamSkip="梦浮 · 暂停轮数",DreamClock="梦浮 · 追踪",
    DreamLimit="梦浮 · 产生微粒",DreamICD="梦浮 · 产球间隔",DreamExtension="名月浮声 · 延长次数",DreamA1="名月浮声",
    DreamC1="宿雾若水遥",DreamC2="缠忆君影梦相见",DreamC4="泉轻流花暖",DreamMark="二十三夜待",DreamEM="二十三夜待 · 元素精通";
  static void DreamVars(SkillCanvas g){
    g.Resource(DreamFly,120);g.Resource(DreamSkip,2400);
  }
  static BlueprintNode DreamRevealed(SkillCanvas g)=>RevelationEnabled(g,false);
  static BlueprintNode DreamOptions(SkillCanvas g,int travel){
    var flight=Param(g,"travel","飞行帧数","每次攻击从发出到命中的帧数，限制在 0 至 120 帧。",travel);
    var pause=Param(g,"skip_ticks","推迟轮数","下一次攻击先推迟指定轮数，每轮 15 帧。");
    var delay=g.Op("min",g.Const(120),g.Op("max",flight,g.Const(0)));
    return Steps(g,g.Write(DreamFly,delay),g.Write(DreamSkip,g.Op("max",g.Const(0),pause)));
  }
  static BlueprintNode DreamLock(SkillCanvas g,int duration,BlueprintNode active=null){
    var parts=new List<BlueprintNode>();
    foreach(string k in new[]{"attack","charge","jump","high_plunge","low_plunge"}){
      var gate=g.Cmd("skillActionLock",ActorOps.ActionNames[k]+" · "+(duration==0?"恢复":"等待梦浮结束"),Dream,
        configure:n=>{n.HitTag=k;n.Duration=duration;n.WaitRecovery=true;n.Hitlag=true;});
      if(active!=null)g.Data(active,gate,"duration");
      parts.Add(gate);
    }
    return Steps(g,[..parts]);
  }
  static BlueprintNode DreamCancel(SkillCanvas g)=>ChainParts(g,Status(g,Dream,0),DreamLock(g,0),StopSample(g,DreamClock));
  static void DreamWalk(J pkg){
    var g=new SkillCanvas("梦浮 · 行走");DreamVars(g);
    var m=g.Motion(1,new());
    g.Data(g.Op("not",Has(g,Dream)),m,"defaultMove");
    var f=g.Op("max",g.Const(1),Param(g,"f","行走帧数","决定本次行走的持续帧数，至少一帧。",1));
    g.Data(f,m,"length");g.Data(f,m,"queue");
    g.Wire(g.Entry("调整连续攻击的时机","begin"),DreamOptions(g,0));Bind(pkg,"walk",g,4);
  }
  void DreamSkill(SkillCanvas root,BlueprintNode m,CastData p){
    DreamVars(root);FlagInputs(root,DreamC1,DreamC2);
    root.Resource(DreamLimit,4);root.Resource(DreamExtension,2);root.Resource(DreamEM,999999).Real=true;
    var air=Has(root,Dream);
    root.Data(air,m,"followup");root.Data(air,m,"keepCooldown");
    root.Chain(root.Entry("切换角色","swap"),root.Test(air,"梦浮期间退场"),DreamCancel(root));
    var effect=new List<BlueprintNode>{root.Entry("梦浮强化","init"),StancePoise(root,Dream,40)};
    foreach(var k in new[]{"swirl","stellarswirl","reactionstellarswirl"}){
      var rate=TalentBy(root,1,k=="swirl"?0:1,ModSignature.TagLabels[k]+"强化");
      var bonus=Scale(root,root.Op("multiply",root.Query("em"),rate),.01,"按当前元素精通提升伤害");
      var match=AllTrue(root,air,root.Op("not",TypeIs(root,"amped","catalyzed")));
      effect.Add(root.Cmd("skillReact",ModSignature.TagLabels[k],Dream+" · "+k,value:root.Choose(match,bonus,root.Const(0)),configure:n=>{n.HitTag=k;n.Who="team";}));
    }
    root.Chain([..effect]);
    var g=root.Cue("dream",Title(1),0,false,"dream","梦浮");
    var initial=ActionHit(g,Title(1),p.Hits[0],"skill","起手");
    var stored=Part(g,"skillCaptureStats","进入梦浮时记录面板");
    var hit=ActionHit(g,"梦浮 · 连续攻击",p.Hits[1] with{At=0,Travel=false},"skill","连续攻击",stored:stored,flightFrames:g.Get(DreamFly),keepCallbacks:true);
    foreach(var attack in new[]{initial,hit}){
      var orb=g.Cmd("skillParticle","生成风元素微粒",DreamLimit,1,configure:n=>n.Element="anemo");
      var ready=AllTrue(g,g.Op("lt",g.Get(DreamLimit),g.Const(4)),g.Op("not",Has(g,DreamICD)));
      FirstResponse(g,attack,Steps(g,g.Test(ready,"每半秒一次，本轮至多四次"),Status(g,DreamICD,30),g.Add(DreamLimit,1),orb));
    }
    var wait=Slot(g,DreamClock,g.N("skillRetime","跳过指定轮数"));
    g.Data(Scale(g,g.Get(DreamSkip),15,"每轮 15 帧"),wait,"duration");
    var act=If(g,Is(g,DreamSkip),"暂停一次或发出攻击",Steps(g,wait,g.Set(DreamSkip,0)),hit);
    var task=Slot(g,DreamClock,PulseTask(g,"连续攻击",18,44,16,Steps(g,g.Test(Has(g,Dream),"仍在梦浮状态"),act),true));
    var target=g.Cmd("skillMarkEnemy","施加二十三夜待",DreamMark,configure:n=>{n.Duration=180;n.Hitlag=true;});
    g.Wire(EnemiesIn(g,"周围十二米的敌人",12),target,"objects","objects");
    var stamp=Steps(g,g.Test(Has(g,Dream)),g.Write(DreamEM,g.Query("em")),target);
    var mark=If(g,Is(g,DreamC1),"一命",PulseTask(g,"每 3.5 秒施加一次",4,210,3,stamp,true));
    var shred=If(g,AllTrue(g,Is(g,DreamC2),DreamRevealed(g)),"谕示 · 二命",DreamShred(g));
    var enter=ChainParts(g,g.Set(DreamLimit,0),g.Set(DreamExtension,0),DreamOptions(g,30),initial,HaltStatus(g,Dream,300),
      DreamLock(g,301),Steps(g,stored,task),mark,shred);
    If(g,Has(g,Dream),"再次施放取消梦浮",DreamCancel(g),enter);
  }
}
