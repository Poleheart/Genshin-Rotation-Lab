namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode Same(SkillCanvas g,string variable,int value)=>g.Op("eq",g.Get(variable),g.Const(value));
  static void GravityWatch(SkillCanvas g){
    var gain=g.Group("gain","按照上一次月曜反应积累引力");
    var amount=gain.Choose(Is(gain,GravityC2),gain.Const(.67),gain.Const(.5),"每 3 帧积累，二命提高 34%");
    var inc=If(gain,Same(gain,GravityLast,1),"月感电",gain.Change(Graviton(0),amount),
      If(gain,Same(gain,GravityLast,2),"月绽放",gain.Change(Graviton(1),amount),
        If(gain,Same(gain,GravityLast,3),"月结晶",gain.Change(Graviton(2),amount))));
    var full=Steps(gain,gain.Test(gain.Op("ge",GravitySum(gain),gain.Const(60)),"引力达到上限"),
      gain.Invoke("interference"),GravityClear(gain));
    Seq(gain,inc,full);
    var b=g.Group("track","刷新两秒引力积累窗口");
    const string slot=GravityPeriod+" · 计时";
    var alive=b.Op("and",Has(b,Tide),Has(b,GravityPeriod),"涟漪与积累窗口都在持续");
    var end=Steps(b,b.Set(GravityActive,0),Slot(b,slot,b.N("skillStopCycle","停止积累")));
    var clock=Slot(b,slot,PulseTask(b,"每 3 帧积累",3,3,36000,If(b,alive,"继续累计或停止",b.Invoke("gain"),end),true));
    b.Chain(Status(b,GravityPeriod,120),b.Test(b.Op("not",Is(b,GravityActive)),"避免重复启动"),
      b.Set(GravityActive,1),b.Invoke("gain"),clock);
    var ev=Watch(g,"reaction","队伍触发反应");
    g.Chain(ev,g.Test(Has(g,Tide),"涟漪期间"),ForEachReaction(g,i=>Steps(g,g.Set(GravityLast,i+1),g.Invoke("track"))));
    // A damage callback extends the current source before changing its kind.
    var damage=Watch(g,"damage","队伍造成月曜反应伤害");
    var type=g.Choose(TypeIs(g,MoonKeys[0],MoonDirect[0]),g.Const(1),g.Choose(TypeIs(g,MoonKeys[1]),g.Const(2),g.Const(3)));
    g.Chain(damage,g.Test(Has(g,Tide)),g.Test(TypeIs(g,LunarKinds().ToArray()),"月曜反应伤害"),
      g.Invoke("track"),g.Write(GravityLast,type));
  }

  static BlueprintNode MainGravity(SkillCanvas g){
    var team=g.N("objects","队伍",n=>n.Text="team");
    BlueprintNode Count(int i){
      string element=MoonElements[i],name=ActorOps.AuraName(element);
      var filter=g.N("filterSet",name+"角色",n=>{n.Num=0;n.Text="player";n.Status="stable";n.Element=element;});
      g.Wire(team,filter,"input","objects");
      var count=g.N("summarize",name+"角色数量",n=>{n.Text="count";n.Key="element";});
      g.Wire(filter,count,"objects","objects");
      return count;
    }
    BlueprintNode Pick(BlueprintNode a,BlueprintNode b,BlueprintNode c){
      var highest=g.Op("ge",a,g.Op("max",b,c),"雷元素优先");
      return g.Choose(highest,g.Const(1),g.Choose(g.Op("ge",b,c,"草元素其次"),g.Const(2),g.Const(3)));
    }
    return g.Choose(g.Op("gt",GravitySum(g),g.Const(0)),Pick(g.Get(Graviton(0)),g.Get(Graviton(1)),g.Get(Graviton(2))),
      Pick(Count(0),Count(1),Count(2)),"引力最高者优先，无引力时比较队伍元素");
  }

  static void TideBonuses(SkillCanvas g){
    const string cr="引力干涉 · 暴击率";
    var stacks=g.Choose(Has(g,cr),g.Op("add",g.Get(GravityCount),g.Const(1)),g.Const(1),"十秒内叠层，至多三层");
    var rate=g.Cmd("skillStat",cr,cr,value:Scale(g,g.Get(GravityCount),.05),configure:n=>{n.Stat="cr";n.Duration=600;n.Hitlag=true;});
    var a1=If(g,Is(g,GravityA1),"突破一阶",Steps(g,g.Write(GravityCount,stacks),HaltStatus(g,cr,600),rate));
    var energy=g.Cmd("skillEnergy","场上角色恢复能量",GravityC1,6,configure:n=>n.Who="active");
    var shield=g.Cmd("skillShield","雨海之盾","雨海之盾",value:Scale(g,g.Query("hp"),.12),
      configure:n=>{n.ShieldElement="hydro";n.Duration=480;n.FollowActive=false;n.Who="self";});
    var c1=If(g,Is(g,GravityC1),"一命 · 引力干涉附加效果",
      If(g,Same(g,GravityType,1),"月感电回能",energy,If(g,Same(g,GravityType,3),"月结晶护盾",shield)));
    var hp=g.Cmd("skillStat","生命值上限提高 40%","二命 · 生命值上限",.4,configure:n=>{n.Stat="hp%";n.Duration=480;});
    BlueprintNode Benefit(int i,string stat){
      string title="二命 · "+MoonTypes[i]+"强化场上角色";
      var scale=Scale(g,g.Query("hp"),i==1?.0035:.01,"生命值上限转化");
      var value=g.Choose(Same(g,GravityBoost,i+1),scale,g.Const(0),"仅最新一次强化生效");
      return g.Cmd("skillStat",title,title,value:value,configure:n=>{n.Stat=stat;n.Duration=480;n.Who="active";});
    }
    var aid=Steps(g,g.Write(GravityBoost,g.Get(GravityType)),Benefit(0,"atk"),Benefit(1,"em"),Benefit(2,"def"));
    var c2=If(g,Is(g,GravityC2),"二命 · 提高生命上限",Steps(g,hp,If(g,FullMoon(g),"满辉",aid)));
    Seq(g,a1,Seq(g,c1,c2));
  }

  void GravityShots(SkillCanvas root){
    TideBonuses(root.Group("buffs","引力干涉 · 触发效果"));
    const string cooldown="四命 · 引力干涉附加值";
    int[][] marks=[[43],[51,56,62,71,82],[43]];
    for(int i=0;i<3;i++){
      var b=root.Group("shot"+i,"引力干涉 · "+MoonTypes[i]);
      var h=Spell(1,i+2,MoonElements[i],i==1?.5:6,i==1?20:0,0,0,center:"primary",kind:"none") with{Scaling="hp",IgnoreDefense=1};
      var extra=b.Op("and",Is(b,GravityC4),b.Op("not",Has(b,cooldown)),"四命 · 十五秒冷却");
      var flat=b.Choose(extra,Scale(b,b.Query("hp"),i==1?.025:.125),b.Const(0),"四命 · 附加值");
      var attack=ActionHit(b,"引力干涉 · "+MoonTypes[i],h,MoonDirect[i],MoonTypes[i],flat:flat);
      var add=If(b,Is(b,GravityC4),"四命 · 每段回能",b.Cmd("skillEnergy","恢复四点能量",GravityC4,4));
      Seq(b,add,Steps(b,attack,If(b,extra,"记录四命冷却",HaltStatus(b,cooldown,900))));
    }
    var g=root.Group("interference","选择引力干涉类型");
    BlueprintNode Send(int i)=>Steps(g,marks[i].Select(at=>g.Timer(at,MoonTypes[i]+" · 第 "+at+" 帧发射",g.Invoke("shot"+i),"independentCharacter")).ToArray());
    g.Chain(g.Write(GravityType,MainGravity(g)),g.Invoke("buffs"),
      If(g,Same(g,GravityType,1),"月感电",Send(0),If(g,Same(g,GravityType,2),"月绽放",Send(1),Send(2))));
  }
}
