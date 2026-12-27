namespace Rotation;

sealed partial class AtomicActors {
  const string HuntFlat="回猎贯鳞炮 · 额外基础伤害",HuntBoost="回猎贯鳞炮 · 本次扩大";
  static BlueprintNode HuntHold(SkillCanvas g,int max){
    var f=Param(g,"hold","长按帧数","开战技时上限 301 帧。回猎贯鳞炮上限 181 帧，长按会改变其发射时机。");
    return g.Op("max",g.Const(0),g.Op("subtract",g.Op("min",f,g.Const(max)),g.Const(1)),"额外长按帧数");
  }
  static BlueprintNode AimCannon(SkillCanvas g)=>g.Op("gt",Param(g,"hold","长按帧数","正数使用长按回猎贯鳞炮。"),g.Const(0));
  static BlueprintNode CannonFrame(SkillCanvas g)=>g.Op("add",g.Choose(AimCannon(g),g.Const(17),g.Const(35)),HuntHold(g,181),"发射帧");
  static void HuntShift(SkillCanvas root,BlueprintNode m,CastData p){
    var follow=Night(root);
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,"夜魂加持",50,follow));
    root.Data(follow,m,"followup");root.Data(follow,m,"keepCooldown");
    var ready=root.Op("ge",root.Query("nightPoints"),root.Const(20),"夜魂值已满");
    root.Data(root.Op("or",root.Op("not",follow),ready),m,"canStart");
    var hold=HuntHold(root,301);var release=CannonFrame(root);
    root.Data(root.Op("add",hold,root.Const(9)),m,"cooldownDelay");
    void Pick(string key,int initial,int shot){
      var a=root.Op("add",root.Const(initial),hold);
      var b=root.Op("add",root.Const(shot),release);
      root.Data(root.Choose(follow,b,a,"接续时切换为贯鳞炮"),m,key);
    }
    Pick("length",p.Length,100);Pick("queue",p.Queue,24);
    Dictionary<string,int> times=new(){["attack"]=24,["burst"]=24,["dash"]=32,["jump"]=32,["walk"]=36,["swap"]=65};
    foreach(string k in p.Frames.Keys.Union(times.Keys)){
      int basic=p.Frames.GetValueOrDefault(k,p.Length);
      m.Timing.Cancel[k]=basic;Pick("after_"+k,basic,times.GetValueOrDefault(k,100));
    }
  }
  static void HuntExtend(SkillCanvas root){
    var extend=root.Cmd("skillExtend","向伟大圣龙致意 · 夜魂延长 1.7 秒",HuntSpan,configure:n=>n.Duration=102);
    root.Wire(root.Entry("元素爆发延长夜魂","begin"),If(root,InTime(root,HuntSpan),"仍在夜魂加持",extend));
  }
  static void HuntLife(SkillCanvas root){
    var leave=root.Group("leave","撤下游猎状态与敌人标记");
    var clear=leave.Cmd("skillMarkEnemy","清除草元素猎物标记",HuntMark,configure:n=>n.Duration=0);
    Target(leave,clear,"enemies");
    leave.Chain(leave.Test(Night(leave)),leave.Cmd("skillNightClear","清空夜魂值"),leave.Cmd("skillNightEnd","退出夜魂加持"),
      Status(leave,HuntSpan,0),leave.Set(HuntSide,0),leave.Cmd("skillSetNormal","从第一段恢复普通攻击",fallback:1),clear,StopSample(leave,HuntGain));
    root.Wire(root.Entry("切人时退出","swap"),root.Invoke("leave"));
    var g=root.Group("enter","进入夜魂加持");
    var remaining=g.Query("status",HuntSpan);
    var late=g.Timer(102,"延长后到期",g.Invoke("leave"),"independentCharacter");g.Data(remaining,late,"delay");
    var check=If(g,Night(g),"仍处于夜魂加持",If(g,InTime(g,HuntSpan),"爆发已延长时间",late,g.Invoke("leave")));
    var task=g.Timer(610,"检查夜魂加持结束帧",check,"independentCharacter");
    var gain=If(g,Night(g),"持续获得夜魂值",g.Cmd("skillNightGive","恢复 1 点夜魂值",fallback:1));
    var pulse=Slot(g,HuntGain,PulseTask(g,"每半秒恢复",30,30,24,gain));
    g.Chain(g.Cmd("skillNightLimit","夜魂上限",fallback:20),g.Cmd("skillNightBegin","悬猎 · 进入夜魂加持"),
      g.Set(HuntOrb,0),g.Set(HuntLarge,0),HaltStatus(g,HuntSpan,610),task,pulse,g.Timer(21,"首次出现死角",g.Invoke("blind"),"independent"));
  }
  void HuntSkill(SkillCanvas root,BlueprintNode m,CastData p){
    HuntVars(root);HuntContact(root);HuntNewAngle(root);HuntShift(root,m,p);HuntLife(root);
    root.Resource(HuntFlat,1000000,0,false,true).Real=true;
    root.Resource(HuntBoost,1,0,false,true);
    LaunchCannon(root);
    var g=root.Cue("hunt","悬猎 · 施放与接续",0,false,"hunt","悬猎 · 游骋高狩");
    var start=g.Timer(9,"连接目标",g.Invoke("enter"),"independent");
    g.Data(g.Op("add",HuntHold(g,301),g.Const(9)),start,"delay");
    var shot=g.Timer(36,"发射后一帧消耗夜魂值",g.Invoke("cannon"),"independentCharacter");
    g.Data(g.Op("add",CannonFrame(g),g.Const(1)),shot,"delay");
    var flat=g.Op("multiply",g.Query("atk"),Scale(g,g.Get(HuntNotes),3.2),"每层猎人心得转化 320% 攻击力");
    var fire=Steps(g,g.Write(HuntFlat,flat),g.Set(HuntNotes,0),Status(g,HuntNotes,0),shot);
    If(g,Night(g),"回猎贯鳞炮或进入夜魂加持",fire,start);
  }
  void LaunchCannon(SkillCanvas root){
    var g=root.Group("cannon","回猎贯鳞炮与瑞兽之形");
    var panel=g.N("skillCaptureStats","消耗夜魂时记录攻击面板");
    var blind=g.Timer(5,"再次出现死角",g.Invoke("blind"),"independent");
    g.Data(g.Choose(AimCannon(g),g.Const(30),g.Const(5)),blind,"delay");
    var radius=g.Choose(Is(g,HuntBoost),g.Const(5),g.Const(3),"首发半径扩大至 5 米");
    var travel=g.Op("max",g.Const(0),Param(g,"c6_travel","六命弹射飞行帧","二次攻击的飞行时间，默认 50 帧。",50));
    BlueprintNode Impact(bool bounce,string center){
      var h=Spell(1,1,"dendro",3,0,0,center:center,kind:"none",icd:"pair") with{
        Nightsoul=true,IcdTag="KinichScalespikerCannon",IcdGroup="KinichScalespikerCannon"
      };
      var hit=ActionHit(g,bounce?"回猎贯鳞炮 · 弹射":"回猎贯鳞炮",h,"skill","贯鳞炮",stored:panel,flightFrames:bounce?travel:null,
        flat:g.Get(HuntFlat),radius:radius,rate:bounce?g.Const(7):null,keepCallbacks:true);
      var crit=g.Cmd("skillHitStat","七鹦之喙 · 暴击伤害提高 100%",value:g.Get(HuntC1),configure:n=>n.Stat="cd");
      var inc=g.Cmd("skillHitStat","星虎之掌 · 首发伤害提高 100%",value:g.Get(HuntBoost),configure:n=>n.Stat="dmg%");
      g.Respond(hit,"before",Steps(g,crit,inc));
      var drop=g.Cmd("skillParticle","生成 5 枚草元素微粒",HuntOrb,5,configure:n=>n.Element="dendro");
      var first=If(g,g.Op("not",Is(g,HuntOrb)),"本轮首次命中",Steps(g,g.Set(HuntOrb,1),drop));
      g.Respond(hit,"contact",Seq(g,first,g.Invoke("quarry")));
      return hit;
    }
    var target=g.N("filterSet","主目标附近的敌人",n=>{n.Text="primary";n.Status="stable";n.Element="any";n.Overlap=false;});
    var area=g.N("skillRange","弹射范围",n=>{n.Text="circle";n.BoxW=3;n.Num=0;});
    g.Data(radius,area,"width");Target(g,target,"enemies","input");g.Wire(area,target,"area","area");
    var other=g.N("combineSet","排除主目标",n=>n.Text="except");
    g.Wire(target,other,"left","objects");Target(g,other,"primary","right");
    var choose=RandomPick(g,other,"随机选取另一名敌人",Impact(true,"current"),Impact(true,"primary"));
    var bounce=If(g,Is(g,HuntC6),"六命 · 弹射",choose);
    var big=If(g,AllTrue(g,Is(g,HuntC2),g.Op("not",Is(g,HuntLarge))),"本轮首次贯鳞炮",Steps(g,g.Set(HuntBoost,1),g.Set(HuntLarge,1)));
    var land=ChainParts(g,big,Impact(false,"primary"),HuntPower(g),bounce);
    var timer=g.Timer(12,"贯鳞炮飞行",land,"independent");
    g.Data(g.Op("max",g.Const(0),Param(g,"travel","贯鳞炮飞行帧","发射后至命中的时间，默认 12 帧。",12)),timer,"delay");
    g.Chain(g.Cmd("skillNightSpend","消耗全部夜魂值",value:g.Query("nightPoints")),panel,blind,timer);
  }
}
