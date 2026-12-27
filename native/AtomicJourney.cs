namespace Rotation;

sealed partial class AtomicActors {
  // Each attunement supplies its own public charge group and event graph.
  const string BladeChosen="本次真月重击",BladeTimer="真月重击冷却帧",WaterPaid="水狱消耗生命值",
    StormLoot="丰穰勾玉 · 拾取序号",StormNumber="丰穰勾玉 · 本次拾取数",WindLock="风旋 · 暂停获取晨风之刃";
  static readonly string[] BladeColors=["pyro","hydro","cryo","electro"];
  static string WindBladePoint(string e)=>e switch{"pyro"=>"晨风之刃 · 火","hydro"=>"晨风之刃 · 水","cryo"=>"晨风之刃 · 冰",_=>"晨风之刃 · 雷"};
  (string name,string action,int cap,double amount) JourneyData()=>id[6..] switch{
    "anemo"=>("晨风之刃","风旋",4,.6),"geo"=>("古岩之刃","岩坠",3,1.2),
    "electro"=>("万雷之刃","雷岚",3,1),"dendro"=>("兰草之刃","草惠",3,.8),
    "hydro"=>("众水之刃","水狱",3,1.5),"pyro"=>("圣火之刃","火噬",2,2),
    _=>throw new InvalidOperationException("此形态采用独立技能图")
  };
  static void StormVars(SkillCanvas g){
    g.Resource(StormLoot,999999).Exposed=false;
    g.Resource(StormNumber,3).Exposed=false;
  }
  static BlueprintNode TakeAmulets(SkillCanvas g,BlueprintNode number)=>
    Steps(g,g.Write(StormNumber,number),g.Add(StormLoot,1));
  void JourneyEarn(SkillCanvas g,BlueprintNode moon){
    var (name,_,cap,_)=JourneyData();
    g.Resource(name,cap);
    void Collect(string signal,string title,int cooldown=0,string icd=null){
      var ev=Watch(g,signal,title);
      var ok=g.Op("and",moon,g.Op("lt",g.Get(name),g.Const(cap)),"已解锁且未满层");
      if(signal is "hurt" or "heal" or "drain"){
        var delta=ReadField(g,ev,"amount","生命值变化量");
        if(signal=="heal")delta=g.Op("subtract",delta,ReadField(g,ev,"overheal","溢出量"),"实际恢复生命值");
        var threshold=Scale(g,ReadField(g,ev,"maxHP","生命值上限"),.05);
        ok=g.Op("and",ok,g.Op("ge",delta,threshold,"单次至少变化 5%"));
      }
      if(cooldown>0)ok=g.Op("and",ok,g.Op("not",InTime(g,icd)),"获取间隔已过");
      var add=g.Add(name,1);
      g.Chain(ev,g.Test(ok,title+" · 获得一层"),cooldown>0?Steps(g,Status(g,icd,cooldown),add):add);
    }
    switch(id[6..]){
      case "anemo":{
        var ev=Watch(g,"hit","队员的元素攻击命中敌人");
        var acquire=BladeColors.Select(e=>{
          var key=WindBladePoint(e);g.Resource(key,1);
          var ok=AllTrue(g,g.N("eventElement",key,n=>n.Element=e),g.Op("not",Is(g,key)));
          return If(g,ok,"未持有该元素",Steps(g,g.Set(key,1),g.Add(name,1)));
        }).ToArray();
        var gate=AllTrue(g,moon,g.Op("not",InTime(g,WindLock)),Property(g,ev,"isEnemy"));
        g.Chain(ev,g.Test(gate,"风旋期间不重复获得"),ChainParts(g,acquire));
        break;
      }
      case "geo":
        Collect("constructSpawn","生成岩造物",60,"古岩之刃 · 共用获取间隔");
        Collect("shield","获得或替换护盾",60,"古岩之刃 · 共用获取间隔");break;
      case "hydro":
        Collect("heal","生命值恢复",240,"众水之刃 · 获取间隔");
        Collect("drain","主动消耗生命值",240,"众水之刃 · 获取间隔");
        Collect("hurt","受到伤害",240,"众水之刃 · 获取间隔");break;
      case "dendro":
        Collect("dendroCore","草原核生成",240,"兰草之刃 · 草原核间隔");
        Collect("verdantDew","队伍获得草露",240,"兰草之刃 · 草露间隔");break;
      case "electro":
        Collect("burst","队员施放元素爆发");
        StormPickup(g);break;
      case "pyro":
        Collect("nightsoulBurst","队伍触发夜魂迸发");break;
    }
  }
  void JourneyCharge(SkillCanvas root,StepData step){
    var (name,action,cap,_)=JourneyData();
    root.Resource(name,cap);root.Resource(BladeChosen,1,0,false,true);
    root.Observe(name,root.Get(name));root.Observe(BladeTimer,root.Query("status",BladeTimer));
    var g=root.Cue("moon","真实之月 · "+action,0,false,"charged","重击 · 发射");
    var ready=g.Op("and",g.Op("ge",g.Get(name),g.Const(cap==4?2:cap)),g.Op("not",InTime(g,BladeTimer)),"层数足够且重击就绪");
    var spend=new List<BlueprintNode>{g.Set(name,0),g.Set(BladeChosen,1),Status(g,BladeTimer,900)};
    switch(id[6..]){
      case "anemo":{
        int last=step.Hits.Max(h=>h.Delay)+1;
        spend.Add(Status(g,WindLock,last+1));
        foreach(string e in BladeColors){
          var key=WindBladePoint(e);root.Resource(key,1);
          var cut=BladeExtra(g,key+" · 剑风",e,.5,last,2.2);
          spend.Add(If(g,Is(g,key),"消耗"+key,Steps(g,g.Set(key,0),cut)));
        }
        break;
      }
      case "electro":StormVars(root);break;
      case "dendro":
        foreach(int f in new[]{240,480})spend.Add(BladeExtra(g,"草惠 · 蔓草莲台", "dendro",1.2,f,3));
        break;
      case "hydro":{
        root.Resource(WaterPaid,1,0,false,true);
        var high=g.Op("ge",new AtomicEffects(g).Actor("hpRatio"),g.Const(.5),"生命值不低于一半");
        var hp=g.Cmd("skillDrain","消耗 10% 生命值","重击 · 水狱",value:Scale(g,g.Query("hp"),.1),configure:n=>n.Who="self");
        spend.Add(If(g,high,"水狱 · 消耗生命值强化",Steps(g,g.Set(WaterPaid,1),hp)));
        break;
      }
    }
    If(g,ready,"转为重击 · "+action,ChainParts(g,[..spend]));
  }
  BlueprintNode BladeExtra(SkillCanvas g,string label,string element,double factor,int delay,double radius,bool target=false){
    var h=new HitData(element,"none","none","circle",target?"target":"owner",0,delay,delay,0,0,0,0,
      radius,0,360,0,0,0,1,[],false,false,false,false) with{NoInfusion=true};
    return ActionHit(g,label,h,"charge",label,rate:g.Const(factor),keepCallbacks:true);
  }
  BlueprintNode JourneyStrike(SkillCanvas g,BlueprintNode normal,HitData h,TimingOffsets adjust,int index){
    var (_,name,_,scale)=JourneyData();
    var element=id[6..];
    var special=h with{Element=element,NoInfusion=true,Nightsoul=element=="pyro",ICD="pair",IcdTag="TravelerEnhancedCA",IcdGroup="Default"};
    var gain=g.Const(scale,"真月重击 · 追加倍率");
    if(element=="hydro")gain=g.Op("add",gain,g.Get(WaterPaid),"消耗生命值时再加 100%");
    var rate=g.Op("add",g.N("talent","原重击倍率",n=>n.Table=[..h.Rate]),gain);
    var strike=ActionHit(g,"重击 · "+name,special,"charge",name,adjust,index,rate:rate);
    if(element is "geo" or "hydro" or "electro"){
      const string once="真月重击 · 本次已经命中";
      var first=g.Op("not",InTime(g,once));
      BlueprintNode effect;
      if(element=="geo"){
        var strength=g.N("constructMod","全队护盾强效提升",n=>ModSignature.Select(n,ModSignature.Shield));
        g.Data(new AtomicEffects(g).Percent(20,"护盾强效 20%"),strength);
        effect=g.N("bindMod","岩坠 · 全队护盾强效",n=>{n.Text="timer";n.Duration=900;n.Key="岩坠";n.Who="team";n.Allowed=[];});
        g.Wire(strength,effect,ModifierNodes.AddSlot(effect,"护盾强效"),"effect");
      }else if(element=="hydro"){
        first=g.Op("and",first,g.Op("not",Is(g,WaterPaid)),"起手时生命值低于一半");
        effect=g.Cmd("skillHealPercent","回复 25% 生命值","重击 · 水狱",.25,configure:n=>n.Who="self");
      }else{
        effect=BladeExtra(g,"雷岚 · 落雷","electro",2,180,2.5,true);
        FirstResponse(g,effect,TakeAmulets(g,g.Const(1,"丰穰勾玉一枚")));
      }
      g.Respond(strike,"contact",If(g,first,"首个目标触发一次",Steps(g,Status(g,once,600),effect)));
    }
    return If(g,Is(g,BladeChosen),"重击 · "+name,strike,normal);
  }
}
