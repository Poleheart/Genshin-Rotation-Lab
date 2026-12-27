namespace Rotation;

sealed partial class AtomicEffects {
  BlueprintNode LeftOf(string key)=>g.Query("status",key,key+"剩余帧");
  BlueprintNode HasTime(string key)=>Op("gt",LeftOf(key),g.Const(0),key+"仍有剩余时间");
  BlueprintNode ExtendWindow(string name,int increment){
    var timer=TimerStatus(name,increment);
    var left=Op("add",LeftOf(name),Number(increment,name+"延长帧"),"延长后的剩余帧数");
    g.Data(left,timer,"duration");return timer;
  }
  BlueprintNode RiteScale(BlueprintNode amount,string name){
    var factor=When(MagicRite(),Number(1.75,"魔导秘仪倍率"),g.Const(1),"魔导秘仪加成倍率");
    return AsPercent(Times(factor,amount,name));
  }
  void RefreshGroup(BlueprintNode buff,string key){
    buff.UniqueStatus=key;buff.RefreshClaim=true;buff.FrameAligned=true;
  }
  internal void Athame(){
    const string key="昼光之刃";
    Attack("cd",16,4,Tag("burst"));
    var self=RiteScale(Refined(20,5,"持有者攻击力"),"持有者攻击力");
    var others=RiteScale(Refined(16,4,"队友攻击力"),"前台队友攻击力");
    var hit=Own("hit",false,Tag("burst"));
    var gain=TimerStatus(key,180);gain.Hitlag=false;
    var fresh=Test(hit,Ready(key),"增益失效时重新开始检查");
    var clock=HolderClock("每秒检查前台角色",60,1200);
    var renew=TimerStatus(key,180);renew.Hitlag=false;
    g.Chain(fresh,gain,clock);g.Wire(fresh,renew,"in","else");
    Define(ModSignature.Panel,"atk%",self,HasTime(key),true);
    var running=g.N("equipBranch","持有者增益有效");
    g.Wire(clock,running);g.Wire(clock,running,"in","pulse");g.Data(ActiveStatus(key),running,"test");
    var stop=g.N("skillStopCycle","结束检查");g.Wire(clock,stop,"slot","ref");g.Wire(running,stop,"in","else");
    var off=Test(running,Op("not",Actor("isActive"),null,"持有者在后台"),"前台为其他队员");
    var team=Timed(off,"前台角色攻击力",180,ModSignature.Panel,"atk%",others,target:"active");
    g.Data(When(MagicRite(),Number(120,"魔导秘仪时保留帧"),Number(180,"通常保留帧"),"本次增益时长"),team,"duration");
    RefreshGroup(team,"athameartis-team-buff");
  }
  internal void GoldenOath(){
    Define(ModSignature.Panel,"def%",Refined(16,4,"防御力提升"));
    var own=Own("damage",false,Tag("skill","directlunarcrystallize","lunarcrystallize"));
    const string lunar="directlunarcrystallize,lunarcrystallize";
    var self=Refined(40,10,"持有者岩元素和月结晶加成");
    var geo=Definition(ModSignature.Panel,"geo%",self,null,false);
    var moon=ReactionBonus(lunar,"月结晶",self);
    var gain=Grant("持有者伤害加成",360,1,("岩元素",geo),("月结晶",moon));
    var clock=HolderClock("每秒重新检查附近的月笼",60,6);
    g.Chain(own,gain,clock);
    var current=g.N("sampleObject","场上角色");
    g.Wire(g.N("objects","当前前台",n=>n.Text="active"),current,"objects","objects");
    g.Data(g.Const(0),current,"index");
    var distance=FromEvent("constructDistance","前台距最近月笼",current,"object");distance.Stat="lunar_crystallize";
    var close=All(Op("ge",distance,g.Const(0),"有月笼"),Op("lt",distance,Number(16,"作用半径"),"月笼在范围内"));
    var check=Test(clock,close,"获得时立即检查");g.Wire(clock,check,"in","pulse");
    var rate=Refined(20,5,"队友的岩元素和月结晶加成");
    var other=g.N("objects","其他队员",n=>n.Text="others");
    var split=g.N("skillSequence","两项增益分别续时");g.Wire(check,split);
    BlueprintNode Teammates(string title,BlueprintNode effect,string name,string port){
      var grant=Grant(title,120,1,(title,effect));
      g.Wire(other,grant,"objects","objects");g.Wire(split,grant,"in",port);
      RefreshGroup(grant,"golden-frostbound-oath-team-"+name);return grant;
    }
    Teammates("队友岩元素伤害",Definition(ModSignature.Panel,"geo%",rate,null,false),"geo","first");
    Teammates("队友月结晶伤害",ReactionBonus(lunar,"月结晶",rate),"lcr","then");
  }
  internal void WhiteFeather(){
    const string cd="战技叠层间隔",refund="星反应回能间隔";
    var per=Refined(8,2,"每层攻击力加成");
    var group=g.N("stackGroup","独立层",n=>{n.Key="feather";n.Duration=480;n.Max=3;n.Hitlag=true;n.Rotate=true;});
    var skill=Own("hit",false,All(Tag("skill","hold"),Op("eq",LeftOf(cd),g.Const(0),"可获得层数")));
    g.Chain(skill,TimerStatus(cd,6),StackAccess(group,"addStack","新建或替换最旧层"));
    var count=StackAccess(group,"stackCount","八秒内层数");
    Define(ModSignature.Panel,"atk%",AsPercent(Times(count,per,"攻击力提升")),null,true);
    var full=Op("ge",count,g.Const(3),"三层同时有效");
    var crit=Refined(50,15,"星反应暴击伤害");
    Define(ModSignature.Attack,"cd",crit,All(full,Tag("stellarconduct","stellarswirl")),true);
    Define(ModSignature.Contributor,"cd",crit,All(full,Tag("reactionstellarswirl")),true);
    var ready=All(full,Op("eq",LeftOf(refund),g.Const(0),"回能间隔已过"));
    var trigger=TimerStatus(refund,210);
    g.Wire(Own("damage",false,All(ready,Tag("stellar"))),trigger);
    g.Wire(Own("reaction",false,All(ready,Reactions("stellarconduct","stellarswirl"))),trigger);
    g.Wire(trigger,g.Cmd("skillEnergy","恢复元素能量","白湖冬羽",value:Flat(4,.5,"每次回能")));
    g.Observe("白湖冬羽层数",count);
  }
}

