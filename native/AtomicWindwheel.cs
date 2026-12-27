namespace Rotation;

sealed partial class AtomicActors {
  const string RollAbsorb="风风轮 · 转化元素",RollTurns="风风轮 · 舞踢强化次数",
    KickDamage="理清逃跑路线",WindPoint="更加合适的人选",DanceCare="一心二用之术",
    RollEase="偷懒的新方法",RollArea="早柚不用工作啦",RollSleep="呼呼大睡时间";
  static void WindwheelTalents(J pkg){
    TalentFlags(pkg,("a4",RollArea),("c1",DanceCare),("c2",KickDamage),("c4",RollEase),("c6",RollSleep));
    var g=new SkillCanvas(WindPoint);
    FlagInputs(g,RollEase);
    var ev=Watch(g,"reaction","早柚在场时触发扩散");
    var normal=g.N("eventKey","扩散",n=>n.Key="swirl");
    var star=g.N("eventKey","星扩散",n=>n.Key="stellarswirl");
    var ready=AllTrue(g,OwnSource(g,ev),Property(g,ev,"isActive","source"),Property(g,ev,"isEnemy"),
      g.Op("or",normal,star),g.Op("not",Has(g,WindPoint)));
    var extra=If(g,Is(g,RollEase),"四命 · 恢复元素能量",g.Cmd("skillEnergy",RollEase,RollEase,1.2));
    var heal=g.Op("add",g.Const(300),Scale(g,g.Query("em"),1.2,"每点元素精通额外回复 1.2 点"));
    g.Chain(ev,g.Test(ready,"扩散治疗就绪"),HaltStatus(g,WindPoint,120),Seq(g,extra,Healing(g,WindPoint,heal,"team")));
    AddTalent(pkg,"a1",g);
  }
  static BlueprintNode RollShort(SkillCanvas g)=>g.Op("gt",Param(g,"short_hold","短按","填 1 仅滚动一次后舞踢，优先于长按。"),g.Const(0));
  static BlueprintNode RollLength(SkillCanvas g)=>g.Op("min",g.Const(600),g.Op("max",g.Const(0),
    Param(g,"hold","长按帧数","填 1 至 600 帧，每 30 帧滚动一次，结束时舞踢。留空点按。")),"最长滚动十秒");
  static readonly string[] RollOrder=["pyro","hydro","electro","cryo"];
  static void KickBonus(SkillCanvas g,BlueprintNode hit){
    var rate=Scale(g,g.Get(RollTurns),.033,"每次提升 3.3%，最多 66%");
    var bonus=g.Cmd("skillHitStat","风风轮舞踢伤害提高",value:rate,configure:n=>n.Stat="dmg%");
    g.Respond(hit,"before",If(g,Is(g,KickDamage),"二命 · 舞踢增伤",bonus));
  }
  void RollElement(SkillCanvas g,BlueprintNode launch,bool kick){
    BlueprintNode extra=null;
    for(int i=RollOrder.Length-1;i>=0;i--){
      string el=RollOrder[i];
      var data=Spell(1,kick?4:1,el,1,1,0,snapshot:1,center:"victim",kind:"none",icd:kick?"none":"pair") with{
        IcdTag="ElementalArt"+char.ToUpperInvariant(el[0])+el[1..],IcdGroup="Default"
      };
      var hit=ActionHit(g,kick?"风风轮舞踢 · 元素转化":"风风轮 · 元素转化",data,kick?"skill":"hold","附加元素伤害");
      if(kick)KickBonus(g,hit);
      extra=If(g,Same(g,RollAbsorb,i+1),"转化为"+ActorOps.AuraName(el),hit,extra);
    }
    g.Respond(launch,"before",extra);
  }
  static BlueprintNode WindOrbs(SkillCanvas g,bool kick)=>g.Cmd("skillParticle",kick?"舞踢产生两枚风元素微粒":"滚动命中产生风元素微粒",
    kick?"风风轮舞踢":"风风轮",kick?2:1,configure:n=>{n.Element="anemo";n.ICD=kick?30:180;n.Hitlag=true;});
  void Windwheel(SkillCanvas root,BlueprintNode motion,CastData p){
    FlagInputs(root,KickDamage);
    root.Resource(RollAbsorb,4);root.Resource(RollTurns,20);
    var slide=RollShort(root);
    var duration=RollLength(root);
    var held=root.Op("gt",duration,root.Const(0));
    BlueprintNode Form(int tap,int brief,BlueprintNode sustain)=>root.Choose(slide,root.Const(brief),
      root.Choose(held,sustain,root.Const(tap)),"短按、长按或点按");
    BlueprintNode Time(int tap,int brief,int plus)=>Form(tap,brief,root.Op("add",duration,root.Const(plus)));
    root.Data(Time(45,89,109),motion,"length");root.Data(Time(42,87,106),motion,"queue");
    motion.Timing.Cancel.TryAdd("jump",45);
    foreach(var (key,normal) in motion.Timing.Cancel){
      var after=key switch{"dash" or "jump"=>108,"swap"=>106,_=>109};
      root.Data(Time(normal,key=="swap"?87:89,after),motion,"after_"+key);
    }
    var half=root.Op("floor",Scale(root,duration,.5),null,"长按延长冷却");
    root.Data(Form(360,372,root.Op("add",half,root.Const(360))),motion,"cooldown");
    root.Data(Time(14,30,50),motion,"cooldownDelay");

    var g=root.Cue("wheel","风风轮与风风轮舞踢",0,false,"attacks","元素战技");
    var shortHold=RollShort(g);
    var hold=RollLength(g);
    var sustain=g.Op("or",shortHold,g.Op("gt",hold,g.Const(0)));
    var snap=Part(g,"skillCaptureStats","施放时记录面板");
    var tap=ActionHit(g,"风风轮 · 点按",p.Hits[0] with{Center="ownerImpact"},"hold","风风轮",stored:snap);
    var end=ActionHit(g,"风风轮舞踢 · 点按",p.Hits[1] with{Center="ownerImpact"},"skill","风风轮舞踢",stored:snap,keepCallbacks:true);
    FirstResponse(g,end,WindOrbs(g,true));KickBonus(g,end);
    var quick=Seq(g,Rush(g,18),Steps(g,g.Set(RollTurns,1),tap,end));

    const string sample="风风轮 · 元素采样";
    var area=g.N("skillRange","元素转化范围",n=>{n.Text="circle";n.BoxW=1.2;});
    var absorb=SampleAuras(g,area,RollOrder,(el,i)=>Steps(g,g.Set(RollAbsorb,i),StopSample(g,sample)));
    var scan=Slot(g,sample,PulseTask(g,"第 30 帧起每 12 帧检查元素",30,12,1,absorb));
    BlueprintNode CountEvery(int every)=>g.Op("floor",g.Op("divide",hold,g.Const(every)),null,"完整周期数");
    var samples=g.Choose(shortHold,g.Const(1),CountEvery(12),"转化检查次数");
    g.Data(samples,scan,"count");
    var spinning=p.Hits[0] with{Delay=0,Deployable=true,Halt=.6,Factor=.05};
    var roll=ActionHit(g,"风风轮 · 长按",spinning,"hold","风风轮",stored:snap,keepCallbacks:true);
    RollElement(g,roll,false);FirstResponse(g,roll,WindOrbs(g,false));
    var pulse=PulseTask(g,"第 18 帧起每 30 帧滚动",18,30,1,Steps(g,roll,g.Add(RollTurns,1)));
    pulse.KeepOrder=true;
    g.Data(g.Choose(shortHold,g.Const(1),g.Op("add",g.Const(1),CountEvery(30))),pulse,"count");
    var finish=p.Hits[1] with{Width=3,Rate=[..AtomicGrowth.Talent(id,1,3)]};
    var travel=g.Choose(shortHold,g.Const(48),g.Op("add",hold,g.Const(67)),"结束时舞踢命中帧");
    var kick=ActionHit(g,"风风轮舞踢 · 长按",finish,"skill","风风轮舞踢",stored:snap,flightFrames:travel,keepCallbacks:true);
    FirstResponse(g,kick,WindOrbs(g,true));KickBonus(g,kick);RollElement(g,kick,true);
    var sampler=If(g,g.Op("gt",samples,g.Const(0)),"达到转化时间",scan);
    var longRoll=Steps(g,g.Set(RollTurns,0),g.Set(RollAbsorb,0),Seq(g,sampler,Steps(g,pulse,kick)));
    g.Wire(snap,If(g,sustain,"长按或短按滚动",longRoll,quick));
  }
}
