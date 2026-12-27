namespace Rotation;

sealed partial class AtomicActors {
  const string DanceLion="舞兽态势",LionBuddy="猊兽·文仔",LionPlunge="踏云献瑞",LionHealing="舞起升平",LionC4="云里翻山";
  void LionAid(J pkg){
    var g=new SkillCanvas("祥烟瑞气 · 受治疗加成");
    var low=g.Op("lt",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5),"当前生命值低于一半");
    var add=g.Cmd("skillHealBonus","提高受治疗加成",g.Doc.Name,value:g.Choose(low,g.Const(.2),g.Const(0)));
    g.Chain(g.Entry("按受治疗时的生命值判断","init"),add);
    AddTalent(pkg,"a4",g);
  }
  static BlueprintNode LionReturn(SkillCanvas g,int frames){
    var input=Param(g,"man_chai_delay","文仔返回耗时","从唤出到会合的帧数，默认 "+frames+" 帧。",frames);
    var delay=g.Choose(g.Op("gt",input,g.Const(0)),input,g.Const(frames));
    var check=AllTrue(g,new AtomicEffects(g).Actor("isActive"),Has(g,LionBuddy));
    var heal=g.Cmd("skillHealPercent","通明庇佑 · 会合时恢复生命值",LionBuddy,.15);
    var meet=Steps(g,g.Test(check,"在场且文仔仍在归途中"),Status(g,LionBuddy,0),
      g.Cmd("skillResetCD","刷新瑞兽登高楼的冷却","skill"),If(g,ConsAt(g,1),"一命",heal));
    var timer=g.Timer(frames,"文仔返回",meet,"independent");g.Data(delay,timer,"delay");
    var start=Status(g,LionBuddy,frames);g.Data(delay,start,"duration");
    return If(g,g.Op("not",Has(g,LionBuddy)),"至多同时存在一位文仔",Steps(g,start,timer));
  }
  static BlueprintNode LionAgain(SkillCanvas g){
    var ready=AllTrue(g,Has(g,DanceLion),g.Op("gt",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5)));
    return If(g,ready,"舞兽态势期间生命值高于一半",LionReturn(g,92));
  }
  void ManChai(SkillCanvas root){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,DanceLion));
    root.Chain(root.Entry("退场解除舞兽态势","swap"),Status(root,DanceLion,0),Status(root,LionBuddy,0));
    var g=root.Cue("dance","璨焰金猊舞",36,false,"mechanics","舞兽态势");
    var aura=g.Cmd("skillSelfAura","短暂为自身附着火元素",DanceLion,1,configure:n=>{n.Element="pyro";n.Duration=30;n.Who="self";});
    g.Chain(HaltStatus(g,DanceLion,720),aura,g.Cmd("skillHealPercent","施放时恢复生命值",DanceLion,.3));
    LionReturn(root.Cue("manChai",LionBuddy+" · 砸击后返回",61,false,"mechanics","文仔会合"),100);
  }
  const string LionMiss="瑞兽登高楼 · 未腾跃";
  void LionRush(SkillCanvas g){
    g.Resource(LionMiss,1);
    var miss=Param(g,"miss","未接触目标或地形",TravelOptions.GamingMiss.Help,-1);
    var meters=RushMeters(g);
    var manual=g.Op("gt",miss,g.Const(0));
    var moving=g.Op("gt",meters,g.Const(0));
    var travel=Segment(g,"扑向目标",meters,23,.4);
    g.Data(g.Op("not",manual),travel,"stopOnContact");
    var probe=If(g,AllTrue(g,HasFront(g),moving),"根据位移接触敌人",travel);
    var auto=AllTrue(g,moving,g.Op("lt",miss,g.Const(0)));
    var failed=g.Op("or",manual,AllTrue(g,auto,g.Op("eq",Count(g,"travelContacts"),g.Const(0))));
    var result=If(g,failed,"扑空时检查文仔",Steps(g,g.Set(LionMiss,1),LionAgain(g)),g.Set(LionMiss,0));
    var check=g.Timer(23,"扑击结束 · 接触判定",result,"independent");
    g.Wire(g.Entry("瑞兽登高楼","begin"),Seq(g,probe,check));
  }
  static BlueprintNode LionTouch(SkillCanvas g){
    var orb=g.Cmd("skillParticle","产生两枚火元素微粒",LionPlunge+" · 产球",2,configure:n=>{n.Element="pyro";n.ICD=180;n.Hitlag=true;});
    var energy=If(g,AllTrue(g,ConsAt(g,4),g.Op("not",Has(g,LionC4))),"四命 · 0.2 秒一次",
      Steps(g,HaltStatus(g,LionC4,12),g.Cmd("skillEnergy","恢复两点元素能量",LionC4,2)));
    var heal=g.Cmd("skillHealPercent","恢复 1.5% 生命值",LionHealing,.015);
    var pulse=PulseTask(g,LionHealing,12,12,4,heal,true);
    var aid=If(g,AllTrue(g,HasAsc(g,1),g.Op("not",Has(g,LionHealing))),"一破 · 连续恢复四次",Steps(g,HaltStatus(g,LionHealing,48),pulse));
    return ChainParts(g,orb,aid,energy);
  }
  static BlueprintNode LionTraits(SkillCanvas g){
    BlueprintNode Add(string field,string title,double amount)=>g.Cmd("skillHitStat",title,fallback:amount,configure:n=>n.Stat=field);
    var ready=AllTrue(g,HasAsc(g),g.Op("ge",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5)));
    var damage=If(g,ready,"生命值不低于一半",Add("dmg%","祥烟瑞气 · 伤害提升",.2));
    var bonus=If(g,ConsAt(g,6),"六命 · 百兽俱驯",Steps(g,Add("cr","暴击率提升",.2),Add("cd","暴击伤害提升",.4)));
    return Seq(g,damage,bonus);
  }
  void LionFall(J pkg,string slot,SkillCanvas g,BlueprintNode m,StepData step,bool high){
    var rush=g.Op("gt",g.Query("priorAction","skill"),g.Const(0));
    g.Resource(LionMiss,1);
    var special=AllTrue(g,rush,g.Op("not",Is(g,LionMiss)));
    g.Data(special,m,"airPass");
    void Change(string key,int form,int basic)=>g.Data(g.Choose(special,g.Const(form),g.Const(basic),LionPlunge+"或普通下落"),m,key);
    Change("length",99,step.Length);Change("queue",32,step.Queue);
    Dictionary<string,int> table=new(){["attack"]=52,["skill"]=52,["burst"]=52,["dash"]=32,["walk"]=74,["swap"]=69};
    foreach(var k in step.Frames.Keys)table.TryAdd(k,99);
    foreach(var (k,frames) in table){
      int after=step.Frames.GetValueOrDefault(k,step.Length);
      m.Timing.Cancel.TryAdd(k,after);Change("after_"+k,frames,after);
    }
    ActionHit(g.Group("collision","下落期间伤害"),"下落期间伤害",step.Hits[0],"plunge","下落期间");
    ActionHit(g.Group("impact","普通坠地冲击"),high?"高空下落攻击":"低空下落攻击",step.Hits[^1],"plunge","坠地冲击");
    var pass=g.Op("gt",Param(g,"collision","下落期间碰撞","普通下落攻击设为 1 可额外判定下落期间碰撞。"),g.Const(0));
    var normal=Seq(g,If(g,pass,"判定碰撞",g.Invoke("collision")),g.Invoke("impact"));
    var h=Spell(1,0,"pyro",4,32,150,snapshot:32) with{NoInfusion=true};
    var hit=ActionHit(g,LionPlunge,h,"plunge",LionPlunge,rate:TalentBy(g,1,0,"战技倍率"),radius:g.Choose(ConsAt(g,6),g.Const(6),g.Const(4)));
    g.Respond(hit,"before",LionTraits(g));FirstResponse(g,hit,LionTouch(g));
    var hp=g.Query("hp");
    var excess=g.Op("subtract",new AtomicEffects(g).Actor("currentHP"),Scale(g,hp,.1),"超过生命值上限 10% 的部分");
    var loss=g.Op("min",Scale(g,hp,.15),excess,"至多损耗生命值上限的 15%");
    var spend=If(g,g.Op("gt",loss,g.Const(0)),"保留 10% 生命值",g.Cmd("skillDrain","落地损耗生命值",LionPlunge,value:loss,configure:n=>n.Who="self"));
    var land=g.Timer(33,"落地 · 先判断文仔再损耗生命值",Seq(g,LionAgain(g),spend),"independent");
    g.Wire(g.Entry("下落攻击","begin"),If(g,special,"由战技腾跃接续",Steps(g,hit,land),normal));
    Install(pkg,slot,g,step);
  }
}
