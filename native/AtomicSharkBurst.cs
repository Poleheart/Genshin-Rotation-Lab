namespace Rotation;

sealed partial class AtomicActors {
  static void SharkTalents(J pkg){
    TraitSwitch(pkg,"a1",SharkA1,SharkA1);
    TraitSwitch(pkg,"c1","悠闲的「梅兹特利」…",SharkC1);
    TraitSwitch(pkg,"c2","全力以赴玛拉妮！",SharkC2);
    TraitSwitch(pkg,"c6","「流泉之众」的精神",SharkC6);
    foreach(int level in new[]{3,5}){ActorLayout.AddCons(pkg,level);Plus(pkg,level,level==3?"skill":"burst");}
    var c=new SkillCanvas("鲨鲨主食是豚豚。");
    c.Resource(SharkC4,1);
    c.Chain(c.Entry("四命解锁","init"),c.Set(SharkC4,1),
      c.Cmd("skillAttackMod","爆瀑飞弹伤害提高 75%","爆瀑飞弹",.75,configure:n=>{n.HitTag="burst";n.Stat="dmg%";n.Duration=0;}));
    AddTalent(pkg,"c4",c);
    var g=new SkillCanvas("纳塔最好的向导");
    g.Resource(Storm,3);
    var inc=g.Op("min",g.Const(3),g.Op("add",g.Get(Storm),g.Const(1)),"逐浪心得最多三层");
    var expire=g.Timer(1200,"20 秒后清空逐浪心得",g.Set(Storm,0),"owner",Storm);
    g.Chain(Watch(g,"nightsoulBurst","队伍触发夜魂迸发"),g.Write(Storm,inc),expire);
    AddTalent(pkg,"a4",g);
  }
  void SharkBurst(J pkg){
    const string use="爆瀑飞弹 · 消耗的逐浪心得";
    var root=new SkillCanvas(Title(2));
    root.Resource(Storm,3);root.Resource(use,3,0,false,true);
    var m=root.Motion(108,new(){["attack"]=167,["skill"]=166,["dash"]=167,["jump"]=167,["walk"]=167,["swap"]=108});
    m.Timing.EnergyDelay=11;
    root.Chain(root.Entry("施放时消耗逐浪心得","begin"),root.Write(use,root.Get(Storm)),root.Set(Storm,0));
    var g=root.Cue("blast","发射爆瀑飞弹",108,true,"blast","元素爆发");
    var panel=Part(g,"skillCaptureStats","爆瀑飞弹发射时的面板");
    var rate=g.Op("add",TalentBy(g,2,0,"爆瀑飞弹倍率"),Scale(g,g.Get(use),.15,"每层提高生命值上限的 15%"),"爆瀑飞弹总倍率");
    var dmg=g.Op("multiply",rate,g.Query("hp"),"按命中时的生命值上限计算");
    var h=Spell(2,0,"hydro",5,0,0,center:"primary",kind:"none") with{Rate=[],Nightsoul=true};
    var hit=ActionHit(g,"爆瀑飞弹",h,"burst","爆瀑飞弹",stored:panel,flat:dmg);
    var flight=g.Timer(70,"飞弹到达目标",hit,"independent");
    g.Data(Param(g,"travel","飞行帧数","爆瀑飞弹发射至命中的时间。",70),flight,"delay");
    g.Wire(panel,flight);
    Bind(pkg,"burst",root,180,900);
  }
}
