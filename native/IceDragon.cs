namespace Rotation;
sealed partial class IceBlueprint {
 static SkillCanvas Burst(){
   var g=new SkillCanvas("遗世冥域 · 死龙降临");
   Vars(g,Seed,Cap,Counter,Bond,Link,Finishing,Exit,Gift,Free,Reserve,Next,Speed,Grind,Frost);
   var r=Slot(g,World,g.N("skillRealm",World,n=>{n.Key="realm.main";n.Stack=Seed;n.Num=10000;n.Duration=540;}));
   var frames=Expose(g,"境界持续帧",540);
   g.Data(g.Get(Cap),r,"cost");g.Data(frames,r,"duration");
   var dragon=Slot(g,Pet,g.N("skillHost",Pet,n=>{n.Duration=540;n.Shared=true;}));
   g.Data(frames,dragon,"duration");g.Data(g.Get(Cap),dragon,"maxHP");
   var start=g.Group("start","死龙登记与队伍加成");Start(start);
   var area=Area(g);
   Pulse(g.Group("pulse","死龙 · 周期与主动吐息"));
   Breathe(g.Group("breath","焰息 · 逐段倍率与生命代价"));
   var pair=g.Group("claw","连携 · 死龙");
   PerEnemy(pair,"冥龙之环拥 · 死龙","burst",Rank(pair,"连携倍率",.50));
   Last(g.Group("finish","退场 · 弹射与全队治疗"));
   g.Wire(r,dragon,"in","begin");
   g.Wire(dragon,Steps(g,g.Invoke("start"),area,g.Invoke("pulse")),"in","created");
   g.Wire(dragon,If(g,Is(g,Link),"连携或吐息",g.Invoke("claw"),g.Invoke("breath")),"in","order");
   g.Wire(dragon,g.Invoke("finish"),"in","finish");
   g.Wire(dragon,Steps(g,g.Set(Bond,0),g.Set(Link,0),g.Set(Free,0),g.Set(Next,0),g.Set(Finishing,0),End(g,World)),"in","end");
   g.Wire(r,End(g,Pet),"in","end");
   g.Observe("死龙生命值",PetValue(g,"hp","当前生命值"));
   g.Observe("死龙生命值上限",PetValue(g,"maxHP","上限"));
   return g;
 }
 static void Start(SkillCanvas g){
    g.Chain(g.Write(Bond,PetValue(g,"id","保存本次编号")),g.Set(Counter,0),g.Write(Free,g.Get(Gift)),g.Write(Next,g.Get(Reserve)),
       Stat(g,"冥域 · 全队伤害提高","dmg%",Expose(g,"全队增伤",.10),360,"team"));
 }
 static BlueprintNode Area(SkillCanvas g){
    var field=Slot(g,Zone,g.N("skillZone","以死龙为锚点",n=>{n.Duration=36000;n.Area=new(){Anchor="host",Bind=true,Scan=1};}));
    Target(g,field,"enemies");
    var area=g.N("skillRange","冥域半径",n=>{n.Text="circle";n.BoxW=12;n.OffsetY=0;});
    g.Wire(area,field,"area","area");
    var grant=g.N("skillFieldGrant","所有元素抗性降低",n=>{n.Text="resist";n.Status="sum";n.Key="遗世冥域减抗";n.Value=-.20;n.Element="elemental";});
    g.Wire(field,grant,"in","enter");return field;
 }
 static void Pulse(SkillCanvas g){
    var cycle=Slot(g,Beat,g.N("skillCycle","按召唤时生命比例确定间隔",n=>{n.Duration=0;n.Delay=120;n.Num=150;n.Max=0;}));
    Slot(g,Pet,cycle,"host");
    var hp=g.N("summarize","遐蝶生命值比例",n=>{n.Text="min";n.Key="hpRatio";});Target(g,hp,"self");
    var fast=g.Op("and",Is(g,Speed),g.Op("ge",hp,g.Const(.5)),"疾行与生命值条件");
    var gap=g.Choose(fast,Expose(g,"加速间隔帧",120),Expose(g,"常规间隔帧",150),"本次周期帧");
    g.Data(gap,cycle,"first");g.Data(gap,cycle,"interval");
    g.Wire(cycle,Steps(g,g.Set(Link,0),Order(g)),"in","pulse");
 }
 static void Breathe(SkillCanvas g){
    var stage=g.Get(Counter);
    var ratio=g.Choose(g.Op("ge",stage,g.Const(2)),Rank(g,"三段及以后",.34),g.Choose(g.Op("eq",stage,g.Const(1)),Rank(g,"第二段",.28),Rank(g,"第一段",.24)));
    var hit=PerEnemy(g,"燎尽黯泽的焰息","burst",ratio);
    var cost=g.Op("multiply",PetValue(g,"maxHP","死龙生命值上限"),Expose(g,"生命变化比例",-.25));
    var life=Life(g,cost,"扣除死龙生命值");
    g.Chain(hit,g.Add(Counter,1),If(g,Is(g,Free),"优先抵扣炽意",g.Add(Free,-1),life));
 }
 static void Last(SkillCanvas g){
    var count=g.Op("add",Expose(g,"离场弹射次数",6),g.Get(Frost),"额外弹射");
    var hit=PerEnemy(g,"灼掠幽墟的晦翼","burst",Rank(g,"弹射生命值倍率",.4),true);
    var heal=g.Cmd("skillHealScaled","死龙退场 · 全队回复","冥域余辉",value:g.Op("add",Ratio(g,Rank(g,"回复比例",.06)),Expose(g,"固定回复量",800)),configure:n=>n.Who="team");
    g.Chain(g.Set(Finishing,1),g.Add(Exit,1),Repeat(g,count,hit,"逐次重新选敌"),heal);
 }
}
