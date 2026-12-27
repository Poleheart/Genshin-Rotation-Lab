namespace Rotation;

sealed partial class AtomicActors {
  const string NunA1="聆听忏悔的幽影",NunLong="冰枪持续时间延长",NunCrit="暗中支援的黯色 · 暴击率快照",
    NunC4="苦痛恩典",NunShred="冰枪降低物理抗性";
  static void NunTraits(J pkg){
    TalentFlags(pkg,("a1",NunA1),("c2",NunLong),("c6",NunShred));
    var share=new SkillCanvas("暗中支援的黯色");
    share.Resource(NunCrit,1).Real=true;
    var amount=Scale(share,new AtomicEffects(share).Actor("nonExtra","cr"),.15,"自身暴击率的 15%（排除二次转化）");
    var buff=GiveStat(share,NunCrit,"cr",share.Get(NunCrit),600);buff.Shared=true;Target(share,buff,"others");
    share.Chain(share.Entry("施放终命的圣礼","preBurst"),share.Write(NunCrit,share.Op("min",share.Const(.15),amount,"最多提高 15%")),buff);
    AddTalent(pkg,"a4",share);
    foreach(bool energy in new[]{false,true}){
      var g=new SkillCanvas(energy?NunC4:"罪之导引");
      var hit=Watch(g,"damage","自身造成暴击");
      var own=AllTrue(g,OwnSource(g,hit),Property(g,hit,"isActive","source"),
        energy?TypeIs(g,"skill"):TypeIs(g,"normal","charge","plunge","skill","burst"));
      var critical=TestField(g,hit,"crit","本次命中暴击");
      g.Chain(hit,g.Test(own,"自身在场"),critical);
      if(energy){
        g.Resource(NunC4,1);
        g.Wire(g.Entry("重置本次战技回复次数","preSkill"),g.Set(NunC4,1));
        g.Chain(critical,g.Test(Is(g,NunC4),"每次施放一次"),g.Set(NunC4,0),g.Cmd("skillEnergy",NunC4,NunC4,5));
      }else{
        var speed=g.Choose(new AtomicEffects(g).Actor("normalState"),g.Const(.1),g.Const(0),"普通攻击期间提高攻速");
        g.Chain(critical,AttackBuff(g,"一命 · 普攻伤害提升","dmg%","normal",g.Const(.1),240),GiveStat(g,"一命 · 普攻速度提高","atkspd%",speed,240));
      }
      AddTalent(pkg,energy?"c4":"c1",g);
    }
  }
  const string NunBehind="噬罪的告解 · 本次绕背";
  void ConfessionStep(SkillCanvas root){
    root.Resource(NunBehind,1,0,false,true);
    // Reserve the warp at cast start, as in the native world-clock task.
    // On this frame a previously launched orbit must sample the new pose.
    var g=root.Cue("step","噬罪的告解 · 贴敌并转身",23,true,"warp","闪现");
    root.Doc.Tracks.Single(t=>t.Id=="warp").Kind="worldCue";
    var target=g.N("sampleObject","主目标");Target(g,target,"primary");
    var dist=Property(g,target,"playerDistance","object");
    var radius=Property(g,target,"hitRadius","object");
    var option=TravelOptions.Backstab;
    var block=Param(g,option.Key,"无法绕背",option.Help,-1);
    var allow=g.Op("or",AllTrue(g,g.Op("lt",block,g.Const(0)),g.Op("le",radius,g.Const(2))),
      g.Op("eq",block,g.Const(0)),"允许绕背");
    var limit=RushMeters(g);
    var clearance=g.Op("add",radius,g.Const(.4),"贴身间距");
    var far=g.Op("add",dist,clearance,"绕背所需距离");
    var near=g.Op("min",limit,g.Op("max",g.Const(0),g.Op("subtract",dist,clearance)),"近侧位移");
    var moving=g.Op("gt",limit,g.Const(0));
    var valid=AllTrue(g,g.Op("gt",dist,g.Const(1e-7)),g.Op("le",dist,limit));
    var pass=AllTrue(g,allow,g.Op("or",g.Op("not",moving),AllTrue(g,valid,g.Op("ge",limit,far))));
    var step=g.Choose(Is(g,NunBehind),far,near,"闪现距离");
    var scale=g.Op("divide",step,g.Op("max",dist,g.Const(1e-7)));
    var move=g.N("skillMove","闪现至落点并朝向敌人",n=>n.FacePrimary=true);Target(g,move,"active");
    foreach(var axis in new[]{"x","y"}){
      var start=new AtomicEffects(g).ActiveStat(axis,"起点 "+axis);
      var delta=g.Op("subtract",Property(g,target,axis,"object"),start);
      g.Data(g.Op("add",start,g.Op("multiply",delta,scale),"闪现落点 "+axis),move,axis);
    }
    g.Chain(g.Test(AllTrue(g,HasFront(g),Property(g,target,"alive","object")),"主目标仍在场"),
      g.Write(NunBehind,g.Choose(pass,g.Const(1),g.Const(0))),g.Test(AllTrue(g,moving,valid),"需要移位"),move);
  }
  void NunCast(SkillCanvas root,bool burst,CastData p){
    if(!burst){
      root.Resource(NunA1,1);
      ConfessionStep(root);
      var behind=Is(root,NunBehind);
      var hit=ActionHit(root,"噬罪的告解 · 刺击",p.Hits[0],"skill","刺击");
      var gain=GiveStat(root,NunA1,"cr",root.Const(.12),300);
      FirstResponse(root,hit,If(root,root.Op("and",Is(root,NunA1),behind),"从背后命中",gain));
      root.Wire(root.Entry("噬罪的告解","begin"),hit);
      var g=root.Cue("second","转身斩击",38,true,"attacks","战技");
      var slash=ActionHit(g,"噬罪的告解 · 斩击",p.Hits[1],"skill","斩击");
      SpellParticle(g,slash,1,"cryo");
      return;
    }
    FlagInputs(root,NunLong,NunShred);
    BlueprintNode Attack(SkillCanvas g,string label,HitData h){
      var hit=ActionHit(g,label,h,"burst",label);
      g.Respond(hit,"contact",If(g,Is(g,NunShred),"六命 · 实际命中目标减抗",Shred(g,NunShred,"physical",g.Const(-.2),600)));
      return hit;
    }
    root.Wire(root.Entry("终命的圣礼","begin"),Attack(root,"终命的圣礼 · 挥击",p.Hits[0]));
    var field=root.Cue("spear","冰枪落地与持续伤害",56,true,"spear","冰枪");
    var attacks=new List<BlueprintNode>{Attack(field,"终命的圣礼 · 冰枪",p.Hits[1])};
    for(int i=1;i<=6;i++){
      var wave=Attack(field,"冰枪 · 第 "+i+" 次寒气",p.Hits[2] with{Delay=i*120});
      attacks.Add(i<=4?wave:If(field,Is(field,NunLong),"二命 · 延长四秒",wave));
    }
    ChainParts(field,[..attacks]);
  }
}
