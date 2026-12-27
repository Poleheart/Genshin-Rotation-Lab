namespace Rotation;

static class StackOptions {
  public static readonly string[] Policies=["忽略新层","覆盖最旧层","刷新全部时长"];
  public static readonly Dictionary<string,string> Reactions=new(){
    ["overload"]="超载",
    ["superconduct"]="超导",
    ["melt"]="融化",
    ["vaporize"]="蒸发",
    ["frozen"]="冻结",
    ["electrocharged"]="感电",
    ["swirl"]="扩散",
    ["crystallize"]="结晶",
    ["aggravate"]="超激化",
    ["spread"]="蔓激化",
    ["quicken"]="原激化",
    ["bloom"]="绽放",
    ["hyperbloom"]="超绽放",
    ["burgeon"]="烈绽放",
    ["burning"]="燃烧",
    ["lunarcharged"]="月感电",
    ["lunarbloom"]="月绽放",
    ["lunarcrystallize"]="月结晶",
    ["stellarconduct"]="星超导",
    ["stellarswirl"]="星扩散",
    ["shatter"]="碎冰",
  };
  static Obj Parameter(BlueprintNode node,IrResult ir,string field,string name,int v,int min,int max,string[] choices=null){
    string id=node.Id+"/"+field;
    var input=new Obj{["id"]=id,["name"]=node.Name+" · "+name,["unit"]="number",["value"]=v,["default"]=v,
      ["min"]=min,["max"]=max,["integer"]=true};
    if(choices!=null)input["choices"]=new Arr(choices.Select(x=>(JsonNode)JsonValue.Create(x)).ToArray());
    ir.Inputs.TryAdd(id,input);
    return new Obj{["settingId"]=id};
  }
  internal static void Settings(BlueprintNode n,Obj stack,IrResult ir){
    int mode=n.RefreshAll?2:n.Rotate?1:0;
    if(ir.ExposeInputs&&n.PublicSettings){
      stack.Remove("rotate");
      stack["max"]=Parameter(n,ir,"max","层数上限",n.Max,1,64);
      stack["duration"]=Parameter(n,ir,"duration","持续帧数",n.Duration,0,36000);
      stack["icd"]=Parameter(n,ir,"icd","最短触发间隔（帧）",n.ICD,0,36000);
      stack["policy"]=Parameter(n,ir,"policy","满层策略",mode,0,2,Policies);
    }else if(n.RefreshAll)stack["policy"]=2;
  }
  internal static void Filter(BlueprintNode node,Obj rule,IrResult ir){
    if(node.Event!="reaction"||!node.FilterReactions)return;
    var tags=new Arr();
    foreach(var key in node.Allowed.Distinct()){
      if(!Reactions.TryGetValue(key,out var name))continue;
      if(ir.ExposeInputs&&node.PublicSettings)
        tags.Add(new Obj{["tag"]=key,["enabled"]=Parameter(node,ir,"filter/"+key,name,1,0,1,["关闭","开启"])});
      else tags.Add(key);
    }
    rule["reactions"]=tags;
  }
  internal static void ValidateCallbacks(Arr stacks,BlueprintDoc d,List<Issue> issues){
    var edges=new Dictionary<string,List<string>>();
    void Collect(JsonNode action,List<string> targets){
      if(action["type"].Str()=="addStack")targets.Add(action["stack"].Str());
      foreach(var arm in new[]{"do","else"})if(action[arm] is Arr steps)
        foreach(var child in steps)Collect(child,targets);
    }
    foreach(var st in stacks){
      var targets=edges[st["id"].Str()]=new();
      if(st["onAdd"] is Arr steps)foreach(var action in steps)Collect(action,targets);
    }
    var active=new HashSet<string>();var done=new HashSet<string>();
    void Check(string key){
      if(done.Contains(key)||!edges.TryGetValue(key,out var targets))return;
      if(!active.Add(key)){
        var n=d.Nodes.First(x=>x.Type=="stackGroup"&&x.Key==key);
        issues.Add(new("stack.reentry",IssueLevel.Error,"叠层回调会重复触发自身，请断开循环执行线。",n.Id,"added"));return;
      }
      foreach(var target in targets)Check(target);
      active.Remove(key);done.Add(key);
    }
    foreach(var key in edges.Keys)Check(key);
  }
}
