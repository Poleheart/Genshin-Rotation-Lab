namespace Rotation;

sealed partial class AtomicEffects {
  internal void LeafPickup(bool spear){
    const string cd="生成间隔";
    var reactions=Reactions("burning","quicken","aggravate","spread","bloom","lunarbloom","hyperbloom","burgeon");
    var spawn=TimerStatus(cd,1200);
    g.Wire(Own("reaction",false,All(reactions,Ready(cd))),spawn);
    var delay=WeaponArg("pickup_delay",0,"拾取延迟帧（0 不拾取）");
    var pickup=Test(spawn,Op("gt",delay,g.Const(0),"设定了拾取时间"),"等待拾取");
    var timer=g.N("skillDelay","生成后按设定延时拾取",n=>{n.Num=1;n.Text="cast";});
    g.Data(delay,timer,"delay");g.Wire(pickup,timer);
    string label=spear?"苏生之叶":"种识之叶";
    var gain=spear?Definition(ModSignature.Panel,"atk%",Refined(16,4,"攻击力加成"),null,false):
      Definition(ModSignature.Panel,"em",AsAmount(Flat(60,15,"元素精通")),null,false);
    var buff=Grant(label,720,1,(gain.Name,gain));
    g.Wire(timer,buff,"in","due");g.Wire(g.N("objects","拾取时的场上角色",n=>n.Text="active"),buff,"objects","objects");
    ReplaceShared(buff,spear?"stillwood-moonshadow":"forest-sanctuary");
  }
  internal void TravelBlade(){
    var isTraveler=Traveler();
    var enhanced=Op("ge",Rank(),g.Const(2),"精炼三阶及以上");
    var energy=When(enhanced,Number(5,"高精炼回能"),Number(3,"基础回能"),"命中回能");
    var hit=Own("hit",false,All(isTraveler,Ready("回能间隔")));
    var start=TimerStatus("回能间隔",300);
    g.Wire(hit,start);
    var rate=AsPercent(When(enhanced,Refined(8,8,"高精炼攻击力"),Refined(16,4,"通常攻击力"),"攻击力加成"));
    var buff=Timed(start,"旅行者攻击提升",480,ModSignature.Panel,"atk%",rate);
    g.Wire(buff,g.Cmd("skillEnergy","恢复元素能量","星锋剑",value:energy));
    var count=Op("max",g.Const(1),Op("min",WeaponArg("elements",7,"掌握的元素数量"),g.Const(7),"最多七种"),"至少一种");
    var crit=Op("multiply",count,Percent(6,"每元素暴击伤害"),"暴击伤害合计");
    Define(ModSignature.Panel,"cd",AsPercent(crit),All(isTraveler,Op("ge",Rank(),g.Const(1),"精炼二阶及以上")));
  }
  internal void DarkIron(){
    var ev=Listen("reaction");
    var electro=Reactions("overload","superconduct","stellarconduct","electrocharged","lunarcharged","quicken","aggravate","hyperbloom");
    var swirl=All(Reactions("swirl"),MatchElement(ev,"reactedElement","electro"));
    var success=OwnEvent(ev,true,Op("or",electro,swirl,"触发指定雷元素反应"));
    Timed(success,"反应后攻击力",720,ModSignature.Panel,"atk%",Refined(20,5,"攻击力提升"));
  }
  internal void Haran(){
    const string store="波穗",cd="获得波穗间隔";
    g.Resource(store,2,0,false);
    var ev=Listen("skill");
    var holder=Test(ev,FromEvent("isSelf","由装备者施放",ev),"装备者施放元素战技");
    var inc=OtherBranch(holder,Ready(cd),"队友施放且波穗冷却完毕");
    g.Chain(inc,g.Add(store,1),TimerStatus(cd,18));
    var count=g.Get(store);
    var ready=Test(holder,Op("gt",count,g.Const(0),"持有波穗"),"消耗所有波穗");
    var rate=AsPercent(Op("multiply",count,Refined(20,5,"每层增伤"),"波乱增伤"));
    var buff=Timed(ready,"波乱",480,ModSignature.Attack,"dmg%",rate,Tag("normal"));
    g.Wire(buff,g.Set(store,0));g.Observe("波穗层数",count);
  }
  internal void Uraku(){
    Define(ModSignature.Panel,"def%",Refined(20,5,"防御力加成"));
    const string status="岩伤强化";
    g.Wire(Test(Listen("damage"),ElementHit("geo"),"队伍造成岩元素伤害"),TimerStatus(status,900));
    var factor=When(ActiveStatus(status),Number(2,"强化系数"),g.Const(1),"增伤生效倍数");
    void Part(BlueprintNode tag,string name,double value,double step){
      var dmg=Op("multiply",Refined(value,step,name+"基础增伤"),factor,name+"实际增伤");
      Define(ModSignature.Attack,"dmg%",AsPercent(dmg),tag,true);
    }
    Part(Tag("normal"),"普通攻击",16,4);Part(Tag("skill","hold"),"元素战技",24,6);
  }
  internal void Beacon(){
    var free=Op("not",Actor("shielded"),null,"未受护盾庇护");
    Define(ModSignature.Panel,"hp%",Refined(32,8,"生命值上限"),free,true);
    var amount=Refined(20,5,"每条攻击力加成");
    Timed(Own("damage",false,Tag("skill","hold")),"战技命中强化",480,ModSignature.Panel,"atk%",amount);
    Timed(Received("hurt"),"受到伤害强化",480,ModSignature.Panel,"atk%",amount);
  }
  internal void Astral(){
    AfterTeamReady();
    var diff=Op("subtract",Team("count","element","队伍人数"),Team("sum","sameElement","同元素人数"),"异元素队友人数");
    var two=Op("ge",diff,g.Const(2),"至少两名异元素队友");
    var bonus=When(two,Refined(24,6,"两人及以上爆发伤害"),Refined(10,2.5,"一人爆发伤害"),"爆发伤害加成");
    var charge=Op("multiply",bonus,Number(2,"重击加成系数"),"重击伤害加成");
    var has=Op("gt",diff,g.Const(0),"存在异元素队友");
    Define(ModSignature.Attack,"dmg%",AsPercent(bonus),All(has,Tag("burst")));
    Define(ModSignature.Attack,"dmg%",AsPercent(charge),All(has,Tag("charge")));
    Timed(Own("reaction",true,Reactions("swirl","stellarswirl")),"扩散提高攻击力",720,ModSignature.Panel,"atk%",Refined(24,6,"攻击力加成"));
  }
  internal void Refrain(){
    AfterTeamReady();bind.Who="team";
    const string key="奏鸣",cd="命中间隔",marks="命中累计";
    g.Resource(marks,3,0,false);
    var from=Own("hit",false,All(Tag("skill","hold","burst"),All(Ready(key),Ready(cd))));
    var inc=g.Add(marks,1);g.Chain(from,TimerStatus(cd,2),inc);
    var enough=Test(inc,Op("ge",g.Get(marks),Number(3,"所需命中次数"),"达到次数"),"开启全队强化");
    g.Chain(enough,g.Set(marks,0),TimerStatus(key,720));
    var mod=ReactionBonus(StarTags,"星反应伤害加成",Refined(24,6,"星反应增伤"),ActiveStatus(key),true);
    g.Wire(mod,bind,ModifierNodes.AddSlot(bind,mod.Name),"effect");
    g.Observe("累计命中",g.Get(marks));
  }
  internal void Kagura(){
    var baseRate=Refined(12,3,"每层战技增伤");
    RefreshLayers("神乐舞",3,1440,Own("skill",true),
      count=>AsPercent(Op("multiply",count,baseRate,"战技伤害加成")),"dmg%",ModSignature.Attack,Tag("skill","hold"),
      additional:(count,active)=>{
        var full=All(active,Op("ge",count,g.Const(3),"已达三层"));
        var value=Refined(12,3,"满层全元素伤害加成");
        foreach(var el in SkillImpact.Elements.Take(7))Define(ModSignature.Attack,el+"%",value,full,true);
        var stellar=ReactionBonus("stellarconduct","直接星超导加成",AsPercent(Op("multiply",count,baseRate,"星超导增伤")),active,true);
        g.Wire(stellar,bind,ModifierNodes.AddSlot(bind,stellar.Name),"effect");
      });
  }
  internal void BlazingSun(){
    const string key="scion-heartsearer";
    var marked=Property(true,"gameStatus","目标受到灼心",key);
    Attack("dmg%",28,7,All(marked,Tag("charge")));
    var start=Own("damage",true,All(Tag("charge"),Ready("追击间隔")));
    var arrow=FollowUp("阳炎矢","weapon",Flat(.6,.15,"阳炎矢攻击力倍率"),null,"target",3.5,delay:0,strike:"pierce");
    var mark=g.Cmd("skillMarkEnemy","施加灼心",key,configure:n=>{n.Hitlag=true;n.Duration=600;});
    g.Wire(g.N("objects","阳炎矢命中目标",n=>n.Text="current"),mark,"objects","objects");
    g.Wire(arrow,mark,"in","contact");
    g.Wire(StartProc(start,600),g.Timer(15,"延迟取面板后发射",arrow));
  }
  internal void Molten(){
    const string name="熔猎增益",dist="本秒移动距离",record="上一秒移动距离";
    g.Resource(dist,100000,0,false).Real=true;g.Resource(record,100000,0,false).Real=true;
    var tick=HolderClock("每秒更新",60,13);
    g.Chain(Own("skill",true,Ready("施放冷却")),TimerStatus("施放冷却",840),TimerStatus(name,840),
      g.Set(dist,0),g.Set(record,0),tick);
    var stop=g.N("skillStopCycle","退场取消更新");
    g.Wire(tick,stop,"slot","ref");g.Chain(Own("swapOut"),TimerStatus(name,0),stop);
    var active=ActiveStatus(name);
    var move=Own("movement",true,active);
    g.Wire(move,g.Write(dist,Op("add",g.Get(dist),Event("field.amount"),"累计移动距离")));
    var snapshot=g.Write(record,g.Get(dist));
    g.Wire(tick,snapshot,"in","pulse");g.Wire(snapshot,g.Set(dist,0));
    var part=Op("min",Op("divide",g.Get(record),Number(7,"达到上限的移动距离"),"距离比例"),g.Const(1),"最多一倍");
    var amount=Op("multiply",Refined(18,4.5,"基础攻击力提升"),Op("add",g.Const(1),part,"基础与移动增益"),"攻击力提升");
    Define(ModSignature.Panel,"atk%",AsPercent(amount),active,true);
    g.Observe("本次生效的移动距离",g.Get(record));
  }
  internal void Serpent(){
    const string key="伤害层数",cd="受击间隔";
    g.Resource(key,5,0,false);
    var count=g.Get(key);
    g.Wire(Listen("begin"),g.Write(key,WeaponArg("stacks",0,"初始层数")));
    var tick=Repeating(240,"每四秒检查是否在场");
    var front=g.N("equipBranch","装备者在前台");g.Data(Actor("isActive"),front,"test");
    g.Wire(tick,front,"in","pulse");g.Wire(front,g.Add(key,1));
    g.Chain(Test(Received("hurt"),All(Actor("isActive"),Ready(cd)),"前台受击可扣层"),TimerStatus(cd,60),g.Add(key,-1));
    Define(ModSignature.Panel,"dmg%",AsPercent(Op("multiply",count,Refined(6,1,"每层增伤"),"造成伤害提升")),null,true);
    var tier=Rank();
    var low=Refined(3,-.3,"每层受伤加深 · 精炼一至三");
    var high=Refined(2.8,-.2,"每层受伤加深 · 精炼四至五");
    var taken=When(Op("lt",tier,g.Const(3),"精炼等阶小于四"),low,high,"每层受到的伤害提升");
    Define(ModSignature.Panel,"taken%",AsPercent(Times(count,taken,"受到的伤害提升")),null,true);
    g.Observe(key,count);
  }
  BlueprintNode WorldClock(string title,int first,int repeats=1,int interval=0)=>g.N("skillCycle",title,n=>{
    n.Text="replace";n.Delay=first;n.Num=interval>0?interval:first;n.Max=repeats;n.Duration=0;
  });
  internal void Bench(bool bow){
    const string key="后台强化层数";
    g.Resource(key,bow?10:1,0,false);
    var load=g.Write(key,WeaponArg("stacks",0,"初始层数"));g.Wire(Listen("begin"),load);
    var off=Test(load,Op("not",Actor("isActive"),null,"开局位于后台"),"开局后台计时");
    var add=g.Add(key,1);var take=g.Add(key,bow?-2:-1);
    var leaving=Own("swapOut");var coming=Own("swapIn");
    var start=WorldClock("开局后台计时",bow?1:300,bow?10:1,60);
    var grow=WorldClock("切至后台计时",bow?60:300,bow?10:1,60);
    var lose=bow?HolderClock("前台每秒失去两层",240,5,60):WorldClock("前台十秒后失效",600);
    g.Wire(off,start);g.Wire(start,add,"in","pulse");g.Wire(grow,add,"in","pulse");g.Wire(lose,take,"in","pulse");
    var slot=g.N("skillSlot","前后台共用计时槽",n=>n.Key="切换角色计时");
    foreach(var clock in new[]{start,grow,lose})g.Wire(slot,clock,"slot","slot");
    g.Wire(leaving,grow);g.Wire(coming,lose);
    var count=g.Get(key);
    if(bow)Define(ModSignature.Attack,"dmg%",AsPercent(Op("multiply",count,Refined(2,.5,"每层增伤"),"叠层增伤")),null,true);
    else{
      var active=Op("gt",count,g.Const(0),"处于后台强化状态");
      Define(ModSignature.Panel,"hp%",Refined(32,8,"生命值上限"),active,true);
      Define(ModSignature.Panel,"em",AsAmount(Flat(40,10,"元素精通")),active,true);
    }
    g.Observe(key,count);
  }
}

