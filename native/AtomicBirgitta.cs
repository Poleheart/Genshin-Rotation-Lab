namespace Rotation;

sealed partial class AtomicActors {
  const string Birgitta="薇尔琪塔",BirgittaGeneration="薇尔琪塔召唤编号",BirgittaA1="雷云中的追加放电",BirgittaA4="元素爆发 · 精通转化",
    BirgittaC1="光流屏障 · 月感电提升",BirgittaC2="惩戒敕谕",BirgittaMark="惩戒敕谕 · 锁定目标",
    BirgittaC4CD="敕谕未至之路",BirgittaC6CD="献予你的明晨";
  const string OpticalShield="光流屏障触发次数";
  static void BirgittaVars(SkillCanvas g){
    g.Resource(OpticalShield,999999);
    g.Resource(BirgittaGeneration,999999);g.Resource(BirgittaA1,1);g.Resource(BirgittaC2,1);g.Resource(BirgittaMark,9999999);
  }
  BlueprintNode LunarDischarge(SkillCanvas g,string title,double rate,double radius,string center,int delay=0){
    var h=Spell(1,2,"electro",radius,delay,0,0,delay,center,"none") with{IgnoreDefense=1};
    return ActionHit(g,title,h,"directlunarcharged","月感电",rate:g.Const(rate,"攻击力倍率"));
  }
  static BlueprintNode PositiveTargetID(SkillCanvas g,BlueprintNode target)=>g.Op("negate",target,null,"敌人对象编号转正数");
  void BirgittaListener(SkillCanvas g){
    BirgittaVars(g);
    // Both moves invoke one grant node, so C2 replaces the existing barrier.
    var baseValue=g.Op("multiply",g.Query("atk"),TalentBy(g,1,0,"护盾攻击力倍率"));
    var amount=g.Op("add",baseValue,TalentBy(g,1,1,"固定吸收量"));
    var give=g.Cmd("skillShield","光流屏障","光流屏障",value:amount,configure:n=>{n.Duration=1200;n.FollowActive=true;n.ShieldElement="electro";});
    g.Chain(g.Entry("创建或刷新光流屏障","change",variable:OpticalShield),give,HaltStatus(g,BirgittaC1,1200));
    var start=g.Entry("召唤或重新部署","change",variable:BirgittaGeneration);
    var loop=g.Group("discharge","薇尔琪塔 · 周期放电");
    var h=casts.Value[id]["skill"].Hits[1];
    var shot=ActionHit(loop,Birgitta+"放电",h,"skill","放电",rate:TalentBy(loop,1,2,"周期放电倍率"),keepCallbacks:true);
    DrawParticles(loop,shot,"electro",0,.66,18);
    var extra=LunarDischarge(loop,"雷云 · 追加放电",.65,4,"primary");
    var cloud=loop.Op("gt",loop.Query("worldStatus","lunarcharged-cloud","月感电雷云剩余帧"),loop.Const(0));
    var delayed=loop.Timer(38,"追加放电",extra,"independent");
    loop.Chain(loop.Test(Has(loop,Birgitta),"仍在场"),shot,If(loop,AllTrue(loop,Is(loop,BirgittaA1),cloud),"存在雷云",delayed));
    var clock=Slot(g,Birgitta,PulseTask(g,"每 119 帧放电",42,119,10,g.Invoke("discharge")));
    g.Chain(start,Status(g,Birgitta,1200),clock);
    g.Observe("薇尔琪塔 · 剩余帧",g.Op("max",g.Const(0),g.Query("status",Birgitta)));
    g.Observe("惩戒敕谕 · 目标",g.Op("max",g.Const(0),g.Op("subtract",g.Get(BirgittaMark),g.Const(1))));
    foreach(var cd in new[]{BirgittaC4CD,BirgittaC6CD})g.Observe(cd+" · 冷却帧",g.Op("max",g.Const(0),g.Query("status",cd)));
  }
  void BirgittaTraits(J pkg){
    TraitSwitch(pkg,"a1",BirgittaA1,BirgittaA1);
    var g=new SkillCanvas(BirgittaA4);
    var live=g.Choose(Has(g,BirgittaA4),Scale(g,new AtomicEffects(g).NonExtraTotal("atk"),.06,"排除转化后取 6% 攻击力"),g.Const(0));
    var self=GiveStat(g,"伊涅芙元素精通","em",live);
    var active=GiveStat(g,"其他场上角色元素精通","em",g.Choose(new AtomicEffects(g).Actor("isActive"),g.Const(0),live),0,"active");
    self.Shared=active.Shared=true;
    g.Chain(g.Entry("突破四","init"),self,active);
    AddTalent(pkg,"a4",g);
    var one=new SkillCanvas(BirgittaC1);
    var amount=one.Choose(Has(one,BirgittaC1),one.Op("min",one.Const(.5),Scale(one,one.Query("atk"),.00025)),one.Const(0));
    BlueprintNode Bonus(string tag)=>one.Cmd("skillReact",ActorOps.Filters[tag],BirgittaC1+tag,value:amount,
      configure:n=>{n.HitTag=tag;n.Who="team";});
    one.Chain(one.Entry("一命","init"),Bonus("lunarcharged"),Bonus("directlunarcharged"));
    AddTalent(pkg,"c1",one);
    var two=new SkillCanvas(BirgittaC2);
    BirgittaVars(two);
    two.Chain(two.Entry("二命","init"),two.Set(BirgittaC2,1));
    var next=Watch(two,"exit","被锁定的敌人退场");
    var key=PositiveTargetID(two,Property(two,next,"id"));
    var locked=AllTrue(two,Is(two,BirgittaMark),two.Op("eq",two.Get(BirgittaMark),key));
    two.Chain(next,two.Test(locked),two.Set(BirgittaMark,0),LunarDischarge(two,BirgittaC2,3,6,"target"));
    AddTalent(pkg,"c2",two);
    var four=new SkillCanvas("触发月感电回能");
    const string energyCount="敕谕未至之路 · 回能次数";
    four.Resource(energyCount,999999);four.Observe(energyCount,four.Get(energyCount));
    var react=Watch(four,"reaction","发生月感电");
    four.Chain(react,four.Test(four.N("eventKey","月感电",n=>n.Key="lunarcharged")),
      four.Test(four.Op("not",InTime(four,BirgittaC4CD)),"每四秒至多触发一次"),HaltStatus(four,BirgittaC4CD,240),
      four.Add(energyCount,1),four.Cmd("skillEnergy","恢复 5 点元素能量",BirgittaC4CD,5));
    AddTalent(pkg,"c4",four);
    const string count="献予你的明晨 · 触发次数";
    var six=new SkillCanvas("月感电额外放电");
    six.Resource(count,999999);six.Observe(count,six.Get(count));
    var ev=Watch(six,"beforeReaction","月感电反应结算前");
    var ready=AllTrue(six,TypeIs(six,"lunarcharged"),Has(six,BirgittaC1),six.Op("not",InTime(six,BirgittaC6CD)));
    six.Chain(ev,six.Test(ready),HaltStatus(six,BirgittaC6CD,210),six.Add(count,1),LunarDischarge(six,"六命 · 追加放电",1.35,3,"owner",10));
    AddTalent(pkg,"c6",six);
  }
  void BirgittaCast(SkillCanvas root,bool burst,CastData p){
    BirgittaVars(root);
    var shield=root.Cue("shield","光流屏障",burst?37:4,true,"status","护盾与持续效果");
    var take=shield.Add(OpticalShield,1);
    if(burst)If(shield,Is(shield,BirgittaC2),"二命 · 爆发获得护盾",take);
    var spawn=root.Cue("spawn","重新部署"+Birgitta,burst?111:68,true,"summon","部署");
    spawn.Add(BirgittaGeneration,1);
    if(burst)root.Chain(root.Entry("元素爆发","begin"),Status(root,Birgitta,0),HaltStatus(root,BirgittaA4,1200));
    var h=p.Hits[0];
    var g=root.Cue("initial",root.Doc.Name,h.At,true,"hits","发射");
    var hit=ActionHit(g,root.Doc.Name,h,burst?"burst":"skill",root.Doc.Name);
    if(!burst)return;
    // Tag before the damage is settled, so a killing blow can trigger
    // the early discharge. The delayed path retains the same target.
    var target=g.N("sampleObject","爆发首次命中的敌人");
    Target(g,target,"current");
    var stamp=PositiveTargetID(g,Property(g,target,"id","object"));
    var still=AllTrue(g,Is(g,BirgittaMark),g.Op("eq",g.Get(BirgittaMark),stamp));
    var expire=Steps(g,g.Test(still,"惩戒敕谕仍在且目标一致"),g.Set(BirgittaMark,0),LunarDischarge(g,BirgittaC2,3,6,"current"));
    var timer=g.Timer(60,"一秒后按被标记敌人的位置放电",expire,"independentCharacter");
    g.Respond(hit,"before",Steps(g,g.Test(AllTrue(g,Is(g,BirgittaC2),FirstContact(g,hit)),"每次爆发只标记首名敌人"),g.Write(BirgittaMark,stamp),timer));
  }
}
