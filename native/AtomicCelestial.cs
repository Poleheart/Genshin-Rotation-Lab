namespace Rotation;

sealed partial class AtomicEffects {
  BlueprintNode MatchId(BlueprintNode source,string el){
    var match=g.N("eventElement","符合"+ActorOps.AuraName(el),n=>n.Element=el);
    g.Data(source,match,"elementId");return match;
  }
  BlueprintNode Summarize(BlueprintNode members,string method,string property,string detail,string title){
    var node=g.N("summarize",title,n=>{n.Text=method;n.Key=property;n.Stat=detail;});
    g.Wire(members,node,"objects","objects");return node;
  }
  BlueprintNode ElementMembers(BlueprintNode players,string el,string who){
    var set=g.N("filterSet",ActorOps.AuraName(el)+who,n=>{n.Text="player";n.Status="stable";n.Element=el;});
    g.Wire(players,set,"input","objects");return set;
  }
  internal void Celestial(){
    const string holder="celestialgift-4pc-holder",window="celestialgift-4pc-active",bonus=window+"-buff";
    var team=g.N("objects","全队",n=>n.Text="team");
    var others=g.N("objects","其他队员",n=>n.Text="others");
    var magic=Actor("hexerei");
    var rite=Op("ge",Summarize(team,"sum","hexerei","","全队魔导人数"),g.Const(2),"魔导秘仪");
    var duration=Number(1200,"战技增益持续帧");
    var enhanced=Percent(40,"魔导秘仪加成");
    var strength=AsPercent(When(rite,enhanced,Percent(20,"基础加成"),"按魔导人数选择"));
    BlueprintNode Marker(string key,string title){
      var buff=Grant(title,1200,1);ReplaceShared(buff,key);g.Data(duration,buff,"duration");return buff;
    }
    BlueprintNode Clear(string label)=>g.Cmd("skillReleaseClaim",label,bonus,configure:n=>n.Who="team");
    var active=Marker(window,"记录战技施放时间");
    g.Wire(Own("skill",true,magic),active);
    var self=Actor("element");
    var enter=Listen("swapIn");
    var incoming=FromEvent("element","切入角色的元素",enter);
    var drop=Clear("移除上一位前台的元素加成");
    g.Wire(Test(enter,All(magic,rite),"魔导秘仪下换人"),drop);
    var remaining=Summarize(team,"max","gameStatusLeft",window,"队伍剩余窗口最长者");
    var swap=Test(drop,Op("gt",remaining,g.Const(0),"战技增益未到期"),"沿用剩余时间");
    var alive=Op("gt",Summarize(team,"max","gameStatus",window,"队伍窗口有效"),g.Const(0),"仍有战技增益");
    BlueprintNode ChooseElement(BlueprintNode prev,string outlet,BlueprintNode source,string el,string label){
      var test=g.N("equipBranch",label+ActorOps.AuraName(el));
      g.Data(MatchId(source,el),test,"test");g.Wire(prev,test,"in",outlet);return test;
    }
    BlueprintNode Free(BlueprintNode set,string el,string who){
      var applied=Summarize(ElementMembers(set,el,who),"max","gameStatus",holder,"检查同元素持有者");
      return Op("eq",applied,g.Const(0),"未从持有者获得该元素加成");
    }
    var cast=active;
    foreach(var el in SkillImpact.Elements.Take(7)){
      string title=ActorOps.AuraName(el);
      cast=ChooseElement(cast,cast==active?"then":"else",self,el,"施放者为");
      swap=ChooseElement(swap,el==SkillImpact.Elements[0]?"then":"else",incoming,el,"切入者为");
      var check=Test(cast,Free(others,el,"队友"),"同元素其他持有者未占用");
      var mark=Marker(holder,"记录自身"+title+"增益");
      var release=Clear("施放者获得本元素加成");
      g.Chain(check,mark,release);
      var own=Timed(release,title+"持有者加成",1200,ModSignature.Panel,el+"%",strength,target:"team");
      ReplaceShared(own,holder+"-"+el);g.Data(duration,own,"duration");
      var free=Test(swap,Free(team,el,"角色"),"前台增益与持有者增益不重复");
      var def=Definition(ModSignature.Panel,el+"%",enhanced,alive,true);
      var extra=Grant(title+"前台加成",1200,1,(title,def));
      ReplaceShared(extra,bonus);g.Wire(free,extra);g.Data(remaining,extra,"duration");g.Wire(team,extra,"objects","objects");
    }
  }
}
