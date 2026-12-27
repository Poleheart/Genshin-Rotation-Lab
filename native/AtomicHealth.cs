namespace Rotation;

sealed partial class AtomicEffects {
  // Drain messages have a positive amount. Healing includes overheal and can be
  // provided by another combatant. Test the actual recipient in every path.
  BlueprintNode HealthChange(bool others,bool active,string cd,int delay){
    var owner=FromEvent("isSelf","生命值变化者是装备者",null,"target");
    var gate=others?Op("not",owner,null,"其他队员"):owner;
    if(active)gate=All(gate,Actor("isActive"));
    gate=All(gate,Ready(cd));
    var actual=Op("subtract",Event("field.amount"),Event("field.overheal"),"扣除溢出治疗");
    var increased=Op("gt",actual,g.Const(1e-9,"治疗有效门槛"),"有效治疗");
    var start=TimerStatus(cd,delay);
    g.Wire(Test(Listen("heal"),All(gate,increased),"获得有效治疗"),start);
    g.Wire(Test(Listen("hurt"),gate,"受到伤害"),start);
    g.Wire(Test(Listen("drain"),gate,"损耗生命值"),start);
    return start;
  }
  internal void Splendor(bool self){
    var change=HealthChange(!self,false,"叠层间隔",12);
    CountWindow(change,self?"持有者生命值变化":"队友生命值变化",self?3:2,360,out var count);
    if(self){
      var skill=AsPercent(Times(count,Refined(8,2,"每层战技加成"),"战技伤害"));
      Define(ModSignature.Attack,"dmg%",skill,Tag("skill","hold"),true);
    }else{
      var hp=AsPercent(Times(count,Refined(14,3.5,"每层生命值上限加成"),"生命值上限加成"));
      Define(ModSignature.Panel,"hp%",hp,null,true);
    }
  }
  internal void Flow(bool cash){
    Define(ModSignature.Panel,cash?"atk%":"hp%",Refined(16,4,cash?"攻击力加成":"生命值上限"));
    var change=HealthChange(false,true,"叠层间隔",18);
    var end=CountWindow(change,"生命值变化",3,240,out var layers);
    var full=Op("ge",layers,g.Const(3),"达到三层");
    var charged=AsPercent(Times(layers,Refined(14,cash?3.5:4,"每层重击加成"),"重击伤害"));
    Define(ModSignature.Attack,"dmg%",charged,Tag("charge"),true);
    if(cash){
      var normal=AsPercent(Times(layers,Refined(16,4,"每层普通攻击加成"),"普通攻击伤害"));
      Define(ModSignature.Attack,"dmg%",normal,Tag("normal"),true);
      var star=ReactionBonus("stellarconduct","星超导伤害",AsPercent(Times(layers,Refined(14,3.5,"每层星超导加成"),"星超导伤害")),null,true);
      g.Wire(star,bind,ModifierNodes.AddSlot(bind,star.Name),"effect");
      Define(ModSignature.Panel,"atkspd%",Refined(8,2,"普通攻击速度"),All(full,Actor("normalState")),true);
    }else{
      const string cd="回能间隔";
      var energy=g.Cmd("skillEnergy","满层恢复能量","万世流涌",value:Flat(8,1,"能量点数"));
      g.Chain(Test(end,All(full,Ready(cd)),"检查满层回能"),TimerStatus(cd,720),energy);
    }
  }
  internal void Heartstrings(){
    const string grace="满层保留",last="上次层数";
    g.Resource(last,3,0,false);
    var check=g.N("skillSequence","获取或失去印记后检查层数");
    BlueprintNode Stack(BlueprintNode from,string name,int duration){
      var timer=HolderClock(name+"期满后检查",duration+1);
      g.Chain(from,TimerStatus(name,duration),timer,check);
      g.Wire(timer,check,"in","pulse");
      return Flag(ActiveStatus(name),name+"计数");
    }
    var skill=Stack(Own("skill",true),"释放战技",1500);
    var debt=Stack(Own("hpDebt",false,Op("gt",Event("field.amount"),g.Const(0),"生命之契增加")),"获得生命之契",1500);
    var healing=Stack(Own("heal"),"提供治疗",1200);
    var count=Op("add",Op("add",skill,debt,"战技与生命之契"),healing,"当前层数");
    g.Observe("疗愈之弦",count);
    var full=Op("eq",count,g.Const(3),"当前满层");
    var prev=Op("eq",g.Get(last),g.Const(3),"上次满层");
    var drop=Test(check,All(prev,Op("not",full,null,"当前未满层")),"从三层降至不足三层");
    var save=g.Write(last,count);
    g.Chain(drop,TimerStatus(grace,240),save);
    g.Wire(drop,save,"in","else");
    var normal=Times(count,Refined(12,3,"每层生命值提升"),"生命值提升");
    var hp=When(full,Refined(40,10,"满层生命值提升"),normal,"按层数提升生命值");
    Define(ModSignature.Panel,"hp%",AsPercent(hp),null,true);
    var cr=Op("or",full,ActiveStatus(grace),"满层或保留中");
    Define(ModSignature.Attack,"cr",Refined(28,7,"元素爆发暴击率"),All(Tag("burst"),cr),true);
  }
}

