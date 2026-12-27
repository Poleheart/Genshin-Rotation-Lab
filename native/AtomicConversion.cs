namespace Rotation;

sealed partial class AtomicEffects {
  // A timer owns the binding. The amount is captured once per pulse, after
  // filtering out other converted attributes to avoid feedback loops.
  BlueprintNode AttributeBinding(string name,string stat,BlueprintNode amount,BlueprintNode targets=null,
      int duration=0,bool converted=false){
    var def=Definition(ModSignature.Panel,stat,amount,null,false);
    var copy=g.N("bindMod",name,n=>{
      n.Text=duration==0?"mount":"timer";n.Duration=duration;n.Hitlag=duration>0;
      n.Who="self";n.Shared=converted;n.Allowed=[];
    });
    g.Wire(def,copy,ModifierNodes.AddSlot(copy,def.Name),"effect");
    if(targets!=null)g.Wire(targets,copy,"objects","objects");
    return copy;
  }
  internal void MasteryClock(bool recharge){
    var tick=Repeating(600,"每十秒重读元素精通");
    var stat=recharge?"er":"atk";
    var rate=recharge?Refined(.036,.009,"每点精通转化的充能效率"):Refined(24,6,"精通转化攻击力");
    var owner=Op("multiply",Actor("nonExtra","em"),rate,"转化量");
    var partner=Op("multiply",owner,Percent(30,"同行者获得比例"),"队员转化量");
    BlueprintNode Unit(BlueprintNode amount)=>recharge?AsPercent(amount):AsAmount(amount);
    var gain=AttributeBinding("本次持有者增益",stat,Unit(owner),duration:720,converted:true);
    var team=AttributeBinding("本次队友增益",stat,Unit(partner),g.N("objects","其他队员",n=>n.Text="others"),720,true);
    g.Wire(Listen("begin"),gain);g.Wire(tick,gain,"in","pulse");g.Wire(gain,team);
  }
  internal void Dreams(){
    AfterTeamReady();
    var others=g.N("objects","其他队员",n=>n.Text="others");
    var element=Actor("element");
    var total=Summarize(others,"count","","","其他队员总数");
    var same=Summarize(others,"sum","sameElement","","同元素队友人数");
    var diff=Op("subtract",total,same,"异元素队友人数");
    var bonus=AsPercent(Op("multiply",diff,Refined(10,4,"每位异元素队友增伤"),"异元素加成"));
    foreach(var el in SkillImpact.Elements.Take(7))Define(ModSignature.Panel,el+"%",bonus,MatchId(element,el));
    Define(ModSignature.Panel,"em",AsAmount(Op("multiply",same,Flat(32,8,"每位同元素队友精通"),"同元素加成")));
    g.Wire(bind,AttributeBinding("为其他队员提高精通","em",AsAmount(Flat(40,2,"队友精通")),others));
  }
  internal void Lightning(){
    var over=Op("subtract",Actor("nonExtra","er"),Percent(100,"充能效率起点"),"溢出充能效率");
    var amount=Op("multiply",Op("max",over,g.Const(0),"超出部分"),Refined(28,7,"充能转攻击比例"),"攻击力增加比例");
    Define(ModSignature.Panel,"atk%",AsPercent(Op("min",amount,Refined(80,10,"攻击力提升上限"),"限制增益上限")),null,true);
    Timed(Own("burst",true),"施放爆发后提高充能效率",720,ModSignature.Panel,"er",Refined(30,5,"充能效率"));
  }
  internal void DefenseHit(bool skill){
    var addition=Op("multiply",Actor("def"),Refined(40,10,"防御力折算比例"),"基础伤害附加值");
    var hit=g.Cmd("skillHitFlat","本次命中追加伤害",value:addition);
    if(!skill){
      g.Wire(Own("beforeHit",false,Tag("normal","charge")),hit);
      return;
    }
    const string cd="追加冷却",period="追加窗口";
    g.Wire(Own("beforeHit",false,All(Tag("skill","hold"),Ready(cd))),hit);
    var open=TimerStatus(period,6);open.Hitlag=false;
    var lockout=TimerStatus(cd,90);lockout.Hitlag=false;
    var clock=g.N("skillCycle","按持有者计时 · 窗口结束",n=>{n.Text="replace";n.Delay=6;n.Num=6;n.Max=1;n.Duration=0;});
    g.Wire(g.N("objects","持有者",n=>n.Text="self"),clock,"clock","objects");
    g.Chain(Test(hit,Ready(period),"仅首次开启追加窗口"),open,clock);
    g.Wire(clock,lockout,"in","pulse");
  }
  internal void AttackLayers(double start,double growth,int delay,bool defense,bool full=false){
    const string cd="叠层间隔";
    int cap=full?7:4;
    var condition=full?Ready(cd):All(Tag("normal","charge"),Ready(cd));
    var rate=Refined(start,growth,defense?"每层攻防加成":"每层攻击力");
    BlueprintNode Amount(BlueprintNode count)=>AsPercent(Op("multiply",rate,count,"叠层总加成"));
    RefreshLayers("命中叠层",cap,360,Own("damage",true,condition),Amount,"atk%",cooldown:TimerStatus(cd,delay),
      additional:(count,active)=>{
        if(defense)Define(ModSignature.Panel,"def%",Amount(count),active,true);
        if(full)Define(ModSignature.Panel,"dmg%",Refined(12,3,"满层伤害加成"),
          All(active,Op("ge",count,g.Const(cap),"达到最大层数")),true);
      });
  }
  internal void StaffLayers()=>RefreshLayers("战技叠层",3,300,Own("damage",false,Tag("skill","hold")),
    count=>AsPercent(Op("multiply",count,Refined(8,2,"每层攻击力"),"叠层攻击力")),"atk%",
    additional:(count,active)=>Define(ModSignature.Panel,"er",
      AsPercent(Op("multiply",count,Refined(6,1.5,"每层充能效率"),"叠层充能效率")),active,true));
  internal void Ibis()=>RefreshLayers("重击叠层",2,360,Own("damage",true,All(Tag("charge"),Ready("重击间隔"))),
    count=>AsAmount(Op("multiply",count,Flat(40,10,"每层精通"),"叠层精通")),"em",cooldown:TimerStatus("重击间隔",30));
}

