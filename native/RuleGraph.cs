using static Rotation.RuleBook;
namespace Rotation;

// The formula editor shares the blueprint viewport. These faces translate
// typed rule operands to ports without introducing a second editable graph.
sealed record RuleFace(J Source,PortDef[] In,PortDef[] Out){
  internal string Op=>RuleBook.Op(Source);
  internal string Title=>FormulaNames.Ops.GetValueOrDefault(Op,Op);
  internal string Accent=>Op switch{
    "call"=>"#76CDB1","attr" or "const"=>Gold,"input"=>"#79B5F0",
    "port" or "count" or "present"=>"#5FD7BB",_=>Out.Length>0&&Out[0].Type==PortType.Boolean?"#E68CA8":"#97A7BB"
  };
}
sealed class RuleGraph {
  internal const string Main="@primary";
  readonly RuleBook book;
  readonly J group;
  readonly Dictionary<string,J> nodes;
  readonly Dictionary<string,string> inferred=[];
  readonly Dictionary<string,string[][]> signatures=[];
  readonly HashSet<string> evaluating=[];
  J Doc=>book.Doc;
  internal RuleGraph(RuleBook source,J definition){
    book=source;group=definition;
    nodes=List(group,"nodes").GroupBy(Id).ToDictionary(x=>x.Key,x=>x.First());
    if(book.Catalog?["signatures"] is Obj all)foreach(var (op,table) in all)
      signatures[op]=table.AsArray().Select(row=>row.AsArray().Select(item=>item.Str()).ToArray()).ToArray();
  }
  internal static string Base(string wire)=>wire.Split('@')[0];
  internal static LinkEnd Source(string wire){
    var args=wire.Split('@',2);return new(args[0],args.Length<2?"value":"out."+args[1]);
  }
  internal static string Wire(LinkEnd src)=>src.Node+(src.Port.StartsWith("out.")?"@"+src.Port[4..]:"");
  internal static string ResultName(J g)=>g?["outputName"].Str() is string label&&label!=""?label:"主结果";
  internal static IEnumerable<(string Id,string Label,string Unit,string Wire)> Outputs(J g){
    var list=List(g,"results");
    int primary=Math.Clamp(g["primaryIndex"].I(),0,list.Count);
    for(int i=0;i<=list.Count;i++){
      if(i==primary)yield return(Main,ResultName(g),g["result"].Str(),g["output"].Str());
      if(i<list.Count)yield return(Id(list[i]),Title(list[i]),list[i]["unit"].Str(),list[i]["source"].Str());
    }
  }
  internal static IEnumerable<J> Params(J g)=>List(g,"nodes").Where(x=>Op(x)=="param");
  internal static string ParameterKey(string id)=>"arg."+id;
  internal static string ResultKey(string id)=>id==Main?"value":"out."+id;
  internal static IEnumerable<(string Port,string Source)> Edges(J n){
    int i=0;
    foreach(var src in Wires(n))yield return("p"+i++,src);
    if(n["bind"] is Obj bind)foreach(var (key,wire) in bind)yield return(ParameterKey(key),wire.Str());
  }
  internal static string PortUnit(J p)=>p?["combine"].Str() is "sumFactor" or "product" or "maxFactor"?"factor":p?["unit"].Str()??"";
  static PortType TypeOf(string unit)=>string.IsNullOrEmpty(unit)?PortType.RuleAny:FormulaOps.Unit(unit);
  static double Shown(string unit,double value)=>unit=="percent"?value*100:value;
  static double Raw(string unit,double value)=>unit=="percent"?value/100:value;
  internal string Infer(string wire){
    if(string.IsNullOrEmpty(wire))return "";
    if(inferred.TryGetValue(wire,out var saved))return saved;
    var key=Source(wire);
    if(!nodes.TryGetValue(key.Node,out var n)||evaluating.Count>96||!evaluating.Add(wire))return "";
    string u=OutputUnit(n,key.Port);
    evaluating.Remove(wire);
    return inferred[wire]=u;
  }
  string OutputUnit(J n,string port="value"){
    string id=Ref(n);
    switch(Op(n)){
      case "input":return book.Catalog?["fields"]?[id].Str()??"";
      case "attr":return Find(Doc,"attributes",id)?["unit"].Str()??"";
      case "port":return PortUnit(Find(Doc,"ports",id));
      case "present":return "boolean";
      case "count":return "number";
      case "const":case "param":return n["unit"].Str();
      case "call":{
        var target=Find(Doc,"groups",id);
        return target==null?"":Outputs(target).FirstOrDefault(x=>ResultKey(x.Id)==port).Unit??"";
      }
    }
    var possible=Matches(n).Select(sig=>sig[^1]).Distinct().ToArray();
    if(possible.Length==1)return possible[0];
    if(n["unit"].Str() is {Length:>0} u)return u;
    if(group?["output"].Str()==Id(n)&&possible.Contains(group["result"].Str()))return group["result"].Str();
    if(n["muted"].Yes()&&possible.Contains(n["muteUnit"].Str()))return n["muteUnit"].Str();
    return "";
  }
  IEnumerable<string[]> Matches(J node,int replace=-1,string with=""){
    if(!signatures.TryGetValue(Op(node),out var table))return [];
    var args=Wires(node).Select(Infer).ToArray();
    return table.Where(row=>Enumerable.Range(0,row.Length-1).All(i=>{
      string type=i==replace?with:args.ElementAtOrDefault(i);
      return string.IsNullOrEmpty(type)||row[i]==type;
    }));
  }
  internal bool InputFits(BlueprintNode node,string port,PortType type){
    if(node?.Rule is not {} face||!port.StartsWith('p')||!int.TryParse(port[1..],out int index))return false;
    return Matches(face.Source,index,type==PortType.RuleAny?"":SocketInterfaces.Unit(type)).Any();
  }
  internal PortType Guess(BlueprintNode n,PortDef p,bool input){
    if(p.Type!=PortType.RuleAny||n.Rule==null)return p.Type;
    var rows=Matches(n.Rule.Source).ToArray();
    int pos=input?Array.FindIndex(n.Rule.In,x=>x.Id==p.Id):n.Rule.In.Length;
    var options=rows.Where(x=>pos>=0&&pos<x.Length).Select(x=>x[pos]).ToArray();
    var known=n.Rule.Out.Concat(n.Rule.In).Where(x=>x.Type!=PortType.RuleAny).Select(x=>SocketInterfaces.Unit(x.Type));
    return FormulaOps.Unit(known.FirstOrDefault(options.Contains)??options.FirstOrDefault()??"number");
  }

