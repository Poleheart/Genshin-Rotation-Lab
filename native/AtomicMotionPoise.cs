namespace Rotation;

sealed partial class AtomicActors {
  // The stance remains an ordinary live modifier on the corresponding action
  // graph. Sampling motion state makes early swaps and cancels release it.
  static void MotionPoise(SkillCanvas g,string state,int reduction,bool held=false,BlueprintNode complete=null,BlueprintNode window=null){
    var effects=new AtomicEffects(g);
    var moving=g.Op("eq",effects.Actor("motionState"),effects.StateMenu(state),"当前正在施放");
    var gate=held?g.Op("and",moving,g.Op("gt",g.Query("priorArg","hold","当前动作长按参数"),g.Const(0)),"仅长按瞄准期间"):moving;
    if(window!=null)gate=g.Op("and",gate,window,"抗打断窗口尚未结束");
    var label=ActorLibrary.SlotName(state);
    var bind=StancePoise(g,label,reduction,gate);
    g.Chain(g.Entry("初始化动作抗打断","init"),bind);
    if(complete!=null)
      g.Wire(bind,StancePoise(g,label+" · 命座强化",100,g.Op("and",gate,complete,"已解锁强化抗打断")));
  }
  void CastPoise(SkillCanvas root,string slot){
    switch(id,slot){
      case ("sayu","skill"):MotionPoise(root,slot,70);break;
      case ("lynette","skill"):MotionPoise(root,slot,80);break;
      case ("linnea","skill"):MotionPoise(root,slot,85);break;
      case ("alyosha","skill"):{
        var release=HunterRelease(root,true);
        var aiming=AllTrue(root,root.Op("gt",release,root.Const(0)),root.Op("ge",release,new AtomicEffects(root).Actor("motionFrames"),"尚在瞄准"));
        MotionPoise(root,slot,50,window:aiming);break;
      }
      case ("illuga","skill"):MotionPoise(root,slot,50,true);break;
      case ("navia" or "chevreuse","skill"):MotionPoise(root,slot,85,true);break;
      case ("shenhe" or "nahida" or "venti" or "zhongli" or "arlecchino" or "nicole" or "beidou" or "yunjin","skill"):
      case ("fischl","burst"):MotionPoise(root,slot,100);break;
      case ("dehya","burst"):
        var fx=new AtomicEffects(root);
        var casting=root.Op("eq",fx.Actor("motionState"),fx.StateMenu("burst"),"爆发起手");
        var boxing=AllTrue(root,HasFront(root),root.Op("or",LionBoxing(root),Is(root,LionPunchPending),"末拳已排入时延续抗打断"));
        root.Wire(root.Entry("炎啸狮子咬 · 抗打断","init"),StancePoise(root,LionTime,100,root.Op("or",casting,boxing)));
        break;
      case ("ifa","skill"):root.Wire(root.Entry("初始化抗打断","init"),StancePoise(root,"夜魂加持",50,Night(root)));break;
      case ("zibai","skill"):root.Wire(root.Entry("初始化抗打断","init"),StancePoise(root,MoonPhase));break;
    }
  }
}
