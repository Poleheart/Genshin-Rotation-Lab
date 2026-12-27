namespace Rotation;

sealed partial class AtomicActors {
  static void MelodyTraits(J pkg){
    TraitSwitch(pkg,"a1","光辉的季节",RingA1);
    var a=new SkillCanvas("安可");
    a.Resource(RingExtend,5);
    var count=a.Op("lt",a.Get(RingExtend),a.Const(5),"至多延长五秒");
    var extend=a.Cmd("skillExtend","旋律之环延长一秒",Ring,configure:n=>n.Duration=60);
    a.Chain(Watch(a,"particle","获得元素微粒或晶球"),a.Test(InTime(a,Ring)),a.Test(count),a.Add(RingExtend,1),extend);
    AddTalent(pkg,"a4",a);

    var c=new SkillCanvas("彩色歌谣");
    var gain=c.Cmd("skillEnergy","恢复一点元素能量","彩色歌谣",1);
    c.Wire(c.Entry("角色初始化","init"),PulseTask(c,"每十秒回能",601,600,36000,gain));
    AddTalent(pkg,"c1",c);
    TraitSwitch(pkg,"c2","元气迸发",RingC2);
    TraitSwitch(pkg,"c4","努力即魔法",RingC4);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"burst");
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");

    var v=new SkillCanvas("将一切美好献给你");
    const string key="复苏冷却剩余半程";
    v.Resource(key,2);
    var fallen=Watch(v,"fallen","队伍中角色倒下");
    var front=Property(v,fallen,"isActive");
    var down=v.Op("eq",Property(v,fallen,"currentHP"),v.Const(0),"尚未被其他效果复苏");
    var restore=v.Cmd("skillRevive","复苏并恢复全部生命值",value:Property(v,fallen,"maxHP"),configure:n=>n.Who="active");
    var recover=PulseTask(v,"十五分钟后结束冷却",27000,27000,2,v.Add(key,-1));
    var ready=v.Op("and",v.Op("not",v.N("skillActive","本人在场")),v.Op("not",Is(v,key)),"本人在后台且复苏就绪");
    v.Chain(fallen,v.Test(ready),v.Test(front,"倒下时位于场上"),v.Test(down),v.Set(key,2),recover,restore);
    AddTalent(pkg,"c6",v);
  }
}
