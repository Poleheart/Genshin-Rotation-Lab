namespace Rotation;

sealed partial class AtomicEffects {
  // All layers share the deadline. The next qualifying trigger can refresh
  // a full counter and still execute its downstream full-capacity branch.
  BlueprintNode CountWindow(BlueprintNode trigger,string name,int limit,int duration,out BlueprintNode count){
    string state=name+"生效";
    g.Resource(name,limit,0,false);
    var expired=Test(trigger,Ready(state),"上一轮"+name+"已结束");
    var gain=g.Add(name,1);
    g.Chain(expired,g.Set(name,0),gain);g.Wire(expired,gain,"in","else");
    var refresh=TimerStatus(state,duration);g.Wire(gain,refresh);
    count=When(ActiveStatus(state),g.Get(name),g.Const(0),"当前"+name);
    g.Observe(name,count);
    return refresh;
  }
  BlueprintNode Times(BlueprintNode count,BlueprintNode per,string name)=>Op("multiply",count,per,name+"合计");
  void Party(BlueprintNode buff,string key){
    g.Wire(g.N("objects","全队",n=>n.Text="team"),buff,"objects","objects");
    ReplaceShared(buff,key);
  }
  internal void HealingSymbols(bool energy){
    const string symbol="治疗标记",cd="消耗间隔",paid="本次消耗层数";
    var heal=Listen("heal");
    var source=FromEvent("isSelf","由装备者治疗",heal);
    var target=FromEvent("isSelf","装备者受到治疗",heal,"target");
    var has=Op("or",source,target,"本次治疗涉及持有者");
    var valid=Op("gt",Event("field.amount"),g.Const(0),"存在实际治疗量");
    CountWindow(Test(heal,All(has,valid),"治疗或受治疗后获得一枚"),symbol,3,1800,out var count);
    var can=All(Ready(cd),Op("gt",count,g.Const(0),"持有标记"));
    g.Resource(paid,3,0,false);
    var save=g.Write(paid,count);g.Wire(Own("skill",true,can),save);g.Wire(Own("burst",true,can),save);
    var start=TimerStatus(cd,900);
    g.Chain(save,g.Set(symbol,0),TimerStatus(symbol+"生效",0),start);
    var n=g.Get(paid);
    if(energy){
      var points=Times(n,Flat(40,10,"每层元素精通"),"元素精通");
      var gain=Timed(start,"奋起",600,ModSignature.Panel,"em",AsAmount(points));
      var tick=HolderClock("两秒后返还能量",120);
      g.Wire(gain,tick);
      var amount=Times(n,Flat(2,.5,"每层回能"),"能量");
      g.Wire(tick,g.Cmd("skillEnergy","恢复能量","奋起",value:amount),"in","pulse");
    }else{
      var strength=AsPercent(Times(n,Refined(3,1,"每层攻击力"),"攻击力提升"));
      var damage=AsPercent(Times(n,Refined(7,1.5,"每层全元素增伤"),"全元素增伤"));
      var gain=Timed(start,"抗争 · 攻击力",600,ModSignature.Panel,"atk%",strength);
      g.Wire(gain,GrantElements("抗争 · 全元素伤害加成",600,damage));
    }
  }
  internal void Millennial(string type){
    bool sword=type=="sword",bow=type=="bow";
    if(sword)Define(ModSignature.Panel,"dmg%",Refined(10,2.5,"常驻伤害加成"));
    else if(bow)Define(ModSignature.Panel,"em",AsAmount(Flat(60,15,"常驻精通")));
    else Define(ModSignature.Panel,"atk%",Refined(16,4,"常驻攻击力加成"));
    const string count="持有符数",gap="获得间隔",cd="新一轮冷却";
    g.Resource(count,16,0,false);
    var ok=All(Ready(cd),Ready(gap));
    if(!sword)ok=All(ok,bow?Tag("skill","hold","burst"):Tag("normal","charge"));
    var begin=Own(sword?"reaction":"damage",!sword&&!bow,ok);
    var gain=g.Add(count,1);g.Chain(begin,TimerStatus(gap,sword?30:bow?12:18),gain);
    var total=g.Get(count);
    var enough=Test(gain,Op("ge",total,Number(sword?2:4,"触发所需符数"),"收集足够"),"消耗全部符");
    var start=TimerStatus(cd,1200);g.Chain(enough,g.Set(count,0),start);
    var attack=Timed(start,"千年的大乐章 · 攻击力",720,ModSignature.Panel,"atk%",Refined(20,5,"全队攻击力"),target:"team");
    ReplaceShared(attack,"millennial-atk%");
    BlueprintNode extra;
    if(sword)extra=Timed(attack,"抗争之践行",720,ModSignature.Attack,"dmg%",Refined(16,4,"普攻、重击和下落增伤"),Tag("normal","charge","plunge"),target:"team");
    else if(bow)extra=Timed(attack,"别离之歌",720,ModSignature.Panel,"em",AsAmount(Flat(100,25,"全队精通")),target:"team");
    else{
      var normal=FromEvent("normalState","接收者处于普通攻击动作",Event("effectTarget"),"value");
      extra=Timed(attack,"揭旗之歌",720,ModSignature.Panel,"atkspd%",Refined(12,3,"普通攻击速度"),normal,target:"team");
    }
    ReplaceShared(extra,sword?"freedomsworn":bow?"elegy-proc":"pines-proc");
    g.Observe(count,total);
  }
  internal void WolfFang(bool burst){
    var tags=burst?Tag("burst"):Tag("skill","hold");
    const string cd="暴击率叠层间隔";
    RefreshLayers(burst?"爆发暴击率":"战技暴击率",4,600,Own("damage",true,All(tags,Ready(cd))),
      count=>AsPercent(Times(count,Refined(2,.5,"每层暴击率"),"暴击率")),"cr",ModSignature.Attack,tags,TimerStatus(cd,6));
  }
  internal void Fruit(){
    const string cd="反应间隔",key="盈满层数";
    g.Resource(key,5,0,false);
    var lose=HolderClock("六秒未获得后逐层失去",360,5);
    g.Chain(Own("reaction",false,Ready(cd)),TimerStatus(cd,18),g.Add(key,1),lose);
    g.Wire(lose,g.Add(key,-1),"in","pulse");
    var count=g.Get(key);
    Define(ModSignature.Panel,"em",AsAmount(Times(count,Flat(24,3,"每层元素精通"),"元素精通")),null,true);
    Define(ModSignature.Panel,"atk%",AsPercent(Times(count,Percent(-5,"每层攻击力变化"),"攻击力变化")),null,true);
    g.Observe(key,count);
  }
  internal void Polar(){
    Attack("dmg%",12,3,Tag("skill","hold","burst"));
    BlueprintNode Layer(string title,params string[] tags){
      g.Wire(Own("damage",true,Tag(tags)),TimerStatus(title,720));
      return Flag(ActiveStatus(title),title+"计数");
    }
    var hands=Op("add",Layer("普攻层","normal"),Layer("重击层","charge"),"普攻与重击");
    var spells=Op("add",Layer("战技层","skill","hold"),Layer("爆发层","burst"),"战技与爆发");
    var total=Op("add",hands,spells,"白夜极星层数");
    var normal=Times(total,Refined(10,2.5,"每层攻击力"),"通常攻击力");
    var full=Op("ge",total,g.Const(4),"满四层");
    Define(ModSignature.Panel,"atk%",AsPercent(When(full,Refined(48,12,"满层攻击力"),normal,"按层数提升攻击力")),null,true);
    g.Observe("白夜极星",total);
  }
  internal void Sands(){
    ConvertedAttribute();
    var mastery=Actor("nonExtra","em");
    Define(ModSignature.Panel,"atk",AsAmount(Times(mastery,Refined(52,13,"常驻转化率"),"常驻攻击力")),null,true);
    var group=g.N("stackGroup","短时间命中计数",n=>{n.Key="hits";n.Max=3;n.Hitlag=true;n.Duration=18;n.Rotate=true;});
    var last=StackAccess(group,"stackCount","过去十八帧计数");
    var ok=All(Tag("skill","hold"),Op("lt",last,g.Const(3),"短时间内未满三次"));
    var gain=StackAccess(group,"addStack","记入一次命中");
    g.Wire(Own("damage",true,ok),gain);
    RefreshLayers("赤沙之梦",3,600,gain,count=>{
      var ratio=Times(count,Refined(28,7,"每层转化率"),"转化率");
      return AsAmount(Times(mastery,ratio,"战技转化攻击力"));
    },"atk");
  }
  internal void Peak(bool key){
    const string cd="获得间隔";
    var tag=key?Tag("skill","hold"):Tag("normal","plunge");
    var delay=TimerStatus(cd,key?18:6);
    g.Wire(Own("damage",key,All(Ready(cd),tag)),delay);
    var mark=CountWindow(delay,key?"宏大诗篇":"荣花之歌",key?3:2,key?1200:360,out var count);
    var full=Op("ge",count,g.Const(key?3:2),"叠加至上限");
    if(key){
      var hp=Actor("maxHP");
      var scale=Times(count,Refined(.12,.03,"每层生命上限转化率"),"持有者转化率");
      var own=Timed(mark,"宏大诗篇 · 持有者",1200,ModSignature.Panel,"em",AsAmount(Times(hp,scale,"持有者精通")));
      own.Shared=true;
      var party=Timed(Test(own,full,"满层提高全队精通"),"宏大诗篇 · 全队",1200,ModSignature.Panel,"em",
        AsAmount(Times(hp,Refined(.2,.05,"全队生命上限转化率"),"全队精通")),target:"team");
      party.Shared=true;ReplaceShared(party,"khaj-nisut-team-buff");
    }else{
      var def=Timed(mark,"荣花之歌 · 防御力",360,ModSignature.Panel,"def%",AsPercent(Times(count,Refined(8,2,"每层防御力加成"),"防御力加成")));
      var dmg=GrantElements("荣花之歌 · 元素伤害",360,AsPercent(Times(count,Refined(10,2.5,"每层全元素加成"),"全元素加成")));
      g.Wire(def,dmg);
      var baseDef=Op("divide",NonExtraTotal("def"),Number(1000,"每档防御力"),"防御力档数");
      var team=Times(baseDef,Refined(8,2,"每档全队元素伤害"),"全队增伤");
      var cap=AsPercent(Op("min",team,Refined(25.6,6.4,"全队元素伤害上限"),"限制增伤上限"));
      var party=GrantElements("满层全队增伤",900,cap);Party(party,"peakpatrolsong-team-buff");
      g.Wire(Test(dmg,full,"按强化后的防御力取值"),party);
    }
  }
  internal void NewBough(){
    const string state="战技后",cd="叠层间隔";
    g.Wire(Own("skill",true),TimerStatus(state,720));
    var from=Own("hit",false,All(ActiveStatus(state),Ready(cd)));
    var star=Op("or",Actor("gameStatus","polestar-field"),Actor("gameStatus","radiance-stellar-swirl"),"处于星反应领域");
    var rate=When(star,Refined(6,1.5,"领域内每层攻击力"),Refined(4,1,"通常每层攻击力"),"每层攻击加成");
    RefreshLayers("新枝",3,360,from,count=>AsPercent(Times(count,rate,"攻击力")),"atk%",cooldown:TimerStatus(cd,60),
      additional:(count,active)=>{
        var em=Times(count,Flat(20,5,"通常每层精通"),"精通");
        Define(ModSignature.Panel,"em",AsAmount(em),All(active,Op("not",star,null,"未处于星反应领域")),true);
        var bonus=AsPercent(Times(count,Refined(8,2,"领域内每层星反应加成"),"星反应增加值"));
        var effect=ReactionBonus("stellar","领域内星反应",bonus,All(active,star),true);
        g.Wire(effect,bind,ModifierNodes.AddSlot(bind,effect.Name),"effect");
      });
  }
  internal void Lumidouce(){
    const string cd="回能间隔";
    Define(ModSignature.Panel,"atk%",Refined(15,4,"攻击力加成"));
    var gain=Test(Own("reaction"),Reactions("burning"),"触发燃烧");
    var hit=Own("damage",false,All(ElementHit("dendro"),Enemy("burning")));
    var trigger=g.N("skillSequence","燃烧或对燃烧目标造成草元素伤害");
    g.Wire(gain,trigger);g.Wire(hit,trigger);
    var done=CountWindow(trigger,"序曲",2,480,out var count);
    Define(ModSignature.Attack,"dmg%",AsPercent(Times(count,Refined(18,5,"每层伤害加成"),"伤害加成")),null,true);
    var full=All(Ready(cd),Op("ge",count,g.Const(2),"达到两层"));
    g.Chain(Test(done,full,"满层回能"),TimerStatus(cd,720),g.Cmd("skillEnergy","回复元素能量","柔灯挽歌",value:Flat(12,1,"回能点数")));
  }
}

