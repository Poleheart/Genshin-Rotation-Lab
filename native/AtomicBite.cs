namespace Rotation;

sealed partial class AtomicActors {
  const string BiteStacks="撕咬时的浪势充能",BiteValue="本次撕咬与飞弹的基础伤害";
  static BlueprintNode SharkMotion(SkillCanvas g,StepData step,int index){
    SurfVars(g);g.Resource(SharkA1,1);g.Resource(SharkC1,1);g.Resource(SharkC4,1);g.Resource(SharkC6,1);
    g.Resource(BiteStacks,3,0,false,true);g.Resource(BiteValue,100000000,0,false,true).Real=true;
    var mode=Night(g);
    var massive=g.Op("ge",g.Get(SurfMomentum),g.Const(3),"浪势充能已满");
    var after=new Dictionary<string,(int normal,int giant)>{
      ["attack"]=(109,144),["skill"]=(39,79),["burst"]=(40,82),["dash"]=(40,78),["jump"]=(40,81),["walk"]=(39,81)
    };
    var cancel=step.Frames.Keys.Union(after.Keys).ToDictionary(k=>k,k=>step.Frames.GetValueOrDefault(k,step.Length));
    var m=g.Motion(step.Queue,cancel,step.Speed);
    var cache=new Dictionary<(int,int,int),BlueprintNode>();
    void Choose(string socket,int ordinary,int bite,int giant){
      if(!cache.TryGetValue((ordinary,bite,giant),out var value)){
        var time=g.Choose(massive,g.Const(giant),g.Const(bite),"巨浪或普通撕咬");
        value=cache[(ordinary,bite,giant)]=g.Choose(mode,time,g.Const(ordinary),"冲浪或常态");
      }
      g.Data(value,m,socket);
    }
    Choose("length",step.Length,215,258);Choose("queue",step.Queue,39,78);
    foreach(var (k,f) in cancel){var (a,b)=after.GetValueOrDefault(k,(215,258));Choose("after_"+k,f,a,b);}
    if(index==0){Choose("supportA",11,11,44);Choose("supportB",11,9,37);}
    g.Data(g.Choose(mode,g.Const(1),g.Const(0),"撕咬后回到首段"),m,"nextNormal");
    g.Data(mode,m,"supportOnce");
    g.Data(g.Op("not",mode),m,"speed");
    return m;
  }
  static BlueprintNode SharkTargets(SkillCanvas g){
    var near=ScreenSet(g,"enemies",5,"主目标周围的猎物标记",true);
    near.Text="primary";near.WithStatus=Prey;
    var other=g.N("combineSet","剔除撕咬的主目标",n=>n.Text="except");
    g.Wire(near,other,"left","objects");Target(g,other,"primary","right");
    var first=g.N("filterSet","最多五名飞弹目标",n=>{n.Element="any";n.Text="player";n.Status="stable";n.Num=5;});
    g.Wire(other,first,"input","objects");
    var frozen=g.N("snapshotSet","撕咬前锁定飞弹目标");g.Wire(first,frozen,"input","objects");
    return frozen;
  }
  BlueprintNode SharkDamage(SkillCanvas g,BlueprintNode count,BlueprintNode giant){
    var layer=g.Op("multiply",g.Get(BiteStacks),TalentBy(g,1,1,"每层浪势充能提升"),"浪势伤害");
    var normal=g.Op("add",TalentBy(g,1,0,"鲨鲨撕咬倍率"),layer,"鲨鲨撕咬");
    var ready=g.Op("and",Is(g,SharkC1),g.Op("or",g.Op("not",Is(g,FirstBite)),Is(g,SharkC6)),"一命首次或六命每次");
    var bonus=g.Choose(ready,g.Const(.66),g.Const(0),"额外提高生命值上限的 66%");
    var extra=g.Op("add",TalentBy(g,1,2,"巨浪鲨鲨撕咬提升"),bonus,"巨浪追加倍率");
    var rate=g.Op("add",normal,g.Choose(giant,extra,g.Const(0)),"总倍率");
    var decay=g.Op("subtract",g.Const(1),Scale(g,count,.14),"多目标衰减");
    var power=g.Op("multiply",g.Query("hp"),rate,"生命值上限转化");
    return g.Op("multiply",power,g.Op("max",decay,g.Const(.72)),"伤害最低保留 72%");
  }
  static BlueprintNode PufferFish(SkillCanvas g,BlueprintNode giant){
    var two=g.Op("eq",g.Get(Puffer),g.Const(2),"本次夜魂第二个豚豚球");
    var regen=g.Cmd("skillNightGive","恢复 1 点夜魂值",fallback:1);
    var tick=If(g,Night(g),"夜魂加持中逐次恢复",regen,Slot(g,Renew,g.N("skillStopCycle","离开冲浪后停止恢复")));
    var pulse=Slot(g,Renew,PulseTask(g,"二命 · 两秒内共回复 12 点",10,10,12,tick,true));
    var gain=If(g,Is(g,SharkC2),"二命 · 增加一层浪势并检查恢复",Steps(g,GainWave(g),If(g,two,"第二次拾取",pulse)));
    var energy=If(g,Is(g,SharkC4),"四命 · 拾取豚豚球",g.Cmd("skillEnergy","回复 8 点元素能量",SharkC4,8));
    var pickup=Steps(g,g.Test(Night(g),"仍在踏鲨破浪中"),g.Cmd("skillNightGive","恢复 20 点夜魂值",fallback:20),Seq(g,gain,energy));
    var spawn=Steps(g,g.Test(giant,"巨浪鲨鲨撕咬命中"),g.Set(FirstBite,1),g.Test(Is(g,SharkA1),"已解锁耐热型淡水豚豚"),
      g.Test(g.Op("lt",g.Get(Puffer),g.Const(2)),"尚未产生两个豚豚球"),g.Add(Puffer,1),g.Timer(20,"靠近并拾取豚豚球",pickup,"independentCharacter"));
    return spawn;
  }
  void SharkBite(SkillCanvas g,BlueprintNode ordinary){
    var targets=SharkTargets(g);
    var count=g.N("summarize","鲨鲨飞弹数量",n=>n.Text="count");g.Wire(targets,count,"objects","objects");
    var giant=g.Op("ge",g.Get(BiteStacks),g.Const(3),"本次为巨浪鲨鲨撕咬");
    var baseDmg=SharkDamage(g,count,giant);
    var h=Spell(1,0,"hydro",.1,0,0,center:"primary",kind:"none") with{Rate=[],Nightsoul=true};
    var main=ActionHit(g,"鲨鲨撕咬",h,"normal","鲨鲨撕咬",flat:g.Get(BiteValue),candidates:Members(g,"primary"));
    var roll=DrawReal(g,"决定水元素微粒数");
    var amount=g.Choose(g.Op("lt",roll,g.Const(.5)),g.Const(5),g.Const(4),"四至五枚水元素微粒");
    var orbs=g.Cmd("skillParticle","产生水元素微粒",SurfOrb,value:amount,configure:n=>n.Element="hydro");
    var first=If(g,g.Op("not",Is(g,SurfOrb)),"本次冲浪首次命中",Steps(g,g.Set(SurfOrb,1),roll,orbs));
    g.Respond(main,"contact",Seq(g,first,Steps(g,MarkFor(g,Prey,0),PufferFish(g,giant))));
    var travel=Param(g,"travel","飞弹飞行帧数","从撕咬命中起算，撕咬自身不受影响。",10);
    var missiles=ActionHit(g,"鲨鲨飞弹",h with{Width=5},"normal","鲨鲨飞弹",flat:g.Get(BiteValue),
      candidates:targets,flightFrames:travel,keepCallbacks:true);
    g.Respond(missiles,"contact",MarkFor(g,Prey,0));
    var launch=If(g,g.Op("gt",count,g.Const(0)),"存在其他标记目标",missiles);
    var work=Steps(g,g.Set(SurfMomentum,0),targets,g.Write(BiteValue,baseDmg),main,Seq(g,launch,If(g,Night(g),"仅限制夜魂加持期间的普攻",BiteLock(g,108))));
    var timer=g.Timer(7,"鲨鲨撕咬前摇",work,"independentCharacter");
    g.Data(g.Choose(giant,g.Const(42),g.Const(7),"巨浪或普通前摇"),timer,"delay");
    If(g,Night(g),"冲浪或常态普通攻击",Steps(g,g.Write(BiteStacks,g.Get(SurfMomentum)),timer),ordinary);
  }
}
