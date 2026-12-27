namespace Rotation;

sealed partial class AtomicActors {
  void Bolt(SkillCanvas root,HitData h){
    var g=root.Cue("arc","宿灵球 · 依次弹射",0,false,"arcs","弹射");
    root.Resource(EchoSource,10);root.Resource(EchoSeal,3);
    var each=Iterate(g,Members(g,"enemies"),"逐个锁定敌人");
    var begin=If(g,HasAsc(g,1),"夜翳的通感",Steps(g,HaltStatus(g,EchoSource,900),g.Set(EchoSource,10)));
    Seq(g,each,begin,"逐个锁定，再开启夜魂值获取窗口");
    var ordinal=g.N("add","第几次命中");g.Wire(each,ordinal,"a","index");g.Data(g.Const(1),ordinal,"b");
    var max=g.Choose(ConsAt(g,1),g.Const(5),g.Const(3),"命中上限");
    var travel=Param(g,"travel","每次飞行帧数","每经过一个目标增加一段飞行时间。",10);
    var flight=g.Op("multiply",travel,ordinal,"累计飞行帧数");
    var hit=ActionHit(g,"宿灵球",h with{Center="current",Travel=false},"skill","弹射伤害",flightFrames:flight);
    var fired=g.N("skillCounterRead","本轮已产球",n=>{n.Text="cast";n.Key="本轮施放";});
    var save=g.N("skillCounterWrite","记为已产球",n=>{n.Text="cast";n.Key="本轮施放";n.Value=1;});
    var energy=g.Cmd("skillParticle","生成三枚雷元素微粒","宿灵球",3,configure:n=>n.Element="electro");
    var first=If(g,g.Op("eq",fired,g.Const(0)),"本轮首次命中",Steps(g,save,energy));
    var seal=If(g,HasAsc(g),"获得灵相之印",Steps(g,HaltStatus(g,EchoSeal,900),g.Set(EchoSeal,3)));
    var mark=If(g,AllTrue(g,HasAsc(g,1),ConsAt(g,1)),"一命 · 标记敌人",MarkFor(g,EchoMark,720));
    g.Respond(hit,"contact",ChainParts(g,first,seal,mark));
    g.Wire(each,If(g,g.Op("le",ordinal,max),"目标在弹射上限内",hit),"in","each");
  }

  void Daruma(SkillCanvas root){
    const string slot="不倒貉貉",healKey="不倒貉貉 · 治疗量",bonusKey="不倒貉貉 · 治疗加成",powerKey="不倒貉貉 · 附加伤害";
    FlagInputs(root,DanceCare,RollSleep,RollArea);
    foreach(string key in new[]{healKey,bonusKey,powerKey})root.Resource(key,10000000).Real=true;
    var g=root.Cue("daruma","不倒貉貉 · 攻击与治疗",0,false,"pets","不倒貉貉");
    var store=g.N("skillCaptureStats","爆发时留存面板");
    var save=Slot(g,slot,g.N("skillStorePanel","保存面板"));
    var load=Slot(g,slot,g.N("skillLoadPanel","本次爆发的面板"));
    BlueprintNode Heal(int row){
      var amount=g.Op("multiply",Ratio(g,2,row,"治疗倍率"),g.Query("atk"),"攻击力转化");
      return g.Op("add",amount,Ratio(g,2,row+1,"基础治疗量"));
    }
    var once=g.Cmd("skillHealScaled","队伍全体回复","呜呼流·影貉缭乱",value:Heal(1),configure:n=>n.Who="team");
    var c6=Is(g,RollSleep);
    var mastery=g.Query("em");
    var additional=g.Op("min",Scale(g,mastery,3),g.Const(6000),"六命治疗上限");
    var amount=g.Op("add",Heal(3),g.Choose(c6,additional,g.Const(0),"六命治疗"));
    var capture=g.Write(healKey,amount);
    var trigger=Healing(g,slot,g.Get(healKey),"active",g.Get(bonusKey));
    var c1=Is(g,DanceCare);
    var hp=new AtomicEffects(g).ActiveStat("hpRatio","场上角色剩余生命比例");
    var low=g.Op("le",hp,g.Const(.7),"当前生命值不超过 70%");
    var radius=g.Choose(Is(g,RollArea),g.Const(3.5),g.Const(1),"固有天赋扩大范围");
    var ratio=g.Op("min",Scale(g,mastery,.002),g.Const(4),"六命倍率上限");
    var bonus=g.Choose(c6,g.Op("multiply",g.Query("atk"),ratio),g.Const(0),"六命伤害提升");
    var host=Slot(g,"不倒貉貉 · 位置",g.N("skillHost","施放位置前方 1.5 米",n=>{n.SpawnY=1.5;n.Text="replace";n.Duration=720;}));
    var allies=WithinRange(g,"active","治疗范围内的场上角色",10,"object");
    allies.Overlap=true;
    var count=g.N("summarize","领域内的场上角色数",n=>n.Text="count");
    g.Wire(allies,count,"objects","objects");
    var need=AllTrue(g,g.Op("gt",count,g.Const(0)),g.Op("or",c1,low));
    var enemies=EnemiesIn(g,"离不倒貉貉最近的敌人",10,"object",1);
    enemies.Status="distance";enemies.Overlap=true;
    var choose=Iterate(g,enemies,"锁定最近的目标");
    var hit=ActionHit(g,slot,Spell(2,0,"anemo",1,0,0,kind:"none",center:"current",icd:"burst"),"burst",slot,stored:load,radius:radius,flat:g.Get(powerKey));
    g.Wire(choose,hit,"in","each");
    var attack=If(g,g.Op("or",c1,g.Op("not",need)),"一命或无需治疗时攻击",choose);
    var heal=If(g,need,"一命或需要治疗",trigger);
    var work=Steps(g,load,Seq(g,attack,heal,"分别判定攻击与治疗"));
    var cycle=Slot(g,slot,PulseTask(g,"不倒貉貉 · 周期检查",125,90,6,work));
    cycle.KeepOrder=true;
    g.Wire(store,save,"stored","stored");g.Wire(host,cycle,"host","ref");
    var open=g.Timer(20,"待初始冲击后启动",Steps(g,cycle,save),"independentCharacter");
    g.Chain(host,once,capture,g.Write(bonusKey,Given(g)),g.Write(powerKey,bonus),store,open);
  }
}
