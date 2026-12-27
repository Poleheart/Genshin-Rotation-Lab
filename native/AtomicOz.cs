namespace Rotation;

sealed partial class AtomicActors {
  const string OzSky="噬星魔鸦",OzHost="奥兹",OzTime="奥兹在场",OzBolt="奥兹 · 落雷计时",OzCooldown="奥兹 · 重新定位间隔",
    OzPending="至夜幻现 · 等待召唤",OzGazeKey="幽邃鸦眼",OzWide="圣裁影羽",OzCare="皇女幻绮谭",
    OzLong="永夜之禽",OzPunish="断罪雷影",OzLock="断罪雷影 · 前台触发间隔";

  static BlueprintNode OzPanel(SkillCanvas g)=>Slot(g,OzHost,g.N("skillLoadPanel","奥兹 · 召唤或调整位置时的面板"));
  static BlueprintNode OzSnapshot(SkillCanvas g){
    var snap=Part(g,"skillCaptureStats","记录菲谢尔面板");
    var save=Slot(g,OzHost,g.N("skillStorePanel","将面板保存到奥兹"));
    g.Wire(snap,save,"stored","stored");
    return Steps(g,snap,save);
  }
  HitData OzArrow(double y)=>Spell(1,0,"electro",.1,10,0,kind:"pierce",center:"primary",icd:"pair") with{
    Shape="box",Length=1,Y=y,IcdTag="ElementalArt",IcdGroup="Fischl"
  };
  const string OzTwin="魔导秘仪 · 协同强化";
  static BlueprintNode OzCircle(SkillCanvas g){
    var p=new AtomicEffects(g);
    return AllTrue(g,p.Actor("hexerei"),g.Op("ge",p.Team("sum","hexerei","队伍魔导角色数"),g.Const(2)));
  }
  static void OzMagic(SkillCanvas g,BlueprintNode enable){
    const string overload="魔导秘仪 · 超载",charged="魔导秘仪 · 感电";
    var p=new AtomicEffects(g);
    var rx=Watch(g,"reaction","奥兹在场期间触发反应");
    var atk=g.N("eventKey","超载",n=>n.Key="overload");
    var em=g.Op("or",g.N("eventKey","感电",n=>n.Key="electrocharged"),g.N("eventKey","月感电",n=>n.Key="lunarcharged"));
    g.Chain(rx,g.Test(AllTrue(g,Has(g,OzTime),OzCircle(g),Property(g,rx,"isEnemy")),"魔导秘仪已激活且对敌人触发"),
      If(g,atk,"超载提高攻击力",HaltStatus(g,overload,600),If(g,em,"感电或月感电提高精通",HaltStatus(g,charged,600))));
    // The same timer benefits the owner and whoever is currently on-field.
    // Moving the effect to a new front character must not restart either timer.
    var receiver=p.Event("effectTarget");
    var self=g.Op("eq",p.Actor("id"),Property(g,receiver,"id","value"),"受益者是菲谢尔");
    var ok=g.Op("or",self,Property(g,receiver,"isActive","value"),"菲谢尔或前台角色");
    var power=g.Choose(Has(g,OzTwin),g.Const(2),g.Const(1),"协同强化期间翻倍");
    var bind=g.N("bindMod","菲谢尔与场上队友",n=>{n.Text="mount";n.Who="team";n.Allowed=[];});
    g.Wire(enable,bind);
    void Attach(string state,string stat,BlueprintNode amount){
      var mod=g.N("constructMod",state,n=>{ModSignature.Select(n,ModSignature.Panel,stat);n.Modifier.Sample="live";});
      // The holder samples a native stat mod (exclusive expiry). Teammates
      // query its status, which is still observable on the expiry frame.
      var live=g.Op("or",InTime(g,state),g.Op("and",g.Op("not",self),Has(g,state)),"队友可读取到期帧");
      g.Data(amount,mod);g.Data(g.Op("and",ok,live),mod,"gate");
      g.Wire(mod,bind,ModifierNodes.AddSlot(bind,state),"effect");
    }
    Attach(overload,"atk%",p.AsPercent(Scale(g,power,.225,"攻击力提高 22.5%")));
    Attach(charged,"em",p.AsAmount(Scale(g,power,90,"元素精通提高 90 点")));
  }
  static BlueprintNode ElectroReaction(SkillCanvas g,BlueprintNode ev){
    BlueprintNode Key(string key,string title)=>g.N("eventKey",title,n=>n.Key=key);
    var carried=g.Op("and",g.Op("or",Key("swirl","扩散"),Key("crystallize","结晶")),new AtomicEffects(g).MatchElement(ev,"reactedElement","electro"),"反应涉及雷元素");
    var react=new[]{carried,Key("overload","超载"),Key("electrocharged","感电"),Key("lunarcharged","月感电"),
      ThunderReaction(g),Key("hyperbloom","超绽放"),Key("quicken","原激化"),Key("aggravate","超激化")}.Aggregate((a,b)=>g.Op("or",a,b));
    return react;
  }
  void OzTalents(J pkg){
    TalentFlags(pkg,("a1",OzSky),("c1",OzGazeKey),("c2",OzWide),("c4",OzCare));
    var c=new SkillCanvas(OzLong);
    FlagInputs(c,OzLong);
    c.Chain(c.Entry("角色初始化","init"),c.Set(OzLong,1));
    var wave=c.Group("wave","奥兹协同攻击");
    var panel=OzPanel(wave);
    var arrow=ActionHit(wave,OzLong,OzArrow(-1),"skill","协同攻击",stored:panel,rate:wave.Const(.3,"攻击力的 30%"));
    wave.Chain(panel,arrow,If(wave,OzCircle(wave),"魔导秘仪 · 六命协同强化",HaltStatus(wave,OzTwin,600)));
    FollowNormals(c,OzTime,"supportB","wave",null,onActive:true);
    AddTalent(pkg,"c6",c);

    var g=new SkillCanvas(OzPunish);
    var ev=Watch(g,"reaction","前台角色触发雷元素相关反应");
    var react=ElectroReaction(g,ev);
    var target=g.Op("or",Property(g,ev,"isEnemy"),g.N("eventKey","超绽放",n=>n.Key="hyperbloom"),"对敌反应或触发超绽放");
    var active=AllTrue(g,Has(g,OzTime),Property(g,ev,"isActive","source"),g.Op("not",MarkOf(g,ev,OzLock)),react,target);
    var load=OzPanel(g);
    var h=Spell(1,0,"electro",.5,4,0,kind:"pierce",center:"primary",icd:"pair") with{IcdTag="None",IcdGroup="Fischl"};
    var hit=ActionHit(g,OzPunish,h,"skill",OzPunish,rate:g.Const(.8,"攻击力的 80%"),stored:load);
    g.Chain(ev,g.Test(active,"奥兹在场且前台角色满足触发条件"),MemberMark(g,OzLock,30,"active"),load,hit);
    AddTalent(pkg,"a4",g);
  }
  BlueprintNode OzAim(SkillCanvas g,HitData h,BlueprintNode weak,BlueprintNode ordinary){
    var target=Param(g,"oz","瞄准奥兹","满蓄力时填 1 改射奥兹。命中时奥兹已退场或未解锁噬星魔鸦则落空。");
    var aim=g.Op("eq",target,g.Const(1),"选择奥兹为箭矢目标");
    var snap=Part(g,"skillCaptureStats","射出时记录菲谢尔面板");
    var data=h with{Shape="circle",Width=.5,Y=0,Length=0,Poise=40,Delay=0,Snapshot=0,Travel=false};
    var extra=ActionHit(g,OzSky,data,"charge","圣裁之雷",stored:snap,weak:weak,coefficient:g.Const(1.527,"按箭矢倍率的 152.7% 结算"));
    var ready=AllTrue(g,Is(g,OzSky),Has(g,OzTime));
    var strike=If(g,ready,"命中时奥兹仍在场",extra);
    var when=g.Timer(10,"箭矢抵达奥兹",strike,"independent");
    var travel=Param(g,"travel","飞行帧数","从攻击发出到命中的飞行帧数",10);
    g.Data(travel,when,"delay");
    var arrival=If(g,g.Op("eq",travel,g.Const(0)),"无飞行延时",strike,when);
    return If(g,aim,"蓄力完成后瞄准奥兹",g.Timer(h.Snapshot,"射出瞄准箭",Steps(g,snap,arrival),"independent"),ordinary);
  }
  void OzGaze(SkillCanvas root,SkillCanvas g,BlueprintNode launch,HitData h,TimingOffsets offsets,int index){
    FlagInputs(root,OzGazeKey);
    var extra=ActionHit(g,OzGazeKey,h with{Units=4},"normal",OzGazeKey,offsets,index,rate:g.Const(.22,"攻击力的 22%"));
    g.Chain(launch,g.Test(AllTrue(g,Is(g,OzGazeKey),g.Op("not",Has(g,OzTime))),"奥兹不在场"),extra);
  }

