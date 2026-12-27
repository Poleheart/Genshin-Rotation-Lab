using static Rotation.RuleBook;
namespace Rotation;

sealed partial class RuleCanvas {
  bool Cyclic(string id){
    var queue=new Queue<string>();queue.Enqueue(id);
    var seen=new HashSet<string>();
    while(queue.TryDequeue(out string current)){
      if(current==Group)return true;
      if(!seen.Add(current))continue;
      foreach(var n in List(Find(Doc,"groups",current),"nodes"))if(Op(n)=="call")queue.Enqueue(Ref(n));
    }
    return false;
  }
  internal IEnumerable<(string Type,string Label)> Options(){
    foreach(var (op,title) in FormulaNames.Ops){
      if(op is "input" or "param" or "attr" or "call" or "count" or "present" or "port" or "const")continue;
      string kind=op switch{
        "onePlus" or "minusOne" or "scalar" or "amount" or "factor" or "ratio"=>"转换",
        "and" or "or" or "not" or "select" or "eq" or "gt" or "ge" or "lt" or "le"=>"逻辑",
        _=>"数学"
      };
      yield return (op,kind+"　"+title+"    "+op);
    }
    foreach(var (unit,caption) in FormulaNames.Units)yield return("const/"+unit,"输入　常量 · "+caption+"    const "+unit);
    foreach(var g in List(Doc,"groups").Where(g=>!Cyclic(Id(g))))yield return("call/"+Id(g),"调用组　"+Title(g)+"    call");
    foreach(var port in List(Doc,"ports").Where(ModSignature.IsDirect))foreach(var op in new[]{"port","present","count"})
      yield return(op+"/"+Id(port),FormulaNames.Ops[op]+"　"+Title(port)+"    "+op);
    foreach(var a in List(Doc,"attributes"))yield return("attr/"+Id(a),"属性　"+Title(a)+"    attr");
    foreach(var (field,name) in Book.InputFields)yield return("input/"+field,(Book.Embedded?"步骤输入　":"命中输入　")+name+"    "+field);
  }
  internal BlueprintNode NewNode(string type,Point center){
    var bits=type.Split('/',2);
    string op=bits[0],key=bits.ElementAtOrDefault(1);
    if(!FormulaNames.Ops.TryGetValue(op,out var name)||op=="param")return null;
    var n=new Obj{["id"]=ID("n"),["name"]=name,["op"]=op,["x"]=Math.Round(center.X-105),["y"]=Math.Round(center.Y-36)};
    if(op=="const"){n["unit"]=key??"number";n["value"]=1;}
    else if(key!=null){
      n["ref"]=key;n["name"]=op=="input"?Book.InputFields.GetValueOrDefault(key,key):Title(Resolve(Doc,key));
    }
    int arity=FormulaNames.Arity(op);
    if(arity>0)n["args"]=new Arr(Enumerable.Repeat((J)null,arity).Select(_=>(J)"").ToArray());
    return Graph.Face(n);
  }
  internal bool Compatible(BlueprintNode target,PortDef input,PortType type){
    if(target.Rule is {} face&&FormulaNames.Arity(face.Op)>0)return Graph.InputFits(target,input.Id,type);
    return type==PortType.RuleAny||input.Type==PortType.RuleAny||type==input.Type;
  }
}

sealed partial class BlueprintPane {
  List<NodeChoice> RuleChoices(PortTag active){
    List<NodeChoice> result=[];
    if(rules.Graph==null)return result;
    if(active==null){
      result.Add(new(SocketInterfaces.Inputs,"接口　组输入    Group Input"));
      result.Add(new(SocketInterfaces.Outputs,"接口　组输出    Group Output"));
    }
    foreach(var (type,label) in rules.Options()){
      if(active==null){result.Add(new(type,label));continue;}
      var node=rules.NewNode(type,new());
      var (ins,outs)=Blueprint.Ports(node);
      var existing=sockets[active];
      foreach(var port in active.Input?outs:ins){
        if(!active.IsNew&&!(active.Input?rules.Compatible(existing.Host,existing.Def,port.Type):rules.Compatible(node,port,existing.Def.Type)))continue;
        if(active.IsNew&&port.Type==PortType.RuleAny)continue;
        result.Add(new(type,label+"  ›  "+port.Label,port.Id));
      }
    }
    return result;
  }
  PortType SocketType(SocketMark m,bool input)=>rules?.Graph.Guess(m.Host,m.Def,input)??m.Def.Type;
  string RuleConnectionProblem(PortTag src,PortTag dest){
    var s1=sockets[src];var s2=sockets[dest];
    if(!rules.Compatible(s2.Host,s2.Def,s1.Def.Type))
      return "单位不兼容  "+Blueprint.PortLabel(s1.Def.Type)+" → "+s2.Def.Label+"，请先换算。";
    var todo=new Queue<string>();todo.Enqueue(src.NodeId);
    var seen=new HashSet<string>();
    while(todo.TryDequeue(out var id)){
      if(id==dest.NodeId)return "此连线会形成公式循环。";
      if(seen.Add(id))foreach(var edge in s.Doc.Links.Where(l=>l.To.Node==id))todo.Enqueue(edge.From.Node);
    }
    return null;
  }
}
