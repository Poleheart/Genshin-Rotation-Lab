namespace Rotation;

sealed partial class AtomicActors {
  static void PersParticles(SkillCanvas g,BlueprintNode hit,string key){
    var count=g.Choose(Has(g,PersHunt),g.Const(1),g.Const(2),"潜猎期间产生一枚");
    var give=g.Cmd("skillParticle","产生冰元素微粒",key,value:count,configure:n=>n.Element="cryo");
    FirstResponse(g,hit,Steps(g,g.Test(g.Op("not",Has(g,key)),"微粒间隔已过"),HaltStatus(g,key,18),give));
  }
  void Pressure(SkillCanvas root,CastData p){
    var focus=root.Group("boost","碎冰加压 · 本次命中");
    BlueprintNode Stat(string key,string label,double v)=>focus.Cmd("skillHitStat",label,fallback:v,configure:n=>n.Stat=key);
    var profile=If(focus,Is(focus,PersC1),"一命 · 暴击率",Stat("cr",PersC1,.15));
    Seq(focus,profile,If(focus,Has(focus,PersBonus),"碎冰后五秒",Stat("dmg%",PersA4,.4)));
    var rounds=new List<BlueprintNode>();
    for(int i=0;i<=4;i++){
      var key="pressure"+i;
      var g=root.Group(key,"碎冰加压 · 第 "+i+" 阶");
      var shots=new List<BlueprintNode>();
      void Add(bool ice){
        var name=ice?"冰元素伤害":"物理伤害";
        var h=p.Hits[0] with{Element=ice?"cryo":"physical",ICD=ice?"pair":"none",Delay=i==4?37:42,
          Poise=i is 0 or 4?150:70,Factor=ice||i==4?.01:0,Halt=ice?6:i==4?5.4:0};
        if(i==4)h=h with{Shape="box",X=.5,Y=.5,Width=3,Length=7};
        var hit=ActionHit(g,"碎冰加压 · "+i+" 阶"+name,h,"skill","碎冰加压",rate:TalentBy(g,1,(ice?1:4)+i,name+"倍率"),keepCallbacks:true);
        g.Respond(hit,"before",g.Invoke("boost"));
        if(i==4)PersParticles(g,hit,"四阶碎冰加压 · 产球间隔");
        shots.Add(hit);
      }
      if(i<4)Add(true);if(i>0)Add(false);g.Chain([..shots]);
      rounds.Add(If(root,Same(root,PersPower,i),"第 "+i+" 阶",root.Invoke(key)));
    }
    var cd=If(root,AllTrue(root,Is(root,PersA1),root.Op("lt",root.Get(PersPower),root.Const(4))),PersA1,
      root.Cmd("skillReduce","减少一秒冷却","skill",60));
    var energy=root.Choose(Same(root,PersPower,4),root.Const(3),root.Const(2),"四阶额外恢复一点");
    var restore=If(root,Is(root,PersC2),PersC2,root.Cmd("skillEnergy",PersC2,PersC2,value:energy));
    var clear=Steps(root,Status(root,Pers,0),root.Set(PersStacks,0));
    var entry=root.Entry("普通攻击与元素战技共用碎冰加压","change",variable:PersFire);
    root.Chain(entry,root.Write(PersPower,root.Get(PersStacks)),ChainParts(root,ChainParts(root,[..rounds]),cd,restore,clear));
  }
  void PersSkill(SkillCanvas root,BlueprintNode m,CastData p){
    PressureTiming(root,m,p.Length,p.Queue,p.Frames,false);
    PersReactions(root);Pressure(root,p);
    root.Observe("压力阶级",root.Choose(Has(root,Pers),root.Get(PersStacks),root.Const(0)));
    var g=root.Cue("lift","浮冰增压 · 起手",0,false,"start",Title(1));
    var hit=ActionHit(g,"浮冰增压 · 上挑",p.Hits[0],"skill","上挑",keepCallbacks:true);
    PersParticles(g,hit,"上挑 · 产球间隔");
    var aligned=ActionHit(g,"灵息之刺",p.Hits[1],"skill","灵息之刺");
    var thorn=Steps(g,g.Test(g.Op("not",Has(g,PersThorn)),"每九秒一次"),HaltStatus(g,PersThorn,540),aligned);
    var start=Steps(g,g.Set(PersStacks,0),HaltStatus(g,Pers,600),hit,thorn);
    If(g,Has(g,Pers),"佩伊刻计持续中",g.Add(PersFire,1),start);
  }
  void PersBurst(SkillCanvas root,CastData p){
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,PersHunt));
    root.Wire(root.Entry("退场时结束潜猎","swap"),Status(root,PersHunt,0));
    var g=root.Cue("hunt","开始潜猎",0,false,"hits",Title(2));
    g.Chain(HaltStatus(g,PersHunt,600),g.Cmd("skillResetCD","重置浮冰增压冷却","skill"),ActionHit(g,Title(2),p.Hits[0],"burst","猎影潜袭"));
  }
}
