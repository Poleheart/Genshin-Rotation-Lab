namespace Rotation;

sealed partial class AtomicActors {
  internal static Task<J> Valeriy()=>new AtomicActors("valeriy").CreateValeriy();
  async Task<J> CreateValeriy(){
    var pkg=await AtomicGrowth.Create(id,true);
    pkg["actor"]["stamina"]=Fixed(0,6);
    Basic(pkg,"physical",12);
    MortarCharge(pkg);ArtillerySkill(pkg);ArtilleryBurst(pkg);
    ArtilleryOrders(pkg);
    Plus(pkg,3,"attack");Plus(pkg,5,"skill");
    return pkg;
  }
  void MortarCharge(J pkg){
    const string payment="本次轰击消耗",mortar="臼炮直射·抵近轰击";
    var g=Move("重击 · "+mortar,48);ArtilleryVars(g);
    g.Resource(payment,130,0,false,true).Real=true;
    var ready=g.Op("ge",g.Get(Momentum),Expose(g,"特殊重击最低势能",40),"冲击势能至少 40 点");
    g.Chain(g.Entry("重击起手","begin"),If(g,ready,"保存本次消耗后清空势能",
      Steps(g,g.Write(payment,g.Get(Momentum)),g.Set(Momentum,0)),g.Set(payment,0)));
    var q=g.Cue("strike","抵近轰击或常规重击",24,false);
    var normal=Hit(q,"重击","charge","physical",Ratio(q,0,4,"常规倍率"));
    var shot=ArtilleryEnhance(q,Shot(q,mortar,"electro","charge",Ratio(q,0,5,"轰击倍率"),radius:4));
    var units=q.Op("floor",q.Op("divide",q.Op("subtract",q.Get(payment),q.Const(40)),q.Const(10)),null,"超过 40 点的完整十点数");
    var energy=q.Op("min",q.Const(15),q.Op("add",q.Const(6),Scale(q,units,1.5)),"回能上限 15 点");
    var refund=If(q,AllTrue(q,Is(q,ArtC1),q.Op("not",InTime(q,ArtRefund))),"一命 · 每 15 秒一次",
      Steps(q,Status(q,ArtRefund,900),q.Cmd("skillEnergy","一命 · 恢复元素能量",ArtC1,value:energy,configure:n=>n.Who="self")));
    var command=Steps(q,shot,q.Write(ArtSpent,q.Get(payment)),q.Set(OrderKey,Fixed(0,9)),Status(q,OrderKey,Fixed(0,10)*60),refund);
    If(q,Is(q,payment),"本次消耗了势能",command,normal);
    Bind(pkg,"charge",g,48);
  }
  void ArtillerySkill(J pkg){
    var g=Move(Title(1)+" · "+ArtShield,43);ArtilleryVars(g);
    var baseHP=g.Op("multiply",g.Query("atk"),Ratio(g,1,2,"护盾倍率"),"按攻击力折算");
    var capacity=g.Op("add",baseHP,Ratio(g,1,3,"护盾基础值"),"护盾吸收量");
    var guard=g.Cmd("skillShield",ArtShield,ArtShield,value:capacity,configure:n=>{
      n.Duration=Fixed(1,4)*60;n.FollowActive=true;n.ShieldElement="electro";
    });
    var first=AllTrue(g,Is(g,ArtC1),g.Op("not",Is(g,ArtFirst)));
    var bonus=g.Choose(first,g.Const(2.5),g.Const(1),"一命 · 首次额外获得 150%");
    var efficiency=g.Choose(Is(g,ArtC4),g.Const(1.3),g.Const(1),"四命 · 获取效率提高 30%");
    var gain=g.Op("multiply",g.Op("multiply",Expose(g,"战技获得势能",40),bonus),efficiency);
    var em=If(g,Is(g,ArtC2),"二命 · 全队精通",GiveStat(g,ArtC2,"em",g.Const(100),1080,"team"));
    g.Chain(g.Entry("战技起手","begin"),g.Set(ArtOverflow,0),guard,
      Seq(g,Rush(g,18,.4),Seq(g,GainMomentum(g,gain),Steps(g,g.Set(ArtFirst,1),em),"当前新盾承接溢出")));
    var cast=g.Cue("skill","战技命中与产球",18);
    var shot=Shot(cast,Title(1),"electro","skill",Ratio(cast,1,1,"战技倍率"),radius:4);
    FirstResponse(cast,shot,cast.Cmd("skillParticle","产生雷元素微粒","雷元素微粒",value:Expose(cast,"微粒数量",3),configure:n=>n.Element="electro"));
    Bind(pkg,"skill",g,43,Fixed(1,5)*60);
  }
  void ArtilleryBurst(J pkg){
    const string selected="本轮重弹数量";
    var g=Move(Title(2)+" · "+ArtSalvo,85);ArtilleryVars(g);
    g.Resource(selected,17,0,false,true);
    g.Doc.Nodes.Single(n=>n.Type=="skillMotion").Timing.EnergyDelay=5;
    var count=Param(g,"shells","重弹次数","单体贴身默认 13 次，填写 1 至 17 可指定本轮重弹次数。0 沿用默认。",13);
    var shots=g.Choose(g.Op("gt",count,g.Const(0)),g.Op("min",count,g.Const(17)),g.Const(13),"千星木桩单体近似值");
    g.Chain(g.Entry("施放时记录本轮重弹次数","begin"),g.Write(selected,shots));
    var first=g.Cue("opening","元素爆发首击",45);
    first.Chain(first.Set(ArtAdvance,0),Status(first,ArtSalvo,Fixed(2,3)*60),
      Shot(first,Title(2),"electro","burst",Ratio(first,2,1,"首击倍率"),radius:8));
    var rain=g.Group("round","雷霰重弹 · 共享两秒附着计时");
    ArtilleryEnhance(rain,Shot(rain,ArtSalvo,"electro","burst",Ratio(rain,2,2,"重弹倍率"),radius:8,icdTag:"ElementalBurst",icdGroup:"OnceTwoSeconds"));
    foreach(var (frame,min) in new[]{(15,1),(49,14),(72,2),(98,11),(146,3),(201,4),(249,12),(284,5),(324,6),(377,15),(410,7),(448,16),(492,13),(555,8),(599,9),(644,17),(688,10)}){
      string title="重弹 · 至少 "+min+" 次";
      var q=g.Cue("shell"+min,title,45+frame,true,"rain","雷霰重弹");
      If(q,q.Op("ge",q.Get(selected),q.Const(min)),title,q.Invoke("round"));
    }
    Bind(pkg,"burst",g,85,Fixed(2,4)*60);
  }
}
