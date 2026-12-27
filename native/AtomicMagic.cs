namespace Rotation;

sealed partial class AtomicEffects {
  internal void PyroOvation(){
    var team=g.N("objects","全队",n=>n.Text="team");
    var count=Summarize(ElementMembers(team,"pyro","队员"),"count","","","火元素角色人数");
    var plus=Op("multiply",count,Percent(20,"每名火元素角色提供"),"按队伍人数提高");
    var bonus=Op("min",Op("add",Percent(40,"基础部分"),plus,"基础与队伍增伤之和"),Percent(100,"上限"),"对火元素附着目标的伤害加成");
    Define(ModSignature.Attack,"dmg%",AsPercent(bonus),Aura("pyro"),true);
  }
}
sealed partial class AtomicActors {
  const string Props="隐具余数",HatOne="怪笑猫猫帽甲",HatTwo="怪笑猫猫帽乙",HatA1="惊险演出",HatC1="空取奇思的手艺",HatC4="熟稔习练的筹谋",
    HatC6="违心的笑",HatMore="额外怪笑猫猫帽间隔",ThornCD="灵息之刺间隔",Parade="怪笑帽帽猫",Paid="隐具魔术箭损耗生命",
    Boost="集意专注",FireStacks="战技消耗余数";
  static void HatInputs(SkillCanvas root){
    root.Resource(Props,5);root.Resource(HatA1,1);root.Resource(HatC1,1);
    root.Resource(HatC4,1);root.Resource(HatC6,1);
  }
  void MagicBuild(J pkg,SkillCanvas root){
    HatInputs(root);root.Resource(Paid,1,0,false);
    root.Wire(ReadHat(root,HatOne),root.N("skillReadout","猫猫帽甲耐久"),"value","hp");
    root.Wire(ReadHat(root,HatTwo),root.N("skillReadout","猫猫帽乙耐久"),"value","hp");
    root.Observe(Props,root.Get(Props));
    TraitSwitch(pkg,"a1",HatA1,HatA1);
    TraitSwitch(pkg,"c1",HatC1,HatC1);
    var c2=new SkillCanvas("巧言贴耳的诱引");
    c2.Resource(Boost,3);
    var initial=c2.Op("max",c2.Const(0),c2.Query("startArg","c2_stacks","二命初始层数"));
    var p=new AtomicEffects(c2);
    var cycle=c2.N("skillCycle","每两秒获得一层",n=>{n.Text="replace";n.Delay=120;n.Num=120;n.Max=3;n.Duration=0;});
    Target(c2,cycle,"self","clock");
    c2.Chain(c2.Entry("初始化集意专注","init"),c2.Test(p.Actor("isActive"),"前台开局"),c2.Write(Boost,c2.Op("min",c2.Const(3),initial)),cycle);
    c2.Wire(p.Own("swapIn"),cycle);
    c2.Wire(cycle,c2.Add(Boost,1),"in","pulse");
    var stop=c2.N("skillStopCycle","退至后台停止叠层");
    c2.Wire(cycle,stop,"slot","ref");
    c2.Chain(p.Own("swapOut"),c2.Set(Boost,0),stop);
    c2.Chain(c2.Entry("层数变化","change",variable:Boost),
      Stat(c2,"集意专注 · 暴击伤害","cd",Scale(c2,c2.Get(Boost),.2,"每层提高 20%")));
    AddTalent(pkg,"c2",c2);
    TraitSwitch(pkg,"c4",HatC4,HatC4);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"burst");
    TraitSwitch(pkg,"c6",HatC6,HatC6);
    HatSkill(pkg);HatBurst(pkg);
  }
  static BlueprintNode HatContact(SkillCanvas g,BlueprintNode launch,BlueprintNode later=null){
    var lower=g.Cmd("skillResist","目标火元素抗性降低",HatC4,-.2,configure:n=>{n.Duration=360;n.Hitlag=true;n.Element="pyro";});
    Target(g,lower,"target");
    var apply=If(g,Is(g,HatC4),"四命生效",lower);
    g.Wire(launch,later==null?apply:Seq(g,later,apply,"判定回能与减抗"),"in","contact");
    return launch;
  }
  BlueprintNode HatRatio(SkillCanvas g){
    var talent=Ratio(g,0,0,"礼花术弹倍率");
    g.Data(g.Query("rankAttack"),talent,"level");
    return talent;
  }
  BlueprintNode PropArrow(SkillCanvas g,StepData p,BlueprintNode weak){
    var extra=Spell(0,0,"pyro",1,10,0,kind:"none",center:"primary",icd:"lyneyHat");
    var reprised=ActionHit(g,"礼花术弹 · 重奏",extra,"charge","重奏",coefficient:g.Const(.8,"重奏倍率"),
      flightFrames:Param(g,"c6_travel","重奏飞行帧","第六命额外发射的礼花术弹，默认 10 帧",10));
    var first=If(g,Is(g,HatC6),"第六命追加礼花术弹",HatContact(g,reprised));
    var arrow=ActionHit(g,"隐具魔术箭",p.Hits[0],"charge","隐具魔术箭",weak:weak);
    HatContact(g,arrow);
    var ratio=new AtomicEffects(g).Actor("hpRatio");
    var pay=g.Op("ge",ratio,g.Const(.6000001,"最低生命值与舍入余量"),"当前生命值高于 60%");
    var portion=g.Op("min",g.Const(.2,"每箭至多损耗"),g.Op("subtract",ratio,g.Const(.6)),"保留 60% 生命值");
    var loss=g.Cmd("skillDrain","损耗自身生命值",Props,value:g.Op("multiply",g.Query("hp"),portion,"本次实际损耗"),configure:n=>n.Who="self");
    var flight=Param(g,"travel","飞行帧数","从攻击发出到命中的飞行帧数",10);
    var arrive=g.Group("arrive","主箭到达 · 生成怪笑猫猫帽和灵息之刺");
    HatSpawn(g,false);
    var extraCat=arrive.Op("and",Is(arrive,HatC1),arrive.Op("not",Has(arrive,HatMore)),"一命且间隔已过");
    var start=If(arrive,extraCat,"一命额外获得一层余数并召唤一顶怪笑猫猫帽",
      Steps(arrive,arrive.Add(Props,1),HaltStatus(arrive,HatMore,900),arrive.Invoke("hat")));
    var spirit=ActionHit(arrive,"灵息之刺",p.Hits[1],"charge","灵息之刺");
    HatContact(arrive,spirit);
    Seq(arrive,start,Steps(arrive,arrive.Invoke("hat"),arrive.Test(arrive.Op("not",Has(arrive,ThornCD)),"灵息之刺间隔已过"),
      HaltStatus(arrive,ThornCD,360),spirit));
    // Choose a continuation at release. Two arrows can be in flight and
    // arrive out of order. Paid is only a synchronous input to creation.
    BlueprintNode Arrive(int paid){
      BlueprintNode Call()=>Steps(g,g.Set(Paid,paid),g.Invoke("arrive"));
      var wait=g.Timer(10,paid>0?"扣血箭抵达":"未扣血箭抵达",Call(),"independentCharacter");
      g.Data(flight,wait,"delay");
      return If(g,g.Op("gt",flight,g.Const(0)),"需要飞行",wait,Call());
    }
    var drain=If(g,pay,"判定隐具余数",Steps(g,loss,g.Add(Props,1),Arrive(1)),Arrive(0));
    return g.Timer(p.Hits[0].At,"二段蓄力完成",Seq(g,first,Steps(g,arrow,drain)),"independentCharacter");
  }
}
