namespace Rotation;

sealed partial class AtomicActors {
  const string BSwift="黠巧欢愉的祈颂",BRecover="祝颂 · 每层恢复元素能量",BExtra="西风之眷 · 延长三秒",BSix="愿一切欢睦陪伴你";
  static void BenisonEvents(SkillCanvas root){
    const string countIcd="祝颂 · 普攻计数间隔",frozenIcd="冻结 · 祝颂间隔";
    // Breaking an existing shield and earning a charge while already
    // unprotected start different delays, but share one pending restoration.
    var renew=root.Group("renew","消耗一层祝颂重新唤出护盾");
    var valid=renew.Op("and",InTime(renew,Favor),Is(renew,Benison),"尚有祝颂");
    var second=renew.Test(Is(renew,BReady),"二命 · 重新唤出护盾");
    renew.Chain(renew.Set(BLock,0),renew.Test(valid),renew.Add(Benison,-1),renew.Invoke("grant"),second);
    var api=new AtomicEffects(renew);
    var bonus=api.Timed(second,BReady,720,ModSignature.Shield,"",api.Percent(25,"护盾强效"),Is(renew,BLive));
    bonus.Hitlag=false;
    BlueprintNode Repair(SkillCanvas g,int delay){
      var spare=g.Op("and",Is(g,Benison),g.Op("gt",g.Query("status",Favor),g.Const(delay)),"剩余时间足够");
      var ready=g.Op("not",g.Op("or",Is(g,BLive),Is(g,BLock)),null,"无盾且尚未安排重建");
      return If(g,g.Op("and",ready,spare),"祝颂恢复圣眷护盾",Steps(g,g.Set(BLock,1),
        g.Timer(delay,"等待重建",g.Invoke("renew"),"recast")));
    }
    var broken=Watch(root,"shieldBreak","护盾破碎或结束");
    root.Chain(broken,root.Test(OwnSource(root,broken)),root.Test(root.N("eventKey",Sacred,n=>n.Key=Sacred)),
      root.Set(BLive,0),Repair(root,26));

    foreach(int n in new[]{1,2}){
      var g=root.Group("earn"+n,"获得 "+n+" 层祝颂");
      var add=g.Op("min",g.Const(n),g.Get(BQuota),"本轮还能获得的层数");
      var give=If(g,Is(g,BRecover),"一命 · 逐层恢复元素能量",g.Cmd("skillEnergy","每层恢复 2.5 点",BRecover,value:Scale(g,add,2.5)));
      var store=Steps(g,g.Change(Benison,add),g.Change(BQuota,g.Op("negate",add)),Repair(g,31));
      Seq(g,give,store);
    }
    var front=Watch(root,"beforeHit","前台角色每四次普通攻击命中");
    root.Chain(front,root.Test(InTime(root,Favor)),root.Test(TypeIs(root,"normal")),
      root.Test(Property(root,front,"isActive","source")),root.Test(Is(root,BQuota)),
      root.Test(root.Op("not",Has(root,countIcd)),"多目标同次只计一次"),HaltStatus(root,countIcd,3),root.Add(BCount,1),
      root.Test(root.Op("ge",root.Get(BCount),root.Const(4))),root.Set(BCount,0),root.Invoke("earn1"));
    var frozen=Watch(root,"reaction","队伍触发冻结");
    root.Chain(frozen,root.Test(Is(root,BFreeze)),root.Test(InTime(root,Favor)),root.Test(root.N("eventKey","冻结",n=>n.Key="frozen")),
      root.Test(root.Op("not",Has(root,frozenIcd)),"每八秒触发一次"),HaltStatus(root,frozenIcd,480),root.Invoke("earn2"));
  }
  static void SacredTalents(J pkg){
    foreach(var (slot,flag) in new[]{("a1",BFreeze),("a4",BSwift),("c1",BRecover),("c2",BReady),("c4",BExtra)})
      TraitSwitch(pkg,slot,flag,flag);
    var g=new SkillCanvas(BSix);
    const string locked="复苏 · 剩余半程";
    g.Resource(locked,2);g.Resource(BSix,1);
    g.Chain(g.Entry("解锁额外攻速","init"),g.Set(BSix,1));
    var ev=Watch(g,"fallen","队伍角色倒下");
    var restore=g.Cmd("skillRevive","复苏并恢复全部生命值",value:Property(g,ev,"maxHP"),configure:n=>n.Who="active");
    g.Chain(ev,g.Test(Property(g,ev,"isActive")),g.Test(InTime(g,Favor)),g.Test(g.Op("not",Is(g,locked)),"复苏冷却结束"),
      g.Test(g.Op("eq",Property(g,ev,"currentHP"),g.Const(0)),"尚未被其他效果复苏"),
      g.Set(locked,2),PulseTask(g,"十五分钟后复苏冷却结束",27000,27000,2,g.Add(locked,-1)),restore);
    AddTalent(pkg,"c6",g);
  }
}
