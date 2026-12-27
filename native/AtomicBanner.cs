namespace Rotation;

sealed partial class AtomicActors {
  const string BannerInsignia="大将旗指物 · 位置",BannerE="大将旗指物 · 持续",BannerA1="不畏风雨",BannerA4="报恩之守",
    BannerLimit="犬奔 · 疾如风",BannerExtra="犬坐 · 稳如钟",BannerHeal="犬舐 · 温如水",
    BannerDef="大将威仪 · 治疗防御快照",BannerSix="犬勇 · 忠如山",BannerPick="本次牵引的结晶晶片数";
  static void BannerTraits(J pkg){
    TalentFlags(pkg,("a1",BannerA1),("a4",BannerA4),("c4",BannerHeal));
    var g=new SkillCanvas(BannerLimit);
    var ev=Watch(g,"damage","队员在领域内造成岩元素伤害");
    var inside=g.N("le","前台角色位于大将旗指物范围内");
    g.Wire(ReadHat(g,BannerInsignia),inside,"a","distance");g.Data(g.Const(8),inside,"b");
    var skill=AllTrue(g,InTime(g,BannerE),inside);
    var burst=InTime(g,BannerQ);
    var gate=AllTrue(g,g.Op("or",skill,burst),g.Op("not",InTime(g,BannerLimit)),Property(g,ev,"isActive","source"),g.Op("not",OwnSource(g,ev)),
      g.N("eventElement","岩元素命中",n=>n.Element="geo"),g.Op("gt",FieldNumber(g,ev,"amount","本次造成伤害"),g.Const(0)));
    g.Chain(ev,g.Test(gate,"每十秒一次，排除自身"),Status(g,BannerLimit,600),g.Cmd("skillReduce","缩短战技冷却两秒","skill",120));
    AddTalent(pkg,"c1",g);
    g=new SkillCanvas(BannerExtra);g.Resource(BannerExtra,3);
    var shield=Watch(g,"shield","拾取结晶晶片生成护盾");
    var moon=Watch(g,"reaction","前台角色触发月结晶");
    var triggers=g.Group("extend","延长大将威仪");
    const string interval="犬坐 · 延长间隔";
    triggers.Chain(triggers.Test(AllTrue(triggers,InTime(triggers,BannerQ),triggers.Op("not",InTime(triggers,interval)),triggers.Op("lt",triggers.Get(BannerExtra),triggers.Const(3))),"每次爆发至多延长三次"),
      Status(triggers,interval,6),triggers.Add(BannerExtra,1),triggers.Cmd("skillExtend","大将威仪延长一秒",BannerQ,configure:n=>n.Duration=60));
    g.Chain(shield,TestField(g,shield,"crystallize","仅结晶护盾"),g.Invoke("extend"));
    g.Chain(moon,g.Test(AllTrue(g,g.N("eventKey","月结晶",n=>n.Key="lunarcrystallize"),Property(g,moon,"isActive","source"))),g.Invoke("extend"));
    AddTalent(pkg,"c2",g);
    g=new SkillCanvas(BannerSix);
    var pop=new AtomicEffects(g).Population("geo");
    var bonus=g.Choose(g.Op("ge",pop,g.Const(3)),g.Const(.4),g.Choose(g.Op("eq",pop,g.Const(2)),g.Const(.2),g.Const(.1)),"按岩队员人数提高暴击伤害");
    foreach(bool reaction in new[]{false,true}){
      var attack=Watch(g,reaction?"beforeReaction":"beforeHit",reaction?"月结晶各贡献者暴击判定前":"岩元素伤害结算前");
      var eligible=AllTrue(g,g.N("eventElement","岩元素伤害",n=>n.Element="geo"),MarkOf(g,attack,BannerSix));
      if(!reaction)eligible=g.Op("and",eligible,TypeIs(g,"attackModified"),"排除已分别计算过暴击的反应总伤害");
      var crit=g.Cmd("skillHitStat","本次岩元素暴击伤害提高",value:bonus,configure:n=>n.Stat="cd");
      g.Chain(attack,g.Test(eligible,"处于犬勇状态"),crit);
    }
    AddTalent(pkg,"c6",g);
  }
  static BlueprintNode BannerPull(SkillCanvas g){
    var all=WithinRange(g,"shards","牵引范围内的结晶晶片",8);
    all.Overlap=true;
    var each=Iterate(g,all,"按出现顺序寻找可到达的晶片");
    var distance=Property(g,each,"playerDistance","object");
    var travel=g.Op("ceil",g.Op("divide",distance,g.Const(.4,"每帧移动距离")),null,"牵引所需帧数");
    var until=Property(g,each,"shardWait","object");
    var ok=AllTrue(g,g.Op("eq",g.Get(BannerPick),g.Const(0)),g.Op("ge",until,g.Const(0)),g.Op("ge",travel,until));
    var take=g.N("skillTakeShard","牵引完成时拾取同一枚晶片");Target(g,take,"current");
    var timer=g.Timer(1,"晶片飞向前台角色",take,"independent");g.Data(travel,timer,"delay");
    g.Wire(each,If(g,ok,"抵达时可拾取且本轮尚未牵引",Steps(g,g.Set(BannerPick,1),timer)),"in","each");
    return Steps(g,g.Set(BannerPick,0),each);
  }
  static BlueprintNode BannerFlat(SkillCanvas g,bool burst){
    var def=Scale(g,g.Query("def"),burst?.156:1.56,"防御力转化");
    return g.Choose(Is(g,BannerA4),def,g.Const(0),BannerA4);
  }
  void BannerCast(SkillCanvas root,bool burst,CastData p){
    root.Resource(BannerRefresh,100000);root.Resource(BannerA4,1);
    var g=root.Cue("plant",burst?"大将威仪":"大将旗指物",burst?p.Hits[0].At:0,false,"banner","领域与伤害");
    var tag=burst?"burst":"skill";
    BlueprintNode Time(SkillCanvas t,int frames){
      var hold=Param(t,"hold_frames","额外长按帧数","瞄准耗时 0 至 600 帧，放旗与冷却起算同步延后");
      return t.Op("add",t.Const(frames),t.Op("min",t.Const(600),t.Op("max",t.Const(0),hold)),"加上瞄准时间");
    }
    BlueprintNode distance=null;
    if(!burst){
      var m=root.Doc.Nodes.Single(n=>n.Type=="skillMotion");
      root.Data(Time(root,p.Length),m,"length");root.Data(Time(root,p.Queue),m,"queue");
      root.Data(Time(root,p.CDAt),m,"cooldownDelay");
      foreach(var (k,v) in p.Frames)root.Data(Time(root,v),m,"after_"+k);
      var cm=Param(g,"aim_cm","放旗距离","沿前方 0 至 1500 厘米，默认 200 厘米",200);
      distance=g.Op("divide",g.Op("min",g.Const(1500),g.Op("max",g.Const(0),cm)),g.Const(100),"放旗距离 · 米");
      root.Observe("大将旗指物剩余帧",root.Query("status",BannerE));
    }
    var hit=ActionHit(g,Title(burst?2:1),p.Hits[0],tag,Title(burst?2:1),flat:BannerFlat(g,burst),offsetY:distance);
    var mark=MemberMark(g,BannerSix,720,"team");
    var refresh=g.Add(BannerRefresh,1);
    if(!burst){
      // The first cancel (F33) precedes the queued field and hit (F34).
      var landing=g.Timer(p.Hits[0].At,"旗帜落地与伤害独立于收招",hit,"independent");
      g.Data(Time(g,p.Hits[0].At),landing,"delay");
      SpellParticle(g,hit,0,"geo");
      var center=Slot(g,BannerInsignia,g.N("skillHost","记录大将旗指物位置",n=>{n.Text="replace";n.Duration=600;n.SpawnY=2;}));
      g.Data(distance,center,"offsetY");
      var inside=g.N("le","位于旗帜周围");g.Wire(ReadHat(g,BannerInsignia),inside,"a","distance");g.Data(g.Const(8),inside,"b");
      var clock=Slot(g,"大将领域刷新周期",PulseTask(g,"每 18 帧检查场上角色",17,18,33,If(g,inside,"处于旗帜范围内",refresh)));
      var apply=Steps(g,center,Status(g,BannerE,600),clock);
      g.Wire(hit,Seq(g,If(g,g.Op("not",InTime(g,BannerQ)),"大将威仪期间不重新立旗",apply),mark));
      return;
    }
    FlagInputs(root,BannerA1,BannerHeal);
    root.Resource(BannerExtra,3);root.Resource(BannerPick,1);root.Resource(BannerDef,1000000).Real=true;
    root.Observe("大将威仪剩余帧",root.Query("status",BannerQ));
    root.Observe("犬坐延长次数",root.Choose(InTime(root,BannerQ),root.Get(BannerExtra),root.Const(0)));
    var fallen=Watch(root,"fallen","角色倒下");
    root.Chain(fallen,root.Test(Property(root,fallen,"isSelf"),"五郎倒下时解除领域"),Status(root,BannerQ,0));
    var def=GiveStat(g,BannerA1,"def%",g.Const(.25),720,"team");
    var buff=Slot(g,"大将领域刷新周期",PulseTask(g,"每 18 帧刷新场上角色加成",17,18,40,If(g,InTime(g,BannerQ),"大将威仪持续",refresh)));
    var targets=EnemiesIn(g,"八米内最近的敌人",8,limit:1);targets.Status="distance";targets.Overlap=true;
    var each=Iterate(g,targets,"在目标位置触发岩晶崩破");
    var h=p.Hits[1] with{At=0,Center="current"};
    var wave=ActionHit(g,"岩晶崩破",h,"burst","岩晶崩破",flat:BannerFlat(g,true));
    g.Wire(each,wave,"in","each");
    var healing=Healing(g,BannerHeal,Scale(g,g.Get(BannerDef),.5,"开场防御力的一半"),"active");
    var enabled=AllTrue(g,Is(g,BannerHeal),g.Op("ge",new AtomicEffects(g).Population("geo"),g.Const(2)));
    var pulse=PulseTask(g,"每 90 帧崩破、牵引与治疗",90,90,7,If(g,InTime(g,BannerQ),"大将威仪尚未结束",
      ChainParts(g,each,BannerPull(g),If(g,enabled,"四命且至少两名岩元素队员",healing))));
    g.Chain(hit,Status(g,BannerE,0),g.Set(BannerExtra,0),Status(g,BannerQ,540),buff,
      Seq(g,If(g,Is(g,BannerA1),"解锁不畏风雨",def),Steps(g,g.Write(BannerDef,g.Query("def")),mark,pulse)));
  }
}
