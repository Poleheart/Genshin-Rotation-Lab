namespace Rotation;

sealed partial class AtomicActors {
  const string RockShield="热情拂扫 · 护盾等级",RockDef="热情拂扫 · 施放时防御力",RockHits="热情拂扫 · 敌人数量",
    RockUpdate="热情拂扫 · 生成请求",RockCycle="舞遍节拍 · 火伤周期",RockGuard="热情拂扫";
  static void RockVars(SkillCanvas root){
    root.Resource(RockShield,3);root.Resource(RockDef,1000000).Real=true;root.Resource(RockUpdate,999999);
  }
  static BlueprintNode RockPresent(SkillCanvas g)=>g.Op("gt",g.Query("shieldHP",RockGuard),g.Const(0),"热情拂扫护盾未破裂");
  void Rave(SkillCanvas root){
    RockVars(root);root.Resource(RockHits,999,0,false,true);
    var g=root.Cue("rave","保存防御力与护盾判定",0,false,"ward","护盾");
    var effective=g.Op("add",g.Get(RockHits),g.Choose(HasAsc(g,1),g.Const(1),g.Const(0),"没听众也要演奏…"),"用于判定护盾等级的数量");
    var tier=g.Op("max",g.Const(1),g.Op("min",g.Const(3),effective),"命中人数决定护盾等级");
    var aura=g.Cmd("skillSelfAura","短暂为自身附着火元素",RockGuard,1,configure:n=>{n.Element="pyro";n.Duration=30;n.Who="self";});
    var apply=Steps(g,aura,g.Write(RockShield,tier),g.Add(RockUpdate,1));
    g.Chain(g.Write(RockDef,g.Query("def")),g.Timer(28,"按角色时钟结算护盾",apply,"independentCharacter"));
  }
  void RaveCount(SkillCanvas g,BlueprintNode hit){
    var lower=Shred(g,"节奏的传染","physical",g.Const(-.15),720);
    g.Respond(hit,"contact",Steps(g,g.Add(RockHits,1),If(g,ConsAt(g,4),"四命 · 挥舞命中降低物理抗性",lower)));
  }
  BlueprintNode RockFire(SkillCanvas g,int delay){
    var data=Spell(1,6,"pyro",3,1,0,snapshot:1,kind:"none") with{Delay=delay};
    return ActionHit(g,"三级护盾 · 火元素伤害",data,"skill","三级护盾",rate:TalentBy(g,1,6,"战技持续伤害"));
  }
  void RockBurst(SkillCanvas root){
    RockVars(root);
    var g=root.Cue("burstShield","开场即兴段 · 三级护盾与额外火伤",0,false,"ward","摇滚护盾");
    var shield=Steps(g,g.Set(RockShield,3),g.Add(RockUpdate,1));
    g.Chain(g.Test(ConsAt(g,2),"二命"),g.Write(RockDef,g.Query("def")),g.Timer(43,"生成三级护盾",shield,"independentCharacter"),RockFire(g,65),RockFire(g,83));
  }
  void RockProtection(J pkg){
    var g=new SkillCanvas("热情拂扫 · 护盾与舞遍节拍");
    RockVars(g);
    BlueprintNode Amount(int row){
      var part=g.Op("multiply",g.Get(RockDef),TalentBy(g,1,row,"护盾倍率"),"防御力转化");
      return g.Op("add",part,TalentBy(g,1,row+1,"固定盾量"));
    }
    var full=Same(g,RockShield,3);
    var amount=g.Choose(full,Amount(4),g.Choose(Same(g,RockShield,2),Amount(2),Amount(0)),"按护盾等级选择吸收量");
    // E and Q share a single shield and a single pulse clock.
    var shield=g.Cmd("skillShield","摇滚护盾",RockGuard,value:amount,configure:n=>{n.ShieldElement="pyro";n.Duration=720;n.FollowActive=true;});
    var still=AllTrue(g,full,RockPresent(g));
    var pulse=Slot(g,RockCycle,PulseTask(g,"提前一帧发射 · 每两秒命中",119,120,6,If(g,still,"三级护盾未破裂",RockFire(g,1),StopSample(g,RockCycle))));
    g.Chain(g.Entry("收到生成请求","change",variable:RockUpdate),shield,If(g,full,"三级护盾 · 舞遍节拍",pulse,StopSample(g,RockCycle)));
    AddTalent(pkg,"innate",g);
  }
  const string RaveHaste="绝命的加速";
  void RaveTraits(J pkg){
    RockProtection(pkg);
    var a=new SkillCanvas("这才是摇滚！");
    var value=a.Choose(RockPresent(a),a.Const(.15),a.Const(0));
    a.Chain(a.Entry("初始化","init"),AttackBuff(a,a.Doc.Name,"phys%","any",value,0,"active"));
    AddTalent(pkg,"a4",a);
    var g=new SkillCanvas(RaveHaste);
    var hit=Watch(g,"damage","自身造成暴击");
    var own=AllTrue(g,OwnSource(g,hit),Property(g,hit,"isActive","source"),TypeIs(g,"normal","charge","skill","burst"),g.Op("not",Has(g,g.Doc.Name)));
    var p=new AtomicEffects(g);
    var state=p.Actor("motionState");
    var swinging=g.Op("or",g.Op("eq",state,p.StateMenu("normal")),g.Op("eq",state,p.StateMenu("charge")),"普通攻击或重击期间");
    g.Chain(hit,g.Test(own,"在场造成伤害"),TestField(g,hit,"crit","本次命中暴击"),
      HaltStatus(g,g.Doc.Name,300),GiveStat(g,"攻击速度提升","atkspd%",g.Choose(swinging,g.Const(.12),g.Const(0)),300));
    AddTalent(pkg,"c1",g);
    var last=new SkillCanvas("地狱里摇摆");
    var context=new AtomicEffects(last);
    var charging=AllTrue(last,context.Actor("isActive"),last.Op("eq",context.Actor("motionState"),context.StateMenu("charge")));
    var bonus=last.Choose(charging,Scale(last,last.Query("def"),.5),last.Const(0),"重击期间转化防御力");
    last.Wire(last.Entry("初始化","init"),GiveStat(last,last.Doc.Name,"atk",bonus));
    AddTalent(pkg,"c6",last);
  }
}
