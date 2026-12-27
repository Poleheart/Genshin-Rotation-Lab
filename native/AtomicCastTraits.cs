namespace Rotation;

sealed partial class AtomicActors {
  const string CatCount="猫草豆蔻 · 数量";
  const string SecretArt="斩铁断金";
  void CastTraits(J pkg){
    switch(id){
      case "raidenshogun":
        ShogunTalents(pkg);break;
      case "ifa":
        CareTraits(pkg);break;
      case "arlecchino":MasqueTalents(pkg);break;
      case "kinich":HuntTalents(pkg);break;
      case "kirara":ParcelTalents(pkg);break;
      case "sayu":
        WindwheelTalents(pkg);break;
    }
  }
  void Cardamoms(SkillCanvas root,CastData p){
    root.Resource(CatCount,10,shared:false,cast:true);FlagInputs(root,ParcelOne);
    var g=root.Cue("cardamoms","秘法 · 惊喜特派",0,true,"attacks","元素爆发 · 猫草豆蔻");
    var bonus=g.Op("floor",Scale(g,g.Query("hp"),1d/8000),null,"每 8000 点生命值上限一枚");
    var total=g.Op("add",g.Const(6),g.Choose(Is(g,ParcelOne),g.Op("min",g.Const(4),bonus),g.Const(0),"一命额外数量"));
    var panel=Part(g,"skillCaptureStats","第 34 帧记录猫草豆蔻面板");
    var box=ActionHit(g,Title(2),p.Hits[0],"burst","快递箱");
    var n=Param(g,"hits","提前命中数","默认 2 枚，不超过实际生成数。",2);
    var delay=Param(g,"mine_delay","提前命中帧","相对起手，34 至 800 帧，默认 180。",180);
    var first=g.Op("min",g.Op("max",n,g.Const(0)),g.Get(CatCount),"提前炸开的数量");
    var late=g.Op("gt",delay,g.Const(800),"晚于到期帧");
    var amount=g.Choose(late,g.Const(0),first,"到期前已命中数");
    var h=p.Hits[1];
    var early=ActionHit(g,"猫草豆蔻 · 接触",h,"burst","猫草豆蔻",stored:panel);
    var earlyHits=Repeat(g,amount,early,"接触的豆蔻一齐爆炸");
    var clock=g.Timer(146,"提前引爆",earlyHits,"independentCharacter");
    var timing=If(g,g.Op("le",delay,g.Const(34)),"记录面板时立即引爆",earlyHits,clock);
    var contact=If(g,g.Op("gt",amount,g.Const(0)),"有提前命中",timing);
    g.Data(g.Op("max",g.Const(1),g.Op("subtract",g.Op("min",delay,g.Const(800)),g.Const(34))),clock,"delay");
    var rest=g.Op("subtract",g.Get(CatCount),amount,"到期时剩余数量");
    var loop=g.N("skillRepeat","剩余豆蔻依次爆炸",x=>x.Num=1);
    g.Data(rest,loop,"count");
    var shot=ActionHit(g,"猫草豆蔻 · 到期",h,"burst","猫草豆蔻",stored:panel,flightFrames:Scale(g,g.Op("subtract",loop,g.Const(1),"从零开始计数"),18,"相邻两枚间隔"));
    g.Wire(loop,shot,"in","each");
    var expire=g.Timer(766,"起手后第 800 帧",If(g,g.Op("gt",rest,g.Const(0)),"仍有豆蔻",loop),"independentCharacter");
    g.Chain(g.Write(CatCount,total),g.Timer(38,"快递箱命中",box,"independentCharacter"),
      g.Timer(34,"猫草豆蔻快照",Steps(g,panel,Seq(g,contact,expire)),"independentCharacter"));
  }
  // The first of swap or natural expiration consumes the pending team buff.
  static void EndStanceBonus(J pkg,string title,int frames,bool self,double atk,double def=0){
    var g=new SkillCanvas(title);
    string key=title+" · 待结算";
    g.Resource(key,1);
    var end=g.Test(Is(g,key),"本轮强化尚未结束");
    var grant=GiveStat(g,title+" · 攻击力","atk%",g.Const(atk),600,"team");
    if(!self)Target(g,grant,"others");
    g.Chain(end,g.Set(key,0),grant);
    if(def>0)g.Wire(grant,GiveStat(g,title+" · 防御力","def%",g.Const(def),600,"team"));
    g.Chain(g.Entry("施放元素爆发","preBurst"),g.Set(key,1),g.Timer(frames,"强化时间结束",end,"independentCharacter",key));
    g.Wire(g.Entry("退场","swap"),end);
    AddTalent(pkg,"c4",g);
  }
  void Sedation(SkillCanvas root,CastData p){
    var h=p.Hits[0];
    var g=root.Cue("sedation","复合镇静域 · 在扩散前读取附着",0,false,"attacks","元素爆发 · 镇静标记");
    var candidates=EnemiesIn(g,"受影响的至多四名敌人",h.Width,"primary",4);
    var each=Iterate(g,candidates,"采样目标的元素附着");
    var target=g.N("sampleObject","当前对象");Target(g,target,"current");
    BlueprintNode mark=null;
    foreach(string el in WindOrder.Reverse()){
      var extra=h with{Element=el,Center="current",Width=2.5,Delay=38,Snapshot=38,Rate=AtomicGrowth.Talent(id,2,0),
        ICD="pair",IcdTag="IfaSedationMark",IcdGroup="IfaSedationMark"};
      var shot=ActionHit(g,"镇静标记 · "+ActorOps.AuraName(el),extra,"burst","镇静标记");
      var aura=Property(g,target,"aura","object");aura.Stat=el;
      mark=If(g,aura,"目标已附着"+ActorOps.AuraName(el),shot,mark);
    }
    g.Wire(each,mark,"in","each");
    var wind=ActionHit(g,Title(2),h,"burst","复合镇静域");
    const string anchor="固缚风场 · 中心";
    root.Resource(CareC4,1);CastAnchor(root,anchor);
    var main=Members(g,"primary");
    var save=StoreCastPoint(g,anchor,WindCoordinate(g,main,"x"),WindCoordinate(g,main,"y"));
    var span=g.Choose(Is(g,CareC4),g.Const(180),g.Const(60,"默认持续帧（估算）"),"四命延长至 3 秒");
    var field=Vacuum(g,"固缚风场 · 命中后牵引",h.Delay+1,span,CastPoint(g,anchor,"X"),CastPoint(g,anchor,"Y"),
      h.Width,g.Const(1,"内圈半径（估算）"),(w,i)=>new(g.Const(4,"牵引强度（估算）"),g.Const(2,"衰减"),null,g.Op("le",w,g.Const(100,"重量上限"))));
    g.Chain(g.Timer(h.Delay,"先读取镇静标记，再结算风伤",each,"independent"),wind,Seq(g,save,field));
  }
}
