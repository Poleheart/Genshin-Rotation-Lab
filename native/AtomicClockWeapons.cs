namespace Rotation;

sealed partial class AtomicEffects {
  const string StarTags="reactionstellarswirl,stellarswirl,stellarconduct";
  BlueprintNode HolderClock(string title,int first,int repeats=1,int interval=0){
    var clock=g.N("skillCycle",title,n=>{
      n.Text="replace";n.Delay=first;n.Num=interval>0?interval:first;n.Max=repeats;n.Duration=0;
    });
    g.Wire(g.N("objects","按持有者计时",n=>n.Text="self"),clock,"clock","objects");
    return clock;
  }
  internal void Seed(){
    const string saved="本次消耗的胤种";
    g.Resource(saved,64,0,false);
    var seeds=g.N("stackGroup","胤种",n=>{n.Key="seed";n.Max=3;n.Duration=1800;n.Rotate=true;n.Hitlag=true;n.ICD=300;});
    g.Wire(Own("skill",true),StackAccess(seeds,"addStack","获得一枚胤种"));
    var count=StackAccess(seeds,"stackCount","有效胤种");
    var trigger=Own("burst",true,Op("gt",count,g.Const(0),"拥有胤种"));
    var wait=HolderClock("胤种回能延迟（本地模型含施放时间）",180);
    g.Chain(trigger,g.Write(saved,count),StackAccess(seeds,"resetStacks","消耗所有胤种"),wait);
    var points=Op("multiply",g.Get(saved),Flat(6,1.5,"每枚恢复能量"),"本次恢复能量");
    var energy=g.Cmd("skillEnergy","胤种回能","天目影打刀",value:points);
    g.Wire(wait,energy,"in","pulse");g.Observe("胤种",count);
  }
  internal void DrainRefund(){
    var skill=Tag("skill","hold");
    Attack("dmg%",6,1.5,skill,"战技增伤");
    var hit=Own("damage",false,All(skill,Ready("扣能冷却")));
    var cost=Op("subtract",g.Const(0),Number(3,"消耗点数"),"扣除元素能量");
    var debit=g.Cmd("skillEnergy","消耗元素能量","战技命中",value:cost);
    var timer=HolderClock("每两秒回能，共三次",120,3);
    g.Chain(hit,TimerStatus("扣能冷却",600),debit,timer);
    var refund=g.Cmd("skillEnergy","持有者回能","战技命中后回能",value:Flat(3,.5,"每次恢复点数"));
    g.Wire(timer,refund,"in","pulse");
  }
  internal void Wolf(){
    Define(ModSignature.Panel,"atk%",Refined(20,5,"自身攻击力提高"));
    var low=Op("le",Enemy("hpRatio"),Percent(30,"生命比例门槛"),"低生命值目标");
    var attack=Own("damage",true,All(All(Enemy("healthPool"),low),Ready("全队增益冷却")));
    var cd=TimerStatus("全队增益冷却",1800);g.Wire(attack,cd);
    var gain=Timed(cd,"全队提高攻击力",720,ModSignature.Panel,"atk%",Refined(40,10,"队伍攻击力加成"),target:"team");
    ReplaceShared(gain,"wolf-proc");
  }
  internal void Symphonist(){
    var baseAtk=Refined(12,3,"攻击力加成");
    var doubleRate=When(Actor("isActive"),g.Const(1),Number(2,"后台倍数"),"按前后台取值");
    Define(ModSignature.Panel,"atk%",AsPercent(Op("multiply",baseAtk,doubleRate,"自身攻击力加成")),null,true);
    var receivers=g.N("combineSet","持有者与接受治疗的队员",n=>n.Text="union");
    g.Wire(g.N("objects","持有者",n=>n.Text="self"),receivers,"left","objects");
    g.Wire(g.N("objects","实际治疗目标",n=>n.Text="target"),receivers,"right","objects");
    var buff=Timed(Own("heal"),"施加治疗时攻击力提高",180,ModSignature.Panel,"atk%",Refined(32,8,"治疗触发攻击力加成"));
    g.Wire(receivers,buff,"objects","objects");
    ReplaceShared(buff,"symphonist-chanson-de-baies");
  }
  internal void Clash(){
    const string stage="战技后加成",ext="允许延长",cd="战技增益间隔";
    var active=HasTime(stage);
    Define(ModSignature.Panel,"atk%",Refined(20,5,"攻击力加成"),active,true);
    Define(ModSignature.Panel,"em",AsAmount(Flat(100,25,"元素精通")),active,true);
    g.Chain(Own("skill",true,Ready(cd)),TimerStatus(cd,720),TimerStatus(ext,720),TimerStatus(stage,360));
    var trigger=Own("beforeHit",true,All(Tag("charge"),All(ActiveStatus(stage),ActiveStatus(ext))));
    g.Chain(trigger,TimerStatus(ext,0),g.Cmd("skillExtend","首次重击一次性延长",stage,configure:n=>n.Duration=360));
  }
  internal void BloodRuins(){
    var bonus=ReactionBonus("lunarcharged,directlunarcharged","月感电增伤",Refined(36,12,"月感电伤害加成"));
    g.Wire(Own("burst",true),Grant("爆发后月感电增伤",210,1,("月感电",bonus)));
    var trigger=Own("reaction",true,Reactions("lunarcharged"));
    var buff=Timed(trigger,"月感电后暴击伤害提高",360,ModSignature.Panel,"cd",Refined(28,7,"暴击伤害"));
    var grant=g.Cmd("skillEnergy","月感电回能","月感电",value:Flat(12,1,"回能点数"));
    g.Chain(Test(buff,Ready("回能间隔"),"回能间隔结束"),TimerStatus("回能间隔",840),grant);
  }
  internal void StarBonus(bool attack,bool starDamage){
    if(attack)Timed(Own("reaction"),"触发元素反应提高攻击力",720,ModSignature.Panel,"atk%",Refined(16,4,"攻击力加成"));
    else Timed(Own("reaction"),"触发元素反应提高精通",720,ModSignature.Panel,"em",AsAmount(starDamage?Flat(60,15,"元素精通"):Flat(64,16,"元素精通")));
    var trigger=Own("reaction",false,Reactions("stellarconduct","stellarswirl"));
    if(starDamage){
      var def=ReactionBonus(StarTags,"星反应增伤",Refined(16,4,"星反应伤害提高"));
      g.Wire(trigger,Grant("触发星反应",720,1,("星反应伤害",def)));
    }else Timed(trigger,"星反应后提高攻击力",720,ModSignature.Panel,"atk%",Refined(16,4,"攻击力加成"));
  }
  internal void Vigil(){
    var gain=g.Cmd("skillEnergy","反应回能","戍望谣歌",value:Flat(4,1,"回能点数"));
    g.Chain(Own("reaction",false,Ready("反应回能间隔")),TimerStatus("反应回能间隔",540),gain);
    Timed(Own("reaction",false,Reactions("stellarconduct","stellarswirl")),"星反应后攻击力提高",720,ModSignature.Panel,"atk%",Refined(20,5,"攻击力加成"));
  }
}

