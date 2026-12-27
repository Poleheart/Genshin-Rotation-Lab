namespace Rotation;

// A target link is the only binding in an edited document. Stack on a v1
// equipment node is a legacy lookup key, never the identity of the declaration.
sealed class StackBindings {
  internal const string Input="target", Output="reference";
  internal static bool Uses(BlueprintNode n) => n.Type is "addStack" or "resetStacks" or "stackCount"
    || n.Type=="condition" && n.Check is "stacksAtLeast" or "stacksBelow";
  internal static bool IsReference(BlueprintLink link)=>link?.To?.Port==Input && link.From?.Port==Output;
  internal readonly Dictionary<string,BlueprintNode> Declarations=new(StringComparer.Ordinal);
  internal readonly Dictionary<string,BlueprintNode> Targets=new(StringComparer.Ordinal);
  internal readonly Dictionary<string,List<BlueprintNode>> Users=new(StringComparer.Ordinal);
  internal readonly Dictionary<string,string> Missing=new(StringComparer.Ordinal);

  internal StackBindings(BlueprintDoc doc) {
    foreach(var n in doc.Nodes)
      if(n?.Type=="stackGroup" && !string.IsNullOrEmpty(n.Id))Declarations.TryAdd(n.Id,n);
    var keys=Declarations.Values.Where(n=>!string.IsNullOrWhiteSpace(n.Key)).ToLookup(n=>n.Key,StringComparer.Ordinal);
    var links=doc.Links.Where(IsReference).ToLookup(l=>l.To.Node);
    foreach(var n in doc.Nodes.Where(n=>n!=null && !string.IsNullOrEmpty(n.Id) && Uses(n))){
      var edge=links[n.Id].FirstOrDefault();
      BlueprintNode target=null;
      if(edge!=null)Declarations.TryGetValue(edge.From.Node??"",out target);
      else if(!string.IsNullOrEmpty(n.Stack) && keys[n.Stack].Count()==1)target=keys[n.Stack].First();
      if(target==null){
        Missing[n.Id]=edge?.From.Node??(!string.IsNullOrEmpty(n.MissingStack)?n.MissingStack:n.Stack??"");
        continue;
      }
      Targets[n.Id]=target;
      if(!Users.TryGetValue(target.Id,out var users))Users[target.Id]=users=new();
      users.Add(n);
    }
  }
  internal static void ImportLegacy(BlueprintDoc doc){
    doc.Version=Blueprint.Version;
    var attached=doc.Links.Where(l=>l.To.Port=="in").Select(l=>l.To.Node).ToHashSet();
    foreach(var b in doc.Nodes.Where(n=>n.Type=="buff"&&attached.Contains(n.Id)))b.RequireExec=true;
    var index=new StackBindings(doc);
    foreach(var node in doc.Nodes.Where(Uses)){
      if(string.IsNullOrEmpty(node.Stack))continue;
      if(!doc.Links.Any(l=>l.To.Node==node.Id&&l.To.Port==Input)){
        if(index.Targets.TryGetValue(node.Id,out var target))Bind(doc,node,target);
        else node.MissingStack=node.Stack;
      }
      node.Stack="";
    }
  }
  internal static void Bind(BlueprintDoc doc,BlueprintNode user,BlueprintNode declaration){
    if(!Uses(user) || !doc.Nodes.Contains(user) || declaration!=null &&
       (declaration.Type!="stackGroup" || !doc.Nodes.Contains(declaration)))
      throw new InvalidOperationException("叠层引用必须位于同一张图内。");
    doc.Links.RemoveAll(l=>l.To.Node==user.Id&&l.To.Port==Input);
    user.Stack=user.MissingStack="";
    if(declaration!=null)doc.Links.Add(new(){Id=Blueprint.NewLinkId(),
      From=new(declaration.Id,Output),To=new(user.Id,Input)});
  }
  internal static void RebindMissing(BlueprintDoc doc,string key,BlueprintNode declaration){
    if(string.IsNullOrEmpty(key))throw new ArgumentException("未绑定的引用需要分别选择。");
    var refs=new StackBindings(doc);
    foreach(var user in doc.Nodes.Where(n=>refs.Missing.GetValueOrDefault(n.Id)==key))
      Bind(doc,user,declaration);
  }
  internal static void Delete(BlueprintDoc doc,HashSet<string> ids){
    var index=new StackBindings(doc);
    foreach(var id in ids)
      if(index.Users.TryGetValue(id,out var users))
        foreach(var user in users){
          user.MissingStack=index.Declarations[id].Key+" · "+id;
          user.Stack="";
        }
    doc.Nodes.RemoveAll(n=>ids.Contains(n.Id));
    doc.Links.RemoveAll(l=>ids.Contains(l.From.Node)||ids.Contains(l.To.Node));
  }
  internal static string FreeKey(BlueprintDoc doc,string prefix="stack"){
    var keys=doc.Nodes.Where(n=>n.Type=="stackGroup").Select(n=>n.Key).ToHashSet();
    for(int i=1;;i++)if(!keys.Contains(prefix+i))return prefix+i;
  }
  // Lower stable references to the existing Go IR only on a private snapshot.
  internal static BlueprintDoc ForEngine(BlueprintDoc source){
    var doc=Blueprint.Parse(Blueprint.Serialize(source));
    var index=new StackBindings(doc);
    foreach(var n in doc.Nodes.Where(Uses))
      if(index.Targets.TryGetValue(n.Id,out var target))n.Stack=target.Key;
    return doc;
  }
}
