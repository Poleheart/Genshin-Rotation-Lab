namespace Rotation;

sealed partial class AtomicActors {
  BlueprintNode WindCut(SkillCanvas g,string name,BlueprintNode power,BlueprintNode stellar=null,bool independent=false,bool burst=false){
    BlueprintNode radiance=null;
    if(stellar!=null){
      radiance=ParadeRadiance(g);
      power=g.Op("multiply",g.Choose(radiance,stellar,power,"辉映 · 灵剑转为星扩散"),g.Op("add",g.Const(1),Scale(g,OrderCount(g),.10,"每层整肃提高 10%")),"灵剑倍率");
    }
    var hit=Shot(g,name,"anemo",burst?"burst":"skill",power,radius:2.5,primary:true,icdTag:independent?null:"ElementalArt",icdGroup:"OnceTwoSeconds");
    if(radiance!=null){
      StrikeNodes.Show(hit,"reaction");
      var reaction=Part(g,"skillReaction","灵剑 · 当前伤害类型");
      g.Data(g.Choose(radiance,g.Const(2,"星扩散"),g.Const(0,"普通风伤")),reaction,"reaction");
      g.Wire(reaction,hit,"reaction","setting");
    }
    if(!burst){
      var drop=g.Cmd("skillParticle","生成风元素微粒",ParadeWind,value:Expose(g,"微粒数量",1),configure:n=>n.Element="anemo");
      FirstResponse(g,hit,Steps(g,g.Test(g.Op("not",InTime(g,ParadeWind)),"风翎、翔风剑与战技共用产球间隔"),Status(g,ParadeWind,150),drop));
    }
    return hit;
  }
  void WindFeathers(SkillCanvas g,bool shift,int count,int first){
    var id=shift?"shiftWing":"wing";
    var q=g.Group(id,shift?"变移 · 额外风翎":"风翎 · 协同攻击");
    var shot=WindCut(q,"风翎",SkillRate(q,10,"风翎倍率"));
    var add=If(q,Has(q,ParadeMode),"召出时积攒剑气",q.Add(PlumeUnits,1));
    var ready=AllTrue(q,Is(q,StanceAtStart),shift?Is(q,ParadeCast):q.Op("not",Is(q,ParadeCast)));
    If(q,ready,"起手时处于巡风列装",Seq(q,add,shot));
    for(int i=0;i<count;i++)g.CallAt(id,(shift?"变移 · ":"")+"风翎 "+(i+1),first+4*i,true,id,"风翎");
  }
  void WindShift(SkillCanvas g){
    var a=g.Cue("shift","变移 · 先击",11,true,"shift","六命变移");
    If(a,Is(a,ParadeCast),"施放变移",WindCut(a,ParadeShift,a.Const(1.5,"攻击力的 150%"),independent:true));
    var b=g.Cue("shiftSpirit","变移 · 灵剑",16,true,"shift","六命变移");
    If(b,Is(b,ParadeCast),"施放变移",WindCut(b,"变移 · 灵剑",b.Const(2,"攻击力的 200%"),b.Const(2,"星扩散倍率")));
    WindFeathers(g,true,3,18);
  }
  static BlueprintNode ShiftBegin(SkillCanvas g)=>Steps(g,g.Set(ParadeCast,1),Status(g,ParadeShift,0));
  static void WindTiming(SkillCanvas g,BlueprintNode motion,BlueprintNode frames){
    g.Data(frames,motion,"length");
    g.Data(g.Op("subtract",frames,g.Const(1),"提前一帧排队"),motion,"queue");
  }
  void ParadeAttack(SkillCanvas g,BlueprintNode start,BlueprintNode mode,string key,string tag,int length){
    ParadeVars(g);
    g.Resource(ParadeCast,1,0,false,true);
    if(tag=="normal"){
      var change=InTime(g,ParadeShift);
      var frames=g.Choose(change,g.Const(31),g.Const(length),"变移或本段普攻帧数");
      WindTiming(g,g.Doc.Nodes.Single(n=>n.Type=="skillMotion"),frames);
      g.Wire(start,Seq(g,mode,If(g,change,"普通攻击替换为变移",ShiftBegin(g))));
      WindShift(g);
    }else g.Wire(start,mode);
    int count=key switch{"attack3" or "charge"=>2,"attack6"=>3,_=>1};
    WindFeathers(g,false,count,tag=="normal"?18:tag=="charge"?27:30);
  }
  static BlueprintNode FreeWind(SkillCanvas g)=>AllTrue(g,Is(g,ParadeOne),At(g,2));
  void ParadeSkill(J pkg){
    var g=Move(Title(1)+" · 翔风剑",43);ParadeVars(g);
    foreach(string name in new[]{StanceAtStart,ParadeCast,ParadeCombo})g.Resource(name,1,0,false,true);
    var motion=g.Doc.Nodes.Single(n=>n.Type=="skillMotion");
    var limit=g.Choose(Is(g,ParadeOne),g.Const(6),g.Const(5),"一命多一次三阶");
    var enough=g.Op("or",FreeWind(g),g.Op("ge",g.Get(PlumeUnits),g.Const(6),"剑气足够"));
    var special=AllTrue(g,Has(g,ParadeMode),g.Op("lt",g.Get(Stage),limit),enough);
    var change=InTime(g,ParadeShift);
    g.Data(g.Op("or",change,special),motion,"followup");
    WindTiming(g,motion,g.Choose(change,g.Const(31),g.Choose(special,g.Const(45),g.Const(43)),"变移、翔风剑或起手帧数"));
    var start=Steps(g,g.Set(Stage,0),g.Write(PlumeUnits,g.Op("add",g.Get(PlumeSaved),g.Const(12),"保留剑气并获得两层")),
      g.Set(PlumeSaved,0),HaltStatus(g,ParadeMode,Fixed(1,12)*60),PlumeReset(g,true));
    var spend=If(g,g.Op("not",FreeWind(g)),"一命首个三阶免消耗",g.Add(PlumeUnits,-6));
    var advance=Steps(g,g.Set(ParadeCombo,1),g.Add(Stage,1),g.Add(ParadeAdvance,1));
    var arm=If(g,AllTrue(g,Third(g),Is(g,ParadeSix)),"三阶后开启五秒变移窗口",Status(g,ParadeShift,300));
    var leave=If(g,g.Op("ge",g.Get(Stage),limit),"三阶已用尽",Steps(g,Status(g,ParadeMode,0),g.Set(PlumeUnits,0)));
    var next=ChainParts(g,spend,advance,arm,leave);
    var stance=g.Write(StanceAtStart,g.Choose(Has(g,ParadeMode),g.Const(1),g.Const(0)));
    g.Chain(g.Entry("当前可用招式","begin"),stance,If(g,change,"变移优先于翔风剑",ShiftBegin(g),If(g,special,"消耗剑气或进入列装",next,start)));
    var first=g.Cue("start","操典 · 进入巡风列装",18,true,"initial","起手");
    If(first,AllTrue(first,first.Op("not",Is(first,ParadeCombo)),first.Op("not",Is(first,ParadeCast))),"初次施放战技",
      WindCut(first,Title(1),SkillRate(first,1,"起手倍率"),independent:true));
    var sword=g.Cue("sword","翔风剑",14,true,"sword","一阶、二阶");
    var rate=sword.Choose(At(sword,1),SkillRate(sword,2,"一阶"),SkillRate(sword,3,"二阶"));
    If(sword,AllTrue(sword,Is(sword,ParadeCombo),sword.Op("or",At(sword,1),At(sword,2))),"第一或第二段",WindCut(sword,"翔风剑",rate));
    var spirit=g.Cue("spirit","灵剑",24,true,"sword","一阶、二阶");
    If(spirit,AllTrue(spirit,Is(spirit,ParadeCombo),At(spirit,2)),"二阶追加灵剑",
      WindCut(spirit,"灵剑",SkillRate(spirit,4,"灵剑倍率"),SkillRate(spirit,5,"星扩散倍率")));
    var chain=g.Group("chain","翔风剑 · 灵剑");
    If(chain,AllTrue(chain,Is(chain,ParadeCombo),Third(chain)),"三阶连续攻击",
      WindCut(chain,"翔风剑 · 灵剑",SkillRate(chain,6,"连续攻击倍率"),SkillRate(chain,7,"星扩散倍率")));
    for(int i=0;i<4;i++)g.CallAt("chain","连续攻击 "+(i+1),10+i*5,true,"chain","三阶");
    var end=g.Cue("finish","灵剑 · 终结",33,true,"chain","三阶");
    If(end,AllTrue(end,Is(end,ParadeCombo),Third(end)),"三阶最终段",
      WindCut(end,"灵剑 · 终结",SkillRate(end,8,"最终段倍率"),SkillRate(end,9,"星扩散最终段倍率")));
    WindShift(g);
    Bind(pkg,"skill",g,43,Fixed(1,14)*60);
  }
  void ParadeBurst(J pkg){
    var g=Move(Title(2),85);ParadeVars(g);
    g.Doc.Nodes.Single(n=>n.Type=="skillMotion").Timing.EnergyDelay=5;
    g.Chain(g.Entry("致礼 · 获得整肃与剑气","begin"),g.Add(ParadeAdvance,1),
      If(g,Has(g,ParadeMode),"列装外获得的剑气留至下次战技",g.Add(PlumeUnits,6),g.Add(PlumeSaved,6)));
    var q=g.Cue("strike","致礼 · 灵剑",45);
    WindCut(q,Title(2),TalentBy(q,2,1,"灵剑倍率"),TalentBy(q,2,2,"星扩散倍率"),true,true);
    Bind(pkg,"burst",g,85,Fixed(2,3)*60);
  }
}
