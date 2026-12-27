namespace Rotation;

sealed partial class AtomicActors {
  const string MoonPhase="月转时隙",PhaseLight="时隙浮光",PhaseIndex="已施放灵驹飞踏次数",PhaseHorse="灵驹飞踏",
    PhaseStance="金铗点桂 · 起手形态",PhaseGlow="月涣华",PhaseRabbit="月下素娥降仙",PhaseFall="素娥降仙 · 附加伤害",
    PhaseFirst="出勃然而入寥然",PhaseBoost="首次灵驹飞踏",PhaseSecond="化于生而死于尸",PhaseFourth="魂魄往而身从之",
    PhaseSixth="天地忽如一远行",PhaseParticle="月转时隙 · 产球间隔",PhaseNormalCD="时隙浮光 · 普攻间隔",
    PhaseMoonCD="时隙浮光 · 月结晶间隔",PhaseClock="月转时隙 · 自动积攒",PhaseOver="额外浮光 · 擢升值",PhaseRise="月结晶擢升";

  static void MoonPhaseInput(SkillCanvas root,BlueprintNode m,int i){
    root.Resource(PhaseStance,1,0,false,true);
    PhaseInputs(root);
    root.Wire(root.Entry("记录起手形态","begin"),root.Write(PhaseStance,root.Choose(Has(root,MoonPhase),root.Const(1),root.Const(0))));
    if(i==0)root.Data(root.Op("and",Is(root,PhaseFourth),Has(root,MoonPhase),"月转时隙保留普攻段数"),m,"keepNormal");
  }
  static void PhaseInputs(SkillCanvas g){
    FlagInputs(g,PhaseFourth,PhaseSixth);
    g.Resource(PhaseLight,100).Real=true;
  }
  static BlueprintNode PhaseGain(SkillCanvas g,double n)=>
    g.Change(PhaseLight,g.Choose(Is(g,PhaseSixth),g.Const(n*1.5),g.Const(n),"六命 · 积攒效率提高 50%"));

