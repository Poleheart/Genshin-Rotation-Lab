namespace Rotation;

// The menu inserts a normal group and a call. Nothing in the compiler or in
// the simulator recognizes template names. Editing the inner graph is enough
// to change behavior, and cancelling placement leaves no orphan definition.
static class ObjectGroups {
  internal static bool Template(string type)=>type is "summonGroup" or "fieldGroup";
  internal static BlueprintNode Make(bool field,Point at,string key=null){
    key??="g"+Guid.NewGuid().ToString("N")[..10];
    var doc=new BlueprintDoc{Kind="skill"};
    string Id(string id)=>key+"_"+id;
    BlueprintNode Node(string id,string type,string label,int x,int y){
      var node=new BlueprintNode{Id=Id(id),Type=type,Name=label,X=x,Y=y};
      SkillImpact.Init(node);doc.Nodes.Add(node);return node;
    }
    void Link(string a,string p,string b,string q="in")=>BuffClosure.Link(doc,Id(a),p,Id(b),q);
    int top=40,dy=0;
    void Input(string id,string type,string name,string b,string q){
      Node(id,type,name,12,dy++*110+top);
      Link(id,ClockNodes.Socket(type),b,q);
    }
    void Number(string id,string name,double value,string b,string q,string unit="number"){
      var n=Node(id,"input",name,12,dy++*110+top);n.Value=value;n.Unit=unit;
      if(q is "policy" or "anchor")n.MenuId=MenuCatalog.Domain(field?"skillZone":"skillHost",q);
      Link(id,"value",b,q);
    }
    int next=0;
    void Output(string id,string name,string a,string p,bool exec=true){
      Node(id,exec?"skillSignalOut":"skillSlotOut",name,1490,top+next++*106);
      Link(a,p,id,exec?"in":"slot");
    }
    var host=Node("host",field?"skillZone":"skillHost",field?"领域成员检测":"召唤物存续",366,top);
    var timer=Node("timer","skillCycle",field?"领域周期":"召唤物周期",772,top+125);
    timer.Duration=0;timer.Delay=15;timer.Num=30;
    Input("slot","skillSlotIn",field?"领域槽":"召唤物槽","host","slot");
    if(field){
      Input("objects","skillSetIn","候选集合","host","objects");
      Input("area","skillAreaIn","空间范围","host","area");
    }
    Input("clock","skillSlotIn","周期槽","timer","slot");
    Number("duration","持续帧",300,"host","duration");
    Number("policy","重施方式",0,"host","policy");
    if(field){
      Number("anchor","领域锚点",0,"host","anchor");
      Number("scan","检查间隔帧",15,"host","scan");
      Number("grace","离开宽限帧",0,"host","grace");
      Number("restore","驱散后补发",0,"host","restore","boolean");
      Number("bind","跟随父对象",0,"host","bind","boolean");
    }
    if(!field){
      Input("center","skillSetIn","生成中心","host","center");
      doc.Nodes[^1].DefaultSet="active";
      Number("parallel","并行实例",0,"host","parallel","boolean");
      Link("parallel","value","timer","parallel");
      Number("offsetX","生成横偏移",0,"host","offsetX");
      Number("offsetY","生成纵偏移",0,"host","offsetY");
    }
    Number("first","首次延迟",15,"timer","first");
    Number("count","次数上限",0,"timer","count");
    Number("interval","间隔帧",30,"timer","interval");
    Link("host","created","timer");Link("host","ref","timer","host");
    if(field){
      Node("each","skillEachMember","遍历当前成员",1136,top+130);
      Link("timer","pulse","each");Link("host","ref","each","slot");
      Output("enter","成员进入","host","enter");
      Output("stay","成员持续","host","stay");
      Output("pulse","成员周期","each","each");
      Output("leave","成员离开","host","leave");
      Output("after","本轮完成","each","then");
    }else Output("pulse","周期触发","timer","pulse");
    Output("end","结束时","host","end");
    Output("ref",field?"领域引用":"召唤物引用","host","ref",false);
    Output("cycle","周期引用","timer","ref",false);
    var group=new BlueprintGroup{
      Id=key,Name=field?"创建领域":"创建召唤物",Nodes=doc.Nodes,Links=doc.Links,
      Panels=new(){Input=new(){X=12,Y=top,Width=268},Output=new(){X=field?1490:1170,Y=top,Width=238}}
    };
    var call=new BlueprintNode{Id=Blueprint.NewNodeId(),Key=key,Type="skillGroup",Name=group.Name,
      Width=344,X=Math.Round(at.X-172),Y=Math.Round(at.Y-40),PendingGroup=group,
      Arguments=GroupInterface.Exposed(group.Nodes).ToList(),Channels=group.Nodes.Where(n=>ClockNodes.Boundary(n.Type)).ToList()};
    return call;
  }
  internal static void Install(BlueprintDoc d,BlueprintNode n){
    if(n.PendingGroup==null)return;
    var g=n.PendingGroup;g.Name=n.Name=SocketInterfaces.Unique(d.Groups.Select(x=>x.Name),g.Name);
    d.Groups.Add(g);n.PendingGroup=null;
  }
}

