namespace Rotation;

sealed partial class AtomicActors {
  // These declare regular shared switches. Each unlock remains a separate
  // source and can be replaced without editing the consuming action.
  static void TalentFlags(J pkg,params (string slot,string title)[] items){
    foreach(var (slot,title) in items)TraitSwitch(pkg,slot,title,title);
  }
  static void FlagInputs(SkillCanvas g,params string[] names){
    foreach(string name in names)g.Resource(name,1);
  }
  const string FallingStar="荒星 · 下一个槽位",RockShort="破碎的绝岩 · 冷却缩短",RockEnd="狂乱的崩岩 · 末段追击",
    StoneCrit="巍然的青岩 · 岩嶂内暴击率",StoneBreak="不稳的熔岩 · 荒星碎裂",
    StoneReturn="险峻的重岩 · 冲击波回能",StoneLong="永世的磐岩 · 延长持续时间",
    EarthCenter="岩嶂中心",EarthMark="本轮冲击波已经返能",EarthRefund="冲击波已返能敌人数",EarthRow="岩嶂 · 当前区域";
  static void StoneTalents(J pkg)=>TalentFlags(pkg,("a1",RockShort),("a4",RockEnd),("c1",StoneCrit),("c2",StoneBreak),("c4",StoneReturn),("c6",StoneLong));

