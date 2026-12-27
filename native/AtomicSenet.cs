namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode PhantasmPossible(SkillCanvas g)=>
    g.Op("and",g.Op("and",Has(g,Dance),Is(g,Mirage),"影舞有效且还有次数"),
      g.Op("gt",g.Query("dew"),g.Const(0),"拥有草露或山月草露"),"可发动幻戏");
  static void VeilBurst(SkillCanvas g,BlueprintNode timing){
    g.Resource(Mirage,3);g.Resource(MoonBurst,5);
    timing.Timing.LiveCancel=true;timing.Timing.Cancel["charge"]=131;
    g.Data(g.Choose(PhantasmPossible(g),g.Const(124),g.Const(131),"能发动幻戏时提前衔接"),timing,"after_charge");
    var amount=g.Op("multiply",g.Get(MoonBurst),g.N("talent","每层伪秘之帷的爆发伤害加成",n=>n.Table=AtomicGrowth.Talent("nefer",2,0)),"爆发伤害加成");
    var bonus=g.Cmd("skillAttackMod","消耗伪秘之帷 · 提高爆发伤害","伪秘之帷 · 爆发",value:amount,configure:n=>{
      n.Stat="dmg%";n.Duration=600;n.Hitlag=true;n.HitTag="burst";
    });
    var chain=new List<BlueprintNode>{g.Entry("爆发消耗伪秘之帷","begin"),g.Write(MoonBurst,VeilCount(g))};
    for(int i=1;i<=5;i++)chain.Add(Status(g,VeilSlot(i),0));
    chain.Add(If(g,Is(g,MoonBurst),"至少消耗一层",bonus));g.Chain([..chain]);
  }
  void Senet(J pkg){
    VeilInnate(pkg);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"skill");
    TraitSwitch(pkg,"c1","一命 · 提高虚影倍率",ShadeBonus);
    TraitSwitch(pkg,"c2","二命 · 增加并延长伪秘之帷",VeilMode);
    DewWindow(pkg);
    var root=new SkillCanvas(Title(1));
    root.Motion(25,new(){["attack"]=26,["charge"]=29,["dash"]=38,["jump"]=38,["swap"]=25,["burst"]=38,["walk"]=34}).Timing.CooldownDelay=22;
    root.Resource(Mirage,3);root.Observe(Mirage,root.Choose(Has(root,Dance),root.Get(Mirage),root.Const(0),"影舞期间的剩余次数"));
    root.Resource(VeilGain,1000000);root.Resource(VeilMode,1);
    var landing=root.Cue("rush","千夜一舞 · 试验突进",24,true,"rush","战技落点");
    root.Doc.Tracks.Single(t=>t.Id=="rush").Kind="worldCue";
    ForwardTravel(landing,true);
    var start=root.Cue("draw","千夜一舞 · 命中及产球",0,false,"skill","元素战技");
    var h=Spell(1,0,"dendro",3,24,0,snapshot:24,center:"ownerImpact",kind:"none",icd:"skill") with{Y=1,Factor=.01};
    var flat=start.Op("multiply",start.Query("em"),Ratio(start,1,1,"战技精通倍率"),"精通附加值");
    var hit=ActionHit(start,Title(1),h,"skill","元素战技",flat:flat);
    DrawParticles(start,hit,"dendro",2,2.0/3,12,false);
    var seed=ConvertSeed(start,ScreenSet(start,"bloomCores",20,"附近的普通草原核与丰穰之核"));
    var convert=If(start,start.Op("and",HasAsc(start,1),FullMoon(start)),"满辉 · 转化附近的草原核",
      Steps(start,HaltStatus(start,SeedWindow,900),seed));
    var gain=If(start,start.Op("and",Is(start,VeilMode),FullMoon(start)),"二命 · 满辉获得两层",start.Add(VeilGain,2));
    start.Chain(hit,HaltStatus(start,Dance,540),start.Set(Mirage,3),Seq(start,convert,gain));
    root.Wire(root.Entry("初始化抗打断","init"),StancePoise(root,Dance,85));
    Bind(pkg,"skill",root,52,540);
  }
  static void DewWindow(J pkg){
    const string rate="待蛇行时使用的草露生成加成";
    var g=new SkillCanvas("蛇行 · 草露生成");
    g.Resource(rate,1).Real=true;g.Resource(Snake,1);
    var gain=g.Op("and",Is(g,Snake),g.Op("and",Has(g,BloomWindow),Has(g,Dance)),"影舞中蛇行且五秒内触发过月绽放");
    var efficiency=g.Choose(gain,g.Get(rate),g.Const(0),"当前草露生成效率加成");
    g.Chain(g.Entry("角色初始化","init"),g.Cmd("skillDewRate","蛇行期间提高草露生成效率","蛇行加速",value:efficiency,configure:n=>n.Duration=0));
    var trigger=Watch(g,"reaction","队伍触发反应");
    var condition=g.N("eventKey","月绽放",n=>n.Key="lunarbloom");
    var diff=g.Op("max",g.Const(0),g.Op("subtract",g.Query("em"),g.Const(500)),"超过 500 的元素精通");
    var sample=g.Write(rate,g.Op("min",Scale(g,diff,.001),g.Const(.5),"草露生成效率至多提高 50%"));
    g.Chain(trigger,g.Test(condition),HaltStatus(g,BloomWindow,300),PulseTask(g,"每半秒更新一次",0,30,11,sample,true));
    AddTalent(pkg,"a4",g);
    var c=new SkillCanvas("四命 · 草露与草元素抗性");
    var active=c.Op("and",HasFront(c),Has(c,Dance),"本人在前台且处于影舞");
    var bonus=c.Choose(active,c.Const(.25),c.Const(0),"生成效率提高 25%");
    c.Chain(c.Entry("角色初始化","init"),c.Cmd("skillDewRate","四命提高草露生成效率","四命加速",value:bonus,configure:n=>n.Duration=0));
    var resist=c.Cmd("skillResist","降低附近敌人的草元素抗性","影舞 · 草元素抗性",-.2,configure:n=>{
      n.Element="dendro";n.Duration=270;n.Hitlag=true;
    });
    c.Wire(ScreenSet(c,"enemies",10,"附近的敌人",true),resist,"objects","objects");
    c.Chain(c.Entry("战技起手","preSkill"),PulseTask(c,"影舞期间检查附近敌人",1,1,540,If(c,active,"前台影舞",resist),true));
    AddTalent(pkg,"c4",c);
    var f=new SkillCanvas("六命 · 幻戏终幕");f.Resource(FinalShade,1);
    var ascend=f.Cmd("skillElevation","月绽放伤害擢升","终幕 · 月绽放擢升",value:f.Choose(FullMoon(f),f.Const(.15),f.Const(0),"满辉时擢升 15%"),configure:n=>{
      n.HitTag="lunarbloom";n.Duration=0;n.Who="self";
    });
    f.Chain(f.Entry("角色初始化","init"),f.Set(FinalShade,1),ascend);
    AddTalent(pkg,"c6",f);
  }
}
