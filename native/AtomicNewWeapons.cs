namespace Rotation;

sealed partial class AtomicEffects {
  // Weapon and reaction cooldowns run on the simulation clock.
  BlueprintNode RealTimeStatus(string name,int frames)=>g.Cmd("skillStatus",name,name,configure:n=>{n.Hitlag=false;n.Duration=frames;});

  // Match the half-open windows used by the weapon simulator.
  BlueprintNode TimeLeft(string key)=>Op("gt",g.Query("status",key,key+"剩余帧数"),g.Const(0),key+"有效");
  BlueprintNode Recovered(string key)=>Op("not",TimeLeft(key),null,key+"已结束");

  internal void Silverdawn(){
    const string gift="白冕的遗礼",count="延长次数",lockout="遗礼延长间隔",icd="银昼回能冷却";
    g.Resource(count,8,0,false);
    var active=TimeLeft(gift);
    var casts=RealTimeStatus(gift,360);
    g.Wire(Own("skill",true),casts);g.Wire(Own("burst",true),casts);
    g.Chain(casts,g.Set(count,0),RealTimeStatus(lockout,0));
    Define(ModSignature.Panel,"atk%",Refined(40,12,"攻击力"),active,true);
    var critical=Refined(40,12,"星烁反应暴击伤害");
    Define(ModSignature.Attack,"cd",critical,All(active,Tag("stellarconduct","stellarswirl")),true);
    Define(ModSignature.Contributor,"cd",critical,All(active,Tag("reactionstellarswirl")),true);

    var reaction=Own("reaction",false,Reactions("stellarconduct","stellarswirl"));
    var damage=Test(DamageByHolder(out _,false),Tag("stellar"),"造成星烁反应伤害");
    var effects=g.N("skillSequence","先回能，再检查延长");
    g.Wire(reaction,effects);g.Wire(damage,effects);
    var ready=g.N("equipBranch","银昼回能就绪");
    g.Wire(effects,ready,"in","first");g.Data(Recovered(icd),ready,"test");
    g.Chain(ready,RealTimeStatus(icd,1080),g.Cmd("skillEnergy","恢复元素能量","银昼",value:Flat(10,.5,"回能点数")));
    var room=Op("lt",g.Get(count),Number(8,"最多延长次数"),"未达到上限");
    var extend=Test(effects,All(active,All(room,Recovered(lockout))),"白冕的遗礼可以延长");
    var refresh=g.Cmd("skillExtend","延长白冕的遗礼",gift,configure:n=>n.Duration=180);
    g.Data(Number(180,"延长帧数"),refresh,"duration");
    g.Chain(extend,RealTimeStatus(lockout,6),g.Add(count,1),refresh);
    g.Observe("白冕的遗礼·延长次数",When(active,g.Get(count),g.Const(0),"当前延长次数"));
  }

  internal void SpringTide(){
    const string rhythm="侍者的律准",strong="律准强化",trigger="强化命中帧";
    g.Resource(strong,1,0,false);g.Resource(trigger,36000,0,false);
    var active=TimeLeft(rhythm);
    var power=Op("gt",g.Get(strong),g.Const(0),"律准已强化");
    var empowered=All(active,power);
    var attack=Refined(16,4,"攻击力");
    Define(ModSignature.Panel,"atk%",attack);
    Define(ModSignature.Panel,"atk%",attack,empowered,true);
    var pulse=Own("hit",false,ElementHit("electro"));
    var reset=Test(pulse,Recovered(rhythm),"旧律准结束后重新累计");
    var start=RealTimeStatus(rhythm,900);
    g.Chain(reset,g.Set(strong,0),start);g.Wire(reset,start,"in","else");
    var boost=g.N("skillSequence","先强化，再更新队伍增益");
    g.Wire(start,boost);
    var amplify=g.N("equipBranch","星超导命中立即强化");
    g.Wire(boost,amplify,"in","first");
    g.Data(All(Tag("stellarconduct"),Op("not",power,null,"未强化")),amplify,"test");
    g.Chain(amplify,g.Write(trigger,Event("frame")),g.Set(strong,1));
    var reaction=Own("reaction",false,All(Reactions("stellarconduct"),active));
    g.Wire(reaction,g.Set(strong,1));
    var first=All(Tag("stellarconduct"),Op("eq",g.Get(trigger),Event("frame"),"命中时才获得额外攻击力"));
    Define(ModSignature.Attack,"atk%",attack,All(empowered,first),true);
    var bonus=Refined(20,5,"前台角色星超导增伤");
    var scale=When(power,g.Const(2),g.Const(1),"强化时翻倍");
    var value=AsPercent(Op("multiply",bonus,scale,"实际加成"));
    var onField=g.N("property","修正接收者处于前台",n=>n.Text="isActive");
    g.Wire(Event("effectTarget"),onField,"object","value");
    var effect=ReactionBonus("stellarconduct","前台星超导增伤",value,onField,true);
    var buff=Grant(rhythm,900,1,("星超导",effect));
    buff.Hitlag=false;
    g.Wire(g.N("objects","队伍中的所有角色",n=>n.Text="team"),buff,"objects","objects");
    g.Wire(boost,buff);
    g.Observe(rhythm,When(active,scale,g.Const(0),"律准状态"));
  }

  internal void Lionfang(){
    const string boost="焕生星火",cd="焕生星火触发冷却";
    g.Resource(boost,1,0,false);
    var lit=Op("gt",g.Get(boost),g.Const(0),"已取得焕生星火");
    var first=g.N("skillCycle","后台累计五秒",n=>{n.Text="replace";n.Delay=300;n.Num=300;n.Max=1;n.Duration=0;});
    var last=g.N("skillCycle","上场后保留十秒",n=>{n.Text="replace";n.Delay=600;n.Num=600;n.Max=1;n.Duration=0;});
    var leave=Own("swapOut");
    var enter=Own("swapIn");
    g.Wire(Test(Listen("begin"),Op("not",Actor("isActive"),null,"开局在后台"),"后台起计"),first);

    g.Wire(first,g.Set(boost,1),"in","pulse");
    g.Wire(last,g.Set(boost,0),"in","pulse");
    BlueprintNode Stop(BlueprintNode from,BlueprintNode cycle,string label){
      var steps=g.N("skillSequence","先尝试停止旧计时，再处理切换");
      var stop=g.N("skillStopCycle",label);g.Wire(cycle,stop,"slot","ref");
      g.Wire(from,steps);g.Wire(steps,stop,"in","first");return steps;
    }
    g.Wire(Stop(leave,last,"切出停止移除倒计时"),first);
    var arrived=Stop(enter,first,"切入停止后台计时");
    Define(ModSignature.Panel,"atk%",Refined(20,5,"焕生星火攻击力"),lit,true);
    var proc=Test(arrived,lit,"带焕生星火上场");
    g.Wire(proc,last);
    var strike=FollowUp("炎烈狮牙 · 焕生星火","weapon",Flat(2.8,.7,"范围伤害倍率"),null,"owner",4.5,delay:0);
    StrikeNodes.Show(strike,"blunt");g.Wire(StrikePart("skillBlunt","钝击"),strike,"blunt","setting");
    g.Chain(Test(last,Recovered(cd),"范围伤害就绪"),RealTimeStatus(cd,840),strike);
    g.Observe(boost,g.Get(boost));
  }
}
