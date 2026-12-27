namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode TrainingRecover(SkillCanvas g){
    var precise=g.Choose(Is(g,TKRestore),g.Const(4),g.Const(1),"强化恢复或通常恢复");
    var a1=g.Choose(g.Op("and",Is(g,TKA1),Has(g,Training)),precise,g.Const(0),"标准动作恢复");
    var c4=g.Op("add",g.Choose(Is(g,TKReserve),g.Const(4),g.Const(0)),Scale(g,g.Get(TKOverflow),.5),"队友爆发加上上次溢出的一半");
    var recover=g.Op("add",Scale(g,g.Get(TKTravel),.67,"移动距离转为夜魂值"),g.Op("add",a1,g.Choose(Is(g,TKC4),c4,g.Const(0))));
    var reset=If(g,g.Op("and",Is(g,TKA1),Has(g,Training)),TKA1,g.Set(TKRestore,0));
    var use=If(g,Is(g,TKReserve),"消耗一次额外恢复",g.Add(TKReserve,-1));
    var overflow=g.Op("max",g.Const(0),g.Op("subtract",g.Op("add",g.Query("nightPoints"),g.Get(TKGain)),g.Query("nightLimit")),"超过上限的部分");
    var buff=AttackBuff(g,TKC6,"dmg%","any",g.Const(.25),180);Target(g,buff,"active");
    var six=If(g,g.Op("and",Is(g,TKC6),Is(g,TKOverflow)),"溢出时强化当前场上角色",buff);
    var heal=Healing(g,"热身效应",Scale(g,g.Query("atk"),.6),"active",Given(g));
    var care=If(g,AllTrue(g,g.Op("ge",g.Get(TKGain),g.Const(1)),Has(g,TKWarm),g.Op("not",Has(g,TKHeal))),"至少恢复一点时治疗",Steps(g,heal,HaltStatus(g,TKHeal,168)));
    var refund=g.Cmd("skillNightGive","恢复夜魂值",value:g.Get(TKGain));
    var action=ChainParts(g,reset,use,g.Write(TKOverflow,overflow),six,refund,care);
    return Steps(g,g.Test(Has(g,TKBurst),"动能标示持续中"),g.Write(TKGain,recover),g.Set(TKTravel,0),action);
  }
  void KineticMeter(SkillCanvas root,CastData p){
    TrainingVars(root);
    root.Resource(TKTravel,99999).Real=true;root.Resource(TKBonus,100000).Real=true;
    root.Resource(TKOverflow,150000).Real=true;root.Resource(TKGain,150000).Real=true;
    root.Resource(TKReserve,2);root.Resource(TKUsed,1);
    var moved=Watch(root,"movement","队伍移动距离");
    root.Chain(moved,root.Test(AllTrue(root,Has(root,TKBurst),root.Op("not",OwnSource(root,moved))),"其他队员的移动"),
      root.Change(TKTravel,FieldNumber(root,moved,"amount","移动距离")));
    var other=Watch(root,"burst","其他队员施放元素爆发");
    var valid=AllTrue(root,Is(root,TKC4),Has(root,TKBurst),root.Op("not",OwnSource(root,other)),root.Op("not",Is(root,TKUsed)));
    root.Chain(other,root.Test(valid,"四命 · 本轮首次触发"),root.Set(TKUsed,1),root.Set(TKReserve,2));
    var current=root.Choose(Has(root,TKBurst),root.Get(TKBonus),root.Const(0),"动能标示生效期间");
    var buff=GiveStat(root,TKBurst,"atk",current,0,"active");buff.Shared=true;
    root.Wire(root.Entry("场上角色的额外攻击力","init"),buff);
    var g=root.Cue("meter",Title(2),0,false,"start","动能标示");
    var attack=ActionHit(g,Title(2),p.Hits[0],"burst","元素爆发");
    var start=g.Timer(40,"第 40 帧恢复 15 点夜魂",If(g,Night(g),"已经处于夜魂加持",g.Cmd("skillNightGive","恢复夜魂",fallback:15),TrainingEnter(g,15)),"independent");
    var train=If(g,g.Op("and",Is(g,TKC2),Is(g,TKA1)),TKC2,HaltStatus(g,Training,900));
    var field=HaltStatus(g,TKBurst,720);
    var span=g.Choose(Is(g,TKC6),g.Const(900),g.Const(720),"六命延长三秒");
    g.Data(span,field,"duration");
    var end=g.Timer(720,"动能标示退场时结束夜魂加持",If(g,Is(g,TKOpen),"本轮未提前结束",TrainingEnd(g)),"character");
    g.Data(span,end,"delay");
    var ns=g.Query("nightPoints");
    var rate=g.Choose(g.Op("lt",ns,g.Const(42)),Scale(g,ns,.005,"每点夜魂值转化 0.5%"),g.Const(.27),"达到 42 点时转化 27%");
    var amount=g.Op("multiply",new AtomicEffects(g).NonExtraTotal("atk"),rate,"伊安珊非额外攻击力转化");
    var max=g.Op("min",amount,Ratio(g,2,0,"攻击力提升上限"));
    var update=Steps(g,g.Test(Has(g,TKBurst),"动能标示持续中"),g.Write(TKBonus,max));
    var recalc=PulseTask(g,"每 18 帧更新攻击力",18,18,50,update,true);
    var every=PulseTask(g,"每秒恢复夜魂",60,60,16,TrainingRecover(g));
    var reset=Steps(g,g.Set(TKOpen,1),g.Set(TKOverflow,0),g.Set(TKTravel,0),g.Set(TKUsed,0),g.Set(TKReserve,0));
    ChainParts(g,attack,start,train,reset,field,end,g.Write(TKBonus,max),recalc,every);
  }
}
