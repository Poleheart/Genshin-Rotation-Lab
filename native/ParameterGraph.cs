namespace Rotation;

// Lower authoring conveniences on a copy. A parameter output forwards the
// incoming expression or a literal, never the action that owns the setting.
static class ParameterGraph {
  internal static BlueprintDoc Resolve(BlueprintDoc source,List<Issue> issues){
    static bool Needs(IEnumerable<BlueprintLink> edges)=>edges?.Any(e=>e?.To?.Port?.StartsWith("cfg.",StringComparison.Ordinal)==true||
      ParameterFields.Origin(e?.From?.Port)!=null)==true;
    static IEnumerable<BlueprintNode> Entries(BlueprintDoc d)=>(d.Nodes??[]).Concat((d.Groups??[]).SelectMany(g=>g?.Nodes??[]));
    static bool Changed(BlueprintDoc d)=>d!=null&&(Needs(d.Links)||d.Groups?.Any(g=>Needs(g?.Links))==true||
      Entries(d).Any(n=>Changed(n?.Formula)));
    bool touched=Changed(source);
    if(!touched)return source;
    var doc=Blueprint.CopyGraph(source);
    if(doc.Groups.Count>0)GroupInterface.Sync(doc);
    foreach(var n in Entries(doc))if(Changed(n?.Formula))n.Formula=Resolve(n.Formula,issues);
    foreach(var group in doc.Groups)
      if(Needs(group.Links))ResolveScope(group.Nodes,group.Links,issues,true);
    if(Needs(doc.Links))ResolveScope(doc.Nodes,doc.Links,issues,SocketInterfaces.Gear(doc.Kind));
    if(doc.Groups.Count>0)GroupInterface.Sync(doc);
    return doc;
  }

  static void ResolveScope(List<BlueprintNode> list,List<BlueprintLink> edges,List<Issue> issues,bool inGroup){
    if(list.Any(x=>x?.Id==null)||list.DistinctBy(x=>x.Id).Count()!=list.Count||
       edges.Any(x=>x?.To?.Port==null||x.From?.Port==null||x.To.Node==null||x.From.Node==null))return;
    var nodes=list.ToDictionary(x=>x.Id);
    var incoming=edges.ToLookup(l=>(l.To.Node,l.To.Port));
    var memo=new Dictionary<(string,string),LinkEnd>();
    var values=new Dictionary<(string,string),object>();
    var visiting=new HashSet<(string,string)>();
    var fields=new Dictionary<string,List<ParameterOption>>();
    ParameterOption Field(BlueprintNode n,string id){
      if(!fields.TryGetValue(n.Id,out var options))fields[n.Id]=options=ParameterFields.Options(n);
      return options.FirstOrDefault(p=>p.Id==id);
    }
    void Fail(BlueprintLink l,string text)=>issues.Add(new("parameter.wire",IssueLevel.Error,text,l.To.Node,l.To.Port,l.Id));
    LinkEnd Forward(BlueprintLink edge,int depth){
      var from=edge.From;
      var id=ParameterFields.Origin(from.Port);
      if(id==null||!nodes.TryGetValue(from.Node,out var n))return from;
      if(n.ParameterOutputs?.Contains(id)!=true||Field(n,id) is not {} p){
        Fail(edge,"参数输出失效，请重新选择要输出的参数。");return from;
      }
      var key=(from.Node,from.Port);
      if(memo.TryGetValue(key,out var found))return found;
      if(depth>=64||!visiting.Add(key)){Fail(edge,"参数转接存在循环或超过 64 层。");return from;}
      try{
        if(incoming[(n.Id,id)].FirstOrDefault() is {} src)return memo[key]=Forward(src,depth+1);
        string name=SkillIr.LocalSlot(n.Id,id);
        while(nodes.ContainsKey(name))name+="_";
        object v=p.Read();
        var literal=new BlueprintNode{Id=name,Type="constant",Name=n.Name+" · "+p.Label,Exposed=false,Unit=SocketInterfaces.Unit(p.Type)};
        literal.MenuId=Blueprint.PortMap(n).Out.GetValueOrDefault(from.Port)?.MenuId;
        if(v is string text)literal.Text=text;
        else literal.Value=Convert.ToDouble(v);
        list.Add(literal);nodes.Add(name,literal);
        return memo[key]=new(name,"value");
      }finally{visiting.Remove(key);}
    }
    foreach(var edge in edges){
      var redirected=Forward(edge,0);
      if(redirected!=edge.From)edge.From=new(redirected.Node,redirected.Port);
    }
    object Read(LinkEnd end,int depth){
      var key=(end.Node,end.Port);
      if(values.TryGetValue(key,out var cached))return cached;
      if(depth>32||!nodes.TryGetValue(end.Node,out var n)||!visiting.Add(key))return null;
      object Input(string port)=>incoming[(n.Id,port)].FirstOrDefault() is {} edge?Read(edge.From,depth+1):null;
      double? Numeric(string port)=>Input(port) as double?;
      try{
        object value=n.Type switch{
          "input" when inGroup&&n.Exposed=>null,
          "input" or "constant" when n.Unit=="text"=>n.Text,
          "input" or "constant"=>n.Unit=="percent"?n.Value/100:n.Value,
          "menuValue"=>MenuCatalog.Selected(n),
          "menuSelect"=>MenuCatalog.Calculate(n,Numeric,p=>incoming.Contains((n.Id,p))),
          "formulaGroup" when FormulaOps.Problem(n.Formula)==null=>FormulaOps.Expand<double?>(n,(arg,fallback)=>
            arg.Type=="input"&&arg.Exposed&&incoming.Contains((n.Id,"arg."+arg.Id))?Numeric("arg."+arg.Id):
            arg.Unit=="percent"?fallback/100:fallback,FormulaOps.Calculate,end.Port,MenuCatalog.Calculate),
          _ when n.Type is "add" or "multiply"||FormulaOps.All.ContainsKey(n.Type)=>FormulaOps.Calculate(n.Type,Numeric),
          _=>null
        };
        return values[key]=value;
      }finally{visiting.Remove(key);}
    }
    foreach(var edge in edges.Where(x=>x.To.Port.StartsWith("cfg.",StringComparison.Ordinal))){
      if(!nodes.TryGetValue(edge.To.Node,out var n))continue;
      if(n.ConfigurationInputs?.Contains(edge.To.Port)!=true||Field(n,edge.To.Port) is not {Fixed:true} p){
        Fail(edge,"配置端口失效，请检查所选节点的参数类型。");continue;
      }
      if(nodes.TryGetValue(edge.From.Node,out var src)&&Blueprint.PortMap(src).Out.GetValueOrDefault(edge.From.Port) is {} output&&
         Blueprint.PortMap(n).In.GetValueOrDefault(edge.To.Port) is {} input&&
         (MenuCatalog.Mismatch(output,input)||!FormulaOps.Compatible(output.Type,input.Type)))continue;
      var value=Read(edge.From,0);
      if(value==null){
        Fail(edge,"「"+p.Label+"」须在编译时确定，请连接常量、菜单值或由常量计算的结果。");continue;
      }
      if(p.Type==PortType.Text?value is not string:value is not double v||!double.IsFinite(v)||v<p.Min||v>p.Max||p.Whole&&Math.Truncate(v)!=v){
        Fail(edge,"「"+p.Label+"」需要"+(p.Type==PortType.Text?"文本":p.Min+" 至 "+p.Max+" 的"+(p.Whole?"整数":"数值"))+"。");continue;
      }
      p.Write(value);
    }
  }
}
