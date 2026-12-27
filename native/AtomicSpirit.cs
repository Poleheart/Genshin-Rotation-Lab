namespace Rotation;

sealed partial class AtomicActors {
  const string Spirit="灵使形态",SpiritCD="灵使 · 再次化形间隔",SpiritBlock="灵使 · 正在化形",SpiritMode="本次重击化形";
  static BlueprintNode SpiritReady(SkillCanvas g)=>
    g.Op("not",g.Op("or",Has(g,SpiritCD),Has(g,SpiritBlock)),null,"可以进入灵使形态");
  static BlueprintNode SpiritLock(SkillCanvas g,string k,BlueprintNode duration=null){
    var node=g.Cmd("skillActionLock",ActorOps.ActionNames[k]+(duration==null?" · 解除限制":" · 进入限制"),Spirit,
      configure:n=>{n.Duration=duration==null?0:600;n.HitTag=k;n.Hitlag=true;});
    if(duration!=null)g.Data(duration,node,"duration");return node;
  }
  static BlueprintNode SpiritExit(SkillCanvas g){
    var reduction=g.Choose(HasAsc(g,4),g.Op("min",Scale(g,g.Query("em"),.0002),g.Const(.2)),g.Const(0),"突破四阶缩短冷却");
    var cd=g.Op("floor",Scale(g,g.Op("subtract",g.Const(1),reduction),240),null,"灵使形态冷却帧");
    var start=Status(g,SpiritCD,240);g.Data(cd,start,"duration");
    return Steps(g,Status(g,Spirit,0),Status(g,SpiritBlock,0),SpiritLock(g,"dash"),SpiritLock(g,"jump"),start);
  }
  void SpiritCharge(J pkg){
    var g=new SkillCanvas("重击 · 灵使形态");
    g.Resource(SnowC1,1);g.Resource(SpiritMode,1,0,false,true);
    var basic=new Dictionary<string,int>{{"attack",67},{"charge",68},{"skill",67},{"burst",67},{"dash",67},{"jump",67},{"swap",67},{"walk",68}};
    var form=new Dictionary<string,int>{{"attack",61},{"charge",63},{"skill",63},{"burst",63},{"dash",64},{"jump",49},{"swap",49},{"walk",64}};
    var m=g.Motion(49,basic);m.Timing.DirectCharge=true;m.Timing.LiveCancel=true;
    var ready=SpiritReady(g);
    g.Data(g.Choose(ready,g.Const(0),g.Const(50),"化形时免除重击消耗"),m,"stamina");
    g.Data(g.Choose(ready,g.Const(64),g.Const(68),"动作总帧"),m,"length");
    g.Data(g.Choose(ready,g.Const(49),g.Const(67),"排队帧"),m,"queue");
    var transforming=Is(g,SpiritMode);
    foreach(var (k,v) in basic){
      var regular=k=="charge"?g.Choose(ready,g.Const(67),g.Const(v),"形态冷却结束可提前一帧"):g.Const(v);
      g.Data(g.Choose(transforming,g.Const(form[k]),regular,ActorOps.ActionNames[k]+"衔接"),m,"after_"+k);
    }
    var start=g.Entry("开始重击","begin");
    var hit=Spell(0,0,"dendro",2.8,73,0,snapshot:68,center:"primary",kind:"none") with{Shape="box",Length=8};
    var cast=ActionHit(g,"普通重击",hit,"charge","重击");
    g.Chain(start,g.Write(SpiritMode,g.Choose(ready,g.Const(1),g.Const(0))),If(g,Is(g,SpiritMode),"化形或普通重击",HaltStatus(g,SpiritBlock,1000),cast));
    var begin=g.Cue("deer","进入灵使形态",49,true,"shape","重击 · 化形");
    var duration=begin.Choose(Is(begin,SnowC1),begin.Const(900),begin.Const(600),"灵使形态持续帧");
    var enter=HaltStatus(begin,Spirit,600);begin.Data(duration,enter,"duration");
    var timeout=begin.Timer(600,"自然结束",If(begin,Has(begin,SpiritBlock),"仍处于灵使形态",SpiritExit(begin)),"character");
    begin.Data(duration,timeout,"delay");
    begin.Chain(begin.Test(Is(begin,SpiritMode),"本次重击化形"),enter,SpiritLock(begin,"dash",duration),SpiritLock(begin,"jump",duration),timeout);
    var use=Watch(g,"action","执行动作");
    var action=FieldNumber(g,use,"kind","执行的动作");
    var keep=g.Op("or",g.Op("eq",action,g.Const(9,"跳跃")),g.Op("eq",action,g.Const(11,"行走")),"行走或跳跃保持形态");
    g.Chain(use,g.Test(OwnSource(g,use)),g.Test(Has(g,Spirit)),g.Test(g.Op("not",keep),"其他动作解除形态"),SpiritExit(g));
    g.Chain(g.Entry("退场","swap"),g.Test(Has(g,Spirit)),SpiritExit(g));
    g.Wire(g.Entry("初始化抗打断","init"),StancePoise(g,Spirit,80));
    Bind(pkg,"charge",g,68,elemental:true);
  }
}
