using System.Windows.Shapes;
using ShapePath = System.Windows.Shapes.Path;

namespace Rotation;

sealed partial class BlueprintPane {
  PortTag grabbed,hoverPort;
  BlueprintLink movingLink;
  List<BlueprintLink> movingFan=[];
  readonly List<ShapePath> fanWires=new();
  bool linkMoved;
  static PortTag SourceOf(BlueprintLink l)=>new(l.From.Node,l.From.Port,false);
  static PortTag DestOf(BlueprintLink l)=>new(l.To.Node,l.To.Port,true);
  void Attach(BlueprintDoc doc,PortTag from,PortTag to,PortType type){
    AttachWire(doc,from,to,type);
    if(type==PortType.BuffKey)BindExport(from,to);
  }
  internal static void AttachWire(BlueprintDoc doc,PortTag from,PortTag to,PortType type){
    if(type==PortType.StackRef){
      StackBindings.Bind(doc,doc.Nodes.First(n=>n.Id==to.NodeId),doc.Nodes.First(n=>n.Id==from.NodeId));
      return;
    }
    if(type==PortType.Exec){
      var destination=doc.Nodes.First(n=>n.Id==to.NodeId);
      if(destination.Type=="buff")destination.RequireExec=true;
      doc.Links.RemoveAll(l=>SourceOf(l)==from);
    }
    if(type!=PortType.Exec)doc.Links.RemoveAll(l=>DestOf(l)==to);
    BuffClosure.Link(doc,from.NodeId,from.PortId,to.NodeId,to.PortId);
    if(type==PortType.ModBinding){
      var dest=doc.Nodes.FirstOrDefault(t=>t.Id==to.NodeId);
      if(dest!=null&&ModifierNodes.Declaration(doc,dest) is {} def&&!BuffClosure.Slots(def).Contains(dest.Key))
        dest.Key=BuffClosure.Slots(def).FirstOrDefault()??"";
    }
  }
  bool CanConnect(PortTag a,PortTag b,out string reason){
    reason=null;
    if(a==null||b==null||!sockets.TryGetValue(a,out var sa)||!sockets.TryGetValue(b,out var sb))
      reason="接口已经变动，请重新拖线。";
    else if(a.Input==b.Input)reason="请连接一个输出和一个输入。";
    else if(a.IsNew&&b.IsNew)reason="至少一端要有确定的类型。";
    else if(a.NodeId==b.NodeId||sa.Host==sb.Host)reason="不能连接同一个节点。";
    else if(a.IsNew||b.IsNew){
      var blank=a.IsNew?sa:sb;
      var type=SocketType(a.IsNew?sb:sa,(a.IsNew?b:a).Input);
      var kind=SocketInterfaces.Extension(blank.Host,(a.IsNew?a:b).Input);
      if(!SocketInterfaces.Accepts(blank.Host,kind,type)){
        reason=kind==SocketKind.Effect&&type is PortType.BuffEffect or PortType.ModDefinition?"一个 Buff 最多包含 16 个效果。":
          "无法用"+Blueprint.PortLabel(type)+"创建此接口。"+SocketInterfaces.Description(kind);
      }else if(kind==SocketKind.Field&&SocketInterfaces.Peers(s.Doc,blank.Host).Any(n=>n.Signal.Fields is not {Count:<16}))
        reason="同图的事件中有字段缺失或已达 16 个字段。";
    }else {
      var from=(a.Input?sb:sa).Def;
      var to=(a.Input?sa:sb).Def;
      if(rules!=null)reason=RuleConnectionProblem(a.Input?b:a,a.Input?a:b);
      else if(MenuCatalog.Mismatch(from,to))reason=MenuCatalog.Conflict(from,to);
      else if(!FormulaOps.Compatible(from.Type,to.Type))
        reason=from.Type==PortType.Exec||to.Type==PortType.Exec?"执行端口不能连接到数据端口。":
          $"类型不兼容  {Blueprint.PortLabel(from.Type)} → {Blueprint.PortLabel(to.Type)}";
      else if(from.Type==PortType.ObjectSlot){
        var src=a.Input?b:a;var dst=a.Input?a:b;
        var start=s.Doc.Nodes.FirstOrDefault(n=>n.Id==src.NodeId)??(a.Input?sb:sa).Host;
        var end=s.Doc.Nodes.FirstOrDefault(n=>n.Id==dst.NodeId)??(a.Input?sa:sb).Host;
        reason=new ObjectConnections(s.Doc).Problem(start,src.PortId,end,dst.PortId);
      }
    }
    return reason==null;
  }
  PortTag Materialize(PortTag blank,PortTag fixedPort){
    var host=sockets[blank].Host;var other=sockets[fixedPort];
    var otherNode=s.Doc.Nodes.FirstOrDefault(n=>n.Id==fixedPort.NodeId)??other.Host;
    string label=SocketInterfaces.GuessName(otherNode,other.Def);
    var created=SocketInterfaces.Extend(s.Doc,host,blank.Input,SocketType(other,fixedPort.Input),label);
    if(other.Def.MenuId is {} id&&s.Doc.Nodes.FirstOrDefault(x=>x.Id==created.NodeId) is {Type:"input" or "output"} def){
      def.MenuId=id;def.Value=MenuFallback(otherNode,other.Def.Id);
    }
    return created;
  }
  bool TryConnect(PortTag a,PortTag b,BlueprintLink lift=null,bool swap=false){
    if(!CanConnect(a,b,out var reason)){Tell(reason,Gold);return false;}
    var from=a.Input?b:a;
    var to=a.Input?a:b;
    var src=sockets[from];var dst=sockets[to];
    bool expanded=from.IsNew||to.IsNew;
    var type=from.IsNew?dst.Def.Type:src.Def.Type;
    bool exclusive=type!=PortType.Exec;
    var previous=exclusive?s.Doc.Links.FirstOrDefault(l=>DestOf(l)==to):null;
    if(previous!=null&&SourceOf(previous)==from){Tell("已保留原连线。",Dim);return true;}
    PortTag swapFrom=null,swapTo=null;
    if(swap&&previous!=null&&lift!=null&&lift!=previous&&type!=PortType.Exec){
      swapFrom=SourceOf(previous);swapTo=DestOf(lift);
      if(!CanConnect(swapFrom,swapTo,out reason)){Tell("无法交换。"+reason,Gold);return false;}
    }
    if(expanded){
      selected.Clear();selected.Add((from.IsNew?src:dst).Host.Id);
    }
    s.Edit(()=>{
      if(from.IsNew)from=Materialize(from,to);
      if(to.IsNew)to=Materialize(to,from);
      if(lift!=null)s.Doc.Links.Remove(lift);
      if(swapFrom!=null)Attach(s.Doc,swapFrom,swapTo,sockets[swapFrom].Def.Type);
      Attach(s.Doc,from,to,type);
    });
    if(s.Issues.FirstOrDefault(i=>i.NodeId==to.NodeId&&i.PortId==to.PortId&&i.LinkId!=null) is {} issue)
      Tell(issue.Message,Gold);
    else Tell((expanded?"已新增接口并连接  ":swapFrom!=null?"已交换连线  ":"已连接  ")+src.Host.Name+" → "+dst.Host.Name);
    return true;
  }