sealed partial class AtomicEffects {
  internal void Winter(){
    AfterTeamReady();
    var players=g.N("objects","全队",n=>n.Text="team");
    var cold=Summarize(ElementMembers(players,"cryo","队员"),"count","","","冰元素人数");
    var bolt=Summarize(ElementMembers(players,"electro","队员"),"count","","","雷元素人数");
    var count=Op("add",cold,bolt,"冰雷人数");
    var field=Op("or",Actor("gameStatus","polestar-field"),Actor("gameStatus","radiance-stellar-swirl"),"处于星反应领域");
    var normal=Op("multiply",cold,Flat(24,6,"每名冰元素角色提供精通"),"常规精通");
    var burst=Op("multiply",count,Flat(20,5,"领域内每名冰雷角色提供精通"),"领域内精通");
    Define(ModSignature.Panel,"em",AsAmount(When(field,burst,normal,"元素精通加成")),null,true);
    var attack=Op("multiply",bolt,Refined(4.8,1.2,"每名雷元素角色提供攻击力"),"常规攻击力");
    Define(ModSignature.Panel,"atk%",AsPercent(attack),Op("not",field,null,"未处于领域内"),true);
    var damage=Op("multiply",count,Refined(6,1.5,"领域内每名冰雷角色提高星反应伤害"),"星反应增伤");
    var def=ReactionBonus(StarTags,"领域内星反应伤害",AsPercent(damage),field,true);
    g.Wire(def,bind,ModifierNodes.AddSlot(bind,def.Name),"effect");
  }
  internal void Teaspoon(){
    Define(ModSignature.Panel,"atk%",Refined(28,7,"攻击力加成"));
    RefreshLayers("重击命中叠层",3,300,Own("beforeHit",false,All(Ready("重击叠层间隔"),Tag("charge"))),
      layers=>AsPercent(Op("multiply",layers,Refined(16,4,"每层星反应加成"),"叠层星反应增伤")),
      "",ModSignature.Reaction,Tag("stellar"),TimerStatus("重击叠层间隔",12));
  }
  internal void Chrysalis(){
    const string count="下次效果",first="暴击伤害强化",second="星扩散强化",third="回能冷却";
    g.Resource(count,2,0,false);
    var stage=g.Get(count);
    Define(ModSignature.Panel,"cd",Refined(56,16,"暴击伤害"),ActiveStatus(first),true);
    var boost=ReactionBonus("stellarswirl,reactionstellarswirl","星扩散提升",Refined(36,9,"星扩散提升"),ActiveStatus(second),true);
    g.Wire(boost,bind,ModifierNodes.AddSlot(bind,boost.Name),"effect");
    var a=Test(Own("skill",true),Op("eq",stage,g.Const(0),"初始阶段"),"第一阶段");
    g.Wire(Own("burst",true),a);
    var b=g.N("equipBranch","第二阶段");g.Wire(a,b,"in","else");
    g.Data(Op("eq",stage,g.Const(1),"第二阶段"),b,"test");
    g.Chain(a,TimerStatus(first,600),g.Set(count,1));
    g.Chain(b,TimerStatus(second,600),g.Set(count,2));
    var reset=g.Set(count,0);g.Wire(b,reset,"in","else");
    var points=g.Cmd("skillEnergy","恢复能量","蝶变",value:Flat(5,.5,"回复能量点数"));
    g.Chain(Test(reset,Ready(third),"第三阶段且回能就绪"),TimerStatus(third,240),points);
    g.Chain(Own("swapOut"),g.Set(count,0),TimerStatus(first,0),TimerStatus(second,0),TimerStatus(third,0));
    g.Observe("蝶变 · 下次效果",stage);
  }
  internal void Jadefall(){
    var trigger=HolderClock("重新安排回能",142);
    g.Wire(Own("burst",true),trigger);g.Wire(Own("shield"),trigger);
    var restore=g.Cmd("skillEnergy","恢复元素能量","碧落之珑",value:Flat(4.5,.5,"回能点数"));
    g.Wire(trigger,restore,"in","pulse");
    var hp=Op("divide",Actor("maxHP"),Number(1000,"每档生命值"),"生命值档数");
    var amount=Op("multiply",hp,Refined(.3,.2,"每档元素伤害加成"),"按生命上限转化");
    var pct=AsPercent(Op("min",amount,Refined(12,8,"元素伤害加成上限"),"限制增伤上限"));
    var el=Actor("element");
    var parts=SkillImpact.Elements.Take(7).Select(x=>
      (ActorOps.AuraName(x),Definition(ModSignature.Panel,x+"%",pct,MatchId(el,x),false))).ToArray();
    var buff=Grant("对应元素伤害加成",180,1,parts);
    g.Wire(trigger,buff);
  }
  internal void Deathmatch(){
    const string sample="本轮附近有多名敌人",effective="已生效的多目标判定";
    g.Resource(sample,1,0,false);g.Resource(effective,1,0,false);
    var active=Op("eq",g.Get(effective),g.Const(1),"多目标状态");
    var both=Refined(16,4,"多目标攻击与防御提升");
    Define(ModSignature.Panel,"atk%",AsPercent(When(active,both,Refined(24,6,"单目标攻击力提升"),"攻击力提升")),null,true);
    Define(ModSignature.Panel,"def%",both,active,true);
    var tick=HolderClock("每秒检查周围敌人",60,1200);
    g.Wire(Test(Listen("begin"),Actor("isActive"),"前台开局"),tick);g.Wire(Own("swapIn"),tick);
    var stop=g.N("skillStopCycle","退至后台停止检查");
    g.Wire(Own("swapOut"),stop);g.Wire(tick,stop,"slot","ref");
    var area=g.N("skillRange","周围八米",n=>{n.Text="circle";n.BoxW=8;});
    var check=g.N("filterSet","与范围相交的敌人",n=>{n.Overlap=true;n.Text="player";n.Status="stable";n.Element="any";});
    g.Wire(g.N("objects","存活敌人",n=>n.Text="enemies"),check,"input","objects");g.Wire(area,check,"area","area");
    var count=Summarize(check,"count","","","附近的敌人数量");
    var enough=Op("ge",count,Number(2,"多目标门槛"),"多目标判定");
    var capture=g.Write(sample,When(enough,g.Const(1),g.Const(0),"本轮判定"));
    var delay=HolderClock("延后应用判定",48);
    g.Wire(tick,capture,"in","pulse");g.Wire(capture,delay);
    var front=g.N("equipBranch","仍为前台角色");
    g.Data(Actor("isActive"),front,"test");g.Wire(delay,front,"in","pulse");
    g.Wire(front,g.Write(effective,g.Get(sample)));
  }
}

