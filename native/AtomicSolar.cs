namespace Rotation;

sealed partial class AtomicActors {
  const string SolarHost="阳华",SolarCD="刹那之花 · 触发间隔",SolarInitial="阳华 · 落地",
    SolarOne="伊甸之花",SolarTwo="显生之宙",SolarFour="神性之陨",SolarSix="无垢之土",
    SolarStacks="生灭计数",SolarSaved="爆发 · 消耗的生灭计数";

  // A later switch or a second deployment must not move an existing
  // attack. The object slot supplies both the saved panel and world center.
  static BlueprintNode ObjectPosition(SkillCanvas g,BlueprintNode body,string axis,string name){
    var n=g.N("add",name+" · "+(axis=="x"?"横坐标":"纵坐标"));
    g.Wire(body,n,"a",axis);g.Data(g.Const(0),n,"b");return n;
  }
  static BlueprintNode SolarTargets(SkillCanvas g,string set)=>NearbyMembers(g,SolarHost,10,set);
  static BlueprintNode NearbyMembers(SkillCanvas g,string slot,double radius,string set){
    var body=ReadHat(g,slot);
    var area=g.N("skillRange",slot+"范围",n=>{n.Text="circle";n.BoxW=radius;});
    g.Data(ObjectPosition(g,body,"x",slot),area,"offsetX");g.Data(ObjectPosition(g,body,"y",slot),area,"offsetY");
    var near=g.N("filterSet",slot+"范围内的对象",n=>{n.Text="fixed";n.Status="stable";n.Element="any";});
    g.Wire(Members(g,set),near,"input","objects");g.Wire(area,near,"area","area");
    return near;
  }
  static BlueprintNode SolarAlive(SkillCanvas g)=>g.Op("not",HatFlag(g,ReadHat(g,SolarHost),"alive","阳华不在场"));
  static void SolarVars(SkillCanvas g){
    FlagInputs(g,SolarOne,SolarTwo,SilverNext,SolarFour,SolarSix);g.Resource(SolarStacks,4);
  }
  void SolarTalents(J pkg){
    TalentFlags(pkg,("c1",SolarOne),("c2",SolarTwo),("c4",SolarFour),("c6",SolarSix));
    var g=new SkillCanvas("创生法 · 刹那之花");
    SolarVars(g);AlchemyTraits(g);AlchemyCounters(g);
    var hit=Watch(g,"damage","受到伤害的敌人位于阳华范围内");
    var initial=AllTrue(g,OwnSource(g,hit),TypeIs(g,"skill"),Has(g,SolarInitial));
    var valid=AllTrue(g,IsotomaTarget(g),g.Op("not",Has(g,SolarCD)),g.Op("not",initial),
      g.Op("gt",ReadField(g,hit,"amount","实际伤害"),g.Const(0)));
    var panel=Slot(g,SolarArchive,g.N("skillLoadPanel","读取阳华施放面板"));
    var h=Spell(1,0,"geo",3.4,1,50,center:"target",icd:"pair") with{Scaling="def",IcdTag="ElementalArt",IcdGroup="Default"};
    var extra=g.Choose(AllTrue(g,HasAsc(g,1),AnySilver(g)),Scale(g,g.Query("def"),2.4),g.Const(0),"白垩色的威压 · 一枚或两枚均提升 240%");
    var strike=ActionHit(g,"刹那之花",h,"skill","刹那之花",stored:panel,flat:extra,rate:TalentBy(g,1,0,"刹那之花倍率"),keepCallbacks:true);
    DrawParticles(g,strike,"geo",0,.67,60,false);
    g.Respond(strike,"contact",AlchemyContact(g));
    var energy=If(g,Is(g,SolarOne),"一命返能",g.Cmd("skillEnergy","恢复元素能量",SolarOne,1.2));
    var stacks=g.Choose(Has(g,SolarTwo),g.Op("min",g.Const(4),g.Op("add",g.Get(SolarStacks),g.Const(1))),g.Const(1));
    var add=If(g,Is(g,SolarTwo),"二命积累生灭计数",Steps(g,g.Write(SolarStacks,stacks),HaltStatus(g,SolarTwo,1800),g.Invoke("blossoms")));
    g.Chain(hit,g.Test(valid,"范围、间隔及伤害来源"),panel,Status(g,SolarCD,120),strike,Seq(g,energy,add));
    AddTalent(pkg,"innate",g);

    var a1=new SkillCanvas("白垩色的威压");
    var before=Watch(a1,"beforeHit","结算刹那之花");
    var low=AllTrue(a1,OwnSource(a1,before),TypeIs(a1,"skill"),a1.Op("not",Has(a1,SolarInitial)),
      Property(a1,before,"healthPool","target"),a1.Op("lt",Property(a1,before,"hpRatio","target"),a1.Const(.5)));
    a1.Chain(before,a1.Test(low,"目标生命值低于一半"),a1.Cmd("skillHitStat","刹那之花伤害提高",fallback:.25,configure:n=>n.Stat="dmg%"));
    AddTalent(pkg,"a1",a1);
  }
  void SolarSkill(SkillCanvas g,CastData p){
    FlagInputs(g,SolarFour,SolarSix,SolarOne,SilverNext);
    var defense=If(g,AllTrue(g,Is(g,SolarOne),AstralWitch(g)),"一命 · 魔导角色",GiveStat(g,"伊甸之花 · 防御力","def%",g.Const(.5),1200));
    var window=If(g,TwoWitches(g),"魔导秘仪 · 开启瑰银炼成",Status(g,SilverWindow,1200));
    var snap=Part(g,"skillCaptureStats","施放时记录阳华面板");
    var first=ActionHit(g,"创生法 · 拟造阳华",p.Hits[0],"skill","阳华",stored:snap,keepCallbacks:true);
    g.Respond(first,"contact",AlchemyContact(g));
    var host=Slot(g,SolarHost,g.N("skillHost","放置阳华",n=>{n.Duration=1800;n.SpawnY=3;n.Text="replace";}));
    var rock=Slot(g,SolarHost,g.N("skillConstruct","登记阳华",n=>{n.Text="albedo";n.Shared=true;n.RefreshAll=true;n.Max=1;}));
    var archive=Slot(g,SolarArchive,g.N("skillHost","保留施放面板",n=>{n.Duration=1800;n.Text="replace";}));
    var bless=If(g,TwoWitches(g),"魔导秘仪 · 创造阳华",HaltStatus(g,SolarBless,1200));
    var save=Slot(g,SolarArchive,g.N("skillStorePanel","留存施放面板"));g.Wire(snap,save,"stored","stored");
    var plunge=ActiveOnly(g,g.Cmd("skillAttackMod","下落攻击伤害提高",SolarFour,.3,configure:n=>{n.Stat="dmg%";n.HitTag="plunge";n.Duration=60;n.Hitlag=true;}));
    var all=ActiveBuff(g,SolarSix,"dmg%",g.Const(.17),60);all.Hitlag=false;
    var shield=g.Op("gt",new AtomicEffects(g).Actor("crystalLeft"),g.Const(0),"受结晶护盾保护");
    var member=g.Test(g.Op("gt",NumberOf(g,SolarTargets(g,"active"),"范围内角色数"),g.Const(0)),"前台处于阳华内");
    var apply=Seq(g,If(g,Is(g,SolarFour),"四命提高下落攻击伤害",plunge),If(g,AllTrue(g,Is(g,SolarSix),shield),"六命提高伤害",all));
    var pulse=PulseTask(g,"每 18 帧检查一次",18,18,99,Steps(g,member,apply));g.Wire(host,pulse,"host","ref");
    g.Wire(host,Seq(g,bless,Steps(g,rock,archive,save,Status(g,SolarCD,0),If(g,g.Op("or",Is(g,SolarFour),Is(g,SolarSix)),"启用范围增益",pulse))),"in","created");
    g.Wire(g.Entry("拟造阳华","begin"),ChainParts(g,defense,window,Steps(g,snap,Status(g,SolarInitial,26),first,g.Timer(25,"上次阳华替换时点",host,"independent"))));
  }
  void SolarBurst(SkillCanvas g,CastData p){
    SolarVars(g);
    g.Resource(SolarSaved,4,0,false,true);
    const string index="下一朵生灭之花";
    g.Resource(index,7,0,false,true);
    BlueprintNode Bonus()=>g.Op("multiply",Scale(g,g.Query("def"),.3,"每层转化防御力的 30%"),g.Get(SolarSaved),"生灭计数附加值");
    var use=g.Write(SolarSaved,g.Choose(Has(g,SolarTwo),g.Get(SolarStacks),g.Const(0),"记录施放时层数"));
    var hit=ActionHit(g,"诞生式 · 大地之潮",p.Hits[0],"burst","大地之潮",flat:Bonus());
    var panel=Slot(g,SolarArchive,g.N("skillLoadPanel","读取放置阳华时的面板"));
    var order=CaptureOrder(g,SolarTargets(g,"enemies"),"领域内敌人随机排列",true);
    var disk=g.N("draw","空余花朵在阳华周围选择落点",n=>{n.Text="combatDisk";n.BoxW=.5;n.BoxL=9.5;});
    var host=ReadHat(g,SolarHost);
    BlueprintNode Bloom(bool scatter){
      var h=Spell(2,0,"geo",3,70,30,center:scatter?"fixed":"current",icd:"pair") with{IcdTag="ElementalBurst",IcdGroup="Default"};
      BlueprintNode Axis(string key){
        var sum=g.N("add","生灭之花 · "+key);g.Data(ObjectPosition(g,host,key,SolarHost),sum,"a");
        g.Wire(disk,sum,"b",key=="x"?"value":"y");return sum;
      }
      var delay=g.Op("add",g.Const(70),Scale(g,g.Get(index),5),"相邻两朵相隔 5 帧");
      return ActionHit(g,"生灭之花",h,"burst","生灭之花",stored:panel,flat:g.Op("add",Bonus(),SilverBonus(g)),flightFrames:delay,
        offsetX:scatter?Axis("x"):null,offsetY:scatter?Axis("y"):null);
    }
    var each=Iterate(g,order,"依次选取目标");
    var fewer=g.Op("lt",g.Get(index),g.Const(7));
    g.Wire(each,Steps(g,g.Test(fewer,"最多追踪七人"),Bloom(false),g.Add(index,1)),"in","each");
    var left=g.Op("subtract",g.Const(7),g.Get(index),"剩余花朵数");
    var fill=Repeat(g,left,Steps(g,disk,Bloom(true),g.Add(index,1)),"补足七朵生灭之花");
    var scatter=Steps(g,panel,order,each,If(g,fewer,"仍有空余位置",fill));
    var timer=g.Timer(75,"爆发命中时检查阳华",If(g,SolarAlive(g),"阳华仍在场",scatter),"independent");
    g.Wire(g.Entry("大地之潮","begin"),Seq(g,BreakSilver(g),Steps(g,use,g.Set(SolarStacks,0),hit,timer)));
  }
}
