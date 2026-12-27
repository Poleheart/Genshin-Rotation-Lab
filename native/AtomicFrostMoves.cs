namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode FreeSprint(SkillCanvas g,int after){
    var m=g.Motion(after,new(){["dash"]=after,["swap"]=after+4});
    var ignore=g.N("constant","替代冲刺不进入连冲冷却",n=>{n.Unit="boolean";n.Value=1;});
    g.Data(ignore,m,"ignoreDashCD");
    return m;
  }
  static BlueprintNode DiveFrames(SkillCanvas g)=>
    g.Op("max",g.Const(0),Param(g,"f","潜行帧数","冲刺后额外潜行的帧数，每满 60 帧增加 15 点体力消耗"),"额外潜行帧");
  void FrostDash(J pkg){
    var root=new SkillCanvas("神里流·霰步");
    root.Resource(IceReturn,1);
    var m=FreeSprint(root,30);
    var extra=DiveFrames(root);
    BlueprintNode Offset(int n)=>root.Op("add",extra,root.Const(n),"潜行加 "+n+" 帧");
    root.Data(Offset(35),m,"length");root.Data(Offset(30),m,"queue");
    root.Data(Offset(30),m,"after_dash");root.Data(Offset(34),m,"after_swap");
    var seconds=root.Op("floor",Scale(root,extra,1d/60),null, "完整秒数");
    var cost=root.Op("add",root.Const(10),Scale(root,seconds,15),"体力消耗");
    root.Data(cost,m,"stamina");
    var g=root.Group("rise","现身与冰元素附魔");
    var ice=new HitData("cryo","none","dash","circle","owner",0,0,0,0,0,0,.1,2,0,360,0,0,0,1,
      Enumerable.Repeat(0d,15).ToList(),false,true,false,false);
    var dash=ActionHit(g,"霰步 · 出现时附着",ice,"untyped","现身");
    var refund=g.Cmd("skillStamina","恢复体力",fallback:10);
    var boost=g.Cmd("skillStat","冰元素伤害加成",IceReturn,.18,configure:n=>{n.Stat="cryo%";n.Hitlag=true;n.Duration=600;});
    g.Wire(dash,Steps(g,g.Test(Is(g,IceReturn),"已解锁固有天赋"),g.Test(FirstContact(g,dash),"只触发一次"),refund,boost),"in","contact");
    var infusion=g.Cmd("skillInfuse","令普通攻击、重击和下落攻击获得冰元素附魔","神里流·霰步",
      configure:n=>{n.Duration=300;n.Element="cryo";n.HitTag="any";});
    g.Chain(dash,infusion);
    var start=root.Cue("dash","开始潜行",0,false,"movement","冲刺");
    var timer=start.Timer(20,"结束潜行时现身",start.Invoke("rise"),"independent");
    start.Data(start.Op("add",DiveFrames(start),start.Const(20)),timer,"delay");
    Bind(pkg,"dash",root,35,elemental:true);
  }
  void FrostSkill(J pkg){
    var root=new SkillCanvas(Title(1));
    root.Motion(30,new(){["burst"]=48,["dash"]=30,["jump"]=32,["swap"]=48});
    var g=root.Cue("cast","冰华 · 释放",0,false,"skill","元素战技");
    var hit=ActionHit(g,root.Doc.Name,Spell(1,0,"cryo",4.5,33,0,2,kind:"none",icd:"skill"),"skill","元素战技");
    var roll=DrawReal(g,"命中时判定微粒数");
    var count=g.Choose(g.Op("lt",roll,g.Const(.5)),g.Const(5),g.Const(4),"四枚或五枚");
    var particle=g.Cmd("skillParticle","生成冰元素微粒","冰华",value:count,configure:n=>{n.Element="cryo";n.ICD=18;});
    g.Wire(hit,Steps(g,g.Test(FirstContact(g,hit),"首次命中"),roll,particle),"in","contact");
    Bind(pkg,"skill",root,49,600);
  }
  void FrostBurst(J pkg){
    var root=new SkillCanvas(Title(2));root.Resource(IceStorm,1);root.Resource(IceDef,1);
    root.Motion(113,new(){["attack"]=124,["skill"]=124,["jump"]=113,["swap"]=123}).Timing.EnergyDelay=8;
    var g=root.Cue("cast","生成霜见雪关扉",0,false,"storm","元素爆发");
    var cut=g.N("skillRepeat","安排十九次切割",n=>n.Num=19);
    var at=Scale(g,g.Op("subtract",cut,g.Const(1),"切割序号从零开始"),15,"相邻切割间隔");
    BlueprintNode Storm(bool bloom,bool mini){
      string title=(mini?"小型":"")+"霜见雪关扉 · "+(bloom?"绽放":"切割");
      double radius=bloom?(mini?3:5):(mini?1.5:3);
      var hit=Spell(2,bloom?1:0,"cryo",radius,bloom?404:104,0,snapshot:104,
        center:"primary",kind:bloom?"none":"slash",icd:"burst") with{Y=bloom?0:.3};
      var launch=ActionHit(g,title,hit,"burst","元素爆发",flightFrames:bloom?null:at,
        coefficient:mini?g.Const(.2,"小型雪关扉倍率"):null);
      var result=Part(g,"skillResultRead","本次结算");g.Wire(launch,result,"ref","result");
      var positive=g.N("gt","本击造成伤害");g.Wire(result,positive,"a","damage");g.Data(g.Const(0),positive,"b");
      var lower=g.Cmd("skillDefense","降低目标防御力",IceDef,-.3,configure:n=>{n.Duration=360;n.Hitlag=true;});
      Target(g,lower,"target");
      g.Wire(launch,If(g,g.Op("and",positive,Is(g,IceDef)),"四命生效",lower),"in","contact");
      return launch;
    }
    BlueprintNode Waves(bool bloom)=>Steps(g,Storm(bloom,false),If(g,Is(g,IceStorm),"二命生效",
      Repeat(g,g.Const(2,"数量"),Storm(bloom,true),"两道小型霜见雪关扉")));
    var pop=Waves(true);
    g.Wire(cut,Waves(false),"in","each");
    // The secondary snowstorms are conditional. Always schedule the main cuts.
    Seq(g,pop,cut,"安排绽放及切割");
    Bind(pkg,"burst",root,125,1200);
  }
  void FrostMoves(J pkg){FrostTraits(pkg);FrostDash(pkg);FrostSkill(pkg);FrostBurst(pkg);}
}
