namespace Rotation;

sealed partial class AtomicActors {
  const string Radish="桂子仙机",RadishThrow="月桂 · 抛掷型",RadishRun="天星漫散",RadishMend="推己及人",
    RadishOne="妙受琼阁",RadishTwo="正思无邪",RadishFour="爰爰可亲",RadishSix="慈惠仁心",RadishWait="正思无邪 · 回能间隔",RadishEnergy="妙受琼阁 · 体力间隔",
    RadishHeal="超厉害 · 白玉萝卜",RadishBonus="超厉害 · 治疗加成",RadishCharge="超厉害 · 抛掷序号";
  static string Jumping(int n)=>"月桂 · 弹跳型 "+n;
  static void RadishTalents(J pkg){
    TalentFlags(pkg,("a1",RadishRun),("a4",RadishMend),("c2",RadishTwo),("c6",RadishSix));
    var one=new SkillCanvas(RadishOne);
    one.Resource(RadishOne,1);
    var stats=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      var ally=RoyalMember(one,i);
      var buff=GiveStat(one,RadishOne+" · 队员 "+i,"dendro%",one.Choose(HasMemberMark(one,ally,RadishOne,true),one.Const(.15),one.Const(0)));
      one.Wire(ally,buff,"objects","objects");stats.Add(buff);
    }
    one.Chain(one.Entry("战技和爆发共用每名队员的草伤加成","init"),one.Set(RadishOne,1),ChainParts(one,[..stats]));
    AddTalent(pkg,"c1",one);
    var g=new SkillCanvas(RadishFour);
    const string saved="爰爰可亲 · 施放时的精通";
    g.Resource(saved,120).Real=true;
    var amount=g.Op("min",g.Const(120),Scale(g,g.Query("hp"),.003),"生命值上限的 0.3%，至多 120 点");
    var increase=GiveStat(g,g.Doc.Name,"em",g.Get(saved),528);
    increase.Shared=true;
    var store=Steps(g,g.Write(saved,amount),increase);
    g.Wire(g.Entry("施放战技","preSkill"),store);g.Wire(g.Entry("施放爆发","preBurst"),store);
    AddTalent(pkg,"c4",g);
  }
  void RadishAction(SkillCanvas root,CastData p,bool burst){
    FlagInputs(root,RadishRun,RadishMend,RadishOne,RadishTwo,RadishSix);
    RadishHealing(root);
    if(!burst){
      root.Resource(RadishCharge,10);root.Resource(RadishHeal,999999).Real=true;root.Resource(RadishBonus,200).Real=true;
      var start=root.Cue("yuegui","云台团团降芦菔",0,false,"moon","月桂");
      start.Timer(63,"月桂 · 抛掷型登场",Yuegui(root,start,0,63),"independent");
      return;
    }
    var g=root.Cue("initial","玉颗珊珊月中落",0,false,"hits","元素爆发");
    var first=ActionHit(g,Title(2),p.Hits[0],"burst","元素爆发");
    var enter=Status(g,Radish,360);
    var leave=root.Group("exitRadish","解除桂子仙机并移除全部弹跳型月桂");
    var clear=Status(leave,Radish,0);
    var end=ChainParts(leave,Enumerable.Range(1,3).Select(i=>End(leave,Jumping(i))).ToArray());
    leave.Chain(leave.Test(Has(leave,Radish),"桂子仙机尚未结束"),clear,end);
    root.Wire(root.Entry("换人时提前结束","swap"),root.Invoke("exitRadish"));
    var finish=g.Timer(360,"持续时间结束",g.Invoke("exitRadish"),"independent");
    var work=new List<BlueprintNode>{enter,first};
    int n=0;
    foreach(int at in new[]{104,162,221}){
      var host=Yuegui(root,g,++n,at);
      work.Add(g.Timer(at,"第 "+n+" 个月桂登场",If(g,Has(g,Radish),"桂子仙机中",host),"independent"));
    }
    work.Add(finish);
    var sprint=root.Group("sprint","天星漫散 · 冲刺与跳跃");
    var fx=new AtomicEffects(sprint);
    var motion=fx.Actor("motionState");
    var airborne=sprint.Op("or",sprint.Op("eq",motion,fx.StateMenu("jump")),sprint.Op("eq",motion,fx.StateMenu("dash")),"跳跃或冲刺中");
    var close=EnemiesIn(sprint,"瑶瑶周围八米",8);
    var toss=RadishFlight(sprint,null,"",false,true);
    var aim=RandomPick(sprint,close,"从附近的敌人中选择一名",toss);
    sprint.Wire(sprint.Test(AllTrue(sprint,Has(sprint,Radish),airborne),"每 0.6 秒检查一次"),aim);
    var timer=Slot(g,RadishRun,PulseTask(g,"天星漫散",36,36,10,g.Invoke("sprint"),true));
    work.Add(If(g,Is(g,RadishRun),"固有天赋已解锁",timer));
    g.Chain([..work]);
    root.Chain(root.Entry("桂子仙机 · 移动速度和抗性","init"),
      GiveStat(root,Radish+" · 移动速度","movespd%",root.Choose(InTime(root,Radish),root.Const(.15),root.Const(0))),
      GiveStat(root,Radish+" · 草元素抗性","dendro_res",root.Choose(InTime(root,Radish),root.Const(.5),root.Const(0))));
  }
  BlueprintNode Yuegui(SkillCanvas root,SkillCanvas g,int number,int start){
    bool jumping=number>0;
    string key=jumping?Jumping(number):RadishThrow;
    root.Resource(key+" · 生命上限",999999).Real=true;
    root.Resource(key+" · 治疗加成",200).Real=true;
    var host=Slot(g,key,g.N("skillHost",key,n=>{n.Duration=jumping?361-start:600;n.Text="replace";n.SpawnY=jumping?-2:2;}));
    var panel=g.N("skillCaptureStats","月桂登场时保存面板");
    var save=Slot(g,key,g.N("skillStorePanel","为这只月桂保留伤害面板"));g.Wire(panel,save,"stored","stored");
    var load=Slot(g,key,g.N("skillLoadPanel","读取这只月桂的伤害面板"));
    var nearby=EnemiesIn(g,"以月桂的创建位置为中心，八米内的敌人",8,"object");
    var high=g.Op("gt",new AtomicEffects(g).ActiveStat("hpRatio","场上角色生命值比例"),g.Const(.7),"生命值高于 70%");
    var enemy=RadishFlight(g,load,key,jumping,true);
    var friend=RadishFlight(g,load,key,jumping,false);
    var choose=RandomPick(g,nearby,"随机一名敌人",If(g,high,"低血量优先治疗",enemy,friend),friend);
    var clock=Slot(g,key+" · 抛掷",PulseTask(g,"每秒投掷一枚",29,60,jumping?6:10,load));
    clock.BeforePlayer=true;
    g.Wire(host,clock,"host","ref");
    if(!jumping){
      g.Chain(load,g.Add(RadishCharge,1),choose);
    }else g.Wire(load,choose);
    var first=g.Write(key+" · 生命上限",g.Query("hp"));
    g.Chain(first,g.Write(key+" · 治疗加成",Given(g)),panel,save,clock);
    g.Wire(host,jumping?first:Steps(g,g.Set(RadishCharge,0),first),"in","created");
    return host;
  }
}
