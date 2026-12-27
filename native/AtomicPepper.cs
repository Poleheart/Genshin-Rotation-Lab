namespace Rotation;

sealed partial class AtomicActors {
  const string PepperA1="交叉火力",PepperA4="绝云朝天椒",PepperC1="外酥里嫩",PepperC2="大火宽油",PepperC4="文火慢煨",PepperC6="大龙卷旋火轮";
  static void PepperTraits(J pkg)=>TalentFlags(pkg,("a1",PepperA1),("a4",PepperA4),("c1",PepperC1),("c2",PepperC2),("c4",PepperC4),("c6",PepperC6));
  void PandaSkill(SkillCanvas root,CastData p){
    const string slot="锅巴";
    FlagInputs(root,PepperA1,PepperA4,PepperC1);
    var g=root.Cue("panda","锅巴出击 · 每次喷火沿用召唤时面板",13,false,"panda","锅巴出击");
    var host=Slot(g,slot,g.N("skillHost","召唤锅巴",n=>{n.Text="replace";n.Duration=438;n.SpawnY=1.3;n.ElementRadius=.2;}));
    var snap=Part(g,"skillCaptureStats","锅巴出场时留存面板");
    var save=Slot(g,slot,g.N("skillStorePanel","保存喷火面板"));
    var load=Slot(g,slot,g.N("skillLoadPanel","读取喷火面板"));
    var radius=g.Choose(Is(g,PepperA1),g.Const(6),g.Const(5),"交叉火力 · 距离延长两成");
    var body=ReadHat(g,slot);
    var near=EnemiesIn(g,"离锅巴最近的存活敌人",120,"object",1);near.Status="distance";
    var aim=Iterate(g,near,"喷火前转向最近目标");
    BlueprintNode Delta(string axis){
      var delta=g.N("subtract","目标相对锅巴的 "+axis+" 坐标");
      g.Data(Property(g,aim,axis,"object"),delta,"a");g.Wire(body,delta,"b",axis);return delta;
    }
    var facing=g.Op("bearing",Delta("x"),Delta("y"),"本次喷火方向");
    var hit=ActionHit(g,"锅巴喷火",p.Hits[0] with{At=0,Y=0,Center="object"},"skill","锅巴",stored:load,radius:radius,keepCallbacks:true,rotation:facing);
    g.Wire(aim,hit,"in","each");
    SpellParticle(g,hit,0,"pyro");
    g.Respond(hit,"contact",If(g,Is(g,PepperC1),"一命 · 命中后降低火抗",Shred(g,PepperC1,"pyro",g.Const(-.15),360)));
    var window=Slot(g,slot,g.N("skillBodyAura","喷火前的火附着 · 可被吸收和扩散",n=>{n.Element="pyro";n.Value=.8;n.Duration=31;}));
    var timer=PulseTask(g,"每 100 帧喷火 · 共四次",103,100,4,Steps(g,window,load,aim));
    g.Wire(snap,save,"stored","stored");g.Wire(host,timer,"host","ref");
    g.Wire(host,Steps(g,snap,save,timer),"in","created");
    g=root.Cue("pepper","锅巴退场后拾取辣椒",13,false,"panda","锅巴出击");
    var delay=Param(g,"a4_delay","拾取延迟","锅巴消失后经过的帧数。负数不拾取，最多延迟 600 帧。",-1);
    var grant=ActiveBuff(g,PepperA4,"atk%",g.Const(.1),600);
    var pickup=g.Timer(438,"辣椒由拾取时的场上角色获得",grant,"independent");
    g.Data(g.Op("add",g.Const(438),g.Op("min",delay,g.Const(600))),pickup,"delay");
    If(g,AllTrue(g,Is(g,PepperA4),g.Op("ge",delay,g.Const(0))),"解锁辣椒且安排拾取",pickup);
  }
  void PepperExplode(SkillCanvas root,SkillCanvas g,BlueprintNode launch){
    root.Resource(PepperC2,1);
    var flame=casts.Value[id]["burst"].Hits[2] with{At=0,Delay=0,ICD="none",Kind="none",Width=2,Center="target",Rate=[]};
    var hit=ActionHit(g,"油爆",flame,"untyped","油爆",rate:g.Const(.75));
    var target=g.N("sampleObject","普通攻击实际命中的首名敌人");Target(g,target,"current");
    var marked=Property(g,target,"gameStatus","object");marked.Stat=PepperC2;
    var mark=g.Cmd("skillMarkEnemy","油爆标记",PepperC2,configure:n=>{n.Duration=120;n.Hitlag=true;});
    Target(g,mark,"current");
    var wait=g.Timer(120,"标记后两秒引爆",hit,"independentEnemy");
    FirstResponse(g,launch,If(g,AllTrue(g,Is(g,PepperC2),g.Op("not",marked)),"二命 · 末段命中未标记目标",Steps(g,mark,wait)));
  }
}