static partial class SkillGroups {
  // Expand one call without modifying other instances. Unwired area inputs
  // stay optional and unbound slot inputs become ordinary private slots.
  static string ExpandSockets(BlueprintDoc d,BlueprintNode call,BlueprintGroup g,BlueprintNode start){
    var arguments=d.Links.Where(l=>l.To.Node==call.Id).ToLookup(l=>l.To.Port);
    var consumers=d.Links.Where(l=>l.From.Node==call.Id).ToLookup(l=>l.From.Port);
    var local=Blueprint.Parse(Blueprint.Serialize(new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="skill",Nodes=g.Nodes,Links=g.Links}));
    var map=new Dictionary<string,string>();
    var values=new Dictionary<string,LinkEnd>();
    var outputs=new Dictionary<string,string>();
    var copies=new List<BlueprintNode>();
    var links=new List<BlueprintLink>();
    void Connect(LinkEnd from,LinkEnd to)=>links.Add(new(){Id=Blueprint.NewLinkId(),From=new(from.Node,from.Port),To=new(to.Node,to.Port)});
    var origin=g.Panels?.Input;
    double parameterY=origin?.Y??0;
    foreach(var n in local.Nodes){
      var id=n.Id;
      bool channel=ClockNodes.Boundary(n.Type);
      if(n.Type=="output"||ClockNodes.Output(n.Type)){
        outputs[id]=(channel?"socket.":"out.")+id;continue;
      }
      if(channel||n.Type=="input"&&n.Exposed){
        var wire=arguments[(channel?"socket.":"arg.")+id].FirstOrDefault();
        if(wire!=null){values[id]=wire.From;continue;}
        if(channel){
          if(SharedNodes.SetDefault(n)){
            n.Type="objects";n.Text=n.DefaultSet;n.DefaultSet=null;n.Num=0;
          }else if(n.Type=="skillSlotIn"){
            n.Type="skillSlot";n.Key=SkillIr.LocalSlot("/"+call.Id,id);
          }else continue;
        }else{
          n.Value=call.Overrides.GetValueOrDefault(id,n.Value);n.Type="constant";n.Exposed=false;
        }
        n.X=origin?.X??0;n.Y=parameterY;parameterY+=Blueprint.NodeHeight(n)+20;
      }
      n.X+=call.X-start.X;n.Y+=call.Y-start.Y;
      n.Id=map[id]=Blueprint.NewNodeId();
      copies.Add(n);
    }
    foreach(var wire in g.Links){
      var from=map.TryGetValue(wire.From.Node,out string src)?new LinkEnd(src,wire.From.Port):values.GetValueOrDefault(wire.From.Node);
      if(from==null)continue;
      if(outputs.TryGetValue(wire.To.Node,out string output)){
        foreach(var l in consumers[output])Connect(from,l.To);
      }else if(map.TryGetValue(wire.To.Node,out var dest))Connect(from,new(dest,wire.To.Port));
    }
    foreach(var wire in arguments["in"])Connect(wire.From,new(map[start.Id],"in"));
    if(consumers.Contains("then")){
      var last=start;var visited=new HashSet<string>();
      while(visited.Add(last.Id)){
        var next=g.Links.FirstOrDefault(l=>l.From.Node==last.Id&&l.From.Port=="then");
        if(next==null)break;
        last=g.Nodes.First(x=>x.Id==next.To.Node);
      }
      if(!map.ContainsKey(last.Id)||!Blueprint.Ports(last).Out.Any(p=>p.Id=="then"))
        return "展开前请先处理与内部执行出口冲突的「继续」连线。";
      foreach(var wire in consumers["then"])Connect(new(map[last.Id],"then"),wire.To);
    }
    d.Links.RemoveAll(l=>l.From.Node==call.Id||l.To.Node==call.Id);
    d.Nodes.Remove(call);
    // Place the expanded block as a whole. Moving existing neighbours would
    // alter the layout of other calls and their carefully routed connections.
    var blocked=d.Nodes.Select(x=>new Rect(x.X-36,x.Y-22,Blueprint.NodeWidth(x)+76,Blueprint.NodeHeight(x)+44)).ToArray();
    var inner=copies.Select(x=>new Rect(x.X,x.Y,Blueprint.NodeWidth(x)+4,Blueprint.NodeHeight(x))).ToArray();
    var intervals=from a in inner from b in blocked
      where a.Right>b.Left&&a.Left<b.Right
      orderby b.Top-a.Bottom
      select (low:b.Top-a.Bottom,high:b.Bottom-a.Top);
    double dy=0;
    foreach(var (lo,hi) in intervals)if(lo<dy&&hi>dy)dy=hi;
    if(dy>0)foreach(var n in copies)n.Y+=dy;
    d.Nodes.AddRange(copies);d.Links.AddRange(links);GroupInterface.Sync(d);
    return null;
  }
}