  internal BlueprintNode Face(J raw){
    J n=raw.Copy();
    string op=Op(n),uid=Id(n),unit=OutputUnit(n);
    var node=new BlueprintNode{Id=uid,Name=Title(n),Type="@rule",X=n["x"].D(),Y=n["y"].D(),
      Width=n["width"].D(),Collapsed=n["collapsed"].Yes(),Muted=n["muted"].Yes(),
      Unit=unit,Value=Shown(unit,n["value"].D())};
    if(op=="param"){node.Type="input";return node;}
    if(op=="call"&&Find(Doc,"groups",Ref(n)) is {} callee){
      var args=Params(callee).Select(Face).ToList();
      node.Arguments=args;
      foreach(var a in args)if(n["defaults"]?[a.Id] is {} v)node.Overrides[a.Id]=Shown(a.Unit,v.D());
      node.Rule=new(n,args.Select(a=>new PortDef(ParameterKey(a.Id),a.Name,TypeOf(a.Unit))).ToArray(),
        Outputs(callee).Select(x=>new PortDef(ResultKey(x.Id),x.Label,TypeOf(x.Unit))).ToArray());
      return node;
    }
    var wires=Wires(n);
    var rows=Matches(n).ToArray();
    var inputs=FormulaNames.Inputs(op).Select((label,i)=>{
      string u=Infer(wires.ElementAtOrDefault(i));
      var options=rows.Select(row=>row[i]).Distinct().ToArray();
      if(u==""&&options.Length==1)u=options[0];
      return new PortDef("p"+i,label,TypeOf(u),true);
    }).ToArray();
    node.Rule=new(n,inputs,[new("value",unit==""?"结果":FormulaNames.Unit(unit),TypeOf(unit))]);
    return node;
  }
  internal BlueprintDoc Project(){
    var d=new BlueprintDoc{Kind="rules",Id=Id(group),Name=Title(group),
      Panels=new(){Input=ReadPanel(group["inputPanel"]),Output=ReadPanel(group["outputPanel"])}};
    foreach(var n in nodes.Values)d.Nodes.Add(Face(n));
    foreach(var n in nodes.Values)
      foreach(var (port,src) in Edges(n))Connect(d,src,Id(n),port);
    foreach(var (key,label,unit,wire) in Outputs(group)){
      var result=new BlueprintNode{Id=key,Name=label,Type="output",Unit=unit,ResultSocket=ResultKey(key),
         Y=d.Nodes.FirstOrDefault(t=>t.Id==Base(wire))?.Y??80};
      d.Nodes.Add(result);
      Connect(d,wire,key,"value");
    }
    SocketInterfaces.Prepare(d);
    return d;
  }
  static SocketPanel ReadPanel(J p)=>p==null?null:new(){X=p["x"].D(),Y=p["y"].D(),Width=p["width"].D(),Collapsed=p["collapsed"].Yes()};
  static void Connect(BlueprintDoc d,string wire,string dest,string port){
    if(string.IsNullOrEmpty(wire))return;
    d.Links.Add(new(){Id=dest+":"+port,From=Source(wire),To=new(dest,port)});
  }

