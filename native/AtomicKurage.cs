namespace Rotation;

sealed partial class AtomicActors {
  const string Pearl="仪来羽衣",Jelly="化海月",JellyHP="化海月 · 施放时生命值",JellyHeal="化海月 · 施放时治疗加成",
    JellyBonus="化海月 · 羽衣附加值",JellyEarly="化海月 · 提前退场",JellyWindow="化海月 · 退场判定";
  static void JellyVars(SkillCanvas g){
    g.Resource(JellyBonus,10000000).Real=true;
    g.Resource(JellyEarly,1);
  }
  BlueprintNode PearlBonus(SkillCanvas g,int row){
    var flat=g.Op("multiply",g.Query("hp"),TalentBy(g,2,row,"仪来羽衣 · 生命值倍率"),"按生命值上限提高伤害");
    return g.Choose(InTime(g,Pearl),flat,g.Const(0),"仪来羽衣持续期间");
  }
  void Garment(SkillCanvas root){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,Pearl,75,InTime(root,Pearl)));
    JellyVars(root);
    var begin=root.Entry("穿上仪来羽衣","begin");
    var haste=root.Cmd("skillStat","普通攻击速度提升 10%","四命 · 攻速",.1,configure:n=>{n.Stat="atkspd%";n.Duration=600;});
    root.Chain(begin,Status(root,Pearl,600),root.Write(JellyBonus,PearlBonus(root,5)),If(root,ConsAt(root,4),"四命 · 攻速",haste));
    var refresh=root.Cue("refresh","匣中玉栉 · 刷新化海月",46,false,"state","形态与持续时间");
    refresh.Chain(refresh.Test(HasAsc(refresh,1),"已解锁匣中玉栉"),refresh.Test(InTime(refresh,Jelly),"化海月仍在场"),
      Status(refresh,Jelly,721));
    var exit=root.Entry("离开前台","swap");
    root.Chain(exit,root.Write(JellyBonus,PearlBonus(root,5)),
      root.Write(JellyEarly,root.Choose(InTime(root,JellyWindow),root.Const(1),root.Const(0),"在施放后一百帧内退出")),
      Status(root,Pearl,0));
  }
  void Kurage(J pkg){
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");
    var root=new SkillCanvas(Title(1));
    root.Motion(24,new(){["dash"]=29,["jump"]=29}).Timing.CooldownDelay=20;
    JellyVars(root);
    root.Resource(JellyHP,10000000).Real=true;root.Resource(JellyHeal,100).Real=true;
    var g=root.Cue("kurage","化海月 · 快照",0,false,"support","生成与周期");
    var panel=Part(g,"skillCaptureStats","化海月施放时的角色面板");
    var bonus=g.Choose(Is(g,JellyEarly),g.Get(JellyBonus),PearlBonus(g,5),"提前退场时沿用保存的附加值");
    var h=Spell(1,2,"hydro",6,0,0,kind:"none") with{Y=3};
    var hit=ActionHit(g,"化海月 · 水波",h,"skill","化海月",stored:panel,flat:bonus);
    DrawParticles(g,hit,"hydro",0,.67,60,false);
    var low=g.Op("le",new AtomicEffects(g).ActiveStat("hpRatio","前台生命值比例"),g.Const(.5),"生命值不超过一半");
    var extra=g.Choose(g.Op("and",ConsAt(g,2),low),g.Const(.045),g.Const(0),"二命 · 治疗倍率提高");
    var rate=g.Op("add",TalentBy(g,1,0,"每次治疗生命值倍率"),extra);
    var healing=g.Op("add",g.Op("multiply",g.Get(JellyHP),rate),TalentBy(g,1,1,"治疗固定值"));
    var pulse=Steps(g,g.Test(InTime(g,Jelly),"化海月仍在场"),hit,Healing(g,"化海月 · 治疗前台",healing,"active",g.Get(JellyHeal)));
    var clock=g.N("skillCycle","首击间隔 126 帧，之后每 120 帧",n=>{
      n.Text="replace";n.Delay=24;n.Num=126;n.Duration=0;n.Max=16;
    });
    var elapsed=g.N("le","首次触发");g.Wire(clock,elapsed,"a","ticks");g.Data(g.Const(1),elapsed,"b");
    // The first interval is longer only once, so use a live formula rather
    // than an alternating interval list.
    g.Data(g.Choose(elapsed,g.Const(126),g.Const(120),"化海月下一次间隔"),clock,"interval");
    g.Wire(clock,pulse,"in","pulse");
    g.Chain(panel,g.Write(JellyHP,g.Query("hp")),g.Write(JellyHeal,Given(g)),g.Set(JellyEarly,0),
      g.Write(JellyBonus,PearlBonus(g,5)),Status(g,JellyWindow,100),Status(g,Jelly,751),clock);
    Bind(pkg,"skill",root,61,1200);
    var a4=new SkillCanvas("真珠御呗");
    var hitEvent=Watch(a4,"beforeHit","命中前 · 治疗加成转化");
    var amount=Scale(a4,a4.Op("multiply",Given(a4),a4.Query("hp")),.15,"治疗加成的 15% 乘生命值上限");
    a4.Chain(hitEvent,a4.Test(OwnSource(a4,hitEvent)),a4.Test(TypeIs(a4,"normal","charge"),"普通攻击或重击"),
      a4.Test(InTime(a4,Pearl)),a4.Cmd("skillHitFlat","本次命中追加伤害",value:amount));
    AddTalent(pkg,"a4",a4);
  }
}
