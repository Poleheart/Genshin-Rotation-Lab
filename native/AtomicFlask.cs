namespace Rotation;

sealed partial class AtomicActors {
  static readonly string[] FlaskTypes=["pyro","hydro","electro","cryo"];
  const string Flask="呼噜噜秘藏瓶",FlaskMode="掠影追袭",FlaskAt="掠影追袭 · 起始帧",FlaskDuration="掠影追袭 · 本次持续时长",
    FlaskColor="秘藏瓶元素",FlaskCycle="装填秘藏瓶",FlaskDelay="猫猫球飞行帧",FlaskEnergy="软绒绒猫猫球 · 回能间隔",
    FlaskOne="再来一瓶！",FlaskTwo="律贼的临机应变",FlaskFour="尘沙之上的野莓",FlaskSix="最渺小的幸运",
    FlaskShots="软绒绒猫猫球",RobotBonus="索酬的巧计",RobotGift="蜜莓的嘉赏",RobotWindow="猫型家用互助协调器";
  static void FlaskTraits(J pkg)=>TalentFlags(pkg,("a1",RobotBonus),("a4",RobotGift),("c1",FlaskOne),("c2",FlaskTwo),("c4",FlaskFour),("c6",FlaskSix));

  static BlueprintNode FlaskSample(SkillCanvas g,string el,BlueprintNode range){
    var filter=g.N("filterSet","附近附着"+ActorOps.AuraName(el)+"元素的敌人",n=>{
      n.Text="player";n.Element=el;n.Overlap=true;n.Status="stable";n.Num=1;
    });
    g.Wire(Members(g,"enemies"),filter,"input","objects");g.Wire(range,filter,"area","area");
    return g.Op("gt",NumberOf(g,filter,"符合条件的敌人数"),g.Const(0),"找到"+ActorOps.AuraName(el)+"元素");
  }
  static BlueprintNode FlaskFill(SkillCanvas g){
    var area=g.N("skillRange","秘藏瓶采样区域",n=>{n.Text="circle";n.BoxW=5;});
    BlueprintNode found=null,same=null;
    for(int i=3;i>=0;i--){
      var test=FlaskSample(g,FlaskTypes[i],area);
      var match=g.Op("and",test,Same(g,FlaskColor,i+1));
      same=same==null?match:g.Op("or",same,match);
      found=g.Choose(test,g.Const(i+1),found??g.Const(0),"火、水、雷、冰依次检查");
    }
    var first=Steps(g,g.Write(FlaskColor,found),g.Add(Flask,20));
    var add=If(g,same,"已转化元素仍存在",g.Add(Flask,20),g.Add(Flask,10));
    var fill=If(g,Is(g,FlaskColor),"沿用首次转化结果",add,first);
    var trigger=g.Timer(4,"装满 4 帧后结束",If(g,Has(g,FlaskMode),"未被主动打断",g.Invoke("release")),"independent");
    var full=If(g,Same(g,Flask,100),"装满秘藏瓶",Steps(g,StopSample(g,FlaskCycle),trigger));
    return If(g,g.Op("gt",found,g.Const(0)),"存在可转化的元素",Seq(g,fill,full));
  }
  void FlaskVolley(SkillCanvas root){
    var g=root.Group("projectile","猫猫球 · 命中与弹跳");
    BlueprintNode route=null;
    for(int i=3;i>=0;i--){
      var data=Spell(1,0,FlaskTypes[i],4,0,0,center:"primary",kind:"none");
      var launch=ActionHit(g,FlaskShots+" · "+ActorOps.AuraName(data.Element),data,"skill",FlaskShots,flightFrames:g.Get(FlaskDelay),keepCallbacks:true);
      var ricochet=data with{Center="current",ICD="pair",IcdTag="JahodaCons",IcdGroup="JahodaCons"};
      var extra=ActionHit(g,FlaskShots+" · 弹跳",ricochet,"skill",FlaskOne,flightFrames:g.Op("add",g.Get(FlaskDelay),g.Const(32)));
      var targets=EnemiesIn(g,"八米内的敌人",8,"current");
      var other=g.N("combineSet","排除当前目标",n=>n.Text="except");
      g.Wire(targets,other,"left","objects");g.Wire(Members(g,"current"),other,"right","objects");
      var choose=RandomPick(g,other,"随机转向另一名敌人，没有时弹回原目标",extra,extra);
      var rng=DrawReal(g,"命中时判定一命");
      var bounce=If(g,Is(g,FlaskOne),FlaskOne,Steps(g,rng,If(g,g.Op("ge",rng,g.Const(.5)),"50% 概率弹跳",choose)));
      var energy=If(g,g.Op("not",Has(g,FlaskEnergy)),"每 3.5 秒恢复两点元素能量",
        Steps(g,HaltStatus(g,FlaskEnergy,210),g.Cmd("skillEnergy","猫猫球回能",FlaskShots,2)));
      g.Respond(launch,"contact",Seq(g,energy,bounce));
      route=If(g,Same(g,FlaskColor,i+1),"秘藏瓶 · "+ActorOps.AuraName(data.Element),launch,route);
    }
    g.Wire(g.Add(Flask,-10),route);
  }
  static BlueprintNode FlaskTeam(SkillCanvas g){
    var each=Iterate(g,Members(g,"team"),"逐一检查队伍中的角色");
    var moon=g.Op("gt",Property(g,each,"moonsign","object"),g.Const(0),"提供月兆等级");
    BlueprintNode Gift(string key,double amount){
      var cmd=GiveStat(g,FlaskSix+" · "+key,key,g.Const(amount),1200);
      cmd.Shared=true;g.Wire(Members(g,"current"),cmd,"objects","objects");return cmd;
    }
    g.Wire(each,If(g,moon,"仅提高月兆角色双暴",Steps(g,Gift("cr",.05),Gift("cd",.4))),"in","each");
    return If(g,Is(g,FlaskSix),"六命 · 最渺小的幸运",each);
  }
  void FlaskSkill(SkillCanvas root,BlueprintNode m,CastData p){
    FlagInputs(root,FlaskOne,FlaskSix);
    root.Resource(Flask);root.Resource(FlaskColor,4);root.Resource(FlaskAt,10000000);
    root.Resource(FlaskDuration,364);root.Resource(FlaskDelay,3600);
    var active=Has(root,FlaskMode);
    m.Timing.LiveCancel=true;
    root.Data(root.Choose(active,root.Const(48),root.Const(412),"主动清空时切换收招"),m,"length");
    root.Data(root.Const(0,"退出掠影追袭时开始冷却"),m,"cooldown");
    foreach(var (action,f) in p.Frames){
      if(action=="skill")continue;
      var frames=root.Op("add",root.Get(FlaskDuration),root.Const(f),"实际追袭帧数与收招之和");
      root.Data(frames,m,"after_"+action);
    }
    FlaskVolley(root);
    var release=root.Group("release","退出掠影追袭");
    var h=p.Hits[0];
    var empty=ActionHit(release,"秘藏瓶 · 未装满",h,"skill",Flask);
    var full=ActionHit(release,"秘藏瓶 · 装满",h with{Delay=2,Rate=[..AtomicGrowth.Talent(id,1,1)]},"skill",Flask);
    foreach(var hit in new[]{empty,full}){
      var orbs=release.Cmd("skillParticle","产生四个风元素微粒",Flask,4,configure:n=>{n.Element="anemo";n.ICD=30;});
      FirstResponse(release,hit,orbs);
    }
    var volley=Slot(release,FlaskShots,PulseTask(release,"满辉 · 每 116 帧发射一枚猫猫球",129,116,10,release.Invoke("projectile")));
    var team=If(release,MoonsignFull(release),"满辉 · 保留装填元素",Seq(release,FlaskTeam(release),volley),release.Set(Flask,0));
    var fire=If(release,Same(release,Flask,100),"检查秘藏瓶装填量",Steps(release,full,team),Steps(release,empty,release.Set(Flask,0)));
    var elapsed=release.Op("subtract",release.Clock("frame"),release.Get(FlaskAt),"追袭实际持续帧");
    ChainParts(release,release.Write(FlaskDuration,elapsed),release.Cmd("skillUseCD","退出时进入冷却","skill",930),
      Status(release,FlaskMode,0),StopSample(release,FlaskCycle),fire);

    var g=root.Cue("chase","掠影追袭",0,false,"skill","战技启动");
    var delay=Param(g,"travel","软绒绒猫猫球飞行帧","从发射到命中的帧数，默认 13 帧。一命弹跳另加 32 帧。",13);
    const string contact="突进 · 触及敌人";
    root.Resource(contact,1,0,false,true);
    var path=g.N("skillRange","突进路径（估算）",n=>{n.Text="box";n.BoxW=1.5;n.BoxL=5;});
    var enemies=g.N("filterSet","检查路径与敌人的碰撞",n=>{n.Element="any";n.Text="player";n.Overlap=true;n.Num=1;n.Status="stable";});
    g.Wire(Members(g,"enemies"),enemies,"input","objects");g.Wire(path,enemies,"area","area");
    var miss=Param(g,"miss","突进未触敌","0 检查路径，1 强制未接触并投掷烟雾弹。");
    var touching=AllTrue(g,g.Op("gt",NumberOf(g,enemies,"可接触敌人数"),g.Const(0)),g.Op("not",g.Op("eq",miss,g.Const(1))));
    var mark=g.Write(contact,g.Choose(touching,g.Const(1),g.Const(0)));
    var advance=ForwardTravel(g);
    var smoke=ActionHit(g,"烟雾弹",h with{Y=0,Rate=[..h.Rate.Select(x=>x*5/6)]},"skill","烟雾弹");
    FirstResponse(g,smoke,g.Cmd("skillParticle","烟雾弹命中产球（估算）","烟雾弹",4,configure:n=>{n.Element="anemo";n.ICD=30;}));
    var drop=Steps(g,g.Set(FlaskDuration,30),g.Cmd("skillUseCD","未触敌时开始冷却","skill",900),smoke);
    var clock=Slot(g,FlaskCycle,PulseTask(g,"突进结束后每半秒装填一次",7,30,11,FlaskFill(g),true));
    var timeout=g.Timer(334,"达到最大追袭时长",If(g,Has(g,FlaskMode),"追袭尚未结束",g.Invoke("release")),"independent");
    var enter=Steps(g,Status(g,FlaskMode,335),timeout,clock);
    var finish=ChainParts(g,mark,advance,If(g,Is(g,contact),"触敌追袭，否则投掷烟雾弹",enter,drop));
    var dash=g.Timer(30,"突进结束",finish,"independent");
    var open=Seq(g,StopSample(g,FlaskShots),Steps(g,g.Set(Flask,0),g.Set(FlaskColor,0),g.Write(FlaskDelay,delay),
      g.Write(FlaskAt,g.Clock("frame")),g.Set(FlaskDuration,364),dash));
    var end=g.Timer(1,"再次施放后下一帧清空",Steps(g,g.Invoke("release"),g.Set(FlaskDuration,0)),"independent");
    If(g,Has(g,FlaskMode),"再次施放时主动清空",end,open);
  }
}
