namespace Rotation;

sealed partial class AtomicEffects {
  // Zero remaining frames can still be active on the inclusive expiry frame.
  BlueprintNode ActiveStatus(string name)=>Op("gt",g.Query("hasStatus",name,name+"状态"),g.Const(0),name+"有效");
  internal void BlackSword(){
    var tags=Tag("normal","charge");
    Attack("dmg%",20,5,tags);
    var damage=Listen("damage");
    var ok=OwnEvent(damage,true,All(tags,Ready("治疗间隔")));
    var crit=g.N("equipBranch","普攻或重击暴击");
    g.Wire(ok,crit);g.Wire(damage,crit,"test","field.crit");
    var healing=g.N("multiply","按本次攻击快照治疗");
    g.Wire(damage,healing,"a","field.snapshotAtk");
    g.Data(Refined(60,10,"攻击力转治疗比例"),healing,"b");
    var heal=g.Cmd("skillHealScaled","恢复持有者生命值","正义",value:healing,configure:n=>n.Who="self");
    g.Chain(crit,heal,TimerStatus("治疗间隔",300));
  }
  internal void Bell(){
    var shield=g.Cmd("skillShield","受击后生成个人护盾","钟剑",
      value:Op("multiply",Actor("maxHP"),Refined(20,3,"生命上限转护盾"),"基础吸收量"),
      configure:n=>{n.Duration=600;n.FollowActive=false;n.ShieldElement="none";n.Who="self";});
    g.Chain(Own("hurt",false,Ready("护盾冷却")),TimerStatus("护盾冷却",2700),shield);
    Define(ModSignature.Panel,"dmg%",Refined(12,3,"护盾庇护下增伤"),Actor("shielded"),true);
  }
  internal void Sprint(bool afterNormal){
    var cost=Definition(ModSignature.Stamina,"",afterNormal?Refined(-14,-2,"冲刺消耗变化"):Percent(-15,"冲刺消耗变化"),null,false);
    cost.Tags="dash";
    if(afterNormal){
      var buff=Grant("普攻后降低冲刺消耗",300,1,("冲刺消耗",cost));buff.Hitlag=false;
      g.Wire(Own("damage",true,Tag("normal")),buff);
      Timed(Own("dash",true),"冲刺后攻击力提升",300,ModSignature.Panel,"atk%",Refined(20,5,"攻击力加成"));
    }else{
      g.Wire(cost,bind,ModifierNodes.AddSlot(bind,"冲刺消耗"),"effect");
      const string remaining="还能追加的命中次数",status="冲刺后强化";
      g.Resource(remaining,10000,0,false);
      g.Chain(Own("dash",true),g.Write(remaining,Number(18,"生效次数上限")),TimerStatus(status,420));
      var gate=All(ActiveStatus(status),Op("gt",g.Get(remaining),g.Const(0),"剩余次数大于零"));
      var amount=Op("multiply",Actor("atk"),Refined(16,4,"攻击力折算比例"),"普攻基础伤害附加值");
      g.Chain(Own("beforeHit",true,All(gate,Tag("normal"))),g.Cmd("skillHitFlat","本次普攻追加",value:amount),g.Add(remaining,-1));
      g.Observe("冲刺强化剩余次数",When(ActiveStatus(status),g.Get(remaining),g.Const(0),"可用次数"));
    }
  }
  internal void Moonglow(){
    Define(ModSignature.Panel,"heal",Refined(10,2.5,"治疗加成"));
    var add=Op("multiply",Actor("maxHP"),Refined(1,.5,"生命值转伤害比例"),"基础伤害附加值");
    g.Wire(Own("beforeHit",false,Tag("normal")),g.Cmd("skillHitFlat","普攻追加伤害",value:add));
    g.Wire(Own("burst",true),TimerStatus("回能窗口",720));
    var gate=All(Tag("normal"),All(ActiveStatus("回能窗口"),Ready("回能间隔")));
    var cd=TimerStatus("回能间隔",6);g.Wire(Own("damage",false,gate),cd);
    RestoreEnergy(cd,.6);
  }
  internal void Crane(){
    var plunge=Tag("plunge");
    var buff=Timed(Own("damage",false,plunge),"全队下落攻击增伤",1200,ModSignature.Attack,"dmg%",
      Refined(28,13,"下落攻击伤害加成"),plunge,target:"team");
    ReplaceShared(buff,"crane-dmg%");
    var hit=Test(Listen("damage"),All(plunge,Ready("回能间隔")),"任一队员下落攻击命中");
    g.Chain(hit,TimerStatus("回能间隔",42),g.Cmd("skillEnergy","为持有者回能","云笈降真要诀",value:Flat(2.5,.25,"每次回能"),configure:n=>n.Who="self"));
  }
  internal void Twilight(){
    const string index="当前形态";
    g.Resource(index,2,0,false);
    var stage=g.Get(index);
    var last=Op("eq",stage,g.Const(2),"已至末档");
    var next=When(last,g.Const(0),Op("add",stage,g.Const(1),"下一个形态"),"三档循环");
    g.Chain(Own("damage",false,Ready("切换间隔")),TimerStatus("切换间隔",420),g.Write(index,next));
    var low=When(Op("eq",stage,g.Const(1),"第二档"),Refined(10,2.5,"第二档增伤"),Refined(6,1.5,"第一档增伤"),"选择前两档");
    Define(ModSignature.Attack,"dmg%",AsPercent(When(last,Refined(14,3.5,"第三档增伤"),low,"当前形态增伤")),null,true);
    g.Observe("当前形态",stage);
  }
  internal void DualStrike(bool bow){
    int frames=bow?300:360;
    var amount=Refined(20,5,"交替攻击伤害加成");
    var magic=bow?Tag("skill","hold"):Tag("skill","hold","burst");
    var normal=Tag("normal");
    BlueprintNode root;
    if(bow){
      root=TimerStatus("命中间隔",2);root.Hitlag=false;
      g.Wire(Own("damage",true,All(Ready("命中间隔"),Op("gt",Event("frame"),g.Const(0),"首帧之后"))),root);
    }else root=Own("damage",true);
    var choice=Test(root,normal,"普攻命中");
    var skill=g.N("equipBranch","技能命中");
    g.Wire(choice,skill,"in","else");g.Data(magic,skill,"test");
    Timed(choice,bow?"提高战技伤害":"提高战技与爆发伤害",frames,ModSignature.Attack,"dmg%",amount,magic);
    Timed(skill,"提高普通攻击伤害",frames,ModSignature.Attack,"dmg%",amount,normal);
  }
  internal void Mountain(){
    var skill=Tag("skill","hold");
    var value=Refined(12,3,"战技伤害加成");
    Define(ModSignature.Attack,"dmg%",value,skill);
    var cast=Listen("skill");
    var other=Op("not",FromEvent("isSelf","施放者是持有者",cast),null,"其他角色施放战技");
    Timed(Test(cast,other,"由其他队员触发"),"额外战技增伤",480,ModSignature.Attack,"dmg%",value,skill);
  }
  internal void Fruitful(){
    var plunge=Tag("plunge");
    Attack("cr",16,4,plunge,"下落攻击暴击率");
    Timed(Own("damage",false,plunge),"下落攻击命中后增伤",600,ModSignature.Attack,"dmg%",Refined(16,4,"伤害加成"),Tag("normal","charge","plunge"));
  }
  internal void Frost(){
    Timed(Own("damage",true,Tag("charge")),"重击命中提高精通",600,ModSignature.Panel,"em",AsAmount(Flat(72,18,"重击提供精通")));
    Timed(Own("damage",true,Tag("skill","hold")),"战技命中提高精通",600,ModSignature.Panel,"em",AsAmount(Flat(48,12,"战技提供精通")));
  }
  internal void Ballad()=>RefreshLayers("普攻或重击命中",3,360,Own("damage",true,All(Tag("normal","charge"),Ready("叠层间隔"))),
    count=>AsPercent(Op("multiply",count,Refined(8,2,"每层普攻增伤"),"叠层普攻增伤")),"dmg%",ModSignature.Attack,Tag("normal"),TimerStatus("叠层间隔",18),
    (count,active)=>Define(ModSignature.Attack,"dmg%",AsPercent(Op("multiply",count,Refined(6,1.5,"每层重击增伤"),"叠层重击增伤")),All(active,Tag("charge")),true));
  internal void Compound()=>RefreshLayers("普攻或重击命中",4,360,Own("damage",true,All(Tag("normal","charge"),Ready("叠层间隔"))),
    count=>AsPercent(Op("multiply",count,Refined(4,1,"每层攻击力"),"叠层攻击力")),"atk%",cooldown:TimerStatus("叠层间隔",18),
    additional:(count,active)=>Define(ModSignature.Panel,"atkspd%",AsPercent(Op("multiply",count,Refined(1.2,.3,"每层攻击速度"),"叠层攻击速度")),active,true));
}

