namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode ForwardTravel(SkillCanvas g,bool requireOwner=false,int maxCM=500,string prefix=""){
    var step=Param(g,"rush_cm","突进基础位移（厘米）",prefix+"试验参数。留空或 0 保持位置，1 至 "+maxCM+" 沿朝向位移，受移动速度影响。");
    var distance=g.Op("divide",g.Op("min",step,g.Const(maxCM)),g.Const(100),"厘米转米");
    var move=g.N("skillTravel","突进结束时移动至落点");Target(g,move,"active");
    foreach(string axis in new[]{"x","y"}){
      var unit=new AtomicEffects(g).ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]);
      g.Data(g.Op("multiply",distance,unit),move,axis);
    }
    var specified=g.Op("gt",step,g.Const(0));
    return If(g,requireOwner?AllTrue(g,HasFront(g),specified):specified,"指定突进位移",move);
  }
  static void SkillSlide(SkillCanvas root,int frame,int cmDefault,string placed){
    var g=root.Cue("slide","战技移步",frame,true,"slide","战技移步");
    root.Doc.Tracks.Single(t=>t.Id=="slide").Kind="worldCue";
    var cm=Param(g,"slide_cm","移步基础距离（厘米）","默认按估算值 "+cmDefault+" 厘米移步，受移动速度影响。填 0 原地施放，最多 1000 厘米。",cmDefault);
    var dir=Param(g,"slide_dir","移步方向","相对施放时的朝向，默认后退。"+placed+"留在施放起点。");
    dir.MenuId=MenuCatalog.SlideDirection;
    var distance=g.Op("divide",g.Op("min",cm,g.Const(1000)),g.Const(100),"厘米转米");
    var stats=new AtomicEffects(g);
    var dx=stats.ActiveStat("dx","朝向 X");var dy=stats.ActiveStat("dy","朝向 Y");
    var forward=g.Op("eq",dir,g.Const(1));
    var left=g.Op("eq",dir,g.Const(2));var right=g.Op("eq",dir,g.Const(3));
    BlueprintNode Component(BlueprintNode along,BlueprintNode side)=>g.Op("multiply",distance,
      g.Choose(left,side,g.Choose(right,g.Op("negate",side),g.Choose(forward,along,g.Op("negate",along)))));
    var move=g.N("skillTravel","按指定方向移步");Target(g,move,"active");
    g.Data(Component(dx,g.Op("negate",dy)),move,"x");g.Data(Component(dy,dx),move,"y");
    If(g,AllTrue(g,HasFront(g),g.Op("gt",cm,g.Const(0))),"移步距离大于零",move);
  }
  static void BowRetreat(SkillCanvas root,int frame,bool heldOnly=false){
    // QueueRetreat reserves its place at cast start. Use the same battle
    // clock so a previously launched orbit sees the new pose on this frame.
    var retreat=root.Cue("retreat","战技后退",frame,true,"retreat","战技后退");
    root.Doc.Tracks.Single(t=>t.Id=="retreat").Kind="worldCue";
    var step=Param(retreat,"retreat_cm","后退基础距离（厘米）",(heldOnly?"仅长按战技生效。":"")+"试验值。0 保持位置，1 至 500 沿朝向后退，受移动速度影响。");
    var distance=retreat.Op("divide",retreat.Op("min",step,retreat.Const(500)),retreat.Const(-100),"反向厘米转米");
    var move=retreat.N("skillTravel","后退至落点");Target(retreat,move,"active");
    foreach(string axis in new[]{"x","y"}){
      var unit=new AtomicEffects(retreat).ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]);
      retreat.Data(retreat.Op("multiply",distance,unit),move,axis);
    }
    var requested=retreat.Op("gt",step,retreat.Const(0));
    If(retreat,heldOnly?AllTrue(retreat,HeldCast(retreat),requested):requested,"指定后退距离",move);
  }
  // Capture before the retreat. Registration is delayed until the first
  // hit, so swapping or recasting never moves a previous cast's object.
  static void StationaryCast(SkillCanvas root,string name,double radius,int first,int duration,int holdExtra=0){
    var g=root.Cue("site","记录"+name+"施放位置",0,false,"placement","定点对象");
    var anchor=name+" · 施放点";CastAnchor(root,anchor);
    var front=new AtomicEffects(g);
    var record=StoreCastPoint(g,anchor,front.ActiveStat("x","场上角色横坐标"),front.ActiveStat("y","场上角色纵坐标"));
    var host=Slot(g,name,g.N("skillHost",name,n=>{
      n.Text="replace";n.Duration=duration;n.SpawnWorld=true;n.ParallelCycle=true;n.SpawnSearchRadius=radius;
    }));
    g.Data(CastPoint(g,anchor,"X"),host,"offsetX");g.Data(CastPoint(g,anchor,"Y"),host,"offsetY");
    var place=g.Timer(first,"首次命中帧登记范围",host,"independent");
    if(holdExtra!=0)g.Data(g.Choose(HeldCast(g),g.Const(first+holdExtra),g.Const(first)),place,"delay");
    Seq(g,record,place,"先保存位置再登记对象");
  }
  const string DuskState="瞑弦矢",DuskContact="贯穿第二名敌人",Solar="黑鸢的密喻",SolarEnergy="蓄力时记录的能量",
    Sand="砂王的赐礼",SandCount="强化贯影箭剩余支数",SandPulse="贯影箭首次命中",SandCrit="封龛谒灵歌",
    SandReturn="巡日塔门书",SandCD="返能触发间隔",SandBonus="耗能提升雷伤",SandSkill="战技回能提升雷伤",SandBurst="爆发提升雷伤";
  static BlueprintNode DuskReserve(SkillCanvas g)=>
    g.Choose(Is(g,Solar),g.Op("min",g.Const(20),g.Query("energy"),"最多二十点元素能量"),g.Const(0),"本次可用于蓄力的能量");
  static BlueprintNode DuskSkip(SkillCanvas g,BlueprintNode available,int mark){
    var seconds=Scale(g,available,.285,"缩短秒数");
    var frames=g.Op("floor",Scale(g,seconds,60,"缩短帧数"),null,"舍去不足一帧");
    return g.Op("min",frames,g.Const(mark-16,"最多扣至十六帧"),"实际缩短帧数");
  }
  static BlueprintNode PierceTwice(SkillCanvas g,BlueprintNode launch){
    var hit=Part(g,"skillHitRead","穿透命中序号");g.Wire(launch,hit,"ref","hit");
    var twice=g.N("eq","恰好第二名敌人");g.Wire(hit,twice,"a","ordinal");g.Data(g.Const(2),twice,"b");
    return If(g,twice,"贯穿第二名敌人",g.Add(DuskContact,1));
  }
  BlueprintNode DuskNormal(SkillCanvas g,BlueprintNode normal,string title,HitData h){
    var coef=Ratio(g,2,0,"瞑弦矢 · 元素精通倍率");g.Data(g.Query("rankBurst"),coef,"level");
    var extra=g.Op("multiply",coef,g.Query("em"),"额外基础伤害");
    var hit=ActionHit(g,"瞑弦矢 · "+title,h with{ICD="burst",Element="electro",Y=0,Center="owner",Length=15},"charge","瞑弦矢",flat:extra);
    g.Wire(hit,PierceTwice(g,hit),"in","contact");
    return If(g,Has(g,DuskState),"普攻转为瞑弦矢",hit,normal);
  }
  BlueprintNode DuskArrow(SkillCanvas g,HitData h,BlueprintNode weak,int level){
    var stored=g.Get(SolarEnergy);
    BlueprintNode em=null;
    if(level==2){
      var extra=g.Choose(Is(g,SandCount),g.Const(7,"强化倍率"),g.Const(0),"砂王的赐礼");
      var baseRate=g.Op("add",Ratio(g,0,0,"贯影箭元素精通倍率"),extra);
      em=g.Op("multiply",baseRate,g.Query("em"),"贯影箭附加基础伤害");
    }
    var title=level switch{0=>"瞄准射击",1=>"满蓄力瞄准射击",_=>"贯影箭"};
    // The ordinary probe has weakspot=0. Only a weak-point hit halts the target.
    if(level==2)h=h with{Halt=7.2};
    var hit=ActionHit(g,title,h,"charge",title,weak:weak,flat:em);
    BlueprintNode LaunchAfter(BlueprintNode due){
      var timer=g.Timer(h.At,"蓄力结束时发射",due,"independentCharacter");
      if(level>0)g.Data(g.Op("subtract",g.Const(h.At),DuskSkip(g,stored,h.At),"实际蓄力帧"),timer,"delay");
      return timer;
    }
    if(level==0)return LaunchAfter(hit);
    var drain=g.Cmd("skillEnergy","消耗元素能量",Solar,value:Scale(g,stored,level==1?-.5:-1,"实际扣除"));
    var spend=If(g,g.Op("gt",stored,g.Const(0)),"本次蓄力实际消耗元素能量",Steps(g,drain,HaltStatus(g,SandBonus,600)));
    if(level==1){g.Chain(hit,spend);return LaunchAfter(hit);}
    // The two levels use different snapshot order. At level two the energy
    // debit precedes the request, even when another arrow is in flight.
    var task=LaunchAfter(Seq(g,spend,hit,"扣能后发射贯影箭"));
    var crit=g.Cmd("skillHitStat","仅提升本次贯影箭暴击率",value:Scale(g,g.Get(SandCrit),.15),configure:n=>n.Stat="cr");
    g.Wire(hit,crit,"in","before");
    StrikeNodes.Show(hit,"payload");g.Data(stored,hit,"payload");
    var request=Part(g,"skillAttackRead","取回本次蓄力能量");g.Wire(hit,request,"ref","attack");
    var refund=g.Cmd("skillEnergy","返还本次消耗的能量",SandReturn);
    g.Wire(request,refund,"value","payload");
    var paid=g.N("gt","只返还本次实际消耗的元素能量");g.Wire(request,paid,"a","payload");g.Data(g.Const(0),paid,"b");
    var gate=AllTrue(g,paid,Is(g,SandReturn),Is(g,Solar),g.Op("not",Has(g,SandCD)));
    var first=Steps(g,g.Add(SandPulse,1),g.Test(gate,"六命就绪"),HaltStatus(g,SandCD,900),refund);
    var callback=If(g,FirstContact(g,hit),"贯影箭首次命中",first);
    g.Wire(hit,Seq(g,callback,PierceTwice(g,hit),"首次命中与贯穿"),"in","contact");
    return task;
  }
  void DuskBuild(J pkg,SkillCanvas root){
    root.Resource(Solar,1);root.Resource(SolarEnergy,20).Real=true;
    root.Resource(SandCount,4);root.Resource(SandPulse,99999);root.Resource(DuskContact,99999);
    root.Resource(SandCrit,1);root.Resource(SandReturn,1);
    root.Observe("热砂炫影剩余支数",root.Get(SandCount));
    root.Observe("巡日塔门书冷却",root.Query("status",SandCD));
    root.Chain(root.Entry("蓄力开始时","begin"),root.Write(SolarEnergy,DuskReserve(root)));
    TraitSwitch(pkg,"a1",Solar,Solar);
    var a4=new SkillCanvas(Sand);
    a4.Resource(SandCount,4);a4.Resource(SandPulse,99999);
    a4.Chain(a4.Entry("角色初始化","init"),a4.Set(SandCount,4));
    var lapse=a4.Timer(301,"五秒窗口含到期帧，下一帧解除",a4.Set(SandCount,0),"independentCharacter");
    var renew=a4.Timer(900,"十五秒后重新获得四支强化箭",a4.Set(SandCount,4),"independentCharacter");
    var start=If(a4,a4.Op("eq",a4.Get(SandCount),a4.Const(4)),"第一支强化箭",Steps(a4,lapse,renew));
    a4.Chain(a4.Entry("贯影箭命中","change",variable:SandPulse),a4.Test(Is(a4,SandCount),"强化中"),
      Seq(a4,start,a4.Add(SandCount,-1),"计时与消耗次数"));
    AddTalent(pkg,"a4",a4);
    TraitSwitch(pkg,"c1",SandCrit,SandCrit);
    var c2=new SkillCanvas("寂秘纸草经");
    BlueprintNode Check(string name)=>c2.Query("hasStatus",name,name);
    var count=c2.Op("add",c2.Op("add",Check(SandBonus),Check(SandSkill)),Check(SandBurst));
    var stacks=c2.Op("min",count,c2.Const(2),"上限两层");
    var bonus=c2.Cmd("skillStat","雷元素伤害加成","二命雷伤",value:Scale(c2,stacks,.15),configure:n=>n.Stat="electro%");
    c2.Observe("寂秘纸草经层数",stacks);
    c2.Chain(c2.Entry("角色初始化","init"),bonus);
    AddTalent(pkg,"c2",c2);
    var c4=new SkillCanvas("真念鸵羽集");
    c4.Resource(DuskContact,99999);
    var gain=c4.Cmd("skillStat","全队元素精通提升","穿透精通",80,configure:n=>{n.Stat="em";n.Duration=600;n.Hitlag=true;n.Who="team";});
    c4.Chain(c4.Entry("命中第二名敌人","change",variable:DuskContact),gain);
    AddTalent(pkg,"c4",c4);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"burst");
    TraitSwitch(pkg,"c6",SandReturn,SandReturn);
    DuskSpells(pkg);
  }
  void DuskSpells(J pkg){
    var root=new SkillCanvas(Title(1));
    root.Motion(25,new(){["attack"]=28,["skill"]=32,["burst"]=28,["dash"]=27,["jump"]=27,["walk"]=25,["swap"]=30}).Timing.CooldownDelay=10;
    var g=root.Cue("cast","释放战技",0,false,"skill","元素战技");
    var shot=ActionHit(g,root.Doc.Name,Spell(1,0,"electro",4.5,13,0,kind:"none"),"skill","元素战技");
    var particles=g.Cmd("skillParticle","生成两枚雷元素微粒","战技产球",2,configure:n=>{n.Element="electro";n.ICD=30;n.Hitlag=true;});
    g.Wire(shot,particles,"in","contact");
    // A seed can trigger Hyperbloom without the enemy hit itself reacting.
    var react=Watch(root,"reaction","元素战技引发反应");
    var wanted=new[]{"overload","electrocharged","lunarcharged","superconduct","stellarconduct","swirl","hyperbloom","quicken","aggravate"}
      .Select(k=>root.N("eventKey",StackOptions.Reactions[k],n=>n.Key=k)).Aggregate((a,b)=>root.Op("or",a,b));
    const string used="本次战技已返能";
    var valid=AllTrue(root,OwnSource(root,react),TypeIs(root,"skill"),wanted,root.Op("not",Has(root,used)));
    root.Chain(react,root.Test(valid,"本次战技首次引发指定反应"),Status(root,used,1),
      root.Cmd("skillEnergy","恢复元素能量","战技反应",12),HaltStatus(root,SandSkill,600));
    BowRetreat(root,14);
    Bind(pkg,"skill",root,38,480);
    var q=new SkillCanvas(Title(2));q.Motion(50,[]).Timing.EnergyDelay=7;
    q.Chain(q.Entry("施放元素爆发","begin"),HaltStatus(q,DuskState,480),HaltStatus(q,SandBurst,600));
    q.Chain(q.Entry("退场后恢复普通攻击","swap"),Status(q,DuskState,0));
    Bind(pkg,"burst",q,50,900);
  }
}
