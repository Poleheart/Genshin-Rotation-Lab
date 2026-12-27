namespace Rotation;

sealed partial class AtomicEffects {
  internal void Then(BlueprintNode from,BlueprintNode to)=>g.Wire(from,to);
  internal BlueprintNode Test(BlueprintNode from,BlueprintNode condition,string title){
    var check=g.N("equipBranch",title);
    g.Wire(from,check);g.Data(condition,check,"test");
    return check;
  }
  // Scope is an explicit test of the event source. Team broadcasts such as
  // Nightsoul Burst can continue using the unfiltered Listen entry.
  internal BlueprintNode Own(string signal,bool active=false,BlueprintNode gate=null){
    return OwnEvent(Listen(signal),active,gate);
  }
  BlueprintNode OwnEvent(BlueprintNode ev,bool active,BlueprintNode gate=null){
    BlueprintNode PropertyOf(string key){
      var p=g.N("property",SharedNodes.Properties[key],n=>n.Text=key);
      g.Wire(ev,p,"object","source");return p;
    }
    var ok=PropertyOf("isSelf");
    if(active)ok=All(ok,PropertyOf("isActive"));
    if(gate!=null)ok=All(ok,gate);
    return Test(ev,ok,active?"前台持有者触发":"持有者触发");
  }
  internal void Thrilling(){
    const string cooldown="handoff";
    var late=Op("lt",g.Query("status",cooldown,"冷却剩余帧"),Number(60,"切回宽限帧"),"进入宽限期");
    g.Wire(Own("swapIn",false,late),g.Cmd("skillStatus","切回时解除最后一秒冷却",cooldown,configure:n=>n.Duration=0));
    var ready=Op("eq",g.Query("hasStatus",cooldown,"交接冷却中"),g.Const(0),"交接就绪");
    var start=g.Cmd("skillStatus","开始交接冷却",cooldown,configure:n=>{n.Duration=1260;n.Hitlag=true;});
    g.Wire(Own("swapOut",false,ready),start);
    var buff=Timed(start,"传承",600,ModSignature.Panel,"atk%",Refined(24,6,"攻击力"),target:"active");
    buff.UniqueStatus="ttds";buff.FrameAligned=true;
  }
  internal void WithMovement(BlueprintNode from,string name,int frames,string stat,BlueprintNode value,BlueprintNode speed=null){
    var first=Definition(ModSignature.Panel,stat,value,null,false);
    var second=Definition(ModSignature.Panel,"movespd%",speed??value,null,false);
    g.Wire(from,Grant(name,frames,1,(BlueprintPane.StatName(stat),first),("移动速度",second)));
  }
  internal BlueprintNode Timed(BlueprintNode from,string name,int frames,string step,string stat,BlueprintNode value,
      BlueprintNode gate=null,int count=1,string target="self",string output="then"){
    var effect=Definition(step,stat,value,gate,false);
    var buff=g.N("createBuff",name,n=>{
      n.Key=name;n.Max=count;n.Duration=frames;n.Num=0;n.Hitlag=true;
      n.Formula=BuffClosure.New();BuffClosure.NameSlot(n.Formula,"first",effect.Name);
    });
    g.Wire(from,buff,"in",output);
    g.Wire(effect,buff,"first","effect");
    if(target!="self")g.Wire(g.N("objects",SharedNodes.Sets[target],n=>n.Text=target),buff,"objects","objects");
    return buff;
  }
}
static partial class AtomicCatalog {
  static void TimedWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build,bool partial=false)=>
      add(new("weapon",id,scope,partial,[new(scope,0,build,false)]));
    void Attribute(string id,string label,string signal,string stat,double first,double per,int frames,bool partial=false)=>
      Weapon(id,label,a=>a.Timed(a.Own(signal),label,frames,ModSignature.Panel,stat,a.Refined(first,per,BlueprintPane.StatName(stat))),partial);
    add(new("weapon","silverdawn","白冕的遗礼、星烁暴击伤害、延长与回能",false,[
      new("致白星的序礼",0,a=>a.Silverdawn())
    ]));
    add(new("weapon","torrentsofspring","雷元素命中、律准强化与前台星超导增伤",false,[
      new("破浪的雷响",0,a=>a.SpringTide())
    ]));
    add(new("weapon","blazinglionfang","后台累计、上场保留攻击力与范围伤害",false,[
      new("共愿的盟誓之歌",0,a=>a.Lionfang())
    ]));
    add(new("weapon","starsealededict","常驻暴击伤害、晶质调合、炬中法度与极星辉域下直接星超导暴击伤害",false,[
      new("常驻暴击伤害",0,a=>a.Define(ModSignature.Panel,"cd",a.Refined(24,6,"暴击伤害"))),
      new("晶质调合与炬中法度",0,a=>a.Edict(),false)
    ]));
    Weapon("thrillingtalesofdragonslayers","切出时提高新前台攻击力，独立触发冷却，同一接收者已有传承时跳过",a=>a.Thrilling());
    Weapon("prototypeamber","元素爆发后每 120 帧自身回能、全队治疗，按各自的命中停顿独立计时，共三次",a=>a.Amber());
    Attribute("windblumeode","元素战技后提高攻击力","skill","atk%",16,4,360);
    Attribute("oathsworneye","元素战技后提高元素充能效率","skill","er",24,6,600);
    Weapon("skyridersword","元素爆发后提高攻击力和移动速度",a=>
      a.WithMovement(a.Own("burst",true),"决心",900,"atk%",a.Refined(12,3,"攻击力及移动速度")));
    Weapon("prototypecrescent","命中弱点后提高攻击力和移动速度",a=>
      a.WithMovement(a.Own("damage",true,a.Event("weakPoint")),"命中弱点",600,"atk%",a.Refined(36,9,"攻击力"),a.Percent(10,"移动速度")));
    add(new("weapon","fleuvecendreferryman","战技暴击率与施放战技后的充能效率",false,[
      new("元素战技暴击率",0,a=>a.Attack("cr",8,2,a.Tag("skill","hold"))),
      new("战技后提高充能效率",0,a=>a.Timed(a.Own("skill"),"提高元素充能效率",300,
        ModSignature.Panel,"er",a.Refined(16,4,"元素充能效率")),false)
    ]));
    add(new("weapon","dodocotales","前台普攻命中后重击增伤，重击命中后提高攻击力",false,[
      new("普攻命中提升重击伤害",0,a=>a.Timed(a.Own("damage",true,a.Tag("normal")),"提高重击伤害",360,
        ModSignature.Attack,"dmg%",a.Refined(16,4,"重击伤害"),a.Tag("charge")),false),
      new("重击命中提高攻击力",0,a=>a.Timed(a.Own("damage",true,a.Tag("charge")),"提高攻击力",360,
        ModSignature.Panel,"atk%",a.Refined(8,2,"攻击力")),false)
    ]));
  }
}
