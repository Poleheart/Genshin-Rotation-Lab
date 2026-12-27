namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode SkyCanFire(SkillCanvas g)=>AllTrue(g,Is(g,SkyFree),g.Op("not",Has(g,SkyCancel)));
  void SkyBarrage(SkillCanvas g){
    var list=new List<BlueprintNode>{g.Entry("消耗倾落效果","change",variable:SkyArrow),g.Set(SkyFree,0),HaltStatus(g,SkyCancel,20)};
    foreach(var f in new[]{16,18,21,25}){
      var h=Spell(1,0,"anemo",1,f+30,0,snapshot:f,center:"primary",kind:"none",icd:"pair")
        with{IcdTag="WandererA4",IcdGroup="WandererA4"};
      var rate=g.Choose(Is(g,SkyC1),g.Const(.6),g.Const(.35),"一命 · 风矢伤害");
      list.Add(ActionHit(g,"梦迹一风 · 风矢",h,"untyped","风矢",rate:rate));
    }
    g.Chain([..list]);
  }
  static void SkyMovement(J pkg,bool dash){
    var g=new SkillCanvas(dash?"优风倾姿 · 地面与空中冲刺":"优风倾姿 · 空中上升");
    SkyVars(g);
    var m=g.Motion(5,dash?new(){["attack"]=21,["charge"]=21,["skill"]=5,["dash"]=22,["jump"]=22,["walk"]=22}
      :new(){["attack"]=22,["charge"]=22,["skill"]=5,["burst"]=5,["dash"]=5,["walk"]=45});
    var air=Has(g,SkyFlight);
    if(dash){
      // Ground dash uses a full 21-frame lock including the jump transition.
      // The debit is queued one tick later than the common body movement.
      BlueprintNode Frames(int airborne)=>g.Choose(air,g.Const(airborne),g.Const(21));
      g.Data(Frames(24),m,"length");g.Data(Frames(5),m,"queue");
      foreach(var (k,v) in m.Timing.Cancel)if(v!=21)g.Data(Frames(v),m,"after_"+k);
      g.Data(g.Choose(air,g.Const(0),g.Const(18)),m,"stamina");g.Data(air,m,"ignoreDashCD");
      g.Data(g.Const(21,"落地冲刺扣除体力"),m,"dashCostDelay");
      var use=Steps(g,g.Add(SkyPoints,-15),g.Test(Same(g,SkyPoints,0),"空居力耗尽"),g.Add(SkyStop,1));
      g.Chain(g.Entry("冲刺","begin"),g.Test(air,"空中冲刺"),If(g,SkyCanFire(g),"倾落 · 无消耗并发射风矢",g.Add(SkyArrow,1),use));
    }else{
      var assist=new AtomicEffects(g).Actor("jumpAssist");
      g.Data(AllTrue(g,g.Op("not",air),assist),m,"defaultMove");
      BlueprintNode Jump(int airborne)=>g.Choose(air,g.Const(airborne),g.Const(60));
      g.Data(Jump(46),m,"length");g.Data(Jump(5),m,"queue");
      foreach(var (k,v) in m.Timing.Cancel)g.Data(Jump(v),m,"after_"+k);
      g.Wire(g.Entry("地面跳跃或空中上升","begin"),g.Test(air));
    }
    Bind(pkg,dash?"dash":"jump",g,dash?24:46);
  }
  static BlueprintNode SkyProc(SkillCanvas g){
    var can=AllTrue(g,Is(g,SkyA4),Same(g,SkyFree,0),g.Op("not",Has(g,SkyDraw)));
    var draw=DrawReal(g,"梦迹一风 · 本次判定");
    var roll=g.Op("le",draw,Scale(g,g.Get(SkyProb),.01),"首次 16%，未触发时提高 12%");
    var f=new AtomicEffects(g);
    var dash=g.Op("eq",f.Actor("motionState"),f.StateMenu("dash"),"正在冲刺");
    var ready=Steps(g,g.Set(SkyProb,16),g.Set(SkyFree,1),g.Test(AllTrue(g,dash,SkyCanFire(g))),g.Add(SkyArrow,1));
    return Steps(g,g.Test(can,SkyA4),HaltStatus(g,SkyDraw,6),draw,If(g,roll,"获得倾落",ready,g.Add(SkyProb,12)));
  }
  void SkyResponse(SkillCanvas g,BlueprintNode hit,BlueprintNode rate){
    var electric=AllTrue(g,Is(g,SkyColor("electro")),g.Op("not",Has(g,SkyEC)));
    var refund=Steps(g,g.Test(electric,"雷元素 · 恢复能量"),HaltStatus(g,SkyEC,12),g.Cmd("skillEnergy","恢复元素能量",SkyEC,.8));
    var orb=Steps(g,g.Test(g.Op("not",Has(g,SkyOrbs)),"两秒一次微粒"),HaltStatus(g,SkyOrbs,120),
      g.Cmd("skillParticle","产生风元素微粒",SkyOrbs,1,configure:n=>n.Element="anemo"));
    var effects=new List<BlueprintNode>{SkyProc(g),refund};
    if(rate!=null){
      var gain=AllTrue(g,g.Op("lt",g.Get(SkyPoints),g.Const(40)),g.Op("lt",g.Get(SkyRestores),g.Const(5)),g.Op("not",Has(g,SkyIcd)));
      var more=Steps(g,g.Test(gain,"空居力不足四十且本轮未达五次"),HaltStatus(g,SkyIcd,12),g.Add(SkyRestores,1),g.Add(SkyPoints,4));
      var h=Spell(1,0,"anemo",2,8,0,snapshot:8,center:"current",kind:"none",icd:"pair")
        with{IcdTag="WandererC6",IcdGroup="WandererC6"};
      var strike=ActionHit(g,SkyC6,h,"normal","追加空居不生断",rate:Scale(g,rate,.4,"原倍率的 40%"));
      effects.Add(If(g,AllTrue(g,Is(g,SkyC6),Is(g,SkyPoints)),SkyC6,Seq(g,more,strike)));
    }
    effects.Add(orb);
    FirstResponse(g,hit,If(g,Has(g,SkyFlight),"命中时仍在优风倾姿",ChainParts(g,[..effects])));
  }
}
