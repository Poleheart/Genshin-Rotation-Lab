namespace Rotation;

sealed partial class AtomicActors {
  const string Pact="启途誓使",PactReveal="启示 · 启途誓使",PactExtension="启途誓使 · 已延长次数",PactClock="末途真眼 · 周期",PactEye="末途真眼",
    PactDash="末途真眼 · 已由冲刺延长",PactSlide="启途誓使 · 连段中",PactPower="落羽的裁择",PactEM="九弓的执命",
    PactC1="立仪·俯览昼冥",PactSpeed="立仪 · 普通攻击速度",PactShare="立仪 · 元素精通",PactC2="令仪·引谒归灵",
    PactAT="令仪 · 雷元素伤害",PactHit="令仪 · 叠加间隔",PactCharges="令仪 · 雷伤层数",PactStars="令仪 · 星超导层数",PactStarGate="令仪 · 星超导间隔",
    PactC4="巡仪·蒇护禁罔",PactEnergy="巡仪 · 回能次数",PactGate="巡仪 · 启示间隔",PactC6="羽仪·裁落钧衡",PactFeather="豺祭",PactLimit="豺祭 · 冷却",
    PactBolts="豺祭 · 层数",PactParticle="秘仪 · 产球间隔";
  static void PactVars(SkillCanvas g){
    FlagInputs(g,PactReveal,PactPower,PactEM,PactC1,PactC2,PactC6,PactDash,PactSlide);
    g.Resource(PactExtension,2);g.Resource(PactCharges,5);for(int i=1;i<=4;i++)g.Resource(PactStars+i,5);g.Resource(PactEnergy,5);g.Resource(PactBolts,8);
  }
  static BlueprintNode PactStackChange(SkillCanvas g,BlueprintNode actor,bool reset){
    BlueprintNode Apply(int i)=>If(g,g.Op("eq",actor,g.Const(i)),"偕日共升 · 队员 "+i,
      reset?g.Set(PactStars+i,0):g.Add(PactStars+i,1));
    return ChainParts(g,[..Enumerable.Range(1,4).Select(Apply)]);
  }
  static BlueprintNode PactStar(SkillCanvas g)=>AllTrue(g,Is(g,PactReveal),Has(g,"polestar"));
  static BlueprintNode PactReceived(SkillCanvas g,BlueprintNode ev)=>g.Op("or",MarkOf(g,ev,PactShare),
    AllTrue(g,OwnSource(g,ev),Has(g,PactShare)),"持有立仪的精通加成");
  static void PactTraits(J pkg){
    TalentFlags(pkg,("a4",PactEM),("c6",PactC6));
    var eye=new SkillCanvas(PactPower);PactVars(eye);
    eye.Chain(eye.Entry("解锁末途真眼","init"),eye.Set(PactPower,1));
    var dash=Watch(eye,"dash","冲刺");
    eye.Chain(dash,eye.Test(AllTrue(eye,OwnSource(eye,dash),Has(eye,PactEye),eye.Op("not",Is(eye,PactDash))),"每轮仅一次"),
      eye.Set(PactDash,1),eye.Cmd("skillExtend","延长末途真眼 17 帧",PactEye,configure:n=>n.Duration=17));
    AddTalent(pkg,"a1",eye);
    var one=new SkillCanvas(PactC1);PactVars(one);
    var normal=AllTrue(one,Has(one,PactSpeed),new AtomicEffects(one).Actor("normalState"));
    var speed=GiveStat(one,PactSpeed,"atkspd%",one.Choose(normal,one.Const(.2),one.Const(0)));
    var em=GiveStat(one,PactShare,"em",one.Choose(InTime(one,PactShare),one.Const(200),one.Const(0)));
    one.Chain(one.Entry("解锁立仪","init"),one.Set(PactC1,1),speed,em);
    var swap=Watch(one,"swapOut","切换到下一名角色");
    var mark=MemberMark(one,PactShare,1,"active");one.Data(one.Query("status",PactShare),mark,"duration");
    var grant=GiveStat(one,"立仪 · 转交精通","em",one.Const(200),1);Target(one,grant,"active");one.Data(one.Query("status",PactShare),grant,"duration");
    one.Chain(swap,one.Test(AllTrue(one,OwnSource(one,swap),InTime(one,PactShare)),"交给新上场队员"),mark,grant,Seq(one,PactStackChange(one,Property(one,swap,"id","field.other"),true),Status(one,PactShare,0)));
    AddTalent(pkg,"c1",one);
    var two=new SkillCanvas(PactC2);PactVars(two);
    var stacks=two.Choose(InTime(two,PactAT),Scale(two,two.Get(PactCharges),.1),two.Const(0),"每层提高 10% 雷元素伤害");
    var electro=GiveStat(two,PactAT,"electro%",stacks);
    var contact=Watch(two,"hit","普通攻击或重击命中");
    var gate=AllTrue(two,TypeIs(two,"normal","charge"),PactReceived(two,contact),two.Op("le",MarkOf(two,contact,PactStarGate,true),two.Const(0)));
    two.Chain(contact,two.Test(gate,"立仪期间 · 每名角色独立计时"),MemberMark(two,PactStarGate,6,"source"),PactStackChange(two,Property(two,contact,"id","source"),false));
    List<BlueprintNode> mods=[two.Entry("解锁令仪","init"),two.Set(PactC2,1),electro];
    for(int i=1;i<=4;i++){
      var slot=RoyalMember(two,i);
      var self=two.N("summarize","队员编号",n=>{n.Text="max";n.Key="id";});
      two.Wire(slot,self,"objects","objects");
      var active=two.Op("or",HasMemberMark(two,slot,PactShare),AllTrue(two,two.Op("eq",self,new AtomicEffects(two).Actor("id")),Has(two,PactShare)));
      var boost=two.Choose(active,Scale(two,two.Get(PactStars+i),.16),two.Const(0));
      var modifier=two.Cmd("skillReact","令仪 · 队员 "+i+" 的星超导伤害",PactStars+i,value:boost,configure:n=>n.HitTag="stellarconduct");
      two.Wire(slot,modifier,"objects","objects");mods.Add(modifier);
    }
    two.Chain([..mods]);AddTalent(pkg,"c2",two);
    var four=new SkillCanvas(PactC4);PactVars(four);
    var rx=Watch(four,"reaction","队伍触发雷元素相关反应");
    var kinds=new[]{"overload","electrocharged","lunarcharged","superconduct","stellarconduct","quicken","aggravate","hyperbloom"}
      .Select(k=>four.N("eventKey",k,n=>n.Key=k)).Aggregate((x,y)=>four.Op("or",x,y));
    var swirl=four.N("eventKey","雷元素扩散",n=>n.Key="swirl");
    var element=four.N("eventElement","扩散元素为雷",n=>n.Element="electro");
    four.Wire(rx,element,"elementId","field.reactedElement");
    var team=four.Cmd("skillEnergy","队友各恢复 3 点元素能量",PactC4,3);Target(four,team,"others");
    var own=Steps(four,four.Test(AllTrue(four,InTime(four,Pact),four.Op("lt",four.Get(PactEnergy),four.Const(5))),"每轮启途誓使至多五次"),four.Add(PactEnergy,1),team);
    var receive=Steps(four,four.Test(AllTrue(four,PactReceived(four,rx),four.Op("not",InTime(four,PactGate))),"获得立仪的队友触发反应"),
      HaltStatus(four,PactGate,1080),four.Cmd("skillEnergy","自身恢复 20 点元素能量",PactGate,20));
    four.Chain(rx,four.Test(four.Op("or",kinds,four.Op("and",swirl,element)),"雷元素反应"),If(four,OwnSource(four,rx),"自身或队友",own,receive));
    AddTalent(pkg,"c4",four);
  }
}
