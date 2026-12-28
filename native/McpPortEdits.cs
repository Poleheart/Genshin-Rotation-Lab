namespace Rotation;

internal sealed partial class McpEditCommands {
 static void ProtectBindings(BlueprintNode n){
  if(n.Type is "exposeBuff" or "sharedRead" or "sharedWrite")
   throw new McpException("unsupported_capability","跨修改器的公开权限和绑定请在桌面编辑。");
 }
 void EditPort(Obj c,string op){
  var n=Node(Ref(c,"nodeId"));ProtectBindings(n);
  string id=Text(c,"portId");
  var p=ParameterFields.Options(n).FirstOrDefault(x=>x.Id==id)??throw new McpException("unknown_port","该节点没有这个参数，请先查询 ports。");
  if(op=="show_port"){
   Only(c,"nodeId","portId","direction","visible");
   bool output=Text(c,"direction") switch{"input"=>false,"output"=>true,_=>throw Bad("方向为 input 或 output")};
   try{ParameterFields.Visibility(doc,n,id,output,Flag(c,"visible"));}
   catch(InvalidOperationException e){throw Bad(e.Message);}
   return;
  }
  Only(c,"nodeId","portId","value","text","choice");
  if(new[]{"value","text","choice"}.Count(k=>c[k]!=null)!=1)throw Bad("只需提供 value、text、choice 中的一项");
  if(doc.Links.Any(l=>l.To.Node==n.Id&&l.To.Port==id))
   throw new McpException("port_occupied","输入已有连线。请先改上游值，或在本批次明确断开。");
  if(p.Type==PortType.Text){
   if(!p.Fixed)throw Bad("请使用对应输入节点编辑文字。");
   p.Write(Text(c,"text",128,true));return;
  }
  double number;
  if(c["choice"]!=null){
   string key=Text(c,"choice");
   int option=Array.IndexOf(p.Keys??[],key);
   if(option<0&&p.Choices?.Count(x=>x==key)==1)option=Array.IndexOf(p.Choices,key);
   if(option<0)throw Bad("请用菜单中的稳定键或唯一名称");
   number=option;
  }else number=Number(c,"value",p.Min,p.Max);
  if(p.Whole&&number!=Math.Truncate(number)||p.Choices!=null&&(number<0||number>=p.Choices.Length||number!=Math.Truncate(number)))
   throw Bad("该参数需要整数或有效的菜单下标");
  if(p.Fixed){p.Write(number);return;}
  if(id.StartsWith("arg.",StringComparison.Ordinal)){
   Apply(new Obj{["op"]="set_parameter",["nodeId"]=n.Id,["parameterId"]=id[4..],["value"]=number});return;
  }
  var field=ParameterFields.For(n).FirstOrDefault(x=>x.Id==id);
  if(field==null||!field.Accepts(number))throw Bad("此值不在端口允许的范围内。");
  field.Set(number);
 }
 void Rewire(Obj c){
  Only(c,"linkId","from","fromPort","to","toPort");
  string id=Ref(c,"linkId");int at=doc.Links.FindIndex(l=>l.Id==id);
  if(at<0)throw new McpException("unknown_link","没有这个连线");
  var old=doc.Links[at];var edit=new Obj{["op"]="connect"};
  foreach(var (key,existing) in new[]{("from",old.From.Node),("fromPort",old.From.Port),("to",old.To.Node),("toPort",old.To.Port)})
   edit[key]=c.ContainsKey(key)?Text(c,key):existing;
  ProtectBindings(Node(old.To.Node));ProtectBindings(Node(Ref(edit,"to")));
  if(old.From.Node==edit["from"].Str()&&old.From.Port==edit["fromPort"].Str()&&old.To.Node==edit["to"].Str()&&old.To.Port==edit["toPort"].Str())
   throw Bad("请指定要更改的连线端点");
  // Work on a detached session. Preserve the wire identity and execution order.
  doc.Links.RemoveAt(at);Wire(edit);
  var replacement=doc.Links[^1];replacement.Id=id;
  doc.Links.RemoveAt(doc.Links.Count-1);doc.Links.Insert(at,replacement);
 }
}

partial class MainWin {
 Obj ReadModPorts(ModEntry e,Obj args){
  string slot=McpText(args,"slot"),scope=McpText(args,"groupId");
  var raw=e.Kind=="actor"?e.Data["sources"]?[slot]:e.Source;
  WorkRequire(raw?["format"].Str()==Blueprint.Format,"请选择有蓝图的对象。角色还需指定源图挂载位。");
  var graph=Blueprint.Parse(raw.ToJsonString());GroupInterface.Sync(graph);
  var group=scope==""?null:graph.Groups.SingleOrDefault(g=>g.Id==scope)??throw new McpException("unknown_group","没有这个组。");
  var nodes=group?.Nodes??graph.Nodes;var links=group?.Links??graph.Links;
  string id=McpEditCommands.Text(args,"nodeId");
  var n=nodes.SingleOrDefault(x=>x.Id==id)??throw new McpException("unknown_node","此组没有这个节点。");
  var values=ParameterFields.Options(n);var options=new Arr();
  foreach(var p in values){
   var option=McpObj(("portId",p.Id),("label",p.Label),("type",p.Type.ToString()),("value",JsonSerializer.SerializeToNode(p.Read())),
    ("min",p.Min),("max",p.Max),("integer",p.Whole),("configuration",p.Fixed),
    ("connected",links.Any(w=>w.To.Node==id&&w.To.Port==p.Id)),("inputVisible",!p.Fixed||n.ConfigurationInputs?.Contains(p.Id)==true),
    ("outputVisible",n.ParameterOutputs?.Contains(p.Id)==true));
   if(n.Type=="skillICD"&&AttachmentGuide.Help(p.Id) is {} help)option["help"]=help;
   if(p.Choices!=null)option["choices"]=McpArr(p.Choices.Select((s,i)=>McpObj(("index",i),("name",s),("key",p.Keys?.ElementAtOrDefault(i)))));
   options.Add(option);
  }
  var wires=links.Where(l=>l.From.Node==id||l.To.Node==id).ToList();
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",50,1,100);
  return McpStripPrivate(McpObj(("nodeId",id),("scopeId",scope),("ports",McpPorts(n)),("parameters",options),
   ("offset",offset),("total",wires.Count),("links",McpArr(wires.Skip(offset).Take(limit).Select(l=>McpObj(("linkId",l.Id),
    ("from",l.From.Node),("fromPort",l.From.Port),("to",l.To.Node),("toPort",l.To.Port))))))).AsObject();
 }
}
