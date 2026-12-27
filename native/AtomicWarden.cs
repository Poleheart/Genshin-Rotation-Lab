namespace Rotation;

sealed partial class AtomicActors {
  const string WardenMode="寒烈的惩裁",WardenA1="公理终有辩诉之日",WardenA4="罪业终有报偿之时",WardenCount="检偿之敕 · 层数",
    WardenC1="予行恶者以惩惧",WardenC2="予骄暴者以镣锁",WardenC4="予贞苦者以拯赎",WardenC6="予无罪者以念抚",
    WardenReveal="冰牙突驰 · 启示强化",WardenFree="恩典之诫",WardenWait="恩典之诫 · 获取间隔",WardenLong="寒烈的惩裁 · 已延长",
    WardenToCharge="启示 · 下次重击",WardenToLast="启示 · 下次末段",WardenChain="迅烈倾霜拳 · 下次段数";
  static void WardenInputs(SkillCanvas g){
    FlagInputs(g,WardenA1,WardenC1,WardenC2,WardenC4,WardenC6,WardenReveal,WardenFree,WardenLong);
    g.Resource(WardenCount,5);
  }
  static BlueprintNode WardenStar(SkillCanvas g)=>AllTrue(g,Is(g,WardenReveal),Has(g,"polestar"));
  static BlueprintNode WardenActive(SkillCanvas g)=>AllTrue(g,Has(g,WardenMode),
    g.Op("gt",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5),"生命值高于 50%"));
  static void WardenInnate(SkillCanvas g,BlueprintNode enable){
    g.Resource(WardenReveal,1);g.Resource(WardenChain,5,1);
    var on=RevelationEnabled(g);
    g.Chain(enable,g.Write(WardenReveal,g.Choose(on,g.Const(1),g.Const(0))),
      g.Cmd("skillReact","直接星超导伤害提高",WardenReveal,value:Scale(g,g.Get(WardenReveal),.3),configure:n=>n.HitTag="stellarconduct"));
    var p=new AtomicEffects(g);
    var state=p.Actor("motionState");
    var resume=g.Op("or",g.Op("eq",state,p.StateMenu("dash")),g.Op("eq",state,p.StateMenu("skill")));
    var restore=g.Cmd("skillSetNormal","冲刺或冰牙突驰后继续普攻",value:g.Get(WardenChain));
    var index=g.Query("normalIndex");
    var save=g.Write(WardenChain,g.Choose(g.Op("eq",index,g.Const(4)),g.Const(1),g.Op("add",index,g.Const(2)),"保存下一段"));
    g.Wire(g.Entry("普通攻击前","preAttack"),Seq(g,If(g,resume,"恢复连段",restore),save));
    var change=Watch(g,"animation","切换动作");
    var keep=g.Op("or",p.StateIs(change,"prevState","normal"),p.StateIs(change,"prevState","skill"));
    var into=g.Op("or",p.StateIs(change,"nextState","dash"),p.StateIs(change,"nextState","skill"));
    g.Chain(change,g.Test(AllTrue(g,OwnSource(g,change),into,g.Op("not",keep)),"从其他动作转入冲刺或战技"),g.Set(WardenChain,1));
  }
  static void WardenTraits(J pkg){
    TalentFlags(pkg,("a1",WardenA1),("c1",WardenC1),("c2",WardenC2),("c6",WardenC6));
    var a=new SkillCanvas(WardenA4);a.Resource(WardenCount,5);
    var change=a.Group("gain","检偿之敕 · 每次生命变化叠一层");
    change.Chain(change.Test(AllTrue(change,HasFront(change),Has(change,WardenMode)),"前台且寒烈的惩裁生效"),change.Add(WardenCount,1));
    foreach(string kind in new[]{"hurt","drain"}){
      var loss=Watch(a,kind,kind=="hurt"?"承受伤害":"消耗生命值");
      a.Chain(loss,a.Test(OwnSource(a,loss),"自身损失生命值"),a.Invoke("gain"));
    }
    var heal=Watch(a,"heal","回复生命值");
    var restored=a.Op("subtract",FieldNumber(a,heal,"amount","回复量"),FieldNumber(a,heal,"overheal","溢出量"),"扣除溢出治疗");
    var actual=a.Op("gt",restored,a.Const(1e-9,"治疗有效门槛"),"实际生命值增加");
    a.Chain(heal,a.Test(AllTrue(a,Property(a,heal,"isSelf"),actual),"自身实际获得治疗"),a.Invoke("gain"));
    a.Chain(a.Entry("战技起手时重置检偿之敕","preSkill"),a.Set(WardenCount,0),
      GiveStat(a,WardenA4,"atk%",Scale(a,a.Get(WardenCount),.06,"每层攻击力提高 6%"),601));
    AddTalent(pkg,"a4",a);
    WardenSpeed(pkg);
  }
  static void WardenSpeed(J pkg){
    var g=new SkillCanvas(WardenC4);
    const string self="予贞苦者以拯赎 · 前台",all="予贞苦者以拯赎 · 后台";
    FlagInputs(g,WardenC4,WardenReveal);
    var heal=Watch(g,"heal","受到溢出治疗");
    var pass=AllTrue(g,Property(g,heal,"isSelf"),g.Op("gt",FieldNumber(g,heal,"overheal","溢出量"),g.Const(0)),g.Op("not",WardenStar(g)));
    var front=Steps(g,MemberMark(g,all,0,"team"),HaltStatus(g,self,240));
    var back=Steps(g,Status(g,self,0),MemberMark(g,all,360,"team"));
    g.Chain(heal,g.Test(pass,"非极星辉域强化期间有溢出治疗"),If(g,HasFront(g),"治疗时位于前台",front,back));
    // 每名接收者的受击停顿独立延长所持加成，极星辉域不与原加成叠加。
    List<BlueprintNode> bonuses=[g.Entry("四命解锁","init"),g.Set(WardenC4,1)];
    var actor=new AtomicEffects(g).Actor("id");
    for(int i=1;i<=4;i++){
      var slot=RoyalMember(g,i);
      var unit=g.N("summarize","队员编号",n=>{n.Text="max";n.Key="id";});
      g.Wire(slot,unit,"objects","objects");
      var own=g.Op("eq",unit,actor,"接收者为自身");
      var baseSpeed=g.Choose(own,g.Const(.2),g.Const(.1));
      var on=g.Op("or",AllTrue(g,own,Has(g,self)),WardenStar(g));
      var value=g.Choose(HasMemberMark(g,slot,all),g.Const(.1),g.Choose(on,baseSpeed,g.Const(0)));
      var speed=GiveStat(g,WardenC4+" · 队员 "+i,"atkspd%",value);
      g.Wire(slot,speed,"objects","objects");bonuses.Add(speed);
    }
    bonuses.Add(GiveStat(g,WardenC4+" · 极星辉域减伤","taken%",g.Choose(WardenStar(g),g.Const(-.25),g.Const(0))));
    g.Chain([..bonuses]);
    AddTalent(pkg,"c4",g);
  }
  void WardenSkill(SkillCanvas root){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,WardenMode));
    FlagInputs(root,WardenLong);
    root.Chain(root.Entry("施放冰牙突驰","begin"),root.Set(WardenLong,0),HaltStatus(root,WardenMode,601),Rush(root,15,.4));
    root.Chain(root.Entry("离场时结束战技强化","swap"),Status(root,WardenMode,0));
  }
  void WardenBurst(SkillCanvas root,CastData p){
    WardenInputs(root);
    var g=root.Cue("cast",Title(2),0,false,"shots","黑金狼噬");
    var panel=Part(g,"skillCaptureStats","施放时留存面板");
    var c2=AllTrue(g,Is(g,WardenC2),Has(g,WardenMode));
    var bonus=g.Choose(c2,Scale(g,g.Get(WardenCount),.4,"每层检偿之敕提高 40% 伤害"),g.Const(0));
    const string keyAtCast="黑金狼噬 · 施放时命座加成";
    root.Resource(keyAtCast,2,shared:false,cast:true).Real=true;
    var list=new List<BlueprintNode>{panel,g.Write(keyAtCast,bonus)};
    for(int i=0;i<p.Hits.Count;i++){
      var h=p.Hits[i];bool blade=i==p.Hits.Count-1;
      var hit=ActionHit(g,blade?"流涌之刃":Title(2)+" · 第 "+(i+1)+" 击",h,"burst","元素爆发",stored:panel);
      g.Respond(hit,"before",g.Cmd("skillHitStat","予骄暴者以镣锁",value:g.Get(keyAtCast),configure:n=>n.Stat="dmg%"));
      if(blade){
        const string key="流涌之刃 · 触发间隔";
        var ready=If(g,g.Op("not",Has(g,key)),"荒性攻击就绪",Steps(g,HaltStatus(g,key,600),hit));
        list.Add(g.Timer(h.At,"流涌之刃",ready,"independentCharacter"));
      }else list.Add(hit);
    }
    g.Chain([..list]);
  }
}
