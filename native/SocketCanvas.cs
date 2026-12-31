using System.Windows.Shapes;
using ShapePath = System.Windows.Shapes.Path;

namespace Rotation;

sealed partial class BlueprintPane {
  sealed record Handle(string Id,string Kind);
  sealed record SocketMark(BlueprintNode Host,PortDef Def,double X,double Y,Border Dot);
  readonly Dictionary<string,BlueprintNode> visibleNodes=new();
  readonly Dictionary<string,BlueprintNode> dockedNodes=new();
  readonly Dictionary<PortTag,SocketMark> sockets=new();
  readonly Dictionary<string,ShapePath> wirePaths=new();
  readonly Dictionary<PortTag,List<BlueprintLink>> connected=new();
  static readonly string PortIdle="#91969F",PortDark="#303339";
  static string ColorOf(PortType type)=>type switch{
    PortType.Menu=>"#DB90DC",PortType.Snapshot or PortType.Flight=>"#7DD3FC",
    PortType.AttackRef or PortType.HitRef or PortType.ResultRef=>"#C6A7F2",
    PortType.Halt or PortType.Poise or PortType.Blunt or PortType.Labels=>"#E7AD75",
    PortType.Cooldown or PortType.Reaction=>"#63DACD",PortType.Center or PortType.Limit or PortType.Sort or PortType.Rotation=>"#92CAA4",
    PortType.RuleFactor=>"#5FD7BB",PortType.RuleAmount=>"#E0BD7B",PortType.RuleAny=>"#A3ACB7",
    PortType.EnemyMove=>"#BEA1F7",PortType.EnemyFollow=>"#DB9ED6",PortType.EnemyMemory=>"#86C4A4",PortType.EnemyActor=>"#69DDCA",PortType.EnemyPatrol=>"#69BCA9",PortType.EnemyTempo=>"#E5B970",
    PortType.EnemySchedule=>"#76A2F4",PortType.EnemyImpact=>"#F79878",PortType.EnemyGeometry=>"#8EBDE7",PortType.EnemyHazard=>"#EA7998",
    PortType.SceneLink=>"#C4A2FA",PortType.SceneSubject=>"#57CFAD",PortType.Exec=>Gold,PortType.ObjectRef=>"#78DCB8",PortType.ObjectSet=>"#59CFB6",
    PortType.HitRecord=>"#E1A971",PortType.ViewSpec=>"#59BFE8",PortType.Listener=>"#DB91F0",PortType.Area=>"#7AC6A6",PortType.Contact=>"#E7BD85",
    PortType.Damage=>"#F78F72",PortType.Aura=>"#59D4EC",PortType.Counter=>"#BBA2ED",
    PortType.ObjectSlot=>"#57DCC4",PortType.Follow=>"#E398C2",PortType.BuffRef=>"#B598F0",PortType.BuffKey=>"#69CCDA",
    PortType.ModDefinition=>"#FFBB72",PortType.ModBinding=>"#E688CA",PortType.BuffEffect=>"#E9A279",PortType.StackRef=>"#62DBB4",PortType.TaskRef=>"#7DD3FC",
    PortType.ModifierRef=>"#E9A279",PortType.Boolean=>"#E37BA3",PortType.Integer=>"#8FD283",
    PortType.Percent=>"#78B7F5",PortType.Text=>"#C79BFF",_=>"#6FA8DC"
  };
  readonly Dictionary<NumericField,Func<double>> inlineFields=new();
  readonly Dictionary<TextBlock,Func<string>> outputFields=new();
  FrameworkElement InterfaceField(BlueprintNode node,int row){
    if(row>=node.Arguments.Count||SocketInterfaces.ExportPanel(node)||Blueprint.NodeWidth(node)<175)return null;
    var n=node.Arguments[row];
    if(n.Unit=="text")return null;
    double width=Math.Clamp(Blueprint.NodeWidth(node)*.43,72,118);
    bool bound=n.Type=="input"&&rules?.InputIsBound(n.Id)==true;
    if(n.Type=="input"&&!bound){
      if(MenuCatalog.Find(n.MenuId) is {} spec)return MenuPicker(node,spec,n.Value,i=>n.Value=i,true,width);
      var input=InlineNumber(node,n,()=>n.Value,v=>n.Value=v,width);
      input.ToolTip="组默认值 · 调用处可覆盖或接入其他值\n"+input.ToolTip;
      return input;
    }
    if(!bound&&n.Type!="output")return null;
    string Label(){
      if(bound)return rules.At(n.Id) is {} x?FormulaNames.Show(x.D(),n.Unit):"外部输入";
      if(rules==null){
        if(s.Result.Lookup[n.Id] is not double v)return "—";
        if(MenuCatalog.Find(n.MenuId) is {} menu&&v>=0&&v<menu.Labels.Length&&Math.Truncate(v)==v)return menu.Labels[(int)v];
        return FormulaNames.Show(v,n.Unit);
      }
      var src=s.Doc.Links.FirstOrDefault(l=>l.To.Node==n.Id)?.From;
      var value=src==null?null:rules.At(RuleGraph.Wire(src));
      return value==null?"—":FormulaNames.Show(value.D(),n.Unit);
    }
    var field=T(Label(),Green,11,true);
    field.Width=width;field.TextTrimming=TextTrimming.CharacterEllipsis;
    field.TextAlignment=bound?TextAlignment.Left:TextAlignment.Right;field.ToolTip=n.Name+" · "+field.Text;
    field.Margin=new(0,0,3,0);outputFields[field]=Label;
    return field;
  }
  NumericField InlineNumber(BlueprintNode owner,BlueprintNode parameter,Func<double> read,Action<double> set,double width,bool canvas=true){
    bool flag=parameter.Unit=="boolean";
    var field=new NumericField(Blueprint.Fmt(read()),flag?0:-1e9,flag?1:1e9,flag||parameter.Unit=="integer",text=>{
      if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)||!double.IsFinite(value))return;
      if(!s.Doc.Nodes.Contains(SocketInterfaces.IsPanel(owner)?parameter:owner))return;
      s.Edit(()=>set(value),false);
      if(canvas&&selected.Contains(owner.Id))RefreshProps();
    },width).Compact();
    field.Tag=parameter.Id;
    field.ToolTip=parameter.Name+" · "+Blueprint.PortLabel(FormulaOps.Unit(parameter.Unit))+
      (parameter.Unit=="percent"?"（150 表示 150%）":"")+"\n"+field.ToolTip;
    field.GotKeyboardFocus+=(_,_)=>{
      if(!selected.SetEquals([owner.Id])){SelectOnly(owner.Id);RefreshProps();}
    };
    if(canvas)inlineFields[field]=read;
    return field;
  }
  internal static Brush PreviewGrid()=>DottedGrid(Transform.Identity);
  static Brush DottedGrid(Transform transform){
    var drawing=new DrawingGroup();
    int step=Preferences.Current.Number("canvas.spacing");
    string mode=Preferences.Current.Text("canvas.grid");
    if(mode=="隐藏")return B("#1E2126");
    using(var dc=drawing.Open()){
      dc.DrawRectangle(B("#1E2126"),null,new Rect(0,0,step,step));
      if(mode=="点阵")dc.DrawEllipse(B("#383D45"),null,new Point(step*.5,step*.5),.88,.88);
      else{
        var pen=new Pen(B("#383D45"),.8);
        dc.DrawLine(pen,new(0,.5),new(step,.5));dc.DrawLine(pen,new(.5,0),new(.5,step));
      }
    }
    var brush=new DrawingBrush(drawing){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
      Viewport=new Rect(0,0,step,step),Stretch=Stretch.None};
    brush.Transform=transform;
    return brush;
  }
  int paintedRevision=-1;
  static double PortScale=>Preferences.Current.Number("canvas.port")/11d;
  static double PortSize(bool compact,bool ghost)=>(compact?9:ghost?13:11)*PortScale;
  internal void RefreshAppearance(){
    if(paintedRevision==PreferenceTheme.Revision)return;
    paintedRevision=PreferenceTheme.Revision;
    viewport.Background=DottedGrid(world.RenderTransform);
    foreach(var (tag,mark) in sockets){
      var dot=mark.Dot;
      if(dot.Parent is not Border ring)continue;
      bool compact=mark.Host.Collapsed;
      double size=PortSize(compact,tag.IsNew);
      dot.Width=dot.Height=size;
      if(mark.Def.Type is not (PortType.ModBinding or PortType.ModDefinition))dot.CornerRadius=new(size/2);
      ring.Width=22*PortScale;ring.Height=compact?11*PortScale:Blueprint.RowH;
      Canvas.SetLeft(ring,mark.X-ring.Width/2);Canvas.SetTop(ring,mark.Y-ring.Height/2);
    }
    if(replayRead==null&&mode==Mode.None)DrawLinks();
    if(wire!=null)wire.StrokeThickness=1.8*PreferenceTheme.WireScale;
  }
  void MakeCanvas(){
    visibleNodes.Clear();dockedNodes.Clear();sockets.Clear();wirePaths.Clear();connected.Clear();
    var doc=s.Doc;
    foreach(var link in doc.Links){
      void Register(PortTag tag){
        if(!connected.TryGetValue(tag,out var list))connected[tag]=list=new();
        list.Add(link);
      }
      Register(new(link.From.Node,link.From.Port,false));
      Register(new(link.To.Node,link.To.Port,true));
    }
    foreach(var side in new[]{true,false}){
      var panel=SocketInterfaces.Panel(doc,side,!s.Fragment&&doc.Kind=="skill");
      if(panel==null)continue;
      visibleNodes[panel.Id]=panel;
      foreach(var entry in panel.Arguments)dockedNodes[entry.Id]=panel;
    }
    if(doc.Kind=="closure"&&doc.Nodes.FirstOrDefault(n=>n.Type=="buffContext") is {} context){
      context.Arguments=doc.Nodes.Where(n=>n.Type=="capture").ToList();
      foreach(var entry in context.Arguments)dockedNodes[entry.Id]=context;
    }
    foreach(var n in doc.Nodes)if(!dockedNodes.ContainsKey(n.Id))visibleNodes[n.Id]=n;
    selected.RemoveWhere(id=>!visibleNodes.ContainsKey(id));
    foreach(var node in visibleNodes.Values)AddNode(node);
  }
  string CanvasId(string id)=>id!=null&&dockedNodes.TryGetValue(id,out var host)?host.Id:id;
  static string FaceTitle(BlueprintNode n)=>SocketInterfaces.IsPanel(n)?n.Name:n.Rule?.Title??LegacyNodes.Title(n);
  void ChangeLayout(BlueprintNode n,Point p,double width,bool collapsed){
    n.X=p.X;n.Y=p.Y;n.Width=width;n.Collapsed=collapsed;
    if(SocketInterfaces.Position(s.Doc,n) is {} place){
      place.X=n.X;place.Y=n.Y;place.Width=width;place.Collapsed=collapsed;
    }
  }
  void Fold(IEnumerable<string> ids){
    var nodes=ids.Where(visibleNodes.ContainsKey).Select(id=>visibleNodes[id]).ToArray();
    if(nodes.Length==0)return;
    bool collapse=nodes.Any(n=>!n.Collapsed);
    s.Edit(()=>{foreach(var n in nodes)ChangeLayout(n,new(n.X,n.Y),n.Width,collapse);},layoutOnly:true);
  }
  void AddNode(BlueprintNode node){
    double width=Blueprint.NodeWidth(node);
    double height=Blueprint.NodeHeight(node)-2*Blueprint.BorderW;
    bool compact=node.Collapsed,panel=SocketInterfaces.IsPanel(node);
    var grid=new Grid{Width=width,Height=height};
    var header=new DockPanel{Height=compact?height:Blueprint.HeaderH,VerticalAlignment=VerticalAlignment.Top,
      Background=B(panel?"#343E47":(node.Type is "formulaGroup" or "skillGroup"||node.Rule?.Op=="call")?"#284D49":"#343941")};
    string title=FaceTitle(node);
    string accent=panel?"#78D6BD":node.Rule?.Accent??Blueprint.Accent(node.Type);
    header.Children.Add(Pin(new Border{Background=B(accent),Width=3},Dock.Left));
    var fold=T(compact?"▶":"▼",White,9);
    fold.Margin=M(0);fold.TextAlignment=TextAlignment.Center;
    header.Children.Add(Pin(new Border{Width=22,Background=Brushes.Transparent,Child=fold,Cursor=Cursors.Hand,
      ToolTip=compact?"展开节点   H":"折叠节点   H",Tag=new Handle(node.Id,"fold")},Dock.Left));
    var legacy=LegacyNodes.Hint(node);
    if(legacy!=null)header.Children.Add(Pin(LegacyNodes.Badge(legacy),Dock.Left));
    bool custom=!panel&&!string.IsNullOrWhiteSpace(node.Name)&&node.Name!=title&&node.Name!=Blueprint.Title(node.Type);
    var caption=T(title,custom?Dim:White,custom?11:12,true);
    caption.Margin=new Thickness(0,1,4,1);double available=width-(legacy!=null?35:0);
    caption.MaxWidth=custom?available*.44:available-36;
    caption.HorizontalAlignment=HorizontalAlignment.Left;
    header.Children.Add(Pin(caption,Dock.Left));
    bool flow=panel&&s.Fragment&&s.Doc.Kind=="skill";
    var name=T(flow?(node.Type==SocketInterfaces.Inputs?"自动进入 ▶":"▶ 执行后返回"):custom?node.Name:"",flow?Gold:White,flow?10:12,true);
    if(flow)name.ToolTip="执行组从唯一未接线的执行输入进入，执行结束后回到调用方。浅色虚线表示自动连接。";
    name.Margin=new Thickness(0,1,10,1);name.TextAlignment=TextAlignment.Right;
    header.Children.Add(name);
    if(!panel)nodeNames[node.Id]=name;
    grid.Children.Add(header);
    var (ins,outs)=SocketInterfaces.VisiblePorts(node);
    var overlay=new Canvas{ClipToBounds=false};
    var body=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(12,Blueprint.HeaderH+Blueprint.PadY,12,0)};
    if(!compact)grid.Children.Add(body);
    for(int i=0;i<Math.Max(ins.Length,outs.Length);i++){
      var row=new Grid{Height=Blueprint.RowH};
      PortDef left=ins.ElementAtOrDefault(i),right=outs.ElementAtOrDefault(i);
      var center=compact?null:replayRead!=null?ReplayValue(node,i):Center(node,i);
      bool divided=left!=null&&right!=null;
      bool dockField=panel||!divided&&left!=null&&center is ComboBox&&StrikeNodes.Handles(node);
      if(divided){
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition());
      }
      void Add(PortDef p,bool input){
        if(p==null)return;
        var tag=SocketInterfaces.Tag(node,p,input);
        string text=p.Label;
        if(node.Type is "constant" or "input"&&node.Unit=="percent"&&!input&&text=="值")text+=" %";
        if(node.Type=="buffContext"&&p.Id=="duration"&&closureFrames is int frames)
          text+=frames==0?" · 0（永久）":$" · {frames} 帧";
        double x=input?0:width;
        double y=compact?(i+1)*height/((input?ins:outs).Length+1):
          Blueprint.HeaderH+Blueprint.PadY+Blueprint.RowH*(i+.5);
        var circle=PortVisual(node,p,tag,x,y,compact);
        Canvas.SetLeft(circle,x-circle.Width/2);
        Canvas.SetTop(circle,y-circle.Height/2);
        overlay.Children.Add(circle);
        if(compact)return;
        var label=T(text,tag.IsNew?White:"#D2D9E2",tag.IsNew?16:11);
        label.TextAlignment=input?TextAlignment.Left:TextAlignment.Right;
        label.Margin=new Thickness(0);
        if(center!=null){
          label.HorizontalAlignment=input?HorizontalAlignment.Left:HorizontalAlignment.Right;
          if(center is NumericField or ComboBox||panel&&center is TextBlock){
            var field=(FrameworkElement)center;
            label.MaxWidth=Math.Max(14,(width-field.Width)/(dockField?1:2)-(dockField?36:15));
            label.TextTrimming=TextTrimming.CharacterEllipsis;
          }
        }
        if(tag.IsNew){
          label.Width=24;label.HorizontalAlignment=input?HorizontalAlignment.Left:HorizontalAlignment.Right;
          label.Cursor=Cursors.Hand;label.Tag=tag;label.ToolTip=circle.ToolTip;
        }else{
          label.Tag=new PortHelp(tag);
          label.ToolTip=text+" · "+Blueprint.PortLabel(p.Type)+"　F1 查此端口";
        }
        if(!input&&divided)Grid.SetColumn(label,1);
        row.Children.Add(label);
      }
      Add(left,true);Add(right,false);
      if(!compact){
        if(center!=null){
          center.SetValue(FrameworkElement.HorizontalAlignmentProperty,dockField
            ?left==null?HorizontalAlignment.Left:HorizontalAlignment.Right:HorizontalAlignment.Center);
          if(divided)Grid.SetColumnSpan(center,2);
          row.Children.Add(center);
        }
        body.Children.Add(row);
      }
    }
    if(!compact&&replayRead!=null&&node.Rule!=null)body.Children.Add(T(replayRead(node.Id),Green,11,true));
    else if(!compact)RuleReadout(node,body);
    foreach(bool left in new[]{true,false}){
      grid.Children.Add(new Border{Background=Brushes.Transparent,Width=5,
        HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right,Cursor=Cursors.SizeWE,
        Tag=new Handle(node.Id,left?"left":"right"),ToolTip="拖动边缘调整节点宽度"});
    }
    grid.Children.Add(overlay);
    var box=new Border{Background=B("#2A2E34"),BorderBrush=B(NodeOutline(node)),
      BorderThickness=new Thickness(Blueprint.BorderW),CornerRadius=new CornerRadius(5),Child=grid,
      Tag=node.Id,SnapsToDevicePixels=true,ToolTip=panel?title:node.Name+"　"+title+"　"+node.Id+(legacy==null?"":"\n旧版节点 · "+legacy)};
    MuteOverlay(node,overlay,box,header,body,width,height);
    Canvas.SetLeft(box,node.X);Canvas.SetTop(box,node.Y);
    Panel.SetZIndex(box,2);
    nodeBox[node.Id]=box;world.Children.Add(box);
  }

  Border PortVisual(BlueprintNode node,PortDef port,PortTag tag,double x,double y,bool compact){
    var ghost=tag.IsNew;
    double size=PortSize(compact,ghost);
    var dot=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(size*.5),
      Background=B(ghost?PortDark:ColorOf(port.Type)),VerticalAlignment=VerticalAlignment.Center,
      HorizontalAlignment=HorizontalAlignment.Center};
    if(!ghost&&port.Type is PortType.ModDefinition or PortType.ModBinding){
      dot.CornerRadius=new CornerRadius(2);
      if(port.Type==PortType.ModDefinition){dot.RenderTransformOrigin=new Point(.5,.5);dot.RenderTransform=new RotateTransform(45);}
    }
    var ring=new Border{Width=22*PortScale,Height=compact?11*PortScale:Blueprint.RowH,Background=Brushes.Transparent,Child=dot,
      Tag=tag,Cursor=Cursors.Cross,ToolTip=ghost
        ?SocketInterfaces.Description(SocketInterfaces.Extension(node,tag.Input))+"。单击选择接口类型。"
        :$"{port.Label} · {Blueprint.PortLabel(port.Type)}（{(tag.Input?"输入":"输出")}）\n拖动连线，右键查看操作"};
    if(!ghost){
      var hint=ring.ToolTip;
      ring.ToolTipOpening+=(_,_)=>{
        var issue=s.Issues.FirstOrDefault(i=>i.PortId==tag.PortId&&i.Locations.Contains(tag.NodeId));
        ring.ToolTip=issue==null?hint:hint+"\n"+issue.Message;
      };
    }
    sockets[tag]=new(node,port,x,y,dot);
    string key=PortKey(tag.NodeId,tag.PortId);
    portDots[key]=dot;RingDot(key,dot);
    ring.MouseEnter+=(_,_)=>{if(mode!=Mode.Link){dot.BorderBrush=B(White);dot.BorderThickness=new Thickness(1.5);}};
    ring.MouseLeave+=(_,_)=>{if(mode!=Mode.Link)RingDot(key,dot);};
    return ring;
  }

  void RingDot(string key,Border dot){
    bool bad=badPorts.Contains(key),ghost=key.EndsWith(SocketInterfaces.More,StringComparison.Ordinal);
    dot.BorderBrush=B(bad?"#F16D78":ghost?PortIdle:"#181B20");
    dot.BorderThickness=new Thickness(bad?2:ghost?1.35:1);
  }
  Point? Anchor(LinkEnd end,bool input){
    if(!sockets.TryGetValue(new(end.Node,end.Port,input),out var pos))return null;
    return new Point(NodeX(pos.Host)+Blueprint.BorderW+pos.X,NodeY(pos.Host)+Blueprint.BorderW+pos.Y);
  }
  Point PortPoint(PortTag tag)=>Anchor(tag.End(),tag.Input)??default;

  // Execution-group boundaries are implicit in the skill IR. They are
  // guides, not editable graph edges or targets for cuts and rewiring.
  void DrawGroupFlow(){
    if(!s.Fragment||s.Doc.Kind!="skill")return;
    var ops=s.Doc.Nodes.Where(n=>Blueprint.HasExecIn(n.Type)).ToArray();
    var entries=ops.Where(n=>!connected.ContainsKey(new(n.Id,"in",true))).Take(2).ToList();
    if(entries.Count!=1)return;
    void Guide(bool entering,BlueprintNode node){
      var panel=visibleNodes.Values.FirstOrDefault(n=>n.Type==(entering?SocketInterfaces.Inputs:SocketInterfaces.Outputs));
      var point=Anchor(new(node.Id,entering?"in":"then"),entering);
      if(panel==null||point==null)return;
      var edge=new Point(NodeX(panel)+(entering?Blueprint.NodeWidth(panel):0),NodeY(panel)+Blueprint.HeaderH*.5+Blueprint.BorderW);
      var line=new System.Windows.Shapes.Path{Data=entering?Route(edge,point.Value,true):Route(point.Value,edge,true),
        Stroke=B(Gold),StrokeThickness=1.5*PreferenceTheme.WireScale,StrokeDashArray=new(){2,3},Opacity=.70,IsHitTestVisible=false};
      linkVisuals.Add(line);world.Children.Add(line);
    }
    Guide(true,entries[0]);
    if(ops.All(n=>Blueprint.Ports(n).Out.Count(p=>p.Type==PortType.Exec)==1)){
      var ends=ops.Where(n=>!connected.ContainsKey(new(n.Id,"then",false))).Take(2).ToList();
      if(ends.Count==1)Guide(false,ends[0]);
    }
  }
  PortTag AtSocket(Point p,DependencyObject source=null,bool snap=false){
    var raw=TagOf<PortTag>(source??world.InputHitTest(p) as DependencyObject);
    if(raw!=null&&sockets.ContainsKey(raw))return raw;
    if(!snap&&TagOf<Handle>(source)!=null)return null;
    double radius=PortScale*(snap?Math.Clamp(14/scale.ScaleX,10,28):Math.Clamp(8/scale.ScaleX,6,14));
    PortTag nearest=null;
    foreach(var (tag,mark) in sockets){
      double dx=NodeX(mark.Host)+Blueprint.BorderW+mark.X-p.X;
      if(Math.Abs(dx)>radius)continue;
      double dy=NodeY(mark.Host)+Blueprint.BorderW+mark.Y-p.Y;
      double distance=Math.Sqrt(dx*dx+dy*dy);
      if(distance<radius){nearest=tag;radius=distance;}
    }
    return nearest;
  }
}