  static Obj WritePanel(SocketPanel p){
    var o=new Obj{["x"]=p.X,["y"]=p.Y};
    if(p.Width>0)o["width"]=p.Width;
    if(p.Collapsed)o["collapsed"]=true;
    return o;
  }
  internal static void Optional(J n,string key,J value){
    if(value==null)n.AsObject().Remove(key);else n[key]=value;
  }
  internal void Store(BlueprintDoc d){
    var wires=d.Links.ToLookup(l=>(l.To.Node,l.To.Port),l=>Wire(l.From));
    string Input(string id,string port)=>wires[(id,port)].FirstOrDefault()??"";
    var list=new Arr();var extras=new Arr();
    var primary=d.Nodes.FirstOrDefault(n=>n.Id==Main);
    if(primary==null)throw new InvalidOperationException("每个战斗规则组须保留主结果。可重新接入一条连线。");
    int position=0;
    foreach(var t in d.Nodes){
      if(t.Type=="output"){
        string src=Input(t.Id,"value");
        if(t.Id==Main){
          position=extras.Count;group["output"]=src;group["result"]=t.Unit;
          Optional(group,"outputName",t.Name=="主结果"?null:(J)t.Name);
        }else extras.Add(new Obj{["name"]=t.Name,["id"]=t.Id,["source"]=src,["unit"]=t.Unit});
        continue;
      }
      var n=t.Rule?.Source.Copy()??new Obj{["op"]="param"};
      n["id"]=t.Id;n["name"]=t.Name;n["x"]=t.X;n["y"]=t.Y;
      Optional(n,"width",t.Width>0?(J)t.Width:null);
      Optional(n,"collapsed",t.Collapsed?(J)true:null);
      Optional(n,"muted",t.Muted?(J)true:null);
      Optional(n,"muteUnit",t.Muted&&FormulaNames.Arity(Op(n))>0&&!string.IsNullOrEmpty(t.Unit)?(J)t.Unit:null);
      switch(Op(n)){
        case "const":case "param":
          n["unit"]=t.Unit;
          // Avoid introducing a round-off change in untouched legacy values.
          if(Shown(t.Unit,n["value"].D())!=t.Value)n["value"]=Raw(t.Unit,t.Value);
          break;
        case "call":{
          if(Find(Doc,"groups",Ref(n))==null)break;
          var bind=new Obj();var defaults=new Obj();
          foreach(var p in t.Arguments){
            var from=Input(t.Id,ParameterKey(p.Id));
            if(from!="")bind[p.Id]=from;
            if(t.Overrides.TryGetValue(p.Id,out double v))defaults[p.Id]=Raw(p.Unit,v);
          }
          Optional(n,"bind",bind.Count==0?null:bind);
          Optional(n,"defaults",defaults.Count==0?null:defaults);break;
        }
        default:
          if(FormulaNames.Arity(Op(n)) is int count&&count>0)
            n["args"]=new Arr(Enumerable.Range(0,count).Select(i=>(J)Input(t.Id,"p"+i)).ToArray());
          break;
      }
      list.Add(n);
    }
    var dropped=Params(group).Select(Id).Except(d.Nodes.Where(n=>n.Type=="input").Select(n=>n.Id)).ToArray();
    var lost=List(group,"results").Select(Id).Except(extras.Select(Id)).ToHashSet();
    group["nodes"]=list;
    Optional(group,"results",extras.Count>0?extras:null);
    Optional(group,"primaryIndex",position>0?(J)position:null);
    group["inputPanel"]=WritePanel(d.Panels.Input);group["outputPanel"]=WritePanel(d.Panels.Output);
    // Removing a port edits its callers in the very same undo transaction.
    foreach(var g in List(Doc,"groups")){
      foreach(var call in List(g,"nodes").Where(x=>Op(x)=="call"&&Ref(x)==d.Id)){
        foreach(var key in new[]{"defaults","bind"})if(call[key] is Obj map){
          foreach(var p in dropped)map.Remove(p);
          if(map.Count==0)call.AsObject().Remove(key);
        }
        if(lost.Count>0)Rewrite(g,wire=>Base(wire)==Id(call)&&wire.Contains('@')&&lost.Contains(wire.Split('@')[1])?"":wire);
      }
    }
  }
  internal static void Rewrite(J g,Func<string,string> map){
    g["output"]=map(g["output"].Str());
    foreach(var extra in List(g,"results"))extra["source"]=map(extra["source"].Str());
    foreach(var n in List(g,"nodes"))RewriteNode(n,map);
  }
  internal static void RewriteNode(J n,Func<string,string> map){
    if(n["args"] is Arr args)for(int i=0;i<args.Count;i++)args[i]=map(args[i].Str());
    if(n["bind"] is Obj bind)foreach(var (k,v) in bind.ToArray()){
      var next=map(v.Str());if(next=="")bind.Remove(k);else bind[k]=next;
    }
  }
  internal static string Remap(string wire,Dictionary<string,string> map)=>
    string.Join("@",wire.Split('@').Select(v=>map.GetValueOrDefault(v,v)));
  internal static void RemapGroup(J g,Dictionary<string,string> map,bool removeProbe){
    Rewrite(g,wire=>Remap(wire,map));
    foreach(var extra in List(g,"results"))extra["id"]=map[Id(extra)];
    foreach(var n in List(g,"nodes")){
      n["id"]=map[Id(n)];
      if(removeProbe)n.AsObject().Remove("probe");
      if(Op(n)!="input"&&map.TryGetValue(Ref(n),out var id))n["ref"]=id;
      foreach(var key in new[]{"bind","defaults"})if(n[key] is Obj copy){
        var src=new Obj();
        foreach(var (arg,val) in copy)src[map.GetValueOrDefault(arg,arg)]=val.Copy();
        n[key]=src;
      }
    }
  }
}
