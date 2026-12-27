namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode RandomPick(SkillCanvas g,BlueprintNode candidates,string label,BlueprintNode apply,BlueprintNode fail=null){
    var frozen=g.N("snapshotSet","锁定当前候选");g.Wire(candidates,frozen,"input","objects");
    var count=g.N("summarize","候选数量",n=>{n.Text="count";n.Key="element";});
    g.Wire(frozen,count,"objects","objects");
    var index=g.N("draw",label,n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
    g.Data(g.Op("subtract",count,g.Const(1),"最大下标"),index,"max");
    var each=Iterate(g,frozen,"查找选中的目标");
    var chosen=g.N("eq","选中当前目标");g.Wire(each,chosen,"a","index");g.Data(index,chosen,"b");
    g.Wire(each,If(g,chosen,"命中选定位置",apply),"in","each");
    return Steps(g,frozen,If(g,g.Op("gt",count,g.Const(0)),"存在候选目标",Steps(g,index,each),fail));
  }
  void RandomField(SkillCanvas root,CastData p){
    const string title="冷静一下鸭",origin="水冷域投出位置";
    FlagInputs(root,DuckFlat,DuckFull);DuckCount(root,DuckWater);
    CastAnchor(root,origin);CastAnchor(root,DuckField,perCast:false);
    root.Observe(DuckField+" · 剩余帧",root.Query("status",DuckLive));
    root.Observe("额外水弹 · 冷却帧",root.Query("status",DuckFollow));
    foreach(var axis in new[]{"X","Y"})root.Observe(DuckField+" · "+(axis=="X"?"横":"纵")+"坐标",
      root.Choose(InTime(root,DuckLive),CastPoint(root,DuckField,axis),root.Const(0)));
    var h=p.Hits[0] with{Center="current"};
    var g=root.Cue("pet",title+" · 周期攻击",0,false,"pets","场上对象");
    var candidates=EnemiesIn(g,"对点水冷域内的敌人",10,"origin");
    var full=g.Op("and",Is(g,DuckFull),MoonsignFull(g),"满辉下强化降水");
    const string lockout="降水 · 暂不可选";
    candidates.WithoutStatus=lockout;
    var amount=DuckBonus(g);
    var mark=g.Cmd("skillMarkEnemy","标记 48 帧内不再被选中",lockout,configure:n=>{n.Duration=48;n.Hitlag=true;});
    Target(g,mark,"current");
    var rainDrop=g.N("draw","无目标时随机落点",n=>{n.Text="combatDisk";n.BoxW=1.5;n.BoxL=9;});
    BlueprintNode Drop(bool other){
      var data=other?h with{Center="origin"}:h;
      var water=ActionHit(g,"降水",data,"burst","降水",flat:amount,offset:other?rainDrop:null);
      var enhanced=data with{IcdTag="AinoBurstMoonHit",IcdGroup="AinoBurstMoonHit",Width=4};
      var downpour=ActionHit(g,"满辉 · 降水",enhanced,"burst","满辉降水",flat:amount,offset:other?rainDrop:null);
      return If(g,full,"根据月兆等级切换攻击",downpour,water);
    }
    var choose=RandomPick(g,candidates,"随机选取一名敌人",Steps(g,mark,Drop(false)),Steps(g,rainDrop,Drop(true)));
    var clock=Slot(g,title,PulseTask(g,"降水周期",0,90,10,Steps(g,g.Add(DuckWater,1),choose)));
    var active=new AtomicEffects(g);
    var save=StoreCastPoint(g,origin,active.ActiveStat("x","施放点 X"),active.ActiveStat("y","施放点 Y"));
    var open=StoreCastPoint(g,DuckField,CastPoint(g,origin,"X"),CastPoint(g,origin,"Y"));
    var deploy=g.Timer(h.At,"投出后展开对点水冷域",Seq(g,open,Steps(g,Status(g,DuckLive,840),clock)),"independent");
    Target(g,deploy,"active","landing");Seq(g,save,deploy);
    g.Data(g.Choose(full,g.Const(42),g.Const(90),"降水间隔"),clock,"interval");
    g.Data(g.Choose(full,g.Const(21),g.Const(10),"最大降水次数"),clock,"count");
  }
  void Ajaw(SkillCanvas root,HitData h){
    const string key="阿乔 · 龙息";
    var g=root.Cue("breath","阿乔的周期攻击",0,false,"pets","场上对象");
    var shoot=ActionHit(g,key,h,"burst","龙息");
    var roll=g.N("draw","每次喷吐后独立抽取",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
    var gap=g.Choose(g.Op("eq",roll,g.Const(1)),g.Const(150),g.Const(145),"距下次龙息帧数");
    var change=Slot(g,key,g.N("skillRetime","重排下次喷吐"));
    g.Data(gap,change,"duration");
    Slot(g,key,PulseTask(g,key,h.At,145,6,Steps(g,shoot,roll,change)));
  }
}
