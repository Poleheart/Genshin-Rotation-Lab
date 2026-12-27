namespace Rotation;

sealed partial class AtomicActors {
  const string OmenRelay="星月的连珠 · 重击命中",OmenBubble="虚影泡沫",OmenMark="星异",OmenCount="星异可延长次数",OmenRefresh="星异 · 延长冷却",
    AstralLight="星辉",AstralCap="星辉 · 持续",AstralCD="星辉 · 获取间隔",OmenSure="爆发后必定追加重击",
    OmenFourth="灭绝的预言",OmenSecond="星月的连珠",OmenSixth="厄运的修辞",OmenExtra="星月的连珠 · 冷却",
    OmenLayers="厄运的修辞 · 重击层数",OmenWindow="厄运的修辞 · 重击增伤";
  static void AstralInputs(SkillCanvas g){
    g.Resource(AstralLight,3);g.Resource(OmenLayers,3);
    FlagInputs(g,OmenSecond,OmenFourth,OmenSixth,OmenRelay);
  }
  static BlueprintNode AstralWitch(SkillCanvas g){
    var none=SameArg(g,"hasStartArg","hexerei",0);
    return g.Op("or",none,g.Op("not",SameArg(g,"startArg","hexerei",0)),"解锁魔导强化");
    static BlueprintNode SameArg(SkillCanvas g,string k,string name,int value)=>g.Op("eq",g.Query(k,name,"魔导开关"),g.Const(value));
  }
  static BlueprintNode TwoWitches(SkillCanvas g)=>AllTrue(g,AstralWitch(g),
    g.Op("ge",new AtomicEffects(g).Team("sum","hexerei","队伍魔导角色数"),g.Const(2),"魔导秘仪"));
  static BlueprintNode OmenCounter(SkillCanvas g,BlueprintNode count){
    var write=g.Cmd("skillEnemyCount","写入此敌人的剩余延长次数",OmenCount,value:count);
    Target(g,write,"current");return write;
  }
  static BlueprintNode EnemyValue(SkillCanvas g,string property,string key,string label){
    var value=g.N("property",label,n=>{n.Text=property;n.Stat=key;});
    g.Wire(g.N("eventData","当前目标",n=>n.Text="current"),value,"object","value");return value;
  }
  static BlueprintNode OmenOnTarget(SkillCanvas g)=>g.Op("or",TargetMark(g,OmenBubble,"target"),TargetMark(g,OmenMark,"target"),"此敌人处于泡影或星异状态");

  static void AstrologerInnate(SkillCanvas g,BlueprintNode init,BlueprintNode enable){
    g.Resource(AstralLight,3);
    var stacks=g.Choose(Has(g,AstralCap),g.Get(AstralLight),g.Const(0));
    const string used="星辉 · 本次蒸发";
    g.Resource(used,3);
    var amount=Scale(g,g.Get(used),.05,"每层星辉提高 5% 蒸发伤害");
    var bonus=g.Cmd("skillReact","其他角色触发蒸发",AstralLight,value:amount,configure:n=>n.HitTag="vaporize");
    Target(g,bonus,"others");
    g.Wire(init,If(g,AstralWitch(g),"计入魔导角色",Steps(g,enable,bonus)));
    var consume=Watch(g,"reaction","结算其他角色的蒸发");
    g.Chain(consume,g.Test(AllTrue(g,g.Op("not",OwnSource(g,consume)),g.N("eventKey","蒸发",n=>n.Key="vaporize")),"队友蒸发消耗星辉"),g.Write(used,stacks),g.Set(AstralLight,0));
  }
  static BlueprintNode AstralExtend(SkillCanvas g,BlueprintNode damage){
    var normal=AllTrue(g,TwoWitches(g),OwnSource(g,damage),TypeIs(g,"normal","charge"));
    var each=Iterate(g,Members(g,"target"),"分别检查每个敌人");
    var count=EnemyValue(g,"enemyCount",OmenCount,"此敌人剩余次数");
    var ready=AllTrue(g,TargetMark(g,OmenMark),g.Op("not",TargetMark(g,OmenRefresh)),g.Op("gt",count,g.Const(0)));
    var time=EnemyValue(g,"gameStatusLeft",OmenMark,"此敌人星异剩余帧");
    var extend=MarkFor(g,OmenMark,120);g.Data(g.Op("add",time,g.Const(120)),extend,"duration");
    var apply=Steps(g,OmenCounter(g,g.Op("subtract",count,g.Const(1))),MarkFor(g,OmenRefresh,30),extend);
    g.Wire(each,If(g,ready,"每半秒一次，最多四次",apply),"in","each");
    return If(g,normal,"普攻或重击延长已有星异",each);
  }
  static void AstralContact(SkillCanvas g,BlueprintNode shot,bool charge){
    var gain=AllTrue(g,TwoWitches(g),g.Op("not",Has(g,AstralCD)));
    var clear=If(g,g.Op("not",Has(g,AstralCap)),"旧星辉已结束",g.Set(AstralLight,0));
    var expire=If(g,g.Op("not",Has(g,AstralCap)),"未刷新星辉则清空",g.Set(AstralLight,0));
    var add=Steps(g,Status(g,AstralCD,6),HaltStatus(g,AstralCap,480),g.Add(AstralLight,1),g.Timer(481,"八秒后复核有效期",expire,"independentCharacter"));
    var stack=If(g,gain,"魔导秘仪 · 普攻与重击命中积攒星辉",Seq(g,clear,add));
    if(charge){
      var mastery=g.Write(OmenRelay,g.Op("subtract",g.Const(1),g.Get(OmenRelay),"通知二命统一刷新精通"));
      var share=If(g,g.Op("and",AstralWitch(g),Is(g,OmenSecond)),"重击命中提高全队精通",mastery);
      var use=If(g,Has(g,OmenWindow),"重击消耗层数",Steps(g,Status(g,OmenWindow,0),g.Set(OmenLayers,0)));
      stack=ChainParts(g,use,stack,share);
    }
    g.Respond(shot,"contact",stack);
  }
  void MirrorDoom(SkillCanvas root,BlueprintNode m,CastData p){
    var hold=root.Op("gt",Param(root,"hold","长按战技","0 点按，1 长按。"),root.Const(0));
    AlternateTiming(root,m,p,hold,80,58,new(){["charge"]=76,["burst"]=58,["dash"]=66,["jump"]=59,["swap"]=73});
    BowRetreat(root,58,true);
    StationaryCast(root,"水中幻愿 · 虚影",5,p.Hits[0].Delay,p.Hits[4].Delay-p.Hits[0].Delay,15);
    var g=root.Cue("reflection","水中幻愿 · 虚影",0,false,"hits","虚影攻击");
    var held=g.Op("gt",Param(g,"hold","长按战技","0 点按，1 长按。"),g.Const(0));
    var launches=new List<BlueprintNode>();
    for(int i=0;i<p.Hits.Count;i++){
      var hit=p.Hits[i];
      var at=g.Choose(held,g.Const(hit.Delay+15),g.Const(hit.Delay),"长按延后十五帧");
      var launch=ActionHit(g,i==4?"虚影破裂":"虚影 · 持续伤害",hit,"skill","水中幻愿",flightFrames:at);
      launches.Add(launch);
      if(i==4)SpellParticle(g,launch,i,"hydro");
    }
    g.Chain([..launches]);
  }
}
