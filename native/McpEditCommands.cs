namespace Rotation;

// Commands are evaluated on a detached, embedded BlueprintSession. Nothing from
// this interpreter can address a file, the desktop plan or an arbitrary object.
internal sealed partial class McpEditCommands(BlueprintSession session) {
 internal readonly Obj Created=new();
 BlueprintDoc local;
 BlueprintDoc doc=>local??session.Doc;
 internal static readonly string[] Supported=["add_node","remove_node","set_node","move_node","align_nodes","connect","disconnect",
  "group_nodes","expand_group","set_parameter","set_port","show_port","rewire","add_track","remove_track","add_event","remove_event","set_event","move_modifier"];
 internal static readonly string[] TrackKinds=["cue","ownerCue","worldCue","beam","sweep","heat","state","period","release","cancelWindow","tryCancel","vulnerable","resist"];
 internal static readonly string[] Fields=["name","note","value","unit","text","key","stack","shared","max","num","duration","delay","exposed","muted","element","event","stat","bonus","flat","width","collapsed"];
 internal static McpException Bad(string detail)=>new("invalid_argument",detail);
 internal static string Text(Obj obj,string key,int max=128,bool allowEmpty=false){
  if(obj[key]?.GetValueKind()!=JsonValueKind.String)throw Bad("需要字符串 "+key);
  string text=obj[key].Str();
  if((!allowEmpty&&string.IsNullOrWhiteSpace(text))||text.Length>max||text.Any(char.IsControl))throw Bad(key+" 为空、过长或含控制符");
  return text;
 }
 internal static double Number(Obj obj,string key,double min=-1e8,double max=1e8){
  var n=obj[key];
  if(n?.GetValueKind()!=JsonValueKind.Number||!double.TryParse(n.Str(),NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||
      !double.IsFinite(v)||v<min||v>max)throw Bad(key+" 数值超出范围 "+min+".."+max);
  return v;
 }
 internal static int Int(Obj obj,string key,int min=0,int max=10800){
  var v=Number(obj,key,min,max);if(v!=Math.Truncate(v))throw Bad(key+" 必须是整数");return (int)v;
 }
 static bool Flag(Obj obj,string key)=>obj[key]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False?obj[key].Yes():throw Bad(key+" 需要布尔值");
 static void Only(Obj cmd,params string[] keys){
  foreach(var item in cmd)if(item.Key!="op"&&!keys.Contains(item.Key))throw Bad("该命令包含不支持的字段");
 }
 string Resolve(string id)=>id.StartsWith('$')?Created[id]?.Str()??throw Bad("批内引用尚未创建"):id;
 string Ref(Obj cmd,string key)=>Resolve(Text(cmd,key));
 void Register(Obj cmd,string id){
  if(!cmd.ContainsKey("as"))return;
  string alias=Text(cmd,"as",52);
  if(!Regex.IsMatch(alias,@"^\$[A-Za-z][A-Za-z0-9_]*$")||Created.ContainsKey(alias))throw Bad("批内编号须为不重复的 $标识符");
  Created[alias]=id;
 }
 BlueprintNode Node(string id)=>doc.Nodes.FirstOrDefault(n=>n.Id==id)??throw new McpException("unknown_node","本图中没有这个节点");
 List<BlueprintNode> Selected(Obj cmd){
  if(cmd["nodeIds"] is not Arr {Count:>0 and <=128} ids)throw Bad("需要 1 到 128 个节点编号");
  var result=ids.Select(t=>t?.GetValueKind()==JsonValueKind.String?Node(Resolve(t.Str())):throw Bad("节点编号必须是字符串")).Distinct().ToList();
  if(result.Count!=ids.Count)throw Bad("重复节点编号");
  return result;
 }
 TimelineTrack Track(Obj cmd){
  var id=Ref(cmd,"trackId");
  var track=doc.Tracks.FirstOrDefault(t=>t.Id==id)??throw new McpException("unknown_track","没有这个轨道");
  if(track.Locked)throw new McpException("track_locked","请先在桌面解除轨道锁定");
  return track;
 }
 static void Properties(BlueprintNode n,Obj p){
  if(p==null||p.Count==0)throw Bad("fields 不能为空");
  foreach(var key in p.Select(x=>x.Key))switch(key){
   case "name":n.Name=Text(p,key,96);break;
   case "note":n.Note=Text(p,key,1024,true);break;
   case "text":n.Text=Text(p,key,128,true);break;
   case "value":n.Value=Number(p,key);break;
   case "unit" when n.Type is "input" or "constant" or "output":
    string unit=Text(p,key);
    if(!Blueprint.Units.Contains(unit))throw Bad("此单位不可用");
    n.Unit=unit;break;
   case "exposed" when n.Type=="input":n.Exposed=Flag(p,key);break;
   case "muted" when NodeMute.Can(n):n.Muted=Flag(p,key);break;
   case "width":n.Width=Number(p,key,160,680);break;
   case "collapsed":n.Collapsed=Flag(p,key);break;
   case "key":n.Key=Text(p,key,64);break;
   case "shared" when n.Type=="skillVar":n.Shared=Flag(p,key);break;
   case "stack":n.Stack=Text(p,key,64);break;
   case "max":n.Max=Int(p,key,1,1000000);break;
   case "num":n.Num=Int(p,key,-100000,100000);break;
   case "duration":n.Duration=Int(p,key,0,36000);break;
   case "delay":n.Delay=Int(p,key,0,36000);break;
   case "bonus":n.Bonus=Number(p,key);break;
   case "flat":n.Flat=Number(p,key);break;
   case "element":n.Element=Text(p,key,48);break;
   case "event":n.Event=Text(p,key,64);break;
   case "stat":n.Stat=Text(p,key,48);break;
   default:throw Bad("该节点不支持请求的属性");
  }
  if(n.Type is "input" or "constant"&&(n.Unit=="boolean"&&n.Value is not (0 or 1)||n.Unit=="integer"&&n.Value!=Math.Truncate(n.Value)))throw Bad("数值与单位不符");
 }
 void Wire(Obj c){
  Only(c,"from","fromPort","to","toPort","as");
  var a=Node(Ref(c,"from"));var b=Node(Ref(c,"to"));
  string output=Text(c,"fromPort"),input=Text(c,"toPort");
  var src=Blueprint.Ports(a).Out.FirstOrDefault(p=>p.Id==output);
  var dst=Blueprint.Ports(b).In.FirstOrDefault(p=>p.Id==input);
  if(src==null||dst==null)throw new McpException("unknown_port","输出或输入端口不存在");
  if(a==b||MenuCatalog.Mismatch(src,dst)||!FormulaOps.Compatible(src.Type,dst.Type))throw new McpException("incompatible_port","节点或端口类型不匹配");
  if(src.Type==PortType.BuffKey&&b.Type=="exposeBuff")throw new McpException("unsupported_capability","公开 Buff 端口需要在桌面单独授权");
  if(doc.Links.Any(l=>src.Type==PortType.Exec?l.From.Node==a.Id&&l.From.Port==output:l.To.Node==b.Id&&l.To.Port==input))
   throw new McpException("port_occupied","端口已被占用，请在同一批中明确断开原连线");
  BlueprintPane.AttachWire(doc,new(a.Id,output,false),new(b.Id,input,true),src.Type);
  Register(c,doc.Links.Last().Id);
 }
 void Timeline(Obj c,string op){
  if(op=="add_track"){
   Only(c,"kind","name","as");
   string kind=Text(c,"kind");if(!TrackKinds.Contains(kind))throw Bad("此轨道类型尚不支持新建");
   var t=new TimelineTrack{Id="t"+Guid.NewGuid().ToString("N"),Kind=kind,Name=Text(c,"name",80)};
   doc.Tracks.Add(t);Register(c,t.Id);return;
  }
  var track=Track(c);
  if(op=="remove_track"){Only(c,"trackId");doc.Tracks.Remove(track);return;}
  TimelineEvent ev;
  if(op=="add_event"){
   Only(c,"trackId","name","frame","duration","interval","count","as");
   if(!TrackKinds.Contains(track.Kind))throw Bad("动作状态轨道需在桌面新建完整区块");
   ev=new(){Id="e"+Guid.NewGuid().ToString("N"),Name=Text(c,"name",80),Frame=Int(c,"frame"),Count=1,Duration=1};
   track.Events.Add(ev);Register(c,ev.Id);
  }else{
   var id=Ref(c,"eventId");
   ev=track.Events.FirstOrDefault(e=>e.Id==id)??throw new McpException("unknown_event","该轨道没有这个事件");
   if(op=="remove_event"){Only(c,"trackId","eventId");track.Events.Remove(ev);return;}
   Only(c,"trackId","eventId","name","frame","duration","interval","count");
  }
  if(c.ContainsKey("name"))ev.Name=Text(c,"name",80);
  if(c.ContainsKey("frame"))ev.Frame=Int(c,"frame");
  if(c.ContainsKey("duration"))ev.Duration=Int(c,"duration");
  if(c.ContainsKey("interval"))ev.Interval=Int(c,"interval");
  if(c.ContainsKey("count"))ev.Count=Int(c,"count",1,512);
  if(ev.Frame+ev.Duration>10800||ev.Count>1&&ev.Frame+(long)(ev.Count-1)*ev.Interval>10800)throw Bad("事件超出技能时间轴边界");
 }
 internal void Apply(Obj c){
  string op=Text(c,"op");
  if(c["scopeId"]!=null){
   if(local!=null||op is not ("set_node" or "set_port" or "set_parameter" or "show_port" or "move_node" or "align_nodes" or "connect" or "disconnect" or "rewire"))
    throw Bad("组内局部编辑仅支持属性、端口、位置与连线");
   string id=Ref(c,"scopeId");
   var group=doc.Groups.SingleOrDefault(g=>g.Id==id)??throw new McpException("unknown_group","此组编号不存在");
   var command=c.Copy().AsObject();command.Remove("scopeId");
   GroupInterface.Sync(doc);
   local=new BlueprintDoc{Kind=doc.Kind,Id=group.Id,Nodes=group.Nodes,Links=group.Links,Groups=doc.Groups};
   try{Apply(command);}finally{local=null;GroupInterface.Sync(doc);}
   return;
  }
  switch(op){
   case "set_port":case "show_port":EditPort(c,op);break;
   case "rewire":Rewire(c);break;
   case "add_node":{
    Only(c,"type","x","y","fields","groupId","as");string type=Text(c,"type");
    if(type=="formulaGroup"||!(BlueprintPane.FindNodes(doc.Kind,"",false).Any(p=>p.type==type)||ObjectGroups.Template(type)))
     throw new McpException("unsupported_capability","当前图不支持直接创建该节点，公式组请用 group_nodes");
    double x=Number(c,"x",-12000,12000),y=Number(c,"y",-12000,12000);
    var node=BlueprintPane.CreateNodeFor(session,type,new(x+Blueprint.NodeW/2,y+40),c.ContainsKey("groupId")?Ref(c,"groupId"):null);
    if(node==null)throw Bad("节点组不存在");
    node.X=x;node.Y=y;
    if(c.ContainsKey("fields"))Properties(node,c["fields"] as Obj);
    ObjectGroups.Install(doc,node);doc.Nodes.Add(node);Register(c,node.Id);break;
   }
   case "remove_node":{
    Only(c,"nodeId");var node=Node(Ref(c,"nodeId"));
    if(BuffClosure.Boundary(node.Type))throw Bad("组边界不能单独删除");
    StackBindings.Delete(doc,[node.Id]);break;
   }
   case "set_node":Only(c,"nodeId","fields");Properties(Node(Ref(c,"nodeId")),c["fields"] as Obj);break;
   case "set_parameter":{
    Only(c,"nodeId","parameterId","value");var n=Node(Ref(c,"nodeId"));string id=Ref(c,"parameterId");
    var arg=(n.Type=="formulaGroup"?FormulaOps.Parameters(n):n.Arguments).FirstOrDefault(p=>p.Id==id&&p.Exposed);
    if(arg==null)throw Bad("此节点没有该公开参数");
    double v=Number(c,"value");if(arg.Unit=="boolean"&&v is not (0 or 1)||arg.Unit=="integer"&&v!=Math.Truncate(v)||arg.MenuId!=null&&!MenuCatalog.Valid(arg.MenuId,v))throw Bad("参数值与类型不符");
    n.Overrides[id]=v;break;
   }
   case "move_node":{
    Only(c,"nodeId","x","y");var n=Node(Ref(c,"nodeId"));n.X=Number(c,"x",-12000,12000);n.Y=Number(c,"y",-12000,12000);break;
   }
   case "align_nodes":{
    Only(c,"nodeIds","axis");var picks=Selected(c);string axis=Text(c,"axis");
    foreach(var n in picks)if(axis=="x")n.X=picks[0].X;else if(axis=="y")n.Y=picks[0].Y;else throw Bad("axis 须为 x 或 y");break;
   }
   case "connect":Wire(c);break;
   case "disconnect":{
    Only(c,"linkId");string id=Ref(c,"linkId");
    if(doc.Links.RemoveAll(l=>l.Id==id)!=1)throw new McpException("unknown_link","没有这个连线");break;
   }
   case "group_nodes":{
    Only(c,"nodeIds","as");var selected=Selected(c);var ids=selected.Select(n=>n.Id).ToHashSet();string id,error;
    if(selected.Any(n=>n.Type=="input"&&n.Exposed))throw Bad("公开输入必须留在组外");
    if(selected.All(FormulaGroups.CanWrap))error=FormulaGroups.Wrap(doc,ids,out id);
    else{error=SkillGroups.Encapsulate(doc,ids);id=doc.Nodes.LastOrDefault()?.Id;}
    if(error!=null)throw Bad(error);Register(c,id);break;
   }
   case "expand_group":{
    Only(c,"nodeId");var node=Node(Ref(c,"nodeId"));
    string error=node.Type=="formulaGroup"?FormulaGroups.Unwrap(doc,node,out _):SkillGroups.Expand(doc,node.Id);
    if(error!=null)throw Bad(error);break;
   }
   case "move_modifier":{
    Only(c,"fromIndex","toIndex");
    if(doc.Gear?.Modifiers is not Arr {Count:>0} modifiers)throw Bad("本图没有修改器列表");
    int from=Int(c,"fromIndex",0,modifiers.Count-1),to=Int(c,"toIndex",0,modifiers.Count-1);var item=modifiers[from];
    modifiers.RemoveAt(from);modifiers.Insert(to,item);break;
   }
   case "add_track" or "remove_track" or "add_event" or "remove_event" or "set_event":Timeline(c,op);break;
   default:throw new McpException("unsupported_capability","不支持该蓝图编辑命令，请核对 get_context 的 editCommands");
  }
 }
}
