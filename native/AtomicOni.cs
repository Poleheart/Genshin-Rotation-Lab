namespace Rotation;

sealed partial class AtomicActors {
  const string Rage="怒目鬼王",Strength="乱神之怪力",OniATK="怒目鬼王 · 防御转攻击",OniA1="荒泷第一",OniA4="赤鬼之血",
    OniC1="倘若不知，我讲你听",OniC6="在下荒泷一斗是也",OniFree="荒泷逆袈裟 · 下次不消耗层数",OniLast="喧哗屋传说 · 保存的段数",
    SlashNow="荒泷逆袈裟 · 本次斩击",SlashLead="荒泷逆袈裟 · 缩短帧",SlashUsed="本轮已消耗的怪力",SlashSpeed="荒泷第一 · 速度层数";
  static void OniVars(SkillCanvas g){
    FlagInputs(g,OniA1,OniA4,OniC1,OniC6,OniFree);
    g.Resource(Strength,5);g.Resource(OniLast,4,1);
    g.Resource(SlashNow,4);g.Resource(SlashLead,28);g.Resource(SlashUsed,99);g.Resource(SlashSpeed,3);
  }
  static BlueprintNode OniToss(SkillCanvas g){
    var roll=DrawReal(g,"六命 · 保留层数判定");
    return Steps(g,roll,g.Write(OniFree,g.Choose(g.Op("lt",roll,g.Const(.5)),g.Const(1),g.Const(0))));
  }
  static void OniTraits(J pkg){
    TalentFlags(pkg,("a4",OniA4),("c1",OniC1));
    EndStanceBonus(pkg,"奉行牢狱，茶饭之所",795,true,.2,.2);
    var s=new SkillCanvas(OniC6);OniVars(s);
    s.Chain(s.Entry("开启六命","init"),s.Set(OniC6,1),AttackBuff(s,"重击暴击伤害提高","cd","charge",s.Const(.7)),OniToss(s));
    AddTalent(pkg,"c6",s);
    var a=new SkillCanvas(OniA1);OniVars(a);
    var f=new AtomicEffects(a);
    var speed=a.Choose(a.Op("eq",f.Actor("motionState"),f.StateMenu("charge")),Scale(a,a.Get(SlashSpeed),.1),a.Const(0));
    var slash=AllTrue(a,a.Op("eq",f.Actor("motionState"),f.StateMenu("charge")),a.Op("gt",a.Get(SlashNow),a.Const(1),"左右斩或终结斩"));
    a.Chain(a.Entry("启用荒泷第一","init"),a.Set(OniA1,1),GiveStat(a,OniA1,"atkspd%",speed),StancePoise(a,OniA1,100,slash));
    AddTalent(pkg,"a1",a);
  }
  static void OniSnapshot(SkillCanvas g,BlueprintNode snapshot){
    var geo=g.N("menuValue","怒目鬼王 · 岩元素",n=>MenuCatalog.Configure(n,"attack/element","geo"));
    g.Wire(geo,snapshot,"snapshotElement","menu");g.Data(Has(g,Rage),snapshot,"snapshotWhen");
  }
  void OniBurst(SkillCanvas root){
    OniVars(root);root.Resource(OniATK,999999).Real=true;
    var amount=root.Op("multiply",new AtomicEffects(root).NonExtraTotal("def"),Ratio(root,2,0,"防御力转化率"));
    var boost=GiveStat(root,OniATK,"atk",root.Get(OniATK),795);boost.Shared=true;
    var fast=root.Choose(new AtomicEffects(root).Actor("normalState"),root.Const(.1),root.Const(0));
    var speed=GiveStat(root,"怒目鬼王 · 普攻攻速","atkspd%",root.Choose(Has(root,Rage),fast,root.Const(0)),795);
    var opt=Param(root,"prestack","首段取消叠层","第一段普攻衔接爆发时设为 1 可额外积累一层怪力");
    var stack=AllTrue(root,root.Op("gt",opt,root.Const(0)),new AtomicEffects(root).Actor("normalState"),root.Op("eq",root.Query("normalIndex"),root.Const(1)));
    var pre=If(root,stack,"首段普攻转爆发",OniGain(root,1));
    var penalty=root.Choose(Has(root,Rage),root.Const(-.2),root.Const(0),"怒目鬼王期间全抗降低 20%");
    root.Wire(root.Entry("自身抗性修正","init"),AllResistance(root,penalty,Rage,0));
    var start=Steps(root,root.Write(OniATK,amount),boost,speed,HaltStatus(root,Rage,795));
    root.Wire(root.Entry("进入怒目鬼王","begin"),Seq(root,pre,start));
    root.Chain(root.Entry("退场解除强化","swap"),root.Set(OniATK,0),Status(root,Rage,0));
    var one=root.Cue("stack",OniC1,75,false,"gain","乱神之怪力");
    var timer=PulseTask(one,"每半秒积累一层",60,30,3,OniGain(one,1),true);
    one.Chain(one.Test(Is(one,OniC1),"解锁一命"),Seq(one,OniGain(one,2),Slot(one,OniC1,timer)));
    OniRefund(root);
    var f=new AtomicEffects(root);
    var prior=f.Actor("motionState");
    var keep=root.Op("or",root.Op("eq",prior,f.StateMenu("skill")),root.Op("eq",prior,f.StateMenu("dash")));
    var load=root.Cmd("skillSetNormal","冲刺或战技后延续普通攻击",value:root.Get(OniLast));
    var index=root.Query("normalIndex");
    var next=root.Choose(root.Op("eq",index,root.Const(3)),root.Const(1),root.Op("add",index,root.Const(2)));
    root.Wire(root.Entry("普攻前恢复连段","preAttack"),Seq(root,If(root,keep,"延续段数",load),root.Write(OniLast,next)));
    var ev=Watch(root,"animation","动作切换");
    var before=root.Op("or",f.StateIs(ev,"prevState","normal"),f.StateIs(ev,"prevState","skill"));
    var to=root.Op("or",f.StateIs(ev,"nextState","dash"),f.StateIs(ev,"nextState","skill"));
    var reset=If(root,AllTrue(root,to,root.Op("not",before)),"连段中断",root.Set(OniLast,1));
    var clear=If(root,root.Op("not",f.StateIs(ev,"nextState","charge")),"重击连斩结束",
      Steps(root,root.Set(SlashNow,0),root.Set(SlashSpeed,0),root.Set(SlashUsed,0)));
    root.Chain(ev,root.Test(OwnSource(root,ev)),Seq(root,reset,clear));
  }
  static void OniNormal(SkillCanvas g,BlueprintNode m,StepData p,int i){
    OniVars(g);
    // When the swing starts the stack may not exist yet. Re-read it
    // for the charged follow-up, including a same-frame first contact.
    var full=Is(g,Strength);
    int plain=new[]{41,51,57,83}[i],boosted=new[]{33,36,43,83}[i];
    m.Timing.LiveCancel=true;
    m.Timing.Cancel.TryAdd("charge",plain);m.Timing.Cancel.TryAdd("attack",boosted);
    g.Data(g.Choose(full,g.Const(boosted),g.Const(plain)),m,"length");
    g.Data(g.Choose(full,g.Const(new[]{23,27,21,52}[i]),g.Const(plain)),m,"after_charge");
  }
  static BlueprintNode OniGain(SkillCanvas g,int n){
    const string life=Strength+" · 存续";
    var clear=If(g,g.Op("not",InTime(g,life)),"期间没有获得新层",g.Set(Strength,0));
    var expiry=g.Timer(3600,"60 秒后检查怪力是否到期",clear,"independent");
    return Steps(g,g.Add(Strength,n),Status(g,life,3600),expiry);
  }
  void OniBlow(SkillCanvas g,BlueprintNode hit,HitData h,string title,int i){
    var wide=h with{Width=i==3?3.8:3.5,Length=i==3?8:0,Y=i==3?-1.7:.8};
    var boosted=ActionHit(g,title+" · 怒目鬼王",wide,"normal","普通攻击");
    if(i is 1 or 3)FirstResponse(g,hit,OniGain(g,i==3?2:1));
    FirstResponse(g,boosted,OniGain(g,i==3?2:1));
    If(g,Has(g,Rage),"怒目鬼王扩大攻击范围",boosted,hit);
  }
}