  // Reposition retakes the panel and starts a new clock. It never renews
  // Oz's lifetime. The host owns the last tick, not the skill animation.
  BlueprintNode OzClock(SkillCanvas g,BlueprintNode first){
    var load=OzPanel(g);
    var hit=ActionHit(g,"奥兹 · 落雷",OzArrow(-.5),"skill","奥兹",stored:load,keepCallbacks:true,rate:TalentBy(g,1,0,"奥兹倍率"));
    DrawParticles(g,hit,"electro",0,.67,6);
    var clock=Slot(g,OzBolt,PulseTask(g,"奥兹 · 每 59 帧攻击",64,59,12,Steps(g,load,hit)));
    Slot(g,OzHost,clock,"host");g.Data(first,clock,"first");
    return Seq(g,OzSnapshot(g),clock);
  }
  BlueprintNode SummonOz(SkillCanvas g,bool burst,BlueprintNode first){
    var life=g.Choose(Is(g,OzLong),g.Const(720),g.Const(600),"六命延长两秒");
    var host=Slot(g,OzHost,g.N("skillHost","召唤奥兹",n=>{n.Text="replace";n.Duration=600;n.SpawnY=1.5;}));
    // 退场帧已可施放新战技，当帧已入队的落雷仍使用旧面板。
    g.Data(g.Op("add",life,g.Const(1),"保留到退场帧的最后一击"),host,"duration");
    var active=Status(g,OzTime,600);g.Data(life,active,"duration");
    var start=Steps(g,active,OzClock(g,first));
    if(!burst)start=Steps(g,Status(g,OzCooldown,92),start);
    else{
      var restore=g.Cmd("skillHealScaled","菲谢尔回复生命值",OzCare,value:Scale(g,g.Query("hp"),.2,"生命值上限的 20%"),configure:n=>n.Who="self");
      start=Seq(g,start,If(g,Is(g,OzCare),"四命 · 飞行结束后治疗",g.Timer(1,"奥兹出现后一帧",restore,"independent")));
    }
    g.Wire(host,start,"in","created");
    return host;
  }
  void OzCast(SkillCanvas g,bool burst,CastData p,BlueprintNode motion){
    FlagInputs(g,OzLong);
    var main=p.Hits[0];
    if(!burst){
      FlagInputs(g,OzWide);
      var ask=g.Op("gt",Param(g,"recast","重新定位","奥兹存在时填 1 重新定位，重新记录面板并保留原持续时间。"),g.Const(0));
      var present=InTime(g,OzTime);
      var adjust=AllTrue(g,present,ask);
      g.Data(present,motion,"followup");g.Data(present,motion,"keepCooldown");
      // Status checks include the last frame. A zero on that frame must
      // still keep the follow-up unavailable until the following frame.
      var remaining=g.Query("status",OzCooldown,"重新定位剩余冷却");
      var delay=g.Choose(Has(g,OzCooldown),g.Op("max",remaining,g.Const(1)),g.Const(0));
      g.Data(g.Choose(ask,delay,g.Const(1),"奥兹退场前只可重新定位"),motion,"followupCD");
      var after=new Dictionary<string,int>{{"attack",36},{"burst",35},{"dash",4},{"jump",5}};
      foreach(var k in after.Keys)motion.Timing.Cancel.TryAdd(k,p.Length);
      void Choice(string key,int ordinary,int recast)=>g.Data(g.Choose(adjust,g.Const(recast),g.Const(ordinary)),motion,key);
      Choice("length",p.Length,37);Choice("queue",p.Queue,4);
      foreach(var (key,time) in motion.Timing.Cancel)Choice("after_"+key,time,after.GetValueOrDefault(key,37));
      var move=Steps(g,Status(g,OzCooldown,92),g.Timer(2,"重新记录面板",OzClock(g,g.Const(60)),"independent"));
      var baseRate=g.N("talent","奥兹召唤伤害",n=>n.Table=[..main.Rate]);
      var wide=Is(g,OzWide);
      var rate=g.Op("add",baseRate,g.Choose(wide,g.Const(2),g.Const(0),"二命额外 200%"));
      var strike=ActionHit(g,"夜巡影翼",main,"skill","召唤伤害",rate:rate,radius:g.Choose(wide,g.Const(3),g.Const(2),"二命扩大范围"));
      var spawn=g.Timer(18,"战技第 18 帧召唤",SummonOz(g,false,g.Const(64)),"independent");
      g.Chain(g.Entry("夜巡影翼","begin"),If(g,adjust,"奥兹重新定位",move,Steps(g,strike,spawn)));
      return;
    }
    FlagInputs(g,OzCare);
    var extra=main with{Delay=8,Snapshot=8,Width=5,Poise=0,Units=2,Kind="pierce"};
    var c4=ActionHit(g,OzCare,extra,"burst","四命追加雷伤",rate:g.Const(2.22));
    var first=ActionHit(g,"至夜幻现",main,"burst","爆发伤害");
    var longFlight=Steps(g,g.Test(InTime(g,OzPending),"尚未因换人提前召唤"),Status(g,OzPending,0),SummonOz(g,true,g.Const(69)));
    var depart=Steps(g,first,Status(g,OzPending,114),g.Timer(113,"飞行结束",longFlight,"independent"));
    g.Chain(g.Entry("至夜幻现","begin"),Seq(g,If(g,Is(g,OzCare),"四命 · 飞行开始时追加伤害",c4),depart));
    var swap=g.Query("swapDelay");
    var landed=SummonOz(g,true,g.Op("add",g.Const(63),swap,"换人后首发间隔"));
    var early=g.Timer(1,"提前切换角色后召唤",landed,"independent");
    g.Data(g.Op("add",g.Const(1),swap,"换人过渡后再等一帧"),early,"delay");
    // Before frame 113 the motion only permits swapping. Its cancellation
    // precedes the actual swap notification by the configured swap delay.
    g.Chain(g.Entry("飞行期间切换角色","cancel"),g.Test(InTime(g,OzPending)),Status(g,OzPending,0),early);
  }
}
