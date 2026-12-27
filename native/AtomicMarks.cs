namespace Rotation;

sealed partial class AtomicEffects {
  internal void Seal(){
    Define(ModSignature.Panel,"atk%",Refined(20,5,"攻击力加成"));
    const string key="约印",cd="月结晶间隔",period="结算窗口";
    var lunar=Test(Listen("reaction"),All(Reactions("lunarcrystallize"),Ready(cd)),"队伍触发月结晶");
    var delay=TimerStatus(cd,60);
    var gain=g.N("skillSequence","获得约印");
    g.Chain(lunar,delay,gain);
    g.Wire(BranchField(Listen("shield"),"crystallize","队伍拾取结晶晶片"),gain);
    CountWindow(gain,key,2,900,out var count);
    var skill=All(Tag("skill","hold"),Op("gt",count,g.Const(0),"持有约印"));
    var before=Own("beforeHit",false,skill);
    var increment=Times(count,Refined(18,4.5,"每层元素战技加成"),"战技增伤");
    var apply=g.Cmd("skillHitStat","给本击追加约印加成",value:increment,configure:n=>n.Stat="dmg%");
    g.Wire(before,apply);
    var timer=HolderClock("首次命中十二帧后清除",12);
    g.Chain(Test(apply,Ready(period),"只从首次命中开始计时"),TimerStatus(period,12),timer);
    var clear=g.Set(key,0);g.Wire(timer,clear,"in","pulse");
    g.Wire(clear,TimerStatus(key+"生效",0));
  }
  internal void Flowrider(){
    const string cd="战技间隔",window="水跃",remaining="剩余水跃次数";
    g.Resource(remaining,3,0,false);
    var start=Own("skill",true,Ready(cd));
    g.Chain(start,TimerStatus(cd,720),TimerStatus(window,900),TimerStatus("追击间隔",0),g.Set(remaining,3));
    var allowed=All(ActiveStatus(window),Op("gt",g.Get(remaining),g.Const(0),"还有次数"));
    var damage=Own("damage",true,All(allowed,Ready("追击间隔")));
    var strike=FollowUp("竭泽","weapon",Flat(.8,.2,"攻击力倍率"),null,"target",2.5);
    g.Chain(StartProc(damage,120),g.Add(remaining,-1),strike);
    g.Observe(remaining,When(ActiveStatus(window),g.Get(remaining),g.Const(0),"当前可用次数"));
  }
  BlueprintNode Nearest(double radius){
    var candidates=g.N("objects","存活敌人",n=>n.Text="enemies");
    var area=g.N("skillRange","选敌距离",n=>{n.Text="circle";n.BoxW=radius;});
    var query=g.N("filterSet","选最近的一名敌人",n=>{n.Num=1;n.Status="distance";n.Element="any";n.Text="player";n.Overlap=true;});
    g.Wire(candidates,query,"input","objects");g.Wire(area,query,"area","area");
    var each=g.N("forObjects","以选中目标为中心");
    g.Wire(query,each,"objects","objects");
    return each;
  }
  internal void Squire(){
    const string cd="触发间隔",window="森林教诲";
    var start=TimerStatus(cd,1200);
    g.Wire(Own("skill",true,Ready(cd)),start);g.Wire(Own("burst",true,Ready(cd)),start);
    var timer=HolderClock("十二秒后触发",720);
    g.Chain(start,TimerStatus(window,720),timer);
    Define(ModSignature.Panel,"em",AsAmount(Flat(60,20,"元素精通")),ActiveStatus(window),true);
    var fire=Test(Own("swapOut"),ActiveStatus(window),"到期或离场只触发一次");
    g.Wire(timer,fire,"in","pulse");
    var each=Nearest(15);
    g.Chain(fire,TimerStatus(window,0),each);
    g.Wire(each,FollowUp("王下近侍","weapon",Flat(1,.2,"攻击力倍率"),null,"current",1.6),"in","each");
  }
  internal void Nocturne(){
    const string cd="回能间隔";
    Define(ModSignature.Panel,"hp%",Refined(10,2,"基础生命值提升"));
    var lunar=Tag("lunarcharged","directlunarcharged","lunarbloom","lunarcrystallize","directlunarcrystallize");
    var hit=Own("damage",false,lunar);
    var proc=Own("reaction",false,Reactions("lunarcharged","lunarbloom","lunarcrystallize"));
    var trigger=g.N("skillSequence","造成月反应伤害或触发月反应");
    g.Wire(hit,trigger);g.Wire(proc,trigger);
    var test=g.N("equipBranch","检查回能间隔");g.Data(Ready(cd),test,"test");
    g.Wire(trigger,test,"in","first");
    g.Chain(test,TimerStatus(cd,1080),g.Cmd("skillEnergy","回复元素能量","帷间夜曲",value:Flat(14,1,"回复点数")));
    var hp=Definition(ModSignature.Panel,"hp%",Refined(14,2,"额外生命值提升"),null,false);
    var critical=Refined(60,20,"月反应暴击伤害");
    var normal=Definition(ModSignature.Attack,"cd",critical,lunar,true);
    var share=Definition(ModSignature.Contributor,"cd",critical,lunar,true);
    g.Wire(trigger,Grant("月反应强化",720,1,("生命值",hp),("月反应攻击",normal),("单人反应贡献",share)));
  }
}

static partial class AtomicCatalog {
  static void MarkWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=true)=>add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    Weapon("verdict","攻击力、结晶与月结晶约印，独立追加本击增伤并延迟清除",a=>a.Seal());
    Weapon("endoftheline","战技开启三次范围追击，各次独立冷却",a=>a.Flowrider(),false);
    Weapon("kingssquire","战技或爆发提高精通，到期或切人后追击最近的敌人",a=>a.Squire());
    Weapon("nocturnescurtaincall","生命值与回能，月反应攻击及个人反应贡献暴击伤害",a=>a.Nocturne());
  }
}
