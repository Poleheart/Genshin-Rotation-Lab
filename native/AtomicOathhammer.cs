namespace Rotation;

sealed partial class AtomicActors {
  const int BellTag=207,ChimeTag=208;
  const string ChimeColor="狩灾誓锤 · 转化元素",ChimeOpen="咚锵锵 · 接续时限",ChimeCast="本次施放裁魔之惩",ChimeLock="首次扩散判定间隔";
  void Chime(SkillCanvas root,BlueprintNode motion,CastData p){
    root.Resource(BellTier,8);root.Resource(BellRally,1).Real=true;
    root.Resource(ChimeColor,4);root.Resource(ChimeCast,1);
    var ready=Has(root,ChimeOpen);
    root.Data(ready,motion,"followup");root.Data(ready,motion,"keepCooldown");
    root.Chain(root.Entry("战技起手确认是否接续","preSkill"),root.Write(ChimeCast,root.Choose(ready,root.Const(1),root.Const(0))));
    var mode=Is(root,ChimeCast);
    motion.Timing.LiveCancel=true;
    root.Data(root.Choose(mode,root.Const(82),root.Const(p.Length)),motion,"length");
    root.Data(root.Choose(mode,root.Const(65),root.Const(p.Queue)),motion,"queue");
    Dictionary<string,int> next=new(){["attack"]=65,["charge"]=76,["skill"]=69,["burst"]=67,["dash"]=67,["jump"]=66,["swap"]=65};
    foreach(string key in next.Keys)motion.Timing.Cancel.TryAdd(key,p.Length);
    foreach(var (key,basic) in motion.Timing.Cancel){
      var opening=key=="skill"?root.Choose(ready,root.Const(28),root.Const(basic),"扩散后提前衔接"):root.Const(basic);
      root.Data(root.Choose(mode,root.Const(next.GetValueOrDefault(key,82)),opening,"裁魔之惩或猎魔之音"),motion,"after_"+key);
    }
    var ev=Watch(root,"reaction","猎魔之音触发扩散");
    var match=root.Op("eq",FieldNumber(root,ev,"attackPayload","触发反应的攻击标记"),root.Const(ChimeTag));
    var guard=AllTrue(root,OwnSource(root,ev),Property(root,ev,"isEnemy"),match,root.Op("not",Has(root,ChimeLock)));
    var swirl=root.N("eventKey","扩散",n=>n.Key="swirl");
    var star=root.N("eventKey","星扩散",n=>n.Key="stellarswirl");
    var elements=new[]{"cryo","electro","hydro","pyro"};
    var g=root.Cue("hammer","猎魔之音或裁魔之惩",0,false,"attacks","狩灾誓锤");
    var openingHit=ActionHit(g,Title(1),p.Hits[0],"skill","猎魔之音");
    SpellParticle(g,openingHit,0,"anemo");
    StrikeNodes.Show(openingHit,"payload");
    g.Data(g.Const(ChimeTag,"首次战技标记"),openingHit,"payload");
    var rally=OathhammerContact(g);
    var props=new AtomicEffects(root);
    BlueprintNode choose=null,launch=null;
    for(int i=0;i<elements.Length;i++){
      string el=elements[i];
      var check=root.Op("and",swirl,props.MatchElement(ev,"reactedElement",el));
      if(el=="cryo")check=root.Op("or",check,star,"星扩散转化为冰元素");
      var accept=Steps(root,Status(root,ChimeLock,12),root.Set(ChimeColor,i+1),HaltStatus(root,ChimeOpen,364));
      choose=If(root,check,ActorOps.AuraName(el)+"元素转化",accept,choose);
      var strike=OathhammerAttack(g,el,rally,true);
      launch=If(g,g.Op("eq",g.Get(ChimeColor),g.Const(i+1)),ActorOps.AuraName(el)+"元素誓锤",strike,launch);
    }
    root.Chain(ev,root.Test(guard,"首次扩散并且命中敌人"),choose);
    var second=Steps(g,Status(g,ChimeOpen,0),launch);
    If(g,Is(g,ChimeCast),"二段战技",second,Steps(g,g.Set(ChimeColor,0),openingHit));
  }
  const string BellTier="猎钟 · 攻击力档位",BellWindow="猎钟持续",BellGate="诱巫饵铃 · 追惩间隔",
    BellReturn="裁断追惩 · 一命返能间隔",BellBounce="狩灾誓锤 · 弹射间隔",BellRally="狩灾誓锤 · 队友伤害加成";
  void Oathhammer(J pkg){
    var g=new SkillCanvas("裁断追惩 · 诱巫饵铃触发扩散");
    g.Resource(BellTier,8);g.Resource(BellRally,1).Real=true;
    var ev=Watch(g,"reaction","扩散或星扩散");
    var tag=g.Op("eq",FieldNumber(g,ev,"attackPayload","触发反应的攻击标记"),g.Const(BellTag,"诱巫饵铃标记"));
    var allow=AllTrue(g,OwnSource(g,ev),tag,g.Op("not",Has(g,BellGate)));
    var swirl=g.N("eventKey","扩散",n=>n.Key="swirl");
    var star=g.N("eventKey","星扩散",n=>n.Key="stellarswirl");
    var effects=new AtomicEffects(g);
    var rally=OathhammerContact(g);
    BlueprintNode branch=null;
    foreach(var el in new[]{"cryo","electro","hydro","pyro"}){
      var test=g.Op("and",swirl,effects.MatchElement(ev,"reactedElement",el));
      if(el=="cryo")test=g.Op("or",test,star,"星扩散视为冰元素");
      var wait=g.Timer(45,"扩散后 45 帧落锤",OathhammerAttack(g,el,rally),"independent");
      branch=If(g,test,ActorOps.AuraName(el)+"元素",Steps(g,Status(g,BellGate,72),wait),branch);
    }
    g.Chain(ev,g.Test(allow,"自身诱巫饵铃的扩散，间隔 1.2 秒"),branch);
    AddTalent(pkg,"a1",g);
    RallyBonuses(pkg);
  }
  BlueprintNode OathhammerAttack(SkillCanvas g,string element,BlueprintNode rally,bool skill=false){
    var src=casts.Value[id]["burst"].Hits[1] with{Element=element,At=0,Kind="blunt",Units=0,Rate=[],Center="target",Width=2.3,Poise=20};
    var tag=skill?"skill":"burst";
    var hammer=skill?ActionHit(g,"咚锵锵·裁魔之惩",src with{Snapshot=30,Delay=30,Width=2.5,Y=1.5,Center="owner",Poise=75,Factor=.01,Halt=3,Defense=true,Units=1},
      tag,"裁魔之惩",rate:TalentBy(g,1,0,"元素转化伤害倍率")):
      ActionHit(g,"狩灾誓锤（裁断追惩）",src,tag,"狩灾誓锤",rate:g.Const(1.5,"攻击力的 150%"));
    var panel=Part(g,"skillCaptureStats","狩灾誓锤 · 保存首个命中目标结算时的面板");
    g.Wire(hammer,panel,"hit","hit");
    var bounce=ActionHit(g,"狩灾誓锤 · 弹射",src with{Center="current",Delay=63,Width=1.5,Poise=15},tag,"四命 · 弹射",
      stored:panel,rate:g.Const(.8,"攻击力的 80%"));
    // Native target acquisition compares centres. The subsequent impact uses hitboxes.
    var near=EnemiesIn(g,"首个命中目标周围 8 米 · 按中心距离",8,"current");
    var other=g.N("combineSet","排除首个目标",n=>n.Text="except");
    g.Wire(near,other,"left","objects");g.Wire(Members(g,"current"),other,"right","objects");
    var roll=RandomPick(g,other,"另选一名敌人，否则弹回原目标",bounce,bounce);
    var ricochet=If(g,g.Op("and",ConsAt(g,4),g.Op("not",Has(g,BellBounce))),"四命 · 六帧内至多一次",
      Steps(g,Status(g,BellBounce,6),panel,roll));
    var gain=If(g,AllTrue(g,ConsAt(g,2),Has(g,BellWindow)),"二命 · 命中时提升攻击力",g.Add(BellTier,1));
    g.Respond(hammer,"contact",Seq(g,rally,skill?Seq(g,gain,ricochet):Seq(g,ricochet,gain)));
    g.Respond(bounce,"contact",Seq(g,rally,gain));
    return hammer;
  }
  // All four elements and both hits refresh the same set of team bonuses.
  static BlueprintNode OathhammerContact(SkillCanvas g){
    var refund=If(g,g.Op("and",ConsAt(g,1),g.Op("not",Has(g,BellReturn))),"一命 · 每 1.8 秒至多一次",
      Steps(g,Status(g,BellReturn,108),g.Cmd("skillEnergy","恢复 2 点元素能量","裁断追惩",2)));
    var excess=g.Op("max",g.Const(0),g.Op("subtract",new AtomicEffects(g).NonExtraTotal("atk"),g.Const(2000)),"攻击力超过 2000 的部分");
    var amount=g.Op("min",g.Const(.5),Scale(g,excess,.00025),"队友伤害提升至多 50%");
    var rally=If(g,HasAsc(g,4),"突破四阶 · 激励其他队员",Steps(g,g.Write(BellRally,amount),MemberMark(g,BellRally,300,"others")));
    return Seq(g,rally,refund);
  }
  static void RallyBonuses(J pkg){
    var hex=new SkillCanvas("魔导秘仪 · 反应与扩散");
    // Both the recast and the passive refresh one rally. Read the attacker
    // at application time so each recipient keeps their own hitlag clock.
    hex.Resource(BellRally,1).Real=true;
    var others=Members(hex,"others");
    var valueNow=hex.Choose(HasMemberMark(hex,Members(hex,"source"),BellRally),hex.Get(BellRally),hex.Const(0),"攻击者受到激励");
    List<BlueprintNode> boosts=[];
    foreach(string tag in new[]{"normal","charge","skill","hold","plunge","burst"}){
      var buff=AttackBuff(hex,BellRally+" · "+tag,"dmg%",tag,valueNow);
      hex.Wire(others,buff,"objects","objects");boosts.Add(buff);
    }
    hex.Wire(hex.Entry("登记其他队员的激励效果","init"),ChainParts(hex,[..boosts]));
    var rx=Watch(hex,"reaction","受激励的魔导角色触发反应");
    var enabled=hex.Op("ge",new AtomicEffects(hex).Team("sum","hexerei","魔导角色人数"),hex.Const(2));
    var allowed=AllTrue(hex,enabled,new AtomicEffects(hex).Actor("hexerei"),Property(hex,rx,"isEnemy"),Property(hex,rx,"hexerei","source"),MarkOf(hex,rx,BellRally));
    var other=GiveStat(hex,"魔导秘仪 · 扩散角色的攻击力提升","atk%",hex.Const(.3),300);
    Target(hex,other,"source");
    hex.Chain(rx,hex.Test(allowed),GiveStat(hex,"魔导秘仪 · 自身攻击力提升","atk%",hex.Const(.6),300),
      hex.Test(hex.N("eventKey","扩散",n=>n.Key="swirl")),other);
    AddTalent(pkg,"a4",hex);

    const string window="六命 · 加攻期间",clock="六命 · 检查前台",front="六命 · 受激励的场上队员";
    var g=new SkillCanvas(window);
    var ev=Watch(g,"reaction","受激励的队员触发反应");
    var apply=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      var slot=RoyalMember(g,i);
      var value=g.Choose(HasMemberMark(g,slot,front),g.Const(350),g.Const(0),"上一次检查时位于前台");
      var stat=GiveStat(g,front+" · 队员 "+i,"atk",value);
      g.Wire(slot,stat,"objects","objects");apply.Add(stat);
    }
    g.Wire(g.Entry("登记队友的攻击力修正","init"),ChainParts(g,[..apply]));
    var stop=Slot(g,clock,g.N("skillStopCycle","加攻结束后停止检查"));
    var mark=MemberMark(g,front,31,"active");mark.Hitlag=false;
    var select=If(g,HasMemberMark(g,Members(g,"active"),BellRally),"当前角色仍受到激励",mark);
    var refresh=Steps(g,MemberMark(g,front,0,"team"),If(g,Has(g,window),"加攻仍生效",select,stop));
    var repeat=Slot(g,clock,PulseTask(g,"每 30 帧重新选择场上队员",0,30,120,refresh));
    g.Chain(ev,g.Test(AllTrue(g,Property(g,ev,"isEnemy"),MarkOf(g,ev,BellRally)),"队友仍受到激励"),
      GiveStat(g,"六命 · 自身攻击力提高 350 点","atk",g.Const(350),330),HaltStatus(g,window,330),repeat);
    AddTalent(pkg,"c6",g);
  }
}
