namespace Rotation;

sealed partial class IrResult {
  internal List<BlueprintGroup> SkillDefinitions=[];
}

static partial class SkillIr {
  // An execution group's data output is a read at the consumer's evaluation
  // point. Never run the command chain as part of a value expression.
  static J ReturnValue(BlueprintNode call,string socket,Dictionary<string,BlueprintNode> outer,
      Dictionary<string,BlueprintLink> inputs,IrResult r,int depth){
    var group=r.SkillDefinitions.FirstOrDefault(x=>x.Id==call.Key);
    var output=group?.Nodes.FirstOrDefault(n=>n.Type=="output"&&socket=="out."+n.Id);
    if(output==null||++r.ExpandedGroups>1024){
      r.Issues.Add(new("group.output",IssueLevel.Error,output==null?"执行组输出已失效。":"执行组展开超过上限。",call.Id,socket));
      return new Obj{["const"]=0};
    }
    var nodes=group.Nodes.ToDictionary(n=>n.Id);
    var incoming=group.Links.GroupBy(l=>l.To.Node+"\u0001"+l.To.Port).ToDictionary(x=>x.Key,x=>x.First());
    return InCall(call,group,outer,inputs,r,null,()=>Expr(output,"value",0,nodes,incoming,r,depth+1),depth);
  }
}
