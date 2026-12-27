namespace Rotation;

sealed partial class AtomicActors {
  const string ParadeMode="巡风列装",PlumeUnits="风翎累计",PlumeSaved="列装外保留剑气",ParadeStack="整肃",ParadeNext="整肃 · 下一层",
    ParadeAdvance="施放翔风剑或元素爆发",ParadeShift="翔风剑 · 变移",ParadeCast="本次施放变移",ParadeCombo="本次翔风剑",
    ParadeWind="风翎与灵剑 · 产球间隔",ParadeA1="仪典 · 春之行列",ParadeOne="送冬的华宴",ParadeTwo="迎春的轮舞",
    ParadeFour="先代的荣膺",ParadeSix="不移的赤忱";
  static void ParadeVars(SkillCanvas g){
    foreach(var key in new[]{ParadeA1,ParadeOne,ParadeTwo,ParadeFour,ParadeSix})g.Resource(key,1).Exposed=false;
    foreach(var key in new[]{PlumeUnits,PlumeSaved})g.Resource(key,30).Exposed=false;
    g.Resource(ParadeAdvance,99999).Exposed=false;
    g.Resource(Stage,6).Exposed=false;
    g.Resource(ParadeNext,5).Exposed=false;
  }
  static string OrderSlot(int i)=>ParadeStack+" · 第 "+(i+1)+" 层";
  static BlueprintNode ParadeRadiance(SkillCanvas g)=>new AtomicEffects(g).Actor("gameStatus","radiance-stellar-swirl");
  static BlueprintNode OrderCount(SkillCanvas g)=>Enumerable.Range(0,6).Select(i=>
      g.Choose(InTime(g,OrderSlot(i)),g.Const(1),g.Const(0),"本层仍在持续")).Aggregate((a,b)=>g.Op("add",a,b,"整肃层数"));
  static BlueprintNode PlumeReset(SkillCanvas g,bool init){
    var actions=new List<BlueprintNode>{g.Set(ParadeNext,0)};
    var full=init?AllTrue(g,Is(g,ParadeA1),Is(g,ParadeTwo)):null;
    for(int i=0;i<6;i++){
      var mark=Status(g,OrderSlot(i),0);
      if(init)g.Data(g.Choose(full,g.Const(1200),g.Const(0),"二命且已突破时以满层开始"),mark,"duration");
      actions.Add(mark);
    }
    return Steps(g,[..actions]);
  }
  static void ParadeTraits(J pkg){
    foreach(var (slot,name) in new[]{("c1",ParadeOne),("c2",ParadeTwo),("c4",ParadeFour),("c6",ParadeSix)})
      TraitSwitch(pkg,slot,name,name,false);
    Plus(pkg,3,"skill");Plus(pkg,5,"burst");
    var a=new SkillCanvas(ParadeA1);ParadeVars(a);
    a.Chain(a.Entry("突破一阶","init"),a.Set(ParadeA1,1));
    var next=a.Get(ParadeNext);
    var place=Status(a,OrderSlot(5),1200);
    // The six independent timers form a ring. After filling the last slot
    // the next grant only refreshes the oldest one.
    for(int i=4;i>=0;i--)place=If(a,a.Op("eq",next,a.Const(i)),"轮到第 "+(i+1)+" 层",Status(a,OrderSlot(i),1200),place);
    var advance=a.Write(ParadeNext,a.Choose(a.Op("ge",next,a.Const(5)),a.Const(0),a.Op("add",next,a.Const(1))));
    a.Wire(a.Entry("翔风剑或致礼施放","change",variable:ParadeAdvance),Seq(a,place,advance));
    AddTalent(pkg,"a1",a);
    var w=new SkillCanvas("理典 · 冬之凯风");ParadeVars(w);
    var ice=NumberOf(w,TeamOf(w,"cryo"),"冰元素角色数");
    var wind=NumberOf(w,TeamOf(w,"anemo"),"风元素角色数");
    var count=w.Op("add",ice,wind,"风或冰元素队员");
    var other=w.Op("subtract",Count(w,"team"),count,"其余队员");
    var factor=w.Choose(ParadeRadiance(w),w.Choose(Is(w,ParadeFour),w.Const(3),w.Const(1)),w.Const(0),"辉映期间 · 四命提高至三倍");
    w.Chain(w.Entry("队伍元素组成","init"),
      GiveStat(w,"冬之凯风 · 攻击力","atk%",Scale(w,w.Op("multiply",count,factor),.06)),
      GiveStat(w,"冬之凯风 · 精通","em",Scale(w,w.Op("multiply",other,factor),25)));
    AddTalent(pkg,"a4",w);
    var g=new SkillCanvas("星耀祝礼 · 散华序饰");ParadeVars(g);
    var bonus=g.Op("min",Scale(g,g.Query("atk"),.00007,"每 100 点攻击力提高 0.7%"),g.Const(.14),"星扩散基础伤害上限");
    var c1=g.Choose(AllTrue(g,Is(g,ParadeOne),Has(g,ParadeMode)),g.Const(.2),g.Const(0),"巡风列装期间反应伤害加成");
    var c6=g.Choose(Is(g,ParadeSix),g.Const(.2),g.Const(0),"六命 · 自身擢升");
    var full=AllTrue(g,Is(g,ParadeTwo),Is(g,ParadeA1),g.Op("ge",OrderCount(g),g.Const(6)));
    List<BlueprintNode> init=[g.Entry("队伍开启星扩散","init"),g.Cmd("skillEnable","转换冰元素扩散","stellarswirl"),
      StancePoise(g,ParadeMode),GiveStat(g,"迎春的轮舞 · 满层攻击力","atk%",g.Choose(full,g.Const(.4),g.Const(0)))];
    foreach(string tag in new[]{"stellarswirl","reactionstellarswirl"}){
      var label=tag=="stellarswirl"?"灵剑星扩散":"星扩散反应贡献";
      init.Add(g.Cmd("skillBaseBonus",label+" · 全队基础伤害",label+"基础",value:bonus,configure:n=>{n.HitTag=tag;n.Who="team";}));
      init.Add(g.Cmd("skillReact",label+" · 一命伤害加成",label+"加成",value:c1,configure:n=>n.HitTag=tag));
      init.Add(g.Cmd("skillElevation",label+" · 六命擢升",label+"擢升",value:c6,configure:n=>n.HitTag=tag));
    }
    g.Chain([..init]);
    g.Chain(g.Entry("退场时保留列装外获得的剑气","swap"),Status(g,ParadeMode,0),g.Set(PlumeUnits,0),g.Set(Stage,0),PlumeReset(g,false));
    var units=g.Choose(Has(g,ParadeMode),g.Get(PlumeUnits),g.Get(PlumeSaved),"当前剑气总进度");
    var whole=g.Op("floor",g.Op("divide",units,g.Const(6),"每六枚风翎一层"));
    g.Observe("剑气",whole);g.Observe("风翎进度",g.Op("subtract",units,Scale(g,whole,6),"余下的风翎"));
    g.Observe(ParadeStack,OrderCount(g));g.Observe(Stage,g.Choose(Has(g,ParadeMode),g.Get(Stage),g.Const(0)));
    g.Observe("巡风列装剩余帧",g.Op("max",g.Const(0),g.Query("status",ParadeMode)));
    g.Observe("变移剩余帧",g.Op("max",g.Const(0),g.Query("status",ParadeShift)));
    AddTalent(pkg,"innate",g);
  }
}