static partial class AtomicCatalog {
  static void ClockWeapons(Action<Recipe> add){
    void Make(string id,string scope,Action<AtomicEffects> build,bool mount=true)=>
      add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    Make("amenomakageuchi","施放战技获得独立计时的胤种，爆发消耗后按本地模型延迟 180 帧回能",a=>a.Seed(),false);
    foreach(var id in new[]{"kitaincrossspear","katsuragikirinagamasa"})
      Make(id,"战技增伤，战技命中时扣除能量并分三次回能，支持后台命中",a=>a.DrainRefund());
    Make("wolfsgravestone","攻击力提高，命中低生命值敌人时提高全队攻击力",a=>a.Wolf());
    Make("symphonistofscents","后台攻击力加成翻倍，施加治疗时同时强化持有者和受疗者",a=>a.Symphonist());
    Make("clashofkings","战技提高攻击力与精通，重击命中延长一次",a=>a.Clash());
    Make("bloodsoakedruins","爆发提高月感电伤害，触发月感电提高暴击伤害并回能",a=>a.BloodRuins(),false);
    Make("songofthevigil","触发元素反应回能，触发星反应提高攻击力",a=>a.Vigil(),false);
    Make("emberwell","触发元素反应提高攻击力，触发星反应增加星反应伤害",a=>a.StarBonus(true,true),false);
    Make("echoesoftheheart","触发元素反应提高精通，触发星反应增加星反应伤害",a=>a.StarBonus(false,true),false);
    Make("bladeofatonement","触发元素反应提高精通，触发星反应提高攻击力",a=>a.StarBonus(false,false),false);
    Make("wintersheavyheart","按冰雷人数和星反应领域实时调整元素精通、攻击力、星反应伤害",a=>a.Winter());
    Make("ateaspoonoftranscendence","常驻攻击力加成，重击命中叠加星反应伤害",a=>a.Teaspoon());
    Make("beyondthechrysalis","战技和爆发轮换暴击伤害、星扩散增伤、恢复能量，退场重置",a=>a.Chrysalis());
    Make("jadefallssplendor","施放爆发或生成护盾后按生命值提供对应元素伤害加成，重新安排回能",a=>a.Jadefall(),false);
    Make("deathmatch","前台周期检查附近敌人个数，延迟应用攻击力与防御力加成",a=>a.Deathmatch());
  }
}
