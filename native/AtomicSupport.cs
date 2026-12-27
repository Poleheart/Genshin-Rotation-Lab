namespace Rotation;

sealed partial class AtomicEffects {
  BlueprintNode FromEvent(string field,string name,BlueprintNode signal=null,string port="source"){
    var obj=signal??Event(port);
    var read=g.N("property",name,n=>n.Text=field);
    g.Wire(obj,read,"object",signal==null?"value":port);
    return read;
  }
  internal BlueprintNode Received(string key){
    var ev=Listen(key);
    return Test(ev,FromEvent("isSelf","接收者是持有者",ev,"target"),"持有者收到");
  }
  internal void HealHolder(string signal,string label,double first,double increment){
    var hp=Op("multiply",Actor("maxHP"),Refined(first,increment,"回复比例"),"按生命值上限回复");
    g.Wire(Own(signal,true),g.Cmd("skillHeal","回复持有者生命值",label,value:hp,configure:n=>n.Who="self"));
  }
  internal void HealEnergy(bool received){
    const string cd="回能冷却";
    var from=received?Received("heal"):Own("heal");
    var amount=Flat(8,2,"恢复元素能量");
    g.Chain(Test(from,Ready(cd),"回能就绪"),TimerStatus(cd,600),g.Cmd("skillEnergy","恢复元素能量","治疗回能",value:amount));
  }
  internal void OffFieldBow(){
    var ev=Listen("damage");
    var gate=g.Op("not",FromEvent("isActive","伤害来源在场",ev),null,"来自后台");
    Timed(OwnEvent(ev,false,gate),"后台命中",480,ModSignature.Panel,"atk%",Refined(28,7,"攻击力"));
  }
  internal void SkillToHealth(){
    const string key="战技增益冷却";
    var all=g.N("objects","全队",n=>n.Text="team");
    var hydro=g.N("filterSet","水元素角色",n=>{n.Element="hydro";n.Text="player";n.Status="stable";n.Num=0;});
    var count=g.N("summarize","水元素角色人数",n=>{n.Text="count";n.Key="element";});
    g.Wire(all,hydro,"input","objects");g.Wire(hydro,count,"objects","objects");
    var limited=Op("min",count,Number(2,"有效人数上限"),"有效人数");
    var extra=Op("multiply",limited,Refined(12,3,"每人额外比例"),"队伍额外比例");
    var hp=AsPercent(Op("add",Refined(20,5,"基础比例"),extra,"总生命值加成"));
    var cd=TimerStatus(key,900);
    g.Wire(Own("skill",true,Ready(key)),cd);
    Timed(cd,"乘浪",600,ModSignature.Panel,"hp%",hp);
  }
  internal void ConditionalSword(){
    const string window="战技增益";
    g.Wire(Own("skill",true),TimerStatus(window,720));
    var on=Op("gt",g.Query("status",window,"剩余帧"),g.Const(0),"增益生效中");
    var empty=Op("eq",Actor("energy"),g.Const(0),"没有元素能量");
    var boost=When(empty,Number(2,"无能量时倍数"),g.Const(1),"按当前能量选择");
    Define(ModSignature.Panel,"atk%",AsPercent(Op("multiply",Refined(24,6,"攻击力"),boost,"当前攻击力加成")),on,true);
    Define(ModSignature.Panel,"cd",Refined(40,10,"暴击伤害"),All(on,empty));
  }
  internal void ShieldEnergy(){
    const string cd="护盾回能冷却";
    var from=Own("shield",false,Ready(cd));
    g.Chain(from,TimerStatus(cd,840),g.Cmd("skillEnergy","为创盾者回能","创盾回能",value:Flat(14,1,"回能点数")));
  }
  internal void ShieldTransfer(){
    // The clock is in world frames. The source's hitlag-adjusted status
    // controls the window and a new shield replaces only the sampling cycle.
    const string state="护盾增益",value="攻击力转化增伤";
    AfterTeamReady();bind.Who="team";
    g.Resource(value,10000,0,false).Real=true;
    var unit=Op("divide",NonExtraTotal("atk"),Number(1000,"每档攻击力"),"攻击力折算");
    var raw=Op("multiply",unit,Refined(10,3,"每档增伤"),"按攻击力增伤");
    var amount=Op("min",raw,Refined(26,8,"增伤上限"),"限制增伤");
    var cycle=g.N("skillCycle","每半秒重算",n=>{n.Text="replace";n.Duration=0;n.Num=30;n.Delay=30;n.Max=1200;});
    var active=Op("gt",g.Query("hasStatus",state,"持有者增益状态"),g.Const(0),"增益持续中");
    g.Chain(Own("shield"),TimerStatus(state,1200),g.Write(value,amount),cycle);
    var refresh=g.N("equipBranch","仍在生效期内");
    g.Data(active,refresh,"test");g.Wire(cycle,refresh,"in","pulse");
    g.Wire(refresh,g.Write(value,amount));
    var stop=g.N("skillStopCycle","到期停止采样");
    g.Wire(cycle,stop,"slot","ref");g.Wire(refresh,stop,"in","else");
    var sampled=g.Get(value);
    var front=FromEvent("isActive","本击来自场上角色");
    var magic=FromEvent("hexerei","本击来自魔导角色");
    var discounted=Op("multiply",sampled,Percent(50,"后台魔导收益"),"后台魔导增伤");
    var applied=When(front,sampled,discounted,"按出伤角色选择");
    var gate=All(active,Op("or",front,magic,"场上或魔导角色"));
    Define(ModSignature.Attack,"dmg%",AsPercent(applied),gate,true);
    g.Observe("攻击力转化增伤比例",sampled);
  }
}

