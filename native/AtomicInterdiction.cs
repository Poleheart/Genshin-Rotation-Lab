namespace Rotation;

sealed partial class AtomicActors {
  const string Firearm="近迫式急促拦射",LoadedBall="超量装药弹头",LineFire="尖兵协同战法",LineAttack="纵阵武力统筹",LinePower="纵阵武力统筹 · 攻击力提升",
    LineOne="稳固阵线的魄力",LineTwo="诱导殉爆的狙击",LineFour="多重速射的秘诀",LineSix="终结罪恶的追缉",LineShots="速射 · 剩余免冷却次数",
    LineMedic="近迫式急促拦射 · 周期治疗",LineHeal="近迫式急促拦射 · 治疗持续",LineArkhe="近迫式急促拦射 · 流涌之刃";
  static (BlueprintNode held,BlueprintNode frames) FirearmAim(SkillCanvas g){
    var raw=Param(g,"hold","长按帧数","点按留空。长按填 1 至 301，1 为立刻发射，持有超量装药弹头时优先使用。");
    var aim=g.Op("min",g.Const(300),g.Op("max",g.Const(0),g.Op("subtract",raw,g.Const(1))),"额外瞄准帧数");
    return (g.Op("ne",raw,g.Const(0)),aim);
  }
  static BlueprintNode Magazine(SkillCanvas g)=>AllTrue(g,Has(g,LineFour),Is(g,LineShots));
  static void VolleyReload(SkillCanvas root){
    FlagInputs(root,LineFour);root.Resource(LineShots,2);
    var g=root.Cue("reload","多重速射 · 装填",0,false,"reload","四命 · 速射");
    g.Chain(g.Test(Is(g,LineFour),LineFour),g.Set(LineShots,2),HaltStatus(g,LineFour,360));
  }
  static void LoadMusket(SkillCanvas g){
    g.Resource(LoadedBall,1);
    var ev=Watch(g,"reaction","敌人身上触发超载");
    g.Chain(ev,g.Test(AllTrue(g,Property(g,ev,"isEnemy"),g.N("eventKey","超载",n=>n.Key="overload"))),g.Set(LoadedBall,1));
  }
  static void InterdictionTalents(J pkg){
    TalentFlags(pkg,("a4",LineAttack),("c2",LineTwo),("c4",LineFour),("c6",LineSix));
    var g=new SkillCanvas(LineFire);g.Resource(LineFire,1);
    var team=new AtomicEffects(g);
    var flame=team.Population("pyro");var bolt=team.Population("electro");
    var eligible=AllTrue(g,g.Op("gt",flame,g.Const(0)),g.Op("gt",bolt,g.Const(0)),g.Op("eq",g.Op("add",flame,bolt),Count(g,"team")));
    g.Chain(g.Entry("检查火雷队伍","init"),g.Test(eligible,"仅含火、雷元素且各至少一人"),g.Set(LineFire,1));
    var hit=Watch(g,"damage","超载命中的目标");
    g.Chain(hit,g.Test(AllTrue(g,Is(g,LineFire),TypeIs(g,"overload")),"协同战法生效"),
      Shred(g,LineFire+" · 火","pyro",g.Const(-.4),360),Shred(g,LineFire+" · 雷","electro",g.Const(-.4),360));
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas(LineOne);FlagInputs(g,LineFire);
    var overload=Watch(g,"reaction","其他场上角色触发超载");
    var check=AllTrue(g,Is(g,LineFire),g.N("eventKey","超载",n=>n.Key="overload"),Property(g,overload,"isActive","source"),
      g.Op("not",OwnSource(g,overload)),g.Op("not",Has(g,LineOne)));
    g.Chain(overload,g.Test(check,"每十秒至多一次"),HaltStatus(g,LineOne,600),
      ActiveOnly(g,g.Cmd("skillEnergy","为触发者恢复六点元素能量",LineOne,6)));
    AddTalent(pkg,"c1",g);
  }
  static BlueprintNode VolleyPower(SkillCanvas g){
    var bonus=g.Op("min",g.Const(.4),Scale(g,g.Query("hp"),.00001,"每 1000 生命值提升 1% 攻击力"));
    BlueprintNode Apply(string element){
      var party=g.N("filterSet",ActorOps.AuraName(element)+"角色",n=>{n.Element=element;n.Text="player";n.Status="stable";});
      Target(g,party,"team","input");
      var attack=GiveStat(g,LineAttack+" · "+element,"atk%",g.Get(LinePower),1800);
      g.Wire(party,attack,"objects","objects");return attack;
    }
    return Steps(g,g.Test(Is(g,LineAttack),LineAttack),g.Write(LinePower,bonus),Apply("pyro"),Apply("electro"));
  }
  // Each recipient refreshes their earliest expiring layer. When two heals
  // happen on the same frame, the second assignment sees the first one.
  static void VolleyCare(SkillCanvas g,params BlueprintNode[] receivers){
    string Key(int i)=>LineSix+" · 第 "+i+" 层";
    BlueprintNode Left(int i){
      var mark=g.N("summarize",Key(i)+"剩余帧",n=>{n.Text="max";n.Key="memberMarkLeft";n.Stat=Key(i);});
      Target(g,mark,"current");return mark;
    }
    BlueprintNode Apply(int i){
      BlueprintNode Grant(string stat){
        var buff=GiveStat(g,Key(i)+" · "+stat,stat,g.Const(.20),480);Target(g,buff,"current");return buff;
      }
      return Steps(g,MemberMark(g,Key(i),480,"current"),Grant("pyro%"),Grant("electro%"));
    }
    var a=Left(1);var b=Left(2);var c=Left(3);
    var first=AllTrue(g,g.Op("le",a,b),g.Op("le",a,c));
    var apply=If(g,first,"第一层空闲或最早到期",Apply(1),If(g,g.Op("le",b,c),"第二层或第三层",Apply(2),Apply(3)));
    foreach(var each in receivers)g.Wire(each,apply,"in","each");
  }
  BlueprintNode VolleyHealing(SkillCanvas g){
    var value=g.Op("add",g.Op("multiply",g.Query("hp"),TalentBy(g,1,1,"生命值上限比例")),TalentBy(g,1,2,"固定治疗量"));
    var restore=Healing(g,Firearm,value,"active");
    var next=Iterate(g,Members(g,"active"),"治疗后为场上角色叠层");
    var tick=Steps(g,restore,If(g,Is(g,LineSix),LineSix,next));
    var live=If(g,Has(g,LineHeal),"仍在持续治疗",tick,StopSample(g,LineMedic));
    var pulse=Slot(g,LineMedic,PulseTask(g,"每两秒治疗一次",120,120,36000,live));
    var all=Iterate(g,Members(g,"team"),"全队分别叠层");
    VolleyCare(g,all,next);
    var revive=Healing(g,LineSix,Scale(g,g.Query("hp"),.1,"生命值上限的 10%"),"team");
    var team=g.Timer(720,"六命 · 十二秒后全队治疗",Steps(g,all,revive),"independent");
    var start=Steps(g,Status(g,LineHeal,721),pulse,If(g,Is(g,LineSix),LineSix,team));
    return If(g,Has(g,LineHeal),"重复施放只刷新持续时间",Status(g,LineHeal,721),start);
  }
  void FirearmHit(SkillCanvas g,BlueprintNode hit,bool hold){
    int bladeDelay=hold?36:34;
    var data=Spell(1,0,"pyro",2,bladeDelay,0,units:0,snapshot:bladeDelay,kind:"none",center:"target") with{Polarity="ousia"};
    var blade=ActionHit(g,"流涌之刃",data,"skill","始基力");
    var ready=If(g,g.Op("not",Has(g,LineArkhe)),"始基力已就绪",Steps(g,HaltStatus(g,LineArkhe,600),blade));
    if(hold){
      BlueprintNode Bomb(int sign){
        var draw=DrawReal(g,sign<0?"左侧殉爆延迟":"右侧殉爆延迟");
        var delay=g.Op("floor",g.Op("add",g.Const(36),Scale(g,draw,24)),null,"延后 36 至 59 帧");
        var shot=Spell(1,0,"pyro",3,0,25,center:"target",kind:"blunt",icd:"skill") with{X=1.5*sign};
        var explosion=ActionHit(g,LineTwo+(sign<0?" · 左":" · 右"),shot,"skill","殉爆",rate:g.Const(1.2),snapshotFrames:delay);
        return Steps(g,draw,explosion);
      }
      var armed=AllTrue(g,Is(g,LineTwo),g.Op("not",Has(g,LineTwo)));
      var use=Steps(g,HaltStatus(g,LineTwo,600),Seq(g,Bomb(-1),Bomb(1)));
      ready=Seq(g,If(g,armed,LineTwo,use),ready);
    }
    var orbs=g.Cmd("skillParticle","生成四枚火元素微粒",Firearm,4,configure:n=>{n.Element="pyro";n.ICD=600;});
    FirstResponse(g,hit,Steps(g,orbs,ready));
  }
  void Interdiction(SkillCanvas root,CastData p,BlueprintNode motion){
    FlagInputs(root,LoadedBall,LineTwo,LineAttack,LineSix);
    root.Resource(LineShots,2);root.Resource(LinePower,1).Real=true;
    var (held,aim)=FirearmAim(root);
    BlueprintNode Time(int tap,int hold)=>root.Choose(held,root.Op("add",aim,root.Const(hold)),root.Const(tap));
    root.Data(Time(p.Length,26),motion,"length");root.Data(Time(p.Queue,21),motion,"queue");
    root.Data(Time(18,13),motion,"cooldownDelay");
    motion.Timing.Cancel.TryAdd("attack",p.Length);
    foreach(var (key,at) in motion.Timing.Cancel)
      root.Data(Time(at,key switch{"attack"=>25,"dash"=>21,"walk"=>24,_=>23}),motion,"after_"+key);
    root.Data(root.Choose(AllTrue(root,held,Magazine(root)),root.Const(0),root.Const(900),"四命 · 长按免冷却"),motion,"cooldown");
    var g=root.Cue("musket",Firearm,0,false,"attacks","元素战技");
    var (hold,extra)=FirearmAim(g);
    var delay=g.Op("add",extra,g.Const(19),"弹头命中帧");
    var begin=g.Op("add",extra,g.Const(13),"发射时刻");
    var tap=ActionHit(g,Firearm,p.Hits[0],"skill","点按");
    FirearmHit(g,tap,false);
    var normal=p.Hits[0] with{Delay=0,Snapshot=0,Width=3,Length=7};
    var shot=ActionHit(g,Firearm+" · 长按",normal,"skill","长按",snapshotFrames:delay,rate:TalentBy(g,1,3,"长按倍率"));
    var large=ActionHit(g,LoadedBall,Spell(1,4,"pyro",5,0,125,center:"primary"),"skill",LoadedBall,snapshotFrames:delay);
    FirearmHit(g,shot,true);FirearmHit(g,large,true);
    var buff=g.Timer(13,"超量装药弹头发射时提升攻击力",VolleyPower(g),"independent");g.Data(begin,buff,"delay");
    var ammo=If(g,Is(g,LoadedBall),"已有超量装药弹头",Steps(g,g.Set(LoadedBall,0),buff,large),shot);
    var fire=Seq(g,If(g,Magazine(g),"使用一次免费长按",g.Add(LineShots,-1)),ammo);
    var heal=g.Timer(18,"开始或延长治疗",VolleyHealing(g),"independent");g.Data(g.Choose(hold,begin,g.Const(18)),heal,"delay");
    Seq(g,If(g,hold,"长按瞄准或点按",fire,tap),heal);
  }
}
