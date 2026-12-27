namespace Rotation;

sealed partial class AtomicActors {
  // Priority is visible in execution order. The physical carrier set includes
  // enemies, the player body, and gadgets that actually support attachments.
  static BlueprintNode SampleAuras(SkillCanvas g,BlueprintNode area,string[] order,
      Func<string,int,BlueprintNode> found,string center="player"){
    var candidates=Members(g,"auraCarriers");
    BlueprintNode next=null;
    for(int i=order.Length-1;i>=0;i--){
      string el=order[i],title=ActorOps.AuraName(el);
      var filter=g.N("filterSet","带有"+title+"附着的实体",n=>{
        n.Text=center;n.Element=el;n.Overlap=true;n.Status="stable";n.Num=1;
      });
      g.Wire(candidates,filter,"input","objects");g.Wire(area,filter,"area","area");
      var count=g.N("summarize","符合条件的数量",n=>{n.Text="count";n.Key="currentHP";});
      g.Wire(filter,count,"objects","objects");
      next=If(g,g.Op("gt",count,g.Const(0)),"发现"+title+"附着",found(el,i+1),next);
    }
    return next;
  }
  static void WindRite(SkillCanvas root,bool burst){
    var g=root.Cue("magic","魔导秘仪",0,false,"hex","魔导秘仪");
    var p=new AtomicEffects(g);
    var gate=g.Test(TwoWitches(g),"队伍中至少两位魔导角色");
    var type=p.Tag("normal","charge","plunge","skill","hold","burst");
    if(burst){
      var each=Iterate(g,Members(g,"team"),"逐个检查队友");
      var witch=g.Test(Property(g,each,"hexerei","object"),"是魔导角色");
      g.Wire(gate,each);g.Wire(each,witch,"in","each");
      p.Timed(witch,"魔导秘仪 · 元素爆发",1200,ModSignature.Attack,"dmg%",p.Percent(7.14285,"魔导角色伤害加成"),type,target:"current");
    }else p.Timed(gate,"魔导秘仪 · 元素战技",900,ModSignature.Attack,"dmg%",p.Percent(5.71428,"队伍伤害加成"),type,target:"team");
  }
  const string BreezeOrigin="风灵 · 牵引中心",BreezeProbe="风灵 · 转化中心";
  static void BreezePull(SkillCanvas root,bool burst){
    var g=root.Cue("draft","风灵 · 牵引",0,false,"draft","牵引与落点");
    var key=burst?BreezeOrigin:"小型风灵 · 牵引中心";
    CastAnchor(root,key);
    var save=StoreCastPoint(g,key,FacingPoint(g,"x",5),FacingPoint(g,"y",5));
    if(burst){
      CastAnchor(root,BreezeProbe);
      save=Seq(g,save,StoreCastPoint(g,BreezeProbe,FacingPoint(g,"x",4),FacingPoint(g,"y",4)));
    }
    var length=burst?g.Choose(Is(g,BreezeSecond),g.Const(480),g.Const(360),"二命延长牵引"):g.Const(30);
    var pull=Vacuum(g,burst?"大型风灵 · 持续牵引":"小型风灵 · 短暂牵引",burst?136:42,length,
      CastPoint(g,key,"X"),CastPoint(g,key,"Y"),burst?15:6,g.Const(burst?3:1),
      (w,i)=>new(g.Const(4),g.Const(2),null,burst?g.Op("le",w,g.Const(100,"重量上限")):null));
    Seq(g,save,pull);
  }
  void WindSprite(SkillCanvas root,HitData main){
    const string color="风灵 · 转化的元素";
    root.Resource(BreezeSecond,1);root.Resource(BreezeSix,1);root.Resource(color,4,0,false,true);
    var extra=root.Cue("extra","二命 · 额外一次风元素伤害",0,false,"attacks","元素爆发 · 发射");
    var fourth=ActionHit(extra,"风灵 · 第四击",main with{Delay=476},"burst","风元素伤害");
    BreezeOnHit(extra,fourth);
    extra.Wire(extra.Test(Is(extra,BreezeSecond),"二命延长"),fourth);
    string[] order=["pyro","hydro","electro","cryo"];
    var sample=root.Cue("absorb","风灵 · 检查范围内的附着",0,false,"absorb","元素转化");
    var area=sample.N("skillRange","风灵 · 转化判定范围",n=>{n.Text="box";n.BoxW=2.5;n.BoxL=2.5;});
    sample.Data(CastPoint(sample,BreezeProbe,"X"),area,"offsetX");
    sample.Data(CastPoint(sample,BreezeProbe,"Y"),area,"offsetY");
    const string slot="风灵 · 元素采样";
    var absorb=SampleAuras(sample,area,order,(el,index)=>{
      var end=Slot(sample,slot,sample.N("skillStopCycle","首次转化后停止采样"));
      var own=Iterate(sample,Members(sample,"team"),"逐个设置元素伤害加成");
      var isHex=Property(sample,own,"hexerei","object");
      // Contributions read their value again long after this iterator ends.
      // Choose the recipient branch while its object is still in scope.
      BlueprintNode Grant(double amount){
        var stat=GiveStat(sample,BreezeSix,el+"%",sample.Const(amount),600);
        Target(sample,stat,"current");return stat;
      }
      sample.Wire(own,If(sample,AllTrue(sample,AstralWitch(sample),isHex),"课业完成后魔导角色额外提高",Grant(.2857142),Grant(.20)),"in","each");
      return Steps(sample,sample.Set(color,index),end,sample.Test(Is(sample,BreezeSix),"六命生效"),own);
    },"fixed");
    var timer=Slot(sample,slot,PulseTask(sample,"每 18 帧检查附着",136,18,20,absorb));
    sample.Data(sample.Choose(Is(sample,BreezeSecond),sample.Const(26),sample.Const(20),"检查次数"),timer,"count");

    var g=root.Cue("converted","转化后的附加元素伤害",0,false,"absorb","元素转化");
    var saved=Part(g,"skillCaptureStats","施放时留存面板");
    BlueprintNode test=null;
    for(int i=order.Length-1;i>=0;i--){
      var el=order[i];
      var converted=main with{Center="fixed",Element=el,Delay=0,Rate=[..AtomicGrowth.Talent(id,2,0)]};
      var shot=ActionHit(g,"风灵 · "+ActorOps.AuraName(el)+"元素附加伤害",converted,"burst","附加伤害",stored:saved,offsetX:CastPoint(g,BreezeOrigin,"X"),offsetY:CastPoint(g,BreezeOrigin,"Y"));
      test=If(g,g.Op("eq",g.Get(color),g.Const(i+1)),"已转化为"+ActorOps.AuraName(el)+"元素",shot,test);
    }
    var tick=PulseTask(g,"跟随风灵攻击",137,113,3,test);
    g.Data(g.Choose(Is(g,BreezeSecond),g.Const(4),g.Const(3),"攻击次数"),tick,"count");
    g.Wire(saved,tick);
  }
}
