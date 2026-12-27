namespace Rotation;

// Four-piece thresholds. The two-piece source can be edited or disabled
// independently. A new event filter always sees the address of its owner.
sealed partial class AtomicEffects {
  BlueprintNode Reactions(params string[] keys)=>Any(keys.Select(key=>g.N("eventKey",StackOptions.Reactions[key],n=>n.Key=key)));
  void React(string tags,string name,double percent){
    var def=ReactionBonus(tags,name,Percent(percent,name));
    g.Wire(def,bind,ModifierNodes.AddSlot(bind,name),"effect");
  }
  internal void Marechaussee(){
    var trigger=RefreshLayers("生命值变化",3,300,Own("drain",true),
      layers=>AsPercent(Op("multiply",Percent(12,"每层暴击率"),layers,"叠层暴击率")),"cr");
    g.Wire(Own("hurt",true),trigger);
    var real=Op("subtract",Event("field.amount"),Event("field.overheal"),"扣除溢出治疗");
    var self=FromEvent("isSelf","持有者接受治疗",null,"target");
    var active=FromEvent("isActive","治疗对象在场",null,"target");
    var changed=Op("gt",real,g.Const(1e-9,"治疗有效门槛"),"实际生命值增加");
    g.Wire(Test(Listen("heal"),All(All(self,active),changed),"场上持有者获得有效治疗"),trigger);
  }
  internal void Whimsy()=>RefreshLayers("生命之契变化",3,360,Own("hpDebt"),
    layers=>AsPercent(Op("multiply",Percent(18,"每层增伤"),layers,"叠层增伤")),"dmg%");
  internal void Obsidian(){
    const string cd="夜魂消耗触发冷却",consumed="累计消耗的夜魂值";
    g.Resource(consumed,10000,0,false).Real=true;
    var add=g.Change(consumed,Event("field.amount"));
    var enough=Op("ge",g.Get(consumed),Number(1,"夜魂消耗门槛"),"累计消耗足够");
    g.Wire(Own("nightsoulConsume",true,Ready(cd)),add);
    var start=TimerStatus(cd,60);
    g.Chain(Test(add,enough,"达到消耗门槛"),g.Set(consumed,0),start);
    Timed(start,"夜魂消耗增益",360,ModSignature.Panel,"cr",Percent(40,"暴击率"));
  }
  internal void Gilded(){
    const string cd="反应后冷却";
    var total=Team("count","element","队伍人数");
    var same=Team("sum","sameElement","同元素人数（含持有者）");
    var sameOthers=Op("subtract",same,g.Const(1),"同元素队友");
    var other=Op("subtract",total,same,"异元素队友");
    var em=AsAmount(Op("multiply",other,Number(50,"每名异元素队友提供精通"),"精通加成"));
    var atk=AsPercent(Op("multiply",sameOthers,Percent(14,"每名同元素队友提供攻击力"),"攻击力加成"));
    var buff=Grant("反应后按队友元素强化",480,1,
      ("攻击力",Definition(ModSignature.Panel,"atk%",atk,null,false)),
      ("元素精通",Definition(ModSignature.Panel,"em",em,null,false)));
    g.Chain(Own("reaction",false,Ready(cd)),TimerStatus(cd,480),buff);
  }
  internal void Gambler(){
    const string cd="击败冷却";
    var start=TimerStatus(cd,900);
    g.Data(Number(900,"触发冷却帧"),start,"duration");
    g.Chain(Own("defeat",true,Ready(cd)),g.Cmd("skillResetCD","重置战技冷却","skill"),start);
  }
  internal void RisingWinds(){
    var damage=Own("damage",false,Tag("normal","charge","skill","hold","burst"));
    var atk=Definition(ModSignature.Panel,"atk%",Percent(25,"攻击力提升"),null,false);
    var crit=Definition(ModSignature.Panel,"cr",Percent(20,"魔导角色额外暴击率"),Actor("hexerei"),false);
    g.Wire(damage,Grant("命中增益",360,1,("攻击力",atk),("魔导暴击率",crit)));
  }
  internal void Reminiscence(){
    const string cd="注连触发冷却";
    var energy=Number(15,"消耗元素能量");
    var enough=Op("ge",Actor("energy"),energy,"现有能量足够");
    var ready=TimerStatus(cd,600);
    g.Wire(Own("skill",true,All(Ready(cd),enough)),ready);
    var buff=Timed(ready,"普通攻击、重击和下落攻击增伤",600,ModSignature.Attack,"dmg%",Percent(50,"伤害加成"),Tag("normal","charge","plunge"));
    var consume=g.Cmd("skillEnergy","消耗能量","追忆之注连",value:Op("subtract",g.Const(0),energy,"扣除点数"));
    g.Wire(buff,g.Timer(10,"战技后延迟扣除",consume));
  }
  internal void Desert(){
    var from=Own("damage",false,Tag("charge"));
    var normal=Op("gt",g.Query("normalState"),g.Const(0),"角色正在普通攻击");
    var speed=Definition(ModSignature.Panel,"atkspd%",Percent(10,"普通攻击速度"),normal,false);
    var dmg=Definition(ModSignature.Attack,"dmg%",Percent(40,"伤害加成"),Tag("normal","charge","plunge"),false);
    g.Wire(from,Grant("重击命中后强化",900,1,("普通攻击速度",speed),("普通攻击、重击和下落攻击",dmg)));
  }
  internal void PaleFlame(){
    const string cd="叠层间隔";
    var eligible=All(Tag("skill","hold"),Ready(cd));
    RefreshLayers("战技命中叠层",2,420,Own("damage",true,eligible),count=>{
      var active=Op("gt",g.Query("status","叠层持续","剩余帧"),g.Const(0),"叠层未到期");
      Define(ModSignature.Panel,"phys%",Percent(25,"满层额外物理伤害加成"),
        All(active,Op("ge",count,Number(2,"额外加成所需层数"),"叠层足够")));
      return AsPercent(Op("multiply",Percent(9,"每层攻击力"),count,"累计攻击力"));
    },"atk%",cooldown:TimerStatus(cd,18));
  }
  internal void Nymph(){
    var from=Own("damage",true);
    BlueprintNode previous=null;
    BlueprintNode Check(string key,params string[] tags){
      var test=g.N("equipBranch","检查"+key);
      g.Data(Tag(tags),test,"test");
      if(previous==null)g.Wire(from,test);
      else g.Wire(previous,test,"in","else");
      previous=test;
      g.Wire(test,TimerStatus(key,480));
      return g.Query("hasStatus",key,key+"层");
    }
    var states=new[]{Check("普通攻击","normal"),Check("重击","charge"),Check("下落攻击","plunge"),
      Check("元素战技","skill","hold"),Check("元素爆发","burst")};
    var sum=states.Aggregate((a,b)=>Op("add",a,b,"不同类型的层数"));
    var first=Op("ge",sum,g.Const(1),"有一层");
    var second=Op("ge",sum,g.Const(2),"有两层");
    var third=Op("ge",sum,g.Const(3),"至少三层");
    void Bonus(string stat,double one,double two,double three){
      var name=BlueprintPane.StatName(stat);
      var high=When(third,Percent(three,"三层"+name),Percent(two,"两层"+name),"选择高层收益");
      var chosen=When(second,high,Percent(one,"一层"+name),"按层数选择");
      Define(ModSignature.Panel,stat,AsPercent(chosen),first,true);
    }
    Bonus("atk%",7,16,25);Bonus("hydro%",4,9,15);
  }
}

