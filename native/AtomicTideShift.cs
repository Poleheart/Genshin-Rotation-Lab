namespace Rotation;

sealed partial class AtomicActors {
  // Build a normal, editable choice for each timing input that differs.
  // An unspecified cancel uses the length of that form, not the other form.
  static void MotionState(SkillCanvas g,BlueprintNode motion,BlueprintNode mode,string active,string basic){
    var p=new AtomicEffects(g);
    g.Data(g.Choose(mode,p.StateMenu(active),p.StateMenu(basic),"按形态选择动作状态"),motion,"actionState");
  }
  sealed record TimingForm(int Length,int Queue,Dictionary<string,int> After);
  static BlueprintNode FormMotion(SkillCanvas g,BlueprintNode mode,TimingForm basic,TimingForm alt,bool speed=false,BlueprintNode extra=null){
    var after=basic.After.Keys.Union(alt.After.Keys).ToDictionary(k=>k,k=>basic.After.GetValueOrDefault(k,basic.Length));
    var motion=g.Motion(basic.Queue,after,speed);
    var values=new Dictionary<(int,int),BlueprintNode>();
    void Set(string port,int a,int b){
      if(a==b&&extra==null)return;
      if(!values.TryGetValue((a,b),out var value))
        values[(a,b)]=value=g.Choose(mode,g.Const(b),g.Const(a),"按形态选取帧数");
      g.Data(extra==null?value:g.Op("add",value,extra,"计入额外蓄力"),motion,port);
    }
    Set("length",basic.Length,alt.Length);Set("queue",basic.Queue,alt.Queue);
    foreach(var (k,f) in after)Set("after_"+k,f,alt.After.GetValueOrDefault(k,alt.Length));
    return motion;
  }

  const string TideMode="魔王武装 · 近战状态",TideBegin="近战起始帧",TideReset="六命 · 已施放近战爆发";
  static BlueprintNode TideRecovery(SkillCanvas g){
    var duration=g.Op("subtract",g.N("frame","当前战斗帧"),g.Get(TideBegin),"近战持续帧");
    BlueprintNode Before(int frames,BlueprintNode yes,BlueprintNode no)=>
      g.Choose(g.Op("lt",duration,g.Const(frames)),yes,no,"持续不足 "+frames+" 帧");
    var cd=Before(1800,g.Op("add",g.Const(360),duration,"持续时长加六秒"),g.Const(2700,"强制结束"));
    cd=Before(480,g.Op("add",g.Const(300),duration,"持续时长加五秒"),cd);
    cd=Before(300,g.Const(540),cd);
    cd=Before(240,g.Const(480),cd);
    cd=Before(120,g.Const(420),cd);
    var quick=g.Choose(ConsAt(g,1),g.Op("floor",Scale(g,cd,.8)),cd,"一命 · 冷却缩减");
    return g.Choose(Is(g,TideReset),g.Const(0),quick,"六命 · 退出近战后重置冷却");
  }
  static (BlueprintNode dash,BlueprintNode walk) MovingFrom(SkillCanvas g){
    var fields=new AtomicEffects(g);
    var state=fields.Actor("motionState");
    return (g.Op("eq",state,fields.StateMenu("dash"),"冲刺后"),g.Op("eq",state,fields.StateMenu("walk"),"行走后"));
  }
  static void TideMotion(SkillCanvas g){
    var close=Has(g,TideMode);
    var (dash,walk)=MovingFrom(g);
    var moving=g.Op("or",dash,walk,"行走或冲刺后");
    var m=g.Motion(19,new(){["attack"]=19,["burst"]=19,["dash"]=19,["jump"]=21,["swap"]=39});
    var cache=new Dictionary<(int,int,int),BlueprintNode>();
    BlueprintNode Pick(int idle,int d,int w){
      if(cache.TryGetValue((idle,d,w),out var result))return result;
      var v=g.Const(idle);
      if(d==w&&d!=idle)v=g.Choose(moving,g.Const(d),v,"移动后");
      else{
        if(d!=idle)v=g.Choose(dash,g.Const(d),v,"冲刺后");
        if(w!=idle)v=g.Choose(walk,g.Const(w),v,"行走后");
      }
      return cache[(idle,d,w)]=v;
    }
    void Set(string port,int a,int b,int c,int x,int y,int z)=>
       g.Data(g.Choose(close,Pick(x,y,z),Pick(a,b,c),"收起或展开武装"),m,port);
    Set("length",39,24,24,18,23,24);
    Set("queue",19,3,4,16,3,3);
    Set("after_attack",19,17,5,17,13,5);
    Set("after_burst",19,17,4,18,16,5);
    Set("after_dash",19,22,5,17,22,6);
    Set("after_jump",21,3,4,17,3,3);
    Set("after_swap",39,24,24,16,23,24);
    Set("cooldownDelay",14,0,0,11,0,0);
    g.Data(g.Choose(close,TideRecovery(g),g.Const(60),"重新切换武装的冷却"),m,"cooldown");
  }
  void FoulLegacy(J pkg){
    Bind(pkg,"walk",WalkMotion(4),4);
    foreach(var level in new[]{3,5}){ActorLayout.AddCons(pkg,level);Plus(pkg,level,level==3?"skill":"burst");}
    var root=new SkillCanvas(Title(1));
    root.Resource(TideBegin,9999999);root.Resource(TideReset,1);
    TideMotion(root);TideDefeat(root);
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,TideMode));
    var leave=root.Group("leave","退场或到时 · 重新计算战技冷却");
    var restart=leave.Cmd("skillUseCD","退出近战 · 启动冷却","skill",value:TideRecovery(leave));
    leave.Chain(leave.Test(Has(leave,TideMode),"处于近战状态"),leave.Cmd("skillResetCD","清除原有冷却","skill"),
      Seq(leave,If(leave,leave.Op("not",Is(leave,TideReset)),"需要重新冷却",restart),
        Steps(leave,Status(leave,TideMode,0),leave.Set(TideReset,0))));
    root.Wire(root.Entry("切换至后台","swap"),root.Invoke("leave"));
    var g=root.Cue("arm","切换武装",0,false,"stance","武装姿态");
    var (dash,walk)=MovingFrom(g);
    var delay=g.Choose(g.Op("or",dash,walk),g.Const(3),g.Const(16),"移动后提前命中");
    var hit=ActionHit(g,"魔王武装 · 狂澜",Spell(1,0,"hydro",3,0,51.75,2),"skill","进入近战",snapshotFrames:delay);
    var enter=Steps(g,g.Write(TideBegin,g.N("frame","当前战斗帧")),HaltStatus(g,TideMode,1800),hit,
      g.Timer(1800,"三十秒后强制结束",g.Invoke("leave"),"character"));
    If(g,Has(g,TideMode),"收起或展开武装",Steps(g,Status(g,TideMode,0),g.Set(TideReset,0)),enter);
    Bind(pkg,"skill",root,39,60);
    TideCharge(pkg);
    TideBurst(pkg);
  }
}
