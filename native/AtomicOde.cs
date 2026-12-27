namespace Rotation;

sealed partial class AtomicActors {
  const string OdeUpdraft="绪风之拥",OdeExtra="弦发的苍风 · 分裂箭",OdeShred="眷恋的泠风 · 命中减抗",OdeEye="抗争的暴风 · 风眼减抗",
    OdeRefund="暴风之眼 · 返还能量",OdeColor="风眼转化元素",OdeScan="风眼 · 附着采样";
  static void OdeTraits(J pkg){
    TalentFlags(pkg,("a1",OdeUpdraft),("c1",OdeExtra),("c2",OdeShred),("a4",OdeRefund));
    OdeFourthAndSixth(pkg);
  }
  void Sonnet(SkillCanvas g,CastData p){
    FlagInputs(g,OdeShred,OdeUpdraft);
    var air=Param(g,"airborne","击飞帧数","未完成魔女课业的二命额外减抗。0 至 600 帧，按实际滞空时长填写，默认 0。牵引重量为 0 的固定目标不会被击飞。");
    var duration=g.Op("min",g.Const(600),g.Op("max",g.Const(0),g.Op("floor",air)),"落地前帧数");
    BlueprintNode Strike(bool hold){
      var h=p.Hits[0];
      if(hold)h=h with{Center="owner",Width=6,Delay=74};
      var note=hold?"长按":"点按";
      var bonus=hold?null:g.Choose(Has(g,OdeReady),g.Const(3),g.Const(1),"风起之时 · 点按三倍伤害");
      var hit=ActionHit(g,"高天之歌 · "+note,h,"skill",note,coefficient:bonus,rate:hold?TalentBy(g,1,0,"长按倍率"):null,keepCallbacks:true);
      var particle=g.Cmd("skillParticle",note+"产球",note,hold?4:3,configure:n=>n.Element="anemo");
      var amount=g.Choose(AstralWitch(g),g.Const(-.24),g.Const(-.12),"完成课业 · 减抗提高");
      var shred=Steps(g,Shred(g,"高天之歌 · 降低风抗","anemo",amount,600,"current"),
        Shred(g,"高天之歌 · 降低物抗","physical",amount,600,"current"));
      var struck=g.N("sampleObject","高天之歌命中的敌人");Target(g,struck,"current");
      var lifted=AllTrue(g,g.Op("not",AstralWitch(g)),g.Op("gt",duration,g.Const(0)),
        g.Op("gt",Property(g,struck,"pullWeight","object"),g.Const(0),"可以移动的目标"));
      BlueprintNode Extra(string name,string element){
        var effect=Shred(g,"眷恋的泠风 · 落地前额外降低"+name,element,g.Const(-.12),60,"current");
        effect.Hitlag=false;
        g.Data(duration,effect,"duration");
        return effect;
      }
      var airBonus=If(g,lifted,"未完成课业且命中击飞目标",Steps(g,Extra("风抗","anemo"),Extra("物抗","physical")));
      g.Respond(hit,"contact",Seq(g,If(g,Is(g,OdeShred),"二命 · 命中后逐敌减抗",Seq(g,shred,airBonus)),If(g,FirstContact(g,hit),"首次命中",particle)));
      if(!hold)g.Wire(hit,Status(g,OdeReady,0));
      return hit;
    }
    var current=Garden(g,"高天之歌 · 上升气流","active",1200);
    BlueprintNode Lift(int duration){
      var cmd=g.Cmd("skillJumpAssist",duration==0?"离开上升气流":"借助上升气流跳跃",OdeUpdraft,configure:n=>n.Duration=duration);
      Target(g,cmd,"current");return cmd;
    }
    g.Wire(current,Lift(1200),"in","enter");
    g.Wire(current,Lift(0),"in","leave");
    var wind=If(g,Is(g,OdeUpdraft),"解锁绪风之拥",g.Timer(74,"长按风域形成",current,"independent"));
    var hold=Seq(g,Strike(true),wind);
    g.Wire(g.Entry("施放高天之歌","begin"),Seq(g,OdeCast(g,false),If(g,HeldCast(g),"长按或点按",hold,Strike(false))));
  }
  void WindOde(SkillCanvas g,CastData p){
    FlagInputs(g,OdeRefund,OdeEye,OdeShred);g.Resource(OdeLong,2);g.Resource(OdeColor,4,0,false,true);
    const string center="风神之诗 · 风眼";
    CastAnchor(g,center);
    var save=StoreCastPoint(g,center,FacingPoint(g,"x",5),FacingPoint(g,"y",5));
    var x=CastPoint(g,center,"X");var y=CastPoint(g,center,"Y");
    var pull=Vacuum(g,"风眼 · 持续牵引",104,g.Const(590,"含最长延长的牵引帧数"),x,y,15,g.Const(.2),
      (w,i)=>new(g.Const(6),g.Const(.5),null,Has(g,OdeActive)),stormEye:true);
    var saved=Part(g,"skillCaptureStats","第 104 帧 · 风眼与转化伤害共用快照");
    BlueprintNode Wind(string el){
      var h=p.Hits[0] with{Center="fixed"};
      var name=ActorOps.AuraName(el);
      if(el!="anemo")h=h with{Element=el,Width=6,Rate=[..AtomicGrowth.Talent(id,2,0)],IcdTag="ElementalBurst"+char.ToUpperInvariant(el[0])+el[1..]};
      int count=el=="anemo"?20:15;
      var loop=g.N("skillCycle","每 24 帧结算"+name+"伤害",n=>{
        n.Text="replace";n.Num=24;n.Delay=el=="anemo"?2:0;n.Max=count+5;n.Duration=0;n.KeepOrder=true;
      });
      var ticks=OdeTick(g,loop);
      var extra=Scale(g,g.Get(OdeLong),2.5,"每延长一秒可多结算 2.5 次");
      var due=g.Op("le",ticks,g.Op("add",g.Const(count),extra),"在本轮可结算次数内");
      var shot=ActionHit(g,"风神之诗 · "+name,h,"burst",name+"伤害",stored:saved,keepCallbacks:true,flightFrames:g.Const(0),offsetX:x,offsetY:y);
      var rate=g.N("talent",name+"伤害倍率",n=>n.Table=[..h.Rate]);g.Data(g.Query("rankBurst"),rate,"level");
      var inc=g.Cmd("skillHitRate","暴风之眼造成原本 135% 的伤害",value:Scale(g,rate,.35));
      g.Respond(shot,"before",If(g,Has(g,OdePower),"颂时风若生效",inc));
      var mark=g.Cmd("skillMarkEnemy","此目标受到暴风之眼影响",OdeCritical,configure:n=>{n.Duration=600;n.Hitlag=true;});
      Target(g,mark,"current");
      var reduce=Shred(g,OdeEye+name,el,g.Const(-.2),600,"current");
      g.Respond(shot,"contact",If(g,Is(g,OdeEye),"六命 · 降低对应元素抗性",Steps(g,reduce,If(g,AstralWitch(g),"魔导 · 标记命中敌人",mark))));
      g.Wire(loop,If(g,due,"符合本次风眼持续时长",shot),"in","pulse");return loop;
    }
    var pulse=Wind("anemo");
    string[] order=["pyro","hydro","electro","cryo"];
    var area=g.N("skillRange","风眼内部 · 检查可转化元素",n=>{n.Text="box";n.BoxW=2.5;n.BoxL=2.5;});
    g.Data(x,area,"offsetX");g.Data(g.Op("subtract",y,g.Const(1)),area,"offsetY");
    var scan=SampleAuras(g,area,order,(el,i)=>{
      var extra=Wind(el);
      return Steps(g,g.Set(OdeColor,i),extra,StopSample(g,OdeScan));
    },"fixed");
    var poll=Slot(g,OdeScan,PulseTask(g,"第 178 帧起每 18 帧尝试转化",74,18,21,scan));
    BlueprintNode grant=null;
    for(int i=order.Length-1;i>=0;i--){
      var el=order[i];
      var each=Iterate(g,TeamOf(g,el),"所有"+ActorOps.AuraName(el)+"元素队友");
      var gain=g.Cmd("skillEnergy","回复元素能量",OdeRefund,15);Target(g,gain,"current");
      g.Wire(each,gain,"in","each");
      grant=If(g,Same(g,OdeColor,i+1),"风眼转化为"+ActorOps.AuraName(el)+"元素",each,grant);
    }
    var refund=Steps(g,g.Test(Is(g,OdeRefund),"突破四阶"),g.Cmd("skillEnergy","温迪返能",OdeRefund,15),grant);
    g.Chain(saved,pulse,poll);
    var close=g.N("skillCycle","检查风眼结束时刻",n=>{n.Text="replace";n.Num=60;n.Delay=574;n.Max=3;n.KeepOrder=true;n.Duration=0;});
    var expired=g.Op("eq",OdeTick(g,close),g.Op("add",g.Get(OdeLong),g.Const(1)),"风眼已到期");
    g.Wire(close,If(g,expired,"本轮风眼结束时返能一次",refund),"in","pulse");
    var eye=g.Timer(94,"形成暴风之眼",Status(g,OdeActive,480),"independent");
    var initial=Steps(g,g.Set(OdeLong,0),pull,eye,g.Timer(104,"记录风眼面板",saved,"independent"),close);
    g.Wire(g.Entry("风神之诗","begin"),ChainParts(g,OdeCast(g,true),save,initial));
  }
}
