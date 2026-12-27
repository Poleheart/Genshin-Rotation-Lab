namespace Rotation;

// Compiles the stage 02 graph to the IR that engine/source/pkg/blueprint reads.
// Exec links become rules, data links become value expressions and stack group
// nodes become the stack table. Everything is validated first so a bad graph
// never reaches the engine.
static partial class BlueprintIr {
  public const string Format = "genshin-rotation/blueprint-ir";
  public const int Version = 1;

  public static IrResult Compile(BlueprintDoc doc, bool exposeInputs = false,AnalysisCache cache=null)
    =>CompileDocument(doc,exposeInputs,cache,false);
  static IrResult CompileDocument(BlueprintDoc doc,bool exposeInputs,AnalysisCache cache,bool exportV1){
    var source=doc;
    var analysis=new GraphAnalysis(doc,true,cache);
    bool mutedEntry=NodeMute.HasMutedEntry(doc);
    doc=analysis.Effective;
    var issues=analysis.Issues;
    var result = new IrResult { Issues = issues, ExposeInputs = exposeInputs, GearParameters=true };
    if (issues.Any(i => i.Level == IssueLevel.Error)) return result;

    doc=StackBindings.ForEngine(analysis.Program());
    result.SkillDefinitions=doc.Groups;
    BehaviorGraph.Validate(doc,issues,true);
    if(issues.Any(i=>i.Level==IssueLevel.Error))return result;
    var incoming = doc.Links
      .GroupBy(l => l.To.Node + "\u0001" + l.To.Port)
      .ToDictionary(g => g.Key, g => g.First());
    var nodes = doc.Nodes.ToDictionary(n => n.Id);
    var spec = new Obj {
      ["id"] = string.IsNullOrWhiteSpace(doc.Id) ? "bp_ir" : doc.Id,
      ["name"] = doc.Name
    };

    BehaviorGraph.MountVariables(doc,spec,result);
    SkillIr.BindMotion(doc,spec,nodes,incoming,result);
    if(BuffMigration.Has(doc))
      result.Imported=new LegacyEffects(nodes,incoming,result,exportV1);

    CompileStacks(doc,nodes,incoming,result,spec);
    var rules = new Arr();
    if(result.Imported!=null)result.Imported.Permanent(doc,spec,rules);
    CompileHooks(doc,nodes,incoming,result,rules,true);
    if (rules.Count > 0) spec["rules"] = rules;
    SharedNodes.Exports(spec,doc,nodes,incoming,result,source);
    if (!mutedEntry && rules.Count == 0 && spec["mods"]==null && spec["reads"]==null)
      result.Issues.Add(new Issue("ir.empty", IssueLevel.Error, "蓝图没有事件或常驻效果，无法装备。"));
    CheckLiveCycles(spec,result);
    SkillIr.CheckAreaContexts(spec,result);
    result.Spec = spec;
    return result;
  }

  internal static void CompileStacks(BlueprintDoc doc, Dictionary<string,BlueprintNode> nodes,
    Dictionary<string,BlueprintLink> incoming,IrResult result,Obj spec){
    var issues=result.Issues;
    // Stack groups first: rules and conditions reference them by key.
    var stacks = new Arr();
    foreach (var node in doc.Nodes.Where(n => n.Type == "stackGroup")) {
      var stack = new Obj {
        ["id"] = node.Key, ["name"] = string.IsNullOrWhiteSpace(node.Name) ? node.Key : node.Name,
        ["max"] = Math.Max(1, node.Max)
      };
      if (node.Duration > 0) stack["duration"] = node.Duration;
      if (node.Rotate) stack["rotate"] = true;
      if (node.Hitlag) stack["hitlag"] = true;
      if (!string.IsNullOrWhiteSpace(node.Status)) {
        stack["activeWhile"] = node.Status.Trim();
        if (!doc.Nodes.Any(n => (n.Type == "buff" && n.Key == node.Status.Trim() || n.Type=="createBuff"&&n.Exclusive==node.Status.Trim()) && n.Duration > 0))
          result.Issues.Add(new Issue("stack.binding", IssueLevel.Error, "绑定效果需要引用本蓝图的限时效果键。", node.Id));
      }
      if (node.ICD > 0) stack["icd"] = node.ICD;
      StackOptions.Settings(node,stack,result);
      SkillIr.WiredNode(stack,node,nodes,incoming,result);
      var onAdd = Chain(Next(doc, node, "added"), doc, nodes, incoming, result, 1);
      if (onAdd.Count > 0) stack["onAdd"] = new Arr(onAdd.ToArray());
      stacks.Add(result.Mark(stack,node.Id));
    }
    if (stacks.Count > 0){
      StackOptions.ValidateCallbacks(stacks,doc,issues);
      spec["stacks"]=stacks;
    }
  }
  internal static void CompileHooks(BlueprintDoc doc, Dictionary<string,BlueprintNode> nodes,
    Dictionary<string,BlueprintLink> incoming,IrResult result,Arr rules,bool equipment){
    foreach (var node in doc.Nodes.Where(n => n.Type=="event"||equipment&&n.Type=="listen")) {
      var steps = Chain(Next(doc, node, "then"), doc, nodes, incoming, result, 0);
      var rule = new Obj { ["event"] = node.Event, ["who"] = node.Who };
      if(node.Type=="listen")rule=new Obj{["event"]="listen",["listen"]=SharedNodes.Listen(node)};
      else StackOptions.Filter(node,rule,result);
      var when = new Arr();
      var actions = new Arr();
      bool acted = false;
      foreach (var step in steps) {
        if (step["stackAtLeast"] != null || step["stackBelow"] != null || step["statusActive"] != null ||
            step["gameStatusActive"] != null || step["isActive"] != null || step["setCountAtLeast"] != null ||
            step["attackTagIn"] != null) {
          if (acted) result.Issues.Add(new Issue("ir.order", IssueLevel.Error,
            "条件必须放在效果之前。", node.Id));
          when.Add(step);
        } else {
          acted = true;
          actions.Add(step);
        }
      }
      if (when.Count > 0) rule["when"] = when;
      rule["do"] = actions;
      rules.Add(result.Mark(rule,node.Id));
    }
  }

