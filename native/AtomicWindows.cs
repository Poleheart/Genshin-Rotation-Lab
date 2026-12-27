namespace Rotation;

// Combine public samples, counters and per-hit callbacks. A trigger can open
// a window without spending the first charge on the hit that opened it.
sealed partial class AtomicEffects {
  BlueprintNode OtherBranch(BlueprintNode branch,BlueprintNode test,string name){
    var next=g.N("equipBranch",name);
    g.Wire(branch,next,"in","else");g.Data(test,next,"test");return next;
  }
  BlueprintNode ElementHit(string el)=>g.N("eventElement",ActorOps.AuraName(el)+"命中",n=>n.Element=el);
  BlueprintNode NonPhysical()=>Op("not",ElementHit("physical"),null,"非物理伤害");
  BlueprintNode PositiveDamage()=>Op("gt",Event("field.amount"),g.Const(0),"实际造成伤害");
  internal void Widsith(){
    const string cd="登场间隔";
    var roll=g.N("draw","随机演奏一首乐曲",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=2;});
    g.Chain(Own("swapIn",true,Ready(cd)),TimerStatus(cd,1800),roll);
    var em=Test(roll,Op("eq",roll,g.Const(0),"间奏曲"),"间奏曲");
    Timed(em,"间奏曲 · 元素精通",600,ModSignature.Panel,"em",AsAmount(Flat(240,60,"元素精通")));
    var damage=OtherBranch(em,Op("eq",roll,g.Const(1),"咏叹调"),"咏叹调");
    g.Wire(damage,GrantElements("咏叹调 · 元素伤害",600,Refined(48,12,"全元素伤害加成")));
    var attack=Definition(ModSignature.Panel,"atk%",Refined(60,15,"攻击力加成"),null,false);
    g.Wire(damage,Grant("宣叙调 · 攻击力",600,1,("攻击力提升",attack)),"in","else");
    g.Observe("本次乐曲",roll);
  }
  internal void LeafWindow(bool bow){
    const string cd="强化间隔",window="攻击强化",left="剩余次数";
    g.Resource(left,256,0,false);
    var usable=bow?Tag("charge"):Tag("normal","skill","hold");
    var hit=Own("beforeHit",!bow,usable);
    var condition=bow?Ready(cd):All(Ready(cd),All(NonPhysical(),Tag("normal")));
    var grant=Test(hit,condition,"开启强化 · 本次不消耗");
    g.Chain(grant,TimerStatus(cd,720),TimerStatus(window,bow?600:720),g.Write(left,Number(bow?12:28,"生效次数")));
    var available=All(ActiveStatus(window),Op("gt",g.Get(left),g.Const(0),"尚有可用次数"));
    var consume=OtherBranch(grant,available,"命中一个目标消耗一次");
    var scaled=Op("multiply",Actor("em"),Refined(bow?160:120,bow?40:30,"精通转化倍率"),"按当前精通计算");
    g.Chain(consume,g.Cmd("skillHitFlat","追加基础伤害",value:scaled),g.Add(left,-1));
    g.Observe("强化可用次数",When(available,g.Get(left),g.Const(0),"剩余次数"));
  }
  internal void Pike(bool sword){
    const string active="追加伤害窗口";
    var start=Own(sword?"burst":"particle",true);
    var enable=TimerStatus(active,sword?720:300);g.Wire(start,enable);
    if(sword){
      Define(ModSignature.Panel,"cr",Refined(4,1,"暴击率"));
      WithMovement(enable,"破空之势",720,"atkspd%",Percent(10,"攻击速度"),Percent(10,"移动速度"));
    }
    var trigger=Own("damage",false,All(ActiveStatus(active),All(PositiveDamage(),Tag("normal","charge"))));
    g.Wire(trigger,FollowUp(sword?"破空之势":"注能之针","weapon",Flat(.2,.05,"攻击力倍率"),null,"victim",1));
  }
  internal void WindBlade(bool spear){
    if(spear){
      Define(ModSignature.Panel,"cr",Refined(8,2,"暴击率"));
      Panel("atkspd%",12);
    }
    var eligible=All(Tag("normal","charge"),Ready("追击间隔"));
    var roll=Chance(Own("damage",true,eligible),Percent(50,"触发概率"),true);
    if(spear){
      g.Wire(StartProc(roll,120),FollowUp("真空刃 · 天空之脊","weapon",Flat(.4,.15,"攻击力倍率"),null,"target",.1,.1));
      return;
    }
    var loop=g.N("skillRepeat","同帧排定旋风的每一击",n=>n.Num=9);
    g.Data(Number(9,"命中次数"),loop,"count");
    var index=Op("subtract",loop,g.Const(1),"间隔次数");
    var offset=Op("multiply",index,Number(30,"每击间隔帧"),"本击偏移");
    var delay=Op("add",offset,Number(1,"首击延迟帧"),"命中延迟");
    g.Wire(StartProc(roll,840,-60),loop);
    var blow=FollowUp("苍翠之风","weapon",Flat(.4,.1,"每击攻击力倍率"),null,"target",3,flightDelay:delay);
    g.Wire(loop,blow,"in","each");
  }
  internal void Narzissenkreuz(){
    var free=Op("not",Actor("hasArkhe"),null,"角色没有始基力");
    var able=All(free,All(Ready("追击间隔"),Tag("normal","charge","plunge")));
    var wait=HolderClock("原始能量迸发延迟",6);
    g.Wire(StartProc(Own("damage",true,able),720),wait);
    var param=WeaponArg("arkhe",1,"始基力设置（芒 0，荒 1）");
    var ousia=Op("gt",param,g.Const(0),"武器切为荒性");
    BlueprintNode Polarity(string key,string name)=>g.N("menuValue",name,n=>MenuCatalog.Configure(n,"skillDamage/arkhe",key));
    var polarity=When(ousia,Polarity("ousia","荒性"),Polarity("pneuma","芒性"),"本次迸发的始基力");
    g.Wire(wait,FollowUp("原始能量迸发","weapon",Flat(1.6,.4,"攻击力倍率"),null,"target",3,delay:0,arkhe:polarity),"in","pulse");
  }
  internal void Parasol(){
    const string mark="toukaboushigure-cursed-parasol",cd="咒印间隔";
    var cursed=Property(true,"gameStatus","目标受到纸伞作祟",mark);
    Attack("dmg%",16,4,cursed);
    var apply=g.Cmd("skillMarkEnemy","纸伞作祟",mark,configure:n=>{n.Duration=600;n.Hitlag=true;});
    g.Wire(g.N("objects","本次命中目标",n=>n.Text="target"),apply,"objects","objects");
    g.Chain(Own("damage",false,Ready(cd)),TimerStatus(cd,900),apply);
    g.Wire(Test(Listen("defeat"),cursed,"标记目标被击败"),TimerStatus(cd,0));
  }
  BlueprintNode Traveler()=>Any(AtomicGrowth.ActorIds.Where(k=>k.StartsWith("aether")||k.StartsWith("lumine"))
    .Select(k=>Actor("characterKey",k)));
  internal BlueprintNode WeaponArg(string key,double fallback,string name)=>
    When(Actor("hasWeaponParam",key),Actor("weaponParam",key),Number(fallback,name),"配装参数优先 · "+key);
  internal void ConsoleGear(bool bow){
    var user=bow?Actor("characterKey","aloy"):Traveler();
    var allowed=Op("eq",WeaponArg("passive",1,"平台特效可用（0 关、1 开）"),g.Const(1),"平台允许特效");
    Define(ModSignature.Panel,"atk",AsAmount(Number(66,bow?"埃洛伊攻击力":"旅行者攻击力")),All(user,allowed));
    if(bow){
      var cryo=Own("damage",true,All(allowed,All(PositiveDamage(),ElementHit("cryo"))));
      RefreshLayers("冰元素伤害叠层",2,360,cryo,count=>AsPercent(Op("multiply",count,Percent(10,"每层增伤"),"总增伤")),
        "dmg%",ModSignature.Attack,Tag("normal","charge"));
    }else{
      var ready=Own("damage",true,All(allowed,All(Ready("追击间隔"),Tag("normal","charge"))));
      var draw=g.N("draw","触发概率采样",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
      g.Wire(ready,draw);
      var target=Op("subtract",g.Const(1),Percent(50,"触发概率"),"不触发的概率");
      var rolled=Test(draw,All(Op("ge",draw,target,"抽样通过"),PositiveDamage()),"产生额外伤害");
      g.Wire(StartProc(rolled,600),FollowUp("降临之剑","weapon",Number(2,"攻击力倍率"),null,"target",1.5));
    }
  }
  internal void Starcaller(){
    const string cd="护盾触发间隔",window="望星";
    AfterTeamReady();bind.Who="team";
    g.Chain(Own("shield",true,Ready(cd)),TimerStatus(cd,840),TimerStatus(window,900));
    var front=FromEvent("isActive","接收者在场",Event("effectTarget"),"value");
    Define(ModSignature.Attack,"dmg%",Refined(28,7,"前台伤害提升"),All(ActiveStatus(window),front),true);
  }
  BlueprintNode Flag(BlueprintNode active,string label)=>When(active,g.Const(1),g.Const(0),label);
  internal void Emblem(bool bow){
    const string first="命中印记",second="施放印记";
    var normal=bow?All(Tag("normal"),PositiveDamage()):All(Tag("normal","charge"),NonPhysical());
    g.Wire(Own("damage",false,normal),TimerStatus(first,300));
    g.Wire(Own(bow?"skill":"burst",true),TimerStatus(second,600));
    var cap=Actor("maxEnergy");
    var low=Op("lt",Actor("energy"),cap,"能量未满");
    if(!bow)low=Op("or",low,Op("eq",cap,g.Const(0),"不使用能量"),"能量条件生效");
    var extra=Op("add",Flag(ActiveStatus(first),"命中一层"),Flag(ActiveStatus(second),"施放一层"),"临时印记");
    var sum=Op("add",extra,Flag(low,"能量一层"),"当前印记层数");
    var value=Op("multiply",sum,Refined(bow?12:8,bow?3:2,"每层加成"),"普通层数加成");
    var full=Op("ge",sum,g.Const(3),"集齐三层");
    var bonus=AsPercent(When(full,Refined(bow?40:28,bow?10:7,"三层时合计"),value,"印记加成"));
    if(bow){
      Define(ModSignature.Attack,"atk%",Refined(20,5,"攻击力加成"));
      Define(ModSignature.Attack,"dmg%",bonus,Tag("normal"),true);
    }else{
      AllElements(Refined(12,3,"基础全元素伤害加成"));
      var el=Actor("element");
      foreach(string k in SkillImpact.Elements.Take(7))
        Define(ModSignature.Panel,k+"%",bonus,MatchId(el,k),true);
    }
    g.Observe("当前层数",sum);
  }
}
static partial class AtomicCatalog {
  static void WindowWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=false,bool partial=false)=>
      add(new("weapon",id,scope,partial,[new(scope,0,build,mount)]));
    Weapon("thewidsith","登场时抽取一首乐曲，元素精通、全元素伤害或攻击力三选一",a=>a.Widsith());
    add(new("weapon","hunterspath","元素伤害加成，重击命中后按精通强化后续重击，逐目标扣次",false,[
      new("全元素伤害",0,a=>a.AllElements(a.Refined(12,3,"基础全元素伤害加成"))),
      new("无休止的狩猎",0,a=>a.LeafWindow(true),false)
    ]));
    add(new("weapon","lightoffoliarincision","暴击率，元素普通攻击命中后按精通强化普攻与战技，逐目标扣次",false,[
      new("暴击率提升",0,a=>a.Define(ModSignature.Panel,"cr",a.Refined(4,1,"暴击率"))),
      new("裁叶",0,a=>a.LeafWindow(false),false)
    ]));
    Weapon("crescentpike","获得元素微粒或晶球后，普攻和重击追加伤害",a=>a.Pike(false));
    Weapon("skywardblade","暴击率，爆发后提高攻速与移动速度并追加伤害",a=>a.Pike(true),true);
    Weapon("skywardspine","暴击率和攻速，普攻或重击概率造成小范围追击",a=>a.WindBlade(true),true);
    Weapon("theviridescenthunt","普攻或重击概率生成旋风，按初始目标位置分段造成范围伤害",a=>a.WindBlade(false));
    Weapon("swordofnarzissenkreuz","无始基力角色的普通攻击、重击、下落攻击引发原始能量迸发，按武器设置携带芒性或荒性",a=>a.Narzissenkreuz());
    Weapon("toukaboushigure","命中标记单一目标，对其增伤。目标被击败重置冷却",a=>a.Parasol(),true);
    Weapon("predator","冰伤后普通攻击和重击获得叠层增伤，埃洛伊提升攻击力",a=>a.ConsoleGear(true),true);
    Weapon("swordofdescension","普攻或重击概率触发范围伤害，旅行者额外获得攻击力",a=>a.ConsoleGear(false),true);
    add(new("weapon","starcallerswatch","元素精通，前台创造护盾后提高场上角色伤害",false,[
      new("元素精通",0,a=>a.Define(ModSignature.Panel,"em",a.AsAmount(a.Flat(100,25,"元素精通")))),
      new("前台增伤",0,a=>a.Starcaller())
    ]));
    Weapon("thunderingpulse","按普攻、战技和能量条件分别获得飞雷之巴印并提高普攻伤害",a=>a.Emblem(true),true);
    Weapon("mistsplitterreforged","按元素命中、元素爆发和能量条件获得雾切之巴印并提高对应元素伤害",a=>a.Emblem(false),true);
  }
}
