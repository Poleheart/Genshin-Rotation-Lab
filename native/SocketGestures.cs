using System.Windows.Shapes;

namespace Rotation;

sealed partial class BlueprintPane {
  bool modalMove,detach,panMoved,hideTools;
  Point panOrigin;
  Handle resizing;
  readonly List<FrameworkElement> copies=new();
  Rectangle resizeBox;
  Polyline cutter;
  readonly HashSet<string> cut=new();
  (BlueprintLink Link,PortTag In,PortTag Out)? insertion;
  bool CanvasKey(Key key,ModifierKeys mods){
    if(mods==ModifierKeys.Control&&key==Key.X){DeleteReconnect();return true;}
    if(key==Key.J&&mods is ModifierKeys.None or ModifierKeys.Shift){JoinSelection(mods==ModifierKeys.Shift);return true;}
    if(mods==ModifierKeys.Control&&key==Key.G){EncapsulateSelection();return true;}
    if(mods==(ModifierKeys.Control|ModifierKeys.Alt)&&key==Key.G){ExpandSelectedGroup();return true;}
    if(mods==(ModifierKeys.Control|ModifierKeys.Shift)&&key==Key.Z){s.Redo();return true;}
    if(mods==ModifierKeys.Shift&&key==Key.D){StartMove(Mouse.GetPosition(world),true,true);return true;}
    if(mods==ModifierKeys.Alt&&key==Key.A){selected.Clear();SelectionChanged();return true;}
    if(Preferences.Matches("blueprint.mute",key,mods)){ToggleMute();return true;}
    if(mods!=ModifierKeys.None)return false;
    var single=selected.Count==1?visibleNodes.GetValueOrDefault(selected.First()):null;
    switch(key){
      case Key.A:selected.UnionWith(visibleNodes.Keys);SelectionChanged();return true;
      case Key.X:DeleteSelection();return true;
      case Key.G:StartMove(Mouse.GetPosition(world),true);return true;
      case Key.H:Fold(selected);return true;
      case Key.T:hideTools=!hideTools;toolPanel.Visibility=hideTools?Visibility.Collapsed:Visibility.Visible;return true;
      case Key.N:inspector.Visibility=inspector.IsVisible?Visibility.Collapsed:Visibility.Visible;return true;
      case Key.Home:if(rules!=null)rules.Fit();else Fit();return true;
      case Key.Decimal:
        if(single==null)Fit();else if(s.Doc.Kind=="enemy")SeeEnemy(single.Id);else CenterOn(single.Id);
        return true;
      case Key.Tab:
        if(rules!=null){rules.Enter(single);return true;}
        if(single?.Type is "formulaGroup" or "skillGroup" or "createBuff")EditInside(single);
        else if(applyFragment!=null)applyFragment();
        else Tell("请选择公式组、执行组或创建 Buff。",Dim);
        return true;
      case Key.F2:
        if(single!=null&&!SocketInterfaces.IsPanel(single))RenameItem(single.Name,v=>single.Name=v);
        return true;
      case Key.Escape when cancelFragment!=null:cancelFragment();return true;
    }
    return false;
  }
  void SelectionChanged(){Paint();SyncTree();RefreshProps();}
  void ViewportDown(object sender,MouseButtonEventArgs e){
    if(e.ChangedButton is not (MouseButton.Middle or MouseButton.Right))return;
    if(Ancestor<NumericField>(e.OriginalSource as DependencyObject)?.Interacting==true||Ancestor<TextBox>(e.OriginalSource as DependencyObject)!=null)return;
    e.Handled=true;
    if(mode!=Mode.None){CancelDrag();return;}
    viewport.Focus();
    if(e.ChangedButton==MouseButton.Right&&s.Doc.Kind!="character"){
      var p=e.GetPosition(world);
      if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){StartCut(p);return;}
      if(AtSocket(p,e.OriginalSource as DependencyObject) is {} tag){AddSocketMenu(tag);return;}
    }
    mode=Mode.Pan;panOrigin=startWorld=e.GetPosition(viewport);panMoved=false;viewport.CaptureMouse();
  }
  void ViewportMove(object sender,MouseEventArgs e){
    if(mode!=Mode.Pan)return;
    var p=e.GetPosition(viewport);
    if((p-panOrigin).Length>=3){panMoved=true;if(rules!=null)rules.AutoFrame=false;}
    shift.X+=p.X-startWorld.X;shift.Y+=p.Y-startWorld.Y;startWorld=p;
  }
  void ViewportUp(object sender,MouseButtonEventArgs e){
    if(mode==Mode.Cut&&e.ChangedButton==MouseButton.Right){EndCut(e.GetPosition(world));e.Handled=true;return;}
    if(mode!=Mode.Pan)return;
    mode=Mode.None;viewport.ReleaseMouseCapture();PersistView();
    if(!panMoved&&e.ChangedButton==MouseButton.Right&&s.Doc.Kind!="character"){
      var pt=e.GetPosition(world);
      var node=TagOf<string>(world.InputHitTest(pt) as DependencyObject);
      ContextAt(node,pt);
    }
  }
  void ContextAt(string id,Point point){
    var menu=new ContextMenu{PlacementTarget=viewport,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
    void AddItem(string title,string key,Action work){
      var item=new MenuItem{Header=title,InputGestureText=key};item.Click+=(_,_)=>work();menu.Items.Add(item);
    }
    if(id!=null&&visibleNodes.TryGetValue(id,out var node)){
      if(!selected.Contains(id)){SelectOnly(id);RefreshProps();}
      if(node.Type is "formulaGroup" or "skillGroup" or "createBuff"||node.Rule?.Op=="call")
        AddItem("进入编辑","Tab",()=>EditInside(node));
      if(!SocketInterfaces.IsPanel(node))AddItem("重命名","F2",()=>RenameItem(node.Name,x=>node.Name=x));
      if(visibleNodes.Values.Any(n=>selected.Contains(n.Id)&&NodeMute.Can(n)))
        AddItem(visibleNodes.Values.Any(n=>selected.Contains(n.Id)&&NodeMute.Can(n)&&!n.Muted)?"禁用节点":"启用节点",Preferences.Shortcut("blueprint.mute"),ToggleMute);
      AddItem(node.Collapsed?"展开":"折叠","H",()=>Fold(selected));
      AddItem("查询此项","F1",()=>ShowGuideAt(node));
      AddItem("定位执行记录","Shift F9",()=>TraceSelection("定位",id));
      AddItem("切换节点断点","F9",()=>TraceSelection("断点",id));
      AddItem("移动","G",()=>StartMove(Mouse.GetPosition(world),true));
      AddItem("复制并移动","Shift + D",()=>StartMove(Mouse.GetPosition(world),true,true));
      if(node.Type is "formulaGroup" or "skillGroup"||node.Rule?.Op=="call")AddItem("解组","Ctrl + Alt + G",ExpandSelectedGroup);
      else AddItem("创建节点组","Ctrl + G",EncapsulateSelection);
      if(selected.Count>=2)AddItem("按位置连接","J",()=>JoinSelection(false));
      if(!SocketInterfaces.IsPanel(node)&&!BuffClosure.Boundary(node.Type)){
        AddItem("删除并接回","Ctrl + X",DeleteReconnect);
        AddItem("删除","X",DeleteSelection);
      }
    }else {
      AddItem("添加节点",Preferences.Shortcut("blueprint.search").Replace("+"," + "),()=>SearchNodes(null,point));
      AddItem("选中全部","A",()=>{selected.UnionWith(visibleNodes.Keys);SelectionChanged();});
      AddItem("适应画布","Home",Fit);
      if(applyFragment!=null)AddItem("应用并返回","Tab",applyFragment);
    }
    menu.IsOpen=true;
  }
  void WorldDown(object sender,MouseButtonEventArgs e){
    if(e.ChangedButton!=MouseButton.Left||s.Doc.Kind=="character")return;
    var p=e.GetPosition(world);
    if(modalMove){EndMove(p);e.Handled=true;return;}
    if(mode!=Mode.None)return;
    var source=e.OriginalSource as DependencyObject;
    if(source==null||Ancestor<TextBox>(source)!=null||Ancestor<NumericField>(source)!=null)return;
    viewport.Focus();
    e.Handled=true;
    if(AtSocket(p,source) is {} tag){
      BeginLink(tag,p,Keyboard.Modifiers.HasFlag(ModifierKeys.Control),Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
      return;
    }
    if(TagOf<Handle>(source) is {} grip){
      if(grip.Kind=="fold")Fold([grip.Id]);else BeginSize(grip,p);
      return;
    }
    var id=TagOf<string>(source);
    if(id!=null&&visibleNodes.TryGetValue(id,out var node)){
      Select(id);
      if(e.ClickCount==2&&(node.Type is "createBuff" or "formulaGroup" or "skillGroup"||node.Rule?.Op=="call")){EditInside(node);return;}
      if(selected.Contains(id))StartMove(p,false);
      return;
    }
    if((Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Shift))==0){selected.Clear();SelectionChanged();}
    startWorld=p;mode=Mode.Band;band.Visibility=Visibility.Visible;UpdateBand(p);world.CaptureMouse();
  }
  void WorldMove(object sender,MouseEventArgs e){
    // Capture can synchronously send a synthetic move. A drag requires its
    // button, except for modal keyboard placement (G / Shift+D).
    if(!modalMove&&(mode==Mode.Cut?e.RightButton:e.LeftButton)!=MouseButtonState.Pressed)return;
    var p=e.GetPosition(world);
    switch(mode){
      case Mode.Link:LinkPreview(p);break;
      case Mode.Move:case Mode.Duplicate:MoveTo(p);break;
      case Mode.Resize:PreviewSize(p);break;
      case Mode.Cut:TraceCut(p);break;
      case Mode.Band:UpdateBand(p);break;
    }
  }
  void WorldUp(object sender,MouseButtonEventArgs e){
    if(mode==Mode.None||modalMove)return;
    var p=e.GetPosition(world);
    switch(mode){
      case Mode.Move:case Mode.Duplicate:EndMove(p);break;
      case Mode.Resize:EndSize(p);break;
      case Mode.Band:
        mode=Mode.None;world.ReleaseMouseCapture();band.Visibility=Visibility.Collapsed;
        var region=new Rect(startWorld,p);
        foreach(var n in visibleNodes.Values)
          if(region.IntersectsWith(new Rect(n.X,n.Y,Blueprint.NodeWidth(n)+4,Blueprint.NodeHeight(n))))selected.Add(n.Id);
        SelectionChanged();break;
      case Mode.Link:FinishLink(p,Keyboard.Modifiers.HasFlag(ModifierKeys.Alt));break;
    }
  }
  void CancelDrag(bool render=true){
    if(mode==Mode.None)return;
    if(mode==Mode.Link)ClearLink();
    mode=Mode.None;modalMove=false;
    placing=null;origins.Clear();copies.Clear();insertion=null;cut.Clear();
    resizing=null;cutter=null;resizeBox=null;
    if(world.IsMouseCaptured)world.ReleaseMouseCapture();
    if(viewport.IsMouseCaptured)viewport.ReleaseMouseCapture();
    if(render)Render();
  }
  void UpdateBand(Point p){
    Canvas.SetLeft(band,Math.Min(startWorld.X,p.X));Canvas.SetTop(band,Math.Min(startWorld.Y,p.Y));
    band.Width=Math.Abs(p.X-startWorld.X);band.Height=Math.Abs(p.Y-startWorld.Y);
  }

  void StartMove(Point p,bool modal,bool duplicate=false){
    origins=(placing==null?selected.AsEnumerable():[placing.Id]).Where(id=>visibleNodes.ContainsKey(id)&&(!duplicate||
      !SocketInterfaces.IsPanel(visibleNodes[id])&&!BuffClosure.Boundary(visibleNodes[id].Type)&&visibleNodes[id].Type!="buff"))
      .ToDictionary(id=>id,id=>new Point(visibleNodes[id].X,visibleNodes[id].Y));
    if(origins.Count==0){Tell("先选择可移动的节点。",Dim);return;}
    startWorld=p;modalMove=modal;
    mode=duplicate?Mode.Duplicate:Mode.Move;
    detach=!modal&&Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
    if(duplicate)foreach(var (id,pos) in origins){
      var source=nodeBox[id];
      var preview=new Rectangle{Width=source.ActualWidth,Height=source.ActualHeight,Fill=new VisualBrush(source),
        Stroke=B(Green),StrokeThickness=1.5,IsHitTestVisible=false,Opacity=.85};
      Canvas.SetLeft(preview,pos.X);Canvas.SetTop(preview,pos.Y);Panel.SetZIndex(preview,5);
      copies.Add(preview);world.Children.Add(preview);
    }
    world.CaptureMouse();
    if(modal)Tell((duplicate?"复制节点":"移动节点")+"  ·  左键或 Enter 确认  ·  右键或 Esc 取消",Dim);
  }
  Vector Delta(Point p){
    var delta=new Vector(Math.Round(p.X-startWorld.X),Math.Round(p.Y-startWorld.Y));
    if(!Preferences.Current.Flag("canvas.snap")||origins.Count==0||mode is not (Mode.Move or Mode.Duplicate)||delta.Length==0)return delta;
    int step=Preferences.Current.Number("canvas.spacing");
    double phase=Preferences.Current.Text("canvas.grid")=="点阵"?step/2d:0;
    double Snap(double v)=>Math.Round((v-phase)/step)*step+phase;
    var first=origins.Values.First();var target=first+delta;
    return new Vector(Snap(target.X)-first.X,Snap(target.Y)-first.Y);
  }
  void MoveTo(Point p){
    int i=0;var delta=Delta(p);
    foreach(var (id,origin) in origins){
      FrameworkElement box=mode==Mode.Duplicate?copies[i++]:nodeBox[id];
      var next=origin+delta;Canvas.SetLeft(box,next.X);Canvas.SetTop(box,next.Y);
    }
    if(mode==Mode.Duplicate)return;
    DrawLinks();
    insertion=null;
    if(placing==null&&delta.Length<4||origins.Count!=1||detach||Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
    var only=visibleNodes[origins.Keys.First()];
    if(SocketInterfaces.IsPanel(only)||BuffClosure.Boundary(only.Type)||s.Doc.Links.Any(l=>l.From.Node==only.Id||l.To.Node==only.Id))return;
    var region=new Rect(NodeX(only),NodeY(only),Blueprint.NodeWidth(only),Blueprint.NodeHeight(only));
    var (ins,outs)=Blueprint.Ports(only);
    foreach(var l in s.Doc.Links){
      if(!wirePaths.TryGetValue(l.Id,out var line)||!line.Data.Bounds.IntersectsWith(region))continue;
      var src=SourceOf(l);var dst=DestOf(l);
      var input=ins.FirstOrDefault(def=>CanConnect(src,new(only.Id,def.Id,true),out _));
      var output=outs.FirstOrDefault(def=>CanConnect(new(only.Id,def.Id,false),dst,out _));
      if(input==null||output==null||input.Type==PortType.StackRef||output.Type==PortType.StackRef||
        (input.Type==PortType.Exec)!=(output.Type==PortType.Exec))continue;
      if(!Segments(line.Data).Any(x=>region.Contains(x.a)||region.Contains(x.b)||
        LineHits(region,x.a,x.b)))continue;
      insertion=(l,new(only.Id,input.Id,true),new(only.Id,output.Id,false));
      line.Stroke=B(Green);line.StrokeThickness=3.6;
      Tell("松开插入连线  ·  按住 Alt 跳过",Green);return;
    }
  }
  void EndMove(Point p){
    if(mode is not (Mode.Move or Mode.Duplicate))return;
    MoveTo(p);
    bool duplicate=mode==Mode.Duplicate;
    var vector=Delta(p);var moved=origins;
    var insert=insertion;
    origins=new();insertion=null;modalMove=false;mode=Mode.None;world.ReleaseMouseCapture();
    foreach(var copy in copies)world.Children.Remove(copy);
    copies.Clear();
    if(duplicate){
      List<string> ids=[];
      s.Edit(()=>ids=rules!=null?rules.Paste(vector.X,vector.Y,moved.Keys):BlueprintOps.Duplicate(s.Doc,moved.Keys,vector.X,vector.Y));
      selected.Clear();selected.UnionWith(ids.Select(CanvasId));SelectionChanged();
      Tell("已复制 "+ids.Count+" 个节点。");return;
    }
    var fresh=placing;placing=null;
    if(vector.Length==0&&fresh==null){UpdateStatus();return;}
    s.Edit(()=>{
      if(fresh!=null){
        ObjectGroups.Install(s.Doc,fresh);
        s.Doc.Nodes.Add(fresh);selected.Clear();selected.Add(fresh.Id);
      }
      foreach(var (id,origin) in moved){
        var n=visibleNodes[id];ChangeLayout(n,origin+vector,n.Width,n.Collapsed);
      }
      if(insert is {} pair){
        SpaceForInsert(pair.Link,visibleNodes[pair.In.NodeId]);
        s.Doc.Links.Remove(pair.Link);
        Attach(s.Doc,SourceOf(pair.Link),pair.In,sockets[SourceOf(pair.Link)].Def.Type);
        Attach(s.Doc,pair.Out,DestOf(pair.Link),sockets[pair.Out].Def.Type);
      }
      if(detach)s.Doc.Links.RemoveAll(l=>moved.ContainsKey(CanvasId(l.From.Node))!=moved.ContainsKey(CanvasId(l.To.Node)));
    },layoutOnly:fresh==null&&insert==null&&!detach);
    if(insert!=null)Tell("已插入节点。");
  }

  void BeginSize(Handle grip,Point p){
    resizing=grip;mode=Mode.Resize;startWorld=p;
    resizeBox=new Rectangle{Stroke=B(Blue),Fill=B("#1D75A8D2"),StrokeThickness=1.4,IsHitTestVisible=false};
    Panel.SetZIndex(resizeBox,6);world.Children.Add(resizeBox);PreviewSize(p);world.CaptureMouse();
  }
  void PreviewSize(Point p){
    var n=visibleNodes[resizing.Id];bool left=resizing.Kind=="left";
    double before=Blueprint.NodeWidth(n);
    double size=Math.Clamp(before+(left?-1:1)*Delta(p).X,160,680);
    Canvas.SetLeft(resizeBox,n.X+(left?before-size:0));Canvas.SetTop(resizeBox,n.Y);
    resizeBox.Width=size+Blueprint.BorderW*2;resizeBox.Height=Blueprint.NodeHeight(n);
    Tell($"宽度  {size:0}  ·  Esc 取消",Dim);
  }
  void EndSize(Point p){
    PreviewSize(p);
    var n=visibleNodes[resizing.Id];double x=Canvas.GetLeft(resizeBox),width=resizeBox.Width-Blueprint.BorderW*2;
    world.Children.Remove(resizeBox);resizeBox=null;resizing=null;mode=Mode.None;world.ReleaseMouseCapture();
    if(width!=Blueprint.NodeWidth(n))s.Edit(()=>ChangeLayout(n,new(x,n.Y),width,n.Collapsed),layoutOnly:true);
    else UpdateStatus();
  }
  static IEnumerable<(Point a,Point b)> Segments(Geometry path){
    // WPF omits unfilled, open Beziers when flattening a fill. Trace the
    // painted stroke so no fictitious straight closing line can be cut.
    var stroke=path.GetWidenedPathGeometry(new Pen(Brushes.Black,1.8*PreferenceTheme.WireScale),.25,ToleranceType.Absolute);
    foreach(var figure in stroke.GetFlattenedPathGeometry(.3,ToleranceType.Absolute).Figures){
      var prev=figure.StartPoint;
      foreach(var segment in figure.Segments){
        if(segment is LineSegment line){yield return(prev,line.Point);prev=line.Point;}
        if(segment is PolyLineSegment poly)foreach(var point in poly.Points){yield return(prev,point);prev=point;}
      }
    }
  }
  static bool Crosses(Point a,Point b,Point c,Point d){
    if(!new Rect(a,b).IntersectsWith(new Rect(c,d)))return false;
    return Vector.CrossProduct(b-a,c-a)*Vector.CrossProduct(b-a,d-a)<=0&&
      Vector.CrossProduct(d-c,a-c)*Vector.CrossProduct(d-c,b-c)<=0;
  }
  static bool LineHits(Rect r,Point a,Point b)=>Crosses(a,b,r.TopLeft,r.TopRight)||Crosses(a,b,r.TopRight,r.BottomRight)||
    Crosses(a,b,r.BottomRight,r.BottomLeft)||Crosses(a,b,r.BottomLeft,r.TopLeft);
  void StartCut(Point p){
    mode=Mode.Cut;cut.Clear();
    cutter=new Polyline{IsHitTestVisible=false,Stroke=B("#F69576"),StrokeThickness=2,StrokeDashArray=new(){4,3}};
    cutter.Points.Add(p);Panel.SetZIndex(cutter,7);world.Children.Add(cutter);world.CaptureMouse();
    Tell("划过连线将其断开  ·  Esc 取消",Dim);
  }
  void TraceCut(Point p){
    var previous=cutter.Points[^1];if((p-previous).Length<1)return;
    cutter.Points.Add(p);
    foreach(var (id,path) in wirePaths){
      if(cut.Contains(id)||!path.Data.Bounds.IntersectsWith(new Rect(previous,p)))continue;
      if(Segments(path.Data).Any(x=>Crosses(x.a,x.b,previous,p))){
        cut.Add(id);path.Stroke=B("#FF806F");path.StrokeThickness=3;
      }
    }
    Tell("将断开 "+cut.Count+" 条连线，松开右键确认。",Dim);
  }
  void EndCut(Point p){
    TraceCut(p);world.Children.Remove(cutter);cutter=null;mode=Mode.None;world.ReleaseMouseCapture();
    if(cut.Count>0){s.Edit(()=>s.Doc.Links.RemoveAll(l=>cut.Contains(l.Id)));Tell("已断开 "+cut.Count+" 条连线。");}
    else UpdateStatus();
    cut.Clear();
  }
}

sealed partial class BlueprintPane {
  // Move only the downstream column of a left-to-right link. Leave
  // right-to-left loops and deliberately stacked graphs alone.
  void SpaceForInsert(BlueprintLink link,BlueprintNode inserted){
    var a=sockets[SourceOf(link)].Host;var b=sockets[DestOf(link)].Host;
    double left=a.X+Blueprint.NodeWidth(a)+2*Blueprint.BorderW;
    if(b.X<=left)return;
    const double gap=32;
    double begin=Math.Max(left+gap,inserted.X);
    ChangeLayout(inserted,new(begin,inserted.Y),inserted.Width,inserted.Collapsed);
    double dx=begin+Blueprint.NodeWidth(inserted)+2*Blueprint.BorderW+gap-b.X;
    if(dx<=0)return;
    double threshold=b.X;
    foreach(var n in visibleNodes.Values.Where(n=>n!=inserted&&n.X>=threshold))
      ChangeLayout(n,new(n.X+dx,n.Y),n.Width,n.Collapsed);
  }
  void JoinSelection(bool replace){
    var order=visibleNodes.Values.Where(n=>selected.Contains(n.Id)).OrderBy(n=>n.X).ThenBy(n=>n.Y).ToList();
    if(order.Count<2){Tell("至少选中两个要从左到右连接的节点。",Gold);return;}
    var pairs=new List<(PortTag from,PortTag to)>();
    for(int i=1;i<order.Count;i++){
      var left=order[i-1];var right=order[i];
      var match=(from a in sockets where a.Value.Host==left&&!a.Key.Input
        from b in sockets where b.Value.Host==right&&b.Key.Input
        where CanConnect(a.Key,b.Key,out _)&&(!connected.ContainsKey(b.Key)||replace)
          &&(replace||a.Value.Def.Type!=PortType.Exec||!connected.ContainsKey(a.Key))
          &&!s.Doc.Links.Any(l=>SourceOf(l)==a.Key&&DestOf(l)==b.Key)
        orderby a.Key.IsNew||b.Key.IsNew,connected.ContainsKey(b.Key),connected.ContainsKey(a.Key),
          a.Value.Def.Type!=b.Value.Def.Type,a.Value.Y,b.Value.Y
        select (src:a.Key,dst:b.Key)).FirstOrDefault();
      if(match.src!=null)pairs.Add(match);
    }
    if(pairs.Count==0){Tell("没有可连接的端口。Shift + J 可替换已有连接。",Dim);return;}
    s.Edit(()=>{
      foreach(var (a,b) in pairs){
        var type=sockets[a.IsNew?b:a].Def.Type;
        Attach(s.Doc,a.IsNew?Materialize(a,b):a,b.IsNew?Materialize(b,a):b,type);
      }
    });
    Tell("已连接 "+pairs.Count+" 对端口。");
  }

  // Only splice paths with one unambiguous compatible predecessor. Never
  // guess between two operands or silently remove an execution branch.
  void DeleteReconnect(){
    var ids=s.Doc.Nodes.Where(x=>selected.Contains(x.Id)&&!BuffClosure.Boundary(x.Type)).Select(x=>x.Id).ToHashSet();
    if(ids.Count==0){Tell("请选中要移除的中间节点。",Dim);return;}
    var pairs=new List<(PortTag from,PortTag to)>();
    foreach(var edge in s.Doc.Links.Where(l=>ids.Contains(l.From.Node)&&!ids.Contains(l.To.Node))){
      var dst=DestOf(edge);var from=SourceOf(edge);
      var seen=new HashSet<string>();
      while(ids.Contains(from.NodeId)){
        var input=s.Doc.Links.Where(l=>l.To.Node==from.NodeId).Select(SourceOf)
          .Where(src=>CanConnect(src,dst,out _)).Distinct().ToList();
        if(input.Count!=1||!seen.Add(from.NodeId)){
          Tell("没有唯一可接回的上游端口，已保留原图。按 X 可直接删除。",Gold);return;
        }
        from=input[0];
      }
      if(sockets[from].Def.Type==PortType.Exec&&pairs.Any(p=>p.from==from&&p.to!=dst)){
        Tell("无法将多个执行分支合并为一条线，已保留原图。",Gold);return;
      }
      pairs.Add((from,dst));
    }
    selected.Clear();
    s.Edit(()=>{
      StackBindings.Delete(s.Doc,ids);
      foreach(var (a,b) in pairs.Distinct())Attach(s.Doc,a,b,sockets[a].Def.Type);
    });
    Tell("已移除 "+ids.Count+" 个节点，连接 "+pairs.Count+" 对原有端口。");
  }
}
