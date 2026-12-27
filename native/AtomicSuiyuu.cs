namespace Rotation;

sealed partial class AtomicActors {
  static void NamisenTalents(J pkg){
    var pressure=new SkillCanvas("镜华风姿");
    var ev=Watch(pressure,"beforeHit","命中前检查敌人生命值");
    var health=Property(pressure,ev,"hpRatio","target");
    var low=pressure.Op("le",health,pressure.Const(.5),"敌人生命值不高于一半");
    pressure.Chain(ev,pressure.Test(OwnSource(pressure,ev),"自己的攻击"),pressure.Test(TypeIs(pressure,"normal"),"普通攻击伤害"),
      pressure.Test(low,"满足生命值条件"),pressure.Cmd("skillHitStat","伤害提高 40%",value:pressure.Const(.4),configure:n=>n.Stat="dmg%"));
    AddTalent(pkg,"c1",pressure);
    var source=new SkillCanvas("世有源泉");
    source.Resource(Namisen,5);
    var full=source.Op("ge",source.Get(Namisen),source.Const(3),"至少三层浪闪");
    var extra=source.Choose(full,source.Const(.5),source.Const(0),"浪闪提高生命值上限");
    source.Wire(source.Entry("随层数改变","init"),source.Cmd("skillStat","生命值上限提高","世有源泉",value:extra,configure:n=>{n.Stat="hp%";n.Duration=0;}));
    AddTalent(pkg,"c2",source);
    var energy=new SkillCanvas("神里流·破月渐盈");
    const string clock="破月渐盈 · 后台计时";
    BlueprintNode Recovery(){
      var off=energy.Op("not",HasFront(energy));
      var below=energy.Op("lt",new AtomicEffects(energy).Actor("energy"),energy.Const(40),"元素能量不足 40 点");
      return If(energy,energy.Op("and",off,below),"后台恢复元素能量",
        energy.Cmd("skillEnergy","回复 2 点元素能量","破月渐盈",2),Slot(energy,clock,energy.N("skillStopCycle","回到场上或能量足够")));
    }
    energy.Wire(energy.Entry("战斗开始","begin"),Slot(energy,clock,PulseTask(energy,"开场后台回复",0,60,36000,Recovery())));
    energy.Wire(energy.Entry("切到后台","swap"),Slot(energy,clock,PulseTask(energy,"切人每秒回复",60,60,36000,Recovery())));
    AddTalent(pkg,"a4",energy);
  }
  void Suiyuu(J pkg){
    var root=new SkillCanvas(Title(2));
    root.Motion(120,new(){["skill"]=122,["dash"]=122,["jump"]=122,["swap"]=120}).Timing.EnergyDelay=5;
    var opening=root.Cue("speed","不厌细流 · 攻击速度",0,false,"status","命之座");
    var speed=opening.Cmd("skillStat","队伍普通攻击速度提高","不厌细流",.15,configure:n=>{n.Stat="atkspd%";n.Who="team";n.Duration=900;n.Hitlag=true;});
    If(opening,ConsAt(opening,4),"四命 · 提升攻速",speed);
    var g=root.Cue("rain","水囿 · 选敌与水花剑",101,false,"rain","元素爆发");
    const string mark="水花剑 · 暂不可选";
    var field=Slot(g,"神里流·水囿",g.N("skillZone","神里流·水囿",n=>{n.Duration=1080;n.Area=new(){Anchor="origin",Scan=30};}));
    Target(g,field,"active");
    g.Wire(g.N("skillRange","水囿范围",n=>{n.Text="circle";n.BoxW=10;n.Num=0;}),field,"area","area");
    var targets=EnemiesIn(g,"水囿内未被标记的敌人",10,"object");targets.WithoutStatus=mark;
    var stamp=g.Cmd("skillMarkEnemy","水花剑 · 标记 87 帧",mark,configure:n=>{n.Duration=87;n.Hitlag=true;});Target(g,stamp,"current");
    var stored=Part(g,"skillCaptureStats","水囿生成时的快照");
    var h=Spell(2,0,"hydro",2.5,38,0,kind:"none",icd:"burst");
    var rain=ActionHit(g,"水花剑",h with{Center="current"},"burst","水花剑",stored:stored);
    var point=Disk(g,"无可选目标时的随机落点",1.5,9.5);
    var missed=ActionHit(g,"水花剑 · 随机落点",h with{Center="object"},"burst","水花剑",stored:stored,offset:point);
    var hit=RandomPick(g,targets,"随机选定水花剑目标",Steps(g,stamp,rain),Steps(g,point,missed));
    var power=TalentBy(g,2,1,"水囿 · 普通攻击伤害加成");
    var bonus=g.Cmd("skillAttackMod","当前场上角色获得普通攻击伤害加成","神里流·水囿",value:power,configure:n=>{
      n.Stat="dmg%";n.HitTag="normal";n.Who="active";n.Hitlag=true;n.Duration=90;
    });
    Target(g,bonus,"active");
    var nearby=WithinRange(g,"active","水囿中的前台角色",10,"object");
    var inside=g.Op("gt",NumberOf(g,nearby,"圈内前台人数"),g.Const(0));
    var rainClock=PulseTask(g,"每 30 帧落下一柄水花剑",0,30,36,Seq(g,hit,If(g,inside,"在水囿内刷新普攻加成",bonus)));
    g.Chain(stored,field,rainClock);
    Bind(pkg,"burst",root,123,1200);
  }
}
