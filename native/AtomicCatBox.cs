namespace Rotation;

sealed partial class AtomicActors {
  const string CatBox="惊奇猫猫盒",CatColor="猫盒吸收的元素",CatExtra="彩练术弹追加一次",CatAura="猫盒转化增伤",
    CatCheck="猫盒 · 附着采样",CatTime="转化剩余时间",CatOusia="流涌之刃间隔",CatBuff="六命 · 风附魔和风元素伤害",
    CatBoon="巧施协同",CatShadow="刺影征标 · 对象编号",CatC1="如影流露的冷刃",CatEye="刺影征标 · 风涡中心";
  static void CatTraits(J pkg){
    var one=new SkillCanvas(CatBoon);
    var types=new AtomicEffects(one).Team("distinct","element","队伍元素种类");
    var bonus=one.Op("add",one.Const(.04),Scale(one,types,.04,"每种元素的提升"),"全队攻击力提升");
    one.Chain(one.Entry("施放爆发","preBurst"),GiveStat(one,CatBoon,"atk%",bonus,600,"team"));
    AddTalent(pkg,"a1",one);
    TraitSwitch(pkg,"a4",CatAura,CatAura);
    TraitSwitch(pkg,"c1",CatC1,CatC1);
    TraitSwitch(pkg,"c2",CatExtra,CatExtra);
    TraitSwitch(pkg,"c6",CatBuff,CatBuff);
  }
  static BlueprintNode ShadowSign(SkillCanvas g,BlueprintNode hit){
    // The sign belongs to one cast. A second skill charge must not move
    // the vortex already created by the previous thrust.
    var near=EnemiesIn(g,"刺影征标 · 有效距离",8);
    var each=Iterate(g,near,"核对征标与目标身份");
    var code=Property(g,each,"id","object");
    var marked=g.Op("eq",g.Op("negate",code),g.Get(CatShadow),"持有本次刺影征标");
    var dist=Property(g,each,"playerDistance","object");
    var offset=g.Op("divide",g.Const(2,"闪掠后与目标中心距离"),g.Op("max",g.Const(.001),dist));
    BlueprintNode Warp(string axis){
      var to=Property(g,each,axis,"object");
      var delta=g.Op("subtract",new AtomicEffects(g).ActiveStat(axis,"闪掠前"+SharedNodes.Properties[axis]),to);
      return g.Op("add",to,g.Op("multiply",delta,offset),"闪掠落点 "+axis);
    }
    var move=g.N("skillMove","闪掠接近征标目标");Target(g,move,"active");g.Data(Warp("x"),move,"x");g.Data(Warp("y"),move,"y");
    g.Wire(each,If(g,g.Op("and",marked,g.Op("gt",dist,g.Const(2))),"距离足够时接近",move),"in","each");
    var current=g.N("sampleObject","突刺命中的当前敌人");Target(g,current,"current");
    var tagged=g.Op("eq",g.Op("negate",Property(g,current,"id","object")),g.Get(CatShadow));
    var save=StoreCastPoint(g,CatEye,Property(g,current,"x","object"),Property(g,current,"y","object"));
    var vortex=Vacuum(g,"命中刺影征标 · 产生风涡",1,g.Const(30,"持续帧"),CastPoint(g,CatEye,"X"),CastPoint(g,CatEye,"Y"),6,g.Const(1,"内圈半径"),
      (_,_)=>new(g.Const(10,"强度"),g.Const(3,"衰减"),null,null));
    var check=AllTrue(g,Is(g,CatC1),Is(g,CatShadow),tagged,g.Op("le",Property(g,current,"playerDistance","object"),g.Const(8)));
    g.Respond(hit,"contact",If(g,check,"一命 · 突刺命中征标目标",Seq(g,save,vortex)));
    return each;
  }
  void CatSkill(SkillCanvas root,CastData p){
    FlagInputs(root,CatBuff,CatC1);root.Resource(CatShadow,1000000,0,false,true);CastAnchor(root,CatEye);
    var motion=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var amount=Param(root,"hold","战技长按帧数","0 表示点按，长按最多计入 150 帧");
    var held=root.Op("gt",amount,root.Const(0));
    var duration=root.Op("add",root.Const(34),root.Op("min",amount,root.Const(150)));
    BlueprintNode Frame(int press,int after)=>root.Choose(held,root.Op("add",duration,root.Const(after)),root.Const(press),"点按与长按时点");
    root.Data(Frame(58,41),motion,"length");
    root.Data(Frame(42,27),motion,"queue");
    root.Data(Frame(26,14),motion,"cooldownDelay");
    var frames=new Dictionary<string,int>{{"attack",29},{"skill",29},{"burst",29},{"dash",28},{"jump",31},{"swap",27}};
    foreach(var (key,value) in p.Frames)root.Data(Frame(value,frames[key]),motion,"after_"+key);
    var gain=GiveStat(root,CatBuff,"anemo%",root.Const(.2),384);
    var infuse=root.Cmd("skillInfuse","六命 · 风元素附魔",CatBuff,configure:n=>{n.Element="anemo";n.HitTag="any";n.Duration=384;});
    var buff=root.Timer(17,"施放后风元素强化",Steps(root,infuse,gain),"independentCharacter");
    root.Data(Frame(17,5),buff,"delay");
    foreach(bool hold in new[]{true,false}){
      var g=root.Group(hold?"hold":"press",hold?"长按 · 绕行刺击":"点按 · 谜影突刺");
      var hit=ActionHit(g,"谜影突刺",p.Hits[0] with{Length=hold?5:4.5},"skill","谜影突刺");
      SpellParticle(g,hit,0,"anemo");SpellCallback(g,hit,false,0);
      int aligned=hold?28:30;
      var more=ActionHit(g,"流涌之刃",p.Hits[1] with{Delay=aligned,Snapshot=aligned},"skill","流涌之刃");
      if(hold)g.Wire(ShadowSign(g,hit),hit);
      g.Chain(hit,g.Test(g.Op("not",Has(g,CatOusia)),"流涌之刃冷却完成"),HaltStatus(g,CatOusia,600),more);
    }
    var attack=root.Timer(28,"发动谜影突刺",If(root,held,"按输入切换范围与后续时点",root.Invoke("hold"),root.Invoke("press")),"independentCharacter");
    root.Data(Frame(28,16),attack,"delay");
    var closest=EnemiesIn(root,"距离最近的单个目标",8,limit:1);closest.Status="distance";
    var target=root.N("summarize","刺影征标 · 最近对象编号",n=>{n.Text="max";n.Key="id";});
    root.Wire(closest,target,"objects","objects");
    var record=root.Write(CatShadow,root.Op("negate",target,null,"记录敌人编号，无目标时清除"));
    var mark=PulseTask(root,"每 6 帧检查刺影征标",17,6,30,record,true);
    var scans=root.Op("ceil",root.Op("divide",root.Op("subtract",duration,root.Const(1)),root.Const(6)));
    root.Data(scans,mark,"count");
    var start=If(root,held,"长按进入谜身影盗",mark);
    root.Wire(root.Entry("开始战技","begin"),Seq(root,start,attack));
    root.Chain(attack,root.Test(Is(root,CatBuff),"第六命"),buff);
  }
  void CatBurst(SkillCanvas root){
    foreach(string key in new[]{CatAura,CatExtra})root.Resource(key,1);
    const string location="惊奇猫猫盒 · 转化位置";
    CastAnchor(root,location);
    root.Resource(CatColor,4,0,false,true);root.Resource(CatTime,754,0,false,true);
    string[] order=["cryo","pyro","hydro","electro"];
    var launch=root.Group("vivid","随机选敌与彩练术弹");
    var travel=Param(launch,"vivid_travel","彩练术弹飞行帧","从发射到命中的帧数",15);
    BlueprintNode shots=null;
    for(int i=order.Length-1;i>=0;i--){
      var el=order[i];
      var h=Spell(2,0,el,1,0,0,kind:"none",center:"current",icd:"pair") with{
        IcdTag="ElementalBurstAnemo",IcdGroup="Default"
      };
      var shot=ActionHit(launch,"彩练术弹 · "+ActorOps.AuraName(el),h,"burst","彩练术弹",flightFrames:travel);
      var amount=launch.Choose(Is(launch,CatExtra),launch.Const(2),launch.Const(1));
      shots=If(launch,Same(launch,CatColor,i+1),"吸收"+ActorOps.AuraName(el),Repeat(launch,amount,shot,"二命追加一发"),shots);
    }
    var candidates=launch.N("filterSet","猫盒附近的敌人",n=>{n.Text="fixed";n.Element="any";n.Status="stable";n.Overlap=false;});
    var range=launch.N("skillRange","猫盒射程",n=>{n.Text="circle";n.BoxW=15;});
    launch.Data(CastPoint(launch,location,"X"),range,"offsetX");launch.Data(CastPoint(launch,location,"Y"),range,"offsetY");
    launch.Wire(Members(launch,"enemies"),candidates,"input","objects");launch.Wire(range,candidates,"area","area");
    RandomPick(launch,candidates,"随机选择一名敌人",shots);
    var g=root.Group("convert","转化时记录剩余时长");
    var life=ReadHat(g,CatBox);
    var store=g.N("skillWrite","记录猫盒剩余时间",n=>n.Stack=CatTime);
    g.Wire(life,store,"value","remaining");
    var buff=AttackBuff(g,"猫盒转化增伤","dmg%","burst",g.Const(.15),754);
    buff.Hitlag=false;
    g.Data(g.Get(CatTime),buff,"duration");
    var enable=If(g,Is(g,CatAura),"突破四 · 提高爆发伤害",buff);
    var repeat=PulseTask(g,"每 134 帧发射一次",134,134,5,g.Invoke("vivid"));
    var count=g.Op("floor",g.Op("divide",g.Get(CatTime),g.Const(134)),null,"剩余可发射次数");
    g.Data(count,repeat,"count");
    var fire=If(g,g.Op("gt",count,g.Const(0)),"仍有足够时间发射",repeat);
    var remember=StoreCastPoint(g,location,ObjectPosition(g,life,"x",CatBox),ObjectPosition(g,life,"y",CatBox));
    ChainParts(g,store,remember,StopSample(g,CatCheck),End(g,CatBox),enable,fire);
    var box=root.Cue("box","放置惊奇猫猫盒",14,false,"box","元素转化");
    var host=Slot(box,CatBox,box.N("skillHost",CatBox,n=>{n.Text="replace";n.Duration=754;n.SpawnY=1.8;n.ElementRadius=1;n.AbilityTarget=true;}));
    BlueprintNode Absorb(int index)=>Steps(box,box.Set(CatColor,index),box.Invoke("convert"));
    var contact=ReadHat(box,CatBox);
    BlueprintNode branch=null;
    for(int i=order.Length-1;i>=0;i--){
      var el=order[i];
      var match=box.N("eventElement","受到"+ActorOps.AuraName(el)+"元素接触",n=>n.Element=el);
      box.Wire(contact,match,"elementId","touchElement");
      branch=If(box,match,"吸收当前元素",Absorb(i+1),branch);
    }
    box.Wire(host,branch,"in","contact");
    var area=box.N("skillRange","接触转化范围",n=>{n.Text="circle";n.BoxW=.48;n.OffsetY=1.8;});
    var scan=SampleAuras(box,area,order,(el,index)=>Absorb(index));
    var sample=Slot(box,CatCheck,PulseTask(box,"每 18 帧检查周围元素附着",18,18,41,scan));
    box.Wire(host,sample,"in","created");
  }
}
