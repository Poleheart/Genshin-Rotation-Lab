namespace Rotation;

// The same ordered operands drive the canvas, expression compiler and preview.
static class FormulaOps {
  internal record Op(string Name,string Category,PortType Result,PortDef[] Inputs);
  const PortType N=PortType.Number,B=PortType.Boolean,I=PortType.Integer;
  static PortDef P(string id,string label,PortType type=N)=>new(id,label,type,true);
  static readonly PortDef[] Pair=[P("a","A"),P("b","B")],Single=[P("a","数值")],
    Flags=[P("a","A",B),P("b","B",B)];
  internal static readonly Dictionary<string,Op> All=new(){
    ["subtract"]=new("减法","数学",N,Pair),["divide"]=new("除法","数学",N,Pair),
    ["pow"]=new("幂","数学",N,[P("a","底数"),P("b","指数")]),["sqrt"]=new("开方","数学",N,Single),
    ["negate"]=new("取负","数学",N,Single),["modulo"]=new("取余","数学",N,Pair),
    ["bearing"]=new("从正上方顺时针方位角","数学",N,[P("a","相对 X"),P("b","相对 Y")]),
    ["orbitContact"]=new("圆周扫掠首次相交帧","数学",N,[
      P("a","目标相对 X"),P("b","目标相对 Y"),P("target","目标碰撞半径"),P("orbit","轨道半径"),
      P("reach","扫掠圆半径"),P("angle","初始角度（°）"),P("q4","第四象限帧数"),P("q3","第三象限帧数"),
      P("q2","第二象限帧数"),P("q1","第一象限帧数"),P("start","最早判定帧（未相交返回 -1）"),P("integerSpeed","每帧角速度取整（0 关闭）")]),
    ["lerp"]=new("线性插值","数学",N,[P("a","起点"),P("b","终点"),P("c","比例")]),
    ["min"]=new("最小值","数学",N,Pair),["max"]=new("最大值","数学",N,Pair),
    ["clamp"]=new("限制范围","数学",N,[P("a","数值"),P("b","下限"),P("c","上限")]),
    ["abs"]=new("绝对值","数学",N,Single),["floor"]=new("向下取整","数学",I,Single),
    ["ceil"]=new("向上取整","数学",I,Single),["round"]=new("四舍五入","数学",I,Single),
    ["asAmount"]=new("数值转基础量","转换",PortType.RuleAmount,Single),["asFactor"]=new("数值转倍率","转换",PortType.RuleFactor,Single),
    ["asPercent"]=new("数值转百分比","转换",PortType.Percent,[P("a","比例值（0.05 → 5%）")]),
    ["toNumber"]=new("整数转数值","转换",N,[P("a","整数",I)]),
    ["lt"]=new("小于","比较",B,Pair),["le"]=new("小于等于","比较",B,Pair),
    ["gt"]=new("大于","比较",B,Pair),["ge"]=new("大于等于","比较",B,Pair),
    ["eq"]=new("等于","比较",B,Pair),["ne"]=new("不等于","比较",B,Pair),
    ["and"]=new("与","逻辑",B,Flags),["or"]=new("或","逻辑",B,Flags),
    ["not"]=new("非","逻辑",B,[P("a","条件",B)]),
    ["select"]=new("按条件取值","逻辑",N,[P("test","条件",B),P("yes","为真"),P("no","为假")])
  };
  internal static bool IsPure(string type)=>MenuCatalog.IsNode(type)||All.ContainsKey(type)||type is "add" or "multiply" or "input" or "constant" or "output";
  internal static PortType Unit(string unit)=>unit switch{
    "amount"=>PortType.RuleAmount,"factor"=>PortType.RuleFactor,"percent"=>PortType.Percent,"text"=>PortType.Text,"integer"=>I,"boolean"=>B,_=>N};
  internal static bool Compatible(PortType from,PortType to)=>from==to||to==PortType.SceneSubject&&from is PortType.ObjectRef or PortType.ObjectSet||from==PortType.BuffEffect&&to==PortType.ModDefinition||from is PortType.Percent or PortType.Integer&&to==N||to==PortType.Menu&&from is N or I;
  internal static bool Valid(string unit,double value)=>double.IsFinite(value)&&unit switch{
    "boolean"=>value is 0 or 1,"integer"=>value==Math.Truncate(value),_=>true};
  internal static double? Calculate(string type,Func<string,double?> read){
    if(type=="orbitContact")return OrbitContact.Calculate(read);
    if(type=="select")return read("test") is double flag?read(flag!=0?"yes":"no"):null;
    var av=read("a");if(av==null)return null;
    double a=av.Value;
    if(type=="and"&&a==0)return 0;
    if(type=="or"&&a!=0)return 1;
    if(All.TryGetValue(type,out var op)&&op.Inputs.Length==1)return type switch{
      "sqrt"=>a<0?0:Math.Sqrt(a),"negate"=>-a,"abs"=>Math.Abs(a),"floor"=>Math.Floor(a),"ceil"=>Math.Ceiling(a),
      "round"=>Math.Round(a,MidpointRounding.AwayFromZero),"not"=>a==0?1:0,_=>a};
    if(read("b") is not double b)return null;
    return type switch{
      "bearing"=>a==0&&b==0?0:Math.Atan2(a,b)*180/Math.PI,
      "add"=>a+b,"multiply"=>a*b,"subtract"=>a-b,"divide"=>b==0?0:a/b,
      "pow"=>double.IsFinite(Math.Pow(a,b))?Math.Pow(a,b):0,"modulo"=>b==0?0:a%b,
      "lerp"=>read("c") is double f?a+(b-a)*f:null,
      "min"=>Math.Min(a,b),"max"=>Math.Max(a,b),
      "clamp"=>read("c") is double c?Math.Clamp(a,Math.Min(b,c),Math.Max(b,c)):null,
      "lt"=>a<b?1:0,"le"=>a<=b?1:0,"gt"=>a>b?1:0,"ge"=>a>=b?1:0,
      "eq"=>a==b?1:0,"ne"=>a!=b?1:0,"and" or "or"=>b==0?0:1,_=>null
    };
  }
  internal static JsonNode Emit(string type,Func<string,JsonNode> read){
    if(type is "asAmount" or "asFactor" or "toNumber" or "asPercent")return read("a");
    if(type is "add" or "multiply" or "min" or "max")
      return new Obj{[type=="multiply"?"mul":type]=new Arr(read("a"),read("b"))};
    return new Obj{["op"]=type,["args"]=new Arr(All[type].Inputs.Select(p=>read(p.Id)).ToArray())};
  }

