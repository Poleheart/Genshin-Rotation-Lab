namespace Rotation;

sealed partial class AtomicActors {
  // Each repeated charge is a fresh animation segment. Only the first
  // segment pays the wind-up and starts the 18-frame stamina clock.
  void MaidCharge(J pkg,StepData step){
    const string spin="女仆重击 · 持续旋转",debit="旋风女仆 · 体力计时",limit="重击五秒期限",ended="旋转已达上限";
    var g=new SkillCanvas("西风剑术 · 旋风与终结斩");
    g.Resource(spin,1);g.Resource(ended,1);
    var p=new AtomicEffects(g);
    var state=p.Actor("motionState");
    BlueprintNode Was(string k)=>g.Op("eq",state,p.StateMenu(k));
    var connected=AllTrue(g,Is(g,spin),Was("charge"));
    var third=AllTrue(g,Was("normal"),g.Op("eq",g.Query("normalIndex"),g.Const(3)));
    var enter=g.Choose(third,g.Const(45),g.Choose(Was("dash"),g.Const(44),g.Choose(Was("plunge"),g.Const(47),
      g.Choose(Was("charge"),g.Const(41),g.Const(56)))),"按前一个动作计算前摇");
    var wind=g.Choose(connected,g.Const(0),enter,"连续旋转免前摇");
    var force=g.Op("gt",Param(g,"final","直接终结","设为 1，直接发动终结斩。"),g.Const(0));
    var finish=g.Op("or",force,AllTrue(g,connected,Is(g,ended)),"主动终结或已达上限");
    var transition=g.Choose(connected,g.Const(13),g.Const(0),"从旋转转入终结斩");
    var pre=g.Op("add",wind,g.Choose(finish,transition,g.Const(36)),"终结斩起手帧");
    var queue=g.Op("add",wind,g.Choose(finish,g.Op("add",transition,g.Const(26)),g.Const(23)),"本段可衔接帧");
    var motion=g.Motion(step.Queue,new(step.Frames));
    motion.Timing.ChargeMode="free";pkg["actor"]["stamina"]=0;
    g.Data(connected,motion,"segmented");g.Data(queue,motion,"queue");
    BlueprintNode After(int at)=>g.Op("add",pre,g.Const(at));
    g.Data(After(108),motion,"length");
    foreach(var key in step.Frames.Keys){
      var frame=key switch{
        "attack"=>After(106),"walk"=>After(103),"skill" or "burst"=>After(63),
        "charge"=>g.Choose(finish,After(108),queue),_=>queue
      };
      g.Data(frame,motion,"after_"+key);
    }
    MaidBlow(g,g.Group("spin","旋转命中"),step.Hits[0],0,true);
    MaidBlow(g,g.Group("final","终结斩命中"),step.Hits[1],1,true);
    var active=AllTrue(g,p.Actor("isActive"),Was("charge"));
    var pulse=g.Group("pay","每 18 帧消耗旋转体力");
    var player=new AtomicEffects(pulse);
    var valid=AllTrue(pulse,Is(pulse,spin),pulse.Op("not",Is(pulse,ended)),player.Actor("isActive"),pulse.Op("eq",player.Actor("motionState"),player.StateMenu("charge")));
    var amount=Scale(pulse,pulse.Query("chargeStaminaFactor"),12,"本次体力消耗");
    var pay=pulse.Cmd("skillSpendStamina","旋转消耗",value:amount);
    var exhausted=pulse.Op("le",pulse.Query("stamina"),pulse.Const(0));
    var consume=If(pulse,exhausted,"体力耗尽",Steps(pulse,pulse.Set(ended,1),StopSample(pulse,debit)),pay);
    If(pulse,valid,"仍在持续重击中",consume,StopSample(pulse,debit));
    var cycle=Slot(g,debit,PulseTask(g,"持续重击 · 扣除体力",74,18,300,g.Invoke("pay"),true));
    g.Data(g.Op("add",wind,g.Const(18)),cycle,"first");
    var maximum=g.Timer(300,"五秒后自动终结",g.Set(ended,1),"owner",limit);
    var timed=If(g,g.Op("eq",Param(g,"no_limit","取消五秒上限","1 表示不限制总时间。"),g.Const(0)),"启用五秒上限",maximum);
    var start=Steps(g,g.Set(ended,0),g.Cmd("skillDropTask","重置时限",limit),cycle,timed);
    var begin=If(g,AllTrue(g,g.Op("not",connected),g.Op("not",finish)),"首次旋转",start);
    BlueprintNode Later(string name,BlueprintNode at,BlueprintNode next){
      var timer=g.Timer(23,name,If(g,active,"仍在本段重击中",next),"character");
      g.Data(at,timer,"delay");return timer;
    }
    // Same-frame world tasks run after character clocks. Let a shield
    // break or incoming hit already queued for this frame settle first.
    BlueprintNode Impact(string segment)=>g.Timer(0,"本帧战斗队列结算",g.Invoke(segment),"recast");
    var hit=If(g,g.Op("not",finish),"本段有旋转伤害",Later("旋转命中",queue,Impact("spin")));
    var stop=Later("终结斩前停止扣体力",pre,Steps(g,g.Set(spin,0),g.Cmd("skillDropTask","撤销总时限",limit),StopSample(g,debit)));
    var end=Later("终结斩",After(26),Impact("final"));
    g.Wire(g.Entry("开始本段重击","begin"),ChainParts(g,hit,stop,end,begin,g.Set(spin,1)));
    Install(pkg,"charge",g,step);
  }
}
