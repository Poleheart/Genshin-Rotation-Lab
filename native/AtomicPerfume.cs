namespace Rotation;

sealed partial class AtomicActors {
  const string AromaA1="余薰",AromaC1="淡香浸析",AromaC2="湖光顶调",AromaC4="柔灯心韵",AromaC6="茉洁香迹",
    AromaCase="柔灯之匣",AromaLevel="柔灯之匣 · 阶级",AromaPrev="三阶前的阶级",AromaScent="香韵",AromaState="柔灯之匣 · 重新部署",
    AromaReset="未收集香韵的降阶间隔",AromaCD="香韵 · 燃烧间隔",AromaTravel="香露飞行帧",AromaPower="香迹留痕",
    AromaCount="香迹留痕 · 已生成香韵",AromaClock="柔灯之匣 · 攻击与收集",AromaStep="柔灯之匣 · 收集轮次";
  static void AromaVars(SkillCanvas g){
    FlagInputs(g,AromaA1,AromaC1,AromaC2,AromaC4,AromaC6);
    g.Resource(AromaScent,9999);g.Resource(AromaCount,4);g.Resource(AromaLevel,3);
    g.Resource(AromaState,99999);g.Resource(AromaTravel,3600,5);g.Resource(AromaPrev,2,1);
  }
  static void AromaTalents(J pkg){
    TalentFlags(pkg,("a1",AromaA1),("c2",AromaC2),("c4",AromaC4),("c6",AromaC6));
    var a=new SkillCanvas("精馏");
    var before=Watch(a,"beforeHit","自身攻击即将命中");
    var gain=a.Op("min",a.Const(.36),Scale(a,a.Query("atk"),.00015,"每千点攻击力提高 15%"),"增伤上限 36%");
    var on=AllTrue(a,OwnSource(a,before),Property(a,before,"burning"),TypeIs(a,"attackModified"));
    a.Chain(before,a.Test(on,"命中燃烧中的敌人"),a.Cmd("skillHitStat","精馏 · 提高本击伤害",value:gain,configure:n=>n.Stat="dmg%"));
    AddTalent(pkg,"a4",a);
    var c=new SkillCanvas(AromaC1);
    FlagInputs(c,AromaC1);c.Resource(AromaScent,9999);
    var dmg=AttackBuff(c,"淡香浸析 · 提升战技伤害","dmg%","skill",c.Const(.2));
    c.Chain(c.Entry("解锁一命","init"),c.Set(AromaC1,1),c.Test(HasAsc(c,1),"已突破一阶"),dmg);
    var use=c.Group("gain","生成额外香韵");
    use.Chain(use.Test(use.Op("not",Has(use,AromaC1)),"每 2.9 秒一次"),HaltStatus(use,AromaC1,174),use.Add(AromaScent,1),HaltStatus(use,AromaReset,480));
    var rx=Watch(c,"reaction","队伍触发燃烧");
    c.Chain(rx,c.Test(c.N("eventKey","燃烧",n=>n.Key="burning")),c.Invoke("gain"));
    var contact=Watch(c,"damage","队伍造成草元素伤害");
    var fire=AllTrue(c,c.N("eventElement","草元素",n=>n.Element="dendro"),Property(c,contact,"burning"));
    c.Chain(contact,c.Test(fire,"燃烧中的敌人受到草元素伤害"),c.Invoke("gain"));
    AddTalent(pkg,"c1",c);
  }
  static BlueprintNode AromaStart(SkillCanvas g){
    const string icd="茉洁香迹 · 触发间隔";
    return If(g,AllTrue(g,Is(g,AromaC6),g.Op("not",Has(g,icd))),"六命强化就绪",
      Steps(g,g.Set(AromaCount,0),HaltStatus(g,AromaPower,300),HaltStatus(g,icd,720)));
  }
  BlueprintNode AromaMelee(SkillCanvas g,BlueprintNode normal,HitData h,string tag){
    var extra=Scale(g,g.Query("atk"),3,"额外三倍攻击力");
    var strong=ActionHit(g,"香迹留痕",h with{Element="dendro",NoInfusion=true},tag,"香迹留痕",flat:extra);
    var finish=If(g,Same(g,AromaCount,4),"累计四份香韵时结束",Status(g,AromaPower,0));
    FirstResponse(g,strong,Steps(g,g.Add(AromaScent,1),HaltStatus(g,AromaReset,480),g.Add(AromaCount,1),finish));
    return If(g,Has(g,AromaPower),"茉洁香迹期间转为草元素伤害",strong,normal);
  }
  static void AromaParticle(SkillCanvas g,BlueprintNode hit){
    FirstResponse(g,hit,g.Cmd("skillParticle","香露 · 产生一枚草元素微粒","香露",1,configure:n=>{n.Element="dendro";n.ICD=150;n.Hitlag=true;}));
  }
  static void PerfumeContact(SkillCanvas g,BlueprintNode hit){
    var info=Part(g,"skillResultRead","实际命中的伤害");g.Wire(hit,info,"ref","result");
    var dealt=g.N("gt","伤害大于零");g.Wire(info,dealt,"a","damage");g.Data(g.Const(0),dealt,"b");
    var low=Shred(g,"湖光顶调 · 降低草抗","dendro",g.Const(-.3),600,"current");
    g.Respond(hit,"contact",If(g,AllTrue(g,Is(g,AromaC2),dealt),"二命 · 对目标造成伤害",low));
  }
  static BlueprintNode AromaChooseTravel(SkillCanvas g){
    var time=Param(g,"travel","香露飞行帧","默认 5 帧。二阶的第二枚在此基础上延后 18 帧。",5);
    return g.Write(AromaTravel,g.Op("max",time,g.Const(0)));
  }
  void PerfumeBurst(SkillCanvas root,CastData p){
    AromaVars(root);
    var g=root.Cue("perfume","柔灯之匣 · 三阶与恢复",0,false,"attacks",AromaCase);
    var upper=BranchHit(g,"三阶柔灯之匣",p.Hits[0],true,0);
    var four=Is(g,AromaC4);
    var pulse=PulseTask(g,"每 18 帧洒落香露",18,18,9,upper,true);
    g.Data(g.Choose(four,g.Const(16),g.Const(9),"四命延长两秒"),pulse,"count");
    var prev=g.Choose(Has(g,AromaCase),g.Get(AromaLevel),g.Const(1),"爆发前没有柔灯则恢复至一阶");
    var state=HaltStatus(g,AromaCase,168);g.Data(g.Choose(four,g.Const(288),g.Const(168)),state,"duration");
    var promote=Steps(g,g.Write(AromaPrev,prev),g.Set(AromaLevel,3),state,HaltStatus(g,AromaReset,480),
      g.Add(AromaState,1),Seq(g,AromaStart(g),pulse));
    var recover=Steps(g,g.Write(AromaLevel,g.Get(AromaPrev)),HaltStatus(g,AromaCase,1320),g.Add(AromaState,1));
    var restore=g.Timer(306,"按原阶级重新部署柔灯之匣",recover,"independentCharacter");
    g.Data(g.Choose(four,g.Const(426),g.Const(306),"三阶结束后再过 42 帧"),restore,"delay");
    g.Chain(AromaChooseTravel(g),g.Timer(96,"升至三阶",promote,"independentCharacter"),restore);
  }
  void PerfumeSkill(SkillCanvas root,CastData p){
    AromaVars(root);root.Resource(AromaStep,3);
    var g=root.Cue("place","柔灯之匣 · 一阶",0,false,"attacks",AromaCase);
    const string key="灵息之刺 · 触发间隔";
    var open=ActionHit(g,"柔灯之匣 · 放置",p.Hits[0],"skill","放置");
    var thorn=ActionHit(g,"灵息之刺",p.Hits[1],"skill","灵息之刺");
    PerfumeContact(g,open);PerfumeContact(g,thorn);
    var arkhe=If(g,g.Op("not",Has(g,key)),"芒性攻击就绪",Steps(g,HaltStatus(g,key,600),thorn));
    var blocked=AllTrue(g,Has(g,AromaCase),Same(g,AromaLevel,3));
    var place=Steps(g,g.Set(AromaLevel,1),g.Set(AromaScent,0),HaltStatus(g,AromaCase,1320),g.Add(AromaState,1));
    var spawn=Steps(g,HaltStatus(g,AromaReset,480),Seq(g,If(g,g.Op("not",blocked),"三阶之外重新放置",place),AromaStart(g)));
    g.Chain(AromaChooseTravel(g),open,g.Timer(16,"召唤柔灯之匣",spawn,"independentCharacter"),arkhe);
    AromaCycle(root,p.Hits[2]);
  }
}
