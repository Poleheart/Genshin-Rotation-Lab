namespace Rotation;

sealed partial class FrostGraphs {
  internal const string ZoneRadius="结界半径", Initial="首次脉冲延迟", Every="脉冲间隔", Power="脉冲倍率",
    Detached="脱离结界的计时器",PulseHit="脉冲 · 攻击与首次判定",PulseScope="脉冲 · 重新选取存活目标";
  internal static void GroupPulse(J package,double radius=6,int first=30,int interval=60,double ratio=100){
    var d=Read(package,"burst");var call=ZoneCall(d);var g=SkillCanvas.LessonPart(d);
    BlueprintNode Port(string name,string unit,double number,string guide){
      var input=d.Nodes.FirstOrDefault(n=>n.Type=="input"&&n.Name==name)??g.N("input",name);
      input.Unit=unit;input.Value=number;input.ParameterHint=guide;return input;
    }
    var width=Port(ZoneRadius,"number",radius,"圆形半径，单位为米，作用于前台成员和脉冲目标。");
    var start=Port(Initial,"integer",first,"从成功登记结界开始计算首次脉冲的帧数。");
    var gap=Port(Every,"integer",interval,"从上次脉冲到下次脉冲的帧数，与首次延迟分开。");
    var power=Port(Power,"percent",ratio,"1 级元素爆发的百分比倍率。100 表示 100% 攻击力。");
    if(!d.Groups.Any(t=>t.Name==PulseScope)){
      var range=PointInZone(d);
      g.Data(width,range,"width");
      g.Data(start,call,"arg."+ZoneId+"_first");
      g.Data(gap,call,"arg."+ZoneId+"_interval");
      var damage=d.Nodes.FirstOrDefault(n=>n.Type=="skillDamage")
        ??throw new InvalidDataException("请先在爆发根图完成脉冲发射，再进行封装。");
      var rate=d.Links.Single(l=>l.To.Node==damage.Id&&l.To.Port=="value");
      var final=g.N("multiply","爆发天赋 × 脉冲倍率");
      rate.To=new(final.Id,"a");g.Data(power,final,"b");g.Data(final,damage);
      // Use exactly the editor's group command. Keep the hit reader in its
      // callback scope, pass the probe through a typed group input.
      var launch=d.Nodes.Single(n=>n.Type=="skillLaunch");
      var ids=new HashSet<string>{launch.Id};
      var stop=new HashSet<string>(d.Nodes.Where(n=>n.Type is "input" or "skillRange" or "skillEntry" or "skillVar" or "skillProbe"
          ||n==call).Select(n=>n.Id));
      int last;
      do{
        last=ids.Count;
        foreach(var l in d.Links){
          if(ids.Contains(l.From.Node)&&!stop.Contains(l.To.Node))ids.Add(l.To.Node);
          if(ids.Contains(l.To.Node)&&!stop.Contains(l.From.Node))ids.Add(l.From.Node);
        }
      }while(last<ids.Count);
      if(SkillGroups.Encapsulate(d,ids,PulseHit) is {} err)throw new InvalidDataException(err);
      var scope=d.Nodes.Where(n=>n.Name==PulseHit||n.Type is "skillProbe" or "skillCenter").Select(x=>x.Id).ToArray();
      if(SkillGroups.Encapsulate(d,scope,PulseScope) is {} reason)throw new InvalidDataException(reason);
    }
    Save(package,"burst",d);
  }
  internal static void Ghost(J package,bool added){
    var d=Read(package,"burst");var g=SkillCanvas.LessonPart(d);
    if(added){
      // With no host, a stale timer that attacks from the player can hit
      // long after the zone expires. This is a real extra launch.
      var extra=g.Group("ghost",Detached);
      Shot(extra,Pulse,"cryo","burst",Talent(extra,100),radius:6,icd:"normal");
      var delay=g.Timer(330,Detached,g.Invoke("ghost"),"owner",Detached);
      g.Chain(g.Entry(Detached,"begin"),delay);
    }else{
      var take=d.Nodes.Where(n=>n.Name==Detached).Select(n=>n.Id).ToHashSet();
      foreach(var x in d.Links.Where(l=>take.Contains(l.From.Node)&&l.From.Port=="due").ToArray())take.Add(x.To.Node);
      d.Links.RemoveAll(l=>take.Contains(l.From.Node)||take.Contains(l.To.Node));
      d.Nodes.RemoveAll(n=>take.Contains(n.Id));
      d.Groups.RemoveAll(group=>group.Id=="ghost"&&group.Name==Detached);
    }
    Save(package,"burst",d);
  }
}