  static void PhaseContact(SkillCanvas g,BlueprintNode hit,bool stride,bool final=false){
    var draw=DrawReal(g,"命中时产球判定");
    var orb=g.Cmd("skillParticle","生成岩元素微粒",PhaseParticle,1,configure:n=>n.Element="geo");
    var gain=If(g,g.Op("le",draw,g.Const(.67)),"67% 概率",Steps(g,HaltStatus(g,PhaseParticle,120),orb));
    var particle=If(g,g.Op("not",Has(g,PhaseParticle)),"每两秒至多一次",Steps(g,draw,gain));
    var extra=stride
      ?If(g,Is(g,PhaseFourth),"灵驹飞踏命中获得月涣华",Status(g,PhaseGlow,1800))
      :If(g,g.Op("not",Has(g,PhaseNormalCD)),"每半秒积攒一次",Steps(g,HaltStatus(g,PhaseNormalCD,30),PhaseGain(g,5)));
    g.Respond(hit,"contact",final?ChainParts(g,particle,extra,Status(g,PhaseBoost,0)):Seq(g,particle,extra));
  }
  void MoonPhaseNormal(SkillCanvas g,HitData h,int i,int j,BlueprintNode plain){
    var hit=h with{Element="geo",Kind="blunt",Scaling="def",NoInfusion=true,Halt=i==2&&j==1?1.2:h.Halt,Poise=new[]{52.9,48.7,32.3,81.5}[i]};
    var geo=ActionHit(g,MoonPhase+" · 第 "+(i+1)+" 段",hit,"normal",MoonPhase,rate:TalentBy(g,1,i+j+(i==3?1:0),"强化普攻倍率"));
    PhaseContact(g,geo,false);
    var attack=geo;
    if(i==3){
      var data=Spell(1,5,"geo",4,0,0,1,0,"owner","none") with{Y=2.5,NoInfusion=true,Scaling="def",IgnoreDefense=1};
      var factor=g.Choose(Has(g,PhaseGlow),g.Const(2.5),g.Const(1),"月涣华 · 原伤害的 250%");
      var value=g.Op("multiply",TalentBy(g,1,5,"额外攻击倍率"),factor);
      var extra=ActionHit(g,"满辉 · 末段月结晶",data,"directlunarcrystallize","月结晶",rate:value);
      PhaseContact(g,extra,false);
      var follow=g.Timer(20,"延后 20 帧追击",Steps(g,extra,Status(g,PhaseGlow,0)),"independentCharacter");
      attack=Steps(g,geo,If(g,MoonsignFull(g),"满辉 · 追加月结晶",follow));
    }
    If(g,Is(g,PhaseStance),"普攻起手时处于月转时隙",attack,plain);
  }
  BlueprintNode MoonPhaseCharge(SkillCanvas g,HitData h,int i,BlueprintNode plain){
    var enhanced=h with{Element="geo",Kind="blunt",NoInfusion=true,Scaling="def",Poise=60};
    var geo=ActionHit(g,MoonPhase+" · 重击",enhanced,"charge",MoonPhase,rate:TalentBy(g,1,6+i,"强化重击倍率"));
    return If(g,Has(g,MoonPhase),"月转时隙强化重击",geo,plain);
  }
  BlueprintNode PhaseStride(SkillCanvas g,bool second){
    int row=second?9:8;
    var data=Spell(1,row,"geo",3.5,0,second?50:75,second?0:1) with{
      Y=2.5,Scaling="def",IgnoreDefense=second?1:0,Halt=1.2,Factor=.01
    };
    BlueprintNode extra=null;
    if(second){
      var rate=g.Choose(g.Op("and",Is(g,PhaseSecond),MoonsignFull(g)),g.Const(5.5),g.Const(.6),"二命满辉 · 550% 防御力");
      extra=g.Choose(Has(g,PhaseFall),g.Op("multiply",rate,g.Query("def")),g.Const(0),"素娥降仙附加值");
    }
    var hit=ActionHit(g,PhaseHorse+(second?" · 月结晶":" · 第一段"),data,second?"directlunarcrystallize":"skill",PhaseHorse,flat:extra);
    PhaseContact(g,hit,true,second);
    if(!second)return hit;
    var once=g.Cmd("skillReact","首次灵驹飞踏第二段加成",PhaseFirst,2.2,
      configure:n=>{n.HitTag="directlunarcrystallize";n.Duration=1;});
    return Seq(g,If(g,Has(g,PhaseBoost),"首段接续尚未命中",once),hit);
  }
  void MoonPhaseSkill(SkillCanvas root,BlueprintNode m,CastData p){
    PhaseInputs(root);
    FlagInputs(root,PhaseFirst,PhaseSecond,PhaseRabbit);
    root.Resource(PhaseIndex,5);
    root.Resource(PhaseOver,1).Real=true;
    var mode=Has(root,MoonPhase);
    root.Data(mode,m,"followup");root.Data(mode,m,"keepCooldown");
    root.Data(root.Choose(root.Op("lt",root.Get(PhaseLight),root.Const(70)),root.Const(1),root.Const(0),"浮光不足则等待"),m,"followupCD");
    AlternateTiming(root,m,p,mode,61,42,new(){["attack"]=45,["skill"]=54,["burst"]=45,["dash"]=42,["jump"]=43,["walk"]=47});
    root.Chain(root.Entry("退场结束月转时隙","swap"),Status(root,MoonPhase,0),Status(root,PhaseGlow,0),StopSample(root,PhaseClock));
    var moon=Watch(root,"reaction","全队触发月结晶");
    var ready=AllTrue(root,root.N("eventKey","月结晶",n=>n.Key="lunarcrystallize"),Has(root,MoonPhase),root.Op("not",Has(root,PhaseMoonCD)));
    root.Chain(moon,root.Test(ready,"四秒一次，飞踏重置"),HaltStatus(root,PhaseMoonCD,240),PhaseGain(root,35));

    var g=root.Cue("phase",Title(1),0,false,"hits","元素战技");
    var prep=ActionHit(g,"月转时隙 · 切换",p.Hits[0],"untyped",MoonPhase);
    var tick=If(g,Has(g,MoonPhase),"月转时隙仍在持续",PhaseGain(g,1),StopSample(g,PhaseClock));
    var pulse=Slot(g,PhaseClock,PulseTask(g,"每 6 帧积攒浮光",6,6,300,tick));
    var initial=If(g,Is(g,PhaseFirst),"一命 · 获得浮光和首次飞踏加成",Steps(g,g.Set(PhaseLight,100),HaltStatus(g,PhaseBoost,900)));
    var fall=If(g,Is(g,PhaseRabbit),PhaseRabbit,HaltStatus(g,PhaseFall,240));
    var gain=ChainParts(g,PhaseGain(g,1),pulse,fall,initial);
    var start=Steps(g,prep,HaltStatus(g,MoonPhase,918),g.Set(PhaseIndex,0),g.Timer(18,"切换后开始积攒浮光",gain,"independentCharacter"));

    var surplus=Scale(g,g.Op("subtract",g.Get(PhaseLight),g.Const(70)),.016,"每超出一点擢升 1.6%");
    BlueprintNode Elevate(string tag)=>g.Cmd("skillElevation",ActorOps.Filters[tag]+"擢升",PhaseSixth+" · "+tag,
      value:g.Choose(Has(g,PhaseRise),g.Get(PhaseOver),g.Const(0),"擢升持续三秒"),configure:n=>n.HitTag=tag);
    var six=Steps(g,g.Write(PhaseOver,surplus),HaltStatus(g,PhaseRise,180),Elevate("directlunarcrystallize"),Elevate("lunarcrystallize"),g.Set(PhaseLight,0));
    var consume=If(g,Is(g,PhaseSixth),"六命消耗全部浮光",six,g.Add(PhaseLight,-70));
    var maximum=g.Choose(Is(g,PhaseFirst),g.Const(5),g.Const(4),"一命增加一次飞踏");
    var leave=If(g,g.Op("ge",g.Get(PhaseIndex),maximum),"达到次数上限",Steps(g,Status(g,MoonPhase,0),StopSample(g,PhaseClock)));
    var follow=ChainParts(g,g.Timer(30,"灵驹飞踏 · 第一段",PhaseStride(g,false),"independentCharacter"),
      g.Timer(34,"灵驹飞踏 · 第二段",PhaseStride(g,true),"independentCharacter"),Status(g,PhaseMoonCD,0),g.Add(PhaseIndex,1),consume,leave);
    If(g,Has(g,MoonPhase),"战技切换为灵驹飞踏",follow,start);
  }
  static void MoonPhaseTraits(J pkg){
    TalentFlags(pkg,("c1",PhaseFirst),("c4",PhaseFourth),("c6",PhaseSixth));
    var a=new SkillCanvas(PhaseRabbit);
    a.Resource(PhaseRabbit,1);
    a.Wire(a.Entry("解锁固有天赋","init"),a.Set(PhaseRabbit,1));
    a.Wire(Watch(a,"harmony","月笼谐奏刷新"),HaltStatus(a,PhaseFall,240));
    AddTalent(pkg,"a1",a);
    var team=new SkillCanvas("叠嶂峦岫出云");
    var allies=team.Op("subtract",NumberOf(team,TeamOf(team,"geo"),"岩元素角色数"),team.Const(1),"自身以外的岩元素角色");
    var defense=GiveStat(team,"每位岩元素队友提高防御力","def%",Scale(team,allies,.15));
    var em=GiveStat(team,"每位水元素队友提高精通","em",Scale(team,NumberOf(team,TeamOf(team,"hydro"),"水元素角色数"),60));
    team.Chain(team.Entry("突破四","init"),defense,em);
    AddTalent(pkg,"a4",team);
    var two=new SkillCanvas(PhaseSecond);
    two.Resource(PhaseSecond,1);
    BlueprintNode Boost(string tag)=>two.Cmd("skillReact","全队 · "+ActorOps.Filters[tag],PhaseSecond+tag,
      value:two.Choose(Has(two,MoonPhase),two.Const(.3),two.Const(0),"月转时隙期间提升 30%"),configure:n=>{n.HitTag=tag;n.Who="team";});
    two.Chain(two.Entry("解锁第二命","init"),two.Set(PhaseSecond,1),Boost("lunarcrystallize"),Boost("directlunarcrystallize"));
    AddTalent(pkg,"c2",two);
  }
}
