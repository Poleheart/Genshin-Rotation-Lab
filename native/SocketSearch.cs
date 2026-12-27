namespace Rotation;

sealed partial class BlueprintPane {
  sealed record NodeChoice(string Type,string Label,string Port=null,string Unit=null,string GroupId=null){
    internal int Order {get;init;}
    internal string MenuTitle {
      get{
        int begin=Label.IndexOf('　')+1;
        int id=Label.LastIndexOf("    ",StringComparison.Ordinal);
        int suffix=Label.LastIndexOf("  ›  ",StringComparison.Ordinal);
        return (id>begin?Label[begin..id]:Label[begin..])+(suffix>id?Label[suffix..]:"");
      }
    }
  }
  NodeMenu searchLayer;
  ItemsControl nodeResults=>searchLayer?.Results;
  void CloseSearch(){
    if(searchLayer==null)return;
    centreHost.Children.Remove(searchLayer);searchLayer=null;
    if(Window.GetWindow(viewport)?.IsActive==true)viewport.Focus();
  }
  List<NodeChoice> Choices(PortTag active){
    if(rules!=null)return RuleChoices(active);
    var choices=new List<NodeChoice>();
    PortType wanted=active==null?PortType.Number:sockets[active].Def.Type;
    if(active==null){
      if(BehaviorGraph.Supports(s.Doc.Kind)){
        choices.Add(new(SocketInterfaces.Inputs,"接口　组输入    Group Input"));
        choices.Add(new(SocketInterfaces.Outputs,"接口　组输出    Group Output"));
      }
    }
    var slots=wanted==PortType.ObjectSlot&&active?.IsNew==false?new ObjectConnections(s.Doc):null;
    foreach(var (type,label,groupId) in MenuCandidates()){
      if(active==null){choices.Add(new(type,label,GroupId:groupId));continue;}
      if(type=="formulaGroup")continue;
      string context=(MenuCatalog.IsNode(type)||type=="skillParam")?sockets[active].Def.MenuId:groupId;
      var prototype=CreateNode(type,new(),context);
      if(prototype==null)continue;
      if(!active.IsNew&&!active.Input&&StrikeNodes.CanAdd(prototype,wanted))
        choices.Add(new(type,label+"  ›  "+Blueprint.PortLabel(wanted),SocketInterfaces.More));
      if(!active.IsNew&&!active.Input&&type is "bindMod" or "createBuff"&&SocketInterfaces.Accepts(prototype,SocketKind.Effect,wanted))
        choices.Add(new(type,label+"  ›  "+PortCaption(SocketKind.Effect,wanted),SocketInterfaces.More));
      bool literal=type is "input" or "output" or "constant" or "capture";
      PortType[] variants=active.IsNew&&literal?[PortType.Number,PortType.Percent,PortType.Boolean,PortType.Integer]:[wanted];
      foreach(var variant in variants){
        if(literal&&(SocketInterfaces.Scalar(variant)||variant==PortType.Text))prototype.Unit=SocketInterfaces.Unit(variant);
        var (ins,outs)=Blueprint.Ports(prototype);
        foreach(var port in active.Input?outs:ins){
          var host=sockets[active].Host;
          bool fits=active.IsNew?SocketInterfaces.Accepts(host,SocketInterfaces.Extension(host,active.Input),port.Type):
            active.Input?FormulaOps.Compatible(port.Type,wanted):FormulaOps.Compatible(wanted,port.Type);
          if(!fits||!active.IsNew&&(active.Input?MenuCatalog.Mismatch(port,sockets[active].Def):MenuCatalog.Mismatch(sockets[active].Def,port)))continue;
          if(slots!=null){
            var existing=s.Doc.Nodes.FirstOrDefault(n=>n.Id==active.NodeId)??host;
            if((active.Input?slots.Problem(prototype,port.Id,existing,active.PortId):
              slots.Problem(existing,active.PortId,prototype,port.Id))!=null)continue;
          }
          var suffix=variants.Length>1?Blueprint.PortLabel(port.Type):port.Label;
          choices.Add(new(type,label+"  ›  "+suffix,port.Id,prototype.Unit,context));
        }
      }
    }
    return choices.OrderBy(x=>wanted==PortType.Menu&&active!=null?(x.Type==(active.Input?"menuValue":"menuSelect")&&x.Port=="menu"?0:1):
      active?.IsNew==true?x.Type switch{"constructMod"=>0,"buffEffect"=>1,"ruleEffect"=>2,_=>3}:0).ThenBy(x=>x.Label).ToList();
  }
  IEnumerable<(string Type,string Label,string GroupId)> MenuCandidates(){
    if(BehaviorGraph.Supports(s.Doc.Kind)&&!(s.Fragment&&s.Doc.Kind=="formula")){
      yield return ("summonGroup","对象　创建召唤物    summonGroup 周期 节点组","g"+Guid.NewGuid().ToString("N")[..10]);
      yield return ("fieldGroup","对象　创建领域    fieldGroup 周期 节点组","g"+Guid.NewGuid().ToString("N")[..10]);
    }
    foreach(var (type,label) in FindNodes(s.Doc.Kind,"",s.Fragment)){
      if(ClockNodes.Boundary(type)||type is "skillSpawn" or "skillField" or "skillObject" or "skillPeriod")continue;
      if(type=="formulaGroup"){yield return (type,"复用　公式组（从文件…）    formulaGroup",null);continue;}
      if(type!="skillGroup"||s.Doc.Groups.Count==0){yield return (type,label,null);continue;}
      // Groups on the navigation path have already been excluded from a
      // nested skill draft. A candidate depending on one cannot be called.
      var definitions=s.Doc.Groups.DistinctBy(g=>g.Id).ToDictionary(g=>g.Id);
      var status=new Dictionary<string,bool>();
      bool Available(string key){
        if(string.IsNullOrEmpty(key)||!definitions.TryGetValue(key,out var g))return false;
        if(status.TryGetValue(key,out var ready))return ready;
        status[key]=false;
        return status[key]=g.Nodes.Where(n=>n.Type=="skillGroup").All(n=>Available(n.Key));
      }
      foreach(var group in definitions.Values){
        if(s.Fragment&&!Available(group.Id))continue;
        string name=string.IsNullOrWhiteSpace(group.Name)?group.Id:group.Name;
        if(definitions.Values.Count(g=>g.Name==group.Name)>1)name+=" · "+group.Id;
        yield return (type,"节点组　"+name+"    skillGroup "+group.Id,group.Id);
      }
    }
  }
  BlueprintNode placing;
  // New, free-standing nodes follow the pointer until confirmed. They only
  // enter the document at drop, together with any wire insertion.
  // Quick tools have no cursor placement phase. Keep explicit mouse placement
  // untouched and find a free rectangle near the view centre for quick clicks.
  void PlaceQuickNode(BlueprintNode node){
    double w=Blueprint.NodeWidth(node)+Blueprint.BorderW*2,h=Blueprint.NodeHeight(node);
    var occupied=visibleNodes.Values.Select(n=>new Rect(n.X-22,n.Y-18,Blueprint.NodeWidth(n)+44,Blueprint.NodeHeight(n)+36)).ToArray();
    if(occupied.Length==0)return;
    var center=ViewCenterWorld();
    double x=center.X-w/2,y=center.Y-h/2;
    var q=new Rect(Math.Round(x),Math.Round(y),w,h);
    // Probe a bounded number of neighbouring cells, then use the nearest free
    // interval in the centre column. Existing nodes never move.
    bool Try(double left,double top){
      var box=new Rect(Math.Round(left),Math.Round(top),w,h);
      if(occupied.Any(r=>r.IntersectsWith(box)))return false;
      node.X=box.X;node.Y=box.Y;return true;
    }
    if(Try(q.X,q.Y))return;
    var slots=occupied.OrderBy(r=>(r.Top-center.Y)*(r.Top-center.Y)+(r.Left-center.X)*(r.Left-center.X)).Take(12);
    var options=slots.SelectMany(r=>new Point[]{
      new(x,r.Bottom+4),new(x,r.Top-h-4),new(r.Right+4,y),new(r.Left-w-4,y),
      new(r.Left+22,r.Top-h-4),new(r.Left+22,r.Bottom+4)
    });
    foreach(var point in options.OrderBy(p=>(p-new Point(x,y)).LengthSquared))
      if(Try(point.X,point.Y))return;
    var column=occupied.Where(r=>r.Left<=q.Right&&r.Right>=q.Left);
    double bottom=column.Max(r=>r.Bottom)+4,top=column.Min(r=>r.Top)-h-4;
    Try(q.Left,bottom-y<y-top?bottom:top);
  }
  void AddAt(string type,Point p,PortTag source=null,string port=null,string unit=null,bool place=false,string groupId=null,bool avoidOverlap=false){
    timelineFocus=false;
    if(type is SocketInterfaces.Inputs or SocketInterfaces.Outputs){
      ShowInterface(type==SocketInterfaces.Inputs,p);return;
    }
    if(source!=null&&!sockets.ContainsKey(source))return;
    var node=rules!=null?rules.NewNode(type,p):CreateNode(type,p,groupId);
    if(node==null)return;
    if(unit!=null)node.Unit=unit;
    if(source!=null&&node.Type=="skillParam"&&source.Input){
      var mark=sockets[source];
      if(ActionArguments.ValidKey(source.PortId))node.Key=source.PortId;
      node.Name=mark.Def.Label;node.ParameterHint=mark.Def.Label;
      node.Value=Math.Clamp(Math.Truncate(MenuFallback(mark.Host,source.PortId)),-100000000,100000000);
    }
    if(source!=null&&MenuCatalog.IsNode(node.Type)&&MenuCatalog.Find(sockets[source].Def.MenuId) is {} spec){
      var owner=s.Doc.Nodes.FirstOrDefault(n=>n.Id==source.NodeId)??sockets[source].Host;
      double idx=MenuFallback(owner,source.PortId);
      MenuCatalog.Configure(node,spec.Id,idx>=0&&idx<spec.Keys.Length?spec.Keys[(int)idx]:null);
    }
    bool projected=type=="input"&&s.Doc.Panels?.Input!=null||type=="output"&&s.Doc.Panels?.Output!=null||type=="capture"||type=="exposeBuff"&&s.Doc.Panels?.Output!=null;
    if(avoidOverlap&&source==null&&!place&&!projected)PlaceQuickNode(node);
    if(place&&source==null&&!projected){
      placing=node;visibleNodes[node.Id]=node;
      AddNode(node);nodeBox[node.Id].BorderBrush=B(Green);
      nodeBox[node.Id].Opacity=.91;
      StartMove(p,true);Tell("左键或 Enter 放置  ·  拖到连线上插入  ·  Esc 取消",Dim);return;
    }
    if(source!=null){
      if(port==SocketInterfaces.More&&type is "createBuff" or "skillLaunch"){
        var other=sockets[source];
        port=SocketInterfaces.Extend(s.Doc,node,true,other.Def.Type,SocketInterfaces.GuessName(other.Host,other.Def)).PortId;
      }
      var (ins,outs)=Blueprint.Ports(node);
      var direction=source.Input?outs:ins;
      int index=Array.FindIndex(direction,x=>x.Id==port);
      if(index<0)return;
      node.X=Math.Round(p.X-(source.Input?Blueprint.NodeWidth(node)+Blueprint.BorderW:Blueprint.BorderW));
      node.Y=Math.Round(p.Y-(Blueprint.AnchorY(node,index)-node.Y));
    }
    s.Edit(()=>{
      ObjectGroups.Install(s.Doc,node);
      s.Doc.Nodes.Add(node);
      if(source!=null){
        PortTag created=new(node.Id,port,!source.Input);
        var mark=sockets[source];
        var candidate=created.Input?Blueprint.PortMap(node).In[port]:Blueprint.PortMap(node).Out[port];
        var endpoint=source.IsNew?SocketInterfaces.Extend(s.Doc,mark.Host,source.Input,candidate.Type,SocketInterfaces.GuessName(node,candidate)):source;
        if(source.IsNew&&candidate.MenuId!=null&&s.Doc.Nodes.FirstOrDefault(x=>x.Id==endpoint.NodeId) is {Type:"input" or "output"} def){
          def.MenuId=candidate.MenuId;def.Value=MenuFallback(node,candidate.Id);
        }
        var from=source.Input?created:endpoint;
        var to=source.Input?endpoint:created;
        Attach(s.Doc,from,to,source.IsNew||source.Input?candidate.Type:mark.Def.Type);
      }
    });
    if(node.Type=="exposeBuff")selectedExport=node.Id;
    SelectOnly(CanvasId(node.Id));RefreshProps();
    if(avoidOverlap&&!projected){
      double left=shift.X+node.X*scale.ScaleX,top=shift.Y+node.Y*scale.ScaleY;
      if(left<0||top<0||left+Blueprint.NodeWidth(node)*scale.ScaleX>viewport.ActualWidth||
         top+Blueprint.NodeHeight(node)*scale.ScaleY>viewport.ActualHeight)CenterOn(node.Id);
    }
    Tell("已添加"+FaceTitle(node)+(source==null?"":"并连接")+"。");
  }

