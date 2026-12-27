namespace Rotation;

// The input gate, attack state and independent clocks are ordinary workshop
// nodes. Switching weapon forms never replenishes the underlying skill charge.
sealed partial class AtomicActors {
  const string SunBike="驰轮车形态",SunMount="进入驰轮车次数",SunLeave="切换焚曜之环次数",
    SunReady="切换诸火武装冷却",SunPoints="战意",SunSpent="本次爆发消耗的战意",
    SunBurst="死生之炉",SunA4="基扬戈兹",SunA4Count="基扬戈兹剩余层数",
    SunC1="夜主的授记",SunC2="灰烬的代价",SunC4="领袖的觉悟",SunC6="人之名解放",
    SunDrain="诸火武装夜魂消耗",SunLight="焚曜之环攻击",SunAura="焚曜之环减防",SunChanged="诸火武装形态或加持更新",
    SunBuddy="驰轮车期间焚曜之环",SunBuff="战意增伤衰减",SunSaved="驰轮车记录普攻段";
  static void SunVars(SkillCanvas g){
    foreach(string key in new[]{SunBike,SunA4,SunC1,SunC2,SunC4,SunC6})g.Resource(key,1);
    g.Resource(TurnClock,99999999);g.Resource(SunMount,999999);g.Resource(SunLeave,999999);g.Resource(SunChanged,999999);g.Resource(SunPoints,200,200).Real=true;
    g.Resource(SunSpent,200).Real=true;g.Resource(SunA4Count,20);g.Resource(SunSaved,5,1);
  }
  static BlueprintNode Mounted(SkillCanvas g)=>AllTrue(g,Night(g),Is(g,SunBike));
  static BlueprintNode SwitchBike(SkillCanvas g)=>Steps(g,g.Set(SunBike,1),g.Cmd("skillSetNormal","驰轮车从第一段普攻开始",fallback:1),g.Add(SunMount,1),g.Add(SunChanged,1));
  static BlueprintNode SwitchRing(SkillCanvas g)=>Steps(g,g.Set(SunBike,0),g.Add(SunLeave,1),g.Add(SunChanged,1));
  static BlueprintNode SunDrainBy(SkillCanvas g,BlueprintNode cost){
    var guard=g.Test(AllTrue(g,Night(g),g.Op("not",Has(g,SunBurst))),"爆发期间暂停消耗");
    var current=new AtomicEffects(g);
    var normal=AllTrue(g,Is(g,SunBike),g.Op("eq",current.Actor("motionState"),current.StateMenu("normal")));
    var saved=g.Op("min",g.Const(4),g.Get(SunSaved),"普通形态最多第四段");
    var ending=Steps(g,g.Cmd("skillNightEnd","退出夜魂加持"),g.Cmd("skillNightClear","清空夜魂值"),
      g.Cmd("skillSetNormal","耗尽时恢复常态普攻",value:g.Choose(normal,saved,g.Const(1))),StopSample(g,SunDrain));
    return Steps(g,guard,g.Cmd("skillNightSpend","扣除夜魂值",value:cost),
      If(g,g.Op("lt",g.Query("nightPoints"),g.Const(.001)),"夜魂耗尽",ending));
  }
  static BlueprintNode SunReplenish(SkillCanvas g,BlueprintNode points){
    var actor=new AtomicEffects(g);
    var charging=g.Op("eq",actor.Actor("motionState"),actor.StateMenu("charge"),"当前为重击");
    var basic=g.Choose(charging,g.Const(1.1),g.Const(.9),"驰轮车每次消耗");
    var cost=g.Choose(Is(g,SunBike),basic,g.Const(.5),"每六帧消耗的夜魂值");
    var clock=Slot(g,SunDrain,PulseTask(g,"每六帧消耗一次",6,6,36000,SunDrainBy(g,cost),true));
    var limit=g.Choose(Is(g,SunC1),g.Const(120),g.Const(80),"夜魂值上限");
    var enter=Steps(g,g.Write(TurnClock,g.Clock("frame")),g.Cmd("skillNightLimit","设置夜魂值上限",value:limit),g.Cmd("skillNightBegin","进入夜魂加持",value:points),clock,g.Add(SunChanged,1));
    return If(g,Night(g),"进入加持或补充夜魂",g.Cmd("skillNightGive","补充夜魂值",value:points),enter);
  }
  static BlueprintNode SunGain(SkillCanvas g,BlueprintNode points){
    var extra=Is(g,SunC1);
    var total=g.Choose(extra,Scale(g,points,1.25,"一命提高 25% 获取量"),points);
    var stat=HaltStatus(g,"战意 · 攻击力",600);
    return Steps(g,g.Change(SunPoints,total),If(g,extra,"一命 · 获得战意",stat));
  }
  static BlueprintNode SunClock(SkillCanvas g,string key,int first,int interval,BlueprintNode active,BlueprintNode work,int count=36000){
    var pulse=If(g,active,key+" · 仍在生效",work,StopSample(g,key));
    return Slot(g,key,PulseTask(g,key,first,interval,count,pulse,true));
  }
  void SunRings(SkillCanvas g){
    var enter=g.Entry("每次进入驰轮车","change",variable:SunMount);
    var follow=ActionHit(g,"六命 · 焚曜之环·灼象",Spell(1,1,"pyro",6,0,0,units:0,kind:"pierce") with{Y=1,Nightsoul=true},
      "skill","焚曜之环",rate:g.Const(5,"灼象 · 攻击力的 500%"));
    var bike=SunClock(g,SunBuddy,180,180,Mounted(g),follow);
    g.Wire(enter,Seq(g,StopSample(g,SunLight),If(g,Is(g,SunC6),"六命协同",bike)));
    var unmount=g.Entry("每次切回焚曜之环","change",variable:SunLeave);
    var attack=ActionHit(g,"焚曜之环",Spell(1,1,"pyro",6,0,0,kind:"none") with{Y=1,Nightsoul=true},
      "skill","焚曜之环",rate:TalentBy(g,1,1,"焚曜之环倍率"));
    var echo=ActionHit(g,"六命 · 驰轮车协同",Spell(1,1,"pyro",6,3,75,units:0,snapshot:3,center:"target") with{Nightsoul=true},
      "skill","驰轮车协同",rate:g.Const(2));
    const string icd="六命 · 驰轮车协同冷却";
    g.Wire(attack,Steps(g,g.Test(AllTrue(g,Is(g,SunC6),g.Op("not",Has(g,icd)))),HaltStatus(g,icd,30),echo),"in","contact");
    var active=AllTrue(g,g.Op("not",Is(g,SunBike)),Night(g));
    var ring=SunClock(g,SunLight,120,120,active,Steps(g,attack,SunDrainBy(g,g.Const(3))));
    var enemies=EnemiesIn(g,"焚曜之环周围的敌人",6,y:1);
    var def=g.Cmd("skillDefense","焚曜之环降低防御力","焚曜之环",-.2,configure:n=>{n.Duration=30;n.Hitlag=true;});
    g.Wire(enemies,def,"objects","objects");
    g.Wire(unmount,Seq(g,StopSample(g,SunBuddy),ring));
    var update=g.Entry("切换形态或首次进入夜魂加持","change",variable:SunChanged);
    var nearby=AllTrue(g,Is(g,SunC2),Night(g),g.Op("or",Is(g,SunC6),g.Op("not",Is(g,SunBike)),"焚曜之环或六命灼象"));
    var shred=SunClock(g,SunAura,0,18,nearby,def);
    g.Wire(update,If(g,nearby,"刷新减防范围",shred,StopSample(g,SunAura)));
  }
  void SunTraits(J pkg){
    foreach(var (k,label) in new[]{("c1",SunC1),("c2",SunC2),("c4",SunC4),("c6",SunC6)})TraitSwitch(pkg,k,label,label);
    var bonus=new SkillCanvas(SunA4);
    SunVars(bonus);
    var stacks=bonus.Op("divide",bonus.Get(SunA4Count),bonus.Const(20),"每秒衰减一层");
    var amount=bonus.Op("add",Scale(bonus,bonus.Get(SunSpent),.002,"每点战意转化为增伤"),bonus.Choose(Is(bonus,SunC4),bonus.Const(.1),bonus.Const(0)));
    var increase=bonus.Choose(Has(bonus,SunA4),bonus.Op("multiply",stacks,amount),bonus.Const(0));
    bonus.Chain(bonus.Entry("解锁突破四","init"),bonus.Set(SunA4,1),
      bonus.Cmd("skillAttackMod","释放爆发后场上角色伤害提高",SunA4,value:increase,configure:n=>{n.Stat="dmg%";n.HitTag="any";n.Who="active";}));
    AddTalent(pkg,"a4",bonus);
    var g=new SkillCanvas("诸火武装 · 战意、夜魂与两种形态");
    SunVars(g);
    var baseAtk=g.Choose(AllTrue(g,Is(g,SunC2),Night(g)),g.Const(200),g.Const(0),"二命 · 夜魂加持期间的基础攻击力");
    var strength=g.Choose(g.Op("gt",g.Query("status","战意 · 攻击力"),g.Const(0)),g.Const(.4),g.Const(0));
    var assigned=g.Op("gt",g.Query("hasStartArg","start_energy"),g.Const(0));
    var initial=g.Choose(assigned,g.Query("startArg","start_energy","初始战意"),g.Get(SunPoints),"开局能量栏或原定初值");
    g.Chain(g.Entry("初始化","init"),g.Write(SunPoints,initial),Stat(g,"诸火武装 · 基础攻击力","base_atk",baseAtk),Stat(g,"战意增加攻击力","atk%",strength));
    var consume=Watch(g,"nightsoulConsume","全队消耗夜魂值");
    var delta=ReadField(g,consume,"amount","实际消耗量");
    g.Chain(consume,g.Test(g.Op("gt",delta,g.Const(.0000001))),SunGain(g,delta));
    var normal=Watch(g,"damage","全队普通攻击造成伤害");
    const string icd="普攻积攒战意间隔";
    g.Chain(normal,g.Test(TypeIs(g,"normal")),g.Test(g.Op("not",Has(g,icd))),HaltStatus(g,icd,6),SunGain(g,g.Const(1.5)));
    g.Chain(g.Entry("退出场上","swap"),Status(g,SunBurst,0),If(g,Mounted(g),"退场切换为焚曜之环",SwitchRing(g)));
    SunRings(g);
    g.Observe("夜魂值",g.Query("nightPoints"));g.Observe("驰轮车",g.Choose(Mounted(g),g.Const(1),g.Const(0)));
    g.Observe(SunPoints,g.Get(SunPoints));g.Observe(SunSpent,g.Get(SunSpent));g.Observe(SunBurst+"剩余帧",g.Query("status",SunBurst));
    AddTalent(pkg,"innate",g);
  }

