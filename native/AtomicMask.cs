namespace Rotation;

sealed partial class AtomicActors {
  // Keep the additional charge on an independently removable source. The
  // motion reads it at initialization before any skill can consume a charge.
  const string AdditionalUse="战技额外使用次数";
  static (int level,int basic) MoreUses(string hero)=>hero switch{
    "xiao"=>(1,2),"xianyun"=>(1,1),"lanyan"=>(6,1),"lynette"=>(4,1),_=>(0,1)
  };
  static void AddUseInput(SkillCanvas g,string hero){
    var (level,basic)=MoreUses(hero);
    if(level==0)return;
    g.Resource(AdditionalUse,1);
    g.Data(g.Op("add",g.Const(basic),g.Get(AdditionalUse),"初始使用次数"),g.Doc.Nodes.Single(n=>n.Type=="skillMotion"),"initialCharges");
  }
  const string Mask="夜叉傩面",MaskStart="夜叉傩面起始帧",MaskStacks="风轮两立增伤层数",MaskBoost="风轮两立强化",
    MaskWindow="六命免冷却帧数",MaskC6="下落双目标恢复战技",MaskFree="风轮两立不消耗次数",MaskHarvest="施放时可产球";
  static void OpeningStat(J pkg,string slot,string trigger,string name,string field,double amount,int frames,string who="self"){
    var g=new SkillCanvas(name);
    g.Chain(g.Entry(name,trigger),GiveStat(g,name,field,g.Const(amount),frames,who));
    AddTalent(pkg,slot,g);
  }
  const string MaskArea="夜叉傩面 · 起手时扩大范围";
  static void MaskMeleeStart(SkillCanvas g){
    g.Resource(MaskArea,1,0,false,true);
    g.Chain(g.Entry("记录出手范围","begin"),g.Write(MaskArea,g.Choose(Has(g,Mask),g.Const(1),g.Const(0))));
  }
  static void MaskMeleeRange(SkillCanvas g,BlueprintNode range,HitData hit,bool charged){
    var active=Is(g,MaskArea);
    var radius=charged?3.2:hit.Shape=="box"?(hit.Length==3?1.7:1.6):hit.Width==2?2.4:hit.Width==1.8?2:1.8;
    g.Data(g.Choose(active,g.Const(radius),g.Const(hit.Width),"傩面扩大攻击范围"),range,"width");
    if(hit.Shape=="box")g.Data(g.Choose(active,g.Const(hit.Length==3?3.2:3),g.Const(hit.Length),"傩面延长突刺"),range,"length");
  }
  static void MaskTraits(J pkg){
    var a=new SkillCanvas("降魔 · 平妖大圣");
    a.Resource(MaskStart,99999999);
    var elapsed=a.Op("subtract",a.Clock("frame"),a.Get(MaskStart),"开大后经过帧数");
    var stacks=a.Op("add",a.Const(1),a.Op("floor",a.Op("divide",elapsed,a.Const(180))),"每三秒增加一层");
    var gain=Scale(a,a.Op("min",stacks,a.Const(5)),.05);
    a.Wire(a.Entry("突破一","init"),GiveStat(a,Mask+" · 增伤","dmg%",a.Choose(Has(a,Mask),gain,a.Const(0))));
    AddTalent(pkg,"a1",a);
    var b=new SkillCanvas("坏劫 · 国土碾尘");
    b.Resource(MaskStacks,3);
    var reset=If(b,b.Op("not",Has(b,MaskBoost)),"旧层到期",b.Set(MaskStacks,0));
    var add=Seq(b,reset,Steps(b,b.Add(MaskStacks,1),HaltStatus(b,MaskBoost,420)));
    b.Chain(b.Entry("施放风轮两立","preSkill"),b.Timer(15,"施放后增加一层",add,"independent"));
    var value=b.Choose(Has(b,MaskBoost),Scale(b,b.Get(MaskStacks),.15),b.Const(0));
    b.Wire(b.Entry("突破四","init"),AttackBuff(b,MaskBoost,"dmg%","skill",value));
    AddTalent(pkg,"a4",b);
    var two=new SkillCanvas("后台元素充能效率");
    two.Wire(two.Entry("第二命","init"),GiveStat(two,two.Doc.Name,"er",two.Choose(new AtomicEffects(two).Actor("isActive"),two.Const(0),two.Const(.25))));
    AddTalent(pkg,"c2",two);
    var four=new SkillCanvas("神通 · 诸苦灭尽");
    const string guard="四命防御力提升";
    four.Resource(guard,1).Exposed=false;
    var low=four.Op("lt",new AtomicEffects(four).Actor("hpRatio"),four.Const(.5));
    var sample=four.Write(guard,four.Choose(low,four.Const(1),four.Const(0)));
    four.Chain(Watch(four,"begin","队伍就绪后检查生命值"),GiveStat(four,four.Doc.Name,"def%",four.Get(guard)),
      PulseTask(four,"每 18 帧检查生命值是否低于一半",0,18,2001,sample));
    AddTalent(pkg,"c4",four);
    TraitSwitch(pkg,"c6",MaskC6,MaskC6);
    var jump=new SkillCanvas("夜叉傩面 · 跳跃");
    var enabled=AllTrue(jump,Has(jump,Mask),jump.Op("not",new AtomicEffects(jump).Actor("jumpAssist")));
    var timing=jump.Motion(5,new(){["low_plunge"]=5,["high_plunge"]=6});
    jump.Data(jump.Op("not",enabled),timing,"defaultMove");
    jump.Wire(jump.Entry("傩面跳跃","begin"),PhaseMark(jump,"夜叉傩面 · 跳跃","J"));
    Bind(pkg,"jump",jump,58);
  }
  void MaskSkill(SkillCanvas g){
    g.Resource(MaskHarvest,1,0,false,true);
    var motion=g.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    g.Data(g.Choose(Has(g,MaskFree),g.Const(0),g.Const(600)),motion,"cooldown");
    g.Chain(g.Entry("记录本次产球资格","begin"),g.Write(MaskHarvest,g.Choose(Has(g,Mask),g.Const(0),g.Const(1))),Rush(g,12));
  }
  void MaskBurst(SkillCanvas root){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,Mask));
    root.Resource(MaskStart,99999999);
    root.Resource(MaskWindow,72,72).Exposed=false;
    root.Resource(MaskStacks,3);
    root.Observe("夜叉傩面剩余帧",root.Query("status",Mask));
    root.Observe("六命免冷却剩余帧",root.Query("status",MaskFree));
    root.Observe(MaskStacks,root.Choose(Has(root,MaskBoost),root.Get(MaskStacks),root.Const(0)));
    root.Chain(root.Entry("离场结束爆发","swap"),Status(root,Mask,0));
    var g=root.Cue("mask",Mask,0,true,"mechanics","状态与资源");
    var frames=Param(g,"c6_window",MaskWindow,"可填 1 至 72。默认 72 兼容三连战技，填 60 按 1 秒计算。",72);
    var span=g.Choose(g.Op("gt",frames,g.Const(0)),g.Op("min",g.Const(72),frames),g.Const(72));
    var cmds=new List<BlueprintNode>{g.Write(MaskStart,g.Clock("frame")),g.Write(MaskWindow,span),HaltStatus(g,Mask,957)};
    foreach(string tag in new[]{"normal","charge","plunge"}){
      var gain=g.Choose(Has(g,Mask),Ratio(g,2,0,"伤害加成"),g.Const(0));
      cmds.Add(AttackBuff(g,"靖妖傩舞 · "+ActorOps.Filters[tag],"dmg%",tag,gain,957));
    }
    var drain=g.Op("multiply",new AtomicEffects(g).Actor("currentHP"),Ratio(g,2,1,"扣血比例"));
    var each=Steps(g,g.Test(Has(g,Mask)),g.Cmd("skillDrain","消耗当前生命",Mask,value:drain,configure:n=>n.Who="self"));
    cmds.Add(PulseTask(g,"周期扣除生命值",117,60,14,each));
    g.Chain([..cmds]);
  }
  static void MaskSnapshot(SkillCanvas g,BlueprintNode snapshot){
    var el=g.N("menuValue","夜叉傩面 · 风元素",n=>MenuCatalog.Configure(n,"attack/element","anemo"));
    g.Wire(el,snapshot,"snapshotElement","menu");g.Data(Has(g,Mask),snapshot,"snapshotWhen");
  }
  static void MaskLanding(SkillCanvas g,BlueprintNode hit){
    var info=Part(g,"skillHitRead","当前命中的目标序号");
    g.Wire(hit,info,"ref","hit");
    var second=g.N("eq","本次下落命中第二名敌人");
    g.Wire(info,second,"a","ordinal");g.Data(g.Const(2),second,"b");
    var ready=AllTrue(g,second,Has(g,Mask),Is(g,MaskC6),g.Op("not",Has(g,MaskFree)));
    var window=HaltStatus(g,MaskFree,72);
    g.Data(g.Get(MaskWindow),window,"duration");
    var free=Steps(g,g.Test(ready),g.Cmd("skillResetCD","恢复一次战技","skill"),window);
    g.Respond(hit,"contact",free);
  }
  void MaskFall(SkillCanvas root,BlueprintNode motion,StepData step,bool high){
    root.Resource(MaskC6,1);
    root.Resource(MaskWindow,72,72).Exposed=false;
    var crane=new AtomicEffects(root).Actor("jumpAssist");
    var mask=Has(root,Mask);
    var alone=high?new Dictionary<string,int>{{"attack",61},{"jump",65},{"swap",64}}:
      new(){{"attack",60},{"skill",59},{"dash",60},{"jump",61}};
    int[] both=high?[61,62,62,62,62,64]:[59,58,58,59,60,62];
    int length=high?66:62;
    BlueprintNode Pick(int original,int combined,int solo)=>root.Choose(crane,
      root.Choose(mask,root.Const(combined),root.Const(original)),root.Const(solo),"根据跳跃来源确定时序");
    root.Data(Pick(step.Length,step.Length,length),motion,"length");
    root.Data(Pick(step.Queue,both[high?0:1],high?61:59),motion,"queue");
    int j=0;
    foreach(string k in new[]{"attack","skill","burst","dash","jump","swap"}){
      root.Data(Pick(step.Frames[k],both[j++],alone.GetValueOrDefault(k,length)),motion,"after_"+k);
    }
    var afterJump=root.Op("gt",root.Query("priorAction","jump"),root.Const(0));
    root.Data(AllTrue(root,mask,afterJump),motion,"airPass");
  }
  BlueprintNode MaskFallHit(SkillCanvas g,HitData hit,bool high,bool collision,string name){
    var crane=new AtomicEffects(g).Actor("jumpAssist");
    var mask=Has(g,Mask);
    var xy=hit.Snapshot;
    var mark=g.Choose(crane,g.Choose(mask,g.Const(xy+1),g.Const(xy)),g.Const(collision?38:46));
    if(collision)return ActionHit(g,name,hit,"plunge","下落期间",snapshotFrames:mark);
    var strong=AllTrue(g,crane,g.Op("not",mask));
    var normal=ActionHit(g,name,hit,"plunge","坠地冲击",snapshotFrames:mark,keepCallbacks:true);
    var special=ActionHit(g,name,hit with{Poise=high?225:150,Width=high?6:4},"plunge","傩面坠地冲击",snapshotFrames:mark,keepCallbacks:true);
    MaskLanding(g,normal);MaskLanding(g,special);
    return If(g,strong,"只有闲云的跳跃加成",normal,special);
  }
}