static partial class AtomicCatalog {
  static void MorePassives(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=false,bool partial=false)=>
      add(new("weapon",id,scope,partial,[new(scope,0,build,mount)]));
    foreach(string id in new[]{"sapwoodblade","forestregalia"})
      Weapon(id,"草元素相关反应生成种识之叶，拾取时的场上角色获得精通。可填 pickup_delay 指定拾取延迟帧",a=>a.LeafPickup(false));
    Weapon("moonpiercer","草元素相关反应生成苏生之叶，拾取者提高攻击力。可填 pickup_delay 指定拾取延迟帧",a=>a.LeafPickup(true));
    Weapon("exaiphanesblade","旅行者命中提高攻击力并回能。精炼二阶起按掌握元素数提高暴击伤害",a=>a.TravelBlade(),true);
    Weapon("darkironsword","前台触发指定雷元素反应后提高攻击力",a=>a.DarkIron());
    add(new("weapon","harangeppakufutsu","队友施放战技获得波穗，持有者施放战技消耗波穗获得普攻增伤",false,[
      new("全元素伤害",0,a=>a.AllElements(a.Refined(12,3,"全元素伤害加成"))),
      new("波穗与波乱",0,a=>a.Haran(),false)
    ]));
    Weapon("urakumisugiri","提高防御力、普攻和战技伤害，队伍造成岩伤后增伤翻倍",a=>a.Uraku(),true);
    Weapon("beaconofthereedsea","战技命中与受击分别提高攻击力，无护盾时提高生命值上限",a=>a.Beacon(),true);
    Weapon("astralvulturescrimsonplumage","扩散后提高攻击力，按异元素队友数提升重击与元素爆发伤害",a=>a.Astral(),true);
    add(new("weapon","breezebornerefrain","战技或爆发累计命中三次后提高全队星反应伤害",false,[
      new("元素充能效率",0,a=>a.Define(ModSignature.Panel,"er",a.Refined(20,5,"元素充能效率"))),
      new("累计命中",0,a=>a.Refrain())
    ]));
    Weapon("kagurasverity","施放战技叠加神乐舞，满层提高全元素伤害，含直接星超导",a=>a.Kagura(),true);
    Weapon("scionoftheblazingsun","重击命中后发射阳炎矢，标记实际命中的各目标并提高后续重击伤害",a=>a.BlazingSun(),true);
    Weapon("hereticsmoltenblade","战技后按上一秒已记录的移动距离更新攻击力，切出时结束",a=>a.Molten(),true);
    Weapon("serpentspine","前台叠加增伤和受伤加深，实际受击后扣层",a=>a.Serpent(),true);
    Weapon("alleyhunter","后台每秒提高伤害，切入后按持有者时间逐层失去",a=>a.Bench(true),true);
    Weapon("sacrificialjade","后台五秒提高生命值上限与元素精通，在场十秒后失效",a=>a.Bench(false),true);
  }
}
