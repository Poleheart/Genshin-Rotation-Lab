namespace Rotation;

sealed partial class AtomicActors {
  const string PassionFast="热情复燃",PassionSteady="无畏的热血",PassionBoost="冒险憧憬",PassionNext="热情不灭",
    PassionFire="烈火与勇气",PassionCare="鼓舞领域 · 治疗加成";
  static void PassionTraits(J pkg){
    pkg["actor"]["particleDelay"]=80;
    TalentFlags(pkg,("a1",PassionFast),("a4",PassionSteady),("c1",PassionBoost),("c4",PassionNext),("c6",PassionFire));
    var low=new AtomicEffects("踏破绝境",true);
    low.Define(ModSignature.Panel,"er",low.Percent(30,"元素充能效率提升"),
      low.Op("lt",low.Actor("hpRatio"),low.Percent(70-1e-8,"生命值门槛"),"生命低于七成"));
    ActorLayout.AddCons(pkg,2);ActorLayout.Definition(pkg,"c2")["name"]="踏破绝境";BindSource(pkg,"c2",low.Graph());
  }
  static BlueprintNode PassionLevel(SkillCanvas g){
    var hold=Param(g,"hold","蓄力等级","0 点按、1 一段蓄力、2 二段蓄力。");
    var four=g.Op("and",Is(g,PassionNext),g.Op("eq",Param(g,"hold_c4","四命追加斩击","四命后设 1 时使用一段蓄力并追加一击。"),g.Const(1)));
    var two=g.Op("eq",hold,g.Const(2));
    var field=g.Op("and",Is(g,PassionSteady),Has(g,InspirationStatus),"鼓舞领域内二段蓄力免击飞");
    var actor=new AtomicEffects(g);
    var resist=g.Op("lt",actor.Actor("poiseFactor"),g.Const(1),"已获得抗打断能力");
    var stable=g.Op("or",field,g.Op("or",actor.Actor("shielded"),resist),"二段蓄力免击飞");
    var stage=g.Choose(two,g.Choose(stable,g.Const(5),g.Const(4)),g.Choose(g.Op("eq",hold,g.Const(1)),g.Const(2),g.Const(1)));
    return g.Choose(four,g.Const(3),stage,"点按、一段、追加、二段、二段免击飞");
  }
  void PassionSkill(SkillCanvas root,BlueprintNode motion,CastData p){
    FlagInputs(root,PassionFast,PassionSteady,PassionNext);
    var level=PassionLevel(root);
    void T(string port,params double[] times){
      if(port.StartsWith("after_"))motion.Timing.Cancel.TryAdd(port[6..],(int)times[0]);
      root.Data(ByTier(root,level,"动作衔接",times),motion,port);
    }
    T("length",42,98,107,343,175);T("queue",22,65,95,231,171);T("after_skill",42,98,107,339,175);
    T("after_burst",42,97,107,339,175);T("after_dash",22,65,95,231,171);
    T("after_jump",23,66,95,340,174);T("after_swap",41,96,106,337,175);
    T("cooldownDelay",14,43,43,110,110);
    var basic=ByTier(root,level,"基础冷却",300,450,450,600,600);
    var reduced=root.Op("multiply",basic,root.Choose(Is(root,PassionFast),root.Const(.8),root.Const(1)));
    var inside=root.Op("and",Is(root,PassionSteady),Has(root,InspirationStatus),"处于鼓舞领域");
    root.Data(root.Choose(inside,Scale(root,reduced,.5),reduced),motion,"cooldown");
    var g=root.Cue("passion","热情过载 · 点按与蓄力",0,false,"passion","热情过载");
    var tap=ActionHit(g,"热情过载 · 点按",p.Hits[0],"skill","点按");
    DrawParticles(g,tap,"pyro",2,.25,18);
    var stage=PassionLevel(g);
    BlueprintNode Held(bool two){
      BlueprintNode Launch(int idx,int at,string name,bool world=false,bool explosion=false){
        var h=Spell(1,idx,"pyro",explosion?3.5:idx%2==0?2.5:3,world?at:0,0,snapshot:world?at:0,kind:explosion?"none":"slash") with{
          Y=explosion?1:world?-1:idx%2==0?.5:0,Shape=idx%2==0?"circle":"box",Length=world?4:3,
          Factor=.01,Halt=explosion?0:world?7.2:5.4,Defense=true};
        var hit=ActionHit(g,name,h,"skill",name,coefficient:world&&!explosion?g.Const(1.35):null);
        FirstResponse(g,hit,g.Cmd("skillParticle","蓄力产生三枚火微粒","热情过载 · 蓄力产球",3,configure:n=>{n.Element="pyro";n.ICD=90;n.Hitlag=true;}));
        return world?hit:g.Timer(at,"第 "+at+" 帧蓄力斩击",hit,"independentCharacter");
      }
      var first=Launch(two?2:0,two?112:45,"蓄力 · 第一击");
      var next=Launch(two?3:1,two?121:57,"蓄力 · 第二击");
      var end=two?Launch(4,166,"二段 · 爆炸",true,true):
        If(g,g.Op("eq",stage,g.Const(3)),"四命追加",Launch(1,94,"热情不灭",true));
      if(!two)return Steps(g,first,next,end);
      // Select the immunity branch when the animation starts. The explosion
      // keeps the original attack center, even on a miss or a turn away.
      var cm=Param(g,"knockback_cm","自击飞水平距离（厘米）","试验距离，默认 0。只在二段蓄力且未免疫击飞时生效，最多 1000 厘米。");
      var meters=Scale(g,g.Op("min",cm,g.Const(1000)),.01,"击飞距离（米）");
      var push=g.N("skillMove","二段爆炸时后退，不计主动移动里程");Target(g,push,"active");
      var front=new AtomicEffects(g);
      foreach(string axis in new[]{"x","y"}){
        var origin=front.ActiveStat(axis,SharedNodes.Properties[axis]);
        var unit=front.ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]);
        g.Data(g.Op("subtract",origin,g.Op("multiply",meters,unit),"击飞落点 "+axis),push,axis);
      }
      var after=g.Timer(166,"二段爆炸时更新位置",If(g,HasFront(g),"仍在场上",push),"independent");
      var launch=AllTrue(g,g.Op("eq",stage,g.Const(4)),g.Op("gt",cm,g.Const(0)));
      return Steps(g,first,next,end,If(g,launch,"仅未免疫的二段蓄力自击飞",after));
    }
    If(g,g.Op("ge",stage,g.Const(4)),"二段蓄力",Held(true),If(g,g.Op("ge",stage,g.Const(2)),"一段蓄力",Held(false),tap));
  }
}