  void BeginLink(PortTag from,Point p,bool moveOutgoing=false,bool keepInput=false){
    if(!sockets.ContainsKey(from))return;
    grabbed=from;startWorld=p;linkMoved=false;
    connected.TryGetValue(from,out var links);
    movingLink=from.Input&&!keepInput&&links?.Count==1?links[0]:null;
    if(movingLink!=null&&!sockets.ContainsKey(SourceOf(movingLink)))movingLink=null;
    movingFan=moveOutgoing&&!from.Input&&!from.IsNew&&links?.Count>0?[..links]:[];
    linkFrom=movingLink!=null?SourceOf(movingLink):from;
    linkStart=PortPoint(linkFrom);
    mode=Mode.Link;
    world.CaptureMouse();
    foreach(var l in movingFan){
      if(wirePaths.TryGetValue(l.Id,out var old))old.Opacity=.15;
      var path=new ShapePath{IsHitTestVisible=false,StrokeThickness=2,Stroke=B(ColorOf(sockets[from].Def.Type))};
      Panel.SetZIndex(path,7);world.Children.Add(path);fanWires.Add(path);
    }
    if(movingLink!=null&&wirePaths.TryGetValue(movingLink.Id,out var held))held.Opacity=.18;
    wire.Visibility=movingFan.Count==0?Visibility.Visible:Visibility.Collapsed;
    wire.StrokeDashArray=!linkFrom.IsNew&&sockets[linkFrom].Def.Type==PortType.Exec?new DoubleCollection{4,3}:null;
    wire.Stroke=B(linkFrom.IsNew?PortIdle:ColorOf(sockets[linkFrom].Def.Type));
    wire.Data=linkFrom.Input?Route(p,linkStart):Route(linkStart,p);
    Tell(movingFan.Count>0?"拖到另一个输出以移动全部连线  ·  Esc 取消":
      movingLink!=null?"拖到新输入改接  ·  Alt 交换  ·  拖到空白处断开  ·  Esc 取消":
      "拖到圆点连接  ·  拖到 ＋ 创建接口  ·  松开到空白处搜索节点  ·  Esc 取消",Dim);
  }
  bool ValidTarget(PortTag tag,out string reason){
    if(movingFan.Count==0)return CanConnect(linkFrom,tag,out reason);
    reason=null;
    if(tag==null||tag.Input||tag.IsNew||tag==grabbed){reason="请拖到另一个已有的输出。";return false;}
    foreach(var l in movingFan)if(!CanConnect(tag,DestOf(l),out reason))return false;
    if(sockets[tag].Def.Type==PortType.Exec&&connected.ContainsKey(tag)){reason="目标执行口已连接。";return false;}
    return true;
  }
  void ResetHighlight(){
    if(hoverPort!=null&&sockets.TryGetValue(hoverPort,out var mark)){
      RingDot(PortKey(hoverPort.NodeId,hoverPort.PortId),mark.Dot);
      mark.Dot.RenderTransform=Transform.Identity;
    }
    hoverPort=null;
  }
  void LinkPreview(Point p){
    if(!linkMoved&&(p-startWorld).Length*scale.ScaleX<3)return;
    linkMoved=true;
    var next=AtSocket(p,null,true);
    if(next!=hoverPort){
      ResetHighlight();
      hoverPort=next;
      if(next!=null){
        bool valid=ValidTarget(next,out var why);
        var mark=sockets[next];
        mark.Dot.RenderTransformOrigin=new(.5,.5);
        mark.Dot.RenderTransform=new ScaleTransform(1.35,1.35);
        mark.Dot.BorderBrush=B(valid?Green:"#FF717B");mark.Dot.BorderThickness=new Thickness(2);
        var color=valid?ColorOf(sockets[linkFrom.IsNew?next:linkFrom].Def.Type):"#FF717B";
        wire.Stroke=B(color);
        Tell(valid?(next.IsNew||linkFrom.IsNew?"松开新建接口并连接":"松开连接")+"  ·  "+mark.Host.Name:why,valid?Green:Gold);
      }else{
        wire.Stroke=B(linkFrom.IsNew?PortIdle:ColorOf(sockets[linkFrom].Def.Type));
        Tell(movingFan.Count>0?"拖到另一个输出以移动全部连线":movingLink!=null?"松开断开原连线  ·  Esc 取消":
          linkFrom.IsNew?"松开搜索节点并创建对应接口":"松开搜索兼容节点  ·  Esc 取消",Dim);
      }
    }
    if(next!=null&&ValidTarget(next,out _))p=PortPoint(next);
    wire.Data=linkFrom.Input?Route(p,linkStart):Route(linkStart,p);
    for(int i=0;i<fanWires.Count;i++)fanWires[i].Data=Route(p,PortPoint(DestOf(movingFan[i])));
  }
  void FinishLink(Point p,bool swap=false,bool allowSearch=true){
    var target=AtSocket(p,null,true);
    bool moved=linkMoved||(p-startWorld).Length*scale.ScaleX>=3;
    var head=grabbed;var active=linkFrom;
    var saved=movingLink;var outgoing=movingFan;
    var valid=ValidTarget(target,out var why);
    bool empty=TagOf<string>(world.InputHitTest(p) as DependencyObject)==null&&
      new Rect(viewport.RenderSize).Contains(world.TranslatePoint(p,viewport));
    ClearLink();
    if(!moved||target==head){
      if(!moved&&head.IsNew)AddSocketMenu(head);else UpdateStatus();
      return;
    }
    if(outgoing.Count>0){
      if(!valid){Tell(why,Gold);return;}
      s.Edit(()=>{
        foreach(var l in outgoing){
          s.Doc.Links.Remove(l);Attach(s.Doc,target,DestOf(l),sockets[target].Def.Type);
        }
      });
      Tell("已移动 "+outgoing.Count+" 条连线。");return;
    }
    if(target!=null){
      if(!valid){Tell(why,Gold);return;}
      TryConnect(active,target,saved,swap);return;
    }
    if(!empty){Tell("未改变原连线。",Dim);return;}
    if(saved!=null){s.Edit(()=>s.Doc.Links.Remove(saved));Tell("已断开连线。");return;}
    if(allowSearch)SearchNodes(active,p);else UpdateStatus();
  }
  void ClearLink(){
    ResetHighlight();mode=Mode.None;
    foreach(var path in fanWires)world.Children.Remove(path);
    fanWires.Clear();
    foreach(var path in wirePaths.Values)path.Opacity=1;
    if(wire!=null)wire.Visibility=Visibility.Collapsed;
    grabbed=linkFrom=null;movingLink=null;movingFan=[];
    if(world.IsMouseCaptured)world.ReleaseMouseCapture();
  }
}