sealed partial class AtomicEffects {
  internal void BlazingSuns(){
    const string key="焚光",used="已延长次数",cd="焚光触发间隔",gap="延长间隔";
    var trigger=TimerStatus(cd,600);
    g.Wire(Own("skill",true,Ready(cd)),trigger);g.Wire(Own("burst",true,Ready(cd)),trigger);
    g.Resource(used,3,0,false);
    g.Chain(trigger,g.Set(used,0),TimerStatus(key,360));
    var factor=When(Actor("nightsoul"),Number(1.75,"夜魂倍率"),g.Const(1),"强化倍率");
    var atk=Times(factor,Refined(28,7,"攻击力加成"),"攻击力");
    var crit=Times(factor,Refined(20,5,"暴击伤害加成"),"暴击伤害");
    var active=HasTime(key);
    Define(ModSignature.Panel,"atk%",AsPercent(atk),active,true);
    Define(ModSignature.Panel,"cd",AsPercent(crit),active,true);
    var ability=All(Tag("normal","charge"),NonPhysical());
    var valid=All(ActiveStatus(key),All(Ready(gap),Op("lt",g.Get(used),g.Const(3),"还可延长")));
    g.Chain(Own("damage",true,All(valid,ability)),TimerStatus(gap,60),g.Add(used,1),ExtendWindow(key,120));
    var tick=WorldClock("后台每十八帧检查夜魂",18,1200);
    g.Wire(Own("swapOut",false,ActiveStatus(key)),tick);
    var check=Test(tick,ActiveStatus(key),"效果仍存在");g.Wire(tick,check,"in","pulse");
    g.Wire(Test(check,Actor("nightsoul"),"夜魂状态下后台暂停消耗"),ExtendWindow(key,18));
    var stop=g.N("skillStopCycle","切回或效果结束时停止");
    g.Wire(tick,stop,"slot","ref");g.Wire(Own("swapIn"),stop);g.Wire(check,stop,"in","else");
    g.Observe("焚光剩余帧",LeftOf(key));g.Observe(used,g.Get(used));
  }
  internal void Remorse(){
    const string key="战技强化",cd="战技强化冷却",first="普攻与重击",second="战技与爆发";
    var hit=Own("skill",true,Ready(cd));
    var cap=HolderClock("延长时长不能超过总时限",1020);
    g.Chain(hit,TimerStatus(cd,1080),TimerStatus(key,1020),TimerStatus(first,180),TimerStatus(second,180),cap);
    var clear=TimerStatus(key,0);g.Wire(Own("swapOut"),clear);g.Wire(cap,clear,"in","pulse");
    g.Chain(clear,TimerStatus(first,0),TimerStatus(second,0));
    var value=RiteScale(Refined(40,10,"基础伤害提升"),"增伤");
    void Pair(string own,string extend,params string[] tags){
      var tag=Tag(tags);
      Define(ModSignature.Attack,"dmg%",value,All(tag,HasTime(own)),true);
      string period=own+"延长冷却";
      var valid=All(All(tag,ActiveStatus(key)),Ready(period));
      var check=Own("hit",false,valid);
      g.Wire(Test(ChainCd(check),ActiveStatus(extend),"仅延长仍存在的另一项效果"),ExtendWindow(extend,60));
      BlueprintNode ChainCd(BlueprintNode from){
        var timer=TimerStatus(period,6);g.Wire(from,timer);return timer;
      }
      g.Observe(own+"剩余帧",LeftOf(own));
    }
    Pair(first,second,"normal","charge");Pair(second,first,"skill","hold","burst");
  }
}

static partial class AtomicCatalog {
  static void RefreshWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build)=>add(new("weapon",id,scope,false,[new(scope,0,build)]));
    Weapon("athameartis","爆发暴击伤害、持有者攻击力、后台逐秒为前台续时及魔导秘仪",a=>a.Athame());
    Weapon("goldenfrostboundoath","防御力与岩元素、月结晶加成，附近有月笼时刷新队友效果",a=>a.GoldenOath());
    Weapon("whitelakefrostfeather","战技命中独立叠层，满层星反应暴击伤害与回能",a=>a.WhiteFeather());
    Weapon("athousandblazingsuns","战技或爆发开启强化，元素攻击延长，夜魂后台计时",a=>a.BlazingSuns());
    Weapon("disasterandremorse","两组增益交替续时，切人清除、总时限及魔导秘仪",a=>a.Remorse());
  }
}
