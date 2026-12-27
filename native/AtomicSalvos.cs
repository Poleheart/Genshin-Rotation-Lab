namespace Rotation;

sealed partial class AtomicActors {
  void SparkWaves(SkillCanvas root,CastData p){
    const string field="轰轰火花";
    var g=root.Cue("sparks","爆发快照与六轮火花",0,false,"sparks","自动攻击");
    var capture=Part(g,"skillCaptureStats","施放后第 100 帧留存面板");
    var host=Slot(g,field,g.N("skillHost","火花持续期间",n=>{n.Duration=746;n.Text="replace";}));
    var save=Slot(g,field,g.N("skillStorePanel","记录爆发面板"));
    g.Wire(capture,save,"stored","stored");
    var commands=new List<BlueprintNode>{host,g.Timer(100,"记录爆发面板",Steps(g,capture,save),"independent")};
    foreach(int frame in p.Hits.Select(h=>h.At).Distinct()){
      var load=Slot(g,field,g.N("skillLoadPanel","读取施放时属性"));
      BlueprintNode Hit(int delay)=>ActionHit(g,"轰轰火花",p.Hits[0] with{Delay=delay,NoImpulse=true},"burst","轰轰火花",stored:load);
      BlueprintNode Bonus(int delay,double chance){
        var draw=DrawReal(g,"额外火花概率");
        return Steps(g,draw,If(g,g.Op("lt",draw,g.Const(chance)),"额外发射一枚",Hit(delay)));
      }
      var wave=Steps(g,load,Hit(0),Hit(12),Seq(g,Bonus(12,.3),Steps(g,Hit(24),Bonus(24,.5))));
      commands.Add(g.Timer(frame,"第 "+frame+" 帧齐射",wave,"independent"));
    }
    commands.Add(FireworkBurst(root,g,field));
    g.Chain([..commands]);
  }

