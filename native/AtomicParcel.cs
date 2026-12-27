namespace Rotation;

sealed partial class AtomicActors {
  const string ParcelShield="安全运输护盾",ParcelA1="妖说歧尾之变",ParcelOne="物器流转",ParcelSix="沿途百景会心",
    ParcelLayers="猫箱急件 · 加固包装",ParcelNew="安全运输护盾 · 本次吸收量";
  void ParcelTalents(J pkg){
    TalentFlags(pkg,("a1",ParcelA1),("c1",ParcelOne),("c6",ParcelSix));
    const string icd="韦驮骏足 · 间隔";
    var g=new SkillCanvas("韦驮骏足");
    var ev=Watch(g,"damage","持有安全运输护盾的前台角色命中");
    var enabled=AllTrue(g,Property(g,ev,"isActive","source"),TypeIs(g,"normal","charge","plunge"),
      g.Op("gt",g.Query("shieldHP",ParcelShield),g.Const(0)),g.Op("not",Has(g,icd)));
    var extra=casts.Value[id]["burst"].Hits[1] with{Center="target",Deployable=false,At=0,Delay=0};
    g.Chain(ev,g.Test(enabled,"有护盾且协同攻击就绪"),HaltStatus(g,icd,228),
      ActionHit(g,g.Doc.Name,extra,"burst","协同攻击",rate:g.Const(2)));
    AddTalent(pkg,"c4",g);
  }
  static BlueprintNode ParcelShort(SkillCanvas g)=>g.Op("ne",Param(g,"short_hold","短按战技","填 1 冲撞一次后立刻翻正爪击，优先于长按。"),g.Const(0));
  static BlueprintNode ParcelTime(SkillCanvas g)=>g.Op("min",g.Const(600),g.Op("max",g.Const(0),
    Param(g,"hold","猫箱急件持续帧","不填为点按，长按填 1 至 600。进入猫箱后每 30 帧冲撞一次，技能冷却随时长增加。")));
  BlueprintNode MakeParcelShield(SkillCanvas g,BlueprintNode shield,bool reinforce){
    BlueprintNode Capacity(int i,string label)=>g.Op("add",
      g.Op("multiply",g.Query("hp"),TalentBy(g,1,i,label+" · 生命值上限比例")),TalentBy(g,1,i+1,label+" · 固定值"),label);
    var baseHP=Capacity(0,"本次护盾吸收量");
    if(reinforce)baseHP=g.Op("multiply",baseHP,Scale(g,g.Get(ParcelLayers),.2,"每层加固包装 20%"));
    var raw=g.Op("add",g.Query("shieldHP",ParcelShield),baseHP,"叠加剩余吸收量");
    var amount=g.Write(ParcelNew,g.Op("min",raw,Capacity(2,"护盾叠加上限")));
    var ready=g.Timer(1,"下一帧生成或刷新护盾",shield,"independent");
    if(reinforce)return Steps(g,g.Test(AllTrue(g,Is(g,ParcelA1),Is(g,ParcelLayers)),"结算本轮加固包装"),amount,g.Set(ParcelLayers,0),ready);
    var aura=g.Cmd("skillSelfAura","为绮良良附着草元素",ParcelShield,1,configure:n=>{n.Who="active";n.Element="dendro";n.Duration=6;});
    return Steps(g,amount,ready,aura);
  }
  void ParcelSkill(SkillCanvas root,CastData p,BlueprintNode motion){
    FlagInputs(root,ParcelA1,ParcelSix);
    root.Resource(ParcelLayers,3);root.Resource(ParcelNew,999999).Real=true;
    var slide=ParcelShort(root);var duration=ParcelTime(root);
    var held=root.Op("gt",duration,root.Const(0));
    BlueprintNode Form(int tap,int brief,BlueprintNode sustain)=>root.Choose(slide,root.Const(brief),
      root.Choose(held,sustain,root.Const(tap)),"短按、长按或点按");
    BlueprintNode Time(int tap,int brief,int plus)=>Form(tap,brief,root.Op("add",duration,root.Const(plus)));
    root.Data(Time(p.Length,79,68),motion,"length");root.Data(Time(p.Queue,72,59),motion,"queue");
    foreach(var (key,normal) in motion.Timing.Cancel){
      int quick=key switch{"attack" or "swap"=>72,"skill"=>75,_=>74};
      int plus=key switch{"attack"=>59,"skill" or "dash"=>62,_=>63};
      root.Data(Time(normal,quick,plus),motion,"after_"+key);
    }
    var half=root.Op("floor",root.Op("divide",duration,root.Const(30)),null,"每完整半秒");
    root.Data(Form(480,492,root.Op("add",Scale(root,half,12,"每半秒增加 12 帧冷却"),root.Const(480))),motion,"cooldown");
    root.Data(Time(12,27,14),motion,"cooldownDelay");
    var boon=root.Group("boon",ParcelSix);
    var all=new List<BlueprintNode>{boon.Test(Is(boon,ParcelSix),"六命 · 提高全队元素伤害")};
    foreach(string stat in new[]{"pyro%","hydro%","cryo%","electro%","anemo%","geo%","dendro%"})
      all.Add(GiveStat(boon,ParcelSix+" · "+stat,stat,boon.Const(.12),900,"team"));
    boon.Chain([..all]);
    root.Wire(root.Entry("释放秘法 · 惊喜特派","preBurst"),root.Invoke("boon"));
    var g=root.Cue("parcel","呜喵町飞足",0,false,"attacks","元素战技");
    var shortHold=ParcelShort(g);var delay=ParcelTime(g);
    var box=g.Op("or",shortHold,g.Op("gt",delay,g.Const(0)));
    BlueprintNode At(int quick,int plus)=>g.Choose(shortHold,g.Const(quick),g.Op("add",delay,g.Const(plus)));
    var snap=Part(g,"skillCaptureStats","猫箱急件 · 起手面板");
    var tap=ActionHit(g,"甩尾飞踢",p.Hits[0],"skill","点按");
    var data=Spell(1,4,"dendro",3,0,25,kind:"none",icd:"pair") with{IcdTag="ElementalArtHold",IcdGroup="Default"};
    var roll=ActionHit(g,"猫箱急件 · 冲撞",data,"hold","冲撞",stored:snap,keepCallbacks:true);
    var orb=g.Cmd("skillParticle","冲撞产生一枚草元素微粒","猫箱急件",1,configure:n=>{n.Element="dendro";n.ICD=240;n.Hitlag=true;});
    // Each enemy can be hit once per wave. All enemies in the wave may contribute packaging.
    g.Respond(roll,"contact",Steps(g,orb,g.Test(Is(g,ParcelA1),ParcelA1),g.Add(ParcelLayers,1)));
    var count=g.Op("floor",g.Op("divide",g.Op("add",delay,g.Const(26)),g.Const(30)),null,"第 16 帧至结束前的冲撞次数");
    var waves=g.Choose(shortHold,g.Const(1),count);
    var pulse=PulseTask(g,"猫箱急件 · 每半秒冲撞",16,30,1,roll);pulse.KeepOrder=true;
    g.Data(g.Choose(shortHold,g.Const(17),g.Const(16)),pulse,"first");g.Data(waves,pulse,"count");
    var bump=If(g,g.Op("gt",waves,g.Const(0)),"持续时间达到首次冲撞",pulse);
    var end=Spell(1,5,"dendro",2.6,0,200,kind:"none") with{Y=.5,Halt=6,Factor=.01,Defense=true};
    var due=At(48,36);
    var kick=ActionHit(g,"翻正爪击",end,"skill","翻正爪击",snapshotFrames:due);
    foreach(var h in new[]{tap,kick})
      FirstResponse(g,h,g.Cmd("skillParticle","产生三枚草元素微粒","猫爪踢击",3,configure:n=>{n.Element="dendro";n.ICD=18;n.Hitlag=true;}));
    // Both refresh paths must address the same shield instance.
    var shield=g.Cmd("skillShield",ParcelShield,ParcelShield,value:g.Get(ParcelNew),configure:n=>{n.Duration=720;n.FollowActive=true;n.ShieldElement="dendro";});
    var finish=g.Timer(26,"猫箱急件结束时结算加固包装",MakeParcelShield(g,shield,true),"independentCharacter");
    g.Data(At(26,14),finish,"delay");
    var run=Steps(g,PhaseMark(g,"猫箱急件"),Seq(g,bump,Steps(g,kick,finish)));
    g.Chain(g.Set(ParcelLayers,0),snap,Seq(g,g.Invoke("boon"),Steps(g,g.Timer(14,"进入安全运输护盾",MakeParcelShield(g,shield,false),"independentCharacter"),
      If(g,box,"进入猫箱急件",run,tap))));
  }
}
