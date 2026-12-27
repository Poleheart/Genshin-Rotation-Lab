namespace Rotation;

sealed partial class AtomicActors {
  const string KarmaMark="蕴种印",KarmaHit="灭净三业",KarmaCd="灭净三业 · 间隔帧",KarmaLimit="灭净三业 · 触发间隔",KarmaEnergy="灭净三业 · 产球间隔",
    KarmaExtra="慧明缘觉智论 · 超出二百的精通",KarmaWindow="身处摩耶之殿",KarmaC1="心识蕴藏之种",KarmaC6="大辨圆成之实",
    KarmaOblivion="灭净三业 · 业障除",KarmaGate="业障除 · 触发间隔",KarmaCharges="业障除 · 剩余次数",KarmaRequest="业障除 · 触发请求";
  static BlueprintNode WisdomHold(SkillCanvas g)=>g.Op("min",g.Const(300),
    g.Op("max",g.Const(0),Param(g,"hold","长按帧数","0 点按。1 至 300 长按瞄准，每增加一帧同时延后发射、衔接与冷却。")));
  void WisdomSkill(SkillCanvas g,BlueprintNode m,CastData p){
    var frames=WisdomHold(g);
    var held=g.Op("gt",frames,g.Const(0),"长按所闻遍计");
    void Pair(string key,int tap,int hold)=>g.Data(g.Choose(held,g.Op("add",frames,g.Const(hold-1)),g.Const(tap)),m,key);
    Pair("length",p.Length,63);Pair("queue",p.Queue,57);Pair("cooldownDelay",p.CDAt,30);
    g.Data(g.Choose(held,g.Const(360),g.Const(p.CD),"长按冷却六秒"),m,"cooldown");
    foreach(string key in new[]{"attack","charge","skill","burst","dash","jump","swap"}){
      m.Timing.Cancel.TryAdd(key,p.Length);
      Pair("after_"+key,p.Frames.GetValueOrDefault(key,p.Length),key switch{"attack" or "swap"=>57,"charge"=>58,"dash"=>59,_=>62});
    }
    var h=p.Hits[0];
    var travel=g.Choose(held,g.Op("add",frames,g.Const(32)),g.Const(h.Delay),"命中帧");
    var radius=g.Choose(held,g.Const(25),g.Const(h.Width),"取景范围");
    var offset=g.Choose(held,g.Const(0),g.Const(h.Y),"点按前移");
    var tap=g.N("talent","点按伤害倍率",n=>n.Table=[..h.Rate]);
    var rate=g.Choose(held,TalentBy(g,1,0,"长按伤害倍率"),tap);
    var view=g.N("readScan","长按取景 · 按首次进入顺序",n=>{n.Text="mark";n.Num=8;n.Delay=33;});
    g.Data(frames,view,"frames");
    var hit=ActionHit(g,"所闻遍计",h,"skill","所闻遍计",rate:rate,radius:radius,offsetY:offset,flightFrames:travel,view:view);
    const string marks="本次战技 · 已标记敌人数";
    g.Resource(marks,8,0,false,true);
    g.Respond(hit,"contact",Steps(g,g.Test(g.Op("lt",g.Get(marks),g.Const(8)),"最多八名敌人"),
      MarkFor(g,KarmaMark,1500),g.Add(marks,1)));
    g.Wire(g.Entry("施放所闻遍计","begin"),hit);
  }
  static BlueprintNode KarmaSet(SkillCanvas g){
    var marked=g.N("filterSet","全部被蕴种印连结的敌人",n=>{n.Text="player";n.Element="any";n.Status="stable";n.WithStatus=KarmaMark;});
    g.Wire(Members(g,"enemies"),marked,"input","objects");return marked;
  }
  BlueprintNode KarmaVolley(SkillCanvas g,bool six){
    var each=Iterate(g,KarmaSet(g),"逐个锁定蕴种印目标");
    var data=Spell(1,1,"dendro",.1,six?1:3,0,center:"currentVictim",kind:"none",icd:"pair") with{
      IcdTag=six?"NahidaC6":"NahidaSkill",IcdGroup=six?"Default":"NahidaSkill"
    };
    var flat=g.Op("multiply",g.Query("em"),six?g.Const(4):TalentBy(g,1,2,"精通倍率"),"精通转为基础伤害");
    var hit=ActionHit(g,six?KarmaOblivion:KarmaHit,data,"skill","灭净三业",flat:flat,
      rate:six?g.Const(2):TalentBy(g,1,1,"攻击力倍率"));
    var bonus=Scale(g,g.Get(KarmaExtra),.001,"每点精通提高 0.1% 伤害");
    if(!six){
      var pyro=g.Choose(Has(g,KarmaWindow),ShrinePower(g,"pyro",0),g.Const(0),"摩耶之殿 · 火元素增伤");
      bonus=g.Op("add",bonus,pyro);
      g.Respond(hit,"contact",g.Cmd("skillParticle","七秒内仅产一次草元素微粒",KarmaEnergy,3,
        configure:n=>{n.Element="dendro";n.ICD=420;n.Hitlag=true;}));
    }
    var cr=Scale(g,g.Get(KarmaExtra),.0003,"每点精通提高 0.03% 暴击率");
    g.Respond(hit,"before",Steps(g,g.Cmd("skillHitStat","灭净三业伤害加成",value:bonus,configure:n=>n.Stat="dmg%"),
      g.Cmd("skillHitStat","灭净三业暴击率",value:cr,configure:n=>n.Stat="cr")));
    g.Wire(each,hit,"in","each");
    return each;
  }
  void WisdomMarks(J pkg){
    var g=new SkillCanvas(KarmaHit);
    g.Resource(KarmaExtra,800).Real=true;g.Resource(KarmaC1,1);g.Resource(KarmaCd,150,150);
    var sample=ShrinePower(g,"electro",2);
    var reduction=g.Op("floor",Scale(g,sample,60),null,"雷元素缩短帧数");
    var interval=g.Choose(Has(g,KarmaWindow),g.Op("subtract",g.Const(150),reduction),g.Const(150));
    g.Wire(g.Entry("开始每秒检查间隔","init"),PulseTask(g,"按角色时钟更新间隔",60,60,36000,g.Write(KarmaCd,interval),true));
    var a=g.Group("purify","检查蕴种印与共用间隔");
    var gate=HaltStatus(a,KarmaLimit,150);a.Data(a.Get(KarmaCd),gate,"duration");
    var ready=AllTrue(a,TargetMark(a,KarmaMark,"target"),a.Op("not",Has(a,KarmaLimit)));
    a.Chain(a.Test(ready,"受标记敌人且灭净三业就绪"),gate,KarmaVolley(a,false));
    var ev=Watch(g,"reaction","敌人发生元素反应");
    g.Chain(ev,g.Test(Property(g,ev,"isEnemy")),g.Invoke("purify"));
    var damage=Watch(g,"damage","草原核造成伤害");
    g.Chain(damage,g.Test(TypeIs(g,"bloom","hyperbloom","burgeon","bountiful")),g.Invoke("purify"));
    AddTalent(pkg,"innate",g);
    var six=new SkillCanvas(KarmaC6);
    six.Resource(KarmaExtra,800).Real=true;six.Resource(KarmaCharges,6);six.Resource(KarmaC6,1);
    six.Wire(six.Entry("解锁业障除","init"),six.Set(KarmaC6,1));
    six.Resource(KarmaRequest,999999);
    var attack=six.Entry("普通攻击或重击命中蕴种印","change",variable:KarmaRequest);
    var live=AllTrue(six,Has(six,KarmaOblivion),six.Op("not",Has(six,KarmaGate)),Is(six,KarmaCharges));
    six.Chain(attack,six.Test(live,"命中蕴种印且仍有次数"),HaltStatus(six,KarmaGate,12),six.Add(KarmaCharges,-1),KarmaVolley(six,true));
    AddTalent(pkg,"c6",six);
  }
}