  bool NodeMenuKey(Key key,ModifierKeys modifiers){
    if(s.Doc.Kind=="character")return false;
    if(Preferences.Matches("blueprint.search",key,modifiers)){SearchNodes();return true;}
    if(key==Key.F3&&modifiers==ModifierKeys.None){SearchNodes(null,null,true);return true;}
    return false;
  }
  void SearchNodes()=>SearchNodes(null,null);
  void SearchNodes(PortTag active,Point? at,bool flat=false){
    if(s.Doc.Kind=="character"||mode!=Mode.None)return;
    if(timelineMode&&!SplitVisible)SetTimeline(false);
    CloseSearch();
    var cursor=at??(viewport.IsMouseOver?Mouse.GetPosition(world):ViewCenterWorld());
    var pos=world.TranslatePoint(cursor,centreHost);
    var choices=Choices(active).Select((x,i)=>x with{Order=i}).ToList();
    string title=active==null?"添加节点":active.IsNew?"新建接口 · 选择相连节点":"兼容的"+(active.Input?"输出":"输入")+" · "+Blueprint.PortLabel(sockets[active].Def.Type);
    var tree=MenuBranch.Build(title,choices,rules!=null);
    long revision=s.Revision;
    void Choose(NodeChoice choice){
      var anchor=cursor;
      if(active==null&&new Rect(viewport.RenderSize).Contains(Mouse.GetPosition(viewport)))anchor=Mouse.GetPosition(world);
      CloseSearch();
      if(s.Revision!=revision){Tell("画布已更新，请重新选择节点。",Dim);return;}
      AddAt(choice.Type,anchor,active,choice.Port,choice.Unit,place:active==null,groupId:choice.GroupId);
    }
    var menu=searchLayer=new NodeMenu(tree,pos,flat||active!=null,Choose,CloseSearch);
    Grid.SetColumnSpan(menu,2);Panel.SetZIndex(menu,42);centreHost.Children.Add(menu);
    menu.Query.Focus();
    Dispatcher.BeginInvoke(new Action(()=>{if(searchLayer==menu)menu.Query.Focus();}));
  }
}