sealed partial class AtomicEffects {
  internal void Witch(){
    React("overload,burning,burgeon","超载、燃烧和烈绽放",40);
    React("amped","蒸发和融化",15);
    RefreshLayers("战技后火元素伤害提升",3,600,Own("skill",true),
      count=>AsPercent(Op("multiply",Percent(7.5,"每层火元素伤害加成"),count,"叠层增伤")),"pyro%");
  }
  internal void Thunder(){
    const string cd="触发间隔";
    React("overload,electrocharged,superconduct,hyperbloom","超载、感电、超导、超绽放",40);
    React("aggravate","超激化",20);
    React("lunarcharged,directlunarcharged,stellarconduct","月感电与直接星超导",20);
    var matches=Reactions("overload","electrocharged","lunarcharged","superconduct","stellarconduct","hyperbloom","quicken","aggravate");
    g.Chain(Own("reaction",true,All(matches,Ready(cd))),TimerStatus(cd,48),
      g.Cmd("skillReduce","缩短元素战技冷却","skill",value:Number(60,"冷却缩短帧")));
  }
  internal void Scarlet(){
    var crit=Definition(ModSignature.Panel,"cr",Percent(16,"暴击率"),null,false);
    var damage=ReactionBonus("reactionstellarswirl,stellarswirl","星扩散",Percent(40,"星扩散伤害加成"));
    g.Wire(Own("reaction",false,Reactions("stellarswirl")),
      Grant("触发星扩散后",600,1,("暴击率",crit),("星扩散",damage)));
  }
  internal void Furnace(){
    var atk=Timed(Own("reaction",false,Reactions("stellarconduct","stellarswirl")),
      "星反应增益",720,ModSignature.Panel,"atk%",Percent(12,"攻击力"));
    g.Wire(Own("damage",false,Tag("stellar")),atk);
    var damage=ReactionBonus("stellar","全队星反应",Percent(50,"全队星反应伤害加成"));
    var buff=Grant("全队星反应增益",720,1,("星反应",damage));
    g.Wire(g.N("objects","全队",n=>n.Text="team"),buff,"objects","objects");
    ReplaceShared(buff,"furnace-4pc-react");
    g.Wire(atk,buff);
  }
  internal void Aubade(){
    const string window="切入保留";
    AfterTeamReady();
    g.Wire(Own("swapIn"),TimerStatus(window,180));
    g.Wire(Own("swapOut"),TimerStatus(window,0));
    var back=g.Op("not",Actor("isActive"),null,"持有者在后台");
    var recent=Op("gt",g.Query("hasStatus",window,"保留中"),g.Const(0),"刚切入前台");
    var active=Op("or",back,recent,"后台或刚切入");
    var high=Op("ge",Team("sum","moonsign","全队月兆等级"),Number(2,"满辉门槛"),"已满辉");
    var more=When(high,Percent(40,"满辉追加加成"),g.Const(0),"满辉时额外提高");
    var value=AsPercent(Op("add",Percent(20,"月反应加成"),more,"月反应伤害加成"));
    var def=ReactionBonus("lunarcharged,directlunarcharged,lunarbloom,lunarcrystallize,directlunarcrystallize","月反应",value,active);
    g.Wire(def,bind,ModifierNodes.AddSlot(bind,"月反应"),"effect");
  }
  internal void Deepwood(){
    var valid=Tag("skill","hold","burst");
    var debuff=g.Cmd("skillResist","降低对应敌人的草元素抗性","dm-4pc",value:Number(-.30,"草元素抗性变化量"),
      configure:n=>{n.Element="dendro";n.Duration=480;n.Hitlag=true;n.PublicKey=true;});
    g.Wire(g.N("objects","本击实际目标",n=>n.Text="target"),debuff,"objects","objects");
    g.Wire(Own("damage",false,valid),debuff);
  }
  internal void ReplaceShared(BlueprintNode buff,string key){
    buff.UniqueStatus=key;buff.ReplaceClaim=true;
  }
  internal void Instructor(){
    var buff=Timed(Own("reaction",true),"全队精通",480,ModSignature.Panel,"em",AsAmount(Number(120,"元素精通")),target:"team");
    ReplaceShared(buff,"instructor-4pc");
  }
}
