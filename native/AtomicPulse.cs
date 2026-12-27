namespace Rotation;

sealed partial class AtomicEffects {
  BlueprintNode Repeating(int interval,string title){
    var repeat=g.N("skillCycle",title,n=>{n.Text="replace";n.Num=interval;n.Delay=interval;n.Max=1200;n.Duration=0;});
    g.Wire(Listen("begin"),repeat);
    g.Wire(g.N("objects","按持有者计时",n=>n.Text="self"),repeat,"clock","objects");
    return repeat;
  }
  internal void Aqua(){
    var tick=Repeating(30,"每半秒检查附近的敌人");
    var enemies=g.N("objects","存活敌人",n=>n.Text="enemies");
    var area=g.N("skillRange","近敌判定",n=>{n.Text="circle";n.BoxW=8;});
    var query=g.N("filterSet","范围内任一敌人",n=>{
      n.Overlap=true;n.Text="player";n.Status="stable";n.Num=1;n.Element="any";
    });
    g.Wire(enemies,query,"input","objects");g.Wire(area,query,"area","area");
    var count=g.N("summarize","近敌数量",n=>{n.Text="count";n.Key="hp";});
    g.Wire(query,count,"objects","objects");
    var near=g.N("equipBranch","附近有敌人");
    g.Data(Op("gt",count,g.Const(0),"数量大于零"),near,"test");
    g.Wire(tick,near,"in","pulse");
    Timed(near,"近敌增伤",72,ModSignature.Attack,"dmg%",Refined(20,5,"伤害加成"));
  }
  internal void AllElements(BlueprintNode amount){
    foreach(string stat in new[]{"pyro%","hydro%","cryo%","electro%","anemo%","geo%","dendro%"})
      Define(ModSignature.Panel,stat,amount,null,true);
  }
  internal void Prayer(){
    AfterTeamReady();
    var stack=g.N("stackGroup","在场叠层",n=>{n.Key="prayer";n.Max=4;});
    var initial=Op("max",g.Const(0),Op("min",g.Const(4),WeaponArg("stacks",0,"初始层数"),"限制初始层数"),"非负层数");
    var prep=g.N("skillRepeat","开局添加预置层数",n=>n.Num=1);
    g.Data(initial,prep,"count");
    g.Wire(Listen("begin"),prep);g.Wire(prep,StackAccess(stack,"addStack","预置一层"),"in","each");
    var count=StackAccess(stack,"stackCount","当前层数");
    var amount=Op("multiply",Refined(8,2,"每层元素伤害加成"),count,"元素伤害加成");
    AllElements(AsPercent(amount));
    var tick=Repeating(240,"每四秒检查场上角色");
    var on=g.N("equipBranch","持有者在前台");
    g.Wire(tick,on,"in","pulse");g.Data(Actor("isActive"),on,"test");
    g.Wire(on,StackAccess(stack,"addStack","获得一层"));
    g.Wire(Own("swapOut"),StackAccess(stack,"resetStacks","退场清层"));
  }
  internal void Hymn(){
    AfterTeamReady();
    const string key="冻结或星扩散强化";
    var layers=g.N("stackGroup","告真的蜜酿",n=>{n.Key="hymn";n.Max=3;n.Duration=600;n.Rotate=true;});
    var heal=Op("gt",Event("field.beforeDebt"),g.Const(0),"含溢出治疗量大于零");
    g.Wire(Own("heal",false,heal),StackAccess(layers,"addStack","治疗后独立计时"));
    var react=Listen("reaction");
    var match=Any(new[]{"frozen","stellarswirl"}.Select(tag=>g.N("eventKey",StackOptions.Reactions[tag],n=>n.Key=tag)));
    var boost=TimerStatus(key,300);boost.Hitlag=false;
    g.Wire(Test(react,match,"全队触发冻结或星扩散"),boost);
    var active=Op("gt",g.Query("status",key,"强化剩余帧"),g.Const(0),"强化未结束");
    var weight=When(active,Number(1.75,"强化倍率"),g.Const(1),"每层权重");
    var effective=Op("multiply",StackAccess(layers,"stackCount","独立层数"),weight,"加权层数");
    var hp=Op("multiply",effective,Refined(4,1,"每层生命值上限"),"总生命值加成");
    Define(ModSignature.Panel,"hp%",AsPercent(hp),null,true);
    var over=Op("subtract",NonExtraTotal("hp"),Number(40000,"转化起点"),"超出生命值");
    var units=Op("divide",Op("max",over,g.Const(0),"非负差额"),Number(1000,"每档生命值"),"转化档数");
    var limited=Op("min",units,Number(20,"转化档数上限"),"有效档数");
    var rate=Op("multiply",Refined(.4,.1,"每层每档攻击力"),effective,"每档总攻击力");
    var pct=AsPercent(Op("multiply",limited,rate,"场上角色攻击力加成"));
    var actual=Event("effectTarget");
    var front=FromEvent("isActive","本次受益者在前台",actual,"value");
    var attack=Definition(ModSignature.Panel,"atk%",pct,front,true);
    var receiver=g.N("bindMod","逐人判断场上状态",n=>{n.Text="mount";n.Who="team";n.Shared=true;n.Allowed=[];});
    g.Wire(bind,receiver);g.Wire(attack,receiver,ModifierNodes.AddSlot(receiver,"场上角色攻击力"),"effect");
  }
}
static partial class AtomicCatalog {
  static void PulseWeapons(Action<Recipe> add){
    add(new("weapon","aquasimulacra","常驻生命值，按持有者时钟周期判定附近的敌人，后台生效",false,[
      new("生命值上限",0,a=>a.Define(ModSignature.Panel,"hp%",a.Refined(16,4,"生命值上限"))),
      new("附近有敌人时增伤",0,a=>a.Aqua(),false)
    ]));
    add(new("weapon","lostprayertothesacredwinds","移动速度提升，每 240 帧检查前台叠加七元素伤害，切出时清零",false,[
      new("移动速度",0,a=>a.Panel("movespd%",10)),
      new("场上叠层",0,a=>a.Prayer())
    ]));
    add(new("weapon","whirlinghymn","治疗加成、治疗独立叠层，冻结或星扩散时强化，按生命值上限提高场上角色攻击力",false,[
      new("治疗加成",0,a=>a.Define(ModSignature.Panel,"heal",a.Refined(4,1,"治疗加成"))),
      new("告真的蜜酿",0,a=>a.Hymn())
    ]));
  }
}
