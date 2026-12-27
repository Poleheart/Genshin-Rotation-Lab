namespace Rotation;

sealed partial class AtomicActors {
  const string ScreenSlot="璇玑屏",ScreenGone="璇玑屏碎裂次数",ScreenHere="自身璇玑屏存在";
  void JadeTalents(J pkg){
    foreach(int con in new[]{3,5}){
      ActorLayout.AddCons(pkg,con);Plus(pkg,con,con==3?"burst":"skill");
    }
    var c6=new SkillCanvas("七星璨璨凝流光");
    c6.Resource(Jades,7);
    c6.Chain(c6.Entry("施放天权崩玉","preBurst"),c6.Set(Jades,7));
    ActorLayout.Definition(pkg,ActorLayout.AddCons(pkg,6))["name"]=c6.Doc.Name;Bind(pkg,"c6",c6);

    var c2=new SkillCanvas("璇玑合璧镇昆仑");
    c2.Resource(ScreenGone,99999);
    const string cd="璇玑合璧触发间隔";
    c2.Chain(c2.Entry("璇玑屏破裂时","change",variable:ScreenGone),
      c2.Test(c2.Op("not",Has(c2,cd)),"间隔已过"),
      c2.Test(c2.Op("gt",c2.Query("skillCD"),c2.Const(0)),"战技仍在冷却"),
      Status(c2,cd,360),c2.Cmd("skillResetCD","重置元素战技冷却","skill"));
    ActorLayout.Definition(pkg,ActorLayout.AddCons(pkg,2))["name"]=c2.Doc.Name;Bind(pkg,"c2",c2);

    var c4=new SkillCanvas("攻守易形著神机");
    c4.Resource(ScreenHere,1);
    var front=c4.N("sampleObject","当前场上角色");Target(c4,front,"active");
    var distance=Property(c4,front,"constructDistance","object");distance.Stat="ningguang";
    var radius=Expose(c4,"璇玑屏保护半径（米，暂按战技范围）",5);
    var nearby=AllTrue(c4,Is(c4,ScreenHere),c4.Op("ge",distance,c4.Const(0)),c4.Op("le",distance,radius));
    var ratio=c4.Choose(nearby,c4.Const(.10),c4.Const(0),"璇玑屏附近提高 10% 元素抗性");
    var shields=new[]{"pyro","hydro","electro","cryo","dendro","geo","anemo"}.Select(el=>
      GiveStat(c4,"璇玑屏 · "+ActorOps.AuraName(el)+"抗性",el+"_res",ratio,0,"active")).ToArray();
    c4.Wire(c4.Entry("注册七种元素抗性","init"),Steps(c4,shields));
    AddTalent(pkg,"c4",c4);

    // The local model samples a dash while a screen exists as a crossing.
    var a4=new SkillCanvas("储之千日，用之一时");
    var p=new AtomicEffects(a4);
    var test=a4.Test(a4.Op("ge",p.Actor("constructDistance","ningguang"),a4.Const(0)),"场上有璇玑屏");
    a4.Wire(p.Listen("dash"),test);
    p.Timed(test,"穿过璇玑屏 · 岩元素伤害加成",600,ModSignature.Panel,"geo%",p.Percent(12,"岩元素伤害加成"),target:"active");
    ActorLayout.Definition(pkg,"a4")["name"]=a4.Doc.Name;Bind(pkg,"a4",a4);
  }
  void JadeSkill(J pkg){
    var root=new SkillCanvas(Title(1));
    root.Motion(28,new(){["dash"]=28,["jump"]=29,["walk"]=53,["swap"]=60});
    root.Resource(ScreenGone,99999);root.Resource(ScreenHere,1);
    var g=root.Cue("screen","生成璇玑屏",0,false,"wall","璇玑屏");
    var host=Slot(g,ScreenSlot,g.N("skillHost","登记璇玑屏对象",n=>{n.Text="replace";n.Duration=1800;}));
    var register=Slot(g,ScreenSlot,g.N("skillConstruct","璇玑屏 · 岩造物",n=>{
      n.Text="ningguang";n.Shared=true;n.RefreshAll=true;n.Max=1;n.OffsetY=3;
    }));
    g.Wire(host,Steps(g,g.Set(ScreenHere,1),register),"in","created");
    g.Wire(host,Steps(g,g.Set(ScreenHere,0),g.Add(ScreenGone,1)),"in","end");
    var broken=Param(g,"noscreen","不保留璇玑屏","设为 1 时下一帧移除屏障。战技本身仍会命中。");
    g.Wire(host,If(g,g.Op("gt",broken,g.Const(0)),"释放后立即碎裂",
      g.Timer(1,"一帧后移除",End(g,ScreenSlot),"recast")));

    var strike=root.Cue("hit","璇玑屏伤害与留存面板",0,false,"damage","战技伤害");
    var h=Spell(1,0,"geo",5,17,133.2,snapshot:17) with{Defense=true,Deployable=true,Halt=3,Factor=.05,Y=3};
    var shot=ActionHit(strike,Title(1),h,"skill","元素战技");
    var saved=Part(strike,"skillCaptureStats","施放战技后第 17 帧留存面板");
    var store=Slot(strike,ScreenSlot,strike.N("skillStorePanel","保存到璇玑屏实例"));
    strike.Wire(shot,saved,"in","ready");strike.Wire(saved,store);
    strike.Wire(saved,store,"stored","stored");
    const string cd="璇玑屏产球间隔";
    var rng=strike.N("draw","额外微粒判定",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
    var count=strike.Choose(strike.Op("lt",rng,strike.Const(.33,"额外微粒概率")),strike.Const(4),strike.Const(3));
    var particles=strike.Cmd("skillParticle","生成岩元素微粒",cd,value:count,configure:n=>n.Element="geo");
    strike.Wire(shot,Steps(strike,strike.Test(strike.Op("not",Has(strike,cd)),"产球间隔已过"),HaltStatus(strike,cd,360),rng,particles),"in","contact");
    Bind(pkg,"skill",root,62,720);
  }
  void JadeBurst(J pkg){
    var root=new SkillCanvas(Title(2));
    root.Motion(98,new(){["dash"]=99,["jump"]=100,["walk"]=99,["swap"]=98}).Timing.EnergyDelay=3;
    BlueprintNode Missile(SkillCanvas g,int frame,BlueprintNode panel=null){
      var h=Spell(2,0,"geo",.5,frame,30,2,center:"primary",icd:"burst") with{
        Defense=true,Deployable=true,Travel=true,Windup=frame};
      return ActionHit(g,panel==null?Title(2):"璇玑屏 · 宝石",h,"burst","元素爆发",stored:panel);
    }
    int[] times=[62,97,106,110,116,124];
    for(int i=0;i<times.Length;i++){
      var g=root.Cue("missile"+i,"宝石 "+(i+1)+" · 前摇 "+times[i]+" 帧",0,false,"star","天权崩玉");
      var count=Param(g,"jade","自身宝石数","本体发射的宝石数量，范围 0 至 6。",6);
      If(g,g.Op("gt",count,g.Const(i)),"发射本枚宝石",Missile(g,times[i]));
    }
    var screen=root.Cue("gems","璇玑屏中的宝石",0,false,"release","璇玑屏碎裂");
    var load=Slot(screen,ScreenSlot,screen.N("skillLoadPanel","读取璇玑屏存储的面板"));
    var requested=Param(screen,"screen","璇玑屏宝石数","璇玑屏存在时发射的额外宝石数量，默认 6。",6);
    var loop=Repeat(screen,requested,Missile(screen,154,load),"依次发射璇玑屏宝石");
    screen.Chain(load,End(screen,ScreenSlot),loop);
    Bind(pkg,"burst",root,127,720);
  }
}
