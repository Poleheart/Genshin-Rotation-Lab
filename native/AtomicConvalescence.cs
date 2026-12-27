namespace Rotation;

sealed partial class AtomicActors {
  static void BubbleInnate(SkillCanvas g){
    const string settled="已获得的生命之契";
    g.Doc.Name="弹跳水疗法 · 始基力、生命之契与蓄力等级";
    g.Resource(settled,10000000,0,false).Real=true;
    var debt=Watch(g,"hpDebt","生命之契发生变化");
    var delta=FieldNumber(g,debt,"amount","生命之契变化量");
    var refund=g.Op("min",g.Const(5),Scale(g,g.Get(settled),1.0/2000,"每 2000 点回复 1 点能量"),"至多 5 点");
    var ready=g.Op("and",Is(g,settled),g.Op("eq",FieldNumber(g,debt,"current","剩余生命之契"),g.Const(0)),"清偿完成");
    var clear=Steps(g,g.Cmd("skillEnergy","清偿后回复元素能量","弹跳水疗法",value:refund),g.Set(settled,0));
    g.Chain(debt,g.Test(OwnSource(g,debt),"自身生命之契"),
      If(g,g.Op("gt",delta,g.Const(0)),"累计新获得的生命之契",g.Change(settled,delta),If(g,ready,"清偿时结算",clear)));
    var hit=Watch(g,"beforeHit","水球命中前");
    var power=Scale(g,FieldNumber(g,hit,"attackPayload","本次弹跳等级"),.05,"蓄力加成");
    var isBubble=g.Op("and",OwnSource(g,hit),TypeIs(g,"skill"),"自己的元素战技");
    g.Chain(hit,g.Test(isBubble,"水球蓄力等级加成"),g.Cmd("skillHitStat","水球伤害加成",value:power,configure:n=>n.Stat="dmg%"));
  }
  static void Convalescence(J pkg){
    var a=new SkillCanvas(BubbleWindow);
    a.Resource(BubbleRecover,64);
    var ev=Watch(a,"beforeHit","后台队友元素战技命中");
    var away=a.Op("not",a.Op("or",OwnSource(a,ev),Property(a,ev,"isActive","source")),null,"其他后台角色");
    var active=a.Op("and",Has(a,BubbleWindow),Is(a,BubbleRecover),"静养仍有次数");
    var hp=a.Op("max",a.Const(0),a.Op("subtract",a.Query("hp"),a.Const(30000)),"超出三万的生命值上限");
    var baseBoost=a.Op("min",a.Const(2800),Scale(a,hp,.08),"每千点提高 80，至多 2800");
    var c1=a.Op("min",a.Const(3500),Scale(a,hp,.1),"一命 · 每千点提高 100，至多 3500");
    var value=a.Choose(ConsAt(a,1),c1,baseBoost,"本次基础伤害加成");
    a.Chain(ev,a.Test(TypeIs(a,"skill","hold"),"元素战技伤害"),a.Test(away,"攻击者不在场"),a.Test(active,"静养生效"),
      a.Cmd("skillHitFlat","静养 · 增加本次基础伤害",value:value),a.Add(BubbleRecover,-1));
    AddTalent(pkg,"a1",a);

    var b=new SkillCanvas("细致入微的诊疗");
    var sum=new AtomicEffects(b).Team("sum","hpDebt","全队生命之契总量");
    var heal=b.Op("min",b.Const(.3),Scale(b,sum,.00003,"每 1000 点提高 3%"),"至多 30%");
    b.Wire(b.Entry("生命之契转化治疗加成","init"),b.Cmd("skillStat","提高治疗加成","细致入微的诊疗",value:heal,configure:n=>{n.Stat="heal";n.Duration=0;}));
    AddTalent(pkg,"a4",b);

    var six=new SkillCanvas("「最光辉的精灵，可否为我祷告」");
    six.Resource(BubbleHealing,999999);
    BlueprintNode Crit(string key,string label,double ratio,double cap){
      var v=six.Op("min",six.Const(cap),Scale(six,six.Query("hp"),ratio,"按当前生命值上限提高"),label+"上限");
      return six.Cmd("skillAttackMod",label,label,value:v,configure:n=>{n.HitTag="burst";n.Stat=key;n.Duration=900;n.Hitlag=true;});
    }
    six.Chain(six.Entry("水球触发治疗","change",variable:BubbleHealing),Crit("cr","元素爆发暴击率",.000004,.2),Crit("cd","元素爆发暴击伤害",.000022,1.1));
    AddTalent(pkg,"c6",six);
  }
}