static partial class AtomicCatalog {
  static void ConversionWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=true)=>
      add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    Weapon("xiphosmoonlight","战斗开始与每十秒按精通转化充能效率，为队友提供三成",a=>a.MasteryClock(true),false);
    foreach(var id in new[]{"makhairaaquamarine","wanderingevenstar"})
      Weapon(id,"战斗开始与每十秒按精通转化攻击力，为队友提供三成",a=>a.MasteryClock(false),false);
    Weapon("athousandfloatingdreams","同元素队友提高精通、异元素提高对应元素伤害，其他队友提高精通",a=>a.Dreams());
    Weapon("engulfinglightning","充能效率超出部分按上限转化为攻击力，施放爆发后提高充能效率",a=>a.Lightning());
    Weapon("cinnabarspindle","战技命中追加防御力伤害，短窗口结束后进入冷却",a=>a.DefenseHit(true),false);
    add(new("weapon","redhornstonethresher","防御力提高，普攻与重击按命中时防御力追加基础伤害",false,[
      new("提高防御力",0,a=>a.Define(ModSignature.Panel,"def%",a.Refined(28,7,"防御力"))),
      new("按防御力追加伤害",0,a=>a.DefenseHit(false),false)
    ]));
    Weapon("skyridergreatsword","普攻与重击命中叠加攻击力",a=>a.AttackLayers(6,1,30,false));
    Weapon("prototyperancour","普攻与重击命中叠加攻击力和防御力",a=>a.AttackLayers(4,1,18,true));
    Weapon("whiteblind","普攻与重击命中叠加攻击力和防御力",a=>a.AttackLayers(6,1.5,30,true));
    Weapon("primordialjadewingedspear","命中叠加攻击力，满层提升伤害",a=>a.AttackLayers(3.2,.7,18,false,true));
    Weapon("sacrificersstaff","战技命中叠加攻击力及元素充能效率",a=>a.StaffLayers());
    Weapon("ibispiercer","重击命中叠加元素精通",a=>a.Ibis());
  }
}
