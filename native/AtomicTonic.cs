namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode TonicMotion(SkillCanvas g,StepData p,bool held){
    CareVars(g);
    var flight=Night(g);
    Dictionary<string,int> air=new(){["aim"]=0,["skill"]=0,["burst"]=0,["dash"]=0,["jump"]=0,["swap"]=0,
      ["charge"]=42,["attack"]=54,["walk"]=held?42:54};
    var after=p.Frames.Keys.Union(air.Keys).ToDictionary(k=>k,k=>p.Frames.GetValueOrDefault(k,p.Length));
    var m=g.Motion(p.Queue,after,p.Speed);
    var ext=held?Scale(g,g.Get(CareExtra),11,"六命追加射击延长十一帧"):null;
    void Pick(string port,int ground,int value,bool delay=true){
      var selected=g.Const(value);
      if(held&&delay)selected=g.Op("add",selected,ext);
      g.Data(g.Choose(flight,selected,g.Const(ground),"按是否飞行选取"),m,port);
    }
    Pick("length",p.Length,54);Pick("queue",p.Queue,0,false);
    foreach(var (k,v) in after)Pick("after_"+k,v,air.GetValueOrDefault(k,54));
    if(held){
      var roll=DrawReal(g,"羽结所庇的诺言 · 发射判定");
      var bonus=If(g,g.Op("le",roll,g.Const(.5)),"50% 概率连射",g.Set(CareExtra,1));
      g.Chain(g.Entry("长按发射前","preCharge"),g.Set(CareExtra,0),g.Test(AllTrue(g,flight,Is(g,CareC6)),"六命 · 正在飞行"),roll,bonus);
      g.Data(flight,m,"speed");
      MotionState(g,m,flight,"normal","charge");
      g.Data(g.Choose(flight,g.Const(0),g.Const(p.Cost)),m,"stamina");
      m.Timing.ChargeMode=p.Gate;
    }else g.Data(g.Choose(flight,g.Const(1),g.Const(0)),m,"nextNormal");
    return m;
  }
  BlueprintNode TonicEffects(SkillCanvas g,bool held){
    string cd=held?"秘药弹 · 长按治疗间隔":"秘药弹 · 点按治疗间隔";
    var dice=DrawReal(g,"微粒判定");
    var amount=g.Choose(g.Op("lt",dice,g.Const(.3)),g.Const(5),g.Const(4),"30% 概率多一颗");
    var particles=g.Cmd("skillParticle","产生风元素微粒",CareParticle,value:amount,configure:n=>n.Element="anemo");
    var orb=If(g,g.Op("not",Is(g,CareParticle)),"本轮首次命中",Steps(g,g.Set(CareParticle,1),dice,particles));
    var hp=g.Op("add",g.Op("multiply",g.Query("em"),TalentBy(g,1,1,"秘药弹 · 元素精通倍率")),TalentBy(g,1,2,"秘药弹 · 固定回复量"));
    var heal=g.Cmd("skillHealScaled","秘药弹 · 全队治疗","秘药弹",value:hp,configure:n=>n.Who="team");
    var grant=If(g,g.Op("not",Has(g,cd)),"同类治疗间隔六帧",Steps(g,HaltStatus(g,cd,6),heal));
    var energy=g.Cmd("skillEnergy","藤典药剂 · 回复六点元素能量",CareC1,6);
    var refund=If(g,AllTrue(g,Is(g,CareC1),g.Op("not",Has(g,CareEnergy))),"一命 · 每八秒至多一次",Steps(g,energy,HaltStatus(g,CareEnergy,480)));
    return ChainParts(g,orb,grant,refund);
  }
  void TonicShot(SkillCanvas root,HitData h,string title,bool held){
    var g=root.Cue("tonic",held?"长按或重击":"点按或普通攻击",0,false,"hits","秘药弹");
    BlueprintNode Travel()=>Param(g,"travel","飞行帧数","秘药弹和普通攻击的额外飞行帧数。");
    var baseHit=ActionHit(g,title,h,held?"charge":"normal",held?"重击":"普通攻击");
    if(!held){
      var at=g.Timer(h.At,"普通攻击出手",baseHit,"independentCharacter");
      g.Data(g.Op("add",g.Const(h.At),Travel()),at,"delay");baseHit=at;
    }
    var data=Spell(1,0,"anemo",3,0,0,center:"primary",kind:"none",icd:"pair") with{
      IcdTag="IfaSkill",IcdGroup="IfaSkillHit",Nightsoul=true};
    var regular=ActionHit(g,"秘药弹",data,"normal","秘药弹",rate:TalentBy(g,1,0,"秘药弹倍率"),snapshotFrames:Travel(),keepCallbacks:true);
    FirstResponse(g,regular,TonicEffects(g,held));
    var tap=g.Timer(held?1:3,"发射前检查飞行状态",Steps(g,g.Test(Night(g)),regular),"independentCharacter");
    if(held){
      var bonus=ActionHit(g,"秘药弹 · 六命",data,"normal","额外秘药弹",rate:g.Const(1.2));
      var extra=g.Timer(12,"第十二帧追加一击",Steps(g,g.Test(Night(g)),bonus),"independentCharacter");
      g.Chain(tap,g.Test(Is(g,CareExtra),"触发连射"),extra);
    }
    If(g,Night(g),"正在飞行",tap,baseHit);
  }
  void TonicHold(J pkg,StepData step){
    var g=new SkillCanvas("秘药弹 · 长按");
    pkg["actor"]["stamina"]=step.Cost;
    TonicMotion(g,step,true);TonicShot(g,step.Hits[0],Title(0)+" · 重击",true);
    Install(pkg,"charge",g,step);
  }
}
