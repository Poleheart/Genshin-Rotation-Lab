namespace Rotation;

sealed partial class AtomicActors {
  const string SproutA1="飞叶迴斜",SproutA4="徐如旷林",SproutC2="漫行山薮",SproutC4="骞林馈遗",SproutC6="坠镞为林",
    SproutFlying="飞叶轮飞行中",SproutReady="归来时生成新叶",SproutGrow="新叶已获得延长",SproutRing="新叶",SproutPet="柯里安巴",
    SproutTime="领域延长次数",SproutMember="身处柯里安巴领域",SproutUsed="本轮飞叶轮已命中";
  static BlueprintNode NatureReaction(SkillCanvas g,BlueprintNode ev){
    BlueprintNode Match(params string[] keys)=>keys.Select(k=>g.N("eventKey",StackOptions.Reactions[k],n=>n.Key=k)).Aggregate((x,y)=>g.Op("or",x,y));
    var enemy=Match("burning","quicken","aggravate","spread","bloom","lunarbloom");
    return g.Op("or",Match("hyperbloom","burgeon"),g.Op("and",Property(g,ev,"isEnemy"),enemy),"与草元素相关的反应");
  }
  static void SproutTraits(J pkg){
    var passive=new AtomicEffects("巡护深林",true);
    passive.Define(ModSignature.Panel,"er",passive.Percent(20,"后台元素充能效率提升"),passive.Op("not",passive.Actor("isActive"),null,"处于队伍后台"),true);
    ActorLayout.AddCons(pkg,1);ActorLayout.Definition(pkg,"c1")["name"]="巡护深林";BindSource(pkg,"c1",passive.Graph());
    TalentFlags(pkg,("c4",SproutC4),("c6",SproutC6));
    var g=new SkillCanvas(SproutA1);FlagInputs(g,SproutA1,SproutReady);
    var reaction=Watch(g,"reaction","飞叶轮飞行期间队伍触发反应");
    g.Wire(g.Entry("开启新叶","init"),g.Set(SproutA1,1));
    g.Chain(reaction,g.Test(g.Op("and",Has(g,SproutFlying),NatureReaction(g,reaction)),"生成新叶"),g.Set(SproutReady,1));
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas(SproutC2);FlagInputs(g,SproutC2,SproutGrow);
    reaction=Watch(g,"reaction","队伍触发草相关反应");
    var time=g.Op("or",Has(g,SproutFlying),Has(g,SproutRing),"飞叶轮或新叶生效中");
    g.Wire(g.Entry("归来时直接生成新叶","init"),g.Set(SproutC2,1));
    g.Chain(reaction,g.Test(AllTrue(g,NatureReaction(g,reaction),time,g.Op("not",Is(g,SproutGrow))),"每次施放至多延长一次"),
      g.Set(SproutGrow,1),g.Test(Has(g,SproutRing),"已有新叶"),g.Cmd("skillExtend","延长三秒",SproutRing,configure:n=>n.Duration=180));
    AddTalent(pkg,"c2",g);
    g=new SkillCanvas(SproutA4);g.Resource(SproutTime,3);
    reaction=Watch(g,"reaction","领域中的队员触发元素反应");
    var pass=AllTrue(g,NatureReaction(g,reaction),Has(g,SproutPet),MarkOf(g,reaction,SproutMember),g.Op("lt",g.Get(SproutTime),g.Const(3)));
    g.Chain(reaction,g.Test(pass,"领域至多延长三次"),g.Add(SproutTime,1),g.Cmd("skillExtend","延长一秒",SproutPet,configure:n=>n.Duration=60));
    AddTalent(pkg,"a4",g);
  }
  static (BlueprintNode X,BlueprintNode Y) BrushPoint(SkillCanvas g,string name,bool inbound=false){
    var cm=Param(g,inbound?"return_cm":"aim_cm",name+"距离（厘米）","从施放点沿朝向指定 0 至 1500 厘米，默认 0。");
    var distance=Scale(g,g.Op("min",g.Const(1500),g.Op("max",g.Const(0),cm)),.01,"距离 · 米");
    var party=new AtomicEffects(g);
    BlueprintNode Axis(string a)=>g.Op("add",party.ActiveStat(a,SharedNodes.Properties[a]),
      g.Op("multiply",party.ActiveStat("d"+a,SharedNodes.Properties["d"+a]),distance),name+" · "+a);
    return (Axis("x"),Axis("y"));
  }
  void SproutSkill(SkillCanvas root,CastData p){
    FlagInputs(root,SproutReady,SproutGrow,SproutA1,SproutC2,SproutC6);
    root.Resource(SproutUsed,1,0,false,true);
    var g=root.Cue("throw","飞叶轮 · 旋出与返回",0,false,"leaf","飞叶轮");
    var launch=new List<BlueprintNode>{g.Set(SproutGrow,0),g.Write(SproutReady,g.Choose(g.Op("and",Is(g,SproutA1),Is(g,SproutC2)),g.Const(1),g.Const(0)))};
    foreach(var h in p.Hits){
      string name=h.Delay<100?"飞叶轮 · 去程":"飞叶轮 · 回程";
      var point=BrushPoint(g,name,h.Delay>=100);
      var hit=ActionHit(g,name,h with{Center="fixed"},"skill","飞叶轮",offsetX:point.X,offsetY:point.Y);
      var pet=h with{Kind="none",Center="current",Width=4,Delay=22,Snapshot=0,Defense=false,Deployable=false};
      var shot=ActionHit(g,"迷你柯里安巴",pet,"untyped","迷你柯里安巴",rate:g.Const(2));
      var draw=g.Cmd("skillParticle","生成三枚草元素微粒","战技产球",3,configure:n=>n.Element="dendro");
      FirstResponse(g,hit,Steps(g,g.Test(g.Op("not",Is(g,SproutUsed)),"本轮首次命中"),g.Set(SproutUsed,1),draw,If(g,Is(g,SproutC6),"六命追加攻击",shot)));
      launch.Add(hit);
    }

    var span=HaltStatus(g,SproutRing,180);g.Data(g.Choose(Is(g,SproutGrow),g.Const(360),g.Const(180)),span,"duration");
    var snap=Part(g,"skillCaptureStats","飞叶轮归来时记录面板");
    var attack=p.Hits[0] with{Kind="none",Delay=0,Snapshot=0,Defense=false,Deployable=false,ICD="pair",IcdTag="ColleiSprout",IcdGroup="Default"};
    var leaf=ActionHit(g,"新叶",attack,"skill","新叶",stored:snap,rate:g.Const(.4));
    var damage=If(g,Has(g,SproutRing),"新叶仍有效",leaf);
    var ticks=PulseTask(g,"新叶 · 每 89 帧一次",86,89,4,damage,true);
    var home=Steps(g,g.Test(Is(g,SproutReady),"二命或飞行中触发草反应"),span,snap,ticks);
    var spin=g.Timer(20,"飞叶轮旋出",Status(g,SproutFlying,137),"independent");
    var early=If(g,Is(g,SproutReady),"二命从施放起检查反应",Status(g,SproutFlying,157),spin);
    launch.Add(Seq(g,early,g.Timer(157,"飞叶轮归来",home,"independent")));g.Chain([..launch]);
  }
  void SproutBurst(SkillCanvas root,CastData p){
    root.Resource(SproutC4,1);root.Resource(SproutTime,3);
    var g=root.Cue("start","柯莱 · 投掷柯里安巴",0,false,"cat","猫猫秘宝");
    var boost=GiveStat(g,SproutC4,"em",g.Const(60),720);Target(g,boost,"others");
    const string spot="柯里安巴 · 落点";
    CastAnchor(root,spot);
    var point=BrushPoint(g,"柯里安巴");
    var pin=StoreCastPoint(g,spot,point.X,point.Y);
    var x=CastPoint(g,spot,"X");var y=CastPoint(g,spot,"Y");
    var shot=ActionHit(g,Title(2),p.Hits[0] with{Center="fixed"},"burst","爆发首击",offsetX:x,offsetY:y);
    var snap=Part(g,"skillCaptureStats","柯里安巴落地时记录面板");
    var hit=ActionHit(g,"柯里安巴 · 跃动",p.Hits[1] with{At=0,Center="fixed"},"burst","柯里安巴",stored:snap,offsetX:x,offsetY:y);
    var leap=PulseTask(g,"每半秒跃动一次",43,30,18,If(g,Has(g,SproutPet),"领域尚未消失",hit));
    var area=g.N("skillRange","柯里安巴 · 领域范围",n=>{n.Text="circle";n.BoxW=6;});
    g.Data(x,area,"offsetX");g.Data(y,area,"offsetY");
    var set=g.N("filterSet","领域内的场上队员",n=>{n.Element="any";n.Status="stable";n.Text="fixed";});
    g.Wire(Members(g,"active"),set,"input","objects");g.Wire(area,set,"area","area");
    var gate=g.Op("and",Has(g,SproutPet),g.Op("gt",NumberOf(g,set,"角色数量"),g.Const(0)));
    var mark=PulseTask(g,"刷新领域内角色标记",0,30,19,If(g,gate,"位于柯里安巴领域内",MemberMark(g,SproutMember,60,"active")));
    var start=Steps(g,g.Set(SproutTime,0),Status(g,SproutPet,378),snap,leap,mark);
    Seq(g,pin,Steps(g,shot,g.Timer(25,"柯里安巴落地",start,"independent"),If(g,Is(g,SproutC4),"提高其他队员元素精通",boost)));
  }
}