  // A chain is the linear sequence of exec nodes after a start port. Timers wrap
  // the remaining chain into a scheduled action.
  static List<Obj> Chain(BlueprintNode start, BlueprintDoc doc, Dictionary<string, BlueprintNode> nodes,
    Dictionary<string, BlueprintLink> incoming, IrResult result, int depth) {
    var steps = new List<Obj>();
    if (depth > 16) {
      result.Issues.Add(new Issue("ir.depth", IssueLevel.Error, "效果链过长或存在循环。"));
      return steps;
    }
    var visited = new HashSet<string>();
    var node = start;
    while (node != null) {
      if (!visited.Add(node.Id)) {
        result.Issues.Add(new Issue("ir.cycle", IssueLevel.Error, "效果链出现循环。", node.Id));
        break;
      }
      if(++result.StepCount>8192){
        result.Issues.Add(new("ir.budget",IssueLevel.Error,"执行路径展开超过 8192 步。",node.Id));return steps;
      }
      if(!result.GearParameters||BehaviorGraph.ProgramNode(node.Type)){
        var program=SkillIr.Program(doc,node,nodes,incoming,result);
        if(program.Count>0)steps.Add(result.Mark(new Obj{["type"]="behavior",["behavior"]=program},node.Id));
        return steps;
      }
      if(SharedNodes.Operation(node.Type)){
        var sharedOp=SharedNodes.Command(node,nodes,incoming,result,k=>Expr(node,k,0,nodes,incoming,result));
        Arr Arm(string p)=>new Arr(Chain(Next(doc,node,p),doc,nodes,incoming,result,depth+1).ToArray());
        steps.Add(sharedOp);
        if(node.Type=="forObjects")sharedOp["do"]=Arm("each");
        if(node.Type is "publish" or "sharedWrite" or "startListener" or "stopListener"){
          sharedOp["do"]=Arm("then");sharedOp["else"]=Arm("fail");return steps;
        }
        node=Next(doc,node,"then");continue;
      }
      if(node.Type is "createBuff" or "writeBuff" or "removeBuff" or "refreshBuff" or "extendBuff"){
        var action=ClosureAction(node,nodes,incoming,result);
        if(SharedNodes.Set(node,"objects",nodes,incoming,result) is Obj recipients)action["targets"]=recipients;
        var failure=Chain(Next(doc,node,"fail"),doc,nodes,incoming,result,depth+1);
        if(failure.Count>0)action["else"]=new Arr(failure.ToArray());
        steps.Add(result.Mark(action,node.Id));
        node=Next(doc,node,"then");continue;
      }
      if(node.Type=="equipBranch"){
        Arr Arm(string port)=>new Arr(Chain(Next(doc,node,port),doc,nodes,incoming,result,depth+1).ToArray());
        steps.Add(result.Mark(new Obj{
          ["type"]="choose",["test"]=Expr(node,"test",0,nodes,incoming,result),
          ["do"]=Arm("then"),["else"]=Arm("else")
        },node.Id));return steps;
      }
      if (node.Type == "timer") {
        var rest = Chain(Next(doc, node, "then"), doc, nodes, incoming, result, depth + 1);
        steps.Add(result.Mark(SkillIr.WiredNode(new Obj {
          ["type"] = "schedule", ["ref"]=node.Id, ["delay"] = Math.Max(0, node.Delay),
          ["do"] = new Arr(rest.ToArray())
        },node,nodes,incoming,result),node.Id));
        return steps;
      }
      var step = result.Imported?.Action(node)??Step(node, nodes, incoming, result);
      if(node.Type=="condition"&&(depth>0||steps.Any(x=>(x["type"]?.Str() is "createBuff" or "changeBuff")&&result.Imported?.Owns(x)!=true)))step=new Obj{["type"]="guard",["guard"]=step};
      if (step != null) steps.Add(result.Mark(step,node.Id));
      node = Next(doc, node, "then");
    }
    return steps;
  }