  void SunSkill(SkillCanvas g,BlueprintNode motion,CastData p){
    SunVars(g);
    var recast=g.Op("gt",Param(g,"recast","切换形态","1 在战技冷却期间切换诸火武装，无需再次消耗战技次数。"),g.Const(0));
    var riding=Mounted(g);
    var hold=HeldCast(g);
    var available=g.Op("eq",g.Query("skillCharges"),g.Const(0),"战技处于冷却");
    g.Data(g.Op("or",g.Op("not",recast),AllTrue(g,Night(g),g.Op("not",hold),available)),motion,"canStart");
    g.Data(recast,motion,"followup");
    g.Data(recast,motion,"keepCooldown");
    var left=g.Choose(Has(g,SunReady),g.Op("add",g.Query("status",SunReady),g.Const(1)),g.Const(0));
    g.Data(left,motion,"followupCD");
    var actor=new AtomicEffects(g);
    var plunge=g.Op("eq",actor.Actor("motionState"),actor.StateMenu("plunge"),"前一动作为下落攻击");
    var pad=g.Choose(plunge,g.Choose(g.Op("or",riding,hold),g.Const(19),g.Const(14)),g.Const(0));
    void Frame(string key,int tap,int held,int refresh,int toBike,int toRing){
      var basic=g.Choose(riding,g.Const(refresh),g.Choose(hold,g.Const(held),g.Const(tap)),"长按、点按或刷新");
      var special=g.Choose(riding,g.Const(toRing),g.Const(toBike),"切回焚曜之环或进入驰轮车");
      var time=g.Choose(recast,special,g.Op("add",basic,pad),"本次衔接帧");
      if(key.StartsWith("after_"))motion.Timing.Cancel.TryAdd(key[6..],tap);
      g.Data(time,motion,key);
    }
    Frame("length",28,43,39,24,38);Frame("queue",18,34,24,13,27);
    Frame("after_attack",18,43,27,13,27);Frame("after_charge",19,43,27,13,28);
    Frame("after_burst",18,43,27,13,28);Frame("after_skill",19,43,39,13,28);
    Frame("after_dash",28,42,25,12,37);Frame("after_jump",28,42,27,13,38);
    Frame("after_swap",24,34,24,24,24);
    foreach(bool bike in new[]{true,false}){
      var shot=g.Group(bike?"bike":"ring",bike?"驰轮车 · 命中":"焚曜之环 · 命中");
      var h=p.Hits[0];
      if(bike)h=h with{Y=1,Width=6,Kind="blunt",Poise=75,Factor=.05};
      var hit=ActionHit(shot,bike?"诸火武装 · 驰轮车":"诸火武装 · 焚曜之环",h,"skill","诸火武装");
      FirstResponse(shot,hit,shot.Cmd("skillParticle","首次命中产球","战技微粒",5,configure:n=>{n.ICD=30;n.Hitlag=true;n.Element="pyro";}));
    }
    var toggle=Steps(g,Status(g,SunReady,60),If(g,riding,"再次按下切换形态",SwitchRing(g),SwitchBike(g)));
    var refresh=Steps(g,g.Invoke("bike"),Status(g,SunReady,60));
    var mount=Steps(g,g.Invoke("bike"),g.Timer(24,"切换形态的冷却",Status(g,SunReady,60),"independent"),SwitchBike(g));
    var tap=Steps(g,g.Invoke("ring"),SwitchRing(g));
    var first=If(g,riding,"重新启动驰轮车",refresh,If(g,hold,"切换到对应武装",mount,tap));
    var enter=SunReplenish(g,g.Choose(Is(g,SunC1),g.Const(120),g.Const(80)));
    g.Wire(g.Entry("诸火武装","begin"),If(g,recast,"仅切换形态或施放战技",toggle,Seq(g,first,enter)));
  }
  void SunBurstAction(SkillCanvas g,BlueprintNode motion,CastData p){
    g.Chain(g.Entry("初始化抗打断","init"),StancePoise(g,SunBurst,100));
    SunVars(g);
    // Manual override remains available in previously authored opening scripts.
    var input=Param(g,"spirit","战意覆盖","0 使用实际积攒的战意，100 至 200 可手动指定本次消耗。");
    var total=g.Choose(g.Op("gt",input,g.Const(0)),g.Op("min",g.Const(200),input),g.Get(SunPoints));
    g.Data(g.Op("ge",total,g.Const(100),"至少积攒 100 点战意"),motion,"burstReady");
    g.Chain(g.Entry("记录并消耗战意","begin"),g.Write(SunSpent,total),g.Set(SunPoints,0),SwitchBike(g));
    var fill=g.Cue("fill","进入夜魂加持或补充夜魂值",87,true,"power","战意与夜魂");
    SunReplenish(fill,fill.Const(10));
    var pause=g.Cue("pause","暂停夜魂消耗",105,true,"power","战意与夜魂");
    HaltStatus(pause,SunBurst,420);
    var strike=g.Cue("sunfall","坠日斩",106,true,"attacks","爆发攻击");
    var decay=If(strike,strike.Op("not",Is(strike,SunC4)),"四命不衰减",
      Slot(strike,SunBuff,PulseTask(strike,"每秒衰减一层",60,60,20,strike.Add(SunA4Count,-1),true)));
    var start=Steps(strike,HaltStatus(strike,SunA4,1200),strike.Set(SunA4Count,20),decay);
    var benefit=If(strike,Is(strike,SunA4),"突破四 · 强化当前场上角色",start);
    var hit=ActionHit(strike,"坠日斩",p.Hits[0],"burst","坠日斩",flat:SunFlat(strike,1,1.2),rate:TalentBy(strike,2,0,"坠日斩倍率"));
    Seq(strike,benefit,hit);
  }
  BlueprintNode SunFlat(SkillCanvas g,int row,double bonus){
    var spirit=g.Op("multiply",g.Get(SunSpent),TalentBy(g,2,row,"每点战意附加倍率"));
    var rate=g.Choose(Has(g,SunBurst),spirit,g.Const(0));
    var two=g.Choose(AllTrue(g,Is(g,SunC2),Is(g,SunBike)),g.Const(bonus),g.Const(0),"二命 · 驰轮车额外倍率");
    return g.Op("multiply",g.Op("add",rate,two),g.Query("atk"),"按当前攻击力计算附加值");
  }
  static readonly int[] RideHits=[19,24,31,13,37];
  static TimingForm RideFrames(int i){
    int[] length=[39,46,50,44,70],next=[23,32,35,27,68],charge=[33,35,40,29,64];
    int ready=RideHits[i];
    return new(length[i],ready,new(){["aim"]=ready,["dash"]=ready,["jump"]=ready,["skill"]=ready,
      ["swap"]=ready,["burst"]=ready,["attack"]=next[i],["charge"]=charge[i]});
  }
  static BlueprintNode RideMotion(SkillCanvas g,StepData s,int i){
    SunVars(g);
    var mode=Mounted(g);
    var trigger=FormMotion(g,mode,new(s.Length,s.Queue,s.Frames),RideFrames(i),true);
    if(i==0){
      var wait=g.Choose(mode,g.Const(0),g.Const(22),"驰轮车立即触发协同");
      g.Data(wait,trigger,"supportA");g.Data(wait,trigger,"supportB");
    }
    if(i==3)g.Data(g.Choose(mode,g.Const(5),g.Const(1),"常态四段循环，驰轮车追加第五段"),trigger,"nextNormal");
    return trigger;
  }
  void RideHit(SkillCanvas g,int i,int j,BlueprintNode physical){
    var mode=Mounted(g);
    if(j>0){If(g,g.Op("not",mode),"常态追加命中",physical);return;}
    double[] ordinary=[3.2,3.5,3,3.5,4],boosted=[3.7,4,3.7,4.5,4.7],
      y=[1.5,1.85,.5,-.8,1],poise=[76.6,79.1,93.6,93.2,121.7],halt=[.09,.08,.04,.03,0];
    var area=g.Choose(Has(g,SunBurst),g.Const(boosted[i]),g.Const(ordinary[i]),"死生之炉扩大攻击范围");
    var h=Spell(0,i,"pyro",ordinary[i],0,poise[i]) with{Y=y[i],Factor=.01,Halt=halt[i]*60,NoInfusion=true,Nightsoul=true,
      Shape=i==3?"box":"circle",Length=i==3?4.5:0,ICD="pair",IcdTag="MavuikaFlamestrider",IcdGroup="Default"};
    var hit=ActionHit(g,"驰轮车 · 普通攻击第 "+(i+1)+" 段",h,"normal","驰轮车普通攻击",
      flat:SunFlat(g,2,.6),radius:area,rate:TalentBy(g,0,i,"普通攻击等级 · 驰轮车倍率"),
      boxLength:i==3?g.Choose(Has(g,SunBurst),g.Const(5.5),g.Const(4.5)):null);
    var delay=g.Timer(RideHits[i],"驰轮车普攻出手",Steps(g,hit,SunDrainBy(g,g.Const(1))),"independentCharacter");
    var ride=Steps(g,g.Set(SunSaved,i==4?1:i+2),delay);
    If(g,mode,"驰轮车或双手剑",ride,physical);
  }
  void RideFinisher(J pkg){
    var g=new SkillCanvas("驰轮车 · 第五段");
    SunVars(g);
    var frames=RideFrames(4);
    var motion=g.Motion(frames.Queue,frames.After,true);
    g.Data(Mounted(g),motion,"canStart");
    RideHit(g.Cue("hit1","驰轮车 · 第五段",0,true,"hits","普攻 · 发射"),4,0,null);
    Bind(pkg,"attack5",g,frames.Length,elemental:true);
  }
}