  static BlueprintNode RockObject(SkillCanvas g,string key,bool wall,double x=0,double y=0){
    var host=Slot(g,key,g.N("skillHost",key,n=>{n.Text="replace";n.Duration=wall?900:1800;}));
    var life=g.Choose(Is(g,StoneLong),g.Const(wall?1200:2400),g.Const(wall?900:1800),"六命延长存在时间");
    g.Data(life,host,"duration");
    var rock=Slot(g,key,g.N("skillConstruct",wall?"岩嶂 · 不占三座上限":"荒星 · 加入造物队列",n=>{
      n.Text=wall?"traveler_burst":"traveler_skill";n.Shared=!wall;n.Max=1;n.OffsetX=x;n.OffsetY=y;
    }));
    if(wall)g.Wire(host,rock,"in","created");
    else{
      var primary=Iterate(g,Members(g,"primary"),"读取主目标的落点");
      var move=Slot(g,key,g.N("skillRelocate","将荒星定位到落点",n=>n.Shared=true));
      g.Data(Property(g,primary,"x","object"),move,"offsetX");
      g.Data(Property(g,primary,"y","object"),move,"offsetY");
      g.Wire(host,primary,"in","created");
      g.Wire(primary,move,"in","each");g.Wire(move,rock);
    }
    return host;
  }
  void StoneSkill(SkillCanvas root,CastData p){
    FlagInputs(root,RockShort,StoneBreak,StoneLong);
    bool girl=id=="luminegeo";
    static BlueprintNode Hold(SkillCanvas g)=>g.Op("gt",Param(g,"short_hold","短按瞄准","正数使用短按瞄准动作"),g.Const(0));
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var hold=Hold(root);
    void Timing(string port,int tap,int quick)=>root.Data(root.Choose(hold,root.Const(quick),root.Const(tap)),motion,port);
    Timing("queue",p.Queue,31);Timing("length",p.Length,54);Timing("cooldownDelay",p.CDAt,25);
    foreach(var (key,value) in p.Frames)Timing("after_"+key,value,key switch{"dash"=>31,"jump"=>girl?32:31,"swap"=>girl?40:39,_=>54});
    root.Data(root.Choose(Is(root,RockShort),root.Const(360),root.Const(p.CD),"突破一 · 缩短冷却"),motion,"cooldown");
    root.Resource(FallingStar,3);
    var place=root.Group("star","在主目标位置放置荒星");
    BlueprintNode branch=null;
    // A fourth slot allows the construct handler to evict the oldest of
    // three rocks in the same order as other characters' constructs.
    for(int i=3;i>=0;i--){
      string key="荒星 "+(i+1),code="stone"+i;
      var sub=root.Group(code,key+" · 岩造物与破碎攻击");
      var body=RockObject(sub,key,false);
      var hit=ActionHit(sub,"荒星破碎",p.Hits[0] with{Delay=0,Snapshot=0,Center="object"},"skill","荒星破碎");
      sub.Wire(body,If(sub,Is(sub,StoneBreak),"二命 · 荒星破碎时",hit),"in","end");
      var next=Steps(place,place.Set(FallingStar,(i+1)%4),place.Invoke(code));
      branch=i==3?next:If(place,Same(place,FallingStar,i),"使用"+key,next,branch);
    }
    var g=root.Cue("land","荒星 · 快照、命中与放置",0,false,"geo","场上岩造物");
    var shortHold=Hold(g);
    var flight=g.Choose(shortHold,g.Const(5),g.Const(38),"快照后延迟");
    var strike=ActionHit(g,Title(1),p.Hits[0],"skill","星陨剑",flightFrames:flight);
    SpellParticle(g,strike,0,"geo");
    var spawn=g.Timer(62,"荒星落地",g.Invoke("star"),"independent");
    g.Data(g.Choose(shortHold,g.Const(29),g.Const(62)),spawn,"delay");
    var omit=g.Op("eq",Param(g,"no_meteorite","不留下荒星","1 只造成伤害，不生成岩造物。"),g.Const(1));
    g.Wire(strike,If(g,g.Op("not",omit),"生成荒星",spawn));
  }
  void StoneBurst(SkillCanvas root,CastData p){
    FlagInputs(root,StoneCrit,StoneReturn,StoneLong);root.Resource(EarthRow,1);
    root.Resource(EarthRefund,5,0,false,true);
    var g=root.Cue("wake","岩潮叠嶂 · 冲击波",0,false,"geo","场上岩造物");
    var wave=g.N("skillRepeat","逐道安排冲击波",n=>n.Num=4);
    var hits=Param(g,"hits","冲击波次数","默认四道，间隔 15 帧。0 至 4 道。",4);
    g.Data(g.Op("min",g.Const(4),g.Op("max",g.Const(1),hits)),wave,"count");
    var time=g.Op("add",g.Const(51),Scale(g,wave,15),"本次冲击波命中帧");
    var hit=ActionHit(g,Title(2),p.Hits[0],"burst","冲击波",flightFrames:time);
    g.Wire(wave,hit,"in","each");
    var clear=g.Cmd("skillMarkEnemy","清除上次回能记录",EarthMark,configure:n=>n.Duration=0);
    Target(g,clear,"enemies");
    static string Center(int index)=>EarthCenter+" · "+(index+1);
    BlueprintNode At(int index)=>Slot(g,Center(index),g.N("skillHost",Center(index),n=>{n.Text="replace";n.Duration=1260;}));
    var center=If(g,Is(g,EarthRow),"记录本次岩嶂中心",At(1),At(0));
    Seq(g,center,Steps(g,clear,If(g,g.Op("gt",hits,g.Const(0)),"有冲击波",wave)));
    var available=g.Op("lt",g.Get(EarthRefund),g.Const(5),"最多五名敌人");
    var once=AllTrue(g,Is(g,StoneReturn),available,g.Op("not",TargetMark(g,EarthMark)));
    var refund=g.Cmd("skillEnergy","每个目标首次命中返还 5 点能量",StoneReturn,5);
    g.Wire(hit,If(g,once,"四命 · 去重返能",Steps(g,MarkFor(g,EarthMark,900),g.Add(EarthRefund,1),refund)),"in","contact");
    const string refresh="岩嶂 · 刷新一命";
    root.Resource(refresh,999999).Exposed=false;
    // Both rings renew the same grant, even when their centers overlap.
    var grant=ActiveBuff(root,StoneCrit,"cr",root.Const(.1),120);
    var guard=root.N("constructMod","巍然的青岩 · 受到削韧降低",n=>ModSignature.Select(n,ModSignature.Poise));
    root.Data(new AtomicEffects(root).Percent(30,"受到削韧降低 30%"),guard);
    var bind=ActiveOnly(root,root.N("bindMod","岩嶂内抗打断",n=>{
      n.Text="timer";n.Duration=120;n.Hitlag=true;n.Key=StoneCrit;n.Who="self";n.Allowed=[];
    }));
    root.Wire(guard,bind,ModifierNodes.AddSlot(bind,StoneCrit),"effect");
    root.Chain(root.Entry("统一刷新前台角色","change",variable:refresh),grant,bind);
    var walls=root.Cue("walls","岩嶂与一命区域",35,false,"geo","场上岩造物");
    var location=new[]{(2.75,6.67),(2.75,-6.67),(-2.75,-6.67),(-2.75,6.67)};
    BlueprintNode Ring(int index){
      var part=root.Group("row"+index,"独立岩嶂区域 "+(index+1));
      var max=Param(part,"construct_limit","岩嶂数量","允许 0 至 4 座岩嶂。",4);
      var positions=location.Select((pos,i)=>If(part,part.Op("gt",max,part.Const(i)),"生成第 "+(i+1)+" 座",
        RockObject(part,"岩嶂 "+(index+1)+" · "+(i+1),true,pos.Item1,pos.Item2))).ToArray();
      var member=Iterate(part,Members(part,"active"),"按当帧前台角色检查");
      var wall=Property(part,member,"constructDistance","object");wall.Stat="traveler_burst";
      var inside=part.N("le","角色距岩嶂中心不超过 7 米");
      part.Wire(ReadHat(part,Center(index)),inside,"a","distance");part.Data(part.Const(7),inside,"b");
      var grant=part.Add(refresh,1);
      var check=If(part,part.Op("ge",wall,part.Const(0)),"场上存在岩嶂",If(part,inside,"位于岩嶂区域",grant));
      part.Wire(member,check,"in","each");
      // The final frame removes these walls before the next sample.
      // Another surviving ring cannot grant this ring an extra tick.
      var pulse=PulseTask(part,"一命 · 每秒检查位置",60,60,14,member);
      part.Data(part.Choose(Is(part,StoneLong),part.Const(19),part.Const(14)),pulse,"count");
      ChainParts(part,[..positions,If(part,part.Op("and",Is(part,StoneCrit),part.Op("gt",max,part.Const(0))),"一命 · 生成岩嶂后生效",pulse)]);
      return Steps(walls,walls.Set(EarthRow,1-index),walls.Invoke("row"+index));
    }
    If(walls,Is(walls,EarthRow),"与前一次岩嶂独立计时",Ring(1),Ring(0));
  }
}
