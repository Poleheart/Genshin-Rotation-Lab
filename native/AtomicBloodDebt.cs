namespace Rotation;

sealed partial class AtomicActors {
  void BloodOrder(SkillCanvas g,BlueprintNode hit){
    var slot=g.N("skillSlot","每名敌人独立计时",n=>{n.Key=BloodDebt;n.PerObject=true;});
    var period=g.N("skillCycle","血偿勒令 · 每五秒造成一次伤害",n=>{n.Text="replace";n.Delay=300;n.Num=300;n.Max=2;n.Duration=0;});
    Target(g,period,"current","clock");g.Wire(slot,period,"slot","slot");
    var data=Spell(1,0,"pyro",1,0,0,kind:"none",center:"current",icd:"pair") with{IcdTag="ElementalArt",IcdGroup="ArlecchinoElementalArt"};
    var tick=ActionHit(g,BloodDebt,data,"skill",BloodDebt,candidates:Members(g,"current"));
    var upgrade=If(g,AllTrue(g,Is(g,DebtBoost),g.Op("not",TargetMark(g,BloodDue))),"五秒后结清",MarkFor(g,BloodDue,1800));
    var end=g.N("skillDismiss","提前回收后终止勒令");g.Wire(slot,end,"slot","slot");
    g.Wire(period,If(g,TargetMark(g,BloodDebt),"目标仍持有血偿勒令",Steps(g,tick,upgrade),end),"in","pulse");
    var start=If(g,AllTrue(g,Is(g,DebtBoost),Is(g,DebtC2)),"二命 · 施加时已结清",MarkFor(g,BloodDue,1800),MarkFor(g,BloodDue,0));
    g.Respond(hit,"contact",ChainParts(g,MarkFor(g,BloodDebt,1800),start,period));
  }
  void DebtSkill(SkillCanvas root){
    DebtInputs(root);
    root.Wire(root.Entry("血火之刺后突进","begin"),Rush(root,21,1.4,17));
    var g=root.Cue("newLimit","战技重设回收上限",39,true,"debt","血偿勒令");
    g.Chain(HaltStatus(g,DebtLimit,2100),g.Write(DebtCap,Scale(g,g.Query("hp"),1.45,"本次战技最多获得生命值上限的 145%")));
    g=root.Cue("feast","共飨新生 · 双暴提升",38,true,"debt","血偿勒令");
    BlueprintNode Bonus(string field,string tag,double value,string name)=>AttackBuff(g,"共飨新生 · "+name,field,tag,g.Const(value),1200);
    g.Chain(g.Test(AllTrue(g,Is(g,DebtC6),g.Op("not",Has(g,DebtC6))),"六命每十五秒触发一次"),HaltStatus(g,DebtC6,900),
      Bonus("cr","normal",.1,"普通攻击暴击率"),Bonus("cd","normal",.7,"普通攻击暴击伤害"),
      Bonus("cr","burst",.1,"元素爆发暴击率"),Bonus("cd","burst",.7,"元素爆发暴击伤害"));
  }
  void Balemoon(SkillCanvas root,CastData p){
    DebtInputs(root);
    HarvestDebt(root.Cue("obtain","回收血偿勒令",22,true,"debt","血偿勒令"));
    root.Cue("reset","重置万相化灰",107,true,"state","战技冷却").Cmd("skillResetCD","重置元素战技冷却时间","skill");
    var g=root.Cue("shot0",Title(2),110,true,"attacks","元素爆发 · 发射");
    var flat=g.Choose(Is(g,DebtC6),DebtDamage(g,g.Const(7,"六命 · 生命之契比例的七倍")),g.Const(0));
    ActionHit(g,Title(2),p.Hits[0],"burst","元素爆发",flat:flat);
    g=root.Cue("restore",DebtHeal,123,true,"health","治疗");
    var heal=g.Op("add",Scale(g,DebtAmount(g),1.5,"当前生命之契的 150%"),Scale(g,g.Query("atk"),1.5,"攻击力的 150%"));
    g.Cmd("skillHealScaled","清偿生命之契并恢复生命值",DebtHeal,value:heal,configure:n=>n.Who="self");
  }
  static BlueprintNode MasqueEarly(SkillCanvas g)=>g.Op("gt",Param(g,"early_cancel","回收后提前取消","1 回收后省略重击伤害，只接冲刺或跳跃。0 完整重击。"),g.Const(0));
  void MasqueCharge(J pkg,StepData step){
    var root=new SkillCanvas(Title(0)+" · 重击");
    DebtInputs(root);
    var motion=root.Motion(step.Queue,new(step.Frames),step.Speed);
    motion.Timing.ChargeMode=step.Gate;
    var frames=new TimingOffsets(root,step);
    var early=MasqueEarly(root);
    foreach(string key in ActorOps.ActionNames.Keys.Where(k=>k is not ("dash" or "jump")))root.Data(early,motion,"block_"+key);
    var release=frames.Frame("queue",13);
    root.Data(root.Choose(early,root.Const(36),frames.Frame("length",step.Length)),motion,"length");
    root.Data(root.Choose(early,release,frames.Frame("queue",step.Queue)),motion,"queue");
    foreach(var (name,frame) in step.Frames)root.Data(root.Choose(early,release,frames.Frame("after_"+name,frame)),motion,"after_"+name);
    var g=root.Cue("obtain","重击回收血偿勒令",0,false,"debt","血偿勒令");
    var body=root.Group("harvest","回收勒令并结算命座");HarvestDebt(body);
    var combo=g.Op("eq",new AtomicEffects(g).Actor("motionState"),new AtomicEffects(g).StateMenu("normal"),"普通攻击后立即回收");
    If(g,combo,"检查衔接动作",g.Invoke("harvest"),g.Timer(12,"重击起手十二帧后回收",g.Invoke("harvest"),"independentCharacter"));
    g=root.Cue("charge0","重击伤害",0,false,"charged","重击 · 发射");
    var h=step.Hits[0];
    var plain=ActionHit(g,"重击",h,"charge","重击");
    var head=MasqueMelee(g,h,"charge",plain,"重击");
    var timer=g.Timer(h.At,"出手前摇",head,"independentCharacter");
    new TimingOffsets(g,step).Connect("at0",timer,"delay",h.At);
    g.Wire(g.Test(g.Op("not",MasqueEarly(g)),"未提前取消重击"),timer);
    pkg["actor"]["stamina"]=step.Cost;
    Install(pkg,"charge",root,step);
  }
}
