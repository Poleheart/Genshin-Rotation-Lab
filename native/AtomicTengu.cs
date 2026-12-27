namespace Rotation;

sealed partial class AtomicActors {
  const string RavenGuard="乌羽护持",RavenPulse="天狗咒雷 · 授予次数",RavenMark="我界",RavenC1="乌眼",RavenC2="鸦羽",RavenC4="彻证";
  void TenguTraits(J pkg){
    TalentFlags(pkg,("c1",RavenC1),("c2",RavenC2),("c4",RavenC4));
    // All three sources refresh the same contribution on a recipient.
    var buff=new SkillCanvas("天狗咒雷");
    buff.Resource(RavenPulse,999999);
    var power=buff.Op("multiply",buff.Query("baseAtk"),TalentBy(buff,1,1,"按战技等级计算攻击力比例"));
    var atk=ActiveBuff(buff,"乌羽 · 攻击力提升","atk",power,360,true);
    buff.Chain(buff.Entry("命中或刷新","change",variable:RavenPulse),atk,MemberMark(buff,RavenMark,360,"active"));
    AddTalent(pkg,"innate",buff);
    var g=new SkillCanvas(RavenMark);
    foreach(bool reaction in new[]{false,true}){
      var hit=Watch(g,reaction?"beforeReaction":"beforeHit",reaction?"月感电各贡献者暴击判定前":"受乌羽加成的队员造成雷伤");
      var eligible=AllTrue(g,MarkOf(g,hit,RavenMark),TypeIs(g,reaction?"lunarcharged":"attackModified"),
        g.N("eventElement","雷元素伤害",n=>n.Element="electro"));
      g.Chain(hit,g.Test(eligible),g.Cmd("skillHitStat","提高本击雷元素暴击伤害",fallback:.6,configure:n=>n.Stat="cd"));
    }
    AddTalent(pkg,"c6",g);
  }
  static void TenguGroups(SkillCanvas root){
    FlagInputs(root,RavenC1);CastAnchor(root,RavenSpot);
    var cd=root.Group("ravenCD","乌眼 · 缩短战技冷却");
    cd.Chain(cd.Test(AllTrue(cd,Is(cd,RavenC1),cd.Op("not",Has(cd,RavenC1))),"三秒内最多一次"),
      HaltStatus(cd,RavenC1,180),cd.Cmd("skillReduce","战技冷却缩短一秒","skill",60));
    root.Resource(RavenPulse,999999);
    var give=root.Group("ravenBuff","天狗咒雷 · 命中后一帧授予加成");
    give.Chain(give.Add(RavenPulse,1),give.Invoke("ravenCD"));
  }
  const string RavenSpot="天狗咒雷 · 施放落点",RavenFacing="天狗咒雷 · 施放朝向";
  static BlueprintNode RavenOrigin(SkillCanvas g,bool player){
    var t=Members(g,player?"active":"primary");
    return StoreCastPoint(g,RavenSpot,WindCoordinate(g,t,"x"),WindCoordinate(g,t,"y"));
  }
  static BlueprintNode TenguArea(SkillCanvas g,double radius,BlueprintNode dx=null,BlueprintNode dy=null){
    var targets=g.N("filterSet","雷击范围内的场上角色",n=>{n.Element="any";n.Text="fixed";n.Status="stable";n.Overlap=true;});
    var range=g.N("skillRange","天狗咒雷 · 施加范围",n=>{n.Text="circle";n.BoxW=radius;});
    var x=CastPoint(g,RavenSpot,"X");
    var y=CastPoint(g,RavenSpot,"Y");
    if(dx!=null&&dy!=null){
      var hx=CastPoint(g,RavenFacing,"X");var hy=CastPoint(g,RavenFacing,"Y");
      x=g.Op("add",x,g.Op("add",g.Op("multiply",dx,hy),g.Op("multiply",dy,hx)),"雷砾横坐标");
      y=g.Op("add",y,g.Op("subtract",g.Op("multiply",dy,hy),g.Op("multiply",dx,hx)),"雷砾纵坐标");
    }
    g.Data(x,range,"offsetX");g.Data(y,range,"offsetY");
    g.Wire(Members(g,"active"),targets,"input","objects");g.Wire(range,targets,"area","area");
    return If(g,g.Op("gt",NumberOf(g,targets,"范围内人数"),g.Const(0)),"角色在范围内",g.Invoke("ravenBuff"));
  }
  static void TenguContact(SkillCanvas g,BlueprintNode shot,bool aimed){
    const string gate="御公仪";
    var amount=Scale(g,new AtomicEffects(g).Actor("nonExtra","er"),1.2,"按元素充能效率回能");
    var restore=g.Cmd("skillEnergy","御公仪 · 全队回能",gate,value:amount,configure:n=>n.Who="team");
    var a4=If(g,AllTrue(g,HasAsc(g),g.Op("not",Has(g,gate))),"三秒内仅回能一次",Steps(g,HaltStatus(g,gate,180),restore));
    if(aimed){
      var orb=g.Cmd("skillParticle","乌羽 · 产生雷元素微粒","乌羽产球",3,configure:n=>{n.Element="electro";n.ICD=6;});
      a4=Seq(g,a4,orb);
    }
    g.Respond(shot,"contact",Steps(g,g.Test(FirstContact(g,shot),"乌羽首次命中"),Seq(g,g.Invoke("ravenCD"),a4)));
  }
  void TenguSkill(SkillCanvas root){
    TenguGroups(root);FlagInputs(root,RavenC2);
    var g=root.Cue("cover",RavenGuard,0,false,"mechanics","状态与资源");
    var h=Spell(1,0,"electro",6,103,0,snapshot:50,kind:"none");
    var strike=ActionHit(g,"天狗咒雷 · 伏",h,"skill","伏",coefficient:g.Const(.3),keepCallbacks:true);
    TenguContact(g,strike,false);
    var give=g.Timer(104,"乌羽引爆后一帧",TenguArea(g,6),"independent");
    g.Chain(Status(g,RavenGuard,1080),If(g,Is(g,RavenC2),"二命乌羽",Seq(g,RavenOrigin(g,true),Steps(g,strike,give))));
    BowRetreat(root,14);
  }
  static BlueprintNode RavenReady(SkillCanvas g)=>AllTrue(g,HasAsc(g,1),Has(g,RavenGuard));
  BlueprintNode TenguAim(SkillCanvas g,HitData arrow,BlueprintNode weak,BlueprintNode normal){
    var fast=ActionHit(g,"不动心 · 满蓄力箭",arrow with{Snapshot=50,Delay=60},"charge","瞄准射击",weak:weak);
    var travel=Param(g,"travel","飞行帧数","箭矢飞行时间，落地后 90 帧引爆。",10);
    var speed=HasAsc(g,1);
    var windup=g.Choose(speed,g.Const(50),g.Const(arrow.Snapshot),"满蓄力射出帧");
    var explosive=Spell(1,0,"electro",6,150,0,snapshot:50,center:"primary",kind:"pierce");
    var feather=ActionHit(g,"天狗咒雷 · 伏",explosive,"skill","伏",rate:TalentBy(g,1,0,"战技倍率"),
      snapshotFrames:windup,flightFrames:g.Op("add",travel,g.Const(90),"飞行与引爆延迟"),keepCallbacks:true);
    TenguContact(g,feather,true);
    var give=g.Timer(151,"乌羽命中后一帧",TenguArea(g,6),"independent");
    g.Data(g.Op("add",windup,g.Op("add",travel,g.Const(91))),give,"delay");
    // A1 only shortens the windup. Even before ascension a full aim drops the feather.
    var launch=If(g,RavenReady(g),"不动心",fast,normal);
    var detonate=If(g,Has(g,RavenGuard),"消耗乌羽护持",Steps(g,Status(g,RavenGuard,0),Seq(g,RavenOrigin(g,false),Steps(g,feather,give))));
    return Seq(g,launch,detonate);
  }
  void TenguBurst(SkillCanvas root,CastData p){
    TenguGroups(root);FlagInputs(root,RavenC4);CastAnchor(root,RavenFacing);
    void Lightning(int beam,int step){
      bool first=beam<0;
      var h=p.Hits[first?0:step+1];
      string label=first?"天狗咒雷 · 金刚坏":"天狗咒雷 · 雷砾 "+(beam+1)+"-"+(step+1);
      var g=root.Cue(first?"titan":"storm"+beam+"_"+step,label,0,false,"tengu","煌煌千道镇式");
      BlueprintNode dx=null,dy=null;
      if(!first){
        double d=h.Y,angle=beam*Math.PI/3;
        var extra=Is(g,RavenC4);
        var ordinary=p.Hits[(beam%4)*6+step+1];
        dx=g.Choose(extra,g.Const(Math.Sin(angle)*d),g.Const(ordinary.X),"雷砾横偏移");
        dy=g.Choose(extra,g.Const(Math.Cos(angle)*d),g.Const(ordinary.Y),"雷砾纵偏移");
      }
      BlueprintNode origin=null;
      if(first){
        var party=new AtomicEffects(g);
        var lockFacing=StoreCastPoint(g,RavenFacing,party.ActiveStat("dx","施放时朝向 X"),party.ActiveStat("dy","施放时朝向 Y"));
        origin=Seq(g,RavenOrigin(g,false),lockFacing);
      }
      var strike=ActionHit(g,label,h,"burst","天狗咒雷",offsetX:dx,offsetY:dy,keepCallbacks:true);
      g.Respond(strike,"contact",g.Invoke("ravenCD"));
      var buff=g.Timer(h.Delay+1,"命中后一帧检查范围",TenguArea(g,h.Width,dx,dy),"independent");
      var fire=Steps(g,strike,buff);
      if(first)Seq(g,origin,fire);
      if(beam>=4)If(g,Is(g,RavenC4),"四命追加两道雷砾",fire);
    }
    Lightning(-1,0);
    for(int i=0;i<6;i++)for(int j=0;j<6;j++)Lightning(i,j);
  }
}