sealed partial class AtomicEffects {
  internal void Surf(){
    const string window="炙夏",cd="启动间隔",gain="获取间隔",lost="消耗间隔",key="炙夏层数";
    Define(ModSignature.Panel,"hp%",Refined(20,5,"生命值上限"));
    g.Resource(key,5,0,false);
    g.Chain(Own("skill",true,Ready(cd)),TimerStatus(cd,900),g.Set(key,4),TimerStatus(window,840));
    var on=ActiveStatus(window);
    var total=g.Get(key);
    var left=Op("min",total,g.Const(4),"参与计算的层数");
    var tag=Tag("normal");
    Define(ModSignature.Attack,"dmg%",AsPercent(Times(left,Refined(12,3,"每层普通攻击加成"),"普通攻击伤害")),All(on,tag),true);
    var vapor=Own("reaction",true,All(on,All(Reactions("vaporize"),Ready(gain))));
    var raised=g.Add(key,1);
    g.Chain(vapor,TimerStatus(gain,90),raised);
    var pending=HolderClock("溢出层短暂保留",30);
    g.Wire(Test(raised,Op("gt",total,g.Const(4),"产生溢出层"),"保留本击的蒸发层"),pending);
    g.Wire(pending,g.Set(key,4),"in","pulse");
    g.Chain(Own("damage",true,All(on,All(tag,Ready(lost)))),TimerStatus(lost,90),g.Add(key,-1));
    g.Observe(key,When(on,left,g.Const(0),"当前可用层数"));
  }
  internal void Canopy(){
    const string react="反应间隔",skill="战技间隔";
    var group=g.N("stackGroup","悬木祝赐",n=>{n.Key="favor";n.Max=6;n.Duration=360;n.Hitlag=true;n.Rotate=true;});
    BlueprintNode Stack()=>StackAccess(group,"addStack","独立计时一层");
    var any=Test(Listen("reaction"),All(Reactions("burning","burgeon"),Ready(react)),"队伍触发燃烧或烈绽放");
    g.Chain(any,TimerStatus(react,120),Stack(),Stack(),Stack());
    var cd=TimerStatus(skill,30);cd.Hitlag=false;
    g.Chain(Own("damage",true,All(Tag("skill","hold"),Ready(skill))),cd,Stack());
    var count=StackAccess(group,"stackCount","当前祝赐层数");
    var bonus=AsPercent(Times(count,Refined(10,2.5,"每层伤害加成"),"战技与爆发伤害"));
    Define(ModSignature.Attack,"dmg%",bonus,Tag("skill","hold","burst"),true);
  }
  internal void Nightweaver(){
    const string pray="极北的祷言",moon="新月的诗篇";
    var hit=All(Tag("skill","hold"),Op("or",ElementHit("hydro"),ElementHit("dendro"),"水或草元素伤害"));
    var em=AsAmount(Flat(60,15,"每项元素精通"));
    var prayGain=Timed(Own("damage",false,hit),pray,270,ModSignature.Panel,"em",em);
    var moonGain=Timed(Test(Listen("reaction"),Reactions("lunarbloom"),"队伍触发月绽放"),moon,600,ModSignature.Panel,"em",em);
    g.Wire(prayGain,TimerStatus(pray,270));g.Wire(moonGain,TimerStatus(moon,600));
    var both=All(ActiveStatus(pray),ActiveStatus(moon));
    var scale=Refined(40,10,"月绽放加成");
    BlueprintNode Bonus(string tags,string title,double factor)=>ReactionBonus(tags,title,
      AsPercent(Times(Number(factor,title+"倍数"),scale,title)),both,true);
    var party=Grant("两项同时生效",0,1,
      ("绽放与丰穰之核",Bonus("bloom,bountiful","绽放",3)),
      ("烈绽放与超绽放",Bonus("burgeon,hyperbloom","烈绽放与超绽放",2)),
      ("月绽放",ReactionBonus("lunarbloom","月绽放",scale,both,true)));
    Party(party,"nightweavers");g.Wire(Listen("begin"),party);
  }
}

static partial class AtomicCatalog {
  static void HealthWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build)=>add(new("weapon",id,scope,false,[new(scope,0,build)]));
    Weapon("tomeoftheeternalflow","生命值上限，生命值变化叠加重击增伤，满层回能",a=>a.Flow(false));
    Weapon("cashflowsupervision","攻击力，生命值变化叠加普攻、重击与星超导加成，满层普攻加速",a=>a.Flow(true));
    add(new("weapon","splendoroftranquilwaters","持有者和队友生命值变化分别叠加战技增伤与生命值上限",false,[
      new("自身生命值变化",0,a=>a.Splendor(true)),new("其他角色生命值变化",0,a=>a.Splendor(false))]));
    Weapon("silvershowerheartstrings","战技、生命之契与治疗分别计时，满层爆发暴击率及失层保留",a=>a.Heartstrings());
    Weapon("surfsup","生命值上限、战技获得层数，蒸发补层和普攻消耗独立计时",a=>a.Surf());
    Weapon("fangofthemountainking","战技命中与队伍反应分别叠层，六层独立计时",a=>a.Canopy());
    add(new("weapon","nightweaverslookingglass","战技命中与队伍月绽放提高精通，两者并存提高全队绽放系列伤害",false,[
      new("极北的祷言与新月的诗篇",0,a=>a.Nightweaver(),false)]));
  }
}