static partial class AtomicCatalog {
  static void SupportWeapons(Action<Recipe> add){
    void Weapon(string id,string text,Action<AtomicEffects> action,bool mount=false,bool partial=false)=>
      add(new("weapon",id,text,partial,[new(text,0,action,mount)]));
    void Skill(string id,string stat,double first,double per,int frames,bool movement=false){
      string name=BlueprintPane.StatName(stat);
      Weapon(id,"战技后提高"+name+(movement?"和移动速度":""),a=>{
        var skill=a.Own("skill",true);
        var amount=stat=="em"?a.AsAmount(a.Flat(first,per,name)):a.Refined(first,per,name);
        if(movement)a.WithMovement(skill,"战技后增益",frames,stat,amount,a.Percent(10,"移动速度"));
        else a.Timed(skill,name,frames,ModSignature.Panel,stat,amount);
      });
    }
    Skill("footprintoftherainbow","def%",16,4,900);
    Skill("fluteofezpitzal","def%",16,4,900);
    Skill("tamayurateinoohanashi","atk%",20,5,600,true);
    Skill("etherlightspindlelute","em",100,25,1200);
    Skill("covenantoffrostandsnow","em",120,30,720);
    Weapon("twinnephrite","前台击败敌人后提高攻击力和移动速度",a=>
      a.WithMovement(a.Own("defeat",true),"击败增益",900,"atk%",a.Refined(12,2,"攻击力及移动速度")));
    foreach(string id in new[]{"travelershandysword","otherworldlystory"})
      Weapon(id,"前台接收微粒时回复生命值",a=>a.HealHolder("particle","接收微粒",1,.25));
    foreach(string id in new[]{"whiteirongreatsword","recurvebow"})
      Weapon(id,"前台击败敌人后回复生命值",a=>a.HealHolder("defeat","击败敌人",8,2));
    Weapon("rightfulreward","受到治疗后回能，后台生效",a=>a.HealEnergy(true));
    Weapon("dialoguesofthedesertsages","提供治疗后回能，后台生效",a=>a.HealEnergy(false));
    Weapon("tidalshadow","受到治疗后提高攻击力，后台生效",a=>
      a.Timed(a.Received("heal"),"受治疗提高攻击力",480,ModSignature.Panel,"atk%",a.Refined(24,6,"攻击力")));
    Weapon("songofstillness","受到治疗后提高伤害，后台生效",a=>
      a.Timed(a.Received("heal"),"受治疗提高伤害",480,ModSignature.Panel,"dmg%",a.Refined(16,4,"伤害加成")));
    Weapon("rainbowserpentsrainbow","后台命中时提高攻击力",a=>a.OffFieldBow());
    Weapon("waveridingwhirl","战技后按水元素队员人数提高生命值上限，保留触发冷却",a=>a.SkillToHealth());
    Weapon("azurelight","战技后提高攻击力，元素能量为零时加倍并提高暴击伤害",a=>a.ConditionalSword(),true);
    add(new("weapon","angelosheptades","常驻攻击力，创造护盾后回能，每 30 帧重算场上增伤与后台魔导收益",false,[
      new("常驻攻击力",0,a=>a.Define(ModSignature.Panel,"atk%",a.Refined(12,3,"攻击力"))),
      new("创盾回能",0,a=>a.ShieldEnergy(),false),
      new("创盾增伤与后台魔导",0,a=>a.ShieldTransfer())
    ]));
  }
}
