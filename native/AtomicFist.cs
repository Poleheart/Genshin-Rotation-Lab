namespace Rotation;

sealed partial class AtomicActors {
  const string FistStack="变格",FistCount="出拳时的变格",FistGift="因由勘破",FistRefund="谎言的再现",
    FistPull="殊解诸因探案集",FistCrit="奇想天开捕物帐",FistIris="已命中聚风真眼的目标数";
  static void FistTraits(J pkg){
    TalentFlags(pkg,("a4",FistGift),("c2",FistPull),("c4",FistRefund),("c6",FistCrit));
    var g=new SkillCanvas("反论稽古");
    g.Resource(FistStack,4);
    var ev=Watch(g,"damage","前台触发扩散、星扩散");
    var hit=AllTrue(g,OwnSource(g,ev),Property(g,ev,"isActive","source"),
      TypeIs(g,"swirl","stellarswirl","reactionstellarswirl"),g.Op("not",Has(g,g.Doc.Name)));
    g.Chain(ev,g.Test(hit,"自身在场，每六帧一次"),HaltStatus(g,g.Doc.Name,6),g.Add(FistStack,1));
    AddTalent(pkg,"a1",g);
    var one=new SkillCanvas("称名少年事件簿");
    one.Resource(FistStack,4);
    one.Chain(one.Entry("切换入场","arrive"),one.Test(one.Op("not",Has(one,one.Doc.Name)),"间隔已过"),
      HaltStatus(one,one.Doc.Name,600),one.Add(FistStack,1),GiveStat(one,one.Doc.Name,"atkspd%",one.Const(.15),300));
    AddTalent(pkg,"c1",one);
  }
  void FistSkill(SkillCanvas g,BlueprintNode m,CastData data){
    g.Resource(FistStack,4);g.Resource(FistCount,4,0,false,true);FlagInputs(g,FistGift,FistCrit);
    var hold=HeldCast(g);
    var remaining=g.Op("subtract",g.Const(4),g.Get(FistStack),"缺少的变格层数");
    var delay=g.Choose(hold,g.Choose(Same(g,FistStack,4),g.Const(17),Scale(g,remaining,45,"每层 45 帧")),g.Const(0),"长按额外蓄力时间");
    BlueprintNode Frame(int frame)=>g.Op("add",delay,g.Const(frame));
    g.Data(Frame(data.Length),m,"length");g.Data(Frame(data.Queue),m,"queue");g.Data(Frame(18),m,"cooldownDelay");
    foreach(var (key,time) in data.Frames)g.Data(Frame(time),m,"after_"+key);
    var setup=g.Entry("释放勠心拳","begin");
    var full=Same(g,FistCount,4);
    var count=g.Get(FistCount);
    var baseRate=Ratio(g,1,0,"勠心拳基础倍率");
    var rate=g.Op("add",baseRate,g.Op("multiply",count,Ratio(g,1,1,"每层变格倍率")));
    var bonus=g.Choose(full,Ratio(g,1,2,"正论额外倍率"),g.Const(0));
    var ratio=g.Op("add",rate,bonus,"本次勠心拳倍率");
    BlueprintNode Punch(bool max){
      var info=data.Hits[0] with{At=0};
      if(max)info=info with{Width=4,Length=6,Halt=7.2};
      var off=g.Choose(Is(g,FistCount),g.Const(-.3),g.Const(-.4),"变格改变出拳距离");
      var hit=ActionHit(g,max?"勠心拳 · 正论":"勠心拳",info,"skill","勠心拳",rate:ratio,offsetY:off);
      var crit=g.Cmd("skillHitStat","每层提升 4% 暴击率",value:Scale(g,count,.04),configure:n=>n.Stat="cr");
      var critDmg=g.Cmd("skillHitStat","正论增加暴击伤害",value:g.Choose(full,g.Const(.32),g.Const(0)),configure:n=>n.Stat="cd");
      g.Respond(hit,"before",If(g,Is(g,FistCrit),"六命 · 提升双暴",Steps(g,crit,critDmg)));
      FirstResponse(g,hit,g.Invoke("contact"));
      return hit;
    }
    var part=g.Group("contact","命中清除变格并触发因由勘破");
    var em=GiveStat(part,FistGift,"em",part.Const(80),600);Target(part,em,"others");
    // In this model the stack-reset callback precedes the particle callback.
    var particles=part.Cmd("skillParticle","生成风元素微粒","战技产球",2,configure:n=>{n.Element="anemo";n.ICD=12;n.Hitlag=true;});
    part.Chain(part.Set(FistStack,0),particles,If(part,Is(part,FistGift),"提升其他队员精通",em));
    var prepare=Seq(g,StopSample(g,"积累变格"),Steps(g,g.Write(FistCount,g.Get(FistStack)),If(g,full,"变格四层获得正论",Punch(true),Punch(false))));
    var release=g.Timer(18,"蓄力后出拳",prepare,"independent");
    g.Data(Frame(18),release,"delay");
    var build=PulseTask(g,"蓄力积累变格",45,45,4,g.Add(FistStack,1));
    var progress=If(g,g.Op("and",hold,g.Op("gt",remaining,g.Const(0))),"未满层长按",Slot(g,"积累变格",build));
    g.Chain(setup,release,progress);
    g.Observe(FistStack,g.Get(FistStack));
  }
  void FistBurst(SkillCanvas g,CastData data){
    g.Resource(FistRefund,1);g.Resource(FistIris,4,0,false,true);
    var h=data.Hits[0];
    var check=ActionHit(g,"聚风真眼 · 附着判定",h with{NoImpulse=true},"untyped","附着判定",candidates:Members(g,"enemies"));
    var wind=ActionHit(g,"聚风蹴",data.Hits[1],"burst","聚风蹴");
    var gain=g.Choose(Same(g,FistIris,1),g.Const(9),g.Const(1.5),"首次回复 9 点，后续每次 1.5 点");
    var refund=If(g,Is(g,FistRefund),"四命 · 命中回能",g.Cmd("skillEnergy",FistRefund,FistRefund,value:gain));
    var target=g.N("sampleObject","本次命中的实际目标");Target(g,target,"current");
    BlueprintNode iris=null;
    foreach(string el in WindOrder.Reverse()){
      var additional=data.Hits[1] with{Element=el,Center="current",Width=2.5,Snapshot=0,Delay=40,Rate=AtomicGrowth.Talent(id,2,0)};
      var shot=ActionHit(g,"聚风真眼 · "+ActorOps.AuraName(el),additional,"burst","聚风真眼");
      var aura=Property(g,target,"aura","object");aura.Stat=el;
      iris=If(g,aura,"命中目标已附着"+ActorOps.AuraName(el),shot,iris);
    }
    var process=Steps(g,g.Test(g.Op("lt",g.Get(FistIris),g.Const(4)),"每次最多四个目标"),g.Add(FistIris,1),Seq(g,refund,iris));
    g.Respond(check,"contact",process);
    const string center="缉拿风穴 · 爆心";
    g.Resource(FistPull,1);CastAnchor(g,center);
    var targetPoint=Members(g,"primary");
    var save=StoreCastPoint(g,center,WindCoordinate(g,targetPoint,"x"),WindCoordinate(g,targetPoint,"y"));
    var up=Is(g,FistPull);
    var pull=Vacuum(g,"缉拿风穴 · 命中后牵引",h.Delay+1,g.Choose(up,g.Const(60),g.Const(30),"二命延长至 1 秒"),
      CastPoint(g,center,"X"),CastPoint(g,center,"Y"),6,g.Const(.5,"内圈半径"),(w,i)=>{
        var big=g.Op("ge",w,g.Const(100),"大型目标");
        var power=g.Choose(up,g.Choose(big,g.Const(10),g.Const(4)),g.Const(3.7),"牵引强度");
        var decay=g.Choose(g.Op("and",up,big),g.Const(3),g.Const(2),"距离衰减");
        var limit=g.Op("lt",w,g.Choose(up,g.Const(151),g.Const(150)),"牵引重量上限");
        return new(power,decay,up,limit);
      });
    g.Chain(g.Entry("施放聚风蹴","begin"),check,wind,Seq(g,save,pull));
  }
}
