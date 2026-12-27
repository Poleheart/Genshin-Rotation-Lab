namespace Rotation;
sealed partial class AtomicActors {
  const string CoilRequest="冰尘雪野 · 炸弹命中",Coils="线圈",IceRush="冰驰",IceBonus="冰驰 · 冰伤层数",IceBegin="进入冰驰次数";
  void FreezeBomb(SkillCanvas root,CastData p){
    const string spot="冰尘弹 · 目标位置",mines="冷冻炸弹",left="尚未引爆的冷冻炸弹";
    CastAnchor(root,spot);
    root.Resource(left,6,0,false,true);
    var g=root.Cue("throw","冰尘雪野 · 投出冰尘弹",0,false,"bombs","投掷与分裂");
    var n=Param(g,"bomblets","冷冻炸弹命中数","共六枚，默认命中两枚。每枚可命中多个敌人。",2);
    var count=g.Op("max",g.Const(0),g.Op("min",n,g.Const(6)),"命中枚数");
    BlueprintNode Frames(string key,string label,string prompt,int value)=>
      g.Op("min",g.Const(36000),g.Op("max",g.Const(0),Param(g,key,label,prompt,value)));
    var travel=Frames("travel","飞行帧数","冰尘弹从投出起至命中，默认 5 帧。",5);
    var delay=Frames("bomb_delay","额外等待帧","首枚冷冻炸弹间隔之前的等待帧数，默认 0。",0);
    var interval=Frames("bomb_interval","爆炸间隔帧","含首枚在内，默认 6 帧。0 表示同帧引爆。",6);
    var target=Members(g,"primary");
    var cast=StoreCastPoint(g,spot,WindCoordinate(g,target,"x"),WindCoordinate(g,target,"y"));
    var panel=Part(g,"skillCaptureStats","投出时记录冰尘弹和冷冻炸弹的面板");
    BlueprintNode Bomb(bool main){
      var hit=p.Hits[main?0:1] with{At=0,Delay=0,Snapshot=0,Center="fixed",Travel=false,TravelSnapshot=false};
      var shot=ActionHit(g,main?"冰尘弹":"冷冻炸弹",hit,"skill","冰尘雪野",stored:panel,keepCallbacks:true,
        flightFrames:main?travel:null,offsetX:CastPoint(g,spot,"X"),offsetY:CastPoint(g,spot,"Y"));
      var rank=g.Query("rankSkill");
      var amount=g.Choose(g.Op("ge",rank,g.Const(10)),g.Const(-.15),
        g.Choose(g.Op("ge",rank,g.Const(7)),g.Const(-.14),g.Choose(g.Op("ge",rank,g.Const(4)),g.Const(-.13),g.Const(-.12))),"按天赋等级降低攻击力");
      var lower=g.Cmd("skillEnemyAtk","被炸弹命中的敌人攻击力降低六秒","冰尘雪野 · 减攻",value:amount,configure:z=>z.Duration=360);
      Target(g,lower,"current");
      var coil=g.Add(CoilRequest,1);
      var award=main?Steps(g,g.Cmd("skillParticle","冰尘弹产生五枚冰元素微粒","冰尘弹产球",5,configure:z=>z.Element="cryo"),coil):coil;
      g.Respond(shot,"contact",Steps(g,lower,g.Test(FirstContact(g,shot),"同一爆炸仅叠一次线圈"),award));
      return shot;
    }
    // When a second cast ends the previous cycle, the old invocation
    // still owns its captured panel, impact point and remaining count.
    var stop=Slot(g,mines,g.N("skillStopCycle","再次施放时引爆上次剩余的冷冻炸弹"));
    var clock=Slot(g,mines,g.N("skillCycle","冷冻炸弹 · 分次引爆",z=>{z.Text="replace";z.Num=6;z.Delay=11;z.Max=6;z.Duration=0;z.KeepOrder=true;}));
    var together=g.Op("eq",interval,g.Const(0),"同帧引爆");
    g.Data(g.Op("min",g.Const(36000),g.Op("add",travel,g.Op("add",delay,interval)),"不超过模拟帧上限"),clock,"first");
    g.Data(g.Op("max",interval,g.Const(1)),clock,"interval");
    g.Data(g.Choose(together,g.Const(1),count),clock,"count");
    BlueprintNode Rest()=>If(g,Is(g,left),"仍有冷冻炸弹",
      Steps(g,Repeat(g,g.Get(left),Bomb(false),"连续引爆剩余炸弹"),g.Set(left,0)));
    g.Wire(clock,If(g,together,"按接触节奏结算",Rest(),Steps(g,g.Add(left,-1),Bomb(false))),"in","pulse");
    g.Wire(clock,Rest(),"in","end");
    var launch=Steps(g,panel,Bomb(true),g.Write(left,count),If(g,Is(g,left),"有冷冻炸弹命中",clock));
    var release=g.Timer(20,"投出冰尘弹",launch,"independent");
    Seq(g,stop,Seq(g,cast,release));
  }
  void Hunt(J pkg){
    var g=new SkillCanvas("冰尘雪野 · 线圈与冰驰");
    g.Resource(CoilRequest,100000).Exposed=false;g.Resource(Coils,4).Exposed=false;
    BlueprintNode Value(int row){
      var rate=Ratio(g,1,row,row<3?"第 "+(row+1)+" 层线圈":"冰驰");
      g.Data(g.Query("rankSkill"),rate,"level");return rate;
    }
    g.Resource(IceBegin,100000).Exposed=false;
    var stacks=g.Get(Coils);
    BlueprintNode bonus=g.Const(0);
    for(int i=1;i<=3;i++)
      bonus=g.Choose(g.Op("eq",stacks,g.Const(i)),Value(i-1),bonus,i+" 层线圈加成");
    var attack=g.Cmd("skillAttackMod","线圈 · 普通攻击伤害",Coils,value:bonus,configure:n=>{n.Stat="dmg%";n.HitTag="normal";n.Duration=0;});
    g.Wire(g.Entry("线圈层数影响普攻","init"),attack);
    var infuse=g.Cmd("skillInfuse","仅普通攻击转为冰元素",IceRush,configure:n=>{n.Element="cryo";n.HitTag="normal";n.Duration=600;n.Hitlag=true;});
    var dmg=g.Cmd("skillAttackMod","冰驰 · 普攻伤害",IceRush,value:Value(3),configure:n=>{n.Stat="dmg%";n.HitTag="normal";n.Duration=600;n.Hitlag=true;});
    var rush=Steps(g,g.Set(Coils,0),HaltStatus(g,IceRush,600),infuse,dmg,g.Add(IceBegin,1));
    var ready=g.Op("not",g.Op("or",Has(g,IceRush),Has(g,"线圈间隔")));
    g.Chain(g.Entry("炸弹命中","change",variable:CoilRequest),g.Test(ready,"未在冰驰且间隔已过"),
      // Status checks include the expiry frame. F+6 can grant another coil.
      Status(g,"线圈间隔",5),g.Add(Coils,1),g.Test(g.Op("ge",stacks,g.Const(4)),"第四层转为冰驰"),rush);
    g.Observe(Coils,stacks);
    g.Observe("冰驰剩余帧",g.Query("status",IceRush));
    AddTalent(pkg,"innate",g);
    var a=new SkillCanvas("战斗覆盖");
    a.Resource(Coils,4).Exposed=false;
    var self=a.Cmd("skillStat","提高自身攻击力","战斗覆盖 · 自身",.08,configure:n=>{n.Stat="atk%";n.Duration=600;n.Hitlag=true;});
    var party=a.Cmd("skillStat","提高全队攻击力","战斗覆盖 · 全队",.08,configure:n=>{n.Stat="atk%";n.Duration=600;n.Hitlag=true;n.Who="team";});
    a.Chain(a.Entry("获得线圈","change",variable:Coils),a.Test(a.Op("gt",a.Clock("difference"),a.Const(0)),"层数增加"),party,self);
    AddTalent(pkg,"a1",a);
    var t=new SkillCanvas("强力攻击");t.Resource(IceBegin,100000).Exposed=false;t.Resource(IceBonus,10).Exposed=false;
    t.Observe(IceBonus,t.Choose(Has(t,IceRush),t.Get(IceBonus),t.Const(0)));
    var gain=t.Cmd("skillStat","冰驰期间提高冰元素伤害",IceBonus,value:Scale(t,t.Get(IceBonus),.035,"每层 3.5%"),configure:n=>{n.Stat="cryo%";n.Duration=600;n.Hitlag=true;});
    var timer=PulseTask(t,"每秒提高一层",60,60,9,t.Add(IceBonus,1));
    t.Chain(t.Entry("触发冰驰","change",variable:IceBegin),t.Set(IceBonus,1),gain,timer);
    AddTalent(pkg,"a4",t);
  }
}