  // One self-contained snapshot per instance. No path is followed during simulation.
  internal static IEnumerable<BlueprintNode> Parameters(BlueprintNode n)=>
    (n.Formula?.Nodes??[]).Where(p=>p?.Type=="input"&&p.Exposed&&!string.IsNullOrEmpty(p.Id)).DistinctBy(p=>p.Id);
  // Older group instances already have wires named "value". Pin the primary
  // socket before reordering/deleting an output. Labels are never identifiers.
  internal static IEnumerable<(BlueprintNode node,string key)> Results(BlueprintDoc d){
    int i=0;
    foreach(var output in (d?.Nodes??[]).Where(x=>x?.Type=="output")){
      string fallback=i++==0?"value":"out."+output.Id;
      yield return (output,string.IsNullOrEmpty(output.ResultSocket)?fallback:output.ResultSocket);
    }
  }
  internal static void PinResults(BlueprintDoc d){
    foreach(var (node,key) in Results(d))node.ResultSocket=key;
  }
  internal static string Problem(BlueprintDoc d){
    if(d==null||d.Kind!="formula"||d.Nodes==null||d.Links==null||!d.Nodes.Any(n=>n?.Type=="output"))
      return "公式组至少需要一个输出。";
    var keys=new HashSet<string>();
    foreach(var (output,key) in Results(d))
      if(!keys.Add(key)||key!="value"&&key!="out."+output.Id||output.Unit is not ("number" or "percent" or "integer" or "boolean"))
        return "公式组的输出编号重复或输出类型无效。";
    if(d.Nodes.Any(n=>n==null||n.Type==null||n.Unit=="text"||(n.Type=="formulaGroup"?n.Formula==null:!IsPure(n.Type)||n.Formula!=null)))
      return "公式组只接受纯运算、数值输入输出及有效的公式组快照。";
    if(d.Nodes.Count>256||d.Links.Count>512)return "单个公式组超出规模限制。";
    try{
      var validated=Blueprint.Parse(Blueprint.Serialize(d));
      var a=new GraphAnalysis(validated);
      validated=a.Effective;
      var err=a.Issues.FirstOrDefault(i=>i.Level==IssueLevel.Error);
      if(err!=null)return err.Message;
      // Reject exponential expansion before expression generation.
      int count=0;
      bool Safe(BlueprintDoc scope,int depth,Func<string,int,bool> parameter,string result=null){
        if(depth>16)return false;
        var nodes=scope.Nodes.ToDictionary(x=>x.Id);
        var edges=scope.Links.ToLookup(l=>(l.To.Node,l.To.Port),l=>l.From);
        bool Visit(BlueprintNode node,int level,string socket){
          if(level>16||++count>2048)return false;
          bool Port(string port,int next)=>edges[(node.Id,port)].All(src=>Visit(nodes[src.Node],next,src.Port));
          if(node.Type=="formulaGroup")return Safe(node.Formula,level+1,(id,d)=>Port("arg."+id,d),socket);
          if(node.Type=="input"&&node.Exposed&&parameter!=null)return parameter(node.Id,level+1);
          return Blueprint.Ports(node).In.All(p=>Port(p.Id,level+1));
        }
        var outputs=Results(scope).Where(x=>result==null||x.key==result).ToArray();
        return outputs.Length>0&&outputs.All(x=>Visit(x.node,depth,"value"));
      }
      if(!Safe(validated,0,null))return "公式组过深或展开后过大。";
    }catch(Exception e){return e.Message;}
    return null;
  }
  internal static T Expand<T>(BlueprintNode n,Func<BlueprintNode,double,T> literal,Func<string,Func<string,T>,T> op,string socket,Func<BlueprintNode,Func<string,T>,T> menu){
    var nodes=n.Formula.Nodes.ToDictionary(x=>x.Id);
    var edges=n.Formula.Links.ToLookup(l=>(l.To.Node,l.To.Port),l=>l.From);
    T Visit(BlueprintNode node,string result){
      if(node.Type is "input" or "constant"){
        var val=node.Type=="input"&&node.Exposed?n.Overrides.GetValueOrDefault(node.Id,node.Value):node.Value;
        return literal(node,val);
      }
      T Input(string port){
        var src=edges[(node.Id,port)].First();
        return Visit(nodes[src.Node],src.Port);
      }
      if(node.Type=="formulaGroup"){
        return Expand<T>(node,(p,v)=>{
          string port="arg."+p.Id;
          if(p.Type=="input"&&p.Exposed&&edges.Contains((node.Id,port)))return Input(port);
          return literal(new BlueprintNode{Id=p.Id,Type="constant",Unit=p.Unit,Value=v},v);
        },op,result,menu);
      }
      if(MenuCatalog.IsNode(node.Type)){
        T Read(string id){
          if(edges.Contains((node.Id,id)))return Input(id);
          var d=MenuCatalog.Find(node.Key);
          int index=Array.FindIndex(d.Keys,k=>"option."+k==id);
          double v=id=="menu"?MenuCatalog.Selected(node)??0:node.Overrides.GetValueOrDefault(d.Keys[index],index);
          return literal(new BlueprintNode{Id=node.Id,Type="constant",Value=v},v);
        }
        return menu(node,Read);
      }
      return node.Type=="output"?Input("value"):op(node.Type,Input);
    }
    return Visit(Results(n.Formula).Single(x=>x.key==socket).node,socket);
  }
  internal static JsonNode Compile(BlueprintNode n,Func<string,JsonNode> connected,IrResult result,string socket="value"){
    return Expand<JsonNode>(n,(p,value)=>{
      if(p.Type=="input"&&p.Exposed){
        var wired=connected(p.Id);if(wired!=null)return wired;
      }
      return result.InputValue(p,n.Id+"/"+p.Id,n.Name+" · "+p.Name,value);
    },Emit,socket,(p,read)=>MenuCatalog.Emit(p,null,read));
  }
}
