namespace Rotation;

sealed partial class AtomicActors {
  const string Moonsea="月之领域",MoonBlessing=Moonsea+" · 月曜反应伤害加成";
  static readonly string[] MoonKeys=["lunarcharged","lunarbloom","lunarcrystallize"];
  static readonly string[] MoonTypes=["月感电","月绽放","月结晶"];
  static readonly string[] MoonDirect=["directlunarcharged","lunarbloom","directlunarcrystallize"];
  static readonly string[] MoonElements=["electro","dendro","geo"];
  static IEnumerable<string> LunarKinds()=>MoonDirect.Concat(MoonKeys).Distinct();
  static BlueprintNode MoonReaction(SkillCanvas g,int i)=>g.N("eventKey","触发"+MoonTypes[i],n=>n.Key=MoonKeys[i]);
  static BlueprintNode ForEachReaction(SkillCanvas g,Func<int,BlueprintNode> f){
    BlueprintNode tests=null;
    for(int i=2;i>=0;i--)tests=If(g,MoonReaction(g,i),MoonTypes[i]+"反应",f(i),tests);
    return tests;
  }

  void MoonDomain(SkillCanvas root){
    // The field is sampled on a world clock. The short benefit is retained
    // on each party member's own clock even when they leave the area.
    root.Observe("月之领域增益剩余帧",root.Query("status",MoonBlessing));
    var g=root.Cue("domain",Moonsea,86,false,"field","领域");
    var zone=Slot(g,Moonsea,g.N("skillZone",Moonsea,n=>{n.Duration=1201;n.Area=new(){Anchor="origin",Scan=48};}));
    Target(g,zone,"active");
    var area=g.N("skillRange","半径 20 米",n=>{n.Text="circle";n.BoxW=20;n.OffsetY=.5;});
    g.Wire(area,zone,"area","area");
    var current=Slot(g,Moonsea,g.N("skillEachMember","检查场上角色的位置"));
    var amount=TalentBy(g,2,1,"月曜反应伤害加成");
    var grants=LunarKinds().Select(k=>g.Cmd("skillReact",ActorOps.Filters[k],MoonBlessing+" · "+k,value:amount,
      configure:n=>{n.HitTag=k;n.Who="team";n.Hitlag=true;n.Duration=72;})).ToList();
    grants.Add(HaltStatus(g,MoonBlessing,72));
    g.Wire(current,Steps(g,grants.ToArray()),"in","each");
    var first=Slot(g,Moonsea,g.N("skillEachMember","领域形成时检查"));
    g.Wire(first,grants[0],"in","each");
    g.Chain(zone,first,PulseTask(g,"每 48 帧检查，含第 1200 帧",48,48,25,current));
  }

  static void MoonDewTalent(J pkg){
    const string made="本轮已生成山月草露",cap="山月草露 · 三枚上限窗口",cool="山月草露 · 生成间隔",expiry="山月草露 · 到期";
    var g=new SkillCanvas("月之领域 · 月曜反应强化");
    g.Resource(made,3);
    var allowed=Has(g,MoonBlessing);
    var live=g.Op("and",allowed,g.Op("not",Has(g,cool)),"领域增益生效且生成冷却结束");
    var timer=g.Query("status",cap,"本轮剩余帧");
    var within=g.Op("gt",timer,g.Const(0),"剩余帧为零时重置生成额度");
    var left=g.Op("lt",g.Choose(within,g.Get(made),g.Const(0),"本轮已生成"),g.Const(3),"本轮未生成三枚");
    var space=g.Op("lt",g.Query("moonridgeDew"),g.Const(3),"山月草露尚未存满");
    var renew=If(g,g.Op("not",within),"首枚开始计时",Steps(g,g.Set(made,0),Status(g,cap,1080)));
    var reset=g.Timer(3600,"末次生成 60 秒后移除",g.Cmd("skillSetMoonDew","移除剩余山月草露",fallback:0),"owner",expiry);
    var give=Steps(g,Status(g,cool,3),g.Add(made,1),g.Cmd("skillAddMoonDew","获得一枚山月草露",fallback:1),reset);
    var bloom=Steps(g,g.Test(live),g.Test(left),g.Test(space),Seq(g,renew,give));
    var chance=g.Choose(allowed,g.Const(.33),g.Const(0),"领域增益生效时有 33% 概率");
    var select=ForEachReaction(g,i=>i==1?bloom:g.Cmd("skillExtraHitChance",MoonTypes[i]+"额外命中",MoonKeys[i],value:chance));
    g.Wire(Watch(g,"reaction","队伍触发月曜反应"),select);
    var produced=g.Choose(within,g.Get(made),g.Const(0));
    g.Observe("山月草露 · 本轮已生成",produced);
    g.Observe("山月草露可生成",g.Op("subtract",g.Const(3),produced));
    g.Observe("额度重置剩余帧",timer);
    AddTalent(pkg,"a4",g);
  }

  static void MoonTideC6(J pkg){
    var g=new SkillCanvas("月之领域 · 元素暴击伤害");
    string Key(int i)=>"六命 · "+MoonTypes[i]+"提高暴击伤害";
    g.Chain(Watch(g,"reaction","队伍触发月曜反应"),g.Test(Has(g,MoonBlessing),"月之领域的增益生效"),
      ForEachReaction(g,i=>HaltStatus(g,Key(i),480)));
    foreach(bool special in new[]{false,true}){
      var ev=Watch(g,special?"beforeReaction":"beforeHit",special?"逐个贡献者调整快照":"逐个命中调整快照");
      var hydro=g.N("eventElement","水元素伤害",n=>n.Element="hydro");
      BlueprintNode sum=null;
      for(int i=0;i<3;i++){
        var el=g.N("eventElement",ActorOps.AuraName(MoonElements[i])+"伤害",n=>n.Element=MoonElements[i]);
        var applicable=g.Op("and",Has(g,Key(i)),g.Op("or",el,hydro),"符合"+MoonTypes[i]+"强化");
        var grant=g.Choose(applicable,g.Const(.8),g.Const(0),"暴击伤害增加 80%");
        // A special reaction reads a single flag per contributor.
        sum=sum==null?grant:g.Op(special?"max":"add",sum,grant);
      }
      var apply=Steps(g,g.Test(g.Op("gt",sum,g.Const(0))),g.Cmd("skillHitStat","提升本次暴击伤害",value:sum,configure:n=>n.Stat="cd"));
      if(special)g.Wire(ev,apply);
      else g.Chain(ev,g.Test(TypeIs(g,"attackModified"),"不重复修改反应汇总伤害"),apply);
    }
    AddTalent(pkg,"c6",g);
  }
}
