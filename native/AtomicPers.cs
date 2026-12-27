namespace Rotation;

sealed partial class AtomicActors {
  const string Pers="佩伊刻计",PersStacks="佩伊刻计 · 压力阶级",PersFire="碎冰加压 · 释放次数",PersPower="碎冰加压 · 结算阶级",
    PersHunt="潜猎",PersThorn="浮冰增压 · 灵息之刺间隔",PersA1="饱和深潜",PersA4="并流式冷凝机关",PersC1="深水与泡沫之梦",
    PersC2="企鹅与丰渥之国",PersC4="雪月与芦笛之舞",PersC6="梦晓与决意之刻",PersBonus="碎冰加压 · 伤害提升",
    PersChain="冻结、碎冰或超导 · 触发间隔",PersBuff="反应强化",PersLevel="反应强化 · 层数";
  static void PersVars(SkillCanvas g){
    FlagInputs(g,PersA1,PersA4,PersC1,PersC2,PersC4,PersC6);
    g.Resource(PersStacks,4);g.Resource(PersFire,999999);g.Resource(PersPower,4);
  }
  static BlueprintNode HighPressure(SkillCanvas g)=>AllTrue(g,Has(g,Pers),Same(g,PersStacks,4));
  static void PersTraits(J pkg){
    TalentFlags(pkg,("a1",PersA1),("a4",PersA4),("c1",PersC1),("c2",PersC2),("c4",PersC4),("c6",PersC6));
  }
  static void PersReactions(SkillCanvas g){
    g.Resource(PersLevel,3);
    var ev=Watch(g,"reaction","冻结、碎冰、超导与星超导");
    BlueprintNode IsKey(string key)=>g.N("eventKey","本次反应",n=>n.Key=key);
    var reacts=new[]{"shatter","frozen","superconduct","stellarconduct"}.Select(IsKey).Aggregate((a,b)=>g.Op("or",a,b));
    var self=AllTrue(g,Property(g,ev,"isSelf","source"),Property(g,ev,"isEnemy"),reacts);
    var shatter=If(g,AllTrue(g,IsKey("shatter"),Is(g,PersA4)),PersA4,HaltStatus(g,PersBonus,300));
    var old=g.Choose(Has(g,PersBuff),g.Get(PersLevel),g.Const(0),"到期清层");
    var add=g.Write(PersLevel,g.Op("add",old,g.Const(1)));
    var atk=GiveStat(g,PersC4,"atk%",Scale(g,g.Op("min",g.Get(PersLevel),g.Const(2)),.09),360);
    var cd=GiveStat(g,PersC6,"cd",Scale(g,g.Get(PersLevel),.12),360);
    var grow=Steps(g,g.Test(AllTrue(g,Is(g,PersC4),g.Op("not",Has(g,PersChain))),"每 0.3 秒一次"),HaltStatus(g,PersChain,18),
      add,HaltStatus(g,PersBuff,360),atk,If(g,Is(g,PersC6),PersC6,cd));
    g.Chain(ev,g.Test(self,"自身对敌人触发"),Seq(g,shatter,grow));
  }
  static readonly Dictionary<string,int> PersHigh=new(){["attack"]=53,["skill"]=42,["burst"]=42,["dash"]=43,["jump"]=41,["swap"]=51};
  static readonly Dictionary<string,int> PersLow=new(){["attack"]=53,["skill"]=47,["burst"]=47,["dash"]=47,["jump"]=47,["swap"]=51};
  static void PressureTiming(SkillCanvas g,BlueprintNode m,int length,int queue,Dictionary<string,int> after,bool normal){
    PersVars(g);var high=HighPressure(g);var clock=Has(g,Pers);
    void Set(string key,int regular,int low,int full){
      var standard=g.Const(regular);
      if(!normal)standard=g.Choose(clock,g.Const(low),standard,"低阶碎冰加压或上挑");
      g.Data(g.Choose(high,g.Const(full),standard,"四阶碎冰加压"),m,key);
    }
    Set("length",length,55,59);Set("queue",queue,47,41);
    foreach(string k in after.Keys.Union(PersHigh.Keys)){
      int t=after.GetValueOrDefault(k,length);m.Timing.Cancel[k]=t;
      Set("after_"+k,t,PersLow.GetValueOrDefault(k,55),PersHigh.GetValueOrDefault(k,59));
    }
    if(normal){
      g.Data(high,m,"normalAsSkill");g.Data(g.Op("not",high),m,"speed");
      g.Data(g.Choose(high,g.Const(1),g.Const(0)),m,"nextNormal");
    }else{
      g.Data(clock,m,"followup");g.Data(clock,m,"keepCooldown");
      g.Data(g.Choose(Has(g,PersHunt),g.Const(180),g.Const(600),"潜猎期间缩短冷却"),m,"cooldown");
    }
  }
  void PersNormal(SkillCanvas g,BlueprintNode basic,HitData h,int i){
    int delay=h.Snapshot+(i==1?9:10);
    var extra=h with{Element="cryo",ICD="pair",IcdTag="ElementalArt",IcdGroup="Default",Snapshot=delay,
      Delay=delay,Poise=25,Halt=0,Factor=0,Defense=false};
    var factor=g.Choose(Has(g,PersHunt),g.Const(2),g.Const(1),"潜猎 · 霜寒伤害及压力积累翻倍");
    var frost=ActionHit(g,"佩伊刻计 · 霜寒",extra,"skill","霜寒",rate:g.Op("multiply",factor,TalentBy(g,1,0,"霜寒倍率")));
    var add=Steps(g,g.Test(Has(g,Pers),"佩伊刻计持续中"),frost,g.Change(PersStacks,factor));
    If(g,HighPressure(g),"四阶压力替换普通攻击",g.Add(PersFire,1),Steps(g,basic,add));
  }
}
