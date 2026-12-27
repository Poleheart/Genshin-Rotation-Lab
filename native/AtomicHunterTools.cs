namespace Rotation;

sealed partial class AtomicActors {
  static string RobotSkill(string el)=>RobotBonus+" · "+ActorOps.AuraName(el);
  void HunterBurst(SkillCanvas root,SkillCanvas heal){
    FlagInputs(root,RobotBonus,RobotGift,FlaskTwo,FlaskFour);
    var g=root.Cue("select","按队伍元素人数选择强化",0,false,"helpers","猫型家用互助协调器");
    var counts=FlaskTypes.Select(el=>NumberOf(g,TeamOf(g,el),ActorOps.AuraName(el)+"元素角色数")).ToArray();
    var talent=Is(g,RobotBonus);
    var limit=g.Choose(g.Op("and",Is(g,FlaskTwo),MoonsignFull(g)),g.Const(2),g.Const(1),"二命满辉 · 激活两种强化");
    var list=new List<BlueprintNode>{Status(g,RobotWindow,790)};
    for(int i=0;i<4;i++){
      var key=RobotSkill(FlaskTypes[i]);
      root.Resource(key,1);
      var ahead=g.Const(0);
      for(int j=0;j<4;j++)if(j!=i){
        var higher=g.Op(j<i?"ge":"gt",counts[j],counts[i],"同人数按火水雷冰优先");
        ahead=g.Op("add",ahead,g.Choose(higher,g.Const(1),g.Const(0)));
      }
      var selected=AllTrue(g,talent,g.Op("gt",counts[i],g.Const(0)),g.Op("lt",ahead,limit));
      list.Add(g.Write(key,g.Choose(selected,g.Const(1),g.Const(0))));
    }
    g.Chain([..list]);
    SevenTools(heal);
    for(int i=0;i<3;i++)HunterRobot(root,i);
  }
  void HunterRobot(SkillCanvas root,int i){
    string n="协调器 "+(i+1),key="robot"+i,element=n+" · 转化元素",power=n+" · 转化时基础伤害";
    string scan=n+" · 转化采样",pulses=n+" · 攻击周期";
    root.Resource(element,4);
    root.Resource(power,10000000).Real=true;
    var g=root.Group(key+"attack",n+" · 就近选敌");
    var near=g.N("filterSet","距离最近的三名敌人",n=>{n.Text="player";n.Status="distance";n.Num=3;n.Element="any";});
    g.Wire(Members(g,"enemies"),near,"input","objects");
    var each=Iterate(g,near,"逐名敌人发射范围攻击");
    BlueprintNode shot=null;
    for(int j=3;j>=0;j--){
      var el=FlaskTypes[j];
      var data=Spell(2,4,el,1.2,0,0,kind:"none",center:"current",icd:"pair") with{
        Rate=[],IcdTag="ElementalBurst"+char.ToUpperInvariant(el[0])+el.Substring(1),IcdGroup="JahodaBurst"
      };
      var hit=ActionHit(g,n+" · "+ActorOps.AuraName(el),data,"burst",RobotWindow,flat:g.Get(power));
      shot=If(g,Same(g,element,j+1),"已转化为"+ActorOps.AuraName(el),hit,shot);
    }
    g.Wire(each,shot,"in","each");

    g=root.Group(key+"convert",n+" · 转化时锁定伤害");
    var amount=g.Op("multiply",g.Query("atk"),TalentBy(g,2,4,"协调器伤害倍率"));
    var bonus=g.Choose(Is(g,RobotSkill("pyro")),g.Const(1.3),g.Const(1),"火元素强化 · 伤害提高 30%");
    var energy=If(g,Is(g,FlaskFour),"四命 · 每枚协调器转化时回能",g.Cmd("skillEnergy",FlaskFour,n,4));
    var hitLoop=If(g,Has(g,RobotWindow),"协调器持续期间",g.Invoke(key+"attack"),StopSample(g,pulses));
    var task=Slot(g,pulses,PulseTask(g,"转化 41 帧后开始攻击",41,140,7,hitLoop));
    g.Data(g.Choose(Is(g,RobotSkill("cryo")),g.Const(126),g.Const(140),"冰元素 · 缩短攻击间隔"),task,"interval");
    ChainParts(g,StopSample(g,scan),g.Write(power,g.Op("multiply",amount,bonus)),energy,task);

    g=root.Cue(key,n+" · 独立检测元素附着",0,false,"helpers","猫型家用互助协调器");
    var area=g.N("skillRange","检测周围五米",a=>{a.Text="circle";a.BoxW=5;});
    BlueprintNode pick=null;
    for(int j=3;j>=0;j--)
      pick=If(g,FlaskSample(g,FlaskTypes[j],area),"吸收"+ActorOps.AuraName(FlaskTypes[j]),Steps(g,g.Set(element,j+1),g.Invoke(key+"convert")),pick);
    var sample=If(g,Has(g,RobotWindow),"等待转化",pick,StopSample(g,scan));
    var checks=Slot(g,scan,PulseTask(g,"未找到元素时重试",6+41*i,46,20,sample));
    g.Data(g.Choose(Is(g,RobotSkill("cryo")),g.Const(42),g.Const(46),"采样周期为攻击间隔的三分之一"),checks,"interval");
    var available=i<2?MoonsignFull(g):g.Op("and",MoonsignFull(g),Is(g,RobotSkill("electro")),"雷元素强化 · 额外一枚");
    If(g,available,"月兆满辉",Steps(g,g.Set(element,0),checks));
  }
}
