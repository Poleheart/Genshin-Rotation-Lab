namespace Rotation;

sealed partial class AtomicEffects {
  internal void Epochal(){
    const string sparks="星火",left="星火 · 保留帧数";
    g.Resource(sparks,2,0,false);
    g.Resource(left,36000,0,false);
    var count=g.Get(sparks);
    var lit=Op("gt",count,g.Const(0),"不灭明光生效");
    var first=g.N("equipBranch","已有星火时沿用原计时");
    g.Data(lit,first,"test");
    foreach(string signal in new[]{"normal","skill","burst"})
      g.Wire(Own(signal,true),first);
    var gain=g.Add(sparks,1);
    g.Wire(first,gain);
    var prime=g.Set(sparks,1);
    g.Wire(first,prime,"in","else");

    var interval=Number(180,"每消耗一枚所需的前台帧数");
    var saved=g.Get(left);
    var delay=When(Op("gt",saved,g.Const(0),"切出时保留了计时"),saved,interval,"距下次熄灭帧数");
    var clock=g.N("skillCycle","每满三秒消耗一枚",n=>{n.Text="replace";n.Num=180;n.Delay=180;n.Max=1200;n.Duration=0;});
    g.Data(interval,clock,"interval");g.Data(delay,clock,"first");
    g.Wire(prime,clock);
    g.Wire(Own("swapIn",false,lit),clock);
    g.Wire(clock,g.Set(left,0));
    var spend=g.Add(sparks,-1);
    g.Wire(clock,spend,"in","pulse");
    var empty=Test(spend,Op("not",lit,null,"已全部熄灭"),"没有星火时停表");
    var stop=g.N("skillStopCycle","停止星火计时");
    g.Wire(clock,stop,"slot","ref");g.Wire(empty,stop);

    var read=g.N("skillCycleRead","读取星火计时");
    g.Wire(clock,read,"slot","ref");
    var store=g.N("skillWrite","切出时保存剩余帧",n=>n.Stack=left);
    g.Wire(read,store,"value","next");
    g.Chain(Own("swapOut",false,lit),store,stop);

    var ice=g.N("eventElement","冰元素伤害",n=>n.Element="cryo");
    var valid=All(lit,ice);
    var baseCrit=Percent(20,"冰元素伤害暴击率");
    var more=Percent(20,"星烁反应额外暴击率");
    var both=AsPercent(Op("add",baseCrit,more,"星烁冰伤暴击率"));
    var critical=When(Tag("stellarconduct","stellarswirl"),both,baseCrit,"区分普通冰伤与星烁冰伤");
    Define(ModSignature.Attack,"cr",AsPercent(critical),valid,true);
    Define(ModSignature.Contributor,"cr",both,All(valid,Tag("reactionstellarswirl")),true);
    g.Observe(sparks,count);
  }
}