namespace Rotation;

// Only the position of the two interface panels belongs to the editor. The
// actual input, output and capture nodes retain their public IDs and values.
sealed class SocketPanels {
  public SocketPanel Input {get;set;}
  public SocketPanel Output {get;set;}
}
sealed class SocketPanel {
  public double X {get;set;}
  public double Y {get;set;}
  public double Width {get;set;}
  public bool Collapsed {get;set;}
}
sealed record PortTag(string NodeId,string PortId,bool Input){
  internal bool IsNew=>PortId==SocketInterfaces.More;
  internal LinkEnd End()=>new(NodeId,PortId);
}
enum SocketKind { None, Effect, Result, Capture, GroupInput, GroupOutput, Export, Field, Interval, Attack }

static class SocketInterfaces {
  internal const string More="\u001fnew", Inputs="@groupInputs", Outputs="@groupOutputs";
  internal static bool IsPanel(BlueprintNode n)=>n?.Type is Inputs or Outputs;
  internal static bool Scalar(PortType t)=>t is PortType.Number or PortType.Percent or PortType.Integer or PortType.Boolean or PortType.RuleAmount or PortType.RuleFactor;
  internal static string Unit(PortType type)=>type switch{
    PortType.RuleAmount=>"amount",PortType.RuleFactor=>"factor",PortType.Integer=>"integer",PortType.Boolean=>"boolean",PortType.Percent=>"percent",
    PortType.ObjectRef=>"object",PortType.Text=>"text",_=>"number"
  };
  internal static bool Gear(string kind)=>kind is "weapon" or "set" or "modifier";
  internal static bool ExportPanel(BlueprintNode n)=>n?.Type==Outputs&&(Gear(n.Key)||n.Key=="actionHost");
  internal static IEnumerable<BlueprintNode> Declarations(BlueprintDoc d,bool inputs){
    if(d.Kind=="skill"){
      var typed=d.Nodes.Where(n=>ClockNodes.Boundary(n.Type)&&ClockNodes.Output(n.Type)!=inputs);
      var values=inputs?GroupInterface.Exposed(d.Nodes):GroupInterface.Returns(d.Nodes)
        .Where(n=>!d.Links.Any(l=>l.To.Node==n.Id&&l.To.Port=="run"||l.From.Node==n.Id&&l.From.Port=="next"));
      return typed.Concat(values);
    }
    if(inputs)return GroupInterface.Exposed(d.Nodes);
    if(Gear(d.Kind))return d.Nodes.Where(n=>n.Type=="exposeBuff");
    // A legacy output can be in an execution chain. Keep these nodes visible
    // individually so projecting numeric sockets never hides an execution wire.
    var wired=d.Links.Where(l=>l.To.Port=="run").Select(l=>l.To.Node)
      .Concat(d.Links.Where(l=>l.From.Port=="next").Select(l=>l.From.Node)).ToHashSet();
    return d.Nodes.Where(p=>p.Type=="output"&&!wired.Contains(p.Id)&&p.Unit!="text");
  }
  internal static void ShowPanel(BlueprintDoc d,bool inputs,Point? at=null){
    var state=d.Panels??=new();
    if((inputs?state.Input:state.Output)!=null)return;
    var entries=Declarations(d,inputs).ToArray();
    var others=d.Nodes.Except(entries).Where(x=>x.Type!="output"&&x.Type!="input").ToArray();
    double left=others.Select(x=>x.X).DefaultIfEmpty(360).Min();
    double right=others.Select(x=>x.X+Blueprint.NodeWidth(x)).DefaultIfEmpty(660).Max();
    double x=inputs?left-310:right+96;
    double y=entries.Select(t=>t.Y).DefaultIfEmpty(others.Select(t=>t.Y).DefaultIfEmpty(80).Min()).Min();
    var panel=new SocketPanel{X=at?.X??x,Y=at?.Y??y};
    if(inputs)state.Input=panel;else state.Output=panel;
  }
  internal static SocketPanel Position(BlueprintDoc d,BlueprintNode n)=>
    n.Type==Inputs?d.Panels?.Input:n.Type==Outputs?d.Panels?.Output:null;
  internal static void Prepare(BlueprintDoc d){
    if(d.Kind is "formula" or "skill" or "rules"||Gear(d.Kind)){
      ShowPanel(d,true);ShowPanel(d,false);
    }
  }
  internal static BlueprintNode Panel(BlueprintDoc d,bool inputs,bool actionHost=false){
    var position=inputs?d.Panels?.Input:d.Panels?.Output;
    if(position==null)return null;
    string type=inputs?Inputs:Outputs,id=type;
    while(d.Nodes.Any(x=>x.Id==id))id+="_";
    return new(){Id=id,Type=type,Name=inputs?"组输入":"组输出",
      Key=actionHost?"actionHost":d.Kind,X=position.X,Y=position.Y,Width=position.Width,Collapsed=position.Collapsed,
      Arguments=actionHost&&!inputs?d.Nodes.Where(n=>n.Type=="exposeBuff").ToList():Declarations(d,inputs).ToList()};
  }
  internal static SocketKind Extension(BlueprintNode n,bool input){
    if(n==null)return SocketKind.None;
    if(input&&n.Type=="skillLaunch"&&n.AttackVersion==2&&StrikeNodes.Options.Any(p=>StrikeNodes.CanAdd(n,p.Type)))return SocketKind.Attack;
    if(n.Type=="skillCycle"&&input&&n.Table.Count<63)return SocketKind.Interval;
    if(n.Type=="bindMod"&&input&&BuffClosure.Slots(n).Count()<16)return SocketKind.Effect;
    if(n.Type=="createBuff"&&input&&n.Formula?.Nodes?.Any(p=>p.Type=="buffContext")==true)return SocketKind.Effect;
    if(n.Type=="buffEnd"&&input&&BuffClosure.Slots(n).Count()<16)return SocketKind.Result;
    if(n.Type=="buffContext"&&!input)return SocketKind.Capture;
    if(IsPanel(n)&&n.Key=="rules"&&n.Arguments.Count>=64)return SocketKind.None;
    if(n.Type==Inputs&&!input)return SocketKind.GroupInput;
    if(ExportPanel(n)&&input)return SocketKind.Export;
    if(n.Type==Outputs&&input)return SocketKind.GroupOutput;
    if((input?n.Type=="publish":n.Type=="listen")&&n.Signal?.Id is string id&&!id.StartsWith("core.")&&n.Signal.Fields?.Count<16)
      return SocketKind.Field;
    return SocketKind.None;
  }
  internal static string Description(SocketKind kind)=>kind switch{
    SocketKind.Attack=>"拖入攻击来源角色、快照、飞行、削韧、钝击、卡肉或反应设置",
    SocketKind.Interval=>"拖入帧数或点击此处，按顺序循环使用每一项间隔",
    SocketKind.Effect=>"拖入修正定义来添加修正，拖入数值来捕获参数",
    SocketKind.Result=>"拖入数值，新建一对效果接口",
    SocketKind.Capture=>"拖到计算节点的输入，公开为创建时捕获的参数",
    SocketKind.GroupInput=>"拖到输入端口，公开为同类型组输入",
    SocketKind.GroupOutput=>"拖入结果或执行线，公开为同类型组输出",
    SocketKind.Export=>"拖入「创建 Buff」的 Key，再在属性中选择公开的效果和授权对象",
    SocketKind.Field=>"拖线添加同类型的事件字段，当前图内同一事件同步更新",
    _=>""
  };
  internal static bool Accepts(BlueprintNode owner,SocketKind kind,PortType type)=>kind switch{
    SocketKind.GroupInput or SocketKind.GroupOutput when owner.Key=="rules"=>type is PortType.RuleAmount or PortType.RuleFactor or PortType.Number or PortType.Percent or PortType.Boolean,
    SocketKind.GroupInput or SocketKind.GroupOutput when owner.Key=="skill"=>type==PortType.Menu||Scalar(type)||ClockNodes.Channel(kind==SocketKind.GroupOutput,type)!=null,
    SocketKind.Attack=>StrikeNodes.CanAdd(owner,type),
    SocketKind.Interval=>type is PortType.Number or PortType.Integer,
    SocketKind.Effect when owner.Type=="bindMod"=>type==PortType.ModDefinition&&BuffClosure.Slots(owner).Count()<16,
    SocketKind.Effect=>type is PortType.BuffEffect or PortType.ModDefinition?BuffClosure.Slots(owner).Count()<16:Scalar(type),
    SocketKind.Result=>FormulaOps.Compatible(type,PortType.Number),
    SocketKind.GroupInput or SocketKind.GroupOutput=>Scalar(type)||type==PortType.Menu,
    SocketKind.Capture=>Scalar(type),
    SocketKind.Field=>Scalar(type)||type==PortType.ObjectRef,
    SocketKind.Export=>type==PortType.BuffKey,
    _=>false
  };
  internal static (PortDef[] In,PortDef[] Out) VisiblePorts(BlueprintNode n){
    PortDef[] args()=>n.Arguments.Select(p=>p.MenuId!=null?new PortDef("interface."+p.Id,p.Name,PortType.Menu,n.Type==Outputs,p.MenuId):ClockNodes.Boundary(p.Type)
      ?new PortDef("interface."+p.Id,p.Name,ClockNodes.ChannelType(p.Type),n.Type==Outputs)
      :p.Type=="exposeBuff"
      ?new PortDef("interface."+p.Id,(p.Muted?"[M] ":"")+(string.IsNullOrEmpty(p.Binding?.Name)?p.Name:p.Binding.Name),PortType.BuffKey,true)
      :new PortDef("interface."+p.Id,(p.Muted?"[M] ":"")+p.Name+(p.Unit=="percent"?" %":""),FormulaOps.Unit(p.Unit),n.Type==Outputs)).ToArray();
    var (ins,outs)=n.Type switch{
      Inputs=>(Array.Empty<PortDef>(),args()),
      Outputs=>(args(),Array.Empty<PortDef>()),
      _=>Blueprint.Ports(n)
    };
    if(n.Type=="buffContext"&&n.Arguments.Count>0)outs=[..outs,..args()];
    // Placeholders are exclusively visual. Blueprint.Ports, validation, JSON
    // and the IR never see a virtual "new" input.
    var add=new PortDef(More,"＋",PortType.Number);
    if(Extension(n,true)!=SocketKind.None)ins=[..ins,add];
    if(Extension(n,false)!=SocketKind.None)outs=[..outs,add];
    return(ins,outs);
  }
  internal static PortTag Tag(BlueprintNode node,PortDef def,bool input)=>
    (IsPanel(node)||node.Type=="buffContext")&&def.Id.StartsWith("interface.",StringComparison.Ordinal)
      ?new(def.Id[10..],ExportPanel(node)?"target":ClockNodes.Socket(node.Arguments.FirstOrDefault(a=>a.Id==def.Id[10..])?.Type),input):new(node.Id,def.Id,input);
  internal static string Unique(IEnumerable<string> names,string proposed){
    var used=names.ToHashSet();
    if(string.IsNullOrWhiteSpace(proposed))proposed="参数";
    proposed=proposed.Trim();
    if(!used.Contains(proposed))return proposed;
    for(int i=2;;i++)if(!used.Contains(proposed+" "+i))return proposed+" "+i;
  }
  internal static string GuessName(BlueprintNode node,PortDef def){
    if(node==null||def==null)return null;
    if(def.Label is "值" or "数值" or "输入" or "输出" or "结果" or "效果" or "布尔" or "整数" or "百分比")
      return string.IsNullOrWhiteSpace(node.Name)?def.Label:node.Name;
    return def.Label;
  }
  internal static BlueprintNode Declare(BlueprintDoc d,string type,PortType unit,string label,BlueprintNode owner){
    bool output=type=="output";
    if(output)FormulaOps.PinResults(d);
    var node=new BlueprintNode{Type=type,Id=Blueprint.NewNodeId(),Unit=Unit(unit),
      Name=Unique(d.Nodes.Where(t=>t.Type==type).Select(t=>t.Name),label??(output?"结果":type=="capture"?"捕获参数":"输入")),
      X=owner.X,Y=owner.Y+105*d.Nodes.Count(t=>t.Type==type)};
    if(output)node.ResultSocket=d.Nodes.Any(t=>t.Type=="output")?"out."+node.Id:"value";
    d.Nodes.Add(node);
    return node;
  }
  internal static IEnumerable<BlueprintNode> Peers(BlueprintDoc d,BlueprintNode n)=>
    d.Nodes.Where(t=>t.Signal!=null&&t.Signal.Id==n.Signal.Id&&t.Signal.Version==n.Signal.Version&&t.Signal.Scope==n.Signal.Scope);
  internal static string FieldId(BlueprintDoc d,BlueprintNode n){
    var ids=Peers(d,n).SelectMany(t=>t.Signal.Fields??[]).Select(f=>f.Id).ToHashSet();
    for(int i=1;;i++)if(!ids.Contains("v"+i))return "v"+i;
  }
  internal static string FieldProblem(BlueprintDoc d,BlueprintNode n,string oldId,string next){
    if(!SharedNodes.Identifier(next))return "字段编号需用字母或下划线开头，可包含数字、点和短横线。";
    if(Peers(d,n).Any(t=>t.Signal.Fields?.Any(f=>f.Id==next&&f.Id!=oldId)==true))return "该事件中已经有同名字段。";
    return null;
  }
  internal static void EditField(BlueprintDoc d,BlueprintNode n,string oldId,string newId,string unit,bool optional){
    var touched=new HashSet<SignalSchema>();
    foreach(var other in Peers(d,n)){
      var schema=other.Signal;
      if(touched.Add(schema)){
        var field=schema.Fields.FirstOrDefault(f=>f.Id==oldId);
        if(newId==null){if(field!=null)schema.Fields.Remove(field);}
        else if(field!=null){field.Id=newId;field.Unit=unit;field.Optional=optional;}
        else if(oldId==null)schema.Fields.Add(new(){Id=newId,Unit=unit,Optional=optional});
      }
      if(oldId==null||oldId==newId)continue;
      foreach(var l in d.Links.ToArray()){
        var endpoint=other.Type=="listen"?l.From:l.To;
        if(endpoint.Node==other.Id&&endpoint.Port=="field."+oldId){
          if(newId==null)d.Links.Remove(l);else endpoint.Port="field."+newId;
        }
      }
    }
  }
  // Only called inside the same edit as its link after preflight succeeds.
  internal static PortTag Extend(BlueprintDoc d,BlueprintNode host,bool input,PortType other,string label=null,bool wired=true){
    var kind=Extension(host,input);
    if(!Accepts(host,kind,other))throw new InvalidOperationException("接口类型不兼容或数量已满。");
    switch(kind){
      case SocketKind.Effect when host.Type=="bindMod":return new(host.Id,ModifierNodes.AddSlot(host,label),true);
      case SocketKind.Effect when other is PortType.BuffEffect or PortType.ModDefinition:
      case SocketKind.Result:{
        bool outer=kind==SocketKind.Effect;
        var body=outer?host.Formula:d;
        string slot=BuffClosure.NextSlot(body);
        BuffClosure.Append(body,slot);
        if(outer&&!string.IsNullOrWhiteSpace(label)&&label is not ("构造效果" or "提供修正" or "效果")){
          var names=host.Formula.Nodes.First(n=>n.Type=="buffContext").SlotLabels?.Values.AsEnumerable()??[];
          BuffClosure.NameSlot(body,slot,Unique(names,label));
        }
        if(!outer&&wired)body.Links.RemoveAll(l=>l.To.Node=="result"&&l.To.Port==slot);
        return new(host.Id,slot,true);
      }
      case SocketKind.Effect:
      case SocketKind.Capture:{
        bool outer=kind==SocketKind.Effect;
        var body=outer?host.Formula:d;
        var capture=Declare(body,"capture",other,label,body.Nodes.First(n=>n.Type=="buffContext"));
        return outer?new(host.Id,"arg."+capture.Id,true):new(capture.Id,"value",false);
      }
      case SocketKind.Export:{
        string alias="effect";
        for(int i=2;d.Nodes.Any(t=>t.Type=="exposeBuff"&&t.Binding?.Name==alias);i++)alias="effect"+i;
        var n=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="exposeBuff",Name=label??"公开效果",Binding=new(){Name=alias,Slot=""},
          X=host.X,Y=host.Y+d.Nodes.Count(t=>t.Type=="exposeBuff")*105};
        d.Nodes.Add(n);
        return new(n.Id,"target",true);
      }
      case SocketKind.Attack:{
        string key=StrikeNodes.Options.First(x=>x.Type==other).Id;
        StrikeNodes.Show(host,key);return new(host.Id,key,true);
      }
      case SocketKind.Interval:
        host.Table.Add(Math.Max(1,host.Num));return new(host.Id,"step"+(host.Table.Count-1),true);
      case SocketKind.GroupInput or SocketKind.GroupOutput when host.Key=="skill"&&ClockNodes.Channel(input,other) is string channel:{
        var socket=Declare(d,channel,other,label??Blueprint.PortLabel(other),host);
        return new(socket.Id,ClockNodes.Socket(channel),input);
      }
      case SocketKind.Field:{
        string id=FieldId(d,host);
        EditField(d,host,null,id,Unit(other),false);
        return new(host.Id,"field."+id,input);
      }
      default:{
        var entry=Declare(d,input?"output":"input",other,label,host);
        return new(entry.Id,"value",input);
      }
    }
  }
  internal static void Reorder(BlueprintDoc doc,BlueprintNode item,int delta){
    if(item.Type=="output")FormulaOps.PinResults(doc);
    var list=doc.Nodes.Where(n=>ClockNodes.Boundary(item.Type)?ClockNodes.Boundary(n.Type)&&ClockNodes.Output(n.Type)==ClockNodes.Output(item.Type):
       n.Type==item.Type&&(n.Type!="input"||n.Exposed)).ToList();
    int i=list.IndexOf(item);
    if(i<0||i+delta<0||i+delta>=list.Count)return;
    int a=doc.Nodes.IndexOf(item),b=doc.Nodes.IndexOf(list[i+delta]);
    (doc.Nodes[a],doc.Nodes[b])=(doc.Nodes[b],doc.Nodes[a]);
  }
  internal static void MoveEffect(BlueprintDoc body,string id,int delta){
    foreach(var node in body.Nodes.Where(n=>BuffClosure.Boundary(n.Type))){
      int i=node.Allowed.IndexOf(id),j=i+delta;
      if(i>=0&&j>=0&&j<node.Allowed.Count)(node.Allowed[i],node.Allowed[j])=(node.Allowed[j],node.Allowed[i]);
    }
  }
}
