namespace Rotation;

sealed partial class AtomicActors {
  static string LoadedSlot(int i)=>"本轮追影弹 · 第 "+i+" 枚";
  static readonly int[] SpiritRegular=[21,38,56,70,91,108],SpiritQuick=[14,28,42,55,69,83],SpiritInstant=[1,2,2,3,3,4];
  static BlueprintNode SpiritRequest(SkillCanvas g)=>Param(g,"bullets","装填数量","夜魂加持时装填 1 至 6 枚再击发。默认 6，六命快速装填触发时必须为 6。",6);
  static BlueprintNode RifleLead(SkillCanvas g){
    var f=new AtomicEffects(g);
    var state=f.Actor("motionState");
    var ready=new[]{"normal","aim","skill","burst"}.Select(k=>g.Op("eq",state,f.StateMenu(k))).Aggregate((a,b)=>g.Op("or",a,b));
    return g.Choose(ready,g.Const(0),g.Const(11),"此前动作影响装填准备");
  }
  static BlueprintNode RifleTime(SkillCanvas g,int i,BlueprintNode fast){
    var usual=g.Choose(Is(g,ShadowC6),g.Const(SpiritQuick[i]),g.Const(SpiritRegular[i]),"六命缩短读条");
    return g.Choose(fast,g.Const(SpiritInstant[i]),usual,"快速装填第 "+(i+1)+" 发");
  }
  static BlueprintNode RifleLength(SkillCanvas g,BlueprintNode lead,BlueprintNode fast){
    var count=SpiritRequest(g);var t=RifleTime(g,0,fast);
    for(int i=1;i<6;i++)t=g.Choose(g.Op("ge",count,g.Const(i+1)),RifleTime(g,i,fast),t);
    return g.Op("add",lead,t,"含起手帧的装填时间");
  }
  static void RifleMotion(SkillCanvas g,StepData plain,StepData full){
    FlagInputs(g,ShadowC2,ShadowC6);
    g.Resource(SpiritLead,11,0,false,true);g.Resource(SpiritNow,150,0,false,true);
    g.Resource(SpiritCount,6,0,false,true);g.Resource(SpiritLoad,1,0,false,true);
    g.Resource(SpiritFlare,1,0,false,true);
    for(int i=2;i<=6;i++){g.Resource(BulletKey(i),200);g.Resource(LoadedSlot(i),200,0,false,true);}
    var m=g.Motion(full.Queue,new(full.Frames));
    var hold=ArrowLevel(g,1,false);var charged=g.Op("eq",hold,g.Const(1));
    var count=SpiritRequest(g);var max=g.Op("eq",count,g.Const(6));
    var instant=Has(g,SpiritFast);
    var valid=AllTrue(g,g.Op("ge",count,g.Const(1)),g.Op("le",count,g.Const(6)),
      g.Op("or",max,g.Op("not",instant),"快速装填必须装满"));
    var ready=g.Op("or",charged,g.Op("eq",hold,g.Const(0)));
    g.Data(g.Op("or",g.Op("and",Night(g),valid),g.Op("and",g.Op("not",Night(g)),ready)),m,"canStart");
    BlueprintNode Ground(string k){
      int At(StepData s)=>k=="length"?s.Length:k=="queue"?s.Queue:s.Frames.GetValueOrDefault(k,s.Length);
      return g.Choose(charged,g.Const(At(full)),g.Const(At(plain)),"未蓄力或满蓄力");
    }
    var duration=RifleLength(g,RifleLead(g),instant);
    BlueprintNode Fly(string k)=>k=="queue"?g.Const(1):k=="length"?g.Op("add",duration,g.Const(59)):
      g.Op("add",g.Get(SpiritNow),g.Const(k switch{"aim"=>18,"burst"=>14,"dash"=>0,_=>19}),"装填与收尾");
    SpiritRecovery(g,m,"aim",full.Length,full.Queue,full.Frames,new(){["aim"]=18,["burst"]=14,["dash"]=0},167,1,Ground,Fly);
  }
  void RifleAim(J pkg,Dictionary<string,StepData> extra){
    var root=new SkillCanvas("多重瞄准与蓄力射击");
    var zero=extra["aim0"];var one=extra["aim1"];
    RifleMotion(root,zero,one);
    ArrowShots(root.Group("aim0","未蓄力射击"),zero,0);
    ArrowShots(root.Group("aim1","满蓄力瞄准射击"),one,1);
    Reload(root.Group("reload","下一轮弹仓"),false);
    RifleVolley(root);
    root.Chain(root.Entry("夜魂中断时击发已装填弹丸","change",variable:SpiritForce),
      root.Test(Is(root,SpiritAim)),root.Timer(10,"十帧后强制出膛",root.Invoke("fire"),"independentCharacter"));
    var g=root.Cue("start","选择射击方式",0,false,"hits","瞄准射击");
    var ground=If(g,g.Op("eq",ArrowLevel(g,1,false),g.Const(1)),"满蓄力射击",g.Invoke("aim1"),g.Invoke("aim0"));
    var fill=new List<BlueprintNode>{g.Set(SpiritAim,1),g.Write(SpiritLead,RifleLead(g)),
      g.Write(SpiritLoad,g.Choose(Has(g,SpiritFast),g.Const(1),g.Const(0))),Status(g,SpiritFast,0)};
    for(int i=2;i<=6;i++)fill.Add(g.Write(LoadedSlot(i),g.Get(BulletKey(i))));
    fill.Add(g.Invoke("reload"));fill.Add(g.Write(SpiritNow,RifleLength(g,g.Get(SpiritLead),Is(g,SpiritLoad))));
    var flow=new List<BlueprintNode>{Steps(g,[..fill])};
    var requested=SpiritRequest(g);
    for(int i=0;i<6;i++){
      string key="load"+i;var sub=root.Group(key,"装填第 "+(i+1)+" 发");
      var scan=sub.N("readScan","检查装填时的瞄准框",n=>n.Text="load");
      var visible=sub.Op("gt",NumberOf(sub,scan,"框内敌人数"),sub.Const(0));
      var canLoad=sub.Op("or",sub.Op("not",scan),visible,"未启用试验或框内有目标");
      var loaded=new List<BlueprintNode>{sub.Test(Is(sub,SpiritAim),"尚未击发"),sub.Test(canLoad,"满足装填条件"),sub.Add(SpiritCount,1)};
      if(i!=0){
        var next=sub.Const(0,"首枚为风元素");
        for(int j=2;j<=i+1;j++)next=sub.Choose(Same(sub,SpiritCount,j),sub.Get(LoadedSlot(j)),next,"检查第 "+j+" 枚");
        var match=AllTrue(sub,Is(sub,ShadowC6),HasAsc(sub,1),sub.Op("gt",next,sub.Const(0)),sub.Op("not",Has(sub,SpiritIcd)));
        loaded.Add(If(sub,match,ShadowC6,Steps(sub,HaltStatus(sub,SpiritIcd,180),HaltStatus(sub,SpiritFast,180))));
      }
      Steps(sub,[..loaded]);
      var time=g.Op("add",g.Get(SpiritLead),RifleTime(g,i,Is(g,SpiritLoad)));
      var timer=g.Timer(SpiritRegular[i],"第 "+(i+1)+" 枚入膛",g.Invoke(key),"character");g.Data(time,timer,"delay");
      flow.Add(If(g,g.Op("ge",requested,g.Const(i+1)),"本轮需要装填",timer));
    }
    var fire=g.Timer(108,"装填完成后击发",g.Invoke("fire"),"character");g.Data(g.Get(SpiritNow),fire,"delay");flow.Add(fire);
    If(g,Night(g),"处于夜魂加持",ChainParts(g,[..flow]),ground);
    Bind(pkg,"aim",root,one.Length,elemental:true);
  }
}
