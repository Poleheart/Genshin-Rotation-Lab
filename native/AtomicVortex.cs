namespace Rotation;

sealed partial class AtomicActors {
  const string SpringMode="遥久之歌",SpringStart="遥久之歌 · 获得次数",SpringLast="流荡风旋 · 引爆后五秒",
    SpringLead="领唱",SpringChorus="重唱",SpringVerses="十二弦的泪歌",SpringLeadHit="本轮领唱贡献",SpringChorusHit="本轮重唱贡献";
  void SpringBurst(SkillCanvas root,CastData p){
    const string opening="终奏 · 施放时持有遥久之歌";
    root.Resource(opening,1,0,false,true);
    var g=root.Cue("finale","终奏·伴尔沉沦",0,false,"hits","爆发命中");
    var enhanced=g.Choose(Has(g,SpringMode),g.Const(1),g.Const(0),"施放时锁定额外倍率");
    var extra=g.Choose(Is(g,opening),TalentBy(g,2,1,"遥久之歌额外倍率"),g.Const(0));
    var rate=g.Op("add",TalentBy(g,2,0,"技能倍率"),extra,"生命值上限倍率");
    var hit=ActionHit(g,g.Doc.Name,p.Hits[0],"burst","元素爆发",rate:rate);
    g.Chain(g.Write(opening,enhanced),hit);
  }
  static BlueprintNode Wandering(SkillCanvas g)=>g.Op("or",InTime(g,SpringLast),g.Op("gt",Count(g,"wanderingVortices"),g.Const(0)),"存在流荡风旋或引爆后五秒内");
  static BlueprintNode SpringElement(SkillCanvas g)=>g.Op("or",g.N("eventElement","冰元素",n=>n.Element="cryo"),g.N("eventElement","水元素",n=>n.Element="hydro"));
  static void SpringVortex(J pkg){
    var g=new SkillCanvas("最后的塑诗者");
    g.Resource(SpringStart,99999);
    var shred=g.Group("shred","附近敌人降低风元素抗性");
    var near=EnemiesIn(shred,"五米内的敌人",5);near.Overlap=true;
    var lower=shred.Cmd("skillResist","风元素抗性降低 35%",g.Doc.Name,-.35,configure:n=>{n.Element="anemo";n.Duration=360;n.Hitlag=true;});
    shred.Wire(near,lower,"objects","objects");
    var cmd=g.N("skillConvertVortex","转化场上的星辉风旋");Target(g,cmd,"vortices");
    var any=g.Op("gt",Count(g,"vortices"),g.Const(0));
    var extend=g.Cmd("skillRadianceTime","辉映·星扩散额外延长四秒",fallback:240,configure:n=>n.Duration=1042);
    g.Data(g.Query("status",SpringMode),extend,"duration");
    g.Chain(g.Entry("施放宣叙·晨声纷流","change",variable:SpringStart),extend,g.Test(any,"已有星辉风旋"),cmd,g.Invoke("shred"));
    var fresh=Watch(g,"vortexCreated","星辉风旋生成时");
    var change=g.N("skillConvertVortex","把刚生成的风旋转为流荡风旋");Target(g,change,"target");
    g.Chain(fresh,g.Test(Has(g,SpringMode),"遥久之歌持续期间"),change,g.Invoke("shred"));
    var detonate=Watch(g,"vortexDetonating","风旋引爆前");
    g.Chain(detonate,TestField(g,detonate,"wandering","流荡风旋引爆前锁定强化"),Status(g,SpringLast,300));
    var end=Watch(g,"vortexDetonated","风旋引爆时");
    g.Chain(end,TestField(g,end,"wandering","引爆的是流荡风旋"),g.Invoke("shred"));
    AddTalent(pkg,"a1",g);
  }
  static void SpringVocals(J pkg){
    var g=new SkillCanvas(SpringVerses);
    g.Resource(SpringStart,99999);g.Resource(SpringLead,25);g.Resource(SpringChorus,10);
    g.Resource(SpringLeadHit,1);g.Resource(SpringChorusHit,1);
    g.Chain(g.Entry("施放宣叙·晨声纷流","change",variable:SpringStart),HaltStatus(g,SpringVerses,1800),
      g.Set(SpringLead,25),g.Set(SpringChorus,10),g.Set(SpringLeadHit,0),g.Set(SpringChorusHit,0));
    var ready=Has(g,SpringVerses);
    g.Observe("领唱",g.Choose(ready,g.Get(SpringLead),g.Const(0)));
    g.Observe("重唱",g.Choose(ready,g.Get(SpringChorus),g.Const(0)));
    var upgraded=Wandering(g);
    var hp=g.Op("max",g.Const(0),g.Op("subtract",g.Query("hp"),g.Const(40000)),"超过四万的生命值上限");
    var star=g.Op("min",Scale(g,hp,.26,"每千点生命值增加 260"),g.Const(6500));
    var simple=g.Op("min",Scale(g,hp,.14,"每千点生命值增加 140"),g.Const(3500));
    BlueprintNode Enough(BlueprintNode front)=>g.Op("gt",g.Choose(front,g.Get(SpringLead),g.Get(SpringChorus)),g.Const(0),"前台查领唱，后台查重唱");
    var contribute=Watch(g,"beforeReaction","星扩散 · 分别计算各队员的贡献");
    var active=Property(g,contribute,"isActive","source");
    g.Chain(contribute,g.Test(AllTrue(g,ready,upgraded,TypeIs(g,"reactionstellarswirl"),Enough(active))),
      g.Cmd("skillHitFlat","提高本次星扩散贡献",value:star),
      If(g,active,"记录前台或后台贡献",g.Set(SpringLeadHit,1),g.Set(SpringChorusHit,1)));
    var debit=g.Group("consume","同一次反应的两种层数各至多消耗一次");
    BlueprintNode Spend(string count,string pending)=>If(debit,Is(debit,pending),"有"+count+"贡献",
      Steps(debit,debit.Add(count,-1),debit.Set(pending,0)));
    Seq(debit,Spend(SpringLead,SpringLeadHit),Spend(SpringChorus,SpringChorusHit));
    var hit=Watch(g,"beforeHit","队伍命中时结算领唱和重唱");
    var front=Property(g,hit,"isActive","source");
    var matches=g.Op("and",SpringElement(g),TypeIs(g,"normal","charge","plunge","skill","hold","burst"));
    var ok=g.Op("or",g.Op("and",upgraded,TypeIs(g,"stellarswirl")),g.Op("and",g.Op("not",upgraded),matches),"星扩散或水冰元素伤害");
    var boost=g.Cmd("skillHitFlat","提高本击基础伤害",value:g.Choose(upgraded,star,simple));
    var direct=Steps(g,g.Test(g.Op("and",ok,Enough(front))),boost,If(g,front,"前台或后台",g.Add(SpringLead,-1),g.Add(SpringChorus,-1)));
    var settle=Steps(g,g.Test(upgraded,"流荡风旋生效中"),g.Invoke("consume"));
    g.Chain(hit,g.Test(ready),If(g,TypeIs(g,"reactionstellarswirl"),"剧变星扩散结算",settle,direct));
    AddTalent(pkg,"a4",g);
  }
  static void SpringTraits(J pkg){
    SpringVortex(pkg);SpringVocals(pkg);
    var g=new SkillCanvas(SpringCrit);
    foreach(bool contribution in new[]{false,true}){
      var ev=Watch(g,contribution?"beforeReaction":"beforeHit",contribution?"星扩散 · 成员贡献":"队伍命中时");
      var star=g.Op("and",Wandering(g),TypeIs(g,contribution?"reactionstellarswirl":"stellarswirl"));
      var eligible=g.Op("or",ConsAt(g,6),Property(g,ev,"isActive","source"),"六命时包含后台");
      var match=contribution?star:g.Op("or",star,AllTrue(g,g.Op("not",Wandering(g)),SpringElement(g),TypeIs(g,"attackModified")));
      var amount=contribution?g.Const(.6):g.Choose(star,g.Const(.6),g.Const(.5),"星扩散或冰水伤害");
      g.Chain(ev,g.Test(AllTrue(g,InTime(g,SpringCrit),eligible,match),"穿彻风雪的余响"),
        g.Cmd("skillHitStat","本击暴击伤害提升",value:amount,configure:n=>n.Stat="cd"));
    }
    AddTalent(pkg,"c2",g);
  }
}
