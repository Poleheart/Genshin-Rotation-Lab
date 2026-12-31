namespace Rotation;

sealed partial class AtomicActors {
  const string Slither="蛇行 · 等待草露",SecondBlow="幻戏 · 本体第二击",
    ReleaseOffset="本次重击释放偏移",SpecialRelease="本次重击发动幻戏",
    StartMastery="幻戏发动时元素精通",WaitUntil="蛇行最迟释放帧";

  static BlueprintNode PhaseMark(SkillCanvas g,string name,string token="")=>g.Cmd("skillActionLabel",name,name,configure:n=>n.Text=token);

  static BlueprintNode PhantasmWind(SkillCanvas g,BlueprintNode late){
    var p=new AtomicEffects(g);var state=p.Actor("motionState");
    var overlap=g.Op("or",g.Op("eq",state,p.StateMenu("normal")),g.Op("eq",state,p.StateMenu("burst")),"普攻或元素爆发后衔接");
    var buffer=g.Op("eq",Param(g,"buffer","预输入","1 配合 late_dash=1 预输入，省略起手。"),g.Const(1));
    var kept=g.Op("eq",Param(g,"continue_hold","战技期间持续长按","仅供录像试验。1 假设本次战技期间已经蓄力，须有草露且能立即发动幻戏。"),g.Const(1));
    var direct=g.Op("and",g.Op("eq",state,p.StateMenu("skill")),PhantasmPossible(g),"战技后直接发动幻戏");
    var skip=g.Op("or",g.Op("and",kept,direct),g.Op("and",late,buffer));
    return g.Choose(g.Op("or",overlap,skip),g.Const(0),g.Const(20),"重击前摇");
  }

  static BlueprintNode HoldLimit(SkillCanvas g){
    var hydro=g.N("filterSet","队伍中的水元素角色",n=>{n.Element="hydro";n.Text="player";n.Status="stable";});
    Target(g,hydro,"team","input");
    var count=g.N("summarize","水元素角色人数",n=>n.Text="count");
    g.Wire(hydro,count,"objects","objects");
    var possible=g.Op("or",Has(g,BloomWindow),g.Op("gt",count,g.Const(0)),"最近触发月绽放或队伍中有水元素角色");
    var ready=g.Op("and",Has(g,Dance),Is(g,Mirage),"处于影舞且还有幻戏次数");
    var auto=g.Choose(g.Op("and",possible,ready),g.Const(150),g.Const(0),"未指定时自动等草露");
    var hold=Param(g,"hold","蛇行最长帧数","留空自动等待草露。0 直接释放，1 至 150 指定最多等待的帧数。已有草露且能发动幻戏时直接发动。",-1);
    return g.Choose(g.Op("lt",hold,g.Const(0)),auto,g.Op("min",hold,g.Const(150)),"最长蛇行帧数");
  }

