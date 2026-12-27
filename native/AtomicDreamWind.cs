namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode DreamShred(SkillCanvas g){
    BlueprintNode Renew(){
      var near=EnemiesIn(g,"二十米范围内的敌人",20);
      return Steps(g,[..new[]{"anemo","pyro","hydro","electro","cryo"}.Select(el=>{
        var title=DreamC2+" · 降低"+ActorOps.AuraName(el)+"抗性";
        var lower=g.Cmd("skillResist",title,title,-.2,configure:n=>{n.Element=el;n.Hitlag=true;n.Duration=60;});
        g.Wire(near,lower,"objects","objects");return lower;
      })]);
    }
    return ChainParts(g,Renew(),PulseTask(g,DreamC2,42,42,15,Steps(g,g.Test(Has(g,Dream)),Renew()),true));
  }
  static BlueprintNode DreamStar(SkillCanvas g)=>g.Op("eq",g.Query("radiance"),g.Const(2),"星扩散领域内");
  BlueprintNode DreamExtra(SkillCanvas g,string name,bool star,int delay,int multi,int poise=0){
    var h=Spell(1,0,"anemo",1,delay,poise,star?0:1,delay,"victim","none") with{Scaling="em",IgnoreDefense=star?1:0};
    var strike=ActionHit(g,name,h,"untyped","额外攻击",rate:g.Const(multi,"元素精通倍率"));
    if(star){
      StrikeNodes.Show(strike,"reaction");g.Wire(Part(g,"skillReaction","直接星扩散",n=>n.Num=2),strike,"reaction","setting");
    }
    return strike;
  }
  void DreamRevelation(J pkg){
    const string store="魔女的谕示 · 共享精通",ready="梦浮 · 下次战技强化",cooldown="梦浮 · 强化间隔";
    var g=new SkillCanvas("魔女的谕示 · 元素精通与梦浮强化");
    g.Resource(store,999999).Real=true;
    var share=GiveStat(g,store,"em",g.Choose(Has(g,Dream),g.Get(store),g.Const(0)),0,"team");
    share.Shared=true;
    g.Chain(g.Entry("记录开局精通","init"),g.Test(DreamRevealed(g)),g.Write(store,Scale(g,g.Query("em"),.1)),share);
    var reaction=Watch(g,"reaction","触发扩散或星扩散");
    var open=AllTrue(g,DreamRevealed(g),OwnSource(g,reaction),MarchSwirl(g),Property(g,reaction,"isEnemy"),g.Op("not",Has(g,cooldown)));
    g.Chain(reaction,g.Test(open,"每 2.5 秒一次"),HaltStatus(g,cooldown,150),
      g.Timer(15,"短暂延迟后强化",Status(g,ready,36000),"independentCharacter"));
    var before=Watch(g,"beforeHit","战技命中前");
    var powered=AllTrue(g,Has(g,ready),OwnSource(g,before),TypeIs(g,"skill"));
    var extra=If(g,DreamStar(g),"领域内追加星扩散",DreamExtra(g,"梦浮 · 星扩散",true,12,10,30));
    g.Chain(before,g.Test(powered),g.Timer(15,"允许同时命中多名敌人",Status(g,ready,0),"independentCharacter"),
      g.Cmd("skillHitFlat","本次战技基础伤害提升",value:Scale(g,g.Query("em"),10)),extra);
    AddTalent(pkg,"innate",g);
  }
  void DreamTraits(J pkg){
    DreamWalk(pkg);DreamRevelation(pkg);
    TalentFlags(pkg,("c4",DreamC4));
    var g=new SkillCanvas(DreamA1);
    g.Resource(DreamExtension,2);
    var swirl=Watch(g,"reaction","自身触发扩散或星扩散");
    var extend=AllTrue(g,OwnSource(g,swirl),MarchSwirl(g),Has(g,Dream),Property(g,swirl,"isEnemy"),g.Op("not",Has(g,DreamA1)),g.Op("lt",g.Get(DreamExtension),g.Const(2)));
    var left=g.Op("add",g.Query("status",Dream),g.Const(1),"延长后的梦浮帧数");
    g.Chain(swirl,g.Test(extend,"每 0.3 秒一次，至多两次"),g.Add(DreamExtension,1),HaltStatus(g,DreamA1,18),
      g.Cmd("skillExtend","梦浮延长 2.5 秒",Dream,configure:n=>n.Duration=150),DreamLock(g,301,left));
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas("昼想夜梦");
    var hit=Watch(g,"beforeHit","其他队员的攻击命中");
    var elem=MarchKinds.Select(el=>g.N("eventElement",ActorOps.AuraName(el),n=>n.Element=el)).Aggregate((a,b)=>g.Op("or",a,b));
    var ally=AllTrue(g,Has(g,Dream),Property(g,hit,"isEnemy"),g.Op("not",OwnSource(g,hit)),g.Op("not",Has(g,"昼想夜梦 · 冷却")));
    g.Chain(hit,g.Test(ally),g.Test(elem,"火、水、雷、冰元素伤害"),HaltStatus(g,"昼想夜梦 · 冷却",18),
      GiveStat(g,"昼想夜梦","em",g.Const(100),240));
    AddTalent(pkg,"a4",g);
    g=new SkillCanvas(DreamC1);FlagInputs(g,DreamC1);g.Resource(DreamEM,999999).Real=true;
    g.Wire(g.Entry("开启二十三夜待","init"),g.Set(DreamC1,1));
    var mark=Watch(g,"beforeHit","扩散伤害结算前");
    var wind=TypeIs(g,"swirl");
    var star=g.Op("and",TypeIs(g,"reactionstellarswirl"),g.N("eventElement","星扩散 · 风元素",n=>n.Element="anemo"));
    var flat=FieldNumber(g,mark,"flatDamage","本击附加值");
    var consume=AllTrue(g,TargetMark(g,DreamMark,"target"),g.Op("or",wind,star),g.Op("gt",flat,g.Const(0)));
    var add=g.Cmd("skillHitFlat","二十三夜待 · 提升本击伤害",value:g.Op("multiply",g.Get(DreamEM),g.Choose(wind,g.Const(11),g.Const(5.5))));
    var clear=g.Cmd("skillMarkEnemy","消耗目标标记",DreamMark,configure:n=>n.Duration=0);Target(g,clear,"target");
    g.Chain(mark,g.Test(consume),add,clear,If(g,DreamStar(g),"领域内改为星扩散",DreamExtra(g,"二十三夜待 · 星扩散",true,0,4),DreamExtra(g,"二十三夜待 · 风元素",false,0,10)));
    AddTalent(pkg,"c1",g);
    g=new SkillCanvas(DreamC2);FlagInputs(g,DreamC2);
    const string key="梦浮 · 队友元素伤害加成";g.Resource(key,99999).Real=true;
    var factor=Scale(g,new AtomicEffects(g).Actor("nonExtra","em"),.0004,"每点精通提高 0.04%");
    var list=new List<BlueprintNode>{g.Entry("全队元素伤害加成","init"),g.Set(DreamC2,1),
      PulseTask(g,"每半秒重新取样",30,30,36000,g.Write(key,factor),true)};
    foreach(string el in MarchKinds){
      var buff=GiveStat(g,DreamC2+" · "+ActorOps.AuraName(el),el+"%",g.Choose(Has(g,Dream),g.Get(key),g.Const(0)));
      Target(g,buff,"others");list.Add(buff);
    }
    g.Chain([..list]);AddTalent(pkg,"c2",g);
    DreamCritical(pkg);
  }
  static void DreamCritical(J pkg){
    const string key="慕念萦心间",bank=key+" · 超出五百的元素精通";
    var g=new SkillCanvas(key);g.Resource(bank,500).Real=true;
    var em=new AtomicEffects(g).Actor("nonExtra","em");
    var gain=g.Op("max",g.Const(0),g.Op("subtract",em,g.Const(500)));
    BlueprintNode Update()=>g.Write(bank,g.Op("min",g.Const(500),gain,"上限 500 点"));
    BlueprintNode Boost(string k,string label,double factor){
      var val=GiveStat(g,key+" · "+label,k,Scale(g,g.Get(bank),factor));val.Shared=true;return val;
    }
    g.Chain(g.Entry("谕示 · 每半秒更新","init"),g.Test(DreamRevealed(g)),Update(),PulseTask(g,"精通转化",30,30,36000,Update(),true),
      Boost("cr","暴击率",.0004),Boost("cd","暴击伤害",.0016));
    var ev=Watch(g,"beforeHit","扩散伤害");
    BlueprintNode Fixed(string stat,double value){
      var current=FieldNumber(g,ev,"snapshot"+stat.ToUpperInvariant(),"当前快照");
      return g.Cmd("skillHitStat","固定"+(stat=="cr"?"暴击率":"暴击伤害"),value:g.Op("subtract",g.Const(value),current),configure:n=>n.Stat=stat);
    }
    g.Chain(ev,g.Test(g.Op("and",Has(g,Dream),TypeIs(g,"swirl"))),Fixed("cr",.3),Fixed("cd",1));
    foreach(var (hook,tag) in new[]{("beforeHit","stellarswirl"),("beforeReaction","reactionstellarswirl")}){
      g.Chain(Watch(g,hook,"星扩散 · "+(hook=="beforeHit"?"直接伤害":"成员贡献")),g.Test(g.Op("and",Has(g,Dream),TypeIs(g,tag))),
        g.Cmd("skillHitStat","星扩散暴击率提升",fallback:.1,configure:n=>n.Stat="cr"),
        g.Cmd("skillHitStat","星扩散暴击伤害提升",fallback:.2,configure:n=>n.Stat="cd"));
    }
    AddTalent(pkg,"c6",g);
  }
}
