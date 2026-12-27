namespace Rotation;

sealed partial class AtomicActors {
  const string ChongSpeed="吐纳真定",ChongShard="追冰剑诀",ChongTrio="释凌咏冰",ChongClock="周天运转",
    ChongLast="四灵捧圣",ChongEnergy="浮云霜天",ChongField="重华叠霜领域";
  static void ChongTraits(J pkg){
    TalentFlags(pkg,("a1",ChongSpeed),("a4",ChongShard),("c1",ChongTrio),("c2",ChongClock),("c6",ChongLast));
    var g=new SkillCanvas(ChongEnergy);
    var ev=Watch(g,"damage","攻击冰元素附着的敌人");
    var aura=Property(g,ev,"aura");aura.Stat="cryo";
    var test=AllTrue(g,OwnSource(g,ev),Property(g,ev,"isActive","source"),aura,g.Op("not",InTime(g,ChongEnergy)),
      TypeIs(g,"normal","untyped","charge","plunge","skill","burst"));
    g.Chain(ev,g.Test(test,"自身站场且冷却结束"),HaltStatus(g,ChongEnergy,120),g.Cmd("skillEnergy","回复 1 点元素能量",ChongEnergy,1));
    AddTalent(pkg,"c4",g);
  }
  static BlueprintNode CooldownChange(SkillCanvas g,string title,double percent,BlueprintNode duration,string tags="",string receiver="active"){
    var part=g.N("constructMod",title,n=>{ModSignature.Select(n,ModSignature.Cooldown);n.Tags=tags;});
    g.Data(new AtomicEffects(g).Percent(percent,"冷却时间变化"),part);
    var binding=g.N("bindMod","在生效期内施放的新技能",n=>{n.Text="timer";n.Who="self";n.Hitlag=true;n.Key=title;n.Allowed=[];});
    g.Wire(part,binding,ModifierNodes.AddSlot(binding,"冷却时间修正"),"effect");
    g.Data(duration,binding,"duration");Target(g,binding,receiver);
    return binding;
  }
  const string ChongBank="重华叠霜 · 当前阵位",ChongOld="重华叠霜 · 甲",ChongNew="重华叠霜 · 乙";
  static BlueprintNode InsideFrost(SkillCanvas g){
    BlueprintNode Test(string slot){
      var inside=g.N("le",slot+" · 距阵心不超过八米");
      g.Wire(ReadHat(g,slot),inside,"a","distance");g.Data(g.Const(8),inside,"b");return inside;
    }
    var second=Is(g,ChongBank);
    return g.Op("or",g.Op("and",second,Test(ChongNew)),g.Op("and",g.Op("not",second),Test(ChongOld)),"当前角色在阵内");
  }
  void FrostBank(SkillCanvas root,string key,string slot,string previous,int bank,HitData h){
    var g=root.Group(key,"保存阵心与施放时面板 · "+slot);
    var early=Slot(g,previous,g.N("skillOrder","旧阵提前结束 · 改为本次起手后 81 帧落剑"));
    var replace=If(g,InTime(g,ChongField),"旧阵仍在持续",early);
    var host=Slot(g,slot,g.N("skillHost","以本次施放位置前方 1.5 米为阵心",n=>{
      n.Text="replace";n.Duration=737;n.SpawnY=1.5;
    }));
    var capture=Part(g,"skillCaptureStats","保存追冰剑诀施放面板");
    var save=Slot(g,slot,g.N("skillStorePanel","面板绑定本阵"));
    g.Wire(host,capture,"in","created");g.Wire(capture,save);g.Wire(capture,save,"stored","stored");
    var load=Slot(g,slot,g.N("skillLoadPanel","读取本阵施放时面板"));
    var enemies=EnemiesIn(g,"距此阵心最近的一个敌人",8,"object",1);enemies.Status="distance";
    var each=Iterate(g,enemies,"阵内有敌人时落剑");
    var final=h with{Kind="blunt",ICD="none",Units=1,Poise=100,Factor=0,Halt=0,Delay=0,Snapshot=0,Width=3.5,Center="current",Y=0};
    var blade=ActionHit(g,ChongShard,final,"skill","冰之灵刃",stored:load,keepCallbacks:true);
    g.Respond(blade,"contact",Shred(g,"追冰剑诀 · 降低冰元素抗性","cryo",g.Const(-.1),480));
    g.Wire(each,blade,"in","each");
    var fall=Steps(g,g.Test(Is(g,ChongShard),"解锁追冰剑诀"),load,each);
    BlueprintNode Countdown(int delay,string label){
      var timer=Slot(g,slot+" · 追冰剑",PulseTask(g,label,delay,60,1,fall));
      g.Wire(host,timer,"host","ref");
      return timer;
    }
    g.Wire(save,Countdown(655,"自然结束后落剑"));
    g.Wire(host,Countdown(81,"重施时替换原落剑倒计时"),"in","order");
    Seq(g,replace,Steps(g,g.Set(ChongBank,bank),host),"先处理旧阵，再登记新阵");
  }
  void LayeredFrost(SkillCanvas root,HitData h){
    FlagInputs(root,ChongShard,ChongSpeed,ChongClock);
    root.Resource(ChongBank,1).Exposed=false;
    root.Observe("重华叠霜领域剩余帧",root.Query("status",ChongField));
    root.Observe("浮云霜天冷却帧",root.Query("status",ChongEnergy));
    FrostBank(root,"frostA",ChongOld,ChongNew,0,h);
    FrostBank(root,"frostB",ChongNew,ChongOld,1,h);
    var g=root.Cue("blade","追冰剑诀 · 分开保存新旧两阵",0,false,"field",ChongField);
    If(g,Is(g,ChongBank),"轮换阵位",g.Invoke("frostA"),g.Invoke("frostB"));
    const string update="重华叠霜 · 更新";
    root.Resource(update,999999);
    // Both timer ticks and swaps request one binding site. Each caller of a
    // group has its own binding identity, so separate calls would stack.
    g=root.Group("infuse","向场上角色赋予附魔与冷却减免");
    var duration=g.Op("floor",Scale(g,TalentBy(g,1,0,"冰元素附魔秒数"),60,"秒转帧"));
    var ice=ActiveOnly(g,g.Cmd("skillInfuse","重华叠霜领域 · 冰元素附魔",ChongField,configure:n=>{n.Duration=120;n.Element="cryo";n.HitTag="any";}));
    var speed=ActiveBuff(g,ChongSpeed,"atkspd%",g.Const(.08),120);
    g.Data(duration,ice,"duration");g.Data(duration,speed,"duration");
    var grant=Steps(g,ice,If(g,Is(g,ChongSpeed),"解锁吐纳真定",speed));
    var reduce=CooldownChange(g,ChongClock,-15,duration);
    Seq(g,If(g,Is(g,ChongClock),"二命 · 所有武器",reduce),If(g,MeleeActive(g),"单手剑、双手剑、长柄武器",grant));
    root.Chain(root.Entry("统一刷新当前队员","change",variable:update),root.Test(InsideFrost(root),"当前队员在领域内"),root.Invoke("infuse"));
    g=root.Cue("ground","每秒刷新场上角色",0,false,"field",ChongField);
    Slot(g,ChongField,PulseTask(g,"领域内每秒赋予附魔",h.Delay,60,11,g.Add(update,1))).KeepOrder=true;
    Status(root.Cue("open","开启领域",h.Delay,true,"field",ChongField),ChongField,600);
    root.Chain(Watch(root,"swapIn","切换角色后立即刷新"),root.Test(InTime(root,ChongField),"领域存在"),root.Add(update,1));
  }
  void ChongFinish(SkillCanvas root){
    root.Resource(ChongTrio,1);
    var g=root.Cue("blades","第四段 · 三道冰刃",0,false,"extra","释凌咏冰");
    var h=casts.Value[id]["burst"].Hits[0] with{Width=1,Kind="none",Poise=0,Rate=[]};
    var emit=new List<BlueprintNode>{g.Test(Is(g,ChongTrio),"解锁一命")};
    for(int i=0;i<3;i++){
      int mark=53+i*5;
      emit.Add(ActionHit(g,ChongTrio+" · "+(i+1),h with{Delay=mark,Snapshot=mark},"untyped","冰刃",rate:g.Const(.5)));
    }
    g.Chain([..emit]);
  }
  void ChongBurst(SkillCanvas root,CastData p){
    root.Resource(ChongLast,1);
    var g=root.Cue("swords","灵刃 · 云开星落",0,false,"swords","灵刃落点");
    var shots=new List<BlueprintNode>();
    for(int i=0;i<4;i++){
      var h=i<3?p.Hits[i]:p.Hits[0] with{Delay=77,Snapshot=77};
      var shot=ActionHit(g,"云开星落 · "+(i+1),h,"burst","灵刃");
      var member=g.N("sampleObject","本次命中的敌人");Target(g,member,"current");
      var compare=g.Op("lt",Property(g,member,"hpRatio","object"),new AtomicEffects(g).Actor("hpRatio"),"目标生命比例低于自身");
      var bonus=AllTrue(g,Is(g,ChongLast),Property(g,member,"healthPool","object"),compare);
      g.Respond(shot,"before",If(g,bonus,"六命 · 逐目标判断",g.Cmd("skillHitStat","爆发伤害提高 15%",fallback:.15,configure:n=>n.Stat="dmg%")));
      shots.Add(i==3?If(g,Is(g,ChongLast),"六命 · 追加一柄灵刃",shot):shot);
    }
    ChainParts(g,[..shots]);
  }
}