  internal static Obj Step(BlueprintNode node, Dictionary<string, BlueprintNode> nodes,
    Dictionary<string, BlueprintLink> incoming, IrResult result) {
    switch (node.Type) {
      case "cancelTask":return new Obj{["type"]="cancelTask",["ref"]=incoming[node.Id+"\u0001target"].From.Node};
      case "mount" or "unmount":{
        var def=nodes[incoming[node.Id+"\u0001target"].From.Node];
        string key="ref-"+def.Id;
        if(node.Type=="unmount")return new Obj{["type"]="unmount",["ref"]=key};
        var mod=result.Mark(new Obj{["kind"]="stat",["stat"]=def.Stat,["key"]=key,
          ["value"]=Expr(def,"value",0,nodes,incoming,result)},def.Id,"ref");
        return new Obj{["type"]="mount",["buff"]=mod};
      }
      case "condition":
        return SkillIr.WiredNode(Condition(node, result),node,nodes,incoming,result);
      case "addStack":
        return new Obj { ["type"] = "addStack", ["stack"] = node.Stack };
      case "resetStacks":
        return new Obj { ["type"] = "resetStacks", ["stack"] = node.Stack };
      case "output":
        return null;
      default:
        result.Issues.Add(new Issue("ir.node", IssueLevel.Error,
          $"「{Blueprint.Title(node.Type)}」节点不能放在效果链里。", node.Id));
        return null;
    }
  }

  static Obj Condition(BlueprintNode node, IrResult result) {
    var obj = new Obj();
    switch (node.Check) {
      case "stacksAtLeast":
        obj["stackAtLeast"] = new Obj { ["id"] = node.Stack, ["value"] = Math.Max(0, node.Num) };
        break;
      case "stacksBelow":
        obj["stackBelow"] = new Obj { ["id"] = node.Stack, ["value"] = Math.Max(0, node.Num) };
        break;
      case "status":
        obj["statusActive"] = node.Status;
        break;
      case "gameStatus":
        obj["gameStatusActive"] = node.Status;
        break;
      case "active":
        obj["isActive"] = true;
        break;
      case "setCount":
        obj["setCountAtLeast"] = Math.Max(0, node.Num);
        break;
      case "tag":
        obj["attackTagIn"] = Tags(node.Tags);
        break;
      default:
        result.Issues.Add(new Issue("ir.condition", IssueLevel.Error,
          $"不支持的条件「{node.Check}」。", node.Id));
        break;
    }
    return obj;
  }

  static Arr Tags(string tags) => new(
    (tags ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Select(t => (JsonNode)JsonValue.Create(t)).ToArray());

  // Data links compile to the small expression tree the engine evaluates.
  internal static JsonNode Expr(BlueprintNode node, string port, double fallback,
    Dictionary<string, BlueprintNode> nodes, Dictionary<string, BlueprintLink> incoming, IrResult result,
    int depth = 0) => SkillIr.Expr(node,port,fallback,nodes,incoming,result,depth);

  static BlueprintNode Next(BlueprintDoc doc, BlueprintNode node, string port) {
    var link = doc.Links.FirstOrDefault(l => l.From.Node == node.Id && l.From.Port == port);
    return link == null ? null : doc.Nodes.FirstOrDefault(n => n.Id == link.To.Node);
  }

  // Wrap one compiled spec in the document gcsim expects from -blueprint.
  public static string Document(JsonObject spec, string who, string kind) => new Obj {
    ["format"] = Format,
    ["version"] = Version,
    ["items"] = new Arr(new Obj { ["who"] = who, ["kind"] = kind, ["spec"] = spec })
  }.ToJsonString();
}

sealed partial class IrResult {
  internal bool GearParameters;
  public JsonObject Spec;
  public bool ExposeInputs;
  internal int StepCount;
  public Dictionary<string,Obj> Inputs = new();

  // Only reached values form a public interface. A skill keeps its original
  // literal for compile-time checks. The plan binder strips the marker before Go.
  internal Obj InputValue(BlueprintNode p,string id,string name,double value){
    var literal=new Obj{["const"]=p.Unit=="percent"?value/100:value};
    if(!ExposeInputs||p.Type!="input"||!p.Exposed||
       !(p.Unit is "number" or "percent"||!GearParameters&&p.Unit is "integer" or "factor" or "amount"))return literal;
    var entry=new Obj{["id"]=id,["name"]=string.IsNullOrWhiteSpace(name)?"输入":name,
      ["unit"]=p.Unit=="percent"?"percent":"number",["default"]=p.Value,["value"]=value};
    if(p.Unit=="integer"){
      if(value!=Math.Truncate(value)){Issues.Add(new("input.integer",IssueLevel.Error,"公开整数输入需要整数值。",p.Id));return literal;}
      entry["integer"]=true;entry["min"]=-1e9;entry["max"]=1e9;
    }
    Inputs.TryAdd(id,entry);
    if(GearParameters)return new Obj{["inputId"]=id};
    literal["inputId"]=id;
    return literal;
  }
  public List<Issue> Issues = new();
  public bool Ok => Spec != null && Issues.All(i => i.Level != IssueLevel.Error);
}
