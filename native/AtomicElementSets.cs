namespace Rotation;

sealed partial class AtomicEffects {
  static readonly string[] Crystallizable=["pyro","hydro","electro","cryo"];
  internal BlueprintNode MatchElement(BlueprintNode ev,string field,string el){
    var match=g.N("eventElement","匹配"+ActorOps.AuraName(el),n=>n.Element=el);
    g.Wire(ev,match,"elementId","field."+field);return match;
  }
  BlueprintNode BranchField(BlueprintNode ev,string field,string label){
    var branch=g.N("equipBranch",label);
    g.Wire(ev,branch);g.Wire(ev,branch,"test","field."+field);
    return branch;
  }
  internal void Scroll(){
    var ev=Listen("reaction");
    var self=Actor("element");
    BlueprintNode Participates(string field){
      var same=g.N("eq","匹配持有者元素");
      g.Wire(ev,same,"a","field."+field);g.Data(self,same,"b");return same;
    }
    var match=Op("or",Participates("bonusElementA"),Participates("bonusElementB"),"与持有者元素相关");
    var pair=g.N("skillSequence","依次处理反应的两个元素");
    g.Wire(OwnEvent(ev,false,match),pair);
    BlueprintNode left=null,right=null;
    var team=g.N("objects","全队",n=>n.Text="team");
    var soul=Actor("nightsoul");
    var baseTime=Number(900,"一般增益持续帧");
    var extraTime=Number(1200,"夜魂增益持续帧");
    var small=Percent(12,"基础元素伤害加成");
    var extra=Percent(28,"额外元素伤害加成");
    foreach(var el in SkillImpact.Elements.Take(7)){
      string title=ActorOps.AuraName(el);
      BlueprintNode Select(BlueprintNode previous,string outlet,string field,string side){
        var test=g.N("equipBranch","反应元素 "+side+" 为"+title);
        g.Data(MatchElement(ev,field,el),test,"test");
        g.Wire(previous??pair,test,"in",previous==null?outlet:"else");
        return test;
      }
      left=Select(left,"first","bonusElementA","A");
      right=Select(right,"then","bonusElementB","B");
      BlueprintNode GrantTeam(BlueprintNode start,BlueprintNode value,BlueprintNode time,bool enhanced){
        string name=(enhanced?"夜魂额外":"基础")+title+"伤害加成";
        var def=Definition(ModSignature.Panel,el+"%",value,null,false);
        var buff=Grant(name,enhanced?1200:900,1,(name,def));
        ReplaceShared(buff,"scroll-4pc-"+(enhanced?"nightsoul-":"")+el);
        buff.Hitlag=true;
        g.Wire(team,buff,"objects","objects");g.Data(time,buff,"duration");g.Wire(start,buff);
        return buff;
      }
      var normal=GrantTeam(left,small,baseTime,false);
      g.Wire(right,normal);
      GrantTeam(Test(normal,soul,"处于夜魂加持"),extra,extraTime,true);
    }
  }
  internal void Defender(){
    AfterTeamReady();
    var team=g.N("objects","全队",n=>n.Text="team");
    var bonus=Percent(30,"对应元素抗性");
    foreach(string el in SkillImpact.Elements.Take(7)){
      var count=Summarize(ElementMembers(team,el,"队员"),"count","","","对应元素人数");
      var valid=Op("gt",count,g.Const(0),"至少有一名"+ActorOps.AuraName(el)+"角色");
      Define(ModSignature.Panel,el+"_res",bonus,valid);
    }
  }
  internal void Whispers(){
    const string bonus="nighttimewhispers-4pc",moon="附近月笼",grace="结晶护盾宽限";
    var interval=Number(120,"月笼检查间隔帧");
    var linger=Number(60,"失效保留帧");
    var shield=Op("gt",Actor("crystalLeft"),g.Const(0),"队伍持有结晶护盾");
    var guarded=All(Actor("isActive"),shield);
    BlueprintNode Left(string key)=>g.Query("status",key,key+"剩余帧");
    BlueprintNode Live(string key)=>Op("gt",Left(key),g.Const(0),key+"有效");
    var protect=Op("or",guarded,Live(grace),"结晶护盾或宽限期");
    var boost=Op("or",protect,Live(moon),"满足一项即可强化");
    var normal=Percent(20,"基础岩元素伤害加成");
    var full=Op("multiply",normal,Number(2.5,"强化后倍率"),"强化后的岩伤");
    var value=AsPercent(When(boost,full,normal,"当前岩伤加成"));
    var def=Definition(ModSignature.Panel,"geo%",value,null,true);
    var gain=Grant("回声之林夜话",600,1,("岩元素伤害加成",def));
    ReplaceShared(gain,bonus);
    g.Wire(Own("skill",true),gain);
    BlueprintNode Stamp(string label,string key,BlueprintNode duration){
      var status=g.Cmd("skillStatus",label,key,configure:n=>{n.Duration=60;n.Hitlag=false;});
      g.Data(duration,status,"duration");return status;
    }
    var started=Actor("gameStatus",bonus);
    var cycle=g.N("skillCycle","在场时定期检查月笼",n=>{n.Text="replace";n.Delay=120;n.Num=120;n.Max=1200;n.Duration=0;});
    g.Data(interval,cycle,"first");g.Data(interval,cycle,"interval");
    g.Wire(gain,cycle);g.Wire(Own("swapIn",false,started),cycle);
    var check=Test(cycle,All(started,Actor("isActive")),"岩伤增益生效中");
    g.Wire(cycle,check,"in","pulse");
    var stop=g.N("skillStopCycle","增益结束后停止采样");
    g.Wire(cycle,stop,"slot","ref");g.Wire(check,stop,"in","else");
    var distance=Actor("constructDistance","lunar_crystallize");
    var near=All(Op("ge",distance,g.Const(0),"有月笼"),Op("lt",distance,Number(20,"有效距离（米）"),"月笼在范围内"));
    var time=Op("add",interval,linger,"采样间隔加保留帧");
    g.Wire(Test(check,near,"附近有月笼"),Stamp("刷新月笼加成",moon,time));
    var broken=BranchField(Listen("shieldBreak"),"crystallize","结晶护盾消失");
    var graceStart=Stamp("结晶护盾加成暂时保留",grace,linger);
    g.Wire(Test(broken,Actor("isActive"),"持有者在场"),graceStart);
    var limit=Op("min",Left(moon),linger,"切出时仅保留宽限时间");
    var exit=Stamp("缩短月笼加成",moon,limit);
    g.Wire(Own("swapOut"),exit);
    g.Wire(Test(exit,shield,"带结晶护盾切出"),graceStart);
  }
  internal void Gleaming(bool intent){
    var level=Team("sum","moonsign","全队月兆等级");
    var moon=Op("gt",level,g.Const(0),"队伍具有月兆");
    int duration=intent?240:480;
    string name=intent?"穹境示现之夜 · 暴击率":"纺月的夜歌 · 全队精通";
    string prefix=intent?"gleaming-moon-intent-":"gleaming-moon-devotion-";
    var intervals=Number(duration,"持续帧");
    var team=g.N("objects","全队",n=>n.Text="team");
    BlueprintNode trigger,strength;
    if(intent){
      var reacted=Reactions("lunarcharged","lunarcrystallize","lunarbloom");
      trigger=Test(Listen("reaction"),All(Actor("isActive"),reacted),"持有者在场时队伍触发月反应");
      var tier=Op("multiply",Percent(15,"初辉暴击率"),MoonFactor(),"按月兆提高暴击率");
      strength=AsPercent(When(moon,tier,g.Const(0),"按月兆获得暴击率"));
    }else{
      var elemental=Any(SkillImpact.Elements.Take(7).Select(el=>g.N("eventElement",ActorOps.AuraName(el)+"伤害",n=>n.Element=el)));
      trigger=Own("damage",false,All(moon,elemental));
      strength=AsAmount(Op("multiply",Number(60,"初辉元素精通"),MoonFactor(),"按月兆提高精通"));
    }
    var bonus=Timed(trigger,name,duration,ModSignature.Panel,intent?"cr":"em",strength,target:intent?"self":"team");
    bonus.Hitlag=false;
    g.Data(intervals,bonus,"duration");
    ReplaceShared(bonus,prefix+(intent?"cr":"em"));
    var enhance=ReactionBonus("lunarcharged,directlunarcharged,lunarbloom,lunarcrystallize,directlunarcrystallize",
      "月反应伤害加成",Percent(10,"月反应伤害加成"));
    var buff=Grant("全队月反应伤害",duration,1,("月反应伤害加成",enhance));
    g.Wire(team,buff,"objects","objects");g.Data(intervals,buff,"duration");g.Wire(bonus,buff);
    buff.Hitlag=false;ReplaceShared(buff,prefix+"reaction");
  }
  internal void Viridescent(){
    var allowed=Op("not",Tag("amped","catalyzed"),null,"排除增幅与激化伤害");
    void Bonus(string tags,string name,int amount){
      var def=ReactionBonus(tags,name,Percent(amount,name),allowed);
      g.Wire(def,bind,ModifierNodes.AddSlot(bind,name),"effect");
    }
    Bonus("swirl","扩散伤害加成",60);
    Bonus("reactionstellarswirl,stellarswirl","星扩散伤害加成",20);
    var target=g.N("objects","本次发生反应或受到扩散伤害的敌人",n=>n.Text="target");
    var delta=Number(-.4,"抗性变化量");
    var frames=Number(600,"减抗持续帧");
    var reaction=Listen("reaction");
    var first=OwnEvent(reaction,true,Reactions("swirl","stellarswirl"));
    var secondary=Own("damage",true,Tag("swirl"));
    foreach(var el in Crystallizable){
      string title=ActorOps.AuraName(el);
      var debuff=g.Cmd("skillResist","降低"+title+"抗性","vv"+el,value:delta,
        configure:n=>{n.Element=el;n.Duration=600;n.Hitlag=true;n.PublicKey=true;});
      g.Wire(target,debuff,"objects","objects");g.Data(frames,debuff,"duration");
      var primary=g.N("equipBranch","被扩散元素为"+title);
      var splash=g.N("equipBranch","扩散伤害为"+title);
      g.Wire(first,primary,"in",el==Crystallizable[0]?"then":"else");
      g.Wire(secondary,splash,"in",el==Crystallizable[0]?"then":"else");
      g.Data(MatchElement(reaction,"reactedElement",el),primary,"test");
      g.Data(g.N("eventElement",title+"伤害",n=>n.Element=el),splash,"test");
      g.Wire(primary,debuff);g.Wire(splash,debuff);
      first=primary;secondary=splash;
    }
  }
  internal void Petra(){
    var shield=Listen("shield");
    var crystal=BranchField(shield,"crystallize","拾取结晶护盾");
    var check=Test(crystal,Actor("isActive"),"持有者在场");
    var bonus=Percent(35,"对应元素伤害加成");
    var team=g.N("objects","全队",n=>n.Text="team");
    var time=Number(600,"持续帧");
    foreach(var el in Crystallizable){
      string label=ActorOps.AuraName(el);
      var match=g.N("equipBranch",label+"晶片");
      g.Data(MatchElement(shield,"elementId",el),match,"test");
      g.Wire(check,match,"in",el==Crystallizable[0]?"then":"else");
      var def=Definition(ModSignature.Panel,el+"%",bonus,null,false);
      var buff=Grant("全队"+label+"伤害加成",600,1,(label+"伤害",def));
      ReplaceShared(buff,"archaic-4pc");
      g.Wire(team,buff,"objects","objects");g.Data(time,buff,"duration");
      g.Wire(match,buff);
      if(el=="hydro")g.Wire(Test(Listen("reaction"),All(Actor("isActive"),Reactions("lunarcrystallize")),"前台触发月结晶"),buff);
      check=match;
    }
  }
}