sealed partial class AtomicEffects {
  internal void Emerald(bool pyro){
    var ev=Listen("reaction");
    var related=pyro?Reactions("overload","vaporize","melt","burning","burgeon"):
      Reactions("vaporize","electrocharged","lunarcharged","frozen","bloom","lunarbloom");
    var carried=All(pyro?Reactions("swirl","crystallize"):Reactions("swirl"),MatchElement(ev,"reactedElement",pyro?"pyro":"hydro"));
    var active=Op("or",related,carried,"触发相关元素反应");
    if(pyro)Timed(Test(ev,active,"全队触发火元素相关反应"),"战技增伤",480,ModSignature.Attack,"dmg%",Refined(16,4,"战技伤害加成"),Tag("skill","hold"));
    else Timed(OwnEvent(ev,true,active),"提高攻击力",720,ModSignature.Panel,"atk%",Refined(20,5,"攻击力加成"));
  }
  internal void Mailed(){
    var attack=Definition(ModSignature.Panel,"atk%",Refined(12,3,"攻击力加成"),null,false);
    var em=Definition(ModSignature.Panel,"em",AsAmount(Flat(48,12,"元素精通")),null,false);
    var effect=Grant("战技命中或元素反应后",480,1,("攻击力",attack),("元素精通",em));
    g.Wire(Own("damage",true,Tag("skill","hold")),effect);g.Wire(Own("reaction",true),effect);
  }
  internal void Mare(){
    BlueprintNode bonus=null;
    RefreshLayers("元素反应后叠层",2,600,Own("reaction",true),count=>
      bonus=AsPercent(Op("multiply",count,Refined(8,2,"每层元素伤害"),"元素伤害加成")),"pyro%",
      additional:(_,active)=>{
        foreach(var el in SkillImpact.Elements.Take(7).Where(x=>x!="pyro"))Define(ModSignature.Panel,el+"%",bonus,active,true);
      });
  }
}

