namespace Rotation;

sealed partial class AtomicActors {
  const string Glow="寒辉",GlowUsed="本次消耗的寒辉",IcePoint="凝冰之刃",IcePointGate="凝冰之刃获取间隔",
    ShardActive="栗烈寒星存续",ShardFollow="追击冰晶间隔",ShardTravel="冰晶飞行帧",ShardA1="极星辉域 · 普攻转化",
    ShardC2="冰晶 · 前台精通",ShardC4="栗烈寒星延长三秒",ShardC6="投矛 · 队友星烁反应加成",
    ShardMastery="冰晶命中 · 精通",ShardUp="冰晶精通提高",ShardEnhanced="本次重击消耗凝冰之刃",ShardWait=BladeTimer;
  bool IceTraveler=>id is "aethercryo" or "luminecryo";
  static void ShardVars(SkillCanvas g){
    FlagInputs(g,ShardA1,ShardC2);
    g.Resource(Glow,8);g.Resource(IcePoint,3);g.Resource(ShardTravel,3600,9);
  }
  static BlueprintNode PolarShard(SkillCanvas g)=>g.Op("and",Has(g,"polestar"),Has(g,ShardActive),"极星辉域和栗烈寒星同时存在");
  static BlueprintNode MemberMark(SkillCanvas g,string name,int frames,string to){
    var cmd=g.Cmd("skillMemberMark","标记 · "+name,name,configure:n=>{n.Duration=frames;n.Hitlag=true;});
    Target(g,cmd,to);return cmd;
  }
  static BlueprintNode MarkOf(SkillCanvas g,BlueprintNode ev,string key,bool left=false,string who="source"){
    var p=Property(g,ev,left?"memberMarkLeft":"memberMark",who);
    p.Stat=key;p.Name=key+(left?"剩余帧":"生效");return p;
  }
  static BlueprintNode HasMemberMark(SkillCanvas g,BlueprintNode party,string key,bool left=false){
    var flag=g.N("summarize",key+" · 状态检查",n=>{n.Text="max";n.Key=left?"memberMarkLeft":"memberMark";n.Stat=key;});
    g.Wire(party,flag,"objects","objects");return g.Op("gt",flag,g.Const(0));
  }
  static void ShardTalents(J pkg){
    TalentFlags(pkg,("a1",ShardA1),("c4",ShardC4),("c6",ShardC6));
    var c1=new SkillCanvas("星烁反应伤害 · 恢复能量");
    var ev=Watch(c1,"damage","自身星烁反应伤害");
    const string gate="星烁反应回能间隔";
    c1.Chain(ev,c1.Test(AllTrue(c1,Property(c1,ev,"isSelf","source"),TypeIs(c1,"stellar"),c1.Op("not",Has(c1,gate)))),
      HaltStatus(c1,gate,30),c1.Cmd("skillEnergy","恢复五点元素能量",gate,5));
    AddTalent(pkg,"c1",c1);

    var g=new SkillCanvas(ShardC2);g.Resource(ShardC2,1);
    var effects=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      var slot=RoyalMember(g,i);
      var value=g.Choose(HasMemberMark(g,slot,ShardUp),g.Const(120),g.Const(60),"星烁反应后精通翻倍");
      var stat=GiveStat(g,ShardMastery+" · 队员 "+i,"em",g.Choose(HasMemberMark(g,slot,ShardMastery,true),value,g.Const(0)));
      g.Wire(slot,stat,"objects","objects");effects.Add(stat);
    }
    g.Chain(g.Entry("二命 · 开启冰晶精通","init"),g.Set(ShardC2,1),ChainParts(g,[..effects]));
    foreach(bool dmg in new[]{false,true}){
      var signal=Watch(g,dmg?"damage":"reaction",dmg?"造成星烁反应伤害":"触发星烁反应");
      var star=dmg?TypeIs(g,"stellar"):g.Op("or",g.N("eventKey","星超导",n=>n.Key="stellarconduct"),g.N("eventKey","星扩散",n=>n.Key="stellarswirl"));
      var boost=MemberMark(g,ShardUp,300,"source");
      if(dmg)g.Data(MarkOf(g,signal,ShardMastery,true),boost,"duration");
      g.Chain(signal,g.Test(g.Op("and",star,MarkOf(g,signal,ShardMastery)),"队员持有冰晶精通"),boost);
    }
    AddTalent(pkg,"c2",g);
  }
  static void ShardStory(SkillCanvas g,BlueprintNode setup,BlueprintNode moon){
    var bonus=g.Op("min",Scale(g,g.Query("atk"),.000035,"每 100 攻击力提高 0.35%"),g.Const(.07),"最高提高 7%");
    g.Chain(setup,g.Cmd("skillEnable","开启星超导","stellarconduct"),g.Cmd("skillEnable","开启星扩散","stellarswirl"),
      g.Cmd("skillBaseBonus","全队星烁反应基础伤害","星烁反应增伤",value:bonus,configure:n=>{n.Who="team";n.HitTag="stellar";}));
    g.Resource(IcePoint,3);
    var trigger=Watch(g,"damage","队伍造成星烁反应伤害");
    g.Chain(trigger,g.Test(AllTrue(g,moon,TypeIs(g,"stellar"),g.Op("lt",g.Get(IcePoint),g.Const(3)),g.Op("not",InTime(g,IcePointGate))),"凝冰之刃获取间隔已过"),
      HaltStatus(g,IcePointGate,120),g.Add(IcePoint,1));
  }
  void Journey(J pkg){
    var g=new SkillCanvas("旅行者 · 任务与常驻效果");
    BlueprintNode Toggle(string name,string key){
      var fallback=Expose(g,name+"（1 开，0 关）",1);
      var value=g.Choose(g.Op("gt",g.Query("hasStartArg",key,name+"已配置"),g.Const(0)),g.Query("startArg",key,name),fallback,"角色参数优先");
      return g.Op("eq",value,g.Const(1),name);
    }
    var baseStory=Toggle("基础剧情奖励","base_atk_buff");var training=Toggle("丝柯克剧情奖励","skirk_story_buff");
    var moon=Toggle("真月剧情奖励","true_moon_story_buff");
    BlueprintNode Stat(BlueprintNode flag,string title,string field,double v)=>
      GiveStat(g,title,field,g.Choose(flag,g.Const(v),g.Const(0)));
    var stats=ChainParts(g,Stat(baseStory,"基础攻击奖励","base_atk",3),Stat(training,"基础攻击修炼","base_atk",7),
      Stat(training,"基础生命修炼","base_hp",50),Stat(training,"修炼 · 元素精通","em",15),
      Stat(moon,"真月 · 暴击率","cr",.1),Stat(moon,"真月 · 防御力","def%",.2),Stat(moon,"真月 · 元素充能效率","er",.2),
      Stat(moon,"真月 · 元素精通","em",60),Stat(moon,"真月 · 生命值","hp%",.2),Stat(moon,"真月 · 攻击力","atk%",.2),
      Stat(moon,"真月 · 暴击伤害","cd",.2));
    var init=g.Entry("读取剧情奖励","init");
    if(IceTraveler){
      var both=g.N("skillSequence","初始化剧情属性和星烁反应");
      g.Wire(init,both);g.Wire(both,stats,"in","first");ShardStory(g,both,moon);
    }else if(id is "aetherhydro" or "luminehydro")g.Chain(init,g.Cmd("skillEnable","拥有始基力","arkhe"),stats);
    else g.Wire(init,FlameTraveler?Seq(g,stats,FlameThrone(g)):stats);
    if(!IceTraveler)JourneyEarn(g,moon);
    AddTalent(pkg,"innate",g);
  }
  BlueprintNode ShardAttack(SkillCanvas g,int delay){
    var data=casts.Value[id]["skill"].Hits[1] with{At=0,Delay=delay+9,Snapshot=delay,Travel=false};
    var hit=ActionHit(g,"冰晶",data,"skill","冰晶",flightFrames:g.Get(ShardTravel),rate:TalentBy(g,1,0,"冰晶倍率"),keepCallbacks:true);
    g.Wire(hit,Steps(g,g.Add(Glow,1),If(g,Is(g,ShardC2),"二命 · 增加命中时前台精通",MemberMark(g,ShardMastery,300,"active"))),"in","contact");
    return hit;
  }
  void ShardSkill(SkillCanvas root,CastData p){
    ShardVars(root);root.Resource(ShardC4,1);
    var g=root.Cue("mist","冰雾剑与栗烈寒星",0,true,"star","栗烈寒星");
    var strike=ActionHit(g,Title(1),p.Hits[0],"skill","冰雾");
    FirstResponse(g,strike,g.Cmd("skillParticle","命中产生微粒","冰雾产球",3,configure:n=>{n.Element="cryo";n.ICD=18;n.Hitlag=true;}));
    var span=HaltStatus(g,ShardActive,739);
    g.Data(g.Choose(Is(g,ShardC4),g.Const(919),g.Const(739),"四命 · 延长三秒"),span,"duration");
    var fire=Steps(g,ShardAttack(g,0),ShardAttack(g,13));
    var emit=If(g,g.Op("and",Has(g,ShardActive),g.Op("not",Has(g,"polestar"))),"非极星辉域发射两枚冰晶",fire);
    var timer=PulseTask(g,"栗烈寒星 · 周期追击",178,176,5,emit,true);
    var travel=Param(g,"travel","冰晶飞行帧","从发射到命中，默认 9 帧。",9);
    g.Chain(g.Write(ShardTravel,travel),strike,span,timer);
  }
  static void RadianceHit(SkillCanvas g,BlueprintNode hit){
    StrikeNodes.Show(hit,"reaction");
    var kind=Part(g,"skillReaction","按命中请求时的辉域转化");
    g.Data(g.Query("radiance"),kind,"reaction");
    g.Wire(kind,hit,"reaction","setting");
  }
  void ShardBurst(SkillCanvas root,CastData p){
    root.Resource(Glow,8);root.Resource(GlowUsed,8);root.Resource(ShardC6,1);
    var g=root.Cue("ice","投矛 · 按辉域和寒辉层数结算",36,true,"star","投矛");
    var field=g.Query("radiance");
    BlueprintNode Row(int i,string title)=>g.Choose(g.Op("eq",field,g.Const(1)),Ratio(g,2,i+2,"星超导"+title),
      g.Choose(g.Op("eq",field,g.Const(2)),Ratio(g,2,i+4,"星扩散"+title),Ratio(g,2,i,"投矛"+title)),"辉域决定"+title);
    var rate=g.Op("add",Row(0,"基础倍率"),g.Op("multiply",g.Get(GlowUsed),Row(1,"每层寒辉倍率")),"总倍率");
    var full=g.Op("ge",g.Get(GlowUsed),g.Const(8),"寒辉满层");
    var travel=Param(g,"travel","投矛飞行帧","第一击命中延迟",6);
    var queue=new List<BlueprintNode>{g.Write(GlowUsed,g.Get(Glow))};
    foreach(int delay in new[]{0,33,38,35,42}){
      var hit=ActionHit(g,"投矛",p.Hits[0],"burst","投矛",flightFrames:g.Op("add",travel,g.Const(delay)),rate:rate);
      RadianceHit(g,hit);
      queue.Add(delay is 35 or 42?If(g,full,"满层追加投矛",hit):hit);
    }
    var share=g.Cmd("skillReact","消耗寒辉后强化队友星烁反应",ShardC6,value:Scale(g,g.Get(GlowUsed),.05),configure:n=>{
      n.Duration=900;n.Hitlag=true;n.HitTag="stellar";
    });
    Target(g,share,"others");
    ChainParts(g,[..queue,If(g,Is(g,ShardC6),"六命 · 提高队友星烁反应伤害",share),g.Set(Glow,0)]);
  }
  static void ShardCharge(SkillCanvas root,StepData step){
    ShardVars(root);root.Resource(ShardEnhanced,1,0,false,true);
    var g=root.Cue("points","真月 · 消耗三层凝冰之刃",0,false,"charged","重击 · 发射");
    root.Observe(Glow,root.Get(Glow));root.Observe(IcePoint,root.Get(IcePoint));
    root.Observe(ShardWait,root.Query("status",ShardWait));
    var ready=g.Op("and",g.Op("ge",g.Get(IcePoint),g.Const(3)),g.Op("not",InTime(g,ShardWait)),"已积攒三层且重击就绪");
    If(g,ready,"转为强化重击",Steps(g,g.Set(IcePoint,0),g.Add(Glow,2),g.Set(ShardEnhanced,1),
      HaltStatus(g,ShardWait,900+step.Hits[0].Delay)));
  }
  BlueprintNode ShardMelee(SkillCanvas g,BlueprintNode normal,HitData h,string tag){
    void Follow(BlueprintNode source){
      var ok=g.Op("and",PolarShard(g),g.Op("not",Has(g,ShardFollow)),"极星辉域下每 12 帧一次");
      g.Respond(source,"contact",If(g,ok,"近战命中追击冰晶",Steps(g,HaltStatus(g,ShardFollow,12),ShardAttack(g,3))));
    }
    Follow(normal);
    if(tag!="charge")return normal;
    var empowered=h with{Element="cryo",NoInfusion=true,ICD="pair",IcdTag="TravelerEnhancedCA",IcdGroup="Default",
      Width=3.2,Y=1,Factor=.05,Halt=3,Defense=true};
    var talent=g.N("talent","重击倍率",n=>n.Table=[..h.Rate]);
    var ice=ActionHit(g,"重击 · 冰凝",empowered,tag,"强化重击",rate:g.Op("add",talent,g.Const(1.4),"凝冰之刃强化"));
    RadianceHit(g,ice);Follow(ice);
    return If(g,Is(g,ShardEnhanced),"凝冰之刃强化重击",ice,normal);
  }
  static BlueprintNode ShardConvert(SkillCanvas g,BlueprintNode damage,BlueprintNode rate){
    var active=g.Op("and",Is(g,ShardA1),PolarShard(g),"突破一 · 冰伤转化");
    var cryo=g.Const(Array.IndexOf(SkillImpact.Elements,"cryo"),"冰");
    var physical=g.Const(Array.IndexOf(SkillImpact.Elements,"physical"),"物理");
    g.Data(g.Choose(active,cryo,physical,"伤害元素"),damage,"element");
    g.Data(active,damage,"ignoreInfusion");
    return g.Choose(active,g.Op("add",rate,g.Const(.8),"倍率额外提高 80%"),rate);
  }
}
