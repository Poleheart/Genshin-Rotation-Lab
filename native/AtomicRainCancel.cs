namespace Rotation;

sealed partial class AtomicActors {
  const string WaterReady="进入衡平推裁前的换人就绪帧",WaterChannel="本次是衡平推裁",
    WaterCut="衡平推裁提前结束，须先接战技、爆发、冲刺或跳跃";
  static BlueprintNode WaterWait(SkillCanvas g,BlueprintNode value)=>g.Cmd("skillSwapWait","设置衡平推裁换人等待",value:value,configure:n=>n.Shared=true);
  static BlueprintNode WaterGate(SkillCanvas g,bool block){
    return Steps(g,new[]{"attack","charge","walk","swap"}.Select(key=>g.Cmd("skillActionLock",
      (block?"禁止":"允许")+"衔接"+ActorOps.ActionNames[key],WaterCut,configure:n=>{n.HitTag=key;n.Duration=block?36000:0;})).ToArray());
  }
  static void WaterRecovery(SkillCanvas root){
    root.Resource(WaterReady,72000,0,false,true);root.Resource(WaterChannel,1,0,false,true);
    var ev=Watch(root,"animation","离开衡平推裁");
    var state=new AtomicEffects(root);
    var cancel=new[]{"skill","burst","dash","jump"}.Select(k=>state.StateIs(ev,"nextState",k)).Aggregate((a,b)=>root.Op("or",a,b));
    var leave=AllTrue(root,OwnSource(root,ev),state.StateIs(ev,"prevState","charge"),cancel,Is(root,WaterChannel));
    var extra=root.Op("subtract",root.Get(WaterReady),root.Clock("frame"),"原有换人冷却剩余帧");
    var wait=WaterWait(root,root.Op("max",extra,root.Const(0)));
    root.Chain(ev,root.Test(leave,"通过战技、爆发、冲刺或跳跃结束喷射"),wait,WaterGate(root,false));
    var broken=root.Entry("韧性耗尽 · 停止蓄力与喷射","poiseBreak");
    var stop=Slot(root,WaterDrain,root.N("skillStopCycle","破韧时停止衡平推裁扣血"));
    var restore=WaterWait(root,root.Op("max",extra,root.Const(0)));
    root.Chain(broken,root.Test(Is(root,WaterChannel),"本次已开始衡平推裁"),restore,root.Set(WaterChannel,0),stop,WaterGate(root,false));
  }
  static BlueprintNode WaterBegin(SkillCanvas g){
    var ready=g.Op("add",g.Clock("frame"),g.Query("swapCD"),"原有换人就绪时刻");
    var span=g.Op("add",g.Get(WaterDelay),g.Get(WaterLength),"蓄力与喷射总时长");
    return Steps(g,g.Set(WaterChannel,1),g.Write(WaterReady,ready),WaterWait(g,g.Op("add",span,g.Const(27,"喷射后的换人等待"))));
  }
}