static partial class AtomicCatalog {
  static void CombatWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool mount=true)=>
      add(new("weapon",id,scope,false,[new(scope,0,build,mount)]));
    Weapon("theblacksword","普通攻击与重击增伤，暴击时按快照攻击力治疗持有者",a=>a.BlackSword());
    Weapon("thebell","持有者受击生成个人护盾，护盾庇护期间提高伤害",a=>a.Bell());
    Weapon("wineandsong","普通攻击命中降低冲刺消耗，冲刺后提高攻击力",a=>a.Sprint(true),false);
    Weapon("sturdybone","降低冲刺消耗，冲刺后普通攻击按攻击力限次追加伤害",a=>a.Sprint(false));
    Weapon("everlastingmoonglow","治疗加成、按生命值追加普攻伤害，爆发后普攻命中回能",a=>a.Moonglow());
    Weapon("cranesechoingcall","下落攻击命中全队增伤，任意队员下落攻击命中为持有者回能",a=>a.Crane(),false);
    Weapon("fadingtwilight","三档增伤循环切换，在后台也能触发",a=>a.Twilight());
    Weapon("solarpearl","普通攻击和战技、爆发命中相互增伤",a=>a.DualStrike(false),false);
    Weapon("mitternachtswaltz","普通攻击和元素战技命中相互增伤",a=>a.DualStrike(true),false);
    Weapon("mountainbracingbolt","战技增伤，其他队员施放战技后进一步提高",a=>a.Mountain());
    Weapon("fruitfulhook","下落攻击暴击率，命中后普攻、重击和下落攻击增伤",a=>a.Fruitful());
    Weapon("dawningfrost","重击与战技命中分别提高元素精通",a=>a.Frost(),false);
    Weapon("balladoftheboundlessblue","普通攻击与重击命中叠层，分别计算伤害加成",a=>a.Ballad());
    Weapon("compoundbow","普通攻击与重击命中叠加攻击力和攻击速度",a=>a.Compound());
    Weapon("emeraldorb","持有者触发指定水元素相关反应后提高攻击力",a=>a.Emerald(false),false);
    Weapon("earthshaker","全队触发火元素相关反应，持有者战技增伤",a=>a.Emerald(true),false);
    Weapon("mailedflower","战技命中或触发元素反应后提高攻击力、元素精通",a=>a.Mailed(),false);
    Weapon("mappamare","触发元素反应叠加元素伤害加成",a=>a.Mare());
  }
}
