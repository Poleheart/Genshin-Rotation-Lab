namespace Rotation;

// Normal slots 1–3 contain both the sword and the roller form. Only the
// roller chain reaches slot 4. The next strike is chosen before launching.
sealed partial class AtomicActors {
  const string Slide="刃轮巡猎",SlideClock="刃轮巡猎 · 夜魂计时",
    Samples="源音采样",Concert="源音采样 · 激活次数",Echo="四境四象回声",Armor="便携铠装护层",
    RollC1="献予慵眠的休假日",RollC2="献予灼原的五重奏",RollC4="荣花之赐",Carnival="永夜的祝福",
    SlideBurst="便携铠装护层 · 迸发间隔",SlideRecovery="四境四象回声 · 恢复间隔",SlideStop="刃轮巡猎 · 结束请求",
    RollMusic="源音采样 · 扩音周期",RollBonus="献予灼原的五重奏 · 队伍周期";
  static BlueprintNode CanSkate(SkillCanvas g)=>g.Op("or",g.Op("ge",g.Query("nightPoints"),g.Const(.001)),Has(g,Carnival),"可以进行刃轮巡猎");
  static BlueprintNode Converted(SkillCanvas g)=>new[]{"pyro","hydro","cryo","electro"}
    .Select(el=>NumberOf(g,TeamOf(g,el),ActorOps.AuraName(el)+"角色数")).Aggregate((x,y)=>g.Op("add",x,y,"已转化采样数"));
  static BlueprintNode ConcertMode(SkillCanvas g)=>g.Op("ge",Converted(g),g.Const(2),"两枚以上采样已转化");
  static int RollerMark(int i)=>i switch{0=>17,1=>17,2=>22,_=>32};
  static void RollerVars(SkillCanvas g){
    g.Resource(Echo,1);g.Resource(Armor,1);
    g.Resource(Concert,999999);g.Resource(SlideStop,999999);
  }
  static BlueprintNode RollerMotion(SkillCanvas g,StepData step,int i){
    RollerVars(g);
    var mode=CanSkate(g);
    var mark=RollerMark(i);
    var after=new[]{"aim","skill","burst","dash","jump","swap"}.ToDictionary(a=>a,_=>mark);
    after["attack"]=i switch{0=>20,1=>28,2=>30,_=>68};
    var m=i==3?g.Motion(mark,after,true):FormMotion(g,mode,new(step.Length,step.Queue,step.Frames),
      new(i switch{0=>44,1=>48,_=>50},mark,after),true);
    if(i==2)g.Data(g.Choose(mode,g.Const(4),g.Const(1),"刃轮第四段或常态第一段"),m,"nextNormal");
    return m;
  }
  static void RollerContact(SkillCanvas g,BlueprintNode hit){
    var lone=g.Op("and",Is(g,Echo),g.Op("not",ConcertMode(g)),"不足两枚且已解锁天赋");
    var amp=If(g,lone,"四境四象回声",g.Cmd("skillHitStat","本次伤害加成",fallback:.3,configure:n=>n.Stat="dmg%"));
    var more=If(g,Has(g,Carnival),"永夜的祝福",g.Cmd("skillHitFlat","本击基础伤害附加值",value:Scale(g,g.Query("def"),3)));
    g.Respond(hit,"before",Seq(g,amp,more));
    var pulse=Steps(g,HaltStatus(g,SlideBurst,840),g.Cmd("skillNightPulse","额外触发一次夜魂迸发"));
    var ready=g.Op("and",Is(g,Armor),g.Op("not",Has(g,SlideBurst)),"便携铠装护层就绪");
    var cap=g.Op("ge",g.Query("nightPoints"),g.Query("nightLimit"),"夜魂值达到上限");
    var clear=Steps(g,g.Cmd("skillNightSpend","消耗全部夜魂值",value:g.Query("nightPoints")),g.Add(Concert,1));
    var onHit=Steps(g,g.Test(Is(g,Echo),"已解锁四境四象回声"),g.Test(ConcertMode(g)),
      g.Test(g.Op("ge",g.Query("nightPoints"),g.Const(.001)),"夜魂值未耗尽"),g.Test(g.Op("not",Has(g,SlideRecovery)),"恢复间隔已结束"),
      HaltStatus(g,SlideRecovery,6),g.Cmd("skillNightGive","恢复 35 点夜魂值",fallback:35),g.Test(cap),
      Seq(g,If(g,ready,"触发夜魂迸发",pulse),clear));
    g.Respond(hit,"contact",onHit);
  }
  BlueprintNode RollerHit(SkillCanvas g,int i){
    int t=RollerMark(i);
    bool fan=i==0||i==3;
    double width=i switch{0=>2.7,1=>5,_=>3.5};
    double poise=i switch{0=>52.8,1=>51.9,2=>62.1,_=>81.1};
    var h=Spell(0,i,"geo",width,t,poise,snapshot:t,icd:"pair") with{
      Shape=fan?"fan":"box",Angle=fan?270:360,Length=i==1?3.7:i==2?4.5:0,Y=i==0?.7:i==3?.6:-.5,
      Scaling="def",IcdTag="XilonenSkate",IcdGroup="Default",NoInfusion=true,Nightsoul=true,
      Factor=.01,Halt=i==3?3.6:1.8,Defense=i==0};
    var hit=ActionHit(g,Slide+" · 第 "+(i+1)+" 段",h,"normal","刃轮巡猎");
    RollerContact(g,hit);
    return hit;
  }
  void RollerOrNormal(SkillCanvas g,int i,int j,BlueprintNode sword){
    if(j==0)If(g,CanSkate(g),"刃轮或剑击",RollerHit(g,i),sword);
    else g.Wire(g.Test(g.Op("not",CanSkate(g)),"仅剑击包含额外命中"),sword);
  }
  void RollerFourth(J pkg){
    var g=new SkillCanvas(Slide+" · 第 4 段");
    RollerMotion(g,null,3);
    RollerHit(g.Cue("hit1","刃轮巡猎第四段",0,true,"hits","普攻 · 发射"),3);
    var move=pkg["actor"]["moves"]["attack4"];
    move["growth"]=0;move["ratio"]=0;move["units"]=0;move["pending"]=true;
    Bind(pkg,"attack4",g,69,elemental:true);
  }
  void RollerPlunge(J pkg,StepData step){
    var g=new SkillCanvas(Title(0)+" · 高空下落攻击");
    RollerVars(g);
    var m=FormMotion(g,CanSkate(g),new(step.Length,step.Queue,step.Frames),
      new(77,39,new(){["attack"]=55,["skill"]=56,["burst"]=55,["dash"]=39,["swap"]=57,["walk"]=66}));
    m.Timing.RequireAir=true;
    for(int i=0;i<2;i++){
      var name=i==0?"下落期间":"坠地冲击";
      var f=g.Cue(i==0?"collision":"impact",name,0,false,i==0?"fall":"land",name);
      var normal=ActionHit(f,name,step.Hits[i],"plunge",name);
      int mark=i==0?33:50;
      var h=step.Hits[i] with{Element="geo",Nightsoul=true,NoInfusion=true,Snapshot=mark,Delay=mark};
      var alt=ActionHit(f,Slide+" · "+name,h,"plunge",name);
      RollerContact(f,alt);
      var pick=If(f,CanSkate(f),"刃轮或常态",alt,normal);
      if(i==0)If(f,f.Op("gt",Param(f,"collision","下落期间碰撞","1 表示坠地前额外判定一次"),f.Const(0)),"开启碰撞",pick);
      else{
        var close=Steps(f,f.Test(Night(f)),f.Test(f.Op("not",CanSkate(f)),"夜魂耗尽"),f.Add(SlideStop,1));
        Seq(f,pick,f.Timer(50,"坠地检查",close,"independent"));
      }
    }
    Install(pkg,"high_plunge",g,step);
  }
  void OcelotBeat(J pkg,CastData p){
    var root=new SkillCanvas(Title(2));
    var m=root.Motion(p.Queue,new(p.Frames)).Timing;
    m.CooldownDelay=p.CDAt;m.EnergyDelay=p.EnergyAt;
    for(int i=0;i<p.Hits.Count;i++){
      string title=i==0?Title(2):"烈奏 · 第 "+i+" 拍";
      var g=root.Cue("shot"+i,title,0,false,"attacks","元素爆发 · 发射");
      var hit=ActionHit(g,title,p.Hits[i],"burst","元素爆发");
      if(i!=0)If(g,g.Op("not",ConcertMode(g)),"少于两枚转化采样",hit);
    }
    var heals=root.Cue("heal","欢兴 · 跟随场上角色",0,false,"heals","持续治疗");
    var beat=root.Group("tick","欢兴 · 读取当前防御力");
    var value=beat.Op("add",Ratio(beat,2,3,"基础治疗量"),beat.Op("multiply",beat.Query("def"),Ratio(beat,2,2,"防御力倍率")),"治疗量");
    beat.Cmd("skillHeal","欢兴 · 恢复生命值","欢兴",value:value,configure:n=>n.Who="active");
    var ticks=new[]{185,274,362,450,539,627,716,805}.Select(t=>heals.Timer(t,"第 "+t+" 帧治疗",heals.Invoke("tick"),"independent")).ToList();
    If(heals,ConcertMode(heals),"至少两枚采样转化",ticks.Aggregate((a,b)=>Seq(heals,a,b)));
    Bind(pkg,"burst",root,p.Length,p.CD);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"burst");
  }
}
