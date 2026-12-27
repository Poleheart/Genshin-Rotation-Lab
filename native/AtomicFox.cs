namespace Rotation;

sealed partial class AtomicActors {
  const string FoxSearch="本株探测半径",FoxAnchor="杀生樱 · 生成位置",Sakura="杀生樱数量",Yakan="杀生樱累计编号",YakanEnd="被爆发清除的编号上限",YakanThis="当前杀生樱编号",
    FoxRevelation="启示强化",FoxWait="杀生樱强化冷却",FoxCharged="超导后强化杀生樱",FoxStored="本击消耗启示",
    FoxA1="爆发重置战技",FoxC1="天狐霆雷回能",FoxC2="杀生樱初始等级提升",FoxC4="杀生樱命中后雷伤提升",FoxC6="杀生樱无视防御力";
  static void FoxVars(SkillCanvas g){
    foreach(string flag in new[]{FoxA1,FoxC1,FoxC2,FoxC4,FoxC6})g.Resource(flag,1);
    g.Resource(FoxRevelation,1);g.Resource(Sakura,3);g.Resource(Yakan,999999);g.Resource(YakanEnd,999999);
  }
  static BlueprintNode FoxLevel(SkillCanvas g)=>g.Choose(Is(g,Sakura),g.Op("add",g.Get(Sakura),g.Get(FoxC2)),g.Const(0),"当前杀生樱等级");
  static BlueprintNode ThunderReaction(SkillCanvas g)=>g.Op("or",g.N("eventKey","超导",n=>n.Key="superconduct"),
    g.N("eventKey","星超导",n=>n.Key="stellarconduct"));
  static BlueprintNode ByTier(SkillCanvas g,BlueprintNode tier,string name,params double[] values){
    var result=g.Const(0);
    for(int i=0;i<values.Length;i++)result=g.Choose(g.Op("ge",tier,g.Const(i+1)),g.Const(values[i],name+" · 第 "+(i+1)+" 档"),result);
    return result;
  }
  static BlueprintNode AttackBuff(SkillCanvas g,string name,string field,string tag,BlueprintNode amount,int duration=0,string who="self")=>
    g.Cmd("skillAttackMod",name,name,value:amount,configure:n=>{n.Stat=field;n.HitTag=tag;n.Duration=duration;n.Hitlag=duration!=0;n.Who=who;});
  static BlueprintNode GiveStat(SkillCanvas g,string name,string field,BlueprintNode amount,int duration=0,string who="self")=>
    g.Cmd("skillStat",name,name,value:amount,configure:n=>{n.Stat=field;n.Duration=duration;n.Hitlag=duration!=0;n.Who=who;});
  static void FoxTraits(J pkg){
    var g=new SkillCanvas("启示 · 超导强化");
    FoxVars(g);
    var enabled=RevelationEnabled(g);
    g.Chain(g.Entry("选择强化规则","init"),g.Write(FoxRevelation,g.Choose(enabled,g.Const(1),g.Const(0))));
    var reaction=Watch(g,"reaction","队伍触发超导或星超导");
    g.Chain(reaction,g.Test(AllTrue(g,ThunderReaction(g),Is(g,FoxRevelation))),HaltStatus(g,FoxCharged,480));
    AddTalent(pkg,"innate",g);
    TraitSwitch(pkg,"a1",FoxA1,FoxA1);
    var a=new SkillCanvas("精通提高杀生樱伤害");
    var gain=Scale(a,a.Query("em"),.0015,"每点精通提高 0.15%");
    a.Wire(a.Entry("突破四","init"),AttackBuff(a,a.Doc.Name,"dmg%","skill",gain));
    AddTalent(pkg,"a4",a);
    var one=new SkillCanvas("天狐霆雷回能与启示全队增伤");
    FoxVars(one);
    one.Chain(one.Entry("一命","init"),one.Set(FoxC1,1));
    var gift=one.Group("gift","雷元素和星超导伤害提升");
    var boost=GiveStat(gift,"一命 · 雷元素伤害","electro%",gift.Const(.5),600,"team");
    var star=gift.Cmd("skillReact","一命 · 星超导伤害","一命 · 星超导伤害",.5,configure:n=>{n.Who="team";n.HitTag="stellarconduct";n.Duration=600;n.Hitlag=true;});
    gift.Chain(gift.Test(Is(gift,FoxRevelation)),boost,star);
    var ev=Watch(one,"reaction","自身触发超导与星超导");
    one.Chain(ev,one.Test(AllTrue(one,OwnSource(one,ev),ThunderReaction(one))),one.Invoke("gift"));
    var contact=Watch(one,"damage","自身造成直接星超导伤害");
    one.Chain(contact,one.Test(AllTrue(one,OwnSource(one,contact),TypeIs(one,"stellarconduct"))),one.Invoke("gift"));
    AddTalent(pkg,"c1",one);
    var two=new SkillCanvas("提高杀生樱等级、范围与元素精通");
    FoxVars(two);
    var em=ByTier(two,FoxLevel(two),"元素精通",60,90,120,200);
    var on=two.Choose(Is(two,FoxRevelation),em,two.Const(0));
    var other=two.Choose(new AtomicEffects(two).Actor("isActive"),two.Const(0),on);
    two.Chain(two.Entry("二命","init"),two.Set(FoxC2,1),GiveStat(two,"杀生樱 · 自身精通","em",on),
      GiveStat(two,"杀生樱 · 前台队友精通","em",other,0,"active"));
    AddTalent(pkg,"c2",two);
    var four=new SkillCanvas("雷元素伤害加成与回能");
    FoxVars(four);
    four.Chain(four.Entry("四命","init"),four.Set(FoxC4,1),
      AttackBuff(four,"四命 · 爆发增伤","dmg%","burst",four.Get(FoxRevelation)));
    AddTalent(pkg,"c4",four);
    var six=new SkillCanvas("杀生樱无视防御与星超导暴伤");
    FoxVars(six);
    six.Chain(six.Entry("六命","init"),six.Set(FoxC6,1),
      AttackBuff(six,"启示 · 星超导暴伤","cd","stellarconduct",Scale(six,six.Get(FoxRevelation),2)));
    AddTalent(pkg,"c6",six);
  }
  // Lifetime starts at the E input. A host enters the world 34 frames later.
  // Rotate three named slots in placement order. Its lifetime is independent
  // of the next cast and of the character currently on the field.
  const int FoxSpawn=34,FoxLife=900,FoxExtendedLife=1500;
  static string FoxSeat(int i)=>"杀生樱 · 槽位 "+i;
  static BlueprintNode FoxLifeFrames(SkillCanvas g)=>g.Choose(Is(g,FoxRevelation),g.Const(FoxExtendedLife),g.Const(FoxLife),"从施放战技起的总持续帧");
  static BlueprintNode FoxRegister(SkillCanvas g){
    var index=g.Op("subtract",g.Get(YakanThis),g.Const(1),"本次安置序号从零起算");
    var round=g.Op("floor",g.Op("divide",index,g.Const(3)),null,"已放满三株的轮数");
    var seat=g.Op("subtract",index,Scale(g,round,3),"依次安置到三个槽位");
    var duration=g.Op("subtract",FoxLifeFrames(g),g.Const(FoxSpawn),"扣除安置前摇");
    BlueprintNode Place(int i){
      var host=Slot(g,FoxSeat(i),g.N("skillHost","杀生樱",n=>{n.Text="replace";n.Duration=FoxLife-FoxSpawn;n.SpawnWorld=true;}));
      g.Data(CastPoint(g,FoxAnchor,"X"),host,"offsetX");g.Data(CastPoint(g,FoxAnchor,"Y"),host,"offsetY");
      g.Data(g.Get(FoxSearch),host,"searchRadius");
      g.Data(duration,host,"duration");
      return host;
    }
    return If(g,g.Op("eq",seat,g.Const(0)),"安置到第一槽",Place(1),
      If(g,g.Op("eq",seat,g.Const(1)),"安置到第二槽",Place(2),Place(3)));
  }
  static BlueprintNode FoxLive(SkillCanvas g){
    var serial=g.Get(YakanThis);
    return AllTrue(g,g.Op("gt",serial,g.Get(YakanEnd)),g.Op("lt",g.Op("subtract",g.Get(Yakan),serial),g.Const(3),"只保留最近三座杀生樱"));
  }
  static BlueprintNode FoxContact(SkillCanvas g){
    var team=GiveStat(g,FoxC4,"electro%",g.Const(.2),300,"team");
    const string key="杀生樱回能间隔";
    var proc=AllTrue(g,Is(g,FoxRevelation),g.Op("not",Has(g,key)));
    var refund=Steps(g,HaltStatus(g,key,300),g.Cmd("skillEnergy","四命 · 回复元素能量",key,8));
    return If(g,Is(g,FoxC4),"四命 · 杀生樱首次命中",Steps(g,team,If(g,proc,"启示 · 五秒回复一次",refund)));
  }
  BlueprintNode FoxStar(SkillCanvas g,string name,int delay,double k,bool target){
    var h=Spell(1,0,"electro",.5,delay,0,0,delay,target?"victim":"primary","pierce") with{IgnoreDefense=1};
    var bolt=ActionHit(g,name,h,"untyped","星超导",candidates:target?Members(g,"target"):null,rate:g.Const(k));
    StrikeNodes.Show(bolt,"reaction");
    g.Wire(Part(g,"skillReaction","直接星超导",n=>n.Num=1),bolt,"reaction","setting");
    return bolt;
  }
  void FoxTick(SkillCanvas g,HitData h){
    var tier=FoxLevel(g);
    BlueprintNode Row(int i)=>TalentBy(g,1,i-1,"杀生樱等级 "+i);
    var rate=Row(1);
    for(int i=2;i<=4;i++)rate=g.Choose(g.Op("ge",tier,g.Const(i)),Row(i),rate,"按在场数量选取战技倍率");
    var armed=AllTrue(g,Has(g,FoxCharged),g.Op("not",Has(g,FoxWait)));
    var store=g.Write(FoxStored,g.Choose(armed,g.Const(1),g.Const(0)));
    var consume=If(g,Is(g,FoxStored),"消耗一次启示",Steps(g,HaltStatus(g,FoxWait,150),Status(g,FoxCharged,0)));
    var flat=g.Choose(Is(g,FoxStored),Scale(g,g.Query("atk"),.8),g.Const(0),"启示 · 附加攻击力");
    var bolt=ActionHit(g,"杀生樱",h with{Center="current"},"skill","杀生樱",flat:flat,rate:rate);
    var damage=g.Doc.Groups.First(x=>x.Id=="tick").Nodes.Single(n=>n.Type=="skillDamage");
    g.Data(Scale(g,g.Get(FoxC6),.6,"六命 · 无视防御比例"),damage,"ignoreDefense");
    var orbs=g.Cmd("skillParticle","落雷产球","杀生樱",1,configure:n=>{n.Element="electro";n.ICD=150;n.Hitlag=true;});
    var star=If(g,AllTrue(g,Is(g,FoxStored),Has(g,"polestar")),"辉域中追加星超导",FoxStar(g,"杀生樱 · 星超导",12,2,true));
    FirstResponse(g,bolt,ChainParts(g,orbs,star,FoxContact(g)));
    var choose=ChainParts(g,store,consume,bolt);
    var area=g.N("skillRange","杀生樱探测范围",n=>{n.Text="circle";n.BoxW=12.5;n.Num=0;});
    g.Data(g.Get(FoxSearch),area,"width");
    g.Data(CastPoint(g,FoxAnchor,"X"),area,"offsetX");g.Data(CastPoint(g,FoxAnchor,"Y"),area,"offsetY");
    BlueprintNode InArea(string kind,string label){
      var pick=g.N("filterSet",label,n=>{n.Text="fixed";n.Status="stable";n.Element="any";n.Overlap=false;});
      Target(g,pick,kind,"input");g.Wire(area,pick,"area","area");return pick;
    }
    var other=RandomPick(g,InArea("enemyGadgets","可选取的战斗物件"),"没有敌人时随机选取一个物件",choose);
    var select=RandomPick(g,InArea("enemies","范围内的敌人"),"随机选择范围内一名敌人",choose,other);
    If(g,FoxLive(g),"本座杀生樱仍在场",select);
  }
  void FoxCast(SkillCanvas g,bool burst,CastData p){
    FoxVars(g);
    if(burst){
      var first=ActionHit(g,"天狐显真",p.Hits[0],"burst","元素爆发");
      var order=new List<BlueprintNode>{first};
      for(int i=0;i<3;i++){
        int delay=154+i*24;
        var h=p.Hits[0] with{Delay=delay,Snapshot=delay};
        var shot=ActionHit(g,"天狐霆雷 · 第 "+(i+1)+" 道",h,"burst","天狐霆雷",rate:TalentBy(g,2,1,"天狐霆雷倍率"));
        var refund=g.Timer(delay,"一命 · 霆雷落下时回复能量",g.Cmd("skillEnergy","天狐霆雷回能",FoxC1,8),"independent");
        var restore=If(g,Is(g,FoxA1),"突破一 · 恢复一次战技",g.Cmd("skillResetCD","战技恢复一次","skill"));
        var active=g.Op("gt",g.Get(Sakura),g.Const(i));
        order.Add(If(g,active,"按杀生樱数量降下霆雷",ChainParts(g,shot,If(g,Is(g,FoxC1),"一命回能",refund),restore)));
      }
      order.Add(If(g,g.Op("not",Is(g,FoxRevelation)),"未启示 · 清除杀生樱",ChainParts(g,
        Steps(g,g.Write(YakanEnd,g.Get(Yakan)),g.Set(Sakura,0)),End(g,FoxSeat(1)),End(g,FoxSeat(2)),End(g,FoxSeat(3)))));
      g.Wire(g.Entry("释放元素爆发","begin"),ChainParts(g,[..order]));
      return;
    }
    g.Resource(YakanThis,999999,0,false,true);g.Resource(FoxStored,1,0,false,true);
    var h0=Spell(1,0,"electro",.5,64,0,0,64,"primary","none");
    var extra=ActionHit(g,"替换杀生樱时落雷",h0,"untyped","突破一",rate:g.Const(.4));
    var trigger=AllTrue(g,Is(g,FoxA1),Is(g,FoxRevelation),g.Op("eq",g.Get(Sakura),g.Const(3)));
    var pop=If(g,trigger,"替换最早的一座",If(g,Has(g,"polestar"),"辉域内雷击转为星超导",FoxStar(g,"替换落雷 · 星超导",64,.5,false),extra));
    var place=Steps(g,g.Add(Yakan,1),g.Write(YakanThis,g.Get(Yakan)),g.Add(Sakura,1));
    SkillSlide(g,20,580,"杀生樱");
    CastAnchor(g,FoxAnchor);g.Resource(FoxSearch,120,0,false,true).Real=true;
    var detect=g.Write(FoxSearch,g.Choose(Is(g,FoxC2),g.Const(20),g.Const(12.5),"杀生樱 · 探测半径"));
    var front=new AtomicEffects(g);
    var lockPosition=StoreCastPoint(g,FoxAnchor,front.ActiveStat("x","场上角色横坐标"),front.ActiveStat("y","场上角色纵坐标"));
    var spawn=g.Timer(FoxSpawn,"安置杀生樱",ChainParts(g,detect,pop,place,FoxRegister(g)),"independent");
    var left=If(g,FoxLive(g),"到期时仍有效",g.Add(Sakura,-1));
    var expire=g.Timer(FoxExtendedLife,"杀生樱退场",left,"independent");
    g.Data(FoxLifeFrames(g),expire,"delay");
    FoxTick(g.Group("tick","杀生樱 · 选敌、等级与命中"),p.Hits[0]);
    var tasks=new List<BlueprintNode>{spawn,expire};
    for(int i=0;i<8;i++){
      var fire=g.Invoke("tick");
      tasks.Add(g.Timer(120+176*i,"落雷 · 第 "+(i+1)+" 次",i>=5?If(g,Is(g,FoxRevelation),"启示延长时间",fire):fire,"independent"));
    }
    g.Chain([..tasks]);
    g.Wire(g.Entry("开始战技","begin"),Seq(g,lockPosition,spawn,"先记录起点再排定安置与落雷"));
  }
}
