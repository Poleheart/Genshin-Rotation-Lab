namespace Rotation;

sealed partial class AtomicActors {
  const string Genie="灯中幽精",GenieHeal="灯中幽精 · 治疗加成快照",GenieAura="灯中幽精 · 自身附着间隔",
    GenieFour="酌盈剂虚",GenieSix="漫掷万镒",GenieTwo="特许经营",GenieOne="追加投资",GenieRefund="利上加利";
  static BlueprintNode LampConnected(SkillCanvas g){
    var body=ReadHat(g,Genie);
    var close=g.N("le","前台距离灯中幽精十米以内");
    g.Wire(body,close,"a","distance");g.Data(g.Const(10),close,"b");
    return AllTrue(g,g.Op("not",HatFlag(g,body,"alive","灯灵已离场")),close);
  }
  static void LampTalents(J pkg){
    TalentFlags(pkg,("a4",GenieRefund),("c1",GenieOne),("c2",GenieTwo),("c4",GenieFour),("c6",GenieSix));
    var g=new SkillCanvas("披沙沥金");
    var ev=Watch(g,"reaction","队伍触发元素反应");
    BlueprintNode Match(string key)=>g.N("eventKey",key,n=>n.Key=key);
    var related=new[]{"overload","electrocharged","lunarcharged","superconduct","stellarconduct","quicken","aggravate"}
      .Select(Match).Aggregate((a,b)=>g.Op("or",a,b));
    var carry=g.Op("and",g.Op("or",Match("swirl"),Match("crystallize")),new AtomicEffects(g).MatchElement(ev,"reactedElement","electro"));
    var reaction=g.Op("or",Match("hyperbloom"),g.Op("and",Property(g,ev,"isEnemy"),g.Op("or",related,carry)));
    var active=AllTrue(g,Property(g,ev,"isActive","source"),Has(g,Genie),LampConnected(g),g.Op("not",Has(g,g.Doc.Name)));
    g.Chain(ev,g.Test(AllTrue(g,active,reaction),"与灯中幽精相连的场上角色触发指定反应"),
      HaltStatus(g,g.Doc.Name,180),g.Cmd("skillReduce","战技冷却缩短一秒","skill",60));
    AddTalent(pkg,"a1",g);
  }
  static void LampNormal(SkillCanvas g,BlueprintNode hit){
    const string lockout=GenieSix+" · 治疗间隔";
    var current=g.Op("gt",g.Query("hasInfusion",GenieSix,"仍持有六命附魔"),g.Const(0));
    var heal=Healing(g,GenieSix,Scale(g,g.Query("hp"),.04,"生命值上限的 4%"),"team",Given(g));
    g.Respond(hit,"contact",Steps(g,g.Test(AllTrue(g,current,HasFront(g),g.Op("not",Has(g,lockout))),"本人在场且持有六命附魔"),
      HaltStatus(g,lockout,6),heal));
  }
  void LampSkill(SkillCanvas root,CastData p){
    FlagInputs(root,GenieRefund,GenieOne,GenieSix);
    const string er="断除烦恼炮 · 充能快照";
    root.Resource(er,100,0,false,true).Real=true;
    var g=root.Cue("shot","断除烦恼炮与售后服务弹",0,false,"attacks","战技发射");
    var hit=ActionHit(g,"断除烦恼炮",p.Hits[0],"skill","元素战技");
    var save=g.Write(er,new AtomicEffects(g).Actor("stat","er"));
    var infuse=g.Cmd("skillInfuse","雷元素附魔",GenieSix,configure:n=>{n.Element="electro";n.HitTag="any";n.Duration=228;});
    ChainParts(g,If(g,Is(g,GenieSix),"六命 · 漫掷万镒",infuse),save,hit);
    var amount=g.Op("min",g.Const(15),Scale(g,g.Get(er),5,"按断除烦恼炮发射时的充能效率恢复"),"单次回能上限");
    var recover=g.Cmd("skillEnergy","命中回能",GenieRefund,value:amount);
    var shots=new List<BlueprintNode>();
    for(int j=0;j<3;j++){
      var data=Spell(1,0,"electro",1,j==0?46:59,0,kind:"none",center:"primary",icd:"skill");
      var extra=ActionHit(g,"售后服务弹",data,"skill","售后服务弹");
      shots.Add(j==2?If(g,Is(g,GenieOne),"一命追加一枚",extra):extra);
    }
    shots.Add(If(g,Is(g,GenieRefund),"利上加利",recover));
    shots.Add(g.Cmd("skillParticle","生成雷元素微粒","战技产球",2,configure:n=>{n.Element="electro";n.ICD=90;n.Hitlag=true;}));
    FirstResponse(g,hit,ChainParts(g,[..shots]));
  }
  void LampBurst(SkillCanvas root,CastData p){
    FlagInputs(root,GenieFour,GenieTwo);
    root.Resource(GenieHeal,100,0,false,true).Real=true;
    var g=root.Cue("lamp","卡萨扎莱宫的无微不至",0,false,"field","灯中幽精");
    var host=Slot(g,Genie,g.N("skillHost",Genie,n=>{n.Duration=773;n.Text="replace";n.SpawnY=5;}));
    var panel=g.N("skillCaptureStats","灯灵出现时锁定面板");
    var save=Slot(g,Genie,g.N("skillStorePanel","保存灯灵的面板"));g.Wire(panel,save,"stored","stored");
    var load=Slot(g,Genie,g.N("skillLoadPanel","读取灯灵面板"));
    var distance=g.N("max","按连线距离取矩形长度");
    g.Wire(ReadHat(g,Genie),distance,"a","distance");g.Data(g.Const(.001),distance,"b");
    var beam=ActionHit(g,"连接伤害",p.Hits[0] with{Center="towardObject",At=0},"burst","连接伤害",stored:load,boxLength:distance);
    var heal=Healing(g,"灯中幽精 · 治疗",HealthValue(g,2,0,"治疗量"),"active",g.Get(GenieHeal));
    var energy=g.Cmd("skillEnergy","灯灵回能",Genie,value:Ratio(g,2,2,"恢复能量"),configure:n=>n.Who="active");
    var clear=g.Op("eq",g.Query("selfAuraCount"),g.Const(0));
    var units=g.Choose(clear,g.Const(.8),g.Const(1),"无附着时施加 0.8 单位");
    var aura=g.Cmd("skillSelfAura","灯灵连线 · 为场上角色附着雷元素",Genie,value:units,
      configure:n=>{n.Who="active";n.Element="electro";n.Duration=570;});
    var cooldown=MemberMark(g,GenieAura,180,"active");cooldown.Hitlag=false;
    var ready=g.Op("not",HasMemberMark(g,Members(g,"active"),GenieAura));
    var apply=If(g,ready,"每位角色独立判断附着间隔",Steps(g,aura,cooldown));
    var (pulse,support)=Lamp(g,heal,energy);
    var touch=g.Cmd("skillTouch","连线接触 · 触发场上角色受击",Genie,configure:n=>{n.Who="active";n.Element="electro";});
    var line=Steps(g,g.Test(LampConnected(g),"角色仍在灯灵范围内"),load,beam,touch,
      Seq(g,apply,If(g,Is(g,GenieFour),"四命 · 酌盈剂虚",support)));
    var damage=PulseTask(g,"连接伤害及自身附着",28,24,32,line);
    var recovery=PulseTask(g,"治疗与回复能量",11,120,6,Steps(g,g.Test(LampConnected(g),"连接时恢复"),pulse));
    damage.KeepOrder=recovery.KeepOrder=true;
    g.Wire(host,damage,"host","ref");g.Wire(host,recovery,"host","ref");
    g.Wire(host,Steps(g,save,damage,recovery),"in","created");
    var link=g.Timer(11,"首次治疗时连接灯中幽精",Status(g,Genie,761),"independent");
    g.Chain(panel,g.Write(GenieHeal,Given(g)),link,host);
  }
}
