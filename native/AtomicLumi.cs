namespace Rotation;

sealed partial class AtomicActors {
  const string Lumi="露米 · 攻击循环",LumiStage="露米当前形态",LumiIndex="露米攻击序号",LumiSpawn="露米部署代数",
    LumiShred="露米 · 领域减抗",LumiAlive="露米在场",LumiPending="露米 · 形态确定后等待冷却",LumiCD="露米 · 战技连按",LumiTap="战技连续输入次数",
    LumiReset="撤销前一代落锤",LumiFeed="投喂露米 · 输入编号",LumiFed="当前普攻用于投喂",LumiReturn="爆发后保留普通形态",LumiA1="露米减抗",LumiC1="月结晶强化层数",
    LumiC2="百万吨重锤暴击伤害",LumiC6="月结晶擢升",LumiCap="月结晶强化持续时间",LumiRefill="战技与月笼谐奏补充层数";
  static void LumiVars(SkillCanvas g){
    foreach(string key in new[]{LumiA1,LumiC2,LumiC6,LumiReset})g.Resource(key,1);
    foreach(string key in new[]{LumiSpawn,LumiRefill})g.Resource(key,999999);
    g.Resource(LumiStage,3);g.Resource(LumiIndex,2);g.Resource(LumiC1,18);
  }
  static BlueprintNode RockOrWater(SkillCanvas g){
    var both=g.N("combineSet","水或岩元素角色",n=>n.Text="union");
    g.Wire(TeamOf(g,"hydro"),both,"left","objects");g.Wire(TeamOf(g,"geo"),both,"right","objects");
    return both;
  }
  static BlueprintNode NearCage(SkillCanvas g){
    var a=g.N("sampleObject","当前前台角色");Target(g,a,"active");
    var far=g.N("property","距最近月笼的距离",n=>{n.Text="constructDistance";n.Stat="lunar_crystallize";});
    g.Wire(a,far,"object","object");
    return AllTrue(g,g.Op("ge",far,g.Const(0)),g.Op("lt",far,g.Const(16)));
  }
  static BlueprintNode MillionMark(SkillCanvas g,BlueprintNode ev)=>AllTrue(g,OwnSource(g,ev),
    g.Op("eq",FieldNumber(g,ev,"attackPayload","击打标记"),g.Const(301,"百万吨重锤")));
  static void LumiTraits(J pkg){
    TraitSwitch(pkg,"a1",LumiA1,LumiA1);
    var a=new SkillCanvas("万类博物图鉴");
    var p=new AtomicEffects(a);
    var moon=a.Op("gt",p.ActiveStat("moonsign","场上角色的月兆等级"),a.Const(0));
    var gain=Scale(a,p.NonExtraTotal("def"),.05,"防御力转化精通");
    var self=GiveStat(a,"前台无月兆 · 自身精通","em",a.Choose(moon,a.Const(0),gain));
    var active=GiveStat(a,"前台月兆角色 · 精通","em",a.Choose(moon,gain,a.Const(0)),0,"active");
    a.Chain(a.Entry("突破四","init"),self,active);
    AddTalent(pkg,"a4",a);
    var one=new SkillCanvas("月结晶强化与消耗");
    LumiVars(one);
    var stacks=one.Group("gain","增加强化层数");
    var reset=If(stacks,stacks.Op("not",InTime(stacks,LumiCap)),"原强化已到期",stacks.Set(LumiC1,0));
    var amount=stacks.Choose(Is(stacks,LumiC6),stacks.Const(18),stacks.Const(6),"六命取得十八层");
    Seq(stacks,reset,Steps(stacks,HaltStatus(stacks,LumiCap,600),stacks.Change(LumiC1,amount)));
    one.Wire(one.Entry("首次施放战技","change",variable:LumiRefill),one.Invoke("gain"));
    one.Wire(Watch(one,"harmony","触发月笼谐奏"),one.Invoke("gain"));
    foreach(bool react in new[]{true,false}){
      var ev=Watch(one,react?"beforeReaction":"beforeHit",react?"成员反应贡献":"实际命中时消耗层数");
      var direct=TypeIs(one,"directlunarcrystallize");
      var type=TypeIs(one,"lunarcrystallize");
      var activeNow=AllTrue(one,Is(one,LumiC1),InTime(one,LumiCap),react?type:one.Op("or",type,direct));
      var million=react?null:MillionMark(one,ev);
      var limit=react?one.Const(1):one.Choose(million,one.Const(5),one.Const(1));
      var scale=react?one.Const(.75):one.Choose(million,one.Const(1.5),one.Const(.75));
      var six=Is(one,LumiC6);
      var used=one.Op("min",one.Get(LumiC1),one.Choose(six,Scale(one,limit,2),limit),"本击消耗层数");
      var ratio=one.Choose(six,Scale(one,scale,1.5),scale);
      var flat=one.Op("multiply",one.Query("def"),one.Op("multiply",used,ratio));
      var boost=one.Cmd("skillHitFlat","按防御力与层数增加伤害",value:flat);
      var use=react?boost:Seq(one,If(one,direct,"直接月结晶",boost),one.Change(LumiC1,Scale(one,used,-1)));
      one.Chain(ev,one.Test(activeNow),use);
    }
    AddTalent(pkg,"c1",one);
    var two=new SkillCanvas("月笼谐奏与重锤强化");
    LumiVars(two);
    two.Chain(two.Entry("二命","init"),two.Set(LumiC2,1));
    var heavy=Watch(two,"beforeHit","百万吨重锤命中");
    two.Chain(heavy,two.Test(MillionMark(two,heavy)),two.Cmd("skillHitStat",LumiC2,fallback:1.5,configure:n=>n.Stat="cd"));
    var buff=GiveStat(two,"水岩角色暴击伤害","cd",two.Const(.4),480);
    two.Wire(RockOrWater(two),buff,"objects","objects");
    two.Wire(Watch(two,"harmony","触发月笼谐奏"),buff);
    AddTalent(pkg,"c2",two);
    var four=new SkillCanvas("月笼谐奏 · 提升防御力");
    four.Chain(Watch(four,"harmony","触发月笼谐奏"),GiveStat(four,"自身防御力","def%",four.Const(.25),300),
      GiveStat(four,"前台防御力","def%",four.Const(.25),300,"active"));
    AddTalent(pkg,"c4",four);
    var last=new SkillCanvas(LumiC6);
    LumiVars(last);
    BlueprintNode Raise(string tag)=>last.Cmd("skillElevation",ActorOps.Filters[tag],LumiC6+tag,.25,configure:n=>{n.Who="team";n.HitTag=tag;});
    last.Chain(last.Entry("六命","init"),last.Set(LumiC6,1),last.Test(FullMoon(last)),Raise("lunarcrystallize"),Raise("directlunarcrystallize"));
    AddTalent(pkg,"c6",last);
  }
  static void LumiParticles(SkillCanvas g,BlueprintNode hit){
    var energy=g.Cmd("skillParticle","露米 · 岩元素微粒","露米",3,configure:n=>{n.Element="geo";n.ICD=540;n.Hitlag=true;});
    FirstResponse(g,hit,Steps(g,g.Test(g.Op("not",Has(g,"露米 · 产球间隔"))),HaltStatus(g,"露米 · 产球间隔",540),energy));
  }
  void LumiHeavy(SkillCanvas g,bool ultimate){
    var h=Spell(1,ultimate?2:1,"geo",ultimate?5:4,0,ultimate?150:75,0,center:"primary") with{Scaling="def",IgnoreDefense=1};
    var hammer=ActionHit(g,ultimate?"露米 · 百万吨重锤":"露米 · 强效重锤",h,"directlunarcrystallize","月结晶",
      rate:TalentBy(g,1,ultimate?2:1,"战技倍率"),keepCallbacks:true);
    if(ultimate){StrikeNodes.Show(hammer,"payload");g.Data(g.Const(301,"百万吨重锤"),hammer,"payload");}
    LumiParticles(g,hammer);
    var echo=g.Cmd("skillHarmony","二命 · 月笼谐奏");
    Target(g,echo,"primary");g.Wire(RockOrWater(g),echo,"contributors","objects");
    g.Wire(hammer,If(g,AllTrue(g,Is(g,LumiC2),FullMoon(g)),"满辉时触发月笼谐奏",echo));
  }
  void LumiListener(SkillCanvas g){
    LumiVars(g);
    g.Observe("历览编录 · 层数",g.Choose(InTime(g,LumiCap),g.Get(LumiC1),g.Const(0)));
    foreach(var (label,key) in new[]{("历览编录 · 剩余帧",LumiCap),("露米 · 连按剩余帧",LumiCD)})
      g.Observe(label,g.Op("max",g.Query("status",key),g.Const(0)));
    var standard=g.Group("standard","露米连续锤击");
    BlueprintNode Strike(string title){
      var h=casts.Value[id]["skill"].Hits[0];
      var hit=ActionHit(standard,title,h,"skill","露米",rate:TalentBy(standard,1,0,"战技倍率"),keepCallbacks:true);
      LumiParticles(standard,hit);
      return hit;
    }
    // The last swing can finish after natural expiry. A redeployment,
    // including the burst pickup, explicitly invalidates the old swing.
    const string second="露米 · 待落第二锤";
    standard.Chain(Strike("露米 · 第一锤"),standard.Timer(21,"第二锤",Strike("露米 · 第二锤"),"owner",second));
    LumiHeavy(g.Group("heavy","强效重锤"),false);
    LumiHeavy(g.Group("ultimate","百万吨重锤"),true);
    var init=g.Entry("召唤或重新部署露米","change",variable:LumiSpawn);
    var super=Same(g,LumiStage,2);
    var final=Same(g,LumiStage,3);
    var start=g.Choose(super,g.Const(122),g.Choose(final,g.Const(211),g.Const(48)),"不同形态首次锤击");
    var pos=g.Get(LumiIndex);
    var near=NearCage(g);
    var next=g.Choose(AllTrue(g,near,super),g.Op("modulo",g.Op("add",pos,g.Const(1)),g.Const(3)),pos,"附近有月笼才切换序号");
    var interval=g.Choose(super,g.Choose(g.Op("eq",next,g.Const(0)),g.Const(78),g.Choose(g.Op("eq",next,g.Const(1)),g.Const(144),g.Const(99))),g.Const(330));
    var swing=If(g,AllTrue(g,super,near,Same(g,LumiIndex,2)),"当前重锤可用",g.Invoke("heavy"),g.Invoke("standard"));
    var time=Slot(g,Lumi,g.N("skillRetime","落锤后重新检查月笼与下次触发帧"));
    g.Data(interval,time,"duration");
    var pulse=Slot(g,Lumi,PulseTask(g,"按形态选择下一次锤击时点",122,122,32,ChainParts(g,swing,time,g.Write(LumiIndex,next))));
    pulse.Duration=1500;
    g.Data(start,pulse,"first");
    var area=EnemiesIn(g,"露米周围的敌人",10,"primary");
    var lower=g.Cmd("skillResist","岩元素抗性降低",LumiShred,value:g.Choose(FullMoon(g),g.Const(-.3),g.Const(-.15)),configure:n=>{n.Element="geo";n.Duration=90;n.Hitlag=true;});
    g.Wire(area,lower,"objects","objects");
    var aura=Slot(g,LumiShred,PulseTask(g,"每秒按当前所在位置降低岩抗",0,60,25,lower));
    var first=g.Choose(super,g.Choose(near,g.Const(2),g.Const(1)),g.Const(0));
    var launch=ChainParts(g,g.Write(LumiIndex,first),Status(g,LumiAlive,1500),If(g,Is(g,LumiA1),"突破一 · 降低岩抗",aura),
      If(g,final,"起手后再投喂四次",g.Timer(31,"百万吨重锤",g.Invoke("ultimate"),"independent")),pulse);
    // Skill input stops scheduling swings, but only a new deployment
    // or a burst pickup invalidates the already committed second hit.
    var clear=If(g,Is(g,LumiReset),"已收回或重新部署",g.Cmd("skillDropTask","撤回原露米的第二锤",second));
    g.Wire(init,ChainParts(g,clear,StopSample(g,Lumi),StopSample(g,LumiShred),If(g,Is(g,LumiStage),"新形态生效",launch)));
  }
  static BlueprintNode LumiMode(SkillCanvas g,BlueprintNode value,bool replace=true)=>Steps(g,g.Set(LumiReset,replace?1:0),g.Write(LumiStage,value),g.Add(LumiSpawn,1));
  static BlueprintNode LumiNormal(SkillCanvas g,StepData p){
    g.Resource(LumiFeed,999999);g.Resource(LumiFed,1,0,false,true);
    var feed=InTime(g,LumiCD);
    var cast=new TimingForm(44,13,new(){["attack"]=33,["skill"]=16,["burst"]=15,["dash"]=14,["jump"]=14,["swap"]=13,["walk"]=32});
    var m=FormMotion(g,feed,new(p.Length,p.Queue,p.Frames),cast,p.Speed);
    g.Data(feed,m,"normalAsSkill");
    if(p.Speed)g.Data(g.Op("not",feed),m,"speed");
    g.Chain(g.Entry("普攻接续投喂","begin"),g.Write(LumiFed,g.Choose(feed,g.Const(1),g.Const(0))),
      g.Test(Is(g,LumiFed)),g.Add(LumiFeed,1));
    return m;
  }
  void LumiSkill(SkillCanvas g,BlueprintNode motion){
    LumiVars(g);g.Resource(LumiTap,5);g.Resource(LumiFeed,999999);
    var recast=InTime(g,LumiCD);
    // 阶段结束后先封住 30 帧，再让实际冷却队列接管。
    g.Data(InTime(g,LumiPending),motion,"followup");
    g.Data(g.Query("status",LumiPending),motion,"followupCD");
    motion.Timing.Cancel["skill"]=44;
    g.Data(g.Choose(recast,g.Const(16),g.Const(44)),motion,"after_skill");
    g.Data(g.Const(0,"连按结束后才启动实际冷却"),motion,"cooldown");
    var first=Steps(g,g.Set(LumiTap,1),g.Add(LumiRefill,1),Status(g,LumiAlive,0),LumiMode(g,g.Const(0),false));
    var update=If(g,recast,"继续输入战技",g.Add(LumiTap,1),first);
    var cooldown=g.Group("startCD","启动战技冷却");
    cooldown.Chain(Status(cooldown,LumiPending,30),cooldown.Timer(30,"延迟起算战技冷却",cooldown.Cmd("skillUseCD","战技进入冷却","skill",1080),"independent"));
    var last=ChainParts(g,Status(g,LumiCD,0),LumiMode(g,g.Const(3)),g.Invoke("startCD"));
    var due=Seq(g,LumiMode(g,g.Const(2)),g.Invoke("startCD"));
    var wait=Steps(g,HaltStatus(g,LumiCD,48),g.Timer(48,"等待普攻或战技接续",due,"ownerCharacter",LumiCD));
    g.Wire(g.Entry("输入战技","begin"),g.Add(LumiFeed,1));
    var tap=g.Entry("战技和普攻共享连按计数","change",variable:LumiFeed);
    g.Wire(tap,ChainParts(g,g.Cmd("skillDropTask","撤销上次输入的等待",LumiCD),update,If(g,Same(g,LumiTap,5),"完成四次投喂",last,wait)));
  }
  static void LumiBurst(SkillCanvas g){
    LumiVars(g);g.Resource(LumiReturn,1,0,false,true);
    var keep=AllTrue(g,Has(g,LumiAlive),g.Op("not",Same(g,LumiStage,2)));
    g.Chain(g.Entry("记录当前形态并撤下露米","begin"),g.Write(LumiReturn,g.Choose(keep,g.Const(1),g.Const(0))),LumiMode(g,g.Const(0)));
    var back=g.Cue("return","重新部署露米",96,true,"summon","露米");
    LumiMode(back,back.Choose(Is(back,LumiReturn),back.Const(1),back.Const(2)));
  }
}
