namespace Rotation;

// Build independent attack, targeting, chance and duration nodes. Every
// follow-up goes through the same launch path as an authored skill.
sealed partial class AtomicEffects {
  BlueprintNode Chance(BlueprintNode from,BlueprintNode probability,bool inclusive=false){
    var roll=g.N("draw","仅对可触发的命中抽样",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
    g.Wire(from,roll);
    return Test(roll,Op(inclusive?"le":"lt",roll,probability,"通过概率判定"),"触发追击");
  }
  BlueprintNode StartProc(BlueprintNode from,int frames,int step=0){
    var cooldown=TimerStatus("追击间隔",frames);
    if(step!=0)g.Data(Flat(frames,step,"追击冷却帧"),cooldown,"duration");
    g.Wire(from,cooldown);return cooldown;
  }
  internal void DirectProc(bool weak){
    var from=Own("damage",weak,All(weak?Event("weakPoint"):Tag("normal"),Ready("追击间隔")));
    var follow=FollowUp(weak?"信使":"钺矛","untyped",weak?Flat(1,.25,"攻击力倍率"):Flat(1.6,.4,"攻击力倍率"),
      null,"victim",1,strike:weak?"pierce":null,weak:weak);
    g.Wire(StartProc(from,600),follow);
  }
  internal void Fillet(bool bow){
    if(bow)Define(ModSignature.Panel,"cd",Refined(20,5,"暴击伤害"));
    var ready=Own("damage",true,Ready("追击间隔"));
    var roll=Chance(ready,bow?Refined(60,10,"触发概率"):Percent(50,"触发概率"),true);
    var valid=Test(roll,Op("gt",Event("field.amount"),g.Const(0),"本击实际造成伤害"),"排除零伤害");
    var strike=FollowUp(bow?"天空之翼":"吃虎鱼刀","weapon",bow?Number(1.25,"攻击力倍率"):Flat(2.4,.4,"攻击力倍率"),
      null,bow?"target":"victim",bow?3:1,strike:bow?"pierce":null);
    g.Wire(StartProc(valid,bow?240:900,bow?-30:-60),strike);
  }
  internal void AreaLife(string name){
    var trigger=Own("damage",true,Ready("追击间隔"));
    var flat=Op("multiply",Actor("maxHP"),Refined(40,10,"生命值折算比例"),"生命值倍率伤害");
    g.Wire(StartProc(trigger,900),FollowUp(name,"weapon",null,flat,"target",3));
  }
  internal void Icicle(string name,bool archaic){
    var trigger=Own("damage",true,All(Ready("追击间隔"),Tag("normal","charge")));
    var roll=Chance(trigger,archaic?Percent(50,"触发概率"):Refined(60,10,"触发概率"));
    var scale=archaic?Flat(2.4,.6,"攻击力倍率"):
      When(Op("or",Aura("cryo"),Enemy("frozen"),"敌人受冰元素影响"),Flat(2,.4,"冰元素影响下倍率"),Flat(.8,.15,"通常倍率"),"冰晶伤害倍率");
    g.Wire(StartProc(roll,archaic?900:600),FollowUp(name,"weapon",scale,null,"target",3));
  }
  internal void SeaLord(){
    Attack("dmg%",12,3,Tag("burst"),"爆发伤害加成");
    var trigger=Own("damage",true,All(Tag("burst"),Ready("追击间隔")));
    g.Wire(StartProc(trigger,900),FollowUp("衔珠海皇","weapon",Flat(1,.25,"攻击力倍率"),null,"target",3));
  }
  internal void Isshin(){
    var trigger=Own("damage",true,All(Tag("normal","charge","plunge"),Ready("追击间隔")));
    var gain=Timed(StartProc(trigger,480),"攻击力提升",480,ModSignature.Panel,"atk%",Percent(15,"攻击力加成"));
    g.Wire(gain,FollowUp("笼钓瓶一心","weapon",Number(1.8,"攻击力倍率"),null,"target",3));
  }
  internal void Debate(){
    const string window="战技强化";
    g.Chain(Own("skill",true),TimerStatus("追击间隔",0),TimerStatus(window,900));
    var hit=Own("damage",true,All(All(ActiveStatus(window),Ready("追击间隔")),Tag("normal","charge")));
    g.Wire(StartProc(hit,180),FollowUp("以理服人","weapon",Flat(.6,.15,"攻击力倍率"),null,"target",3));
  }
  internal void Flute(){
    const string notes="和弦层数",memory="和弦持续";
    g.Resource(notes,100,0,false);
    var hit=Own("damage",true,All(Tag("normal","charge"),Ready("追击间隔")));
    var expired=Test(StartProc(hit,30),Ready(memory),"和弦是否过期");
    var add=g.Add(notes,1);
    g.Chain(expired,g.Set(notes,0),add);g.Wire(expired,add,"in","else");
    var refresh=TimerStatus(memory,1800);g.Wire(add,refresh);
    var full=Test(refresh,Op("ge",g.Get(notes),Number(5,"触发所需和弦"),"和弦数足够"),"奏响和弦");
    g.Chain(full,g.Set(notes,0),TimerStatus(memory,0),FollowUp("笛剑","weapon",Flat(1,.25,"攻击力倍率"),null,"target",4));
    g.Observe(notes,When(ActiveStatus(memory),g.Get(notes),g.Const(0),"未失效的和弦"));
  }
  internal void Aquila(){
    Define(ModSignature.Panel,"atk%",Refined(20,5,"提高攻击力"));
    var trigger=StartProc(Own("hurt",false,Ready("追击间隔")),900);
    var damage=FollowUp("风鹰剑","weapon",Flat(2,.3,"攻击力倍率"),null,"owner",6);
    var amount=Op("multiply",Actor("atk"),Refined(100,15,"治疗攻击力倍率"),"基础治疗量");
    g.Chain(trigger,damage,g.Cmd("skillHealScaled","回复生命值","风鹰剑",value:amount,configure:n=>n.Who="active"));
  }
  internal void Sling(){
    var melee=All(Actor("characterKey","tartaglia"),Tag("slash"));
    var special=All(Actor("characterKey","chasca"),Tag("nightsoul"));
    var blocked=Op("or",melee,special,"近战斩击或特殊夜魂攻击");
    var ok=All(Tag("normal","charge"),Op("not",blocked,null,"可以触发弹弓"));
    var close=Op("le",Event("travelFrames"),Number(18,"飞行帧数上限"),"飞行未超时");
    var amount=When(close,Refined(36,6,"近距离增伤"),Percent(-10,"超出飞行时长后增伤"),"飞行时间判定");
    Define(ModSignature.Attack,"dmg%",AsPercent(amount),ok,true);
  }
}

static partial class AtomicCatalog {
  static void ProcWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=false)=>
      add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    Weapon("halberd","普通攻击命中后追加一次单体伤害",a=>a.DirectProc(false));
    Weapon("messenger","命中弱点后追加穿刺伤害，继承弱点命中",a=>a.DirectProc(true));
    Weapon("filletblade","命中后概率对原目标造成额外伤害",a=>a.Fillet(false));
    Weapon("skywardharp","暴击伤害提高，命中时概率追加范围穿刺伤害",a=>a.Fillet(true),true);
    Weapon("ashgravendrinkinghorn","命中后按生命值上限造成物理范围伤害",a=>a.AreaLife("苍纹角杯"));
    Weapon("sequenceofsolitude","命中后按生命值上限造成物理范围伤害",a=>a.AreaLife("冷寂迸音"));
    Weapon("prototypearchaic","普通攻击与重击命中时概率追加范围伤害",a=>a.Icicle("试作古华",true));
    Weapon("luxurioussealord","提高爆发伤害，爆发命中后追加范围伤害",a=>a.SeaLord(),true);
    Weapon("kagotsurubeisshin","普通攻击、重击或下落攻击命中后提高攻击力并追加范围伤害",a=>a.Isshin());
    Weapon("debateclub","战技后普攻和重击触发范围追击，再次施放重置间隔",a=>a.Debate());
    Weapon("theflute","命中积攒和弦，刷新持续时间，满层消耗并造成范围伤害",a=>a.Flute());
    foreach(var (id,name) in new[]{("dragonspinespear","龙脊长枪"),("snowtombedstarsilver","雪葬的星银"),("frostbearer","忍冬之果")})
      Weapon(id,"普通攻击与重击触发冰晶，受冰元素影响时提高物理伤害倍率",a=>a.Icicle(name,false));
    Weapon("aquilafavonia","攻击力提高，受击时造成范围伤害并回复生命值",a=>a.Aquila(),true);
    Weapon("slingshot","普通攻击与重击按飞行时间增减伤害，排除近战斩击与指定夜魂攻击",a=>a.Sling(),true);
  }
}
