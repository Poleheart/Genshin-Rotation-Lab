namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode HasAsc(SkillCanvas g,int stage=4)=>g.Op("ge",g.Query("asc"),g.Const(stage,"突破要求"),"已解锁固有天赋");
  BlueprintNode SpellFlat(SkillCanvas g,bool burst,int i){
    if(burst&&id=="lanyan")return g.Choose(HasAsc(g),Scale(g,g.Query("em"),7.74,"元素精通转化"),g.Const(0),"天赋附加伤害");
    return null;
  }
  void SpellStart(SkillCanvas root,bool burst,BlueprintNode motion){
    SkillCanvas Start(string title,int at=0)=>root.Cue("prepare",title,at,false,"prepare","施放与状态");
    if(id=="noelle"){
      MaidVars(root);
      if(burst)root.Resource(MaidPower,1000000).Real=true;
      else MaidEnd(root);
      Maid(root,Start(burst?"大扫除 · 攻击力转化":"护心铠 · 生成护盾"),burst);
    }
    if(burst&&id=="bennett"){
      FlagInputs(root,PassionBoost,PassionFire);root.Resource(PassionCare,100).Real=true;
      var g=root.Cue("healSnapshot","施放时记录治疗加成",0,false,"prepare","施放与状态");
      g.Write(PassionCare,Given(g));
      root.Observe(InspirationStatus,root.Query("status",InspirationStatus));
      root.Observe(InspirationAttack,root.Query("status",InspirationAttack));
      Inspiration(Start("鼓舞领域",34));
    }
    if(!burst)return;
    if(id=="clorinde"){
      foreach(string key in new[]{"attack","skill"}){
        motion.Timing.Cancel.TryAdd(key,128);
        root.Data(root.Choose(Has(root,Vigil),root.Const(127),root.Const(128)),motion,"after_"+key);
      }
      var g=Start("赋予生命之契",13);
      var size=g.Op("multiply",g.Query("hp"),Ratio(g,2,0,"生命之契比例"),"生命之契");
      g.Cmd("skillDebt","赋予生命之契","残光将终",value:size,configure:n=>n.Who="self");
    }
    if(id=="jahoda")HunterBurst(root,Start("协同治疗",12));
    if(id=="albedo"){
      root.Resource(SolarWisdom,999999);
      Start("天赋精通提升",75).Add(SolarWisdom,1);
    }
    if(id=="diluc"){
      var g=Start("黎明 · 火元素附魔");
      var unlocked=HasAsc(g);
      var fire=g.Cmd("skillInfuse","火元素附魔","黎明",configure:n=>{n.Duration=480;n.Element="pyro";n.HitTag="any";n.Hitlag=true;});
      var span=g.Choose(unlocked,g.Const(720),g.Const(480),"天赋延长附魔");
      var mode=HaltStatus(g,"黎明附魔",480);
      foreach(var node in new[]{mode,fire})g.Data(span,node,"duration");
      var bonus=g.Cmd("skillStat","火元素伤害提升","熔毁之翼",.2,configure:n=>{n.Stat="pyro%";n.Duration=720;n.Hitlag=true;});
      g.Chain(mode,fire,If(g,unlocked,"突破四阶",bonus));
    }
  }
}
