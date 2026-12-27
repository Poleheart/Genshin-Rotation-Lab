namespace Rotation;

sealed partial class AtomicActors {
  void GradientCharge(J pkg){
    const string special="本次递变聚爆",rounds="本次剩余段数";
    const int maxShots=ActionArguments.GradientLimit;
    var root=Move("重击 · "+Gradient,48);DetectorVars(root);
    foreach(string key in new[]{special,rounds})root.Resource(key,key==special?1:maxShots,0,false,true);
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var can=CanDetonate(root);
    var pressed=Param(root,"hold","持续连射","1 长按至信标耗尽或炉心结束，至多 500 段。默认使用一枚信标。");
    var manual=Param(root,"count","连射段数","1 至 500 指定最多消耗几枚信标。0 采用长按设置。");
    var hold=root.Op("eq",pressed,root.Const(1));
    var count=root.Choose(root.Op("gt",manual,root.Const(0)),root.Op("min",manual,root.Const(maxShots)),root.Choose(hold,root.Const(maxShots),root.Const(1)));
    var length=root.Choose(can,root.Op("add",root.Const(24),Scale(root,count,24,"每段 24 帧")),root.Const(48),"预计重击时长");
    root.Data(length,motion,"length");root.Data(root.Op("subtract",length,root.Const(1)),motion,"queue");
    root.Data(root.Const(0,"按连射结束帧更新衔接"),motion,"liveShift");
    root.Data(root.Choose(can,root.Const(0,"递变聚爆免体力"),Ratio(root,0,5,"常规重击消耗")),motion,"stamina");
    var g=root.Group("fire","消耗一枚信标 · 先检查连射结束再判定六命");
    var series=root.N("skillCycle","信标连射 · 首段第 36 帧，之后每 24 帧",n=>{
      n.Text="replace";n.Duration=0;n.Delay=36;n.Num=24;n.Max=maxShots;n.PerCast=true;n.KeepOrder=true;
    });
    root.Data(count,series,"count");root.Wire(series,root.Invoke("fire"),"in","pulse");
    var begin=Steps(root,root.Set(special,1),root.Write(rounds,count),root.Set(Firing,1),series);
    root.Chain(root.Entry("重击起手","begin"),If(root,can,"处于过载且持有信标",begin,root.Set(special,0)));
    foreach(var ev in new[]{"end","cancel"})root.Chain(root.Entry(ev=="end"?"重击结束":"重击取消",ev),root.Set(Firing,0),root.Set(special,0));
    var q=root.Cue("hit","普通重击或聚爆首击",24,false);
    If(q,Is(q,special),"首段雷元素伤害",
      Hit(q,Gradient,"charge","electro",Ratio(q,0,9,"递变聚爆首段")),
      Hit(q,"重击","charge","electro",Ratio(q,0,4,"普通重击")));
    var firing=g.Op("and",Is(g,special),Is(g,Firing),"处于本次连射中");
    BlueprintNode Finish(){
      var frames=g.Op("add",g.Query("actionAge"),g.Const(12),"连射结束后收招");
      var stop=g.Cmd("skillResizeAction","更新收招与排队时点",value:frames);
      g.Data(g.Op("subtract",frames,g.Const(1)),stop,"icd");
      return Steps(g,g.Set(Firing,0),g.Set(special,0),stop);
    }
    var terminate=If(g,g.Op("not",AllTrue(g,Is(g,rounds),CanDetonate(g))),"本次最后一枚",Finish());
    var roll=DrawReal(g,"消耗后独立判定");
    var chance=Param(g,"c6","六命必定返还","1 使本次重击的六命信标创造概率从 34% 提至 100%。六命以下无效。");
    chance.MenuId=MenuCatalog.ChanceMode;
    var force=g.Op("eq",chance,g.Const(1));
    var refund=If(g,Is(g,DetectorSix),"六命 · 消耗后有概率创造一枚",
      If(g,force,"本次重击必定创造一枚",g.Add(CreatedSignal,1),
        Steps(g,roll,g.Test(g.Op("lt",roll,g.Const(.34)),"34% 概率"),g.Add(CreatedSignal,1))));
    var pay=Steps(g,g.Add(Beacon,-1),g.Add(rounds,-1),DetectorStar(g,Gradient,Ratio(g,0,10,"每枚信标的精通倍率"),false));
    var spend=ChainParts(g,pay,SignalSpent(g,g.Const(1)),terminate,refund);
    If(g,firing,"连射尚未结束",If(g,CanDetonate(g),"本段仍可消耗信标",spend,Finish()));
    Bind(pkg,"charge",root,48,elemental:true);
  }
}
