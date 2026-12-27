namespace Rotation;

sealed partial class AtomicActors {
  const string Butterfly="彼岸蝶舞",ButterflyPower="彼岸蝶舞 · 起手转化攻击力",ButterflyExtra="彼岸蝶舞 · 重击接续",
    ButterflyOrb="彼岸蝶舞 · 产球间隔",Blood="血梅香",Scarlet="赤团开时斜飞去",Incense="最不安神晴又复雨";
  static BlueprintNode ButterflyActive(SkillCanvas g)=>g.Op("or",InTime(g,Butterfly),InTime(g,ButterflyExtra),"彼岸蝶舞或重击接续");
  static void ButterflyTraits(J pkg){
    TalentFlags(pkg,("c1",Scarlet),("c2",Incense));
    var g=new SkillCanvas("蝶隐之时");
    const string grant="蝶隐之时 · 待生效";
    g.Resource(grant,1);
    var share=GiveStat(g,g.Doc.Name,"cr",g.Const(.12),480);Target(g,share,"others");
    var end=Steps(g,g.Test(Is(g,grant),"本轮蝶舞结束"),g.Set(grant,0),share);
    g.Chain(g.Entry("施放蝶引来生","preSkill"),g.Set(grant,1),g.Timer(554,"自然结束时",end,"independentCharacter"));
    g.Wire(g.Entry("换人时提前结束","swap"),end);
    AddTalent(pkg,"a1",g);
    g=new SkillCanvas("伴君眠花房");
    var exit=Watch(g,"exit","标记目标倒下");
    var bonus=GiveStat(g,g.Doc.Name,"cr",g.Const(.12),900);Target(g,bonus,"others");
    g.Chain(exit,g.Test(TargetMark(g,Blood,"target"),"持有血梅香"),bonus);
    AddTalent(pkg,"c4",g);
    const string save="幽蝶能留一缕芳";
    g=new SkillCanvas(save);
    var before=Watch(g,"beforeLoss","自身承受致命伤害前");
    var survive=g.Cmd("skillSurvive","保留一点生命值",fallback:1,configure:n=>n.Duration=0);
    g.Chain(before,g.Test(AllTrue(g,Property(g,before,"isSelf"),g.Op("not",Has(g,save))),"自身且保护就绪"),survive);
    const string ward=save+" · 强化";
    var boost=g.Group("boost","低血判定与六十秒间隔");
    var low=boost.Op("le",new AtomicEffects(boost).Actor("hpRatio"),boost.Const(.25),"生命值不高于 25%");
    boost.Chain(boost.Test(AllTrue(boost,low,boost.Op("not",Has(boost,save))),"六命就绪"),Status(boost,save,3600),
      HaltStatus(boost,ward,600),GiveStat(boost,save,"cr",boost.Const(1),600),
      AllResistance(boost,boost.Const(2,"所有元素和物理抗性提高 200%"),save,600));
    g.Wire(survive,g.Invoke("boost"));
    foreach(var key in new[]{"drain","hurt"}){
      var loss=Watch(g,key,key=="drain"?"消耗生命值":"受到伤害");
      g.Chain(loss,g.Test(OwnSource(g,loss),"自身损失生命值"),g.Invoke("boost"));
    }
    var hp=new AtomicEffects(g).Actor("currentHP");
    var test=Steps(g,g.Test(AllTrue(g,g.Op("gt",hp,g.Const(0)),g.Op("lt",hp,g.Const(2))),"濒死时"),g.Invoke("boost"));
    g.Wire(g.Entry("开始战斗","init"),Steps(g,StancePoise(g,ward,100),PulseTask(g,"濒死检查",1,120,36000,test,true)));
    AddTalent(pkg,"c6",g);
  }
  void ButterflyCast(SkillCanvas root,CastData p){
    root.Resource(ButterflyPower,999999).Real=true;
    var buff=GiveStat(root,Butterfly,"atk",root.Choose(ButterflyActive(root),root.Get(ButterflyPower),root.Const(0)));
    buff.Shared=true;
    root.Chain(root.Entry("初始化攻击力转化","init"),buff,StancePoise(root,Butterfly,50,root.Op("or",Has(root,Butterfly),Has(root,ButterflyExtra))));
    root.Chain(root.Entry("换人移除强化","swap"),Status(root,Butterfly,0),Status(root,ButterflyExtra,0));
    var g=root.Cue("life","起手 · 生命消耗与攻击力转化",0,false,"state","彼岸蝶舞");
    var hp=g.Op("multiply",g.Query("hp"),Ratio(g,1,0,"生命上限转攻击"));
    var cap=Scale(g,g.Query("baseAtk"),4,"基础攻击力的四倍");
    var loss=Scale(g,new AtomicEffects(g).Actor("currentHP"),.3,"当前生命值的 30%");
    g.Chain(g.Write(ButterflyPower,g.Op("min",hp,cap,"攻击力提升")),HaltStatus(g,Butterfly,554),
      g.Cmd("skillDrain","消耗生命值",Butterfly,value:loss,configure:n=>n.Who="self"),
      ActionHit(g,"蝶引来生 · 接触",p.Hits[0],"untyped","接触"));
  }
  static void ButterflySnapshot(SkillCanvas g,BlueprintNode snapshot){
    var el=g.N("menuValue","彼岸蝶舞 · 火元素",n=>MenuCatalog.Configure(n,"attack/element","pyro"));
    g.Wire(el,snapshot,"snapshotElement","menu");g.Data(ButterflyActive(g),snapshot,"snapshotWhen");
  }
  static BlueprintNode ButterflyParticles(SkillCanvas g){
    var roll=DrawReal(g,"微粒数量判定");
    var count=g.Choose(g.Op("lt",roll,g.Const(.5)),g.Const(3),g.Const(2),"二至三枚火元素微粒");
    var gain=g.Cmd("skillParticle","产生火元素微粒",ButterflyOrb,value:count,configure:n=>n.Element="pyro");
    var ready=AllTrue(g,ButterflyActive(g),g.Op("not",Has(g,ButterflyOrb)));
    return Steps(g,g.Test(ready,"强化期间每五秒至多一次"),HaltStatus(g,ButterflyOrb,300),roll,gain);
  }
  BlueprintNode BloodMark(SkillCanvas g){
    var slot=g.N("skillSlot","血梅香 · 各目标独立",n=>{n.Key=Blood;n.PerObject=true;});
    var pulse=g.N("skillCycle","每四秒结算血梅香",n=>{n.Text="replace";n.Delay=240;n.Num=240;n.Max=36000;n.Duration=0;});
    Target(g,pulse,"current","clock");g.Wire(slot,pulse,"slot","slot");
    var end=g.N("skillDismiss","敌人标记失效时结束");g.Wire(slot,end,"slot","slot");
    var h=Spell(1,1,"pyro",1,0,0,kind:"none",center:"current");
    var flat=g.Choose(Is(g,Incense),Scale(g,g.Query("hp"),.1,"二命 · 生命值上限的 10%"),g.Const(0));
    var tick=ActionHit(g,Blood,h,"skill",Blood,rate:TalentBy(g,1,1,"战技血梅香倍率"),flat:flat,candidates:Members(g,"current"));
    g.Wire(pulse,If(g,TargetMark(g,Blood),"标记未消失",tick,end),"in","pulse");
    var start=If(g,g.Op("not",TargetMark(g,Blood)),"首次标记时建立周期",pulse);
    return Seq(g,start,MarkFor(g,Blood,570),"刷新持续时间并保留跳伤时钟");
  }
  static void ButterflyFall(SkillCanvas g,BlueprintNode m,StepData step,bool high){
    var buff=ButterflyActive(g);
    int length=high?77:75;
    var enhanced=high?new Dictionary<string,int>{{"attack",60},{"skill",59},{"burst",59},{"walk",76},{"swap",63}}
      :new(){{"attack",58},{"skill",58},{"burst",58},{"walk",74},{"swap",61}};
    if(length!=step.Length)g.Data(g.Choose(buff,g.Const(length),g.Const(step.Length)),m,"length");
    foreach(string k in step.Frames.Keys.Union(enhanced.Keys)){
      int old=step.Frames.GetValueOrDefault(k,step.Length),now=enhanced.GetValueOrDefault(k,length);
      if(old==now)continue;
      m.Timing.Cancel[k]=old;
      g.Data(g.Choose(buff,g.Const(now),g.Const(old),"彼岸蝶舞 · 下落攻击接续"),m,"after_"+k);
    }
  }
  static void ButterflyMotion(SkillCanvas g,BlueprintNode m,int i){
    if(i==1){m.Timing.Cancel["charge"]=16;g.Data(ButterflyActive(g),m,"normalized_charge");}
    if(i==4)g.Data(g.Choose(ButterflyActive(g),g.Const(36),g.Const(37)),m,"after_attack");
    if(i!=5)return;
    var wait=g.Choose(ButterflyActive(g),g.Const(27),g.Const(23));
    foreach(var key in m.Timing.Cancel.Keys)g.Data(wait,m,"after_"+key);
    g.Data(wait,m,"queue");
  }
  void ButterflyNormal(SkillCanvas root,HitData h,int i,int j,string label){
    var enhanced=h with{Width=i switch{0 or 4=>2.3,1=>1.9,2=>2.6,3=>2.2,_=>2.8},Angle=i==0?180:h.Angle};
    if(i==4&&j==1)enhanced=enhanced with{Width=2.2,Length=3.2};
    var cast=root.Cue("blow"+j,label,0,false,"hits","普通攻击 · 出手");
    var plain=ActionHit(cast,label,h,"normal","普通攻击");
    var fiery=ActionHit(cast,label+" · 彼岸蝶舞",enhanced,"normal","强化普通攻击");
    cast.Respond(fiery,"contact",ButterflyParticles(cast));
    var frame=i==5?27:i==4&&j==0?15:h.At;
    If(cast,ButterflyActive(cast),"彼岸蝶舞扩大范围",
      cast.Timer(frame,"强化出手",fiery,"independentCharacter"),cast.Timer(h.At,"普通出手",plain,"independentCharacter"));
  }
  void ButterflyCharge(J pkg,StepData step){
    var root=new SkillCanvas(Title(0)+" · 重击");
    FlagInputs(root,Scarlet,Incense);
    var active=ButterflyActive(root);
    var m=root.Motion(step.Queue,new(step.Frames),step.Speed);
    m.Timing.ChargeMode=step.Gate;
    var index=root.Query("normalIndex");
    void Frame(string key,int normal,int fast){
      var value=root.Choose(active,root.Const(fast),root.Const(normal));
      root.Data(value,m,key);
    }
    Frame("length",62,42);Frame("queue",19,1);
    foreach(var key in new[]{"attack","skill","burst","dash","jump"}){
      m.Timing.Cancel.TryAdd(key,step.Length);
      int normal=step.Frames.GetValueOrDefault(key,step.Length);
      if(key is "dash" or "jump"){
        var gap=ByTier(root,index,"普攻段数 · 取消窗口",key=="dash"?1:2,key=="dash"?4:5,2,3,3);
        var frames=root.Choose(root.Op("eq",index,root.Const(0)),root.Const(500),gap);
        root.Data(root.Choose(active,frames,root.Const(normal)),m,"after_"+key);
      }else Frame("after_"+key,normal,key=="burst"?33:42);
    }
    root.Data(root.Choose(AllTrue(root,active,Is(root,Scarlet)),root.Const(0),root.Const(step.Cost)),m,"stamina");
    var g=root.Cue("charge0","重击与血梅香",0,false,"charged","重击 · 发射");
    var h=step.Hits[0];
    var plain=ActionHit(g,"普通重击",h,"charge","重击");
    var fire=ActionHit(g,"彼岸蝶舞 · 重击",h with{Delay=3,Kind="slash"},"charge","重击",keepCallbacks:true);
    g.Respond(fire,"contact",ButterflyParticles(g));g.Respond(fire,"contact",BloodMark(g));
    var over=HaltStatus(g,ButterflyExtra,108);
    g.Data(g.Op("add",g.Query("status",Butterfly),g.Const(108),"保留至重击接续结束"),over,"duration");
    If(g,ButterflyActive(g),"强化重击",Steps(g,over,fire),plain);
    var ev=Watch(root,"animation","下一动作开始");
    var state=new AtomicEffects(root);
    var stop=AllTrue(root,state.StateIs(ev,"prevState","charge"),root.Op("not",state.StateIs(ev,"nextState","burst")),Has(root,ButterflyExtra));
    root.Chain(ev,root.Test(stop,"未接元素爆发时取消延长"),Status(root,ButterflyExtra,0));
    pkg["actor"]["stamina"]=step.Cost;
    Install(pkg,"charge",root,step);
  }
}