  void DreamSnacks(SkillCanvas root,HitData h){
    var g=root.Cue("snacks","梦见风名物 · 每 90 帧生成一份",0,false,"snacks","点心");
    BlueprintNode y=DrawReal(g,"纵向距离"),sy=DrawReal(g,"纵向符号");
    BlueprintNode x=DrawReal(g,"横向距离"),sx=DrawReal(g,"横向符号");
    BlueprintNode Signed(BlueprintNode dist,BlueprintNode sign)=>
      g.Op("multiply",dist,g.Choose(g.Op("gt",sign,g.Const(.5)),g.Const(-1),g.Const(1)),"一米内随机偏移");
    var pickup=Param(g,"pickup","拾取所需帧","从生成起计，最早 18 帧接触拾取。超过拾取范围时留场，240 帧后自动引爆。",18);
    var wait=g.Op("min",g.Const(240),g.Op("max",g.Const(18),pickup),"拾取或到期");
    var snap=Part(g,"skillCaptureStats","生成时留存面板");
    var nearest=EnemiesIn(g,"六米内最近的敌人",6,limit:1);
    nearest.Status="distance";
    BlueprintNode Sample(string key){
      var v=g.N("summarize",SharedNodes.Properties[key],n=>{n.Text="max";n.Key=key;});
      g.Wire(nearest,v,"objects","objects");return v;
    }
    var dist=Sample("playerDistance");
    var radius=Sample("hitRadius");
    var fraction=g.Choose(g.Op("gt",radius,g.Const(0)),g.Op("divide",radius,g.Op("max",dist,g.Const(.000001))),g.Const(.5),"沿朝向角色的方向移至敌人边缘");
    BlueprintNode Point(string axis,BlueprintNode jitter){
      var player=new AtomicEffects(g).ActiveStat(axis,"场上角色"+SharedNodes.Properties[axis]);
      var target=Sample(axis);
      var edge=g.Op("add",target,g.Op("multiply",g.Op("subtract",player,target),fraction));
      return g.Op("add",g.Choose(g.Op("gt",dist,g.Const(0)),g.Op("subtract",edge,player),g.Const(0),"无目标时在场上角色身边"),jitter);
    }
    var px=Point("x",Signed(x,sx));var py=Point("y",Signed(y,sy));
    var dx=new AtomicEffects(g).ActiveStat("dx","角色朝向 X");
    var dy=new AtomicEffects(g).ActiveStat("dy","角色朝向 Y");
    var localX=g.Op("subtract",g.Op("multiply",px,dy),g.Op("multiply",py,dx),"转为角色横向偏移");
    var localY=g.Op("add",g.Op("multiply",px,dx),g.Op("multiply",py,dy),"转为角色纵向偏移");
    const int kind=10901;
    DreamFood(root);
    BlueprintNode Create(string key){
      var host=Slot(g,key,g.N("skillHost",key,n=>{n.Duration=240;n.Text="replace";n.ObjectClass=kind;}));
      g.Data(localX,host,"offsetX");g.Data(localY,host,"offsetY");g.Data(wait,host,"payload");
      var save=Slot(g,key,g.N("skillStorePanel","记录本份点心面板"));
      g.Wire(host,save,"in","created");g.Wire(snap,save,"stored","stored");
      var load=Slot(g,key,g.N("skillLoadPanel","取回本份点心面板"));
      g.Wire(host,load,"in","finish");
      var blast=ActionHit(g,"梦念冲击波",h with{Delay=0,Center="object"},"burst","梦念冲击波",stored:load);
      var taken=g.Op("not",HatFlag(g,ReadHat(g,key),"dismissed","未被拾取"),null,"主动拾取");
      var heal=g.Invoke("snackHeal");
      var high=g.Op("gt",new AtomicEffects(g).ActiveStat("hpRatio","场上角色生命值比例"),g.Const(.7),"生命高于 70%");
      var all=ChainParts(g,If(g,DreamRevealed(g),"谕示 · 额外治疗",g.Invoke("snackExtra")),blast,heal,g.Invoke("snackEnergy"));
      var pickupEffect=If(g,Is(g,DreamC4),"四命 · 伤害与治疗同时生效",all,If(g,high,"按生命值选择",blast,heal));
      g.Wire(load,If(g,taken,"拾取或到期",pickupEffect,blast));
      return host;
    }
    string[] keys=["梦见风名物 · 甲","梦见风名物 · 乙","梦见风名物 · 丙"];
    // Three 240-frame lifetimes can overlap at 90-frame spawn intervals.
    var make=Create(keys[2]);
    for(int i=1;i>=0;i--)make=If(g,HatFlag(g,ReadHat(g,keys[i]),"alive","当前槽空闲"),"选空闲槽",Create(keys[i]),make);
    PulseTask(g,"八份点心",h.At,90,8,Steps(g,y,sy,x,sx,snap,make));
    var scan=root.Cue("checkSnacks","场上角色接触点心",0,false,"pickup","接触拾取");
    var each=scan.N("skillObjects","逐份检查尚未拾取的点心",n=>{n.Text="summon";n.ObjectClass=kind;n.PickOrder="born";n.Num=0;});
    var read=scan.N("skillSummonRead","读取落点与存续帧");scan.Wire(each,read,"slot","slot");
    var take=scan.N("skillDismiss","拾取当前点心");scan.Wire(each,take,"slot","slot");
    var ready=scan.N("ge","已过最短拾取时间");
    scan.Wire(read,ready,"a","elapsed");scan.Wire(read,ready,"b","payload");
    var within=scan.N("le","点心在拾取范围内");scan.Wire(read,within,"a","distance");
    var normal=scan.Const(2.5,"普通拾取范围");
    var enlarged=scan.Op("add",Scale(scan,normal,2.1),new AtomicEffects(scan).ActiveStat("hitRadius","前台碰撞半径"));
    scan.Data(scan.Choose(Has(scan,Dream),enlarged,normal,"梦浮扩大拾取范围"),within,"b");
    scan.Wire(each,If(scan,scan.Op("and",ready,within),"接触后拾取",take),"in","each");
    PulseTask(scan,"逐帧检查地上的点心",h.At+17,1,852,scan.Timer(1,"接触检测",each,"contact"));
  }
  void DreamFood(SkillCanvas root){
    const string used="梦见风名物 · 本轮返能次数";
    root.Resource(used,4,0,false,true);root.Resource(DreamC4,1);
    var g=root.Group("snackHeal","拾取者治疗");
    var amount=g.Op("add",g.Op("multiply",g.Query("em"),TalentBy(g,2,0,"元素精通倍率")),TalentBy(g,2,1,"固定治疗量"));
    var bonus=g.Op("add",Given(g),g.Choose(new AtomicEffects(g).Actor("isActive"),g.Const(1),g.Const(0),"本人拾取额外治疗加成"));
    var heal=Healing(g,"梦见风名物",amount,"active",bonus);
    g=root.Group("snackExtra","谕示 · 额外治疗");
    var ally=g.N("filterSet","生命值比例最低的其他队员",n=>{n.Text="player";n.Status="lowRatio";n.Num=1;n.Element="any";});
    Target(g,ally,"others","input");
    var more=Healing(g,"梦见风名物 · 额外治疗",Scale(g,g.Query("em"),2.66),"self",Given(g));
    g.Wire(ally,more,"objects","objects");
    g=root.Group("snackEnergy","拾取时恢复能量");
    var energy=If(g,g.Op("lt",g.Get(used),g.Const(4)),"四命至多四次",Steps(g,g.Add(used,1),g.Cmd("skillEnergy","回复五点能量",used,5)));
  }
  void SkullShots(SkillCanvas root,HitData h){
    var g=root.Cue("skulls","锁定至多三名敌人",0,false,"skulls","灵髑");
    var each=Iterate(g,EnemiesIn(g,"附近目标",7,limit:3),"逐个选择敌人");
    var random=g.N("draw","灵髑随机延迟",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=30;});
    var delay=g.Op("add",g.Const(205,"冰风暴与灵髑基础延迟"),random);
    var hit=ActionHit(g,"灵髑",h with{Center="current"},"burst","灵髑");
    var launch=g.Timer(205,"每枚灵髑各自恢复夜魂并命中",Seq(g,OpalGain(g,3),hit),"independentCharacter");
    g.Data(delay,launch,"delay");
    g.Wire(each,Steps(g,random,launch),"in","each");
  }
}
