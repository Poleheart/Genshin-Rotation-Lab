namespace Rotation;

sealed partial class AtomicActors {
  const string Suffusion="通塞识",Wreaths="通塞识剩余次数",Keen="眼识殊明",
    Swift="由硕实品论应果",Roots="由片叶管窥枯荣",FieldSense="由茎干剖析来缘",
    MineCount="识蕴领域敌人数",MineLinger="识蕴领域余效",MineX="识蕴领域横坐标",MineY="识蕴领域纵坐标",RootsValue="爆发共享精通";
  static BlueprintNode RapidWreath(SkillCanvas g)=>
    g.Op("and",Is(g,Wreaths),Has(g,Suffusion),"通塞识有效且有余量");
  static BlueprintNode WreathLevel(SkillCanvas g,BlueprintNode level)=>
    g.Choose(RapidWreath(g),g.Const(2,"强制二段蓄力"),level,"选择花筥箭");
  static BlueprintNode WreathSkip(SkillCanvas g){
    var accelerated=g.Choose(RapidWreath(g),g.Const(142),g.Const(0),"通塞识加速");
    var reduction=g.Op("add",accelerated,Scale(g,g.Get(Swift),54,"第六命加速"));
    return g.Op("min",reduction,g.Const(175),"至多缩短至立即发射");
  }
  static BlueprintNode ClusterFlight(SkillCanvas g)=>Param(g,"wreath","藏蕴花矢飞行帧","从花筥箭抵达起算，默认 35 帧",35);
  BlueprintNode WreathShot(SkillCanvas g,HitData h,BlueprintNode weak){
    var snap=g.Op("subtract",g.Const(175),WreathSkip(g),"花筥箭发射帧");
    var shot=ActionHit(g,"花筥箭",h,"charge","花筥箭",weak:weak,snapshotFrames:snap);
    var state=g.Cmd("skillStat","元素精通提升",Keen,50,configure:n=>{n.Duration=240;n.Stat="em";});
    var activate=If(g,Is(g,Keen),"解锁固有天赋",state);
    StrikeNodes.Show(shot,"snapshot");
    g.Wire(shot,g.Timer(1,"发射后一帧生效",activate,"independent"),"in","ready");
    var store=Part(g,"skillCaptureStats","主箭抵达时取样");
    var cluster=Spell(0,0,"dendro",1,35,0,center:"primary",kind:"pierce",icd:"cluster");
    var piercing=g.Op("eq",Param(g,"wreath_weakspot","藏蕴花矢命中弱点","0 普通命中，1 藏蕴花矢全部命中弱点，含六命额外一枚"),g.Const(1));
    var flower=ActionHit(g,"藏蕴花矢",cluster,"charge","藏蕴花矢",stored:store,flightFrames:ClusterFlight(g),weak:piercing);
    var repeat=Repeat(g,g.Const(4),flower,"发射四枚藏蕴花矢");
    var last=ActionHit(g,"藏蕴花矢 · 第六命",cluster with{ICD="none",Rate=Enumerable.Repeat(1.5,15).ToList()},
      "charge","额外藏蕴花矢",stored:store,flightFrames:ClusterFlight(g),weak:piercing);
    g.Chain(store,repeat,If(g,Is(g,Swift),"额外一枚藏蕴花矢",last));
    FirstResponse(g,shot,store);
    g.Chain(shot,If(g,RapidWreath(g),"消耗一次通塞识",g.Add(Wreaths,-1)));
    return shot;
  }
  void WreathSetup(J pkg,SkillCanvas root){
    root.Resource(Wreaths,3);root.Resource(Swift,1);root.Resource(Keen,1);
    TraitSwitch(pkg,"a1",Keen,Keen);
    var a4=new SkillCanvas("诸叶辨通");
    var bonus=a4.Op("min",Scale(a4,a4.Query("em"),.0006,"每点元素精通加成"),a4.Const(.6),"上限 60%");
    BlueprintNode AddBonus(string tag,string title)=>a4.Cmd("skillAttackMod",title,title,value:bonus,configure:n=>{n.Stat="dmg%";n.HitTag=tag;});
    a4.Chain(a4.Entry("角色初始化","init"),AddBonus("charge","重击伤害提升"),AddBonus("burst","元素爆发伤害提升"));
    AddTalent(pkg,"a4",a4);
    var c1=new SkillCanvas("由根须断定肇始");
    c1.Chain(c1.Entry("角色初始化","init"),c1.Cmd("skillAttackMod","重击暴击率提高",c1.Doc.Name,.15,configure:n=>{n.Stat="cr";n.HitTag="charge";}));
    AddTalent(pkg,"c1",c1);
    TraitSwitch(pkg,"c2",FieldSense,FieldSense);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"burst");
    var c4=new SkillCanvas(Roots);
    c4.Resource(RootsValue,120);
    var apply=c4.Cmd("skillStat","全队元素精通提升",Roots,value:c4.Get(RootsValue),configure:n=>{
      n.Stat="em";n.Duration=480;n.Hitlag=true;n.Who="team";
    });
    c4.Chain(c4.Entry("施放造生缠藤箭","preBurst"),c4.Set(RootsValue,60),apply);
    var eventNode=Watch(c4,"reaction","队伍触发元素反应");
    var self=c4.Op("eq",Property(c4,eventNode,"id","source"),new AtomicEffects(c4).Actor("id"),"本人触发");
    var burst=c4.N("eventTag","由元素爆发触发",n=>n.HitTag="burst");
    var elements=new[]{"burning","bloom","lunarbloom","quicken","spread"}
      .Select(k=>c4.N("eventKey",StackOptions.Reactions[k],n=>n.Key=k)).Aggregate((a,b)=>c4.Op("or",a,b));
    c4.Chain(eventNode,c4.Test(c4.Op("and",self,burst),"自身爆发"),c4.Test(elements,"指定草元素反应"),c4.Set(RootsValue,120),apply);
    AddTalent(pkg,"c4",c4);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");
    TraitSwitch(pkg,"c6",Swift,Swift);
    MineSkill(pkg);VineBurst(pkg);
  }
  static BlueprintNode DrawParticles(SkillCanvas g,BlueprintNode hit,string element,int minimum,double chance,int cooldown,bool halt=true){
    var random=DrawReal(g,"首个命中抽取额外微粒");
    var count=g.Choose(g.Op("lt",random,g.Const(chance)),g.Const(minimum+1),g.Const(minimum),"微粒数量");
    var particle=g.Cmd("skillParticle","生成"+ActorOps.AuraName(element)+"微粒","战技产球",value:count,configure:n=>{
      n.Element=element;n.ICD=cooldown;n.Hitlag=halt;
    });
    var chain=Steps(g,g.Test(FirstContact(g,hit),"首次命中"),random,particle);
    g.Wire(hit,chain,"in","contact");
    return particle;
  }
  void MineSkill(J pkg){
    var root=new SkillCanvas(Title(1));
    root.Motion(20,new(){["attack"]=20,["aim"]=20,["burst"]=22,["dash"]=23,["jump"]=23,["swap"]=21}).Timing.CooldownDelay=13;
    root.Resource(Wreaths,3);root.Resource(FieldSense,1);
    root.Resource(MineCount,1000);
    root.Resource(MineX,1000000).Real=true;root.Resource(MineY,1000000).Real=true;
    var here=root.Op("or",Is(root,MineCount),Has(root,MineLinger),"领域存在敌人或离场未满六秒");
    var active=root.Op("and",Is(root,FieldSense),here,"二命草元素伤害加成生效");
    var bonus=root.Choose(active,root.Const(.2),root.Const(0));
    root.Chain(root.Entry("初始化二命","init"),Stat(root,FieldSense,"dendro%",bonus));
    root.Observe("二命草伤加成%",Scale(root,bonus,100));
    root.Observe("通塞识可用次数",root.Choose(Has(root,Suffusion),root.Get(Wreaths),root.Const(0)));
    root.Observe(MineCount,root.Get(MineCount));
    var locate=root.Cue("landing","记录施放时主目标位置",0,false,"field","识蕴领域");
    var point=Iterate(locate,Members(locate,"primary"),"锁定识种心雷落点");
    locate.Wire(point,Steps(locate,locate.Write(MineX,Property(locate,point,"x","object")),
      locate.Write(MineY,Property(locate,point,"y","object"))),"in","each");
    var charge=root.Cue("charge","获得通塞识",13,false,"state","通塞识");
    charge.Chain(Status(charge,Suffusion,720),charge.Set(Wreaths,3));
    var g=root.Cue("mine","掷出识种心雷",0,false,"skill","元素战技");
    var h=Spell(1,0,"dendro",6,20,0,snapshot:15,center:"primary",kind:"none") with{Travel=true};
    var strike=ActionHit(g,root.Doc.Name,h,"skill","元素战技");
    DrawParticles(g,strike,"dendro",3,.5,18);
    var zone=Slot(g,"识蕴领域",g.N("skillZone","识蕴领域",n=>{n.Duration=480;n.Area=new(){Anchor="fixed",Scan=1};}));
    Target(g,zone,"undefeated");
    var area=g.N("skillRange","落点周围 6 米",n=>{n.Text="circle";n.BoxW=6;n.Num=0;});
    g.Data(g.Get(MineX),area,"offsetX");g.Data(g.Get(MineY),area,"offsetY");
    g.Wire(area,zone,"area","area");
    g.Wire(zone,g.Add(MineCount,1),"in","enter");
    var last=g.Op("and",Is(g,FieldSense),g.Op("eq",g.Get(MineCount),g.Const(0)));
    g.Wire(zone,Steps(g,g.Add(MineCount,-1),If(g,last,"最后一名敌人离开",Status(g,MineLinger,360))),"in","leave");
    g.Wire(strike,zone,"in","complete");
    Bind(pkg,"skill",root,30,720);
  }
  void VineBurst(J pkg){
    var root=new SkillCanvas(Title(2));
    root.Motion(114,new(){["attack"]=114,["aim"]=114,["skill"]=117,["dash"]=117,["swap"]=115}).Timing.EnergyDelay=7;
    int[] first=[112,117,120,121,126,128],second=[147,153,160,161,171,175];
    foreach(bool follow in new[]{false,true}){
      string track=follow?"又生缠藤箭":"造生缠藤箭";
      for(int i=0;i<6;i++){
        string label=track+" · "+(i+1);
        var g=root.Cue((follow?"second":"first")+i,label,0,false,follow?"secondary":"initial",track);
        var extra=Param(g,"travel","额外飞行帧数","两轮箭矢均在基础飞行时间上增加此帧数");
        var h=Spell(2,follow?1:0,"dendro",1,follow?second[i]:first[i],0,snapshot:follow?first[i]:77,center:"primary",kind:"pierce",icd:"burst");
        var when=g.Op("add",g.Const(follow?first[i]:first[i]-77),extra,follow?"初始箭抵达时取样":"本箭飞行时间");
        ActionHit(g,label,h,"burst",track,snapshotFrames:follow?when:null,flightFrames:follow?null:when);
      }
    }
    Bind(pkg,"burst",root,118,720);
  }
}