static partial class AtomicCatalog {
  static void CountWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=true)=>add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    foreach(var id in new[]{"portablepowersaw","thedockhandsassistant"})
      Weapon(id,"治疗或受到治疗叠层，战技或爆发消耗提升精通并延迟回能",a=>a.HealingSymbols(true),false);
    foreach(var id in new[]{"rangegauge","prospectorsdrill"})
      Weapon(id,"治疗或受到治疗叠层，战技或爆发消耗提升攻击力和全元素伤害",a=>a.HealingSymbols(false),false);
    Weapon("elegyfortheend","千年的大乐章 · 战技或爆发命中集符，全队攻击力与精通",a=>a.Millennial("bow"));
    Weapon("songofbrokenpines","千年的大乐章 · 普攻或重击集符，全队攻击力与普通攻击速度",a=>a.Millennial("claymore"));
    Weapon("freedomsworn","千年的大乐章 · 反应集符，全队攻击力与普通攻击、重击、下落攻击增伤",a=>a.Millennial("sword"));
    add(new("weapon","wolffang","战技和爆发增伤，命中后分别叠加暴击率",false,[
      new("战技与爆发伤害",0,a=>a.Attack("dmg%",16,4,a.Tag("skill","hold","burst"))),
      new("战技暴击",0,a=>a.WolfFang(false)),new("爆发暴击",0,a=>a.WolfFang(true))]));
    Weapon("fruitoffulfillment","触发反应叠加精通、降低攻击力，停止触发后逐层消退",a=>a.Fruit());
    Weapon("polarstar","战技和爆发增伤，四类攻击分别计时，满层单独计算",a=>a.Polar());
    Weapon("staffofthescarletsands","元素精通转化攻击力，战技短时间命中限制与叠层",a=>a.Sands());
    add(new("weapon","keyofkhajnisut","生命值上限与战技命中转化精通，满层共享",false,[
      new("生命值",0,a=>a.Define(ModSignature.Panel,"hp%",a.Refined(20,5,"生命值上限"))),
      new("宏大诗篇",0,a=>a.Peak(true),false)]));
    Weapon("peakpatrolsong","普攻与下落攻击叠层提升防御力和元素伤害，满层按防御力共享",a=>a.Peak(false),false);
    Weapon("newbough","战技后命中叠层，按星反应领域切换攻击力与精通或星反应伤害",a=>a.NewBough());
    Weapon("lumidouceelegy","攻击力与燃烧相关叠层增伤，满层回能",a=>a.Lumidouce());
  }
}
