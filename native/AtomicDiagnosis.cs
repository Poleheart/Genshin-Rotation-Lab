namespace Rotation;

sealed partial class AtomicActors {
  const string WardRequest="无郤气护盾 · 生成请求",WardLive="无郤气护盾 · 存在",Ward="无郤气护盾",
    WardBuff="木运之岁",WardC4="四命 · 法古观冥",WardC6="六命 · 真邪合离";
  static BlueprintNode WardOnContact(SkillCanvas g,BlueprintNode hit){
    var trigger=g.Op("and",Is(g,WardC6),FirstContact(g,hit),"六命且首次命中");
    return If(g,trigger,"生成无郤气护盾",g.Add(WardRequest,1));
  }
  void Diagnosis(J pkg){
    TraitSwitch(pkg,"a4",WardBuff,WardBuff);
    TraitSwitch(pkg,"c4","法古观冥",WardC4);
    TraitSwitch(pkg,"c6","真邪合离",WardC6);
    foreach(var level in new[]{3,5}){ActorLayout.AddCons(pkg,level);Plus(pkg,level,level==3?"burst":"skill");}
    Gossamer(pkg);
    var root=new SkillCanvas(Title(1));
    root.Resource(WardRequest,999999);root.Resource(WardC6,1);
    var motion=root.Motion(28,new(){["charge"]=48,["skill"]=40,["burst"]=30,["dash"]=29,["jump"]=29,["walk"]=47,["swap"]=28});
    motion.Timing.CooldownDelay=23;
    root.Data(root.Choose(ConsAt(root,1),root.Const(2),root.Const(1),"一命增加一次使用次数"),motion,"initialCharges");
    var g=root.Cue("spirit","游丝徵灵 · 发出与折返",0,false,"attacks","元素战技 · 发射");
    var saved=Part(g,"skillCaptureStats","起手时留存面板");
    var sprite=Spell(1,0,"dendro",.6,13,0,icd:"skill",center:"primary",kind:"none");
    var first=ActionHit(g,"游丝徵灵 · 第一击",sprite,"skill","游丝徵灵",stored:saved);
    g.Wire(saved,first);
    DrawParticles(g,first,"dendro",3,.5,0,false);
    BlueprintNode Returning(BlueprintNode wait=null){
      var heal=Healing(g,"游丝徵灵 · 返回",HealthValue(g,1,1,"返回时的全队治疗量"),"team");
      var timer=g.Timer(51,"最后一击后返回",heal,"independent");
      if(wait!=null)g.Data(g.Op("add",wait,g.Const(51),"下次命中后再等待 51 帧"),timer,"delay");
      return timer;
    }
    BlueprintNode Next(int index){
      var prev=g.N("snapshotSet","记录刚命中的敌人");
      g.Wire(Members(g,"current"),prev,"input","objects");
      var targets=EnemiesIn(g,"当前目标十米内的敌人",10,"current");
      targets.Overlap=true;
      var same=g.N("containsObject","仍是刚命中的敌人");
      g.Wire(prev,same,"objects","objects");
      g.Wire(g.N("eventData","新选中的目标",n=>n.Text="current"),same,"object","value");
      var wait=g.Choose(same,g.Const(48),g.Const(54),"改换目标多飞行六帧");
      var hit=ActionHit(g,"游丝徵灵 · 第 "+index+" 击",sprite with{Center="current",Delay=0},"skill","游丝徵灵",
        stored:saved,flightFrames:wait);
      if(index==2)g.Respond(hit,"contact",Next(3));
      var work=index==3?Steps(g,Returning(wait),hit):hit;
      return Steps(g,prev,RandomPick(g,targets,"随机选取下一个目标",work,Returning()));
    }
    g.Respond(first,"contact",Next(2));
    g.Respond(first,"contact",WardOnContact(g,first));
    Bind(pkg,"skill",root,49,600);
    Holistic(pkg);
  }
  void Gossamer(J pkg){
    var g=new SkillCanvas("动静精明");
    const string cd="游丝徵灵 · 切 · 触发间隔";
    g.Resource(WardRequest,999999);g.Resource(WardC6,1);
    var ev=Watch(g,"damage","角色造成伤害");
    var splice=Spell(1,0,"dendro",.6,13,0,icd:"pair",kind:"none",center:"target") with{
      IcdTag="ElementalArt",IcdGroup="BaizhuC2"
    };
    var hit=ActionHit(g,"游丝徵灵 · 切",splice,"skill","游丝徵灵",rate:g.Const(2.5,"攻击力倍率"));
    var recovery=Scale(g,HealthValue(g,1,1,"战技治疗量"),.2,"战技治疗量的 20%");
    var heal=Healing(g,"游丝徵灵 · 切",recovery,"active");
    g.Chain(ev,g.Test(Property(g,ev,"isActive","source"),"伤害来源在场上"),g.Test(g.Op("not",Has(g,cd)),"触发就绪"),
      Status(g,cd,300),hit,g.Timer(51,"返回时治疗当前角色",heal,"independent"));
    g.Respond(hit,"contact",WardOnContact(g,hit));
    AddTalent(pkg,"c2",g);
  }
}
