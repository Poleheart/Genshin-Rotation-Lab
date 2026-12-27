namespace Rotation;

sealed partial class AtomicActors {
  const string Ring="旋律之环",RingHeal=Ring+" · 治疗量",RingBonus=Ring+" · 治疗加成",
    RingExtend=Ring+" · 延长次数",RingA1="突破一阶 · 体力减免",RingC2="二命 · 降低战技冷却",RingC4="四命 · 重击回能";
  static BlueprintNode InTime(SkillCanvas g,string key)=>g.Op("gt",g.Query("status",key,key+"剩余帧"),g.Const(0),key+"生效中");
  static BlueprintNode Given(SkillCanvas g)=>new AtomicEffects(g).Actor("stat","heal");
  BlueprintNode HealthValue(SkillCanvas g,int track,int row,string title){
    var scale=g.Op("multiply",g.Query("hp"),TalentBy(g,track,row,"生命值倍率"),"生命值转化");
    return g.Op("add",scale,TalentBy(g,track,row+1,"固定值"),title);
  }
  static BlueprintNode Healing(SkillCanvas g,string title,BlueprintNode value,string who,BlueprintNode bonus=null){
    var heal=g.Cmd("skillHealScaled",title,title,value:value,configure:n=>n.Who=who);
    if(bonus!=null)g.Data(bonus,heal,"given");
    return heal;
  }
  BlueprintNode Orbit(SkillCanvas g,string title,double radius,string icd,int delay,int halt=0,double factor=0,bool field=false){
    var orbital=Spell(1,0,"hydro",radius,delay,0,kind:"none",icd:icd) with{Deployable=field,Factor=factor,Halt=halt,Defense=halt>0};
    var hit=ActionHit(g,title,orbital,"untyped","近身附着",rate:g.Const(0,"无直接伤害"));
    var skip=Part(g,"skillSnapshot","不取角色面板",n=>n.SkipStats=true);
    StrikeNodes.Show(hit,"snapshot");g.Wire(skip,hit,"snapshot","setting");
    return hit;
  }
  void MelodyOnHit(SkillCanvas g,BlueprintNode hit,bool charged){
    var amount=HealthValue(g,1,3,Ring+" · 命中治疗量");
    if(charged)amount=Scale(g,amount,4,"重击治疗量为四倍");
    var heal=Healing(g,Ring+" · "+(charged?"重击":"普通攻击"),amount,"team");
    var once=If(g,AllTrue(g,FirstContact(g,hit),InTime(g,Ring)),"旋律之环生效时每次攻击只治疗一次",heal);
    BlueprintNode effect=once;
    if(charged){
      var n=g.N("skillCounterRead","本次回能次数",n=>{n.Text="cast";n.Key=RingC4;});
      var update=g.N("skillCounterWrite","回能次数加一",n=>{n.Text="cast";n.Key=RingC4;});
      g.Data(g.Op("add",n,g.Const(1)),update);
      var check=g.Op("and",Is(g,RingC4),g.Op("lt",n,g.Const(5)),"每个命中的敌人恢复一点，至多五次");
      var give=Steps(g,update,g.Cmd("skillEnergy","重击命中恢复能量",RingC4,1));
      effect=Seq(g,once,If(g,check,"四命 · 命中回能",give));
    }
    g.Respond(hit,"contact",effect);
  }
  void Melody(J pkg){
    var g=new SkillCanvas(Title(1));
    g.Resource(RingHeal,1000000).Real=true;g.Resource(RingBonus,100).Real=true;
    g.Resource(RingExtend,5);g.Resource(RingA1,1);g.Resource(RingC2,1);
    var timing=g.Motion(4,new(){["walk"]=54,["dash"]=4,["jump"]=5,["swap"]=53,["skill"]=54,["attack"]=54,["charge"]=54});
    timing.Timing.CooldownDelay=3;
    g.Data(g.Choose(Is(g,RingC2),g.Const(1632),g.Const(1920),"二命减少 15% 战技冷却"),timing,"cooldown");
    foreach(int at in new[]{42,78}){
      var shot=g.Cue("drop"+at,"水珠 · 第 "+at+" 帧",0,false);
      var wave=Spell(1,0,"hydro",3,at,0,snapshot:5,kind:"none",icd:"skill");
      ActionHit(shot,"演唱，开始♪ · 水珠",wave,"skill","元素战技");
    }
    var save=g.Write(RingHeal,HealthValue(g,1,1,"施放时的治疗量"));
    var bonus=g.Cmd("skillStat","提高其他队员的水元素伤害","二命 · 水元素伤害",.15,
      configure:n=>{n.Stat="hydro%";n.Duration=901;});
    Target(g,bonus,"others");
    g.Chain(g.Entry("演唱开始","begin"),g.Set(RingExtend,0),save,g.Write(RingBonus,Given(g)),If(g,Is(g,RingC2),"二命",bonus));
    var b=g.Cue("melody",Ring,3,false,"ring","旋律生效");
    var heal=Healing(b,Ring+" · 持续回复",b.Get(RingHeal),"active",b.Get(RingBonus));
    var self=b.Cmd("skillSelfAura","给场上角色附着水元素",Ring,1,configure:n=>{n.Who="active";n.Duration=18;n.Element="hydro";});
    var tick=Steps(b,b.Test(InTime(b,Ring)),heal,self);
    var aura=Steps(b,b.Test(InTime(b,Ring)),Orbit(b,Ring,1,"skill",0,3,.05,true));
    var cost=b.Test(Is(b,RingA1),"突破一阶");
    var p=new AtomicEffects(b);
    var mod=p.Timed(cost,"光辉的季节",901,ModSignature.Stamina,"",p.Percent(-12,"体力消耗降低"),target:"team");mod.Hitlag=false;
    b.Chain(Status(b,Ring,901),PulseTask(b,"每五秒治疗",0,300,5,tick),PulseTask(b,"每 1.5 秒尝试近身附着",0,90,14,aura),cost);
    Bind(pkg,"skill",g,55,1920,elemental:true);

    var q=new SkillCanvas(Title(2));
    var m=q.Motion(140,new(){["attack"]=141,["charge"]=140,["skill"]=141,["dash"]=160,["jump"]=160});
    m.Timing.CooldownDelay=1;m.Timing.EnergyDelay=6;
    const string buff="闪耀奇迹 · 治疗加成";
    q.Resource(buff,100,0,false,true).Real=true;
    q.Wire(q.Entry("施放时记录治疗加成","begin"),q.Write(buff,Given(q)));
    var blast=q.Cue("heal","闪耀奇迹 · 全队治疗",77,false,"heal","治疗");
    Healing(blast,"闪耀奇迹♪",HealthValue(blast,2,0,"治疗量"),"team",blast.Get(buff));
    Bind(pkg,"burst",q,195,1200);
    MelodyTraits(pkg);
  }
}
