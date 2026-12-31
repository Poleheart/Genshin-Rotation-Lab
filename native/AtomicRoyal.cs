namespace Rotation;

// The seal uses the existing party entry gate, with one renewable timer.
// Both the unreduced bar and the current deadline remain observable.
sealed partial class AtomicActors {
  const string Honor="荣耀",Crown="苍星圣冕",Dawn="永夜将明",Mercy="致新世界",Medal="荣勋",
    Bound="封存",Release="解封战技",Verdict="裁灭已施放段数",RawProgress="按进度计算的封存",Sharing="荣勋转移",
    SealMode="封存其他队员",ArmedSeal="退场触发封存",GrantStart="封存启动次数",StepProgress="已推进的解封点数",
    EndSoon="重算后封存时间",FrostBoost="长按战技倍率提升",StarCrit="慈爱星反应暴伤",
    ExtraCrown="额外凯旋",ExtraDawn="额外裁灭",MedalAll="本击获得全队荣勋",CrownFire="苍星圣冕 · 周期",
    RoyalA1="授予荣勋",RoyalC1="转移后保留荣勋",RoyalC2="星反应强化",RoyalC4="荣勋效力提高",RoyalC6="额外圣敕";
  // These timers use an exclusive deadline, unlike the engine's inclusive status test.
  static BlueprintNode RoyalActive(SkillCanvas g,string name)=>g.Op("gt",g.Query("status",name),g.Const(0),name+"仍有剩余帧");
  static string Donor(int i)=>"转移荣勋的队员 "+i;
  static BlueprintNode RoyalMember(SkillCanvas g,int i)=>g.N("objects","队员 "+i,n=>{n.Text="member";n.Num=i-1;});
  static string Warrant(int i)=>"解封队员 "+i;
  static void RoyalValues(SkillCanvas g){
    foreach(var key in new[]{RoyalA1,RoyalC1,RoyalC2,RoyalC4,RoyalC6,SealMode,ArmedSeal,MedalAll,ExtraCrown,ExtraDawn})g.Resource(key,1);
    g.Resource(GrantStart,999999);g.Resource(StepProgress,999999);g.Resource(Verdict,3);g.Resource(EndSoon,1440);
    for(int i=1;i<=4;i++){g.Resource(Warrant(i),1);g.Resource(Donor(i),1);}
  }
  static BlueprintNode AnyWarrant(SkillCanvas g)=>Enumerable.Range(1,4).Select(i=>Is(g,Warrant(i))).Aggregate((a,b)=>g.Op("or",a,b));
  static BlueprintNode Released(SkillCanvas g)=>AllTrue(g,Is(g,SealMode),RoyalActive(g,Honor),RoyalActive(g,Release),AnyWarrant(g));
  static BlueprintNode RoyalExtra(SkillCanvas g)=>AllTrue(g,RoyalActive(g,Honor),Is(g,ExtraDawn),RoyalActive(g,"六命荣耀"));
  static BlueprintNode RoyalSuccessor(SkillCanvas g)=>g.Op("or",Released(g),RoyalExtra(g),"可施放裁灭");
  static BlueprintNode RoyalEntry(SkillCanvas g)=>AllTrue(g,g.Op("not",Is(g,SealMode)),RoyalActive(g,Release),AnyWarrant(g));
  static BlueprintNode RoyalPower(SkillCanvas g)=>g.Choose(RoyalActive(g,FrostBoost),g.Const(1.3),g.Const(1),"长按后的倍率提升");
  static BlueprintNode LiveTime(SkillCanvas g,string name,BlueprintNode time){
    var start=Status(g,name,1);g.Data(time,start,"duration");return start;
  }
  static BlueprintNode RemoveSeal(SkillCanvas g)=>Slot(g,Bound,g.N("skillOpenGate","解除上场限制"));
  static BlueprintNode ResetRoyal(SkillCanvas g)=>Steps(g,Status(g,Release,0),Status(g,Sharing,0),Status(g,Bound,0),Status(g,RawProgress,0),
    g.Set(Verdict,0),g.Set(Warrant(1),0),g.Set(Warrant(2),0),g.Set(Warrant(3),0),g.Set(Warrant(4),0),g.Set(ArmedSeal,0));
  static void RoyalSeal(SkillCanvas g){
    const string unlockKey="解封截止";
    var unlock=g.Group("liberate","解封并开启八秒战技窗口");
    var shared=Steps(unlock,Status(unlock,Bound,0),Status(unlock,RawProgress,0),Status(unlock,Sharing,480),Status(unlock,Release,480),
      If(unlock,Is(unlock,SealMode),"荣耀下解除额外裁灭",unlock.Set(ExtraDawn,0)));
    Seq(unlock,RemoveSeal(unlock),shared);
    var refresh=g.Group("deadline","更新封存截止帧");
    var length=refresh.Get(EndSoon);
    BlueprintNode Gate(string members){
      var gate=Slot(refresh,Bound,refresh.N("skillGate","封存",n=>{n.Text="replace";n.Duration=1200;}));
      refresh.Data(length,gate,"duration");
      if(members=="self")Target(refresh,gate,members);
      else{
        // The original participants stay fixed even if someone is revived.
        var owner=new AtomicEffects(refresh).Actor("id");
        var roster=Members(refresh,"self");
        for(int i=1;i<=4;i++){
          var selected=RoyalMember(refresh,i);
          refresh.Data(refresh.Choose(Is(refresh,Donor(i)),refresh.Const(i),owner,"已封存队友或自身"),selected,"index");
          var merge=refresh.N("combineSet","加入封存名单",n=>n.Text="union");
          refresh.Wire(roster,merge,"left","objects");refresh.Wire(selected,merge,"right","objects");roster=merge;
        }
        var others=refresh.N("combineSet","移除自己",n=>n.Text="except");
        refresh.Wire(roster,others,"left","objects");Target(refresh,others,"self","right");
        refresh.Wire(others,gate,"objects","objects");
      }
      return gate;
    }
    var block=If(refresh,Is(refresh,SealMode),"限制队友或自己",Gate("others"),Gate("self"));
    var timer=refresh.Timer(1200,"到期解封",refresh.Invoke("liberate"),"owner",unlockKey);
    refresh.Data(length,timer,"delay");
    var renew=Steps(refresh,LiveTime(refresh,Bound,length),LiveTime(refresh,Sharing,refresh.Op("add",length,refresh.Const(480))),timer,block);
    var now=Steps(refresh,refresh.Cmd("skillDropTask","撤销旧的解封计时",unlockKey),refresh.Invoke("liberate"));
    If(refresh,refresh.Op("gt",length,refresh.Const(0)),"封存是否仍有剩余时间",renew,now);
    var begin=g.Entry("新的封存请求","change",variable:GrantStart);
    var glory=Is(g,SealMode);
    var owner=new AtomicEffects(g).Actor("id");
    var members=Count(g,"team");
    var grants=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      var ours=g.Op("eq",owner,g.Const(i));
      var candidate=g.Op("or",AllTrue(g,glory,g.Op("not",ours)),AllTrue(g,g.Op("not",glory),ours));
      var hp=g.N("summarize","队员 "+i+" 当前生命值",n=>{n.Text="sum";n.Key="currentHP";});
      g.Wire(RoyalMember(g,i),hp,"objects","objects");
      var included=AllTrue(g,g.Op("ge",members,g.Const(i)),candidate,g.Op("gt",hp,g.Const(0),"未倒下"));
      grants.Add(g.Write(Warrant(i),g.Choose(included,g.Const(1),g.Const(0),"锁定队员 "+i)));
      grants.Add(g.Write(Donor(i),g.Get(Warrant(i))));
    }
    var initial=LiveTime(g,RawProgress,g.Choose(glory,g.Const(1440),g.Const(1200),"原始进度上限"));
    var limit=g.Write(EndSoon,g.Choose(glory,g.Const(840),g.Const(1200),"荣耀封存不超过十四秒"));
    g.Chain(begin,Steps(g,[..grants,g.Test(AnyWarrant(g),"至少一名封存对象"),initial,limit,g.Invoke("deadline")]));
    var shareDamage=Watch(g,"damage","同次星反应只推进一次解封进度");
    g.Chain(shareDamage,g.Test(AllTrue(g,RoyalActive(g,Bound),g.Op("not",Is(g,SealMode)),TypeIs(g,"stellar")),"慈爱下造成星反应伤害"),
      TestField(g,shareDamage,"firstDamage","首次造成正伤害"),g.Add(StepProgress,2));
    var step=g.Entry("解封进度变化","change",variable:StepProgress);
    var decrease=Scale(g,g.Clock("difference"),12,"每点减少 12 帧");
    var raw=g.Op("max",g.Const(0),g.Op("subtract",g.Query("status",RawProgress),decrease));
    var reduce=g.Write(EndSoon,g.Op("min",raw,g.Query("status",Bound),"以两个截止时间中的较早者为准"));
    g.Chain(step,g.Test(RoyalActive(g,Bound),"封存有效"),reduce,LiveTime(g,RawProgress,raw),g.Invoke("deadline"));
    var leave=g.Entry("退场时切换姿态","swap");
    var close=If(g,RoyalActive(g,Honor),"退场结束荣耀",Steps(g,Status(g,Honor,0),Status(g,Dawn,0),Status(g,Release,0),g.Set(ExtraDawn,0)));
    var arm=If(g,AllTrue(g,Is(g,ArmedSeal),RoyalActive(g,Mercy)),"慈爱下首次退场时封存自身",Steps(g,g.Set(ArmedSeal,0),g.Set(SealMode,0),g.Add(GrantStart,1)));
    g.Wire(leave,ChainParts(g,close,arm));
    var maximum=g.Choose(glory,g.Const(120),g.Const(100));
    g.Observe("解封进度上限",g.Choose(RoyalActive(g,Bound),maximum,g.Const(0)));
    var progress=g.Op("subtract",maximum,g.Op("divide",g.Query("status",RawProgress),g.Const(12)));
    g.Observe("解封进度",g.Choose(RoyalActive(g,Bound),progress,g.Const(0)));
    foreach(string name in new[]{Crown,Honor,Mercy,Dawn,Medal,Bound,Release})g.Observe(name+"剩余帧",g.Query("status",name));
    g.Observe(Verdict,g.Choose(AllTrue(g,glory,RoyalActive(g,Release)),g.Get(Verdict),g.Const(0)));
    var available=Enumerable.Range(1,4).Select(i=>g.Get(Warrant(i))).Aggregate((a,b)=>g.Op("add",a,b,"可用的队员次数"));
    g.Observe("裁灭剩余次数",g.Choose(AllTrue(g,glory,RoyalActive(g,Release)),available,g.Const(0)));
    g.Observe("六命额外裁灭就绪",g.Choose(RoyalExtra(g),g.Const(1),g.Const(0)));
    g.Observe("六命额外凯旋就绪",g.Choose(AllTrue(g,Is(g,ExtraCrown),RoyalActive(g,"六命慈爱")),g.Const(1),g.Const(0)));
    g.Observe("六命圣敕冷却帧",g.Query("status","六命圣敕冷却"));
    g.Observe("六命荣耀擢升剩余帧",g.Query("status","六命荣耀"));
    g.Observe("六命慈爱擢升剩余帧",g.Query("status","六命慈爱"));
    g.Observe("凯旋就绪",g.Choose(RoyalEntry(g),g.Const(1),g.Const(0)));
    g.Observe("荣耀",g.Choose(RoyalActive(g,Honor),g.Const(1),g.Const(0)));g.Observe("慈爱",g.Choose(RoyalActive(g,Honor),g.Const(0),g.Const(1)));
  }

  void RoyalTraits(J pkg){
    foreach(var (key,name) in new[]{("a1",RoyalA1),("c1",RoyalC1),("c2",RoyalC2),("c4",RoyalC4),("c6",RoyalC6)})
      TraitSwitch(pkg,key,name,name);
    var a=new SkillCanvas("极星辉域与星旋涡");
    a.Chain(a.Entry("解锁突破四","init"),a.Cmd("skillStarRule","辉域脉冲额外一层","pulseBonus",1),
      a.Cmd("skillStarRule","二级星旋涡","vortexLevel",1),a.Cmd("skillStarRule","星扩散倍率提高 10%","swirlMultiplier",.1));
    AddTalent(pkg,"a4",a);
    var g=new SkillCanvas("荣勋、封存与苍星圣敕");
    RoyalValues(g);
    const string guard="圣敕施放期间";
    g.Chain(g.Entry("登记圣敕与荣耀抗打断","init"),StancePoise(g,Honor,75,RoyalActive(g,Honor)),StancePoise(g,guard,100,RoyalActive(g,guard)));
    var total=Count(g,"team");
    var c1=Is(g,RoyalC1);
    var transfer=RoyalActive(g,Sharing);
    var keep=g.Choose(c1,g.Const(1),g.Const(0),"被封存者保留的荣勋");
    var upper=g.Choose(AllTrue(g,c1,g.Op("not",Is(g,SealMode))),g.Const(3),g.Const(1));
    // 先按原持有者的元素区分荣勋，再按接收人数分配。转交后不改变属性。
    var party=Enumerable.Range(1,4).Select(i=>RoyalMember(g,i)).ToArray();
    var cold=party.Select(chosen=>{
      var ice=g.N("filterSet","冰元素荣勋的原持有者",x=>{x.Text="player";x.Status="stable";x.Num=0;x.Element="cryo";});
      g.Wire(chosen,ice,"input","objects");
      return SizeOf(g,ice,"冰元素荣勋");
    }).ToArray();
    BlueprintNode Sum(IEnumerable<BlueprintNode> items,string title)=>items.Aggregate((a,b)=>g.Op("add",a,b,title));
    var allCold=Sum(cold,"冰元素队员总数");
    var donors=Sum(party.Select((_,j)=>g.Get(Donor(j+1))),"转移人数");
    var donatedCold=Sum(cold.Select((count,j)=>g.Op("multiply",count,g.Get(Donor(j+1)))),"转移的冰元素荣勋");
    var weight=g.Op("divide",upper,g.Op("max",g.Const(1),g.Op("subtract",total,donors)),"每名接收者得到的比例");
    var extra=g.Op("add",g.Const(1),g.Op("multiply",weight,donors));
    var extraCold=g.Op("multiply",weight,donatedCold,"每名接收者得到的冰元素荣勋");
    var owner=new AtomicEffects(g).Actor("id");
    var gain=g.Choose(RoyalActive(g,Medal),g.Choose(Is(g,RoyalC4),g.Const(1.3),g.Const(1)),g.Const(0),"荣勋效力");
    var cmds=new List<BlueprintNode>();
    for(int i=1;i<=4;i++){
      var chosen=party[i-1];
      var ownCold=cold[i-1];
      var donor=Is(g,Donor(i));
      var inherited=g.Choose(transfer,g.Choose(donor,keep,extra),g.Const(1));
      var inheritedCold=g.Choose(transfer,g.Choose(donor,g.Op("multiply",keep,ownCold),g.Op("add",ownCold,extraCold)),ownCold);
      var special=AllTrue(g,Is(g,MedalAll),g.Op("eq",owner,g.Const(i)));
      var qty=g.Op("multiply",gain,g.Choose(special,total,inherited,"队员 "+i+" 的荣勋"));
      var iceQty=g.Op("multiply",gain,g.Choose(special,allCold,inheritedCold,"队员 "+i+" 的冰元素荣勋"));
      var crit=Stat(g,"荣勋 · 暴击伤害 "+i,"cd",Scale(g,qty,.12));
      var atk=Stat(g,"荣勋 · 冰元素荣勋提升攻击力 "+i,"atk%",Scale(g,g.Choose(c1,iceQty,g.Const(0)),.15));
      var em=Stat(g,"荣勋 · 其他荣勋提升元素精通 "+i,"em",Scale(g,g.Choose(c1,g.Op("subtract",qty,iceQty),g.Const(0)),60));
      foreach(var command in new[]{crit,atk,em})g.Wire(chosen,command,"objects","objects");
      cmds.AddRange([crit,atk,em]);
    }
    var level=g.Choose(RoyalActive(g,Mercy),TalentBy(g,2,1,"致新世界 · 星反应增伤"),g.Const(0));
    cmds.Add(g.Cmd("skillReact","致新世界 · 全队星反应增伤",Mercy,value:level,configure:n=>{n.Who="team";n.HitTag="stellar";}));
    var rise=g.Op("add",g.Choose(Is(g,RoyalC2),g.Const(.05),g.Const(0)),g.Choose(RoyalActive(g,"六命慈爱"),g.Const(.1),g.Const(0)));
    cmds.Add(g.Cmd("skillElevation","全队星反应擢升","星反应擢升",value:rise,configure:n=>{n.HitTag="stellar";n.Who="team";}));
    cmds.Add(g.Cmd("skillElevation","荣耀 · 自身星反应擢升","自身星反应擢升",value:g.Choose(RoyalActive(g,"六命荣耀"),g.Const(.2),g.Const(0)),configure:n=>n.HitTag="stellar"));
    g.Wire(g.Entry("角色初始化","init"),Seq(g,StarBlessing(g,true),Steps(g,[..cmds])));
    foreach(string signal in new[]{"beforeHit","beforeReaction"}){
      var listen=Watch(g,signal,"星反应结算前");
      var eligible=signal=="beforeHit"?TypeIs(g,"stellarconduct","stellarswirl"):TypeIs(g,"reactionstellarswirl");
      g.Chain(listen,g.Test(AllTrue(g,RoyalActive(g,StarCrit),eligible),"点按后的星反应"),
        g.Cmd("skillHitStat","提高本击暴击伤害",fallback:.5,configure:n=>n.Stat="cd"));
    }
    RoyalSeal(g);
    var swap=g.Entry("六命 · 离场凯旋","swap");
    var active=AllTrue(g,Is(g,ExtraCrown),RoyalActive(g,"六命慈爱"));
    g.Chain(swap,g.Test(active),g.Set(ExtraCrown,0),Triumph(g,true));
    AddTalent(pkg,"innate",g);
  }
  BlueprintNode FrostRoyal(SkillCanvas g,string name,int skill,int row,string tag,double radius,int delay,
      int starRow=-1,bool force=false,double y=0,string center="owner",string icd="none",bool enhance=false,double multiplier=1,bool lance=false,BlueprintNode flight=null,BlueprintNode snapshot=null){
    var h=Spell(skill,row,"cryo",radius,delay,0,units:force?0:1,snapshot:delay,center:center,kind:lance?"pierce":"slash",icd:icd) with{Y=y,NoInfusion=true};
    if(lance)h=h with{ICD="pair",IcdTag="NormalAttack",IcdGroup="EveryOther"};
    var rate=TalentBy(g,skill,row,name+"倍率");
    BlueprintNode reaction=null;
    if(starRow>=0){
      var field=g.Query("radiance");
      var swirl=g.Op("eq",field,g.Const(2),"星扩散辉域");
      var special=g.Choose(swirl,TalentBy(g,skill,starRow+1,"星扩散倍率"),force?rate:TalentBy(g,skill,starRow,"星超导倍率"));
      if(force){
        rate=special;
        reaction=g.Choose(swirl,g.Const(2),g.Const(1),"优先星超导");
      }else{
        rate=g.Choose(g.Op("gt",field,g.Const(0)),special,rate,"根据辉域决定是否转化");
        reaction=field;
        if(!lance)h=h with{Units=0};
      }
    }
    if(enhance)rate=g.Op("multiply",rate,RoyalPower(g));
    if(multiplier!=1)rate=Scale(g,rate,multiplier,"六命额外圣敕倍率");
    var hit=ActionHit(g,name,h,tag,name,rate:rate,flightFrames:flight,snapshotFrames:snapshot);
    if(reaction!=null){
      StrikeNodes.Show(hit,"reaction");
      var setting=Part(g,"skillReaction","按当前辉域选择反应");
      g.Data(reaction,setting,"reaction");
      g.Wire(setting,hit,"reaction","setting");
    }
    return hit;
  }
  BlueprintNode Triumph(SkillCanvas g,bool extra)=>FrostRoyal(g,extra?"苍星圣敕·凯旋 · 六命":"苍星圣敕·凯旋",2,4,"skill",7,39,4,true,multiplier:extra?2:1);
  BlueprintNode CrownCycle(SkillCanvas g){
    var targets=EnemiesIn(g,"周围最近一名敌人",12,limit:1);
    targets.Status="distance";
    var each=Iterate(g,targets,"有敌人在场时发射");
    var first=FrostRoyal(g,"苍星圣冕 · 第一击",1,2,"skill",4.5,0,center:"current");
    var next=FrostRoyal(g,"苍星圣冕 · 第二击",1,2,"skill",4.5,6,3,center:"current");
    var bonus=FrostRoyal(g,"致新世界 · 苍星圣冕",2,2,"burst",4.5,21,2,true,center:"current");
    g.Wire(each,Steps(g,first,next,If(g,RoyalActive(g,Mercy),"追加圣冕伤害",bonus)),"in","each");
    var cycle=Slot(g,CrownFire,g.N("skillCycle","每两秒检查苍星圣冕",n=>{n.Num=120;n.Delay=120;n.Max=20;n.Duration=0;n.Text="replace";}));
    var clock=g.Timer(44,"检查后 44 帧攻击",each,"owner","圣冕出手");
    g.Wire(cycle,If(g,RoyalActive(g,"圣冕最后一轮"),"圣冕处于有效期内",clock),"in","pulse");
    return cycle;
  }


  static readonly int[][] LanceHits=[[15],[13,31],[15],[10,28,34],[20,32,38]];
  // 快速衔接仅按配队参数启用，保持原有试用动作和常规箭矢的帧表。
  static BlueprintNode FastRecovery(SkillCanvas g,int normal,int quick){
    if(normal==quick)return g.Const(normal);
    var use=g.Op("eq",g.Query("startArg","quick","快速衔接"),g.Const(1));
    return g.Choose(use,g.Const(quick),g.Const(normal),"快速衔接或常规动作");
  }
  static void RoyalMotion(SkillCanvas g,BlueprintNode motion,StepData step,int index){
    var on=RoyalActive(g,Honor);
    g.Chain(g.Entry("普通攻击姿态","begin"),If(g,on,"荣耀下使用圣佑之枪",
      PhaseMark(g,"圣佑之枪·德戈梅诺 · 第"+(index+1)+"段","枪击")));
    motion.Timing.Speed=false;
    int[] recover=[22,46,31,56,52];
    int[] hit=[15,28,18,34,38],quickRecovery=[18,38,31,56,52];
    BlueprintNode Frame(int normal,int lance,int quick)=>AdjustNormalTime(g,g.Choose(on,FastRecovery(g,lance,quick),g.Const(normal),"切换攻击姿态"));
    int at=LanceHits[index][^1];
    var ready=Frame(step.Queue,at,hit[index]);
    var queue=index is 0 or 2?Frame(step.Queue,at,index==0?4:8):ready;
    g.Data(Frame(step.Length,recover[index],quickRecovery[index]),motion,"length");g.Data(queue,motion,"queue");
    foreach(var key in step.Frames.Keys){
      var value=index==4&&key is "skill" or "swap"?
        g.Choose(on,g.Op("add",ready,g.Const(8)),ready,"枪击末段接战技或换人"):ready;
      if(index==0&&key=="burst"||index==2&&key=="dash")value=queue;
      if(index==2&&key=="swap")value=Frame(step.Queue,at,12);
      if(index==2&&key=="skill")value=g.Choose(Is(g,Verdict),ready,queue,"第一段裁灭提前接续");
      g.Data(value,motion,"after_"+key);
    }
  }
  void RoyalNormal(SkillCanvas g,int index,int hit,BlueprintNode bow){
    if(hit>0){If(g,g.Op("not",RoyalActive(g,Honor)),"普通箭矢",bow);return;}
    int[] advance=[10,20,20,30,30],marks=LanceHits[index];
    BlueprintNode Delay(int at,string name,BlueprintNode body){
      var timer=g.Timer(at,name,body,"independent");
      int quick=index switch{1 when at==31=>28,2=>at+3,_=>at};
      g.Data(AdjustNormalTime(g,FastRecovery(g,at,quick)),timer,"delay");return timer;
    }
    var progress=If(g,AllTrue(g,RoyalActive(g,Bound),Is(g,SealMode)),"每段只推进一次",g.Add(StepProgress,advance[index]));
    var start=If(g,AllTrue(g,RoyalActive(g,Bound),Is(g,SealMode)),"出枪时已处于封存期间",
      Delay(marks[0]-2,"首击前推进解封",progress));
    var launches=marks.Select(frame=>{
      var name="圣佑之枪·德戈梅诺 · 第"+(index+1)+"段";
      int row=5+index*3;
      var next=FrostRoyal(g,name,1,row,"normal",3.5,0,frame==marks[^1]?row+1:-1,y:1.3,enhance:true,lance:true);
      var landing=Delay(frame,"落地时判断辉域",next);
      if(index!=0)return landing;
      // 已经出手的第一枪不补吃随后 Q 转移的荣勋，也不补吃协同攻击刷新后的千岩。
      var fast=g.Op("eq",g.Query("startArg","quick","快速衔接"),g.Const(1));
      var first=FrostRoyal(g,name,1,row,"normal",3.5,0,row+1,y:1.3,enhance:true,lance:true,
        flight:AdjustNormalTime(g,g.Const(frame,"第一枪命中帧")));
      return If(g,fast,"快速衔接在出枪时取值",first,landing);
    });
    If(g,RoyalActive(g,Honor),"荣耀期间切换为枪击",Seq(g,start,Steps(g,launches.ToArray()),"解封进度与枪击分别结算"),bow);
  }
  static BlueprintNode RoyalChoice(SkillCanvas g,BlueprintNode target){
    return Enumerable.Range(1,4).Select(i=>AllTrue(g,Is(g,Warrant(i)),g.Op("eq",target,g.Const(i)))).Aggregate((a,b)=>g.Op("or",a,b));
  }
  static BlueprintNode SpendWarrant(SkillCanvas g){
    var portrait=g.Query("swapTarget");
    var arg=Param(g,"release","释放队员","指定队伍中的第 1 至 4 人。未指定或不可用时优先选择首名可用队员。");
    var target=g.Choose(g.Op("gt",portrait,g.Const(0)),portrait,arg,"使用角色头像或参数");
    var accept=RoyalChoice(g,target);
    BlueprintNode next=null;
    for(int i=4;i>=1;i--){
      var use=g.Op("or",g.Op("not",accept),g.Op("eq",target,g.Const(i)),"优先使用指定队员");
      next=If(g,AllTrue(g,Is(g,Warrant(i)),use),"消耗第 "+i+" 位队员的解封次数",g.Set(Warrant(i),0),next);
    }
    return next;
  }
  BlueprintNode FinalArrow(SkillCanvas g,bool extra){
    var hit=FrostRoyal(g,"苍星圣敕·裁灭 · 三段"+(extra?" · 六命":""),2,11,"skill",8,0,11,true,center:"primary",enhance:true,multiplier:extra?2.5:1);
    var body=extra?Steps(g,g.Write(MedalAll,g.Choose(RoyalActive(g,Bound),g.Const(0),g.Const(1),"未封存时视为拥有全队荣勋")),hit,g.Set(MedalAll,0)):hit;
    var timer=g.Timer(91,"三段箭矢命中时判断辉域",body,"independent");
    if(extra)g.Data(FastRecovery(g,91,80),timer,"delay");
    return timer;
  }
  void RoyalJudgment(SkillCanvas g){
    var shots=new List<BlueprintNode>{PhaseMark(g,"苍星圣敕·裁灭 · 一段","裁灭Ⅰ")};
    foreach(int frame in new[]{15,21,27,33,39})
      shots.Add(FrostRoyal(g,"苍星圣敕·裁灭 · 一段斩击",2,6,"skill",6,frame,y:1,icd:"skill",enhance:true));
    shots.Add(FrostRoyal(g,"苍星圣敕·裁灭 · 一段",2,7,"skill",6,45,7,true,y:1,enhance:true));
    var overrideHit=Param(g,"verdict2_hit","二段裁灭命中帧","第三枪接二段实录参考 31 帧。0 或留空沿用 23 帧，最大 600。此项不改接招。");
    var secondHit=g.Choose(g.Op("gt",overrideHit,g.Const(0)),g.Op("min",overrideHit,g.Const(600)),g.Const(23),"二段裁灭 · 校准命中帧");
    var second=Steps(g,PhaseMark(g,"苍星圣敕·裁灭 · 二段","裁灭Ⅱ"),FrostRoyal(g,"苍星圣敕·裁灭 · 二段",2,9,"skill",6,23,9,true,y:1,enhance:true,snapshot:secondHit));
    var third=Steps(g,PhaseMark(g,"苍星圣敕·裁灭 · 三段","裁灭Ⅲ"),FinalArrow(g,false));
    var stage=g.Get(Verdict);
    var one=g.Op("eq",stage,g.Const(1));
    var two=g.Op("eq",stage,g.Const(2));
    var fire=If(g,one,"第一段",Steps(g,[..shots]),If(g,two,"第二段或第三段",second,third));
    var duration=g.Choose(one,FastRecovery(g,50,47),g.Choose(two,FastRecovery(g,36,39),g.Const(111)));
    var remains=g.Op("max",g.Const(0),g.Op("subtract",g.Query("status",Honor),g.Query("status",Dawn)),"扣除尚未消耗的暂停时间");
    var resume=If(g,RoyalActive(g,Dawn),"结束荣耀暂停",Steps(g,LiveTime(g,Honor,remains),Status(g,Dawn,0)));
    var timer=g.Timer(111,"本次裁灭动作结束",resume,"independent");
    g.Data(duration,timer,"delay");
    var finish=If(g,g.Op("or",g.Op("not",AnyWarrant(g)),g.Op("ge",stage,g.Const(3))),"没有可用次数时恢复荣耀计时",Steps(g,Status(g,Release,0),timer));
    ChainParts(g,SpendWarrant(g),g.Add(Verdict,1),fire,finish);
  }

  void RoyalOrdinary(SkillCanvas g,bool held){
    const string recovery="六命圣敕冷却";
    var title="极星圣裁 · "+(held?"长按":"点按");
    var hit=FrostRoyal(g,title,1,held?1:0,held?"hold":"skill",6,held?59:18);
    FirstResponse(g,hit,g.Cmd("skillParticle","命中产球","星粒",5,configure:n=>{n.Element="cryo";n.ICD=840;}));
    var mode=held?Steps(g,Status(g,Honor,900),Status(g,Crown,0),Status(g,"圣冕最后一轮",0),StopSample(g,CrownFire)):
      Steps(g,Status(g,Honor,0),Status(g,Crown,1200),Status(g,"圣冕最后一轮",1201),CrownCycle(g));
    var medals=If(g,Is(g,RoyalA1),"突破一 · 获得荣勋",Status(g,Medal,1200));
    var two=If(g,Is(g,RoyalC2),"二命 · 根据姿态获得增益",held?Status(g,FrostBoost,900):Status(g,StarCrit,1800));
    var six=If(g,AllTrue(g,Is(g,RoyalC6),g.Op("not",RoyalActive(g,recovery))),"六命 · 额外圣敕就绪",
      Steps(g,Status(g,recovery,900),Status(g,held?"六命荣耀":"六命慈爱",1800),g.Set(held?ExtraDawn:ExtraCrown,1)));
    ChainParts(g,PhaseMark(g,title,"E"),g.Cmd("skillDropTask","撤回尚未发射的上一轮圣冕","圣冕出手"),mode,medals,two,six,hit);
  }
  void RoyalSkill(SkillCanvas g,BlueprintNode motion){
    RoyalValues(g);
    var entry=g.Op("gt",g.Query("entrySkill"),g.Const(0));
    var special=g.Op("not",g.Op("eq",Param(g,"special","仅裁灭","1 只允许裁灭。六命额外裁灭就绪时优先施放，解封后未用的额外裁灭会消失。不能与长按同时指定。"),g.Const(0)));
    var held=HeldCast(g);
    var ready=RoyalSuccessor(g);
    var use=AllTrue(g,g.Op("not",held),ready);
    g.Data(AllTrue(g,RoyalEntry(g),g.Op("gt",g.Query("entryManual"),g.Const(0))),motion,"entrySkill");
    g.Data(AllTrue(g,Released(g),RoyalChoice(g,g.Query("swapTarget"))),motion,"swapSkill");
    var waiting=AllTrue(g,special,g.Op("not",held),Is(g,SealMode),RoyalActive(g,Bound),g.Op("not",ready));
    g.Data(g.Op("or",use,waiting),motion,"followup");
    g.Data(g.Choose(waiting,g.Query("status",Bound),g.Const(0),"只施放裁灭时等待封存结束"),motion,"followupCD");
    g.Data(g.Op("or",g.Op("not",special),use),motion,"canStart");
    var stage=g.Get(Verdict);
    var next=g.Choose(g.Op("eq",stage,g.Const(0)),FastRecovery(g,50,47),g.Choose(g.Op("eq",stage,g.Const(1)),FastRecovery(g,36,39),g.Const(111)),"下次裁灭动作帧");
    var cast=g.Choose(use,g.Choose(RoyalExtra(g),FastRecovery(g,111,100),next),g.Choose(held,FastRecovery(g,65,60),g.Const(33)));
    var length=g.Choose(entry,g.Const(63),cast,"本次战技时长");
    // Keep the full duration for release, protection and every other
    // transition. Only the next normal can take this earlier exit.
    var early=g.Op("eq",g.Query("startArg","early_verdict","裁灭提前接普攻"),g.Const(1));
    var normalExit=g.Choose(g.Op("eq",stage,g.Const(0)),g.Const(42),
      g.Choose(g.Op("eq",stage,g.Const(1)),FastRecovery(g,36,39),g.Const(105)),"裁灭接普攻帧");
    var judgment=AllTrue(g,early,use,g.Op("not",entry),g.Op("not",RoyalExtra(g)));
    var normal=g.Choose(judgment,normalExit,length,"战技接普通攻击");
    motion.Timing.Cancel.TryAdd("attack",33);
    g.Data(normal,motion,"queue");g.Data(normal,motion,"after_attack");
    g.Data(length,motion,"length");
    RoyalOrdinary(g.Group("tap","慈爱 · 点按"),false);
    RoyalOrdinary(g.Group("hold","荣耀 · 长按"),true);
    RoyalJudgment(g.Group("judgment","苍星圣敕 · 裁灭"));
    var bonus=g.Group("bonus","六命 · 额外裁灭");
    bonus.Chain(bonus.Set(ExtraDawn,0),PhaseMark(bonus,"苍星圣敕·裁灭 · 六命","额外裁灭"),FinalArrow(bonus,true));
    var welcome=g.Group("triumph","苍星圣敕 · 凯旋");
    welcome.Chain(PhaseMark(welcome,"苍星圣敕·凯旋","凯旋"),Status(welcome,Release,0),
      welcome.Set(Warrant(1),0),welcome.Set(Warrant(2),0),welcome.Set(Warrant(3),0),welcome.Set(Warrant(4),0),Triumph(welcome,false));
    var enhanced=If(g,RoyalExtra(g),"额外裁灭优先",g.Invoke("bonus"),g.Invoke("judgment"));
    var basic=If(g,held,"长按或点按",g.Invoke("hold"),g.Invoke("tap"));
    var guard=Status(g,"圣敕施放期间",1);
    g.Data(length,guard,"duration");
    var protect=If(g,g.Op("or",entry,g.Op("or",held,use)),"长按、凯旋或裁灭施放期间",guard);
    g.Wire(g.Entry("战技起手","begin"),Seq(g,protect,If(g,entry,"解封后手动入场",g.Invoke("triumph"),If(g,use,"裁灭就绪",enhanced,basic))));
  }
  void RoyalBurst(SkillCanvas g,BlueprintNode motion){
    RoyalValues(g);
    var on=RoyalActive(g,Honor);
    var length=g.Choose(on,FastRecovery(g,156,116),g.Const(107),"爆发时长");
    g.Data(length,motion,"queue");g.Data(length,motion,"length");
    var night=g.Group("night","永夜将明 · 封存队友");
    var active=Steps(night,PhaseMark(night,"元素爆发·永夜将明","Q"),Status(night,Dawn,840),
      night.Cmd("skillExtend","暂停荣耀十四秒",Honor,configure:n=>n.Duration=840),night.Set(SealMode,1),night.Add(GrantStart,1));
    var hit=FrostRoyal(night,"永夜将明",2,13,"burst",10,0,13,true,enhance:true);
    Seq(night,active,night.Timer(119,"永夜将明命中",hit,"independent"));
    var day=g.Group("day","致新世界 · 退场后封存自己");
    var extend=If(day,RoyalActive(day,Crown),"已有圣冕时暂停二十秒",Steps(day,
      day.Cmd("skillExtend","延长苍星圣冕",Crown,configure:n=>n.Duration=1200),
      day.Cmd("skillExtend","允许最后一轮发射","圣冕最后一轮",configure:n=>n.Duration=1200)));
    ChainParts(day,Steps(day,Status(day,Mercy,1200),day.Set(ArmedSeal,1)),extend,FrostRoyal(day,"致新世界",2,0,"burst",9,112));
    var reset=Steps(g,g.Cmd("skillDropTask","取消先前解封计时","解封截止"),Status(g,Mercy,0),Status(g,Dawn,0),ResetRoyal(g));
    g.Wire(g.Entry("爆发起手","begin"),ChainParts(g,RemoveSeal(g),reset,If(g,on,"按当前姿态施放爆发",g.Invoke("night"),g.Invoke("day"))));
  }
}
