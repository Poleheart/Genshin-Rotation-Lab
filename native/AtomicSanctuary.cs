namespace Rotation;

sealed partial class AtomicActors {
  const string Grove="霜林圣域",GroveCD="霜林圣域 · 产球间隔",GroveEnergy="霜林圣域 · 回能间隔",MoonPaid="本次消耗草露数";

  void SanctuaryHit(SkillCanvas g,BlueprintNode hit){
    var shred=Scale(g,TalentBy(g,1,5,"水与草元素抗性降低"),-1);
    var water=Shred(g,"霜林圣域 · 水元素抗性","hydro",shred,600);
    var grass=Shred(g,"霜林圣域 · 草元素抗性","dendro",shred,600);
    g.Respond(hit,"contact",Steps(g,water,grass));
  }
  void SanctuaryTick(SkillCanvas g){
    var data=Spell(1,3,"dendro",6,0,0,kind:"none");
    var flat=g.Op("multiply",g.Query("em"),TalentBy(g,1,4,"霜林圣域精通倍率"),"精通附加值");
    var tick=ActionHit(g,Grove,data,"hold",Grove,flat:flat,keepCallbacks:true);
    SanctuaryHit(g,tick);
    var draw=DrawReal(g,"霜林圣域产球");
    var count=g.Choose(g.Op("lt",draw,g.Const(1.0/3)),g.Const(2),g.Const(1),"三分之一概率多产一枚");
    var ball=g.Cmd("skillParticle","产生草元素微粒",Grove,value:count,configure:n=>n.Element="dendro");
    var give=Steps(g,HaltStatus(g,GroveCD,198),draw,ball);
    var energy=Steps(g,HaltStatus(g,GroveEnergy,300),g.Cmd("skillEnergy","四命 · 恢复元素能量",Grove,5));
    var allow=g.Op("and",Is(g,SnowC4),g.Op("not",Has(g,GroveEnergy)));
    var particle=If(g,g.Op("not",Has(g,GroveCD)),"产球间隔结束",give);
    g.Respond(tick,"contact",Seq(g,particle,If(g,allow,"命中后恢复能量",energy)));
    var extra=data with{Delay=16,Snapshot=16,Scaling="em",Units=0,IgnoreDefense=1};
    var follow=ActionHit(g,"霜林圣域 · 六命追击",extra,"lunarbloom","月绽放",rate:g.Const(1.85,"六命精通倍率"),keepCallbacks:true);
    StrikeNodes.Show(follow,"payload");g.Data(g.Const(611,"追击标记 · 不消耗祷歌"),follow,"payload");
    var prior=HymnAmount(g,SnowPrayer);
    g.Respond(follow,"contact",Steps(g,g.Write(SnowPrayer,g.Op("add",prior,g.Const(2))),HaltStatus(g,SnowPrayer,899)));
    g.Chain(tick,If(g,Is(g,SnowC6),"六命 · 每轮一次追击",follow));
  }
  void SanctuarySkill(J pkg){
    var g=new SkillCanvas(Title(1));
    HymnVars(g);g.Resource(SnowC4,1);g.Resource(SnowC6,1);g.Resource(Chorus,3);g.Resource(MoonPaid,3,0,false,true);
    var hold=Param(g,"hold","长按战技","0 点按，1 长按。长按需至少一枚草露或山月草露，最多消耗三枚。");
    var held=g.Op("not",g.Op("eq",hold,g.Const(0)));
    var tap=new Dictionary<string,int>{{"attack",38},{"charge",38},{"burst",38},{"dash",37},{"jump",38},{"walk",38},{"swap",36},{"skill",42}};
    var full=new Dictionary<string,int>{{"attack",57},{"charge",57},{"burst",58},{"dash",64},{"jump",57},{"walk",58},{"swap",56},{"skill",64}};
    var m=g.Motion(36,tap);m.Timing.CooldownDelay=13;
    var allowed=g.Op("or",g.Op("not",held),g.Op("gt",g.Query("dew"),g.Const(0)),"长按需要草露");
    g.Data(allowed,m,"canStart");
    g.Data(g.Choose(held,g.Const(64),g.Const(42),"动作总帧"),m,"length");
    g.Data(g.Choose(held,g.Const(56),g.Const(36),"排队帧"),m,"queue");
    foreach(var (k,v) in tap)g.Data(g.Choose(held,g.Const(full[k]),g.Const(v),ActorOps.ActionNames[k]+"衔接"),m,"after_"+k);
    var tapHit=ActionHit(g,"圣言述咏 · 点按",Spell(1,0,"dendro",6,16,0,snapshot:16,kind:"none"),"skill","元素战技");
    SanctuaryHit(g,tapHit);
    var press=ActionHit(g,"圣言述咏 · 长按",Spell(1,1,"dendro",6,45,0,snapshot:45,kind:"none"),"hold","长按元素战技");
    SanctuaryHit(g,press);
    var pay=g.Group("dew","消耗草露与月咏");
    var paid=pay.Get(MoonPaid);
    var moon=Spell(1,2,"dendro",6,16,0,units:0,snapshot:16,kind:"none") with{Scaling="em",IgnoreDefense=1};
    var extra=ActionHit(pay,"圣言述咏 · 月绽放",moon,"lunarbloom","月绽放",coefficient:paid);
    SanctuaryHit(pay,extra);
    var convert=Steps(pay,pay.Write(Chorus,paid),HaltStatus(pay,Chorus,899),SongToHymn(pay));
    pay.Chain(pay.Write(MoonPaid,pay.Op("min",pay.Query("dew"),pay.Const(3),"实际消耗枚数")),
      pay.Cmd("skillConsumeDew","消耗至多三枚草露",value:paid),Seq(pay,If(pay,Is(pay,MoonPaid),"获得等量月咏",convert),extra));
    g.Wire(press,g.Timer(29,"长按第 29 帧消耗",g.Invoke("dew"),"character"));
    SanctuaryTick(g.Group("tick",Grove+" · 周期攻击"));
    var cycle=PulseTask(g,Grove,62,117,8,g.Invoke("tick"),true);
    g.Chain(g.Entry("施放圣言述咏","begin"),HaltStatus(g,SongHeal,1200),HaltStatus(g,HymnWindow,1200),HaltStatus(g,Grove,900),
      g.Set(SnowPrayer,0),Status(g,SnowPrayer,0),cycle,If(g,held,"长按或点按",press,tapHit));
    Bind(pkg,"skill",g,64,720);
  }
}
