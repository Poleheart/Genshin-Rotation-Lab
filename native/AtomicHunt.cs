namespace Rotation;

sealed partial class AtomicActors {
  const string HuntLoop="进入环绕射击第二段",HuntGain="悬猎 · 自然恢复",HuntSpan="悬猎 · 加持时间",
    HuntBlind="死角中心角度",HuntSide="死角存在",HuntAngle="环绕位置",HuntMark="夜魂加持 · 草元素猎物",
    HuntA1="噩地的代价",HuntFire="噩地的代价 · 恢复冷却",HuntNotes="猎人心得",HuntC1="七鹦之喙",HuntC2="星虎之掌",HuntC4="蜂鸟之羽",
    HuntC6="瑞兽之形",HuntNext="蜂鸟之羽 · 回能冷却",HuntOrb="回猎贯鳞炮 · 已产球",HuntLarge="回猎贯鳞炮 · 已扩大";
  static void HuntVars(SkillCanvas g){
    FlagInputs(g,HuntLoop,HuntA1,HuntC1,HuntC2,HuntC4,HuntC6,HuntOrb,HuntLarge,HuntSide);
    g.Resource(HuntAngle,359);g.Resource(HuntBlind,359);g.Resource(HuntNotes,2);
  }
  static BlueprintNode HuntPower(SkillCanvas g){
    var add=g.Cmd("skillEnergy","恢复 5 点元素能量",HuntC4,5);
    return If(g,AllTrue(g,Is(g,HuntC4),g.Op("not",Has(g,HuntNext))),"蜂鸟之羽 · 每 2.8 秒至多一次",Steps(g,HaltStatus(g,HuntNext,168),add));
  }
  static void HuntTalents(J pkg){
    TalentFlags(pkg,("c1",HuntC1),("c2",HuntC2),("c6",HuntC6));
    var one=new SkillCanvas(HuntA1);
    FlagInputs(one,HuntA1);
    one.Chain(one.Entry("解锁标记","init"),one.Set(HuntA1,1));
    var hit=Watch(one,"damage","燃烧或烈绽放造成伤害");
    var gate=AllTrue(one,TypeIs(one,"burning","burgeon"),TargetMark(one,HuntMark,"target"),one.Op("not",Has(one,HuntFire)));
    one.Chain(hit,one.Test(gate,"每 0.8 秒恢复一次"),one.Cmd("skillNightGive","恢复 7 点夜魂值",fallback:7),Status(one,HuntFire,48));
    AddTalent(pkg,"a1",one);
    var four=new SkillCanvas("焰灵的契约");
    four.Resource(HuntNotes,2);
    four.Chain(Watch(four,"nightsoulBurst","队伍触发夜魂迸发"),four.Add(HuntNotes,1),HaltStatus(four,HuntNotes,900));
    AddTalent(pkg,"a4",four);
    var bird=new SkillCanvas(HuntC4);
    FlagInputs(bird,HuntC4);
    var buff=AttackBuff(bird,"向伟大圣龙致意 · 元素爆发伤害","dmg%","burst",bird.Const(.7));
    bird.Chain(bird.Entry("解锁蜂鸟之羽","init"),bird.Set(HuntC4,1),buff,HuntPower(bird));
    AddTalent(pkg,"c4",bird);
  }
  static void HuntContact(SkillCanvas root){
    var g=root.Group("quarry","敌人标记与草元素抗性降低");
    var apply=If(g,AllTrue(g,Is(g,HuntA1),Night(g)),"加持期间命中",MarkFor(g,HuntMark,720));
    var shred=Shred(g,HuntC2,"dendro",g.Const(-.3),360,"current");
    var hurt=g.Op("gt",g.Query("eventValue"),g.Const(0),"造成伤害");
    Seq(g,apply,If(g,AllTrue(g,Is(g,HuntC2),hurt),"二命 · 降低草元素抗性",shred));
  }
  static BlueprintNode HuntWrap(SkillCanvas g,BlueprintNode a)=>
    g.Op("modulo",g.Op("add",a,g.Const(720)),g.Const(360),"折回 0 至 359 度");
  static BlueprintNode DeadAngle(SkillCanvas g){
    var delta=HuntWrap(g,g.Op("subtract",g.Get(HuntBlind),g.Get(HuntAngle)));
    var side=g.Choose(g.Op("lt",delta,g.Const(180)),g.Const(1),g.Const(-1),"向前或向后");
    return g.Choose(Is(g,HuntSide),side,g.Const(0),"没有死角时返回零");
  }
  static void HuntNewAngle(SkillCanvas root){
    var g=root.Group("blind","在当前位置左或右 90 度生成死角");
    var roll=g.N("draw","随机选择左右",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
    var delta=g.Choose(g.Op("eq",roll,g.Const(1)),g.Const(90),g.Const(-90));
    g.Chain(roll,g.Write(HuntBlind,HuntWrap(g,g.Op("add",g.Get(HuntAngle),delta))),g.Set(HuntSide,1));
    root.Observe("blind_spot",DeadAngle(root));
  }
  static BlueprintNode LoopDirection(SkillCanvas g)=>
    Param(g,"direction","环绕方向","夜魂加持下每次环绕射击移动 70 度。顺时针填 −1，逆时针填 1，默认 −1。",-1);
  static void HuntMotion(SkillCanvas root,BlueprintNode motion,StepData p,int i){
    HuntVars(root);HuntContact(root);
    var active=Night(root);
    var dir=LoopDirection(root);
    var valid=root.Op("or",root.Op("eq",dir,root.Const(-1)),root.Op("eq",dir,root.Const(1)));
    root.Data(root.Op("or",root.Op("not",active),valid),motion,"canStart");
    void Pick(string key,int basic,int skill)=>root.Data(root.Choose(active,root.Const(skill),root.Const(basic)),motion,key);
    Pick("length",p.Length,53);Pick("queue",p.Queue,i==1?21:26);Pick("nextNormal",0,1);
    if(i==0){
      // Loop shots have their own two-shot index. This leaves the physical
      // normal counter at zero for off-field attacks checking the first swing.
      root.Data(root.Choose(AllTrue(root,active,Is(root,HuntLoop)),root.Const(2),root.Const(0)),motion,"minimumNormal");
      var ev=Watch(root,"animation","中断环绕连射");
      // Reaching idle is a natural finish, not another action. The native
      // two-shot sequence survives a pause, but a dash/skill/swap resets it.
      var state=new AtomicEffects(root);
      var keep=root.Op("or",state.StateIs(ev,"nextState","normal"),state.StateIs(ev,"nextState","idle"),"连射或自然收招");
      var leave=root.Op("not",keep);
      root.Chain(ev,root.Test(AllTrue(root,OwnSource(root,ev),leave,Is(root,HuntLoop))),root.Set(HuntLoop,0));
    }
    if(i==0){Pick("supportA",17,26);Pick("supportB",18,26);}
    if(p.Speed)root.Data(root.Op("not",active),motion,"speed");
    Dictionary<string,int> times=new(){["attack"]=40,["skill"]=33,["burst"]=i==1?32:35,["dash"]=i==1?21:26,
      ["jump"]=i==1?34:32,["walk"]=i==1?51:50,["swap"]=38,["aim"]=38};
    foreach(string k in p.Frames.Keys.Union(times.Keys)){
      int basic=p.Frames.GetValueOrDefault(k,p.Length);
      motion.Timing.Cancel[k]=basic;
      Pick("after_"+k,basic,times.GetValueOrDefault(k,53));
    }
  }
  static BlueprintNode LoopMove(SkillCanvas g,int i){
    // Measure the two boundaries in the chosen direction. If both are
    // reachable the near entry boundary is selected before the exit.
    var dir=LoopDirection(g);
    var delta=g.Op("multiply",g.Op("subtract",g.Get(HuntBlind),g.Get(HuntAngle)),dir);
    var entry=HuntWrap(g,g.Op("subtract",delta,g.Const(35)));
    var exit=HuntWrap(g,g.Op("add",delta,g.Const(35)));
    var edge=g.Choose(g.Op("le",entry,g.Const(70)),entry,exit,"沿移动方向先后检查死角两端");
    var pass=AllTrue(g,Is(g,HuntSide),g.Op("le",edge,g.Const(70)));
    var wait=g.Op("floor",g.Op("divide",edge,g.Const(1.75)),null,"每帧 1.75 度");
    var gain=Steps(g,g.Cmd("skillNightGive","进入死角恢复 4 点夜魂值",fallback:4),g.Set(HuntSide,0));
    var timer=g.Timer(31,"进入死角",gain,"independentCharacter");g.Data(wait,timer,"delay");
    var position=HuntWrap(g,g.Op("add",g.Get(HuntAngle),Scale(g,dir,70)));
    var move=g.Timer(i==1?21:26,"最早取消帧更新位置",g.Write(HuntAngle,position),"independentCharacter");
    return Seq(g,If(g,pass,"本次经过死角",timer),move);
  }
  void LoopShot(SkillCanvas g,BlueprintNode ordinary,int i){
    BlueprintNode Dart(int f){
      var h=Spell(1,0,"dendro",.5,f,0,1,f,"primary","none","pair") with{
        NoInfusion=true,Nightsoul=true,IcdTag="KinichLoopShot",IcdGroup="KinichLoopShot"
      };
      var hit=ActionHit(g,"环绕射击",h,"skill","元素战技",rate:TalentBy(g,1,0,"环绕射击倍率"),keepCallbacks:true);
      g.Respond(hit,"contact",g.Invoke("quarry"));
      return hit;
    }
    int first=i==1?31:30;
    var power=g.Timer(first,"射击后检查回能",HuntPower(g),"independent");
    var fire=Steps(g,g.Set(HuntLoop,i==0?1:0),g.Cmd("skillNightGive","环绕射击恢复 3 点夜魂值",fallback:3),Dart(first),Dart(38),power,LoopMove(g,i));
    If(g,Night(g),"夜魂加持期间环绕射击",fire,ordinary);
  }
}
