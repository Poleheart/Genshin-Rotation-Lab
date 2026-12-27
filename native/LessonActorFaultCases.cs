namespace Rotation;

// Optional cases use the same compiler and simulator as the primary task.
// Keep them out of the graphs that the learner eventually exports.
sealed partial class FrostGraphs {
  internal static void PerEnemy(J package,bool energy){
    const string slot="burst",count="错例 · 本轮命中目标数";
    var doc=Read(package,slot);
    var bonus=doc.Groups.FirstOrDefault(g=>g.Nodes.Any(n=>n.Type=="skillEnergy"))
      ??throw new InvalidDataException("请保留首次有效脉冲的回能节点组。");
    var call=Nodes(doc).Single(n=>n.Type=="skillGroup"&&n.Key==bonus.Id);
    var scope=doc.Groups.FirstOrDefault(g=>g.Nodes.Contains(call));
    var flow=SkillCanvas.LessonPart(doc,scope);
    var report=(scope?.Nodes??doc.Nodes).First(n=>n.Type=="skillResultRead");
    var inWire=(scope?.Links??doc.Links).Single(l=>l.To.Node==call.Id&&l.To.Port=="in");
    SkillCanvas.LessonPart(doc).Resource(count,32);
    var copy=flow.N("skillWrite","每轮取得实际目标数",n=>n.Stack=count);
    flow.Wire(report,copy,"value","count");
    inWire.To=new(copy.Id,"in");flow.Wire(copy,call);
    var sub=SkillCanvas.LessonPart(doc,bonus);
    var destinations=bonus.Nodes.Where(n=>!energy||n.Type=="skillEnergy").Select(n=>n.Id).ToHashSet();
    var wires=bonus.Links.Where(l=>destinations.Contains(l.To.Node)).ToArray();
    var source=bonus.Nodes.Single(n=>n.Type=="varGet"&&n.Stack==(energy?Refund:Shell)&&wires.Any(l=>l.From.Node==n.Id));
    var multiplied=sub.Op("multiply",source,sub.Get(count),"按目标数量发放"+(energy?"元素能量":"霜印"));
    foreach(var l in wires.Where(l=>l.From.Node==source.Id))l.From=new(multiplied.Id,"product");
    Save(package,slot,doc);
  }

  internal static void DetachedMastery(J package){
    const string slot="burst";
    var doc=Read(package,slot);
    var effect=doc.Nodes.First(n=>n.Type=="bindFieldModifier");
    // Same amount at entry, but time alone cannot model leaving the area.
    effect.Type="createBuff";effect.Name="仅按固定时长回收";
    effect.Formula=BuffClosure.New();effect.Key="lingering";effect.Max=1;effect.Duration=300;
    foreach(var l in doc.Links.Where(l=>l.To.Node==effect.Id&&l.To.Port=="effect"))l.To=new(effect.Id,"first");
    Save(package,slot,doc);
  }
}

sealed partial class FrostDesk {
  bool Variant=>State["variant"].Yes();
  FrostCard Case=>Variant?Card.Id switch{
    "D4"=>Card with{
      Fault="前台在 F121 离开结界后仍有增益",
      Hint="检查成员离开与修正失效是否在同一帧。只设固定持续帧会遗漏提前离开与切人的情况。",
      Repair="把修正绑定到结界与成员",Wrong="把持续时间调成 120 帧"
    },
    "D6"=>Card with{
      Fault="双桩的首轮获得了两层霜印",
      Hint="目标数用于判断这一轮是否有效。计数按领域实例结算，首轮没有命中时仍可在下轮触发。",
      Repair="首次有效脉冲只发一份霜印",Wrong="把技能的霜印上限改成 1"
    },
    _=>Card
  }:Card;
}
