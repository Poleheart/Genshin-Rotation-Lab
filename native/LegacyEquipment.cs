namespace Rotation;

// Compatibility boundary. The live compiler and runtime use createBuff only.
// ExportV1 is reserved for reading the old ABI in baseline/migration checks.
sealed partial class IrResult { internal BlueprintIr.LegacyEffects Imported; }
static partial class BlueprintIr {
  internal static IrResult ExportV1(BlueprintDoc doc,bool exposeInputs=false)=>CompileDocument(doc,exposeInputs,null,true);
  internal sealed class LegacyEffects(Dictionary<string,BlueprintNode> nodes,
    Dictionary<string,BlueprintLink> incoming,IrResult result,bool exportV1) {
    readonly HashSet<J> imported=new(ReferenceEqualityComparer.Instance);
    internal bool Owns(J action)=>imported.Contains(action);
    internal void Permanent(BlueprintDoc d,Obj spec,Arr rules){
      var old=new Arr();
      foreach(var node in BlueprintTemplates.Permanent(d)){
        if(exportV1)old.Add(Buff(node,nodes,incoming,result));
        else rules.Add(result.Mark(new Obj{["event"]="equip",["do"]=new Arr(Action(node))},node.Id));
      }
      if(old.Count>0)spec["mods"]=old;
    }
    internal Obj Action(BlueprintNode n){
      if(n.Type!="buff")return null;
      var source=Buff(n,nodes,incoming,result);
      if(exportV1)return new Obj{["type"]="buff",["buff"]=source};
      var spawn=new Obj{["key"]=n.Id,["exclusive"]=source["key"].Str(),["duration"]=Math.Max(0,n.Duration),
        ["hitlag"]=n.Hitlag,["minPieces"]=n.SetCount,["policy"]="replace",["limit"]=64,["bindLayer"]=true,
        ["effects"]=new Arr(new Obj{["id"]="first",["source"]=source,["formula"]=new Obj{["local"]="live.first"}})};
      var op=result.Mark(new Obj{["type"]="createBuff",["spawn"]=spawn},n.Id);
      imported.Add(op);return op;
    }
  }
  static Obj Buff(BlueprintNode node, Dictionary<string, BlueprintNode> nodes,
    Dictionary<string, BlueprintLink> incoming, IrResult result) {
    var buff = new Obj {
      ["kind"] = node.BuffKind,
      ["key"] = string.IsNullOrWhiteSpace(node.Key) ? "buff-" + node.Id : node.Key
    };
    if (node.BuffKind is "stat" or "attack") buff["stat"] = node.Stat;
    if (node.BuffKind is "react" or "attack") buff["tags"] = Tags(node.Tags);
    buff["value"] = Expr(node, "value", node.Value, nodes, incoming, result);
    if (node.Duration > 0) buff["duration"] = node.Duration;
    if (node.Hitlag) buff["hitlag"] = true;
    if (node.SetCount > 0) buff["setCount"] = node.SetCount;
    if (!string.IsNullOrWhiteSpace(node.Status))
      buff["when"] = new Arr(new Obj { ["gameStatusActive"] = node.Status.Trim() });
    return result.Mark(buff,node.Id,"value");
  }

}
