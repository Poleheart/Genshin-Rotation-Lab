namespace Rotation;

sealed partial class AtomicActors {
  const string Searing="逆焰之刃",SearingWindow="逆焰之刃接续",SearingStage="已施放逆焰之刃段数",
    SearingStacks="炙热余烬层数",SearingBonus="流火焦灼",SearingCombo="逆焰之刃保留连击",SearingUsed="战技后普攻次数";
  static void OnslaughtTraits(J pkg){
    TraitSwitch(pkg,"c4",SearingBonus,SearingBonus);
    var g=new SkillCanvas("炙热余烬");g.Resource(SearingStacks,3);
    var hit=Watch(g,"struck","承受攻击（包括护盾完全抵挡）");
    const string gate="炙热余烬触发间隔",duration="炙热余烬生效";
    var stacks=g.Choose(InTime(g,duration),g.Get(SearingStacks),g.Const(0),"过期后从零计数");
    g.Chain(hit,g.Test(AllTrue(g,OwnSource(g,hit),g.Op("not",InTime(g,gate))),"每 1.5 秒一次"),
      Status(g,gate,90),g.Write(SearingStacks,g.Op("min",g.Const(3),g.Op("add",stacks,g.Const(1)))),
      HaltStatus(g,duration,600),GiveStat(g,"每层提升攻击力","atk%",Scale(g,g.Get(SearingStacks),.1),600),
      GiveStat(g,"每层提升攻击速度","atkspd%",Scale(g,g.Get(SearingStacks),.05),600));
    AddTalent(pkg,"c2",g);
    var c=new SkillCanvas("清算黑暗的炎之剑");
    c.Resource(SearingUsed,3);
    var p=new AtomicEffects(c);
    var step=c.Write(SearingUsed,c.Op("min",c.Const(3),c.Op("add",c.Get(SearingUsed),c.Const(1))));
    c.Wire(c.Entry("普通攻击前","preAttack"),step);
    var ready=c.Op("le",c.Get(SearingUsed),c.Const(2),"按普攻次数计数，与目标数无关");
    var bonus=c.Choose(ready,c.Const(.3),c.Const(0));
    var speed=c.Choose(p.Actor("normalState"),bonus,c.Const(0));
    c.Chain(c.Entry("释放逆焰之刃","preSkill"),Status(c,SearingCombo,1),c.Set(SearingUsed,0),HaltStatus(c,"清算黑暗的炎之剑",360),GiveStat(c,"普攻速度提高","atkspd%",speed,360),
      AttackBuff(c,"普攻伤害提高","dmg%","normal",bonus,360));
    AddTalent(pkg,"c6",c);
  }
  void Onslaught(SkillCanvas root,BlueprintNode motion,CastData p){
    root.Resource(SearingStage,2);root.Resource(SearingBonus,1);
    BlueprintNode PartNumber(SkillCanvas c)=>c.Choose(Has(c,SearingWindow),c.Op("add",c.Get(SearingStage),c.Const(1)),c.Const(1),"本次战技段数");
    var follow=Has(root,SearingWindow);
    root.Resource(SearingStacks,3);
    root.Resource(SearingUsed,3);
    var left=root.Query("status",SearingWindow);
    root.Observe("逆焰之刃接续剩余帧",left);
    root.Observe(SearingStage,root.Choose(follow,root.Get(SearingStage),root.Const(0)));
    var ready=AllTrue(root,Is(root,SearingBonus),follow,root.Op("le",left,root.Const(120)));
    root.Observe("流火焦灼就绪",root.Choose(ready,root.Const(1),root.Const(0)));
    root.Observe(SearingStacks,root.Choose(Has(root,"炙热余烬生效"),root.Get(SearingStacks),root.Const(0)));
    var count=root.Op("max",root.Const(0),root.Op("subtract",root.Const(2),root.Get(SearingUsed)));
    root.Observe("六命强化普攻剩余次数",root.Choose(Has(root,"清算黑暗的炎之剑"),count,root.Const(0)));
    root.Observe("黎明附魔剩余帧",root.Query("status","黎明附魔"));
    root.Data(follow,motion,"followup");root.Data(follow,motion,"keepCooldown");
    var stage=PartNumber(root);
    void T(string port,params double[] times){
      if(port.StartsWith("after_"))motion.Timing.Cancel.TryAdd(port[6..],(int)times[0]);
      root.Data(ByTier(root,stage,"动作衔接",times),motion,port);
    }
    T("length",32,38,66);T("queue",24,28,47);T("after_attack",32,38,58);
    T("after_skill",31,37,57);T("after_burst",32,37,57);T("after_dash",24,28,47);
    T("after_jump",24,31,48);T("after_swap",30,36,66);
    var g=root.Cue("slashes","逆焰之刃 · 逐段释放",0,false,"skill","逆焰之刃");
    BlueprintNode Slash(int i,int at){
      var h=p.Hits[0] with{Delay=at,Snapshot=at};
      if(i==2)h=h with{Shape="fan",Width=2.2,Length=0,Angle=300,Y=1.2};
      if(i==3)h=h with{Width=3.5,Length=4,Y=-.3,Halt=9.6};
      var cut=ActionHit(g,Searing+" · 第 "+i+" 段",h,"skill",Searing,rate:TalentBy(g,1,i-1,"第 "+i+" 段倍率"));
      DrawParticles(g,cut,"pyro",1,.33,18);
      var next=Steps(g,g.Set(SearingStage,i==3?0:i),HaltStatus(g,SearingWindow,i==3?0:240));
      var release=Steps(g,cut,next);
      if(i==1)return release;
      var within=AllTrue(g,Is(g,SearingBonus),g.Op("le",g.Query("status",SearingWindow),g.Const(120)));
      var bonus=AttackBuff(g,SearingBonus,"dmg%","skill",g.Const(.4),at+1);
      return Seq(g,If(g,within,"距上一段施放至少两秒",bonus),release);
    }
    var part=PartNumber(g);
    If(g,g.Op("eq",part,g.Const(1)),"第一段",Slash(1,24),If(g,g.Op("eq",part,g.Const(2)),"第二段",Slash(2,28),Slash(3,46)));
  }
}
