namespace Rotation;

sealed partial class AtomicActors {
  const string SteleGold="炊金馔玉",SteleOne="岩脊 · 甲",SteleTwo="岩脊 · 乙",SteleDouble="地心 · 岩脊上限增加",
    StelePact="天星赋予护盾",SteleArea="天星扩大范围",SteleStone="玉璋护盾",SteleWall="坚璧",SteleGate="岩脊 · 产球间隔";
  static BlueprintNode JadeEvent(SkillCanvas g,BlueprintNode e)=>AllTrue(g,OwnSource(g,e),g.N("eventKey","玉璋护盾",n=>n.Key=SteleStone));
  static void SteleTraits(J pkg){
    TalentFlags(pkg,("a4",SteleGold),("c1",SteleDouble),("c2",StelePact),("c4",SteleArea));
    var a=new SkillCanvas("悬岩宸断");a.Resource(SteleWall,5);
    var contact=Watch(a,"shieldHit","每面护盾受到伤害");
    var left=ReadField(a,contact,"strength","剩余吸收量");
    a.Chain(contact,a.Test(JadeEvent(a,contact)),a.Test(a.Op("gt",left,a.Const(0)),"本击未破盾"),
      a.Test(a.Op("lt",a.Get(SteleWall),a.Const(5)),"未满五层"),a.Add(SteleWall,1));
    var fresh=Watch(a,"shield","生成或替换护盾");
    a.Chain(fresh,a.Test(JadeEvent(a,fresh),"重新获得玉璋护盾"),a.Set(SteleWall,0));
    var broken=Watch(a,"shieldBreak","护盾破裂或结束");
    a.Chain(broken,a.Test(JadeEvent(a,broken)),a.Set(SteleWall,0));
    var bonus=a.N("constructMod","每层提升 5% 护盾强效",n=>{ModSignature.Select(n,ModSignature.Shield);n.Modifier.Sample="live";});
    a.Data(new AtomicEffects(a).AsPercent(Scale(a,a.Get(SteleWall),.05)),bonus);
    var bind=a.N("bindMod","全队的护盾强效修正",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    a.Wire(bonus,bind,ModifierNodes.AddSlot(bind,"护盾强效"),"effect");a.Wire(a.Entry("初始化","init"),bind);
    AddTalent(pkg,"a1",a);
    var six=new SkillCanvas("金玉，礼予天地四方");
    var ev=Watch(six,"shieldHit","护盾抵挡来袭伤害");
    var incoming=Scale(six,ReadField(six,ev,"beforeShield","盾前伤害"),.4);
    var cap=Scale(six,Property(six,ev,"maxHP","target"),.08,"受治疗角色生命上限的 8%");
    var heal=Healing(six,"玉璋护盾 · 治疗",six.Op("min",incoming,cap),"active");
    six.Chain(ev,six.Test(JadeEvent(six,ev)),heal);
    AddTalent(pkg,"c6",six);
  }
  void JadeWard(SkillCanvas g){
    var hp=g.Op("add",TalentBy(g,1,1,"护盾基础吸收量"),g.Op("multiply",TalentBy(g,1,2,"生命上限比例"),g.Query("hp")));
    var shield=g.Cmd("skillShield",SteleStone,SteleStone,value:hp,configure:n=>{n.Duration=1200;n.FollowActive=true;n.ShieldElement="geo";});
    var targets=EnemiesIn(g,"玉璋护盾附近的敌人",7.5);
    var commands=new List<BlueprintNode>{g.Test(g.Op("gt",g.Query("shieldHP",SteleStone),g.Const(0)),"玉璋护盾仍在")};
    foreach(string el in new[]{"pyro","hydro","cryo","electro","geo","anemo","physical","dendro"}){
      var lower=g.Cmd("skillResist","降低"+ActorOps.AuraName(el)+"抗性",SteleStone+" · "+el,-.2,configure:n=>{n.Element=el;n.Duration=60;n.Hitlag=true;});
      g.Wire(targets,lower,"objects","objects");commands.Add(lower);
    }
    var tick=Slot(g,"玉璋护盾 · 减抗刷新",PulseTask(g,"每 18 帧刷新减抗",0,18,67,Steps(g,[..commands])));
    g.Wire(shield,tick);
  }
  static BlueprintNode SteleBonus(SkillCanvas g,double amount=.019)=>g.Choose(Is(g,SteleGold),Scale(g,g.Query("hp"),amount,"生命值上限转化"),g.Const(0));
  void Befall(SkillCanvas g,CastData p){
    FlagInputs(g,SteleGold,SteleArea);
    var size=g.Choose(Is(g,SteleArea),g.Const(9),g.Const(7.5),"四命扩大命中半径");
    var shot=ActionHit(g,"天星",p.Hits[0],"burst","天星",flat:SteleBonus(g,.33),radius:size);
    var duration=g.N("talent","石化持续帧",n=>n.Table=Enumerable.Range(1,15).Select(i=>Math.Min(240d,180+6*i)).ToList());
    g.Data(g.Query("rankBurst"),duration,"level");
    var total=g.Op("add",duration,g.Choose(Is(g,SteleArea),g.Const(120),g.Const(0)),"四命 · 石化延长两秒");
    var petrify=g.Cmd("skillPetrify","天星 · 在元素反应前石化",configure:n=>n.Duration=240);
    Target(g,petrify,"current");g.Data(total,petrify,"duration");
    g.Respond(shot,"before",petrify);
    g.Wire(g.Entry("天星陨落","begin"),shot);
  }
  static void SteleParticle(SkillCanvas g,BlueprintNode hit){
    var draw=DrawReal(g,"岩脊产球判定");
    var orb=g.Cmd("skillParticle","产生一颗岩元素微粒",SteleGate,1,configure:n=>n.Element="geo");
    g.Respond(hit,"contact",Steps(g,g.Test(g.Op("not",Has(g,SteleGate)),"共用产球间隔结束"),HaltStatus(g,SteleGate,90),draw,
      g.Test(g.Op("lt",draw,g.Const(.5)),"半数概率产球"),orb));
  }
  void StonePillar(SkillCanvas g,CastData p,string slot){
    var create=Slot(g,slot,g.N("skillHost",slot,n=>{n.Text="replace";n.SpawnY=3;n.Duration=1860;}));
    var rock=Slot(g,slot,g.N("skillConstruct","岩脊 · 纳入岩造物队列",n=>{n.Text="zhongli";n.Shared=true;n.Max=1;}));
    var panel=Part(g,"skillCaptureStats","这根岩脊的独立快照");
    var save=Slot(g,slot,g.N("skillStorePanel","保存到岩脊"));g.Wire(panel,save,"stored","stored");
    var load=Slot(g,slot,g.N("skillLoadPanel","取回本岩脊的面板"));
    var nearby=WithinRange(g,"constructs","八米内的造物",8,"object");
    var each=Iterate(g,nearby,"依次结算岩造物共鸣");
    var other=Property(g,each,"constructKind","object");other.Stat="zhongli";
    var more=g.Test(g.Op("not",other),"排除所有岩脊");
    BlueprintNode Wave(bool own){
      var h=p.Hits[1] with{Center=own?"object":"current",Y=-4};
      var wave=ActionHit(g,own?"岩脊 · 共鸣":"岩造物 · 共鸣",h,"skill","共鸣",stored:load,flat:g.Get(slot),keepCallbacks:true);
      SteleParticle(g,wave);return wave;
    }
    g.Wire(each,Steps(g,more,Wave(false)),"in","each");
    var pulse=PulseTask(g,"每两秒共鸣",120,120,15,Steps(g,load,Wave(true),each));
    g.Wire(create,pulse,"host","ref");
    g.Wire(create,Steps(g,rock,panel,save,pulse),"in","created");
    var spawn=ActionHit(g,"地心 · 岩脊升起",p.Hits[0],"skill","岩脊",flat:SteleBonus(g),keepCallbacks:true);
    SteleParticle(g,spawn);g.Chain(g.Write(slot,SteleBonus(g)),spawn,create);
  }
  void Lapidis(SkillCanvas g,BlueprintNode motion,CastData p){
    FlagInputs(g,SteleGold,SteleDouble,StelePact);
    foreach(string key in new[]{SteleOne,SteleTwo})g.Resource(key,100000).Real=true;
    JadeWard(g.Group("ward","生成或刷新玉璋护盾"));
    g.Chain(g.Entry("天星起手","preBurst"),g.Test(Is(g,StelePact),"二命直接获得玉璋护盾"),g.Invoke("ward"));
    StonePillar(g.Group("first",SteleOne),p,SteleOne);StonePillar(g.Group("second",SteleTwo),p,SteleTwo);
    var skip=g.Op("gt",Param(g,"hold_nostele","长按且不生成岩脊","正数会长按地心，但只生成护盾。"),g.Const(0));
    var held=g.Op("or",HeldCast(g),skip,"本次为长按");
    void T(string name,int tap,int hold)=>g.Data(g.Choose(held,g.Const(hold),g.Const(tap)),motion,name);
    T("length",38,96);T("queue",23,55);T("cooldown",240,720);T("cooldownDelay",22,47);
    foreach(var (key,frame) in p.Frames)T("after_"+key,frame,key is "dash" or "jump"?55:96);
    var holdHit=p.Hits[0] with{Y=0,Units=1,Poise=142.9,Delay=48,Width=10};
    var wave=ActionHit(g,"地心 · 长按",holdHit,"skill","长按",rate:TalentBy(g,1,0,"长按伤害倍率"),flat:SteleBonus(g));
    var empty=HatFlag(g,ReadHat(g,SteleOne),"alive","首根岩脊空闲");
    var extra=AllTrue(g,Is(g,SteleDouble),HatFlag(g,ReadHat(g,SteleTwo),"alive","第二根岩脊空闲"));
    var room=AllTrue(g,g.Op("not",skip),g.Op("or",empty,extra));
    var place=If(g,FirstHat(g,true,SteleOne,SteleTwo,SteleDouble),"优先空位，满时替换最早的岩脊",g.Invoke("first"),g.Invoke("second"));
    var press=g.Timer(24,"点按放置岩脊",place,"independent");
    var hold=Steps(g,wave,Seq(g,If(g,room,"长按且有空位",g.Timer(48,"放置岩脊",place,"independent")),
      g.Timer(48,"创建护盾",g.Invoke("ward"),"independent")));
    g.Wire(g.Entry("施放地心","begin"),If(g,held,"长按或点按",hold,press));
  }
}
