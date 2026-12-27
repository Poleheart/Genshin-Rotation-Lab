namespace Rotation;

sealed partial class AtomicActors {
  const string SilkWide="正绢六通",SilkQ="落染五色",SilkC4="衣裁三礼",SilkC6="万理一空",
    SilkWindow="绢 · 协同攻击窗口",SilkCount="绢 · 可触发次数",SilkGate="绢 · 触发间隔",SilkWait="绢 · 开启冷却";
  static void SilkInputs(SkillCanvas g){
    FlagInputs(g,SilkC4,SilkC6);
    g.Resource(SilkCount,3);
  }
  void SilkTalents(J pkg){
    SilkWeaveTalent(pkg);
    TalentFlags(pkg,("c1",SilkWide),("c2",SilkQ),("c6",SilkC6));
    var g=new SkillCanvas(SilkC4);
    g.Resource(SilkC4,1);g.Resource(SilkCount,3);g.Resource(SilkWide,1);
    g.Chain(g.Entry("解锁四命","init"),g.Set(SilkC4,1));
    var hit=Watch(g,"damage","当前场上角色的普攻、重击或下落攻击命中");
    var ready=AllTrue(g,SilkNear(g),Property(g,hit,"isActive","source"),TypeIs(g,"normal","charge","plunge"),
      Has(g,SilkWindow),Is(g,SilkCount),g.Op("not",Has(g,SilkGate)));
    g.Chain(hit,g.Test(ready,"每秒至多召唤一名绢"),HaltStatus(g,SilkGate,60),g.Add(SilkCount,-1),SilkKinu(g,false));
    AddTalent(pkg,"c4",g);
  }
  static BlueprintNode SilkChoice(SkillCanvas g,BlueprintNode next){
    var available=AllTrue(g,Is(g,SilkC4),g.Op("not",Has(g,SilkWait)));
    var start=Steps(g,HaltStatus(g,SilkWait,900),g.Set(SilkCount,3),Status(g,SilkGate,0),Status(g,SilkWindow,480));
    var reduce=g.Cmd("skillReduce","六命 · 缩短战技冷却 12 秒","skill",720);
    return Steps(g,Status(g,TailoringWindow,0),
      Seq(g,If(g,available,"四命 · 开启绢的协同攻击",start),
        Seq(g,If(g,Is(g,SilkC6),"六命 · 战技冷却",reduce),next)));
  }
  BlueprintNode SilkKinu(SkillCanvas g,bool burst){
    var h=casts.Value["chiori"]["skill"].Hits[1];
    var disk=g.N("draw","绢 · 随机位置",n=>{n.Text="combatDisk";n.BoxW=burst?.8:1.8;n.BoxL=burst?1.8:2.8;});
    string slot=burst?"绢 · 落染五色":"绢 · 衣裁三礼";
    var doll=Slot(g,slot,g.N("skillHost",slot,n=>{n.Text="replace";n.Duration=180;n.ParallelCycle=true;}));
    if(!burst)Target(g,doll,"target","center");
    g.Data(disk,doll,"offsetX");
    if(burst){
      var y=g.N("add","当前场上角色前方");g.Wire(disk,y,"a","y");g.Data(g.Const(.2),y,"b");g.Data(y,doll,"offsetY");
    }else g.Wire(disk,doll,"offsetY","y");
    var area=g.N("skillRange","绢 · 索敌范围",n=>{n.Text="circle";n.BoxW=12;});
    var found=g.N("filterSet","绢附近的主目标",n=>{n.Element="any";n.Text="object";n.Status="stable";n.Overlap=false;});
    g.Wire(Members(g,"primary"),found,"input","objects");g.Wire(area,found,"area","area");
    var rate=SilkScale(g,h,1.7);
    var hit=ActionHit(g,"羽袖一触 · 绢",h,"skill","绢",rate:rate.atk,flat:rate.def);
    var check=g.Test(g.Op("gt",NumberOf(g,found,"可攻击的主目标"),g.Const(0)),"索敌成功");
    var strike=PulseTask(g,"绢 · 出手五帧后判定",5,5,1,Steps(g,check,hit,End(g,slot)));
    strike.ParallelCycle=true;
    g.Wire(doll,strike,"host","ref");
    var seek=PulseTask(g,"绢 · 等待就绪并每半秒重新索敌",36,30,5,strike);
    seek.ParallelCycle=true;
    g.Wire(doll,seek,"host","ref");g.Wire(doll,seek,"in","created");
    return Steps(g,disk,doll);
  }
  static BlueprintNode SilkNear(SkillCanvas g){
    var area=g.N("skillRange","附近三十米",n=>{n.Text="circle";n.BoxW=30;});
    var targets=g.N("filterSet","本次命中的敌人在附近",n=>{n.Text="player";n.Element="any";n.Status="stable";n.Overlap=false;});
    Target(g,targets,"target","input");g.Wire(area,targets,"area","area");
    return g.Op("gt",NumberOf(g,targets,"附近的命中目标"),g.Const(0));
  }
  static (BlueprintNode atk,BlueprintNode def) SilkScale(SkillCanvas g,HitData h,double factor){
    var level=g.Query("rankSkill");
    BlueprintNode RatioAt(List<double> values,string title){
      var t=g.N("talent",title,n=>n.Table=[..values]);g.Data(level,t,"level");
      return factor==1?t:Scale(g,t,factor,"绢 · 袂倍率的 170%");
    }
    return (RatioAt(h.Rate,"战技 · 攻击力倍率"),g.Op("multiply",g.Query("def"),RatioAt(h.ExtraRate,"战技 · 防御力倍率"),"防御力附加值"));
  }
  void SilkBurst(SkillCanvas root,CastData cast){
    FlagInputs(root,SilkWide,SilkQ);
    var g=root.Cue("kinu","二命 · 定期召唤绢",cast.Hits[0].At,false,"kinu","落染五色");
    // The three spawns and the original ten-second limit both run on
    // Chiori's clock. A wall-clock timeout could cut the last one short.
    var cycle=PulseTask(g,"每三秒召唤一名绢，共三次",180,180,3,SilkKinu(g,true),true);
    g.Wire(g.Test(Is(g,SilkQ),"解锁二命"),cycle);
  }
  const string SilkWeave="织锦 · 协同窗口",SilkInter="织锦 · 触发间隔",SilkLeft="织锦 · 剩余次数",SilkExtra="锦上添花";
  static BlueprintNode SilkGeo(SkillCanvas g)=>HaltStatus(g,SilkExtra,1200);
  void SilkWeaveTalent(J pkg){
    var g=new SkillCanvas("量体裁衣");
    g.Resource(SilkLeft,2);
    var hit=Watch(g,"damage","织锦 · 当前场上角色命中");
    var enabled=AllTrue(g,SilkNear(g),Has(g,SilkWeave),Is(g,SilkLeft),g.Op("not",Has(g,SilkInter)),
      Property(g,hit,"isActive","source"),TypeIs(g,"normal","charge","plunge"));
    var h=casts.Value["chiori"]["skill"].Hits[0] with{Center="target",Shape="circle",Width=2.5,Length=0,Kind="slash",Poise=0,Delay=1};
    var rate=SilkScale(g,h,1);
    var slash=ActionHit(g,"羽袖一触 · 织锦",h,"skill","织锦",rate:rate.atk,flat:rate.def);
    g.Chain(hit,g.Test(enabled,"前台普通攻击、重击或下落攻击"),HaltStatus(g,SilkInter,120),g.Add(SilkLeft,-1),slash);
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas(SilkExtra);
    g.Wire(Watch(g,"constructSpawn","岩造物产生时"),SilkGeo(g));
    var bonus=g.Choose(InTime(g,SilkExtra),g.Const(.2),g.Const(0),"正绢六通和岩造物共享一份加成");
    g.Wire(g.Entry("初始化锦上添花","init"),GiveStat(g,SilkExtra+" · 岩元素伤害加成","geo%",bonus));
    AddTalent(pkg,"a4",g);
  }
  BlueprintNode SilkDoll(SkillCanvas g,bool extra){
    string slot=extra?"袖 · 额外":"袖";
    var doll=Slot(g,slot,g.N("skillHost",slot,n=>{n.Text="replace";n.Duration=1050;n.SpawnX=1.2;n.SpawnY=-.3;n.ElementRadius=.2;n.PullWeight=50;n.VortexImmune=true;}));
    var timer=g.N("skillCycle",slot+" · 每 216 帧斩击",n=>{n.Text="replace";n.Delay=extra?72:36;n.Num=216;n.Max=5;n.Duration=0;});
    g.Wire(doll,timer,"in","created");g.Wire(doll,timer,"host","ref");
    var area=g.N("skillRange","袖 · 索敌范围",n=>{n.Text="circle";n.BoxW=12;});
    var search=g.Choose(Is(g,SilkWide),g.Const(18),g.Const(12),"一命扩大索敌范围");
    g.Data(search,area,"width");g.Data(search,doll,"searchRadius");
    var found=g.N("filterSet","袖附近的主目标",n=>{n.Element="any";n.Text="object";n.Status="stable";n.Overlap=false;});
    g.Wire(Members(g,"primary"),found,"input","objects");g.Wire(area,found,"area","area");
    var h=casts.Value["chiori"]["skill"].Hits[1];
    var rate=SilkScale(g,h,1);
    var slash=ActionHit(g,"羽袖一触 · "+slot,h,"skill",slot,rate:rate.atk,flat:rate.def,keepCallbacks:true);
    // Both dolls use the same gate. A blocked hit must not consume the
    // next random roll, even though it still deals damage.
    const string gate="袖 · 产球间隔";
    var draw=DrawReal(g,"抽取额外微粒");
    var count=g.Choose(g.Op("lt",draw,g.Const(.2)),g.Const(2),g.Const(1),"岩元素微粒数量");
    var orb=g.Cmd("skillParticle","袖 · 生成岩元素微粒",gate,value:count,configure:n=>n.Element="geo");
    g.Respond(slash,"contact",Steps(g,g.Test(AllTrue(g,FirstContact(g,slash),g.Op("not",Has(g,gate))),"两名袖共用产球间隔"),
      HaltStatus(g,gate,180),draw,orb));
    var attack=PulseTask(g,"出手五帧后按袖的实际位置索敌",5,5,1,
      Steps(g,g.Test(g.Op("gt",NumberOf(g,found,"可攻击目标"),g.Const(0)),"范围内存在主目标"),slash));
    g.Wire(doll,attack,"host","ref");
    g.Wire(timer,attack,"in","pulse");
    return doll;
  }
  void SilkSkill(SkillCanvas root,BlueprintNode motion,CastData p){
    SilkInputs(root);FlagInputs(root,SilkWide);root.Resource(SilkLeft,2);
    var recast=Has(root,TailoringWindow);
    var held=HeldCast(root);
    var swap=root.Query("swapDelay");
    root.Data(recast,motion,"followup");root.Data(recast,motion,"keepCooldown");
    void Choice(string port,int tap,int hold){
      var ordinary=root.Choose(held,root.Const(hold),root.Const(tap),"长按或点按");
      root.Data(root.Choose(recast,swap,ordinary,"织锦时使用换人过渡帧"),motion,port);
    }
    Choice("length",p.Length,88);Choice("queue",p.Queue,44);
    root.Data(root.Choose(held,root.Const(34),root.Const(19)),motion,"cooldownDelay");
    var times=new Dictionary<string,int>{{"skill",44},{"low_plunge",52},{"walk",86},{"swap",87}};
    foreach(var key in times.Keys)motion.Timing.Cancel.TryAdd(key,p.Length);
    foreach(var (key,tap) in motion.Timing.Cancel)Choice("after_"+key,tap,times.GetValueOrDefault(key,88));

    var silk=root.Group("weave","织锦 · 切换到下一位角色");
    var request=silk.N("skillSwap","下一帧切到下一位",n=>{n.Shared=true;n.Delay=1;});
    silk.Wire(Members(silk,"next"),request,"objects","objects");
    SilkChoice(silk,Steps(silk,HaltStatus(silk,SilkWeave,480),silk.Set(SilkLeft,2),request));

    var start=root.Group("tailor","裁锦 · 开启选择窗口");
    var live=HaltStatus(start,TailoringWindow,79);
    start.Data(start.Choose(HeldCast(start),start.Const(78),start.Const(79)),live,"duration");
    var open=start.Timer(26,"开启裁锦窗口",live,"independentCharacter");
    start.Data(start.Choose(HeldCast(start),start.Const(42),start.Const(26)),open,"delay");
    var end=start.Timer(104,"窗口到期默认附魔",Steps(start,start.Test(new AtomicEffects(start).Actor("isActive"),"千织仍在场上"),Tailor(start)),"independentCharacter");
    start.Data(start.Choose(HeldCast(start),start.Const(119),start.Const(104)),end,"delay");
    If(start,HasAsc(start,1),"解锁量体裁衣",Steps(start,open,end));

    var summon=root.Group("summon","袖 · 检测队伍与岩造物");
    var twoGeo=AllTrue(summon,Is(summon,SilkWide),summon.Op("ge",new AtomicEffects(summon).Population("geo"),summon.Const(2)));
    var more=SilkDoll(summon,true);
    var rock=Slot(summon,"袖 · 检查岩造物",summon.N("skillCycle","每半秒检测岩造物",n=>{n.Text="replace";n.Max=35;n.Duration=1050;n.Delay=0;n.Num=30;}));
    var anyRock=summon.Op("gt",NumberOf(summon,Members(summon,"constructs"),"场上岩造物数量"),summon.Const(0));
    summon.Wire(rock,Steps(summon,summon.Test(AllTrue(summon,anyRock,HatFlag(summon,ReadHat(summon,"袖 · 额外"),"alive","额外袖尚未生成")),"存在岩造物且有空位"),SilkDoll(summon,true),End(summon,"袖 · 检查岩造物")),"in","pulse");
    summon.Chain(SilkDoll(summon,false),If(summon,twoGeo,"正绢六通 · 双岩额外召唤",Steps(summon,more,If(summon,HasAsc(summon),"触发锦上添花",SilkGeo(summon))),rock));

    var h=p.Hits[0];var rate=SilkScale(root,h,1);
    var swing=ActionHit(root,"羽袖一触 · 上挑",h,"skill","上挑",rate:rate.atk,flat:rate.def);
    var attack=root.Timer(21,"上挑命中",swing,"independent");
    var spawn=root.Timer(19,"召唤袖",root.Invoke("summon"),"independent");
    root.Data(root.Choose(held,root.Const(37),root.Const(21)),attack,"delay");
    root.Data(root.Choose(held,root.Const(34),root.Const(19)),spawn,"delay");
    var distance=root.Op("min",RushMeters(root),root.Choose(held,root.Const(6),root.Const(10)),"羽袖一触 · 突进上限");
    var step=Rush(root,19,.4,amount:distance,angle:root.Choose(held,AimAngle(root),root.Const(0)),
      wait:root.Choose(held,root.Const(15),root.Const(0),"瞄准时间"));
    var first=Seq(root,step,Steps(root,attack,root.Invoke("tailor"),spawn));
    root.Wire(root.Entry("施放羽袖一触","begin"),If(root,recast,"窗口内再次施放",root.Invoke("weave"),first));
  }
}