  void Phantasm(J pkg){
    var g=new SkillCanvas("重击 · 幻戏");
    pkg["actor"]["stamina"]=0;
    g.Resource(Mirage,3);g.Resource(Snake,1);g.Resource(VeilGain,1000000);
    g.Resource(ShadeBonus,1);g.Resource(FinalShade,1);g.Resource(StartMastery,100000).Real=true;
    g.Resource("蛇行起点",20,0,false,true);g.Resource(WaitUntil,170,0,false,true);g.Resource(ReleaseOffset,170,0,false,true);g.Resource(SpecialRelease,1,0,false,true);
    var basic=new Dictionary<string,int>{{"attack",29},{"charge",72},{"skill",48},{"burst",48},{"dash",48},{"jump",48},{"swap",28},{"walk",71}};
    var stage=new Dictionary<string,int>{{"attack",69},{"charge",65},{"skill",10},{"burst",10},{"dash",10},{"jump",10},{"swap",10},{"walk",105}};
    var m=g.Motion(28,basic);m.Timing.DirectCharge=true;m.Timing.LiveCancel=true;
    var late=g.Op("eq",Param(g,"late_dash","完整第二击后闪避","1 等到幻戏第 61 帧再闪避，0 最早在第 10 帧闪避。"),g.Const(1));
    var yes=PhantasmPossible(g);var wind=PhantasmWind(g,late);
    var hold=HoldLimit(g);var held=g.Op("gt",hold,g.Const(0),"允许按住等待");
    var limit=g.Op("add",wind,hold,"前摇与蛇行时间上限");
    var offset=g.Choose(yes,wind,g.Choose(held,limit,g.Const(0)),"预计释放帧");
    BlueprintNode Add(BlueprintNode v,int d)=>g.Op("add",v,g.Const(d));
    g.Data(g.Choose(yes,g.Const(0),g.Const(18.15,"蛇行起手基础体力"),"能直接发动幻戏时无需体力"),m,"staminaNeed");
    g.Data(g.Choose(yes,Add(wind,106),g.Choose(held,Add(limit,105),g.Const(72)),"起手时预计的动作时长"),m,"length");
    g.Data(g.Choose(g.Op("or",yes,held),Add(wind,1),g.Const(28),"排队帧"),m,"queue");
    g.Data(g.Get(ReleaseOffset),m,"liveShift");
    var special=Is(g,SpecialRelease);
    foreach(var (key,frames) in stage){
      var cancel=key=="dash"?g.Choose(late,g.Const(61),g.Const(10),"闪避衔接"):g.Const(frames);
      g.Data(g.Choose(special,cancel,g.Const(basic[key]),ActorOps.ActionNames[key]+"衔接"),m,"after_"+key);
    }
    var ordinary=g.Group("simple","普通重击 · 命中并吸收诳言之核");
    var move=Spell(0,0,"dendro",3,24,0,snapshot:24,kind:"none") with{Y=1,Factor=.01,Halt=4.2};
    ordinary.Chain(PhaseMark(ordinary,"普通重击"),ActionHit(ordinary,"普通重击",move,"charge","重击"),ordinary.Timer(24,"命中帧吸收",AbsorbSeed(ordinary),"independentCharacter"));
    Performance(g.Group("perform","幻戏 · 本体与虚影"));
    SlitherCycle(g.Group("wait","蛇行 · 等待草露"));
    var start=g.Entry("判断本次重击的起手方式","begin");
    var perform=g.Timer(20,"前摇结束后发动幻戏",g.Invoke("perform"),"character");
    var direct=If(g,g.Op("gt",wind,g.Const(0)),"需要前摇",Steps(g,PhaseMark(g,"幻戏起手"),perform),g.Invoke("perform"));
    g.Chain(start,g.Write("蛇行起点",wind),g.Write(WaitUntil,limit),g.Write(ReleaseOffset,offset),g.Write(SpecialRelease,g.Choose(yes,g.Const(1),g.Const(0))),
      If(g,yes,"直接发动幻戏",direct,If(g,held,"需要等待草露",Steps(g,PhaseMark(g,"长按重击起手"),g.Invoke("wait")),g.Invoke("simple"))));
    g.Chain(g.Entry("取消时停止蛇行","cancel"),g.Set(Snake,0));
    var change=Watch(g,"animation","动作状态变化");
    var p=new AtomicEffects(g);
    BlueprintNode StateIs(string k,string state){
      var eq=g.N("eq","动作状态匹配");g.Wire(change,eq,"a","field."+k);g.Data(p.StateMenu(state),eq,"b");return eq;
    }
    g.Chain(change,g.Test(g.Op("and",StateIs("prevState","charge"),StateIs("nextState","dash")),"重击衔接闪避"),
      g.Cmd("skillDropTask","取消未命中的本体第二击",SecondBlow));
    Bind(pkg,"charge",g,275,elemental:true);
  }

  static void SlitherCycle(SkillCanvas g){
    var tick=BeamTimer(g,Slither,20,1);
    tick.Max=152;Target(g,tick,"self","clock");
    var max=g.Get(WaitUntil);var age=g.Query("actionAge");
    var first=g.Op("max",g.Const(1),g.Get("蛇行起点"),"前摇结束开始蛇行");
    g.Data(first,tick,"first");
    var cost=Scale(g,g.Query("chargeStaminaFactor"),18.15/60,"逐帧消耗体力");
    var outOfTime=g.Op("ge",age,max,"已到蛇行上限");
    var stop=g.Op("or",outOfTime,g.Op("lt",g.Query("stamina"),cost),"松手或体力不足");
    var release=PhantasmPossible(g);
    var resize=g.Cmd("skillResizeAction","按实际释放帧调整时长及排队时机",
      value:g.Op("add",age,g.Choose(release,g.Const(106),g.Const(72))));
    g.Data(g.Op("add",age,g.Choose(release,g.Const(1),g.Const(28))),resize,"icd");
    var exit=Steps(g,Slot(g,Slither,g.N("skillStopCycle","结束蛇行")),g.Set(Snake,0),
      g.Write(ReleaseOffset,age),resize,If(g,release,"发动幻戏",Steps(g,g.Set(SpecialRelease,1),g.Invoke("perform")),g.Invoke("simple")));
    var consume=g.Cmd("skillSpendStamina","蛇行逐帧扣除体力",value:cost,configure:n=>n.Hitlag=true);
    var wait=Steps(g,g.Set(Snake,1),consume,AbsorbSeed(g));
    // A one-frame hold after an attack starts and releases on the same tick.
    // Its first stamina payment is ordered before the release callback.
    var begin=g.Op("eq",age,first,"蛇行首帧");
    var take=g.Op("and",g.Op("not",release),g.Op("ge",g.Query("stamina"),cost));
    var last=g.Op("and",g.Op("and",begin,outOfTime),take,"首帧同时松手");
    var pay=Steps(g,g.Cmd("skillSpendStamina","首帧体力消耗",value:cost,configure:n=>n.Hitlag=true),AbsorbSeed(g));
    var finish=Seq(g,If(g,last,"首帧消耗",pay),exit);
    var branch=If(g,g.Op("or",release,stop),"释放重击或继续等待",finish,wait);
    var run=Seq(g,If(g,begin,"进入蛇行",PhaseMark(g,"蛇行")),branch);
    g.Wire(tick,run,"in","pulse");
  }
}
