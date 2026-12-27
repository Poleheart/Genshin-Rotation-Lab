namespace Rotation;

sealed partial class AtomicActors {
  // 0 空闲，1 左一文字，2 左斩，3 右斩，4 终结。起手时只读取一次，
  // 衔接下一刀时仍需读取后来获得的怪力与六命判定。
  static BlueprintNode OniNext(SkillCanvas g){
    var last=AllTrue(g,Same(g,Strength,1),g.Op("not",Is(g,OniFree)));
    var swing=g.Choose(Same(g,SlashNow,2),g.Const(3),g.Const(2),"左右交替");
    return g.Choose(Same(g,Strength,0),g.Const(1),g.Choose(last,g.Const(4),swing,"最后一层则终结"),"选择重击招式");
  }
  static BlueprintNode OniWindup(SkillCanvas g,BlueprintNode next){
    var p=new AtomicEffects(g);
    var state=p.Actor("motionState");
    BlueprintNode From(string k)=>g.Op("eq",state,p.StateMenu(k));
    var plain=g.Op("eq",next,g.Const(1));
    var a=g.Query("normalIndex");
    var lead=g.Choose(g.Op("eq",a,g.Const(1)),g.Const(14),g.Choose(g.Op("gt",a,g.Const(1)),g.Const(21),g.Const(0)));
    var combo=g.Op("or",Same(g,SlashNow,2),Same(g,SlashNow,3));
    var left=g.Choose(Same(g,SlashNow,3),g.Const(28),g.Const(17));
    var after=g.Choose(g.Op("eq",next,g.Const(4)),g.Choose(combo,g.Const(25),g.Const(17)),
      g.Choose(g.Op("eq",next,g.Const(2)),left,g.Choose(plain,g.Const(14),g.Const(0))));
    var plunge=g.Choose(From("plunge"),g.Choose(plain,g.Const(11),g.Const(10)),g.Const(0));
    var skill=g.Choose(From("skill"),g.Choose(plain,g.Const(14),g.Const(17)),plunge);
    return g.Choose(From("normal"),g.Choose(plain,lead,g.Const(10)),g.Choose(From("charge"),after,skill),"根据衔接动作缩短起手");
  }
  static void OniChargeMotion(SkillCanvas root){
    const string continuing="荒泷逆袈裟 · 连斩中",blocked="不可连续左一文字斩";
    root.Resource(blocked,1);
    root.Resource(continuing,1);
    var next=OniNext(root);
    var linked=root.Op("or",Same(root,SlashNow,2),Same(root,SlashNow,3));
    var begin=If(root,root.Op("not",linked),"重新开始连斩",Steps(root,root.Set(SlashSpeed,0),root.Set(SlashUsed,0)));
    var rejects=AllTrue(root,Same(root,Strength,0),Same(root,SlashNow,1));
    var setup=Steps(root,root.Write(blocked,root.Choose(rejects,root.Const(1),root.Const(0))),root.Write(continuing,root.Choose(linked,root.Const(1),root.Const(0))),
      root.Write(SlashLead,OniWindup(root,next)),root.Write(SlashNow,next));
    root.Wire(root.Entry("重击前选择招式","preCharge"),Seq(root,begin,setup));
    var motion=root.Motion(89,new(){["attack"]=131,["charge"]=131,["skill"]=131,["burst"]=131,["dash"]=89,["jump"]=89,["swap"]=130},true);
    motion.Timing.DirectCharge=true;motion.Timing.LiveCancel=true;
    root.Data(Is(root,continuing),motion,"segmented");
    root.Data(root.Choose(Same(root,Strength,0),root.Const(20),root.Const(0),"逆袈裟不消耗体力"),motion,"stamina");
    var stop=Is(root,blocked);
    root.Data(root.Op("not",stop),motion,"canStart");
    var first=Same(root,SlashNow,1);var left=Same(root,SlashNow,2);var right=Same(root,SlashNow,3);
    BlueprintNode F(int s,int l,int r,int end)=>root.Op("subtract",root.Choose(first,root.Const(s),
      root.Choose(left,root.Const(l),root.Choose(right,root.Const(r),root.Const(end)))),root.Get(SlashLead),"扣除起手缩短");
    var total=F(131,104,77,109);var at=F(89,51,24,71);var special=F(131,51,24,76);
    root.Data(total,motion,"length");root.Data(at,motion,"queue");
    root.Data(total,motion,"after_attack");root.Data(at,motion,"after_dash");root.Data(at,motion,"after_jump");
    root.Data(special,motion,"after_skill");root.Data(special,motion,"after_burst");root.Data(F(130,51,24,76),motion,"after_swap");
    var finish=root.Op("eq",next,root.Const(4),"下一击为终结");
    root.Data(root.Choose(finish,F(131,60,32,109),F(131,57,29,109),"下一刀按剩余层数衔接"),motion,"after_charge");
  }
  void OniCharge(J pkg,StepData step){
    var root=new SkillCanvas("荒泷逆袈裟");OniVars(root);OniChargeMotion(root);
    var g=root.Cue("slash","重击 · 斩击与层数消耗",0,false,"hits","重击");
    var mode=Has(g,Rage);
    var basis=step.Hits[0];
    var flat=g.Choose(Is(g,OniA4),Scale(g,g.Query("def"),.35),g.Const(0),"赤鬼之血 · 防御力的 35%");
    BlueprintNode F(int delay)=>g.Op("subtract",g.Const(delay),g.Get(SlashLead),"本击延迟");
    var normal=ActionHit(g,"左一文字斩",basis,"charge","重击",flightFrames:F(89),radius:g.Choose(mode,g.Const(4),g.Const(3)));
    var final=ActionHit(g,"荒泷逆袈裟 · 终结",basis with{Poise=143.4,Y=.6,Width=3.5},"charge","重击",
      rate:TalentBy(g,0,1,"终结伤害"),flat:flat,flightFrames:F(71),radius:g.Choose(mode,g.Const(4.3),g.Const(3.5)),offsetY:g.Choose(mode,g.Const(.8),g.Const(.6)));
    var delay=g.Choose(Same(g,SlashNow,2),F(51),F(24),"左斩或右斩");
    var slash=ActionHit(g,"荒泷逆袈裟 · 连斩",basis with{Poise=81.7,Shape="box",Y=-2,Width=3.8,Length=5.5},"charge","重击",
      rate:TalentBy(g,0,0,"连斩伤害"),flat:flat,flightFrames:delay,radius:g.Choose(mode,g.Const(5),g.Const(3.8)),
      boxLength:g.Choose(mode,g.Const(7),g.Const(5.5)),offsetY:g.Choose(mode,g.Const(-2.5),g.Const(-2)));
    var first=Same(g,SlashUsed,0);
    var halt=g.Choose(first,g.Const(4.2),g.Choose(Same(g,SlashUsed,1),g.Const(3),g.Const(1.8)),"按已消耗的怪力计算命中停顿");
    g.Data(halt,g.Doc.Groups.Single(x=>x.Id=="slash").Nodes.Last(n=>n.Type=="skillHalt"),"hitlag");
    g.Data(g.Choose(first,g.Const(143.4),g.Const(81.7)),g.Doc.Groups.Single(x=>x.Id=="slash").Nodes.Last(n=>n.Type=="skillPoise"),"poise");
    var plain=Same(g,SlashNow,1);var finish=Same(g,SlashNow,4);
    var hit=If(g,plain,"没有怪力",normal,If(g,finish,"终结一击",final,slash));
    var spend=AllTrue(g,g.Op("not",Is(g,OniFree)),g.Op("gt",g.Get(Strength),g.Const(0)));
    var debit=If(g,spend,"本次消耗一层怪力",Steps(g,g.Add(Strength,-1),g.Add(SlashUsed,1)));
    var speed=If(g,AllTrue(g,Is(g,OniA1),g.Op("not",g.Op("or",plain,finish))),"连斩加快",g.Add(SlashSpeed,1));
    ChainParts(g,hit,debit,speed,If(g,Is(g,OniC6),"六命 · 判定下一刀",OniToss(g)));
    Install(pkg,"charge",root,step);
  }
}
