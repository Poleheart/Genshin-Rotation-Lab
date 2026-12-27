namespace Rotation;

sealed partial class AtomicActors {
  const string LeaBody="草灯莲",LeaAnchor="莲光幻变 · 领域中心",LeaShots="草灯莲 · 攻击周期",LeaGrowth="蔓生的埜草",
    LeaBlessing="草灯莲 · 领域增益",LeaStacks="溢彩莲光",LeaElement="莲光幻变 · 转化类型",LeaMastery="溢彩莲光 · 当前精通",
    LeaColor="蕴思的霜草 · 附加元素",LeaActive="站在领域内的场上角色";
  void LeaLamp(SkillCanvas root,CastData p){
    root.Resource(LeaStacks,10);root.Resource(LeaElement,3);root.Resource(LeaMastery,60);
    root.Resource(LeaColor,3);root.Resource(LeaActive,1);
    var h=p.Hits[0] with{At=0,Center="current"};
    var g=root.Cue("lamp","放置草灯莲",54,false,"pets","场上对象");
    var longer=ConsAt(g,2);
    var life=g.Choose(longer,g.Const(900),g.Const(720),"健韧的劲草 · 领域延长三秒");
    // The reactive body disappears at transfiguration. The anchor retains
    // the origin and snapshot of attacks already queued by the conversion.
    var basePoint=Slot(g,LeaAnchor,g.N("skillHost",LeaAnchor,n=>{n.Text="replace";n.SpawnY=1;n.Duration=720;}));
    g.Data(life,basePoint,"duration");
    var body=Slot(g,LeaBody,g.N("skillHost",LeaBody,n=>{n.Text="replace";n.SpawnY=1;n.Duration=720;n.ElementRadius=1;n.AbilityTarget=true;}));
    g.Data(life,body,"duration");
    var aura=Slot(g,LeaBody,g.N("skillBodyAura","草灯莲 · 受击体草附着",n=>{n.Element="dendro";n.Value=.4;n.Duration=720;}));
    g.Data(life,aura,"duration");
    var capture=Part(g,"skillCaptureStats","生成草灯莲时记录角色面板");
    var save=Slot(g,LeaAnchor,g.N("skillStorePanel","保存面板"));g.Wire(capture,save,"stored","stored");
    var read=ReadHat(g,LeaBody);
    var anchor=ReadHat(g,LeaAnchor);
    BlueprintNode Shot(bool water,BlueprintNode time=null){
      var area=g.N("skillRange","草灯莲的攻击范围",n=>{n.Text="circle";n.BoxW=water?12:8;});
      g.Wire(anchor,area,"offsetX","x");g.Wire(anchor,area,"offsetY","y");
      var nearby=g.N("filterSet","领域内的敌人",n=>{n.Text="fixed";n.Status="stable";n.Overlap=false;n.Element="any";});
      Target(g,nearby,"enemies","input");g.Wire(area,nearby,"area","area");
      var restore=Slot(g,LeaAnchor,g.N("skillLoadPanel","沿用草灯莲快照"));
      var hit=ActionHit(g,LeaBody,h with{Width=water?4:2},"burst",LeaBody,stored:restore,flightFrames:time);
      return Steps(g,restore,RandomPick(g,nearby,"选择一名敌人",hit));
    }
    var clock=Slot(g,LeaShots,PulseTask(g,"每 90 帧攻击一次",37,90,8,Shot(false)));
    g.Data(g.Choose(longer,g.Const(10),g.Const(8)),clock,"count");
    BlueprintNode QueueShots(bool water){
      int every=water?90:54;
      var remaining=g.N("subtract","扣除幻变后的首次延迟");
      g.Wire(read,remaining,"a","remaining");g.Data(g.Const(15),remaining,"b");
      var full=g.Op("floor",g.Op("divide",remaining,g.Const(every)),null,"额外攻击次数");
      var amount=g.Op("add",g.Const(1),full,"莲光幻变后的攻击次数");
      var loop=g.N("skillRepeat",water?"水 · 扩大范围":"雷 · 提高攻击频率",n=>n.Num=1);
      g.Data(amount,loop,"count");
      var time=g.Op("add",g.Const(15),Scale(g,g.Op("subtract",loop,g.Const(1)),every),"距命中帧数");
      g.Wire(loop,Shot(water,time),"in","each");
      return If(g,g.Op("gt",amount,g.Const(0)),"剩余时间足够",loop);
    }
    var load=Slot(g,LeaAnchor,g.N("skillLoadPanel","引爆时沿用生成面板"));
    var explosion=ActionHit(g,"莲光幻变 · 爆炸",h with{Width=6.5,Center="object",Units=2,ICD="none"},"burst","莲光幻变",
      stored:load,flightFrames:g.Const(60),rate:Ratio(g,2,1,"爆炸伤害"));
    var stop=g.Timer(60,"引爆后不再刷新领域",ChainParts(g,StopSample(g,LeaGrowth),StopSample(g,LeaBlessing),End(g,LeaAnchor)),"independent");
    var fire=Steps(g,load,explosion,stop);
    BlueprintNode Convert(int color,BlueprintNode effect)=>ChainParts(g,g.Set(LeaElement,color),
      If(g,ConsAt(g,4),"如饴的蜜草 · 立即增加五层",g.Add(LeaStacks,5)),StopSample(g,LeaShots),effect,End(g,LeaBody));
    BlueprintNode Test(string key,string name,BlueprintNode effect,BlueprintNode other=null){
      var branch=g.N(other==null?"skillTest":"skillDecide",name);g.Wire(read,branch,"test",key);g.Wire(branch,effect);
      if(other!=null)g.Wire(branch,other,"in","else");return branch;
    }
    var change=Test("touchBloom","触发绽放",Convert(1,QueueShots(true)),
      Test("touchQuicken","触发原激化",Convert(2,QueueShots(false)),Test("touchBurning","触发燃烧",Convert(3,fire))));
    g.Wire(body,change,"in","contact");
    var growth=Slot(g,LeaGrowth,PulseTask(g,"每秒一层 · 上限十层",0,60,10,g.Add(LeaStacks,1)));
    growth.KeepOrder=true;
    var inside=g.N("le","当前角色在草灯莲范围内");
    g.Wire(anchor,inside,"a","distance");g.Data(g.Choose(Same(g,LeaElement,1),g.Const(12),g.Const(8)),inside,"b");
    var cache=g.Write(LeaMastery,Scale(g,g.Get(LeaStacks),6,"每层 6 点元素精通"));
    var grant=GiveStat(g,LeaGrowth,"em",g.Get(LeaMastery),60,"active");
    var buffs=new List<BlueprintNode>{g.Set(LeaActive,1),g.Write(LeaColor,g.Get(LeaElement))};
    foreach(var (el,i) in new[]{("dendro",0),("hydro",1),("electro",2),("pyro",3)}){
      var show=i==0?Is(g,LeaActive):AllTrue(g,Is(g,LeaActive),Same(g,LeaColor,i));
      buffs.Add(GiveStat(g,"蕴思的霜草 · "+ActorOps.AuraName(el),el+"%",g.Choose(show,g.Const(.12),g.Const(0)),60,"active"));
    }
    var refresh=Seq(g,If(g,HasAsc(g,1),"溢彩莲光",Steps(g,cache,grant)),If(g,ConsAt(g,6),"六命 · 提高元素伤害",Steps(g,buffs.ToArray())));
    var check=Slot(g,LeaBlessing,PulseTask(g,"每 18 帧更新领域增益",0,18,40,If(g,inside,"场上角色位于领域内",refresh)));
    check.KeepOrder=true;
    g.Data(g.Choose(longer,g.Const(50),g.Const(40)),check,"count");
    g.Chain(basePoint,capture,save,body,aura,g.Set(LeaStacks,0),g.Set(LeaElement,0),clock,
      Seq(g,If(g,HasAsc(g,1),"突破一阶",growth),check));
    root.Chain(Watch(root,"swapIn","角色离场时清除领域增益"),root.Set(LeaActive,0),root.Set(LeaMastery,0));
  }
}
