namespace Rotation;

sealed partial class AtomicActors {
  const string Fang="雷牙 · 雷狼",FangClaw="雷之印",FangCount="雷之印数量",FangArc="魔导 · 苍雷奔涌间隔",
    FangWake="觉醒 · 冷却缩短与重置",FangBite="撕咬 · 点按降低防御",FangVolt="天狼 · 大剑充能",FangWait="天狼 · 落雷间隔";
  static void FangTraits(J pkg){
    TalentFlags(pkg,("a1",FangWake),("c4",FangBite),("c6",FangVolt));
    var g=new SkillCanvas("狼性");var gain=Watch(g,"particle","获得微粒或晶球");
    g.Chain(gain,g.Test(OwnSource(g,gain),"雷泽在场"),GiveStat(g,"狼性","dmg%",g.Const(.1),480));
    AddTalent(pkg,"c1",g);
  }
  static void ClawInputs(SkillCanvas g){
    FlagInputs(g,FangVolt);g.Resource(FangCount,3);
  }
  static BlueprintNode WolfSix(SkillCanvas g)=>AllTrue(g,Is(g,FangVolt),new AtomicEffects(g).Actor("hexerei"));
  static BlueprintNode ConsumeSigils(SkillCanvas g){
    var energy=Scale(g,g.Get(FangCount),5,"每个雷之印返还五点能量");
    var cr=GiveStat(g,"天狼 · 暴击率","cr",g.Const(.1),900);cr.Hitlag=false;
    var cd=GiveStat(g,"天狼 · 暴击伤害","cd",g.Const(.5),900);cd.Hitlag=false;
    var refund=Steps(g,g.Cmd("skillEnergy","消耗雷之印返能",FangClaw,value:energy),Status(g,FangClaw,0),
      If(g,WolfSix(g),"六命 · 消耗雷之印时提高双暴",Steps(g,cr,cd)));
    return Seq(g,If(g,Has(g,FangClaw),"存在有效的雷之印",refund),g.Set(FangCount,0));
  }
  BlueprintNode ClawGain(SkillCanvas g){
    var effects=new AtomicEffects(g);
    var cap=g.Choose(WolfSix(g),g.Const(3),g.Const(1),"魔导六命 · 直接获得三个雷之印");
    var before=g.Choose(Has(g,FangClaw),g.Get(FangCount),g.Const(0),"已有印记数");
    var total=g.Op("add",before,cap,"叠加后数量");
    var overflow=AllTrue(g,g.Op("gt",total,g.Const(3)),Has(g,Fang),effects.Actor("hexerei"),
      g.Op("ge",effects.Team("sum","hexerei","魔导角色数量"),g.Const(2)),g.Op("not",Has(g,FangArc)));
    var h=Spell(1,0,"electro",5,37,0,kind:"none") with{Y=2};
    var arc=ActionHit(g,"苍雷奔涌 · 落雷",h,"untyped","落雷",rate:g.Const(1.5));
    var gain=g.Timer(74,"溢出后恢复能量",g.Cmd("skillEnergy","恢复七点能量","苍雷奔涌",7),"independent");
    var flash=If(g,overflow,"魔导秘仪 · 雷狼存在且雷之印溢出",Steps(g,Status(g,FangArc,60),arc,gain));
    return Seq(g,flash,Steps(g,g.Write(FangCount,g.Op("min",total,g.Const(3))),Status(g,FangClaw,1080)));
  }
  void ClawThunder(SkillCanvas g,BlueprintNode m,CastData p){
    ClawInputs(g);FlagInputs(g,FangBite,FangWake);
    var er=g.Choose(InTime(g,FangClaw),Scale(g,g.Get(FangCount),.2,"每个雷之印的充能加成"),g.Const(0));
    g.Wire(g.Entry("装备雷之印","init"),GiveStat(g,"雷之印 · 充能效率","er",er));
    var hold=HeldCast(g);var mode=Has(g,Fang);
    BlueprintNode Pick(int normal,int wolf,int heavy,int both)=>
      g.Choose(hold,g.Choose(mode,g.Const(both),g.Const(heavy)),g.Choose(mode,g.Const(wolf),g.Const(normal)),"蓄力与雷牙状态");
    void T(string port,int normal,int wolf,int heavy,int both){
      if(port.StartsWith("after_"))m.Timing.Cancel.TryAdd(port[6..],normal);
      g.Data(Pick(normal,wolf,heavy,both),m,port);
    }
    T("length",74,76,103,96);T("queue",31,32,52,52);T("cooldownDelay",30,31,52,52);
    T("after_attack",70,76,102,96);T("after_swap",74,75,91,88);T("after_burst",69,76,103,96);
    T("after_dash",31,32,52,53);T("after_jump",31,32,52,52);
    var cd=g.Choose(hold,g.Const(600),g.Const(360));
    g.Data(g.Choose(Is(g,FangWake),g.Op("floor",Scale(g,cd,.82,"一破解锁冷却缩减")),cd),m,"cooldown");
    BlueprintNode Strike(bool held,bool wolf){
      var h=p.Hits[0];int frame=held?55:wolf?33:32;
      if(held)h=Spell(1,0,"electro",5,frame,300,snapshot:frame);
      else h=h with{Width=wolf?3:2.4,Delay=frame,Snapshot=frame};
      var name=held?"利爪与苍雷 · 长按":"利爪与苍雷 · 点按";
      var hit=ActionHit(g,name,h,"skill",name,keepCallbacks:true);
      if(!wolf)FirstResponse(g,hit,g.Cmd("skillParticle","雷牙外产球",name,held?4:3,configure:n=>{n.Element="electro";n.ICD=60;n.Hitlag=true;}));
      if(held){
        g.Wire(hit,g.Timer(frame,"长按清空雷之印",ConsumeSigils(g),"independent"));
      }else{
        var lower=g.Cmd("skillDefense","降低本次目标防御力",FangBite,-.15,configure:n=>{n.Duration=420;n.Hitlag=true;});
        Target(g,lower,"current");g.Respond(hit,"contact",If(g,Is(g,FangBite),"四命 · 逐目标减防",lower));
        FirstResponse(g,hit,ClawGain(g));
      }
      return hit;
    }
    var tap=If(g,mode,"雷牙 · 扩大点按范围",Strike(false,true),Strike(false,false));
    var held=If(g,mode,"雷牙 · 不产球",Strike(true,true),Strike(true,false));
    g.Chain(g.Entry("施放利爪与苍雷","begin"),If(g,hold,"长按或点按",held,tap));
  }
  static BlueprintNode WolfAura(SkillCanvas g){
    const string slot="雷牙 · 自附着周期";
    BlueprintNode Attach()=>g.Cmd("skillSelfAura","雷牙 · 施加自身雷附着","雷牙",1,
      configure:n=>{n.Element="electro";n.Who="self";n.Duration=120;});
    var reaction=g.Cmd("skillSelfReact","雷牙 · 对已有附着触发反应","雷牙",1,configure:n=>{n.Who="active";n.Element="electro";});
    g.Wire(reaction,Attach(),"in","else");
    var immune=g.Op("gt",g.Query("selfAura.hydro"),g.Const(0),"雷牙期间免疫自身感电");
    var pulse=If(g,immune,"场上角色带有水附着",Attach(),reaction);
    var active=AllTrue(g,InTime(g,Fang),g.N("skillActive","雷泽在场"));
    var work=If(g,active,"雷牙生效期间",pulse,Slot(g,slot,g.N("skillStopCycle","停止雷牙自附着")));
    return Slot(g,slot,PulseTask(g,"雷牙 · 每两秒自附着",0,120,30,work));
  }
  void FangBurst(SkillCanvas g,CastData p){
    ClawInputs(g);FlagInputs(g,FangWake);
    var gate=InTime(g,Fang);
    var speed=GiveStat(g,"雷牙 · 攻速","atkspd%",g.Choose(gate,TalentBy(g,2,1,"普攻速度提升"),g.Const(0)));
    var resist=GiveStat(g,"雷牙 · 雷元素抗性","electro_res",g.Choose(gate,g.Const(.8),g.Const(0)));
    var guard=g.N("constructMod","雷牙 · 抗打断",n=>{ModSignature.Select(n,ModSignature.Poise);n.Modifier.Sample="live";});
    g.Data(gate,guard,"gate");g.Data(new AtomicEffects(g).Percent(50,"削韧减半"),guard);
    var bind=g.N("bindMod","雷狼在场时生效",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    g.Wire(guard,bind,ModifierNodes.AddSlot(bind,"雷牙 · 抗打断"),"effect");
    g.Chain(g.Entry("初始化雷牙","init"),speed,resist,bind);
    var reset=If(g,Is(g,FangWake),"觉醒",g.Cmd("skillResetCD","重置利爪与苍雷","skill"));
    g.Observe("雷牙剩余帧",g.Query("status",Fang));
    g.Observe("雷之印剩余帧",g.Query("status",FangClaw));
    g.Observe("雷之印数量",g.Choose(InTime(g,FangClaw),g.Get(FangCount),g.Const(0)));
    g.Observe("天狼落雷冷却帧",g.Query("status",FangWait));
    g.Observe("苍雷奔涌冷却帧",g.Query("status",FangArc));
    g.Observe("前台雷附着量",g.Query("selfAura.electro"));
    var start=g.Timer(32,"雷狼降临",Seq(g,reset,Steps(g,HaltStatus(g,Fang,900),WolfAura(g))),"independent");
    var first=ActionHit(g,"雷牙",p.Hits[0],"burst","雷牙");
    var consume=g.Timer(7,"扣除爆发能量后清空雷之印",ConsumeSigils(g),"independent");
    g.Chain(g.Entry("发动雷牙","begin"),start,first,consume);
    var left=g.Op("min",g.Query("status",Fang),g.Const(900));
    var refund=g.Op("divide",left,g.Const(90),"剩余时间线性折算 · 至多十点");
    g.Chain(g.Entry("离场","swap"),g.Test(InTime(g,Fang)),g.Cmd("skillEnergy","提前退场返能",Fang,value:refund),Status(g,Fang,0));
  }
  void WolfFollow(SkillCanvas root,SkillCanvas g,BlueprintNode launch,HitData h,int i){
    ClawInputs(root);const string withWolf="本段雷狼协同";root.Resource(withWolf,1,0,false,true);
    root.Wire(root.Entry("起手时记录雷牙状态","begin"),root.Write(withWolf,root.Choose(Has(root,Fang),root.Const(1),root.Const(0))));
    var rate=g.Op("multiply",g.N("talent","本段普攻倍率",n=>n.Table=[..h.Rate]),TalentBy(g,2,0,"雷狼协同比例"));
    var extra=g.Choose(new AtomicEffects(g).Actor("hexerei"),Scale(g,g.Query("atk"),.7,"雷狼强化"),g.Const(0));
    var wolf=Spell(2,0,"electro",i==1?3.4:2.4,1,0,snapshot:1,kind:"slash",icd:"burst") with{
      Shape=i==1?"box":"circle",Length=i==1?3.4:0,Y=new double[]{1,.5,1,1.8}[i]};
    var hit=ActionHit(g,"雷狼 · 协同",wolf,"burst","雷狼",rate:rate,flat:extra);
    var bolt=Spell(1,0,"electro",1.5,1,0,snapshot:1,center:"current",kind:"none") with{Y=.7};
    var lightning=ActionHit(g,"天狼 · 落雷",bolt,"untyped","落雷",rate:g.Const(1),keepCallbacks:true);
    FirstResponse(g,lightning,If(g,g.Op("not",Has(g,Fang)),"雷牙外获得雷之印",ClawGain(g)));
    var charged=AllTrue(g,Is(g,FangVolt),g.Op("not",Has(g,FangWait)));
    FirstResponse(g,launch,Seq(g,If(g,Is(g,withWolf),"协同攻击",hit),If(g,charged,"大剑充能就绪",Steps(g,HaltStatus(g,FangWait,600),lightning))));
  }
}
