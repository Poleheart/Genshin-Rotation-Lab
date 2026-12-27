namespace Rotation;

sealed partial class AtomicActors {
  const string FrostCharm="寒病鬼差",FrostHeal="寒病鬼差 · 周期回复量",FrostParticle="寒病鬼差 · 产球冷却",
    FrostRestore="寒病鬼差 · 命中回复量",FrostBonus="寒病鬼差 · 治疗加成",FrostSeal="度厄真符",FrostLink="寒病鬼差 · 协同间隔",
    FrostC1="寒苦回向",FrostC4="天威压众",FrostC6="起死回骸",FrostRefund="寒苦回向 · 额外回能间隔";
  static void HeraldInputs(SkillCanvas g){
    g.Resource(FrostRestore,1000000).Real=true;g.Resource(FrostBonus,100).Real=true;
  }
  static BlueprintNode FrostLight(SkillCanvas g,int field=0){
    var mode=g.Query("radiance");
    return g.Op("and",DreamRevealed(g),g.Op(field==0?"gt":"eq",mode,g.Const(field)),"谕示与星反应领域");
  }
  static void HeraldContact(SkillCanvas g,BlueprintNode launch){
    var heal=Healing(g,"寒病鬼差 · 命中治疗",g.Get(FrostRestore),"team",g.Get(FrostBonus));
    g.Respond(launch,"contact",If(g,Has(g,FrostCharm),"普攻或重击命中时寒病鬼差仍在",heal));
  }
  static void HeraldHits(SkillCanvas g){
    FlagInputs(g,FrostC1);
    var cb=g.Group("heraldContact","寒病鬼差 · 命中回复能量");
    var particle=cb.Cmd("skillParticle","生成两枚冰元素微粒",FrostParticle,2,configure:n=>n.Element="cryo");
    var give=If(cb,AllTrue(cb,DreamRevealed(cb),cb.Op("not",Has(cb,FrostParticle))),"产球冷却结束",Steps(cb,HaltStatus(cb,FrostParticle,360),particle));
    var refund=If(cb,TargetMark(cb,FrostSeal),"命中被度厄真符标记的敌人",cb.Cmd("skillEnergy","每个敌人回复 2 点能量",FrostC1,2));
    var extra=If(cb,AllTrue(cb,FrostLight(cb),cb.Op("not",Has(cb,FrostRefund))),"星反应领域内额外回能",Steps(cb,HaltStatus(cb,FrostRefund,360),cb.Cmd("skillEnergy","额外回复 6 点能量",FrostC1,6)));
    Seq(cb,give,If(cb,Is(cb,FrostC1),"一命 · 寒苦回向",Seq(cb,refund,extra)));
  }
  void HeraldSkill(SkillCanvas root,BlueprintNode motion,CastData p){
    HeraldInputs(root);HeraldHits(root);
    root.Resource(FrostHeal,1000000).Real=true;
    root.Data(root.Choose(DreamRevealed(root),root.Const(900),root.Const(1800),"谕示缩短战技冷却"),motion,"cooldown");
    var start=root.Cue("summon","仙法 · 寒病鬼差",0,false,"heal","寒病鬼差");
    var begin=Status(start,FrostCharm,901);
    var g=root.Group("initial","寒病鬼差 · 施放与快照");
    var delay=start.Timer(32,"早切后也保留初始命中",start.Invoke("initial"),"independent");
    start.Wire(begin,delay);
    BlueprintNode Amount(int row)=>g.Op("add",g.Op("multiply",g.Query("atk"),Ratio(g,1,row,"攻击力倍率")),Ratio(g,1,row+1,"固定回复量"));
    var save=g.Write(FrostHeal,Amount(0));
    BlueprintNode Tick()=>Healing(g,"寒病鬼差 · 持续回复",g.Get(FrostHeal),"active",g.Get(FrostBonus));
    var healClock=Slot(g,FrostHeal,PulseTask(g,"之后每 4.5 秒治疗",270,270,3,Tick()));
    var cast=ActionHit(g,"寒病鬼差 · 初始伤害",p.Hits[0],"skill","初始");
    // Schedule one interval at a time. Pre-enqueuing both phase sequences
    // changes the order when the burst lands on the same frame as the wisp.
    const string step="寒病鬼差 · 环绕段数";
    root.Resource(step,1);
    var panel=g.N("skillCaptureStats","寒病鬼差 · 施放时面板");
    var store=Slot(g,FrostCharm,g.N("skillStorePanel","保存持续攻击面板"));g.Wire(panel,store,"stored","stored");
    var load=Slot(g,FrostCharm,g.N("skillLoadPanel","读取持续攻击面板"));
    var shot=ActionHit(g,"寒病鬼差 · 持续伤害",p.Hits[1] with{At=0},"skill","持续攻击",stored:load,keepCallbacks:true);
    g.Respond(shot,"contact",g.Invoke("heraldContact"));
    var time=Slot(g,FrostCharm,g.N("skillRetime","环绕命中后重排下次攻击"));
    var pause=g.Choose(Is(g,step),g.Const(p.Hits[3].At-p.Hits[2].At),g.Const(p.Hits[2].At-p.Hits[1].At),"交替间隔 135 与 60 帧");
    g.Data(pause,time,"duration");
    var cycle=Slot(g,FrostCharm,PulseTask(g,"寒病鬼差 · 环绕",p.Hits[1].At-p.Hits[0].At,135,p.Hits.Count-1,
      Steps(g,load,shot,time,g.Write(step,g.Op("subtract",g.Const(1),g.Get(step))))));
    g.Chain(save,g.Write(FrostRestore,Amount(2)),g.Write(FrostBonus,Given(g)),Tick(),healClock,panel,g.Set(step,0),cycle,store,cast);
  }
  void HeraldAssist(J pkg){
    var g=new SkillCanvas("谕示 · 寒病鬼差");
    HeraldHits(g);
    var ev=Watch(g,"beforeHit","场上角色命中敌人");
    var ready=AllTrue(g,DreamRevealed(g),Has(g,FrostCharm),Property(g,ev,"isActive","source"),
      g.Op("not",TypeIs(g,"electrocharged","burning","swirlhydro")),g.Op("not",MarkOf(g,ev,FrostLink)));
    var data=Spell(1,4,"cryo",2,1,0,snapshot:1,center:"target",kind:"none",icd:"pair") with{
      IcdTag="QiqiElementalArt",IcdGroup="Default",Factor=.05,Halt=3,Defense=true,Deployable=true
    };
    var strike=ActionHit(g,"寒病鬼差 · 协同攻击",data,"skill","协同攻击",rate:TalentBy(g,1,4,"协同攻击伤害"));
    g.Respond(strike,"contact",g.Invoke("heraldContact"));
    g.Chain(ev,g.Test(ready,"每名队员独立计时"),MemberMark(g,FrostLink,132,"source"),strike);
    var list=new List<BlueprintNode>{g.Entry("寒病鬼差 · 领域加成","init")};
    foreach(var (field,tags) in new[]{(1,new[]{"stellarconduct","superconduct"}),(2,new[]{"stellarswirl","reactionstellarswirl","swirlcryo"})}){
      var bonus=g.Choose(AllTrue(g,Has(g,FrostCharm),FrostLight(g,field)),g.Const(.5),g.Const(0));
      foreach(string tag in tags){
        var name="寒病鬼差 · "+ModSignature.TagLabels[tag];
        list.Add(g.Cmd("skillReact",name,name,value:bonus,configure:n=>{n.HitTag=tag;n.Who="team";}));
      }
    }
    g.Chain([..list]);AddTalent(pkg,"innate",g);
  }
}
