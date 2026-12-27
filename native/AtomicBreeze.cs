namespace Rotation;

sealed partial class AtomicActors {
  const string BreezeCount="砂糖 · 普攻或重击命中次数",BreezeSecond="二命 · 不羁型贝特",BreezeSix="六命 · 混乱熵增论";
  static void BreezeCountHit(SkillCanvas g,BlueprintNode hit)=>FirstResponse(g,hit,g.Add(BreezeCount,1));
  const string BreezeShare="小小的慧风";
  static void BreezeTalents(J pkg){
    var g=new SkillCanvas("触媒置换术");
    var p=new AtomicEffects(g);
    var rx=Watch(g,"reaction","触发扩散时检查被扩散元素");
    var swirl=g.N("eventKey","扩散",n=>n.Key="swirl");
    var star=g.N("eventKey","星扩散",n=>n.Key="stellarswirl");
    var party=Members(g,"team");
    BlueprintNode branch=null;
    foreach(var el in new[]{"cryo","electro","hydro","pyro"}){
      var filter=g.N("filterSet",ActorOps.AuraName(el)+"角色",n=>{n.Text="player";n.Status="stable";n.Element=el;});
      g.Wire(party,filter,"input","objects");
      var boost=g.Cmd("skillStat","元素精通提高五十点","触媒置换术",50,
        configure:n=>{n.Stat="em";n.Duration=480;n.Hitlag=true;});
      g.Wire(filter,boost,"objects","objects");
      var condition=g.Op("and",swirl,p.MatchElement(rx,"reactedElement",el));
      if(el=="cryo")condition=g.Op("or",condition,star);
      branch=If(g,condition,"扩散"+ActorOps.AuraName(el)+"元素",boost,branch);
    }
    g.Chain(rx,g.Test(AllTrue(g,OwnSource(g,rx),Property(g,rx,"isEnemy")),"自身对敌人触发"),branch);
    AddTalent(pkg,"a1",g);
    var a=new SkillCanvas(BreezeShare);
    a.Resource(BreezeShare,999999);
    const string snapshot="小小的慧风 · 命中时的元素精通加成";
    a.Resource(snapshot,999999).Real=true;
    var share=Scale(a,new AtomicEffects(a).Actor("nonExtra","em"),.2,"自身精通的 20%（排除二次转化）");
    var grant=a.Cmd("skillStat",BreezeShare,BreezeShare,value:a.Get(snapshot),configure:n=>{
      n.Stat="em";n.Duration=480;n.Hitlag=true;n.Shared=true;
    });
    Target(a,grant,"others");
    a.Chain(a.Entry("元素战技或元素爆发命中","change",variable:BreezeShare),a.Write(snapshot,share),grant);
    AddTalent(pkg,"a4",a);
    TraitSwitch(pkg,"c2","不羁型贝特",BreezeSecond);
    TraitSwitch(pkg,"c6","混乱熵增论",BreezeSix);
    var c=new SkillCanvas("炼金的偏执");
    const string num="炼金的偏执 · 命中计数";
    c.Resource(BreezeCount,999999);c.Resource(num,7);
    var draw=DrawReal(c,"随机选择缩短时间");
    var whole=c.Op("floor",Scale(c,draw,6),null,"零至五");
    var reduce=Scale(c,c.Op("add",whole,c.Const(1)),60,"缩短一至六秒");
    c.Chain(c.Entry("普通攻击或重击命中","change",variable:BreezeCount),c.Add(num,1),
      c.Test(c.Op("ge",c.Get(num),c.Const(7)),"累计七次"),c.Set(num,0),draw,c.Cmd("skillReduce","缩短元素战技冷却","skill",value:reduce));
    AddTalent(pkg,"c4",c);
  }
  static void BreezeOnHit(SkillCanvas g,BlueprintNode hit){
    // The passive owns one modifier for all E and Q hits. Reapplication
    // takes a fresh reading without duplicating the previous contribution.
    g.Respond(hit,"contact",g.Add(BreezeShare,1));
  }
}
