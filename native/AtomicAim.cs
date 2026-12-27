namespace Rotation;

sealed partial class AtomicActors {
  const string Barb="破局状态";
  static string ArrowScope(string key,bool second)=>
    (key=="yoimiya"?"瞄准射击含四档蓄力及一至三支焰硝矢。":second?"瞄准射击含两段蓄力。":"瞄准射击含蓄力与未蓄力。")+(key switch{
      "chasca"=>"夜魂飞行、定向抬升与消耗、点按扇形射击、逐发装弹、先装后发、六命速装、索魂弹洗牌和转化命中。",
      "yelan"=>"开局破局矢、络命丝逐目标判定破局、玄掷玲珑协同与特殊破局矢。",
      "ganyu"=>"霜华矢与绽发、冰莲、降众天华选敌与落冰、战斗天赋与命座。",
      "amber"=>"连射、弱点加成、双兔兔伯爵、主动引爆、箭雨落点与天赋命座。兔兔伯爵按 hold 延迟投出，aim_cm 指定前方落点，脱手时锁定。落地时登记独立受击体，可附着冰元素并随牵引移动。二命按布偶现有位置逐只判定瞄准射击的超载和烈绽放引爆。",
      "lyney"=>"隐具魔术箭、灵息之刺、怪笑猫猫帽、战技与爆发、天赋和命座。",
      "tighnari"=>"花筥箭、藏蕴花矢、识果种雷、造生缠藤箭、天赋与命座。二命根据识蕴领域内的敌人数判定。主箭与藏蕴花矢可独立设置命中弱点。",
      "sethos"=>"能量加速、贯影箭、战技、爆发换式、天赋与命座。",
      "tartaglia"=>"行走、冲刺接战技，近战姿态、近战重击、双形态爆发、断流闪、斩与爆。",
      _=>""
    });
  static BlueprintNode WeakSpot(SkillCanvas g){
    var arg=Param(g,"weakspot","命中弱点","0 普通命中，1 瞄准射击的主箭命中弱点");
    return g.Op("eq",arg,g.Const(1),"本箭命中弱点");
  }
  static BlueprintNode ArrowLevel(SkillCanvas g,int fallback,bool second)=>
    Param(g,"hold","蓄力档位",(second?"0 未蓄力，1 一段，2 二段":"0 未蓄力，1 满蓄力")+"。默认 "+fallback,fallback);
  void AimAction(J pkg,Dictionary<string,StepData> extra,string slot="aim"){
    if(id=="chasca"){RifleAim(pkg,extra);return;}
    var root=new SkillCanvas(Title(0)+" · 瞄准射击");
    var levels=Enumerable.Range(0,extra.ContainsKey("aim2")?3:2).Select(i=>extra["aim"+i]).ToList();
    if(id=="yoimiya")KindlingLevels(levels);
    int primary=levels.FindIndex(s=>s.Preferred);
    BlueprintNode Level(SkillCanvas g)=>id=="yoimiya"?Param(g,"hold","蓄力档位","0 未蓄力，1 火元素瞄准，2 至 4 额外发射一至三支焰硝矢。",primary):ArrowLevel(g,primary,levels.Count>2);
    bool yelan=id=="yelan";
    if(id=="venti")FlagInputs(root,OdeExtra);
    if(id=="fischl")FlagInputs(root,OzSky);
    if(id=="kujousara")TenguGroups(root);
    if(id=="diona")root.Resource(PawFour,1);
    if(id=="faruzan")GaleStock(root);
    if(yelan)root.Resource(Barb,1,1);
    if(id=="tighnari")WreathSetup(pkg,root);
    if(id=="sethos")DuskBuild(pkg,root);
    if(id=="lyney")MagicBuild(pkg,root);
    if(id=="amber")ScoutBuild(pkg,root);
    if(id=="ganyu")LotusBuild(pkg,root);
    var raw=levels[primary];
    var motion=root.Motion(raw.Queue,new(raw.Frames));
    if(slot=="charge"){motion.Timing.ChargeMode="free";pkg["actor"]["stamina"]=0;}
    var power=Level(root);
    var permit=root.Op("and",root.Op("ge",power,root.Const(0)),root.Op("lt",power,root.Const(levels.Count)),"蓄力档位有效");
    if(id=="anastasya")permit=root.Op("and",permit,root.Op("not",RoyalActive(root,Honor)),"荣耀期间无法瞄准");
    if(id=="tartaglia")permit=root.Op("and",permit,root.Op("not",Has(root,TideMode)),"近战状态禁止瞄准");
    if(id=="sethos")permit=root.Op("and",permit,root.Op("not",Has(root,DuskState)),"爆发强化期间禁止瞄准");
    if(id=="lyney"){
      var normal=root.Op("gt",root.Query("priorAction","attack","上一动作为普通攻击"),root.Const(0));
      var last=root.Op("and",normal,root.Op("eq",root.Query("normalIndex"),root.Const(0)),"末段普通攻击后");
      permit=root.Op("and",permit,root.Op("not",last),"末段普通攻击后不能立即瞄准");
    }
    root.Data(permit,motion,"canStart");
    if(id=="tighnari")power=WreathLevel(root,power);
    BlueprintNode Configure(int index,Func<StepData,int> value){
      var a=root.Const(value(levels[0]),"未蓄力");
      for(int i=1;i<levels.Count;i++){
        var level=root.Const(value(levels[i]),"蓄力 "+i);
        if(id=="sethos")level=root.Op("subtract",level,DuskSkip(root,DuskReserve(root),levels[i].Queue),"减去蓄力缩短帧");
        if(id=="ganyu"&&i==2)level=root.Op("subtract",level,LotusSkip(root),"扣除免蓄力帧数");
        if(id=="tighnari"&&i==2)level=root.Op("subtract",level,WreathSkip(root),"缩短花筥箭蓄力时间");
        if(id=="diona")level=root.Choose(PawQuick(root),root.Const(index==0?58:50),level,"四命 · 领域内蓄力缩短");
        if(id=="kujousara")level=root.Choose(RavenReady(root),root.Const(index==0?60:50),level,"不动心 · 缩短蓄力");
        if(id=="faruzan")level=ShortArrow(root,level,index);
        if(yelan)level=root.Choose(Is(root,Barb),root.Const(index==0?42:32,"破局矢"),level,"破局状态");
        a=root.Choose(root.Op("eq",power,root.Const(i)),level,a,"本次"+(index==0?"动作时长":"衔接帧"));
      }
      return a;
    }
    root.Data(Configure(0,p=>p.Length),motion,"length");
    root.Data(Configure(1,p=>p.Queue),motion,"queue");
    foreach(var key in raw.Frames.Keys)
      root.Data(Configure(2,p=>p.Frames[key]),motion,"after_"+key);
    for(int i=0;i<levels.Count;i++){
      var step=levels[i];
      var g=root.Group("aim"+i,i==0?"未蓄力射击":"第 "+i+" 段蓄力");
      var main=ArrowShots(g,step,i);
      if(yelan&&i==1){
        var name="破局矢";
        var barb=step.Hits[0] with{Rate=[],Shape="circle",Center="primary",Width=6,Y=0,Length=0,Snapshot=32,Delay=42,ICD="breakthrough"};
        var bonus=g.Op("multiply",g.Query("hp"),Ratio(g,0,0,"破局矢 · 生命值倍率"),"生命值转伤害");
        var hit=ActionHit(g,name,barb,"charge",name,weak:WeakSpot(g),flat:bonus);
        If(g,Is(g,Barb),"破局状态",Steps(g,g.Set(Barb,0),hit),main);
      }
    }
    var pick=root.Cue("choose","选择箭矢",0,false,"arrows","蓄力与射出");
    var value=Level(pick);
    if(id=="tighnari")value=WreathLevel(pick,value);
    var arms=pick.Invoke("aim0");
    for(int i=1;i<levels.Count;i++)arms=If(pick,pick.Op("eq",value,pick.Const(i)),"第 "+i+" 段蓄力",pick.Invoke("aim"+i),arms);
    Bind(pkg,slot,root,raw.Length,elemental:true);
  }
  BlueprintNode ArrowShots(SkillCanvas g,StepData p,int level){
    var label=level==0?"瞄准射击":level==1?"满蓄力瞄准射击":id switch{
      "ganyu"=>"霜华矢","lyney"=>"隐具魔术箭","tighnari"=>"花筥箭","sethos"=>"贯影箭",_=>"二段蓄力射击"
    };
    var weak=WeakSpot(g);
    BlueprintNode AddShot(int index){
      var h=p.Hits[index];
      string name=label;
      BlueprintNode travel=null;
      if(index>0){
        name=id switch{"ganyu"=>"霜华绽发","sigewinne"=>"小小关心气泡","yoimiya"=>"焰硝矢",_=>label};
        if(id=="sigewinne")travel=Scale(g,Param(g,"travel","飞行帧数","主箭飞行时间，气泡为七倍",10),7,"气泡飞行帧");
        if(id=="yoimiya")travel=Param(g,"kindling_travel","焰硝矢飞行帧数","二段蓄力追加箭矢的飞行时间",30);
      }
      return ActionHit(g,name,h,"charge",name,index:index,flightFrames:travel,weak:index==0?weak:null);
    }
    if(id=="ganyu"&&level==2)return LotusShot(g,p,weak);
    if(id=="tighnari"&&level==2)return WreathShot(g,p.Hits[0],weak);
    if(id=="sethos")return DuskArrow(g,p.Hits[0],weak,level);
    if(id=="lyney"&&level==2)return PropArrow(g,p,weak);
    var main=AddShot(0);
    if(id=="fischl"&&level==1)return OzAim(g,p.Hits[0],weak,main);
    if(id=="kujousara"&&level==1)return TenguAim(g,p.Hits[0],weak,main);
    if(id=="diona"&&level==1){
      var h=p.Hits[0] with{Snapshot=50,Delay=60};
      var shot=ActionHit(g,"酒雾中的满蓄力箭",h,"charge","瞄准射击",weak:weak);
      return If(g,PawQuick(g),"四命且位于酒雾中",shot,main);
    }
    if(id=="venti"){
      var extra=ActionHit(g,"弦发的苍风 · 追加箭矢",p.Hits[0],"charge","追加箭矢",weak:weak,
        coefficient:g.Op("divide",g.Const(1),g.Const(3),"主箭的三分之一"));
      g.Wire(main,If(g,Is(g,OdeExtra),"一命 · 额外发射两箭",Repeat(g,g.Const(2),extra,"追加箭矢数")));
    }
    if(id=="faruzan")return GaleArrow(g,p.Hits[0],level,main,weak);
    if(id=="tartaglia")TideArrow(g,main,level);
    if(id=="lyney")HatContact(g,main);
    if(id=="amber")return ScoutShot(g,main,p.Hits[0],weak,level);
    if(p.Hits.Count>1){
      var extra=AddShot(1);
      if(id=="yoimiya"&&level>2)extra=Repeat(g,g.Const(level-1),extra,"按档位追加焰硝矢");
      g.Chain(main,extra);
    }
    int frame=p.Hits[0].At;
    if(frame==0)return main;
    return g.Timer(frame,"蓄力完成时射出",main,id=="sethos"?"independentCharacter":"independent");
  }
}
