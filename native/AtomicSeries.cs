namespace Rotation;

// Families share the authoring recipe. Each created item owns a fresh set
// of ordinary inputs, listeners, state and effects, including its cooldowns.
sealed partial class AtomicEffects {
  BlueprintNode Ready(string key)=>Op("eq",g.Query("hasStatus",key,key+"中"),g.Const(0),key+"结束");
  BlueprintNode TimerStatus(string key,int frames)=>g.Cmd("skillStatus","启动"+key,key,
    configure:n=>{n.Hitlag=true;n.Duration=frames;});
  BlueprintNode DamageByHolder(out BlueprintNode ev,bool active=true){
    ev=Listen("damage");
    var valid=g.N("gt","造成伤害");
    g.Wire(ev,valid,"a","field.amount");g.Data(g.Const(0),valid,"b");
    return OwnEvent(ev,active,valid);
  }
  internal void ProcOnDamage(bool wind){
    string cd=wind?"顺风而行冷却":"气定神闲冷却";
    var owner=DamageByHolder(out var damage);
    BlueprintNode eligible;
    if(wind){
      eligible=g.N("and","暴击且冷却完毕");
      g.Wire(damage,eligible,"a","field.crit");g.Data(Ready(cd),eligible,"b");
    }else{
      var cooldown=Op("gt",g.Query("skillCD"),g.Const(0),"元素战技处于冷却中");
      eligible=All(Tag("skill"),All(cooldown,Ready(cd)));
    }
    var roll=g.N("draw","仅在条件满足时抽样",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
    g.Wire(Test(owner,eligible,"可以触发"),roll);
    var success=Test(roll,Op(wind?"le":"lt",roll,Refined(wind?60:40,10,"触发概率"),"抽样通过"),"触发武器效果");
    var duration=Flat(wind?720:1800,wind?-90:-240,"冷却帧");
    if(!wind){
      var high=Op("ge",Rank(),g.Const(3,"从精炼 4 开始"),"达到精炼 4");
      duration=When(high,Flat(1680,-180,"高精炼冷却帧"),duration,"分段冷却");
    }
    var status=TimerStatus(cd,0);g.Data(duration,status,"duration");
    var act=wind?g.Cmd("skillParticle","生成无元素微粒","顺风而行",value:Number(3,"微粒数量"),configure:n=>n.Element="none"):
      g.Cmd("skillResetCD","重置元素战技冷却","skill");
    g.Chain(success,act,status);
  }
  internal void Royal(){
    const string cd="专注间隔";
    var group=g.N("stackGroup","专注",n=>{n.Key="focus";n.Max=5;});
    var count=StackAccess(group,"stackCount","专注层数");
    Define(ModSignature.Panel,"cr",AsPercent(Op("multiply",Refined(8,2,"每层暴击率"),count,"累计暴击率")),null,true);
    var owner=DamageByHolder(out var ev,false);
    var critical=g.N("equipBranch","本次是否暴击");
    g.Wire(owner,critical);g.Wire(ev,critical,"test","field.crit");
    g.Wire(critical,StackAccess(group,"resetStacks","暴击后清空"));
    var ready=g.N("equipBranch","间隔结束后叠层");
    g.Wire(critical,ready,"in","else");g.Data(Ready(cd),ready,"test");
    g.Chain(ready,StackAccess(group,"addStack","获得专注"),TimerStatus(cd,18));
  }
  // Shared duration and independent stacks are different mechanics. Expose
  // both the stack limit and the refresh path in a single editable graph.
  BlueprintNode RefreshLayers(string label,int limit,int duration,BlueprintNode gain,
      Func<BlueprintNode,BlueprintNode> value,string stat,string step=ModSignature.Panel,
      BlueprintNode gate=null,BlueprintNode cooldown=null,Action<BlueprintNode,BlueprintNode> additional=null){
    const string window="叠层持续";
    var group=g.N("stackGroup",label,n=>{n.Key="layers";n.Max=limit;});
    var stacks=StackAccess(group,"stackCount","当前层数");
    var active=Op("gt",g.Query("status",window,"叠层剩余帧"),g.Const(0),"持续时间内");
    Define(step,stat,value(stacks),gate==null?active:All(active,gate),true);
    additional?.Invoke(stacks,active);
    var expired=Test(gain,Ready(window),"过期后重新计数");
    var reset=StackAccess(group,"resetStacks","清除上一轮层数");
    var add=StackAccess(group,"addStack","获得一层");
    g.Chain(expired,reset,add);
    g.Wire(expired,add,"in","else");
    if(cooldown!=null)g.Wire(add,cooldown);
    g.Wire(cooldown??add,TimerStatus(window,duration));
    return expired;
  }
  internal void Majesty(){
    const string cd="叠层间隔";
    var scale=When(Actor("shielded"),Number(2,"受护盾庇护时倍数"),g.Const(1),"实时读取护盾庇护");
    RefreshLayers("金璋皇极",5,480,Own("damage",true,Ready(cd)),stacks=>{
      var values=Op("multiply",Refined(4,1,"每层攻击力"),stacks,"累计攻击力");
      return AsPercent(Op("multiply",values,scale,"护盾庇护下加倍"));
    },"atk%",cooldown:TimerStatus(cd,18));
  }
  internal void IronSting(){
    const string cd="叠层间隔";
    var elemental=g.Op("not",g.N("eventElement","物理伤害",n=>n.Element="physical"),null,"非物理伤害");
    RefreshLayers("元素命中增伤",2,360,Own("damage",true,All(elemental,Ready(cd))),
      count=>AsPercent(Op("multiply",Refined(6,1.5,"每层增伤"),count,"累计增伤")),"dmg%",cooldown:TimerStatus(cd,60));
  }
  internal void Cloudforged()=>RefreshLayers("消耗能量后精通",2,1080,Own("energyLoss"),
    count=>AsAmount(Op("multiply",Flat(40,10,"每层精通"),count,"累计精通")),"em");
  internal void Starglitter()=>RefreshLayers("战技后普攻和重击增伤",2,720,Own("skill",true),
    count=>AsPercent(Op("multiply",Refined(8,2,"每层增伤"),count,"累计增伤")),"dmg%",ModSignature.Attack,Tag("normal","charge"));
  internal void Lithic(){
    AfterTeamReady();
    var count=Team("sum","region","璃月角色人数");count.Stat="liyue";
    void Bonus(string stat,string name,double pct){
      var value=Op("multiply",Refined(pct,1,"每人"+name),count,"全队提供的"+name);
      Define(ModSignature.Panel,stat,AsPercent(value));
    }
    Bonus("atk%","攻击力",7);Bonus("cr","暴击率",3);
  }
}

static partial class AtomicCatalog {
  static void WeaponSeries(Action<Recipe> add){
    void Series(string[] ids,string text,Action<AtomicEffects> build,bool mount=false){
      foreach(string id in ids)add(new("weapon",id,text,false,[new(text,0,build,mount)]));
    }
    Series(["favoniuswarbow","favoniuscodex","favoniusgreatsword","favoniuslance","favoniussword"],
      "前台暴击后按概率生成无元素微粒，精炼缩短冷却",a=>a.ProcOnDamage(true));
    Series(["sacrificialbow","sacrificialfragments","sacrificialgreatsword","sacrificialsword"],
      "前台战技造成伤害后按概率重置已开始的战技冷却",a=>a.ProcOnDamage(false));
    Series(["lithicblade","lithicspear"],"按璃月角色人数提高攻击力与暴击率",a=>a.Lithic(),true);
    Series(["royalbow","royalgreatsword","royalgrimoire","royallongsword","royalspear"],
      "造成伤害后叠加暴击率，暴击时清层",a=>a.Royal(),true);
    Series(["blackcliffagate","blackclifflongsword","blackcliffpole","blackcliffslasher","blackcliffwarbow"],
      "前台击败敌人后提高攻击力，三层独立计时",a=>
        a.Timed(a.Own("defeat",true),"乘胜追击",1800,ModSignature.Panel,"atk%",a.Refined(12,3,"每层攻击力"),count:3));
    foreach(string id in new[]{"memoryofdust","summitshaper","theunforged","vortexvanquisher"})
      add(new("weapon",id,"护盾强效，前台命中叠加攻击力，受护盾庇护时加倍",false,[
        new("护盾强效",0,a=>a.Define(ModSignature.Shield,"",a.Refined(20,5,"护盾强效"))),
        new("命中叠层与护盾加倍",0,a=>a.Majesty())
      ]));
  }
}
