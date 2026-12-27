namespace Rotation;

sealed partial class AtomicActors {
  const string HunterMark="弋猎印记",HunterStacks="猎者之准 · 层数",HunterWindow="猎者之准",HuntField="轰霆猎场";
  void HunterPrecision(J pkg){
    var g=new SkillCanvas(HunterWindow);
    g.Resource(HunterStacks,2);
    var stacks=g.Choose(Has(g,HunterWindow),g.Get(HunterStacks),g.Const(0),"以角色时钟判定有效层数");
    var bonus=GiveStat(g,HunterWindow,"atk%",g.Op("multiply",TalentBy(g,1,0,"每层攻击力提升"),stacks),0,"active");
    var extra=GiveStat(g,"复夺旌幡 · 双层提升元素精通","em",g.Choose(g.Op("ge",stacks,g.Const(2)),g.Const(100),g.Const(0)),0,"active");
    var stellar=g.Choose(Has(g,"polestar"),Scale(g,stacks,.2),g.Const(0),"辉映 · 星超导");
    var star=g.Cmd("skillReact","星赴险域","星赴险域",value:stellar,configure:n=>{n.Who="active";n.HitTag="stellarconduct";});
    g.Chain(g.Entry("监听猎者之准","init"),bonus,extra,star);
    AddTalent(pkg,"innate",g);
  }
  static void HunterContact(SkillCanvas g,BlueprintNode hit,bool apply){
    var gain=g.Choose(AllTrue(g,ConsAt(g,6),Has(g,HunterWindow)),g.Const(2),g.Const(1),"复夺旌幡 · 上限两层");
    var consume=Steps(g,MarkFor(g,HunterMark,0),g.Write(HunterStacks,gain),HaltStatus(g,HunterWindow,902));
    var action=If(g,TargetMark(g,HunterMark),"本次实际命中的敌人有弋猎印记",consume,apply?MarkFor(g,HunterMark,902):null);
    g.Respond(hit,"contact",g.Timer(6,"六帧后检查印记",action,"independent"));
  }
  static BlueprintNode HunterRelease(SkillCanvas g,bool ongoing=false){
    BlueprintNode Arg(ActionArgument a,string label)=>ongoing?g.Query("priorArg",a.Key,label):Param(g,a.Key,label,a.Help);
    var duration=Arg(HunterAim.Duration,"按住帧数");
    var legacy=g.Op("gt",Arg(HunterAim.Full,"完整长按"),g.Const(0));
    var requested=g.Op("min",g.Const(HunterAim.Max),g.Op("max",g.Const(HunterAim.Start),duration),"限制在有效松手区间");
    return g.Choose(g.Op("gt",duration,g.Const(0)),requested,g.Choose(legacy,g.Const(HunterAim.Legacy),g.Const(0)),"松手帧 · 零为点按");
  }
  void HunterSkill(SkillCanvas g,BlueprintNode m,CastData p){
    g.Resource(HunterStacks,2);
    var release=HunterRelease(g);
    var held=g.Op("gt",release,g.Const(0),"长按瞄准");
    void Pair(string key,int tap,int full)=>g.Data(g.Choose(held,g.Op("add",release,g.Const(full-HunterAim.Legacy)),g.Const(tap)),m,key);
    Pair("length",p.Length,142);Pair("queue",p.Queue,137);Pair("cooldownDelay",p.CDAt,111);
    foreach(string key in p.Frames.Keys.Union(new[]{"attack","burst","dash","jump","swap"})){
      m.Timing.Cancel.TryAdd(key,p.Length);
      Pair("after_"+key,p.Frames.GetValueOrDefault(key,p.Length),key switch{"swap"=>137,"attack" or "burst" or "dash" or "jump"=>138,_=>142});
    }
    var first=g.Const(HunterAim.Start,"扇形初现帧");
    var full=g.Const(HunterAim.FullFrame,"扇形展开完成帧");
    var reach=g.Const(HunterAim.Radius,"最大射程（米）");
    var spread=g.Const(HunterAim.Spread,"判定扇形开角");
    g.Data(release,m,"aimRelease");g.Data(g.Const(HunterAim.Turn,"起手朝向左右各限"),m,"aimTurn");
    g.Data(first,m,"aimStart");g.Data(full,m,"aimFull");g.Data(reach,m,"aimRadius");g.Data(spread,m,"aimAngle");
    BlueprintNode Age(BlueprintNode f)=>g.Op("max",g.Const(1),g.Op("add",g.Op("subtract",f,first),g.Const(1)));
    var progress=g.Op("min",g.Const(1),g.Op("divide",Age(release),Age(full)),"松手时的展开进度");
    var radius=g.Op("multiply",reach,progress,"松手时的扇形半径");
    BlueprintNode Shot(bool hold){
      var h=p.Hits[0];
      if(hold)h=h with{Delay=HunterAim.Impact,Snapshot=HunterAim.Impact,Shape="fan",Width=HunterAim.Radius,Length=0,Angle=HunterAim.Spread};
      var hit=ActionHit(g,hold?"伏袭霆击 · 长按":"伏袭霆击 · 点按",h,"skill","伏袭霆击",rate:hold?TalentBy(g,1,1,"长按伤害"):null,
        radius:hold?radius:null,fanAngle:hold?spread:null);
      SpellParticle(g,hit,0,"electro");HunterContact(g,hit,true);
      return hit;
    }
    var fire=g.Timer(HunterAim.Legacy,"松手锁定方向与扇形",Shot(true));
    g.Data(release,fire,"delay");
    g.Wire(g.Entry("释放伏袭霆击","begin"),If(g,held,"长按瞄准",fire,Shot(false)));
  }
  void HuntingField(SkillCanvas root,CastData p){
    root.Resource(HunterStacks,2);
    var g=root.Cue("hunt",HuntField,0,false,"attacks","领域与协同攻击");
    var panel=Part(g,"skillCaptureStats","保存猎场与图加林共用的施放面板");
    var field=ActionHit(g,HuntField,p.Hits[0],"burst","领域伤害",stored:panel);
    var marked=g.N("filterSet","优先锁定离主目标最近的弋猎印记",n=>{n.Text="primary";n.Element="any";n.Status="distance";n.Num=1;n.WithStatus=HunterMark;});
    Target(g,marked,"enemies","input");
    var options=g.N("combineSet","无印记时攻击主目标",n=>n.Text="union");
    g.Wire(marked,options,"left","objects");Target(g,options,"primary","right");
    var locate=Iterate(g,options,"选择第一个可用目标");
    var first=g.N("eq","不重复发射");g.Wire(locate,first,"a","index");g.Data(g.Const(0),first,"b");
    var dog=ActionHit(g,"图加林",p.Hits[1] with{Center="current"},"burst","图加林攻击",stored:panel);
    g.Wire(locate,Steps(g,g.Test(first),dog),"in","each");
    HunterContact(g,dog,false);
    var mark=g.Cmd("skillMarkEnemy","长嗥远讯 · 对主目标施加弋猎印记",HunterMark,configure:n=>{n.Duration=902;n.Hitlag=true;});
    Target(g,mark,"primary");
    var heal=Healing(g,"惊醒沉睡的林线",Scale(g,g.Query("atk"),1.2),"active",Given(g));
    var extra=Healing(g,"衔取猎品",Scale(g,g.Query("atk"),.6),"active",Given(g));
    var low=g.N("filterSet","生命值比例最低的一名队员",n=>{n.Text="player";n.Status="lowRatio";n.Num=1;n.Element="any";});
    Target(g,low,"team","input");g.Wire(low,extra,"objects","objects");
    var aid=Seq(g,If(g,HasAsc(g,1),"突破一阶",heal),If(g,ConsAt(g,4),"四命",extra));
    var follow=g.Timer(p.Hits[1].At-p.Hits[0].At,"图加林追击",Steps(g,locate,aid),"independent");
    var bite=Param(g,"follow","图加林追击延迟","从每轮猎场命中到图加林追击的帧数。默认 39，近身木桩参考 44。",39);
    g.Data(g.Op("min",g.Const(600),g.Op("max",g.Const(1),bite)),follow,"delay");
    var tick=Steps(g,field,Seq(g,If(g,ConsAt(g,2),"二命 · 猎场叠印",mark),follow));
    var work=If(g,Has(g,HuntField),"猎场仍在持续",tick,StopSample(g,HuntField));
    var clock=Slot(g,HuntField,PulseTask(g,"猎场周期放电",p.Hits[0].At-1,p.Hits[2].At-p.Hits[0].At,36000,work));
    var initial=Param(g,"first","猎场首次命中","从施放爆发到猎场首次命中的帧数。默认 79，近身木桩参考 89。",p.Hits[0].At);
    var start=g.Op("min",g.Const(600),g.Op("max",g.Const(2),initial));
    g.Data(g.Op("subtract",start,g.Const(1),"扣除保存面板的一帧"),clock,"first");
    var live=HaltStatus(g,HuntField,840);
    g.Data(g.Choose(ConsAt(g,2),g.Const(1200),g.Const(840),"二命延长六秒"),live,"duration");
    g.Chain(live,g.Timer(1,"爆发施放效果生效后记录面板",Steps(g,panel,clock),"independent"));
  }
}
