namespace Rotation;

sealed partial class AtomicActors {
  static void MoonJump(J pkg){
    var g=new SkillCanvas("哥伦比娅 · 跳跃");
    var actor=new AtomicEffects(g);
    var dash=g.Op("eq",actor.Actor("motionState"),actor.StateMenu("dash"),"从冲刺起跳");
    var t=g.Choose(dash,g.Const(52),g.Const(48),"落地衔接帧");
    var motion=g.Motion(48,new());
    g.Data(actor.Actor("jumpAssist"),motion,"defaultMove");
    g.Data(t,motion,"length");g.Data(t,motion,"queue");
    g.Wire(g.Entry("普通跳跃","begin"),PhaseMark(g,"跳跃","J"));
    Bind(pkg,"jump",g,48);
  }
  void MoonCleanse(J pkg){
    const string special="本次重击 · 月露涤荡";
    var g=new SkillCanvas("重击 · 月露涤荡");
    g.Resource(special,1,0,false,true);
    var regular=new Dictionary<string,int>{{"attack",94},{"charge",101},{"skill",57},{"burst",57},{"dash",57},{"jump",57},{"swap",57},{"walk",99}};
    var lunar=new Dictionary<string,int>{{"attack",82},{"charge",80},{"skill",43},{"burst",43},{"dash",43},{"jump",43},{"swap",43},{"walk",124}};
    var m=g.Motion(43,regular);
    m.Timing.LiveCancel=true;m.Timing.DirectCharge=true;
    var dew=g.Op("gt",g.Query("dew"),g.Const(0),"还有草露");
    g.Data(g.Choose(dew,g.Const(0),g.Const(50),"消耗草露时免除体力消耗"),m,"stamina");
    g.Data(g.Choose(dew,g.Const(124),g.Const(101),"重击总帧数"),m,"length");
    g.Data(g.Choose(dew,g.Const(43),g.Const(57),"允许下一动作排队"),m,"queue");
    var bloom=Is(g,special);
    foreach(var (key,v) in regular){
      var f=g.Const(lunar[key]);
      if(key=="charge")f=g.Choose(dew,f,g.Const(89),"消耗最后一枚草露后多等九帧");
      g.Data(g.Choose(bloom,f,g.Const(v),ActorOps.ActionNames[key]+"衔接"),m,"after_"+key);
    }
    var fromNormal=g.Op("gt",g.Query("priorAction","attack","上一动作为普攻"),g.Const(0));
    var fromCharge=g.Op("gt",g.Query("priorAction","charge","上一动作为重击"),g.Const(0));
    BlueprintNode At(bool moon,int frame){
      var shift=g.Choose(fromNormal,g.Const(moon?-5:-2),g.Choose(fromCharge,g.Const(3),g.Const(moon?12:15)),"前摇修正");
      return g.Op("add",g.Const(frame),shift,"本次重击的实际帧");
    }
    var standard=Spell(0,0,"hydro",3.5,0,0,center:"primary",kind:"none");
    var hit=ActionHit(g,"重击",standard,"charge","重击",snapshotFrames:At(false,57));
    var enhanced=Spell(0,1,"dendro",3.3,0,0,0,center:"primary",kind:"none") with{Scaling="hp",IgnoreDefense=1};
    var shots=new[]{50,58,80}.Select((at,i)=>ActionHit(g,"月露涤荡 · 第 "+(i+1)+" 击",enhanced,"lunarbloom","月绽放",snapshotFrames:At(true,at))).ToArray();
    var consume=g.Timer(43,"消耗草露",g.Cmd("skillConsumeDew","消耗一枚草露",fallback:1),"independentCharacter");
    g.Data(At(true,43),consume,"delay");
    g.Chain(g.Entry("重击起手","begin"),g.Write(special,g.Choose(dew,g.Const(1),g.Const(0))),
      If(g,bloom,"月露涤荡或普通重击",Steps(g,shots[0],shots[1],shots[2],consume),hit));
    Bind(pkg,"charge",g,124,elemental:true);
  }
}
