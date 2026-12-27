namespace Rotation;

sealed partial class AtomicActors {
  void SwanTraits(J pkg){
    TalentFlags(pkg,("c1",SwanOne),("a4",SwanAsc));
    var g=new SkillCanvas("星耀祝礼 · 银晓之舞");
    SwanInputs(g);
    g.Wire(g.Entry("启用两种星烁反应","init"),StarBlessing(g,true));
    var step=g.Group("plume","独舞倒影 · 拂羽与旋翼");
    BlueprintNode Perform(bool wing){
      string name=wing?"旋翼":"拂羽";
      var h=Spell(1,wing?1:0,"cryo",4,0,0,center:"primary",kind:"none") with{Y=wing?1:0};
      var hit=ActionHit(step,"独舞倒影 · "+name,h,"skill",name,rate:TalentBy(step,1,wing?1:0,name+"倍率"));
      BlueprintNode Extra(bool swirl)=>SwanGlimmer(step,name,swirl,4,TalentBy(step,1,(wing?4:2)+(swirl?1:0),"强化倍率"),"primary",wing?1:0);
      var eligible=AllTrue(step,Has(step,DuetActive),step.Op("gt",step.Query("radiance"),step.Const(0)));
      var more=If(step,eligible,"共舞结束且处于辉映",If(step,DreamStar(step),"辉映类型",Extra(true),Extra(false)));
      return Steps(step,hit,step.Set(SwanStored,wing?0:1),step.Set(SwanStep,wing?0:1),more);
    }
    If(step,Has(step,Reflection),"独舞倒影仍在场",
      If(step,Is(step,SwanStep),"交替舞步",Perform(true),Perform(false)),End(step,Reflection));
    var cycle=Slot(g,Reflection,PulseTask(g,"独舞倒影 · 交替攻击",134,109,36000,g.Invoke("plume")));
    g.Data(g.Get(SwanRate),cycle,"first");
    g.Data(g.Choose(Is(g,SwanStep),g.Const(125),g.Const(109),"按本次舞步选取下次攻击间隔"),cycle,"interval");
    g.Wire(g.Entry("重新安排倒影出手","change",variable:SwanRecast),cycle);
    g.Observe("独舞倒影剩余帧",g.Query("status",Reflection,"独舞倒影剩余帧"));
    g.Observe("破晓终奏可接续帧",g.Choose(Has(g,Reflection),g.Query("status",Duet,"破晓终奏剩余帧"),g.Const(0)));
    g.Observe(SwanSelf,SwanLayers(g,false));g.Observe(SwanOther,SwanLayers(g,true));
    AddTalent(pkg,"innate",g);
    SwanTransfer(pkg);SwanRadiance(pkg);SwanBonus(pkg);
  }
  static BlueprintNode SwanLayers(SkillCanvas g,bool ally)=>g.Choose(Has(g,Reflection),g.Get(ally?SwanOther:SwanSelf),g.Const(0),"在场时的华彩层数");
  static BlueprintNode SwanModifier(SkillCanvas g,bool ally,string kind){
    var stacks=SwanLayers(g,ally);
    string name=ally?SwanOther:SwanSelf;
    var mod=kind=="attack"?GiveStat(g,name+" · 攻击力","atk%",Scale(g,stacks,.07)):
      g.Cmd(kind=="bonus"?"skillReact":"skillElevation",name,name,
        value:kind=="bonus"?Scale(g,stacks,.15):g.Choose(g.Op("gt",stacks,g.Const(0)),g.Const(ally?.25:.45),g.Const(0)),
        configure:n=>n.HitTag="stellar");
    if(ally)Target(g,mod,"others");
    return mod;
  }
  static void SwanTransfer(J pkg){
    var g=new SkillCanvas("获选者的春祭 · 华彩");
    SwanInputs(g);
    g.Chain(g.Entry("每层华彩提高星烁伤害","init"),SwanModifier(g,false,"bonus"),SwanModifier(g,true,"bonus"));
    var cap=g.Choose(Is(g,SwanOne),g.Const(6),g.Const(4),"初始层数与上限");
    var full=g.Op("ge",g.Get(SwanOther),cap);
    var move=g.Choose(Is(g,SwanOne),g.Const(2),g.Const(1),"每次转移层数");
    var own=g.Choose(Is(g,SwanSix),g.Get(SwanSelf),g.Op("subtract",g.Get(SwanSelf),move),"六命不清除自身华彩");
    var transfer=Steps(g,g.Write(SwanSelf,own),g.Change(SwanOther,move));
    var off=If(g,g.Op("not",HasFront(g)),"处于后台",transfer);
    var stop=g.Op("or",full,g.Op("not",Has(g,Reflection)));
    var clock=Slot(g,SwanSelf,PulseTask(g,"华彩转移 · 每四次检查共 237 帧",59,59,36000,If(g,stop,"转移完毕或倒影退场",End(g,SwanSelf),off),true));
    clock.Table=[59,60,59];
    g.Chain(g.Entry("重新召唤独舞倒影","change",variable:SwanNew),g.Write(SwanSelf,cap),g.Set(SwanOther,0),clock);
    AddTalent(pkg,"a1",g);
  }
  static void SwanRadiance(J pkg){
    var g=new SkillCanvas("辉映 · 华彩强化与降低抗性");SwanInputs(g);
    g.Chain(g.Entry("华彩提高攻击力","init"),SwanModifier(g,false,"attack"),SwanModifier(g,true,"attack"));
    var group=g.Group("field","独舞倒影 · 降低附近敌人的抗性");
    var near=EnemiesIn(group,"十米内的敌人",10);near.Overlap=true;
    BlueprintNode Lower(string element){
      var name="辉映 · "+ActorOps.AuraName(element)+"抗性降低";
      var cmd=group.Cmd("skillResist",name,name,-.2,configure:n=>{n.Element=element;n.Duration=120;n.Hitlag=true;});
      group.Wire(near,cmd,"objects","objects");return cmd;
    }
    var shred=Steps(group,Lower("cryo"),If(group,DreamStar(group),"星扩散或星超导",Lower("anemo"),Lower("electro")));
    group.Wire(group.Test(group.Op("gt",group.Query("radiance"),group.Const(0)),"处于辉映状态"),shred);
    const string field="辉映 · 减抗计时";
    var clock=Slot(g,field,PulseTask(g,"每秒重新检查附近敌人",60,60,36000,
      If(g,Has(g,Reflection),"倒影仍在场",g.Invoke("field"),End(g,field)),true));
    g.Chain(g.Entry("倒影登场或刷新","change",variable:SwanRefresh),g.Test(HasAsc(g,1),"已解锁获选者的春祭"),clock,g.Invoke("field"));
    AddTalent(pkg,"c2",g);
  }
  void SwanBonus(J pkg){
    var four=new SkillCanvas("四命 · 共享雪鹄之梦与协同攻击");
    four.Resource(SwanShare,1);
    four.Wire(four.Entry("与队友共享雪鹄之梦","init"),four.Set(SwanShare,1));
    var hit=Watch(four,"damage","队伍造成星烁反应伤害");
    var ready=AllTrue(four,Property(four,hit,"isEnemy"),TypeIs(four,"stellar"),four.Op("not",Has(four,SwanFour)));
    BlueprintNode Assist(bool swirl)=>SwanGlimmer(four,"四命协同攻击",swirl,3,four.Const(swirl?.99:.66),"target",help:true,halt:true);
    four.Chain(hit,four.Test(ready,"协同攻击已就绪"),HaltStatus(four,SwanFour,210),
      If(four,DreamStar(four),"按辉映状态发动",Assist(true),Assist(false)));
    AddTalent(pkg,"c4",four);
    var six=new SkillCanvas("六命 · 保留华彩并擢升星烁反应伤害");
    SwanInputs(six);
    six.Chain(six.Entry("保留自身层数","init"),six.Set(SwanSix,1),SwanModifier(six,false,"raise"),SwanModifier(six,true,"raise"));
    AddTalent(pkg,"c6",six);
  }
}
