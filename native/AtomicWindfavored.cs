namespace Rotation;

sealed partial class AtomicActors {
  const string SkyFlight="优风倾姿",SkyPoints="空居力",SkyClock="空居力 · 飞行消耗",SkyStop="优风倾姿 · 落地次数",
    SkyFall="优风倾姿 · 下落窗口",SkyA1="拾玉得花",SkyA4="梦迹一风",SkyC1="初番 · 茂风流羽行",SkyC2="二番 · 箙岛廓白浪",
    SkyC4="四番 · 花月歌浮舟",SkyC6="祝言 · 霞幕倾松风",SkyRestores="霞幕倾松风 · 已回复次数",SkyIcd="霞幕倾松风 · 回复间隔",
    SkyProb="梦迹一风 · 触发几率",SkyFree="倾落",SkyCancel="倾落 · 触发间隔",SkyArrow="倾落 · 发射次数",SkyDraw="梦迹一风 · 判定间隔",
    SkyEC="拾玉得花 · 恢复间隔",SkyOrbs="优风倾姿 · 产球间隔",SkyCount="拾玉得花 · 转化数量",SkyPick="花月歌浮舟 · 待选序号";
  static readonly string[] SkyOrder=["pyro","hydro","electro","cryo"];
  static string SkyColor(string el)=>SkyA1+" · "+ActorOps.AuraName(el);
  static void SkyVars(SkillCanvas g){
    FlagInputs(g,SkyA1,SkyA4,SkyC1,SkyC2,SkyC4,SkyC6,SkyFree);
    foreach(var el in SkyOrder)g.Resource(SkyColor(el),1);
    g.Resource(SkyPoints,120);g.Resource(SkyStop,999999);g.Resource(SkyProb,116,16);g.Resource(SkyArrow,999999);
    g.Resource(SkyRestores,5);g.Resource(SkyCount,3);g.Resource(SkyPick,3);
  }
  static BlueprintNode SkyMax(SkillCanvas g)=>g.Choose(Is(g,SkyColor("hydro")),g.Const(120),g.Const(100),"水元素提升空居力上限");
  static void SkyAbsorb(SkillCanvas root){
    var g=root.Group("colors",SkyA1);
    var area=g.N("skillRange","自身周围五米",n=>{n.Text="circle";n.BoxW=5;});
    BlueprintNode Take(string el)=>Steps(g,g.Set(SkyColor(el),1),g.Add(SkyCount,1));
    var sample=SkyOrder.Select(el=>If(g,g.Op("lt",g.Get(SkyCount),g.Const(2)),"已有元素少于两种",
      SampleAuras(g,area,[el],(_,i)=>Take(el)))).ToList();
    var draw=g.N("draw","额外抽取未转化的元素",n=>{n.Text="combatInt";n.BoxL=2;});
    g.Data(g.Op("subtract",g.Const(3),g.Get(SkyCount)),draw,"max");
    var extra=SkyOrder.Select(el=>If(g,AllTrue(g,g.Op("not",Is(g,SkyColor(el))),Is(g,SkyPick)),"仅枚举未抽到的元素",
      Steps(g,g.Add(SkyPick,-1),g.Test(Same(g,SkyPick,0),"命中所选序号"),Take(el)))).ToArray();
    sample.Add(Steps(g,g.Test(AllTrue(g,Is(g,SkyC4),Is(g,SkyCount)),SkyC4),draw,g.Write(SkyPick,g.Op("add",draw,g.Const(1))),ChainParts(g,extra)));
    ChainParts(g,[..sample]);
  }
  void SkyTraits(J pkg){
    TalentFlags(pkg,("a1",SkyA1),("a4",SkyA4),("c1",SkyC1),("c2",SkyC2),("c4",SkyC4),("c6",SkyC6));
    SkyMovement(pkg,false);SkyMovement(pkg,true);
  }
  void SkySkill(SkillCanvas root,BlueprintNode m,CastData p){
    SkyVars(root);SkyAbsorb(root);SkyBarrage(root);
    var air=Has(root,SkyFlight);
    root.Data(root.Choose(air,root.Const(26),root.Const(28)),m,"length");
    root.Data(root.Choose(air,root.Const(7),root.Const(28)),m,"queue");
    m.Timing.Cancel["low_plunge"]=28;
    root.Data(root.Choose(air,root.Const(7),root.Const(28)),m,"after_low_plunge");
    root.Data(root.Const(0),m,"cooldown");
    root.Observe(SkyPoints,root.Get(SkyPoints));root.Observe("空居力上限",SkyMax(root));
    var leave=new List<BlueprintNode>{root.Entry("落地","change",variable:SkyStop),root.Test(air),Status(root,SkyFlight,0),
      AirWait(root,26),HaltStatus(root,SkyFall,26),root.Cmd("skillUseCD","羽画 · 开始冷却","skill",360),
      root.Set(SkyPoints,0),root.Set(SkyProb,16),root.Set(SkyFree,0),Status(root,SkyCancel,0),root.Set(SkyCount,0)};
    foreach(string el in SkyOrder)leave.Add(root.Set(SkyColor(el),0));
    leave.Add(StopSample(root,SkyClock));
    root.Chain([..leave]);
    var g=root.Cue("rise","起飞或提前落地",0,false,"flight",SkyFlight);
    var hit=ActionHit(g,Title(1),p.Hits[0],"skill","羽画");
    var drain=Steps(g,g.Add(SkyPoints,-1),g.Test(Same(g,SkyPoints,0),"空居力耗尽"),g.Add(SkyStop,1));
    var clock=Slot(g,SkyClock,PulseTask(g,"每六帧消耗一点",6,6,140,drain));
    BlueprintNode Bonus(string key,string stat,double value)=>GiveStat(g,key,stat,g.Choose(AllTrue(g,Has(g,SkyFlight),Is(g,key)),g.Const(value),g.Const(0)),1200);
    var rise=Steps(g,g.Write(SkyPoints,SkyMax(g)),HaltStatus(g,SkyFlight,1200),AirWait(g,1200),g.Set(SkyRestores,0),
      clock,hit,Bonus(SkyC1,"atkspd%",.1),Bonus(SkyColor("pyro"),"atk%",.3),Bonus(SkyColor("cryo"),"cr",.2));
    If(g,Has(g,SkyFlight),"再次施放时落地",g.Add(SkyStop,1),Seq(g,If(g,Is(g,SkyA1),SkyA1,g.Invoke("colors")),rise));
  }
  void SkyBurst(SkillCanvas root,BlueprintNode m,CastData p){
    SkyVars(root);
    var on=Has(root,SkyFlight);
    root.Data(root.Choose(on,root.Const(145),root.Const(p.Length)),m,"length");
    root.Data(root.Choose(on,root.Const(117),root.Const(p.Queue)),m,"queue");
    Dictionary<string,int> air=new(){["attack"]=117,["charge"]=119,["dash"]=119,["jump"]=119,["walk"]=117};
    m.Timing.Cancel["walk"]=p.Length;
    foreach(var (k,v) in m.Timing.Cancel)root.Data(root.Choose(on,root.Const(air.GetValueOrDefault(k,145)),root.Const(v)),m,"after_"+k);
    var g=root.Cue("plays",Title(2),0,false,"hits","式乐五番");
    const string used="式乐五番 · 起手时消耗量";root.Resource(used,120);
    var spent=g.Op("subtract",SkyMax(g),g.Get(SkyPoints),"已消耗空居力");
    var value=g.Op("min",g.Const(2),Scale(g,g.Get(used),.04),"每点提升 4%，至多 200%");
    var bonus=If(g,Is(g,SkyC2),SkyC2,Steps(g,g.Write(used,spent),GiveStat(g,SkyC2,"dmg%",value,145)));
    var end=g.Timer(117,"五段结算后落地",g.Add(SkyStop,1),"independent");
    var fly=Seq(g,bonus,Steps(g,StopSample(g,SkyClock),AirWait(g,26),g.Set(SkyPoints,0),end));
    var hits=p.Hits.Select((h,i)=>ActionHit(g,Title(2)+" · 第 "+(i+1)+" 段",h,"burst","式乐五番")).ToArray();
    Seq(g,If(g,Has(g,SkyFlight),"从空中施放",fly),Steps(g,hits));
  }
}
