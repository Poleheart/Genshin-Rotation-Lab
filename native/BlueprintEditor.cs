using System.Windows.Shapes;
using ShapePath = System.Windows.Shapes.Path;
using IOPath = System.IO.Path;

namespace Rotation;

// Stage 01 node editor. The pane is a thin view over one BlueprintSession so
// every area that shows the blueprint shares the document and undo history.
sealed partial class BlueprintPane : Border {
  sealed record NodeRow(string Id, string Text);
  enum Mode { None, Move, Band, Pan, Link, Cut, Resize, Duplicate }

  readonly MainWin w;
  readonly BlueprintSession s;
  readonly Canvas world = new();
  readonly Border viewport = new();
  readonly ScaleTransform scale = new() { ScaleX = 1, ScaleY = 1 };
  readonly TranslateTransform shift = new();
  readonly ListBox tree = new(), problems = new();
  readonly StackPanel props = new();
  readonly WrapPanel interfaceTools = new();
  readonly TextBlock status = T("", Dim, 12), zoomText = T("100%", Dim, 11), problemHead = T("问题", White, 13, true);
  readonly Dictionary<string, Border> nodeBox = new();
  readonly Dictionary<string, TextBlock> nodeNames = new(), nodeReadout = new();
  readonly Dictionary<string, TextBox> nodeInputs = new();
  readonly Dictionary<string, Border> portDots = new();
  readonly HashSet<string> selected = new(), badPorts = new();
  readonly List<UIElement> linkVisuals = new();

  Rectangle band;
  ShapePath wire;
  Mode mode;
  Point startWorld, linkStart;
  PortTag linkFrom;
  Dictionary<string, Point> origins = new();
  bool attached, suppress, treeLock;
  Button openButton;

  readonly DockPanel toolPanel;
  readonly Border inspector;
  bool wantTimeline, timelineFocus;
  public BlueprintPane(MainWin owner, BlueprintSession session, bool timeline = false,WorkspaceCamera camera=null) {
    workspaceCamera=camera;
    wantTimeline=timeline;
    w = owner; s = session;
    PreviewKeyDown+=(_,e)=>{
      if(e.Key!=Key.F1||e.Handled||Keyboard.Modifiers!=ModifierKeys.None||Window.GetWindow(this)==w)return;
      e.Handled=true;if(!e.IsRepeat)w.ShowGuide(GuideAt(e.OriginalSource as DependencyObject),false,Window.GetWindow(this));
    };
    Background = B(Back); Focusable = true;
    world.Width = 7200; world.Height = 4800; world.Background = Brushes.Transparent;
    world.RenderTransform = new TransformGroup { Children = { scale, shift } };
    world.PreviewMouseLeftButtonDown += WorldDown;
    world.MouseMove += WorldMove;
    world.MouseLeftButtonUp += WorldUp;
    world.LostMouseCapture += (_, _) => CancelDrag();
    viewport.Child = world;
    viewport.ClipToBounds = true;
    viewport.Background = DottedGrid(world.RenderTransform);
    viewport.PreviewMouseLeftButtonDown += (sender,e)=>{ if(ReferenceEquals(e.OriginalSource,viewport))WorldDown(sender,e); };
    viewport.Focusable = true;
    viewport.PreviewMouseDown += ViewportDown;
    viewport.MouseMove += ViewportMove;
    viewport.MouseUp += ViewportUp;
    viewport.MouseWheel += WheelZoom;
    viewport.LostMouseCapture += (_, _) => { if (mode == Mode.Pan) mode = Mode.None; };

    tree.DisplayMemberPath = "Text";
    foreach (var list in new[] { tree, problems }) {
      list.Background = B("#222528"); list.Foreground = B(White);
      list.BorderThickness = new Thickness(0); list.Padding = new Thickness(2);
      list.HorizontalContentAlignment = list==tree?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
      ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
    }
    tree.SelectionChanged += (_, _) => {
      if (treeLock || tree.SelectedItem is not NodeRow row) return;
      timelineFocus=false; selected.Clear(); selected.Add(row.Id);
      Paint(); SyncTree(); RefreshProps(); CenterOn(row.Id);
    };
    problems.SelectionChanged += (_, _) => {
      if (problems.SelectedItem is ListBoxItem {Tag:Issue issue}) Locate(issue);
    };

    var add = Wrap(
      Btn("＋输入", () => Add("input")), Btn("＋常量", () => Add("constant")),
      Btn("＋加法", () => Add("add")), Btn("＋乘法", () => Add("multiply")),
      Btn("＋输出", () => Add("output")));
    foreach(var (label,type) in new[]{
      ("监听","listen"),("发布","publish"),("对象","objects"),("创建 Buff","createBuff"),("构造修正","constructMod"),("绑定修正","bindMod"),
      ("领域","fieldGroup"),("召唤物","summonGroup"),("周期","skillCycle"),("范围","skillRange"),("发射攻击","skillLaunch"),
      ("定时","timer"),("分支","skillDecide"),("变量","skillVar"),("叠层组","stackGroup"),("加层","addStack"),("清层","resetStacks"),
      ("入口","skillEntry"),("观察","skillReadout")}){
      if(s.Fragment&&BehaviorGraph.RootOnly(type))continue;
      var quick=Btn("＋"+label,()=>Add(type),false,type=="skillEntry"?"动作专用入口。事件触发请用「监听」。":label);
      quick.Tag=type;effectsRow.Children.Add(quick);
    }
    foreach(var row in new[]{add,effectsRow})
      foreach(UIElement child in row.Children)((Button)child).Padding=M(5,3);
    PreferenceTheme.BindNodeKeys(effectsRow,ToolTipProperty,"角色与装备共用行为节点。按 {search} 打开完整菜单。");

    var left = toolPanel = new DockPanel { Width = 216, LastChildFill = true, Background = B(PanelBg) };
    nodeTools.Children.Add(Docked(T("对象树", White, 13, true),right:GraphTool("查找",FindExisting,"查找已有节点　Ctrl + F")));
    var nodeSearch=Btn("添加节点",SearchNodes,false,"悬停展开分类，直接输入搜索。F3 打开列表");
    nodeTools.Children.Add(PreferenceTheme.BindNodeKeys(nodeSearch,ContentControl.ContentProperty,"添加节点　{search}"));
    if(s.Doc.Kind=="closure"){
      add.Children.Clear();
      foreach(var t in new[]{"capture","constant","add","subtract","multiply","divide","select","clamp","curve"})
        add.Children.Add(Btn("＋"+Blueprint.Title(t),()=>Add(t)));
    }
    if(s.Doc.Kind=="enemy"){
      add.Children.Clear();
      foreach(var t in EnemyGraph.Quick)add.Children.Add(Btn("＋"+Blueprint.Title(t),()=>Add(t),false,EnemyGraph.Parts.GetValueOrDefault(t)?.Help));
    }
    if(s.Fragment&&s.Doc.Kind=="formula")add.Children.Clear();
    if(s.Fragment&&s.Doc.Kind=="formula"){
      foreach(var op in new[]{"constant","add","multiply","subtract","divide","select","clamp"})
        add.Children.Add(Btn("＋"+Blueprint.Title(op),()=>Add(op)));
    }
    GraphToolShelf(add);
    nodeTools.Children.Add(tree);
    left.Children.Add(Pin(nodeTools, Dock.Top));
    left.Children.Add(Pin(charTools, Dock.Top));
    left.Children.Add(Pin(problemHead, Dock.Top));
    left.Children.Add(problems);

    var hint=PreferenceTheme.BindNodeKeys(T("",Dim,11),TextBlock.TextProperty,"拖至 ＋ 新建接口   ·   {mute} 禁用   ·   Tab 进出组   ·   Ctrl + 右键划断连线");
    var right = inspector = new Border { Width = 258, Background = B(PanelBg), Child = Scroll(props) };
    UIElement toolbar;
    if(workspaceCamera!=null&&!s.Embedded&&!s.Fragment)toolbar=GraphCommandBar();
    else toolbar=UtilityGraphTools(hint);
    BuildTimeline();
    viewport.PreviewMouseDown += (_,_) => { if (SplitVisible) timelineFocus=false; };
    tlRoot.PreviewMouseDown += (_,_) => { if (SplitVisible && !timelineFocus) { timelineFocus=true; TimelineProps(); } };
    var centre = new Grid();
    centre.Children.Add(viewport);
    centre.Children.Add(tlRoot);
    centreHost = centre;
    if(rules!=null)Child=centre;
    else {
    editorStack.Children.Add(WorkspaceGraphBody(Docked(centre, top: Block(WorkspaceGraphBar(toolbar), PanelBg, 2),
      bottom: Block(Docked(status, right: hint), Bar, 1), left: left, right: right)));
    Child=editorStack;
    }

    Loaded += (_, _) => {
      if (!attached) { s.Changed += OnChanged; attached = true; }
      Render();
      if(RestoreWorkspaceCamera())return;
      ResetView();
      if (s.Doc.Zoom == 1 && s.Doc.PanX == 0 && s.Doc.PanY == 0) Fit();
    };
    Unloaded += (_, _) => { if(searchLayer!=null){centreHost.Children.Remove(searchLayer);searchLayer=null;} if(mode!=Mode.None)CancelDrag(false); RememberTimeline(); if (attached) { s.Changed -= OnChanged; attached = false; } PersistView(); };
    Render();
    ResetView();
  }

  public BlueprintSession Session => s;
  public IReadOnlyList<string> SelectedIds => selected.ToArray();
  public int NodeCount => s.Doc.Nodes.Count;
  public int LinkCount => s.Doc.Links.Count;
  public double ZoomFactor => scale.ScaleX;
  public string StatusText => status.Text;
  public int ProblemCount => problems.Items.Count;
  public bool ShowProblem(int index) {
    if (index < 0 || index >= problems.Items.Count) return false;
    problems.SelectedIndex = index;
    return true;
  }

  void OnChanged(bool structural) {
    if (!IsLoaded) return;
    if(searchLayer!=null)CloseSearch();
    if(placing!=null)structural=true;
    if(mode!=Mode.None)CancelDrag(false);
    if (structural) Render(); else Paint();
  }
  static UIElement Pin(UIElement element, Dock side) { DockPanel.SetDock(element, side); return element; }
  static string PortKey(string node, string port) => node + "\u0001" + port;

  // ---------- rendering ----------

  UIElement UtilityGraphTools(TextBlock hint){
    openButton = Btn("打开 ▾", () => OpenMenu(openButton), false, "打开已保存的蓝图或从文件载入");
    Button templateButton = null;
    var toolbar = Wrap(
      Btn("新建", NewDoc, false, "新建通用行为蓝图，当前图已自动保存"),
      Btn("新建技能", NewSkill, false, "新建行为蓝图并预选角色动作，支持编辑时间轴"),
      openButton,
      Btn("保存",SaveGraph),
      Btn("另存为", SaveAs),
      templateButton = Btn("模板 ▾", () => TemplateMenu(templateButton), false, "载入公式、武器、套装或角色技能模板"),
      Btn("校验", Validate),
      Btn("节点", () => SetTimeline(false), false, "回到节点图"),
      Btn("时间轴", () => SetTimeline(true), false, "编辑技能时间轴"),
      Btn("并排", ShowSplit, false, "节点图与时间轴并排编辑"),
      Btn("计算", Calculate),
      Btn("↶", GraphUndo, false, "撤销   Ctrl + Z"),
      Btn("↷", GraphRedo, false, "重做   Ctrl + Y"),
      Btn("−", () => SetZoom(scale.ScaleX / 1.2), false, "缩小"),
      zoomText,
      Btn("＋", () => SetZoom(scale.ScaleX * 1.2), false, "放大"),
      Btn("适应", Fit, false, "缩放到全部节点"),Btn("编译来源",ShowSources));

    if(s.Embedded){
      foreach(var button in toolbar.Children.OfType<Button>().Where(b=>b.Content as string is "新建" or "新建技能" or "保存" or "另存为" or "模板 ▾" or "打开 ▾").ToArray())
        toolbar.Children.Remove(button);
    }
    if(s.Doc.Kind=="enemy"){
      foreach(var btn in toolbar.Children.OfType<Button>().Where(b=>b.Content as string is "节点" or "时间轴" or "并排" or "计算").ToArray())
        toolbar.Children.Remove(btn);
      toolbar.Children.Insert(0,EnemyFinder());
      PreferenceTheme.BindNodeKeys(hint,TextBlock.TextProperty,"{search} 添加节点    ·    {mute} 禁用    ·    Ctrl + G 公式组    ·    Ctrl + 右键划断");
    }
    if (s.Fragment) {
      toolbar.Children.Clear();
      toolbar.Children.Add(T(s.Doc.Kind=="closure"?"创建 Buff  /  数值闭包":s.Doc.Kind=="formula"?"公式组  /  "+s.Doc.Name:"执行组  /  "+s.Doc.Name, Blue, 14, true));
      toolbar.Children.Add(Btn("撤销",()=>s.Undo()));
      toolbar.Children.Add(Btn("重做",()=>s.Redo()));
      toolbar.Children.Add(Btn("适应",Fit));
    }
    return toolbar;
  }

  void Render() {
    if (suppress) return;
    if(workspaceTimelineCover!=null)workspaceTimelineCover.Visibility=s.Doc.Kind=="skill"?Visibility.Collapsed:Visibility.Visible;
    suppress = true;
    try {
      world.Children.Clear();
      linkVisuals.Clear(); nodeBox.Clear(); nodeNames.Clear(); nodeReadout.Clear();
      nodeInputs.Clear(); inlineFields.Clear(); outputFields.Clear(); portDots.Clear(); badPorts.Clear();
      foreach (var issue in s.Issues)
        if (issue.Level==IssueLevel.Error && issue.PortId!=null) foreach(var id in issue.Locations)badPorts.Add(PortKey(id,issue.PortId));
      MakeCanvas();
      bool charge = s.Doc.Kind == "character";
      bool skillDoc = s.Doc.Kind == "skill";
      if(rules==null)SyncTimelineDocument(skillDoc);
      else tlRoot.Visibility=Visibility.Collapsed;
      nodeTools.Visibility = charge || (timelineMode && !SplitVisible) ? Visibility.Collapsed : Visibility.Visible;
      charTools.Visibility = charge ? Visibility.Visible : Visibility.Collapsed;
      effectsRow.Visibility = s.Doc.Kind is "enemy" or "closure" || s.Fragment&&s.Doc.Kind=="formula" ? Visibility.Collapsed : Visibility.Visible;
      interfaceTools.Children.Clear();
      if(BehaviorGraph.Supports(s.Doc.Kind)){
        interfaceTools.Children.Add(Btn("组输入",()=>ShowInterface(true),false,"将公开输入集中到一个节点"));
        interfaceTools.Children.Add(Btn("组输出",()=>ShowInterface(false)));
      }
      if(s.Doc.Kind!="character"){
        interfaceTools.Children.Add(Btn("成组",EncapsulateSelection,false,"Ctrl + G"));
        interfaceTools.Children.Add(Btn("解组",ExpandSelectedGroup,false,"Ctrl + Alt + G"));
      }
      if (charge) DrawAbility();
      if (timelineMode) RenderTimeline();
      refreshGraphTools?.Invoke();
      band = new Rectangle {
        Stroke = B(Blue), StrokeThickness = 1, Fill = B("#3383B9FA"),
        Visibility = Visibility.Collapsed, IsHitTestVisible = false
      };
      Panel.SetZIndex(band, 8); world.Children.Add(band);
      wire = new ShapePath {
        Stroke = B(Blue), StrokeThickness = 1.8*PreferenceTheme.WireScale, StrokeDashArray = new DoubleCollection { 3, 2 },
        Visibility = Visibility.Collapsed, IsHitTestVisible = false
      };
      Panel.SetZIndex(wire, 7); world.Children.Add(wire);
      DrawLinks();
      if(rules==null){RefreshTree(); RefreshProps(); RefreshProblems(); UpdateStatus();}
    } finally { suppress = false; }
    UpdateZoomText();
  }

  // Light repaint for value and selection changes; the canvas keeps its visuals.
  void Paint() {
    if (timelineMode) RenderTimeline();
    if(rules==null&&!ReferenceEquals(lastIssues,s.Issues))RefreshProblems();
    if (s.Doc.Kind == "character") DrawAbility();
    badPorts.Clear();
    foreach (var issue in s.Issues)
      if (issue.Level==IssueLevel.Error && issue.PortId!=null) foreach(var id in issue.Locations)badPorts.Add(PortKey(id,issue.PortId));
    foreach (var (key, dot) in portDots) RingDot(key, dot);
    foreach(var (field,get) in inlineFields)if(!field.Editing&&!field.IsMouseCaptured)field.Text=Blueprint.Fmt(get());
    foreach(var (field,get) in outputFields)field.ToolTip=field.Text=get();
    foreach (var node in visibleNodes.Values) {
      if (nodeBox.TryGetValue(node.Id, out var box)) box.BorderBrush = B(NodeOutline(node));
      if (nodeNames.TryGetValue(node.Id, out var name)) name.Text = node.Name==FaceTitle(node)||node.Name==Blueprint.Title(node.Type)?"":node.Name;
      if (nodeReadout.TryGetValue(node.Id, out var read)){
        read.Text=rules?.Value(node)??Readout(node);
        if(rules!=null){read.Foreground=B(RuleInk(node));read.ToolTip=read.Text;}
      }
      if (nodeInputs.TryGetValue(node.Id, out var input) && !input.IsKeyboardFocusWithin)
        input.Text = node.Unit == "text" ? node.Text : Blueprint.Fmt(node.Value);
    }
    DrawLinks();
    UpdateStatus();
  }

  UIElement Center(BlueprintNode node, int row) {
    if(SocketInterfaces.IsPanel(node))return InterfaceField(node,row);
    if(MenuCatalog.IsNode(node.Type)&&row==0)return MenuOnCanvas(node,row);
    if(node.Type=="skillParam"&&row==0){
      if(MenuCatalog.Find(node.MenuId) is {} spec)return MenuPicker(node,spec,node.Value,i=>node.Value=i,true,115);
      return InlineNumber(node,node,()=>node.Value,value=>node.Value=Math.Clamp(Math.Round(value),-100000000,100000000),105);
    }
    var (ins, _) = Blueprint.Ports(node);
    if ((node.Type is "input" or "constant"||node.Rule?.Op=="const") && row == 0) {
      double width=Math.Clamp(Blueprint.NodeWidth(node)-85,65,124);
      if(MenuCatalog.Find(node.MenuId) is {} spec)return MenuPicker(node,spec,node.Value,i=>node.Value=i,true,width);
      if(node.Unit!="text")return InlineNumber(node,node,()=>node.Value,value=>node.Value=value,width);
      var box = Box(node.Text, width);
      box.FontSize = 12; box.MinHeight = 21; box.Padding = M(3, 0); box.Margin = M(2, 0);
      box.VerticalContentAlignment = VerticalAlignment.Center;
      box.ToolTip = "点击输入文本。";
      box.PreviewMouseLeftButtonDown += (_, e) => { SelectOnly(node.Id); box.Focus(); e.Handled = true; };
      box.LostKeyboardFocus += (_, _) => CommitValue(node, box);
      box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { CommitValue(node, box); e.Handled = true; } };
      nodeInputs[node.Id] = box;
      return box;
    }
    if((node.Type is "formulaGroup" or "skillGroup"||node.Rule?.Op=="call")&&row<ins.Length&&Blueprint.NodeWidth(node)>=198){
      string port=ins[row].Id;
      if(port.StartsWith("arg.")&&!connected.ContainsKey(new(node.Id,port,true))){
        var args=node.Type=="formulaGroup"?FormulaOps.Parameters(node):node.Arguments;
        var arg=args.FirstOrDefault(p=>p.Id==port[4..]);
        if(arg!=null&&MenuCatalog.Find(arg.MenuId) is {} spec)
          return MenuPicker(node,spec,node.Overrides.GetValueOrDefault(arg.Id,arg.Value),i=>node.Overrides[arg.Id]=i,true,Math.Clamp(Blueprint.NodeWidth(node)-178,62,105));
        if(arg!=null)return InlineNumber(node,arg,()=>node.Overrides.GetValueOrDefault(arg.Id,arg.Value),
          value=>node.Overrides[arg.Id]=value,Math.Clamp(Blueprint.NodeWidth(node)-178,62,105));
      }
    }
    if(row<ins.Length&&ParamAt(node,ins[row]) is {} control)return control;
    if (node.Type == "output" && row == Array.FindIndex(ins, p => p.Id == "value")) {
      var read = T(Readout(node), Gold, 13, true);
      read.TextAlignment = TextAlignment.Center;
      read.Margin = M(0, 0);
      nodeReadout[node.Id] = read;
      return read;
    }
    return null;
  }

  void DrawLinks() {
    foreach (var visual in linkVisuals) world.Children.Remove(visual);
    linkVisuals.Clear();wirePaths.Clear();
    DrawGroupFlow();
    var problemsByLink=s.Issues.Where(i=>!string.IsNullOrEmpty(i.LinkId))
      .GroupBy(i=>i.LinkId).ToDictionary(g=>g.Key,g=>g.Any(i=>i.Level==IssueLevel.Error)?"#FF717B":Gold);
    foreach (var link in s.Doc.Links) {
      var a = Anchor(link.From, false); var b = Anchor(link.To, true);
      if (a == null || b == null) continue;
      bool exec = Blueprint.IsExec(s.Doc, link);
      var path = new ShapePath {
        Data = Route(a.Value, b.Value, exec || link.To.Port == "run" || link.From.Port == "next"),
        Stroke = B(problemsByLink.GetValueOrDefault(link.Id)??ColorOf(sockets[new(link.From.Node,link.From.Port,false)].Def.Type)), StrokeThickness = (problemsByLink.ContainsKey(link.Id)?2.6:1.85)*PreferenceTheme.WireScale, IsHitTestVisible = false
      };
      if (exec) path.StrokeDashArray = new DoubleCollection { 4, 3 };
      Panel.SetZIndex(path, 0);
      wirePaths[link.Id]=path;linkVisuals.Add(path); world.Children.Add(path);
    }
  }

  static Geometry Route(Point a, Point b, bool exec = false) {
    double dx = Math.Max(exec ? 24 : 28, Math.Abs(b.X - a.X) * .5);
    var geometry = new StreamGeometry();
    using (var context = geometry.Open()) {
      context.BeginFigure(a, false, false);
      context.BezierTo(new Point(a.X + dx, a.Y), new Point(b.X - dx, b.Y), b, true, false);
    }
    geometry.Freeze();
    return geometry;
  }

  double NodeX(BlueprintNode n) => nodeBox.TryGetValue(n.Id, out var b) ? Canvas.GetLeft(b) : n.X;
  double NodeY(BlueprintNode n) => nodeBox.TryGetValue(n.Id, out var b) ? Canvas.GetTop(b) : n.Y;
  string Readout(BlueprintNode node) => s.Result.Lookup[node.Id] is double value ? Blueprint.Fmt(value) : "—";

  // ---------- panels ----------

  void RefreshTree() {
    var rows = visibleNodes.Values.Select(n => new NodeRow(n.Id, SocketInterfaces.IsPanel(n)?n.Name:LegacyNodes.Prefix(n)+(n.Muted?"[M] ":"")+LegacyNodes.Title(n) + " · " +
      (string.IsNullOrWhiteSpace(n.Name) ? "（未命名）" : n.Name))).ToList();
    treeLock = true;
    tree.ItemsSource = rows;
    tree.SelectedItem = rows.FirstOrDefault(r => selected.Contains(r.Id));
    treeLock = false;
  }
  void SyncTree() {
    if (tree.ItemsSource is not IEnumerable<NodeRow> rows) return;
    treeLock = true;
    tree.SelectedItem = rows.FirstOrDefault(r => selected.Count == 1 && r.Id == selected.First());
    treeLock = false;
  }

  void RefreshProps() {
    if(rules!=null){rules.PickedChanged();return;}
    if (timelineMode && (!SplitVisible || timelineFocus)) { TimelineProps(); return; }
    props.Children.Clear();
    if(InspectSelection())return;
    props.Children.Add(T("蓝图", Blue, 13, true));
    var name = Box(s.Doc.Name);
    name.FontSize = 12;
    name.GotKeyboardFocus += (_, _) => s.Begin();
    name.TextChanged += (_, _) => { s.Doc.Name = name.Text; };
    name.LostKeyboardFocus += (_, _) => s.End(false);
    props.Children.Add(Labelled("名称", name, 44));
    StrikeNotice();
    ModifierNotice();
    bool character = s.Doc.Kind == "character";
    bool skill = s.Doc.Kind == "skill";
    if(FocusedInspector){
      var info=T(("格式 v"+Blueprint.Version)+"   ·   "+s.Doc.Nodes.Count+" 节点    "+s.Doc.Links.Count+" 连线",Dim,12);
      info.ToolTip=$"对象编号 {s.Doc.Id}\n格式 v{Blueprint.Version}\n{IOPath.GetFileName(s.File)}";
      props.Children.Add(info);
    }else props.Children.Add(Para(character
      ? "角色技能 · 重击\n" + IOPath.GetFileName(s.File)
      : "对象编号 " + s.Doc.Id + "\n格式 v" + Blueprint.Version + " · " +
        s.Doc.Nodes.Count + " 节点 · " + s.Doc.Links.Count + " 连线\n" + (s.Fragment?"组内草稿":s.Embedded?"内嵌蓝图":IOPath.GetFileName(s.File))));
    if(selected.Count==1&&visibleNodes.GetValueOrDefault(selected.First()) is {} focused&&SocketInterfaces.IsPanel(focused)){
      PanelProps(focused);return;
    }
    if(!s.Fragment&&!s.Embedded&&BehaviorGraph.Supports(s.Doc.Kind)&&selected.Count==0)
      BehaviorTargets();
    if(s.Doc.Kind=="enemy"){
      props.Children.Add(T("敌人阶段",Blue,13,true));
      if(selected.Count==0){
        if(s.Compilation?.Spec is {} graph)
          props.Children.Add(Para("生命值上限  "+F(graph["hp"].D())+"    事件  "+graph["events"].AsArray().Count,Green));
        props.Children.Add(Para("从登场、跨越血线、到达指定帧或击破护盾开始连接执行线。血线按每个目标单独记录。首领退场时撤回所属增援。"));
      }
    }else if(!character&&!skill&&!s.Fragment)MigrationTools();
    if(s.Doc.Kind!="enemy"&&!s.Embedded && !s.Fragment && !character && (!skill||selected.Count==0)){
      var gear=s.Doc.Gear;
      bool registered=gear!=null && w.GearMods.Find(gear.Id)!=null;
      var section=InspectorSection("注册到装备库",registered||s.Doc.Kind is "weapon" or "set" or "modifier");
      if(registered){
        section.Children.Add(Para($"当前编辑 v{gear.Revision}  ·  "+(s.Doc.Kind=="modifier"?"节点组":s.Doc.Kind=="weapon"?"武器":"圣遗物套装")));
        section.Children.Add(Btn("更新注册 / 注册为副本",()=>w.RegisterGear(s,s.Doc.Kind),true));
      } else {
        var register=Wrap();
        string[] kinds=["weapon","set","modifier"];
        foreach(string k in kinds.OrderByDescending(k=>k==s.Doc.Kind))
          register.Children.Add(Btn(k=="weapon"?"注册武器":k=="set"?"注册套装":"注册节点组",
            ()=>w.RegisterGear(s,k),s.Doc.Kind==k));
        section.Children.Add(register);
      }
      section.Children.Add(Para(s.Doc.Kind=="modifier"?
        "用「输入」连接效果，注册后在圣遗物部位页添加并调值。保存蓝图只更新草稿。":
        "注册后可在全部方案的角色配置中选用。保存蓝图只更新草稿。"));
    }
    if (!s.Embedded && !s.Fragment && w.MemberCount > 0 && s.Doc.Kind is not ("modifier" or "enemy") && s.Doc.Gear==null) {
      var section=InspectorSection(character||skill?"当前排轴 · 临时替换重击":"仅在当前方案试用",false);
      var slots = Enumerable.Range(0, w.MemberCount).Select(i => (i + 1) + "　" + w.MemberName(i)).ToArray();
      int slot = character || skill ? Enumerable.Range(0, w.MemberCount).FirstOrDefault(i => who(i) == "sandrone") : 0;
      var pick = Pick(slots, slot, null, 154);
      section.Children.Add(Labelled("角色", pick, 44));
      if (character || skill) {
        section.Children.Add(Wrap(
          Btn("替换重击", () => Attach(pick.SelectedIndex, "character"), true, "用蓝图替换该角色的重击并重新模拟"),
          Btn("取消替换", () => w.RemoveBlueprint(who(pick.SelectedIndex), "character"), false, "移除该角色的技能蓝图")));
        section.Children.Add(Para(skill ? "这里仅临时试用重击。其他动作与天赋请用上方「挂到角色…」。" : "桑多涅与原生技能共用解算功率。修改参数后重新点「替换重击」生效。", Dim));
      } else {
        section.Children.Add(Wrap(
          Btn("作为武器", () => Attach(pick.SelectedIndex, "weapon"), true, "编译蓝图并作为该角色的武器运行模拟"),
          Btn("作为套装", () => Attach(pick.SelectedIndex, "set"), false, "编译蓝图并作为该角色的圣遗物套装运行模拟")));
        section.Children.Add(Para("临时试用使用法器模板，套装会替换五件圣遗物。已注册的装备请在角色配置中选择。", Dim));
      }
    }
    if(!s.Fragment&&s.Doc.Kind is "weapon" or "set" or "modifier")ModifierSidebar();
    if(s.Doc.Kind=="closure")props.Children.Add(Para("存储值可由外层写入。初始值只在创建时捕获，实时输入在每次查询时重算。",Green));
    if (character) {
      AbilityProps();
      return;
    }
    if (skill && !s.Fragment && selected.Count==0) {
      if(s.Doc.Nodes.Count>=30){
        var jumps=new WrapPanel();
        foreach(var n in s.Doc.Nodes.Where(n=>n.Type is "skillEntry" or "skillPowerRules" or "skillDelay" or "skillWrite")){
          jumps.Children.Add(Btn(n.Name,()=>{SetZoom(.85);SelectNode(n.Id);},false,Blueprint.Title(n.Type)));
        }
        if(jumps.Children.Count>0){
          props.Children.Add(T("快速定位",Blue,13,true));
          props.Children.Add(jumps);
        }
      }
      if(!s.Embedded)SkillSettings();
      else props.Children.Add(Para("总帧和命中帧在角色工坊的「动作参数」中设置。"));
    }
    var picked = visibleNodes.Values.Where(n => selected.Contains(n.Id)).ToList();
    if (picked.Count == 1) NodeProps(picked[0]);
    else props.Children.Add(Para(picked.Count == 0 ? "在画布中选择节点查看属性。" : $"{picked.Count} 个节点已选中，可复制或删除。"));
    props.Children.Add(Para("百分比按 ÷100 参与运算，150 表示 150%。拖线至空心 ＋ 可新增接口。拉到空白处会搜索兼容节点。", Dim));
  }

  string who(int slot) => w.MemberId(slot);

  // Skill timing settings shared by the node graph. Gains, tables and branches
  // come from the nodes, so only the frame constants live here.
  void SkillSettings() {
    var a = s.Doc.Ability ??= new CharacterAbility();
    var controls=Col();
    var group=new Expander{Header="特殊重击 · 射线参数",Foreground=B(Blue),Content=controls,
      IsExpanded=s.Doc.Nodes.Any(n=>n.Type=="skillPowerRules")};
    props.Children.Add(group);
    void Num(string label, int value, int min, int max, Action<int> set) {
      var field = new NumericField(value.ToString(), min, max, true, v => {
        if (int.TryParse(v, out var n)) s.Edit(() => set(n), false);
      }, 118);
      controls.Children.Add(Labelled(label, field, 72));
    }
    Num("首次刻", a.FirstTick, 0, 600, v => a.FirstTick = v);
    Num("过载前摇", a.OverdriveFirstTick, 1, 600, v => a.OverdriveFirstTick = v);
    Num("起手帧", a.Windup, 0, 600, v => a.Windup = v);
    Num("束间隔", a.BeamRate, 1, 600, v => a.BeamRate = v);
    Num("零命束数", a.MaxBeams, 1, 12, v => a.MaxBeams = v);
    Num("一命束数", a.MaxBeamsC1, 1, 12, v => a.MaxBeamsC1 = v);
    controls.Children.Add(Para("用于持续射线重击。普通技能的动作帧数在角色工坊的「动作参数」调整。",Dim));
  }

  // The character form. Values are power, not the 10x fixed point the IR uses.
  void AbilityProps() {
    var a = s.Doc.Ability ??= new CharacterAbility();
    props.Children.Add(T("状态机与时间轴", Blue, 13, true));
    void Num(string label, int value, int min, int max, Action<int> set) {
      var field = new NumericField(value.ToString(), min, max, true, v => {
        if (int.TryParse(v, out var n)) s.Edit(() => set(n), false);
      }, 118);
      field.Tag = label;
      props.Children.Add(Labelled(label, field, 72));
    }
    void Pow(string label, double value, double min, double max, Action<double> set) {
      var field = new NumericField(value.ToString("0.###", CultureInfo.InvariantCulture), min, max, false, v => {
        if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
          s.Edit(() => set(d), false);
      }, 118);
      field.Tag = label;
      props.Children.Add(Labelled(label, field, 72));
    }
    Num("过载前摇", a.OverdriveFirstTick, 1, 600, v => a.OverdriveFirstTick = v);
    Num("首次扫射", a.FirstTick, 0, 600, v => a.FirstTick = v);
    Num("起手帧", a.Windup, 0, 600, v => a.Windup = v);
    Num("束间隔", a.BeamRate, 1, 600, v => a.BeamRate = v);
    Num("零命束数", a.MaxBeams, 1, 12, v => a.MaxBeams = v);
    Num("一命束数", a.MaxBeamsC1, 1, 12, v => a.MaxBeamsC1 = v);
    Pow("每次升温", a.HeatGain, 0, 100, v => a.HeatGain = v);
    Pow("每束功率", a.BeamGain, 0, 100, v => a.BeamGain = v);
    Pow("前台冷却", a.CoolActive, 0, 100, v => a.CoolActive = v);
    Pow("后台冷却", a.CoolOffField, 0, 100, v => a.CoolOffField = v);
    props.Children.Add(Para("功率精确到 0.1。冷却每 30 帧结算一次。", Dim));
    props.Children.Add(T("扫射周期  ·  帧", Blue, 13, true));
    void IndexField(string label, int count, int current, Action<int> set) {
      var selector = Pick(Enumerable.Range(1, count).Select(i => i.ToString()), current, i => {
        set(i);
        Dispatcher.BeginInvoke(new Action(() => {
          if (s.Doc.Ability == a) { RefreshProps(); DrawAbility(); }
        }));
      }, 118);
      props.Children.Add(Labelled(label, selector, 72));
    }
    int interval = sweepIndex;
    IndexField("间隔序号", 24, interval, i => sweepIndex = i);
    Num("间隔帧数", a.SweepIntervals[interval], 1, 600, v => a.SweepIntervals[interval] = v);
    props.Children.Add(T("普通攻击天赋  ·  倍率 %", Blue, 13, true));
    int lv = talentIndex;
    IndexField("编辑等级", 15, lv, i => talentIndex = i);
    Pow("冷凝射线", a.BeamMult[lv] * 100, 0, 10000, v => a.BeamMult[lv] = v / 100);
    Pow("扫射", a.SweepMult[lv] * 100, 0, 10000, v => a.SweepMult[lv] = v / 100);
    props.Children.Add(Para("模拟按角色实际天赋等级取值。扫射倍率也用于功率过载。", Dim));
    props.Children.Add(Btn("恢复默认参数", () => s.Edit(() => s.Doc.Ability = new CharacterAbility())));
  }

  void NodeProps(BlueprintNode node) {
    props.Children.Add(T(LegacyNodes.Title(node) + " 节点", Blue, 13, true));
    AddEvidenceButton(node);
    if(LegacyNodes.Hint(node) is {} legacy)
      props.Children.Add(Block(Para("旧版节点 · 保留原有行为。"+legacy,Gold),"#322D26",3));
    if(NodeMute.Can(node)){
      props.Children.Add(PreferenceTheme.BindNodeKeys(Btn("",ToggleMute,false,MuteNote(node)),
        ContentControl.ContentProperty,node.Muted?"启用节点    {mute}":"禁用节点    {mute}"));
      if(node.Muted)props.Children.Add(Para("已禁用 · "+MuteNote(node),MuteColor));
    }
    var name = Box(node.Name);
    name.FontSize = 12;
    name.GotKeyboardFocus += (_, _) => s.Begin();
    name.TextChanged += (_, _) => { node.Name = name.Text; Paint(); };
    name.LostKeyboardFocus += (_, _) => { s.End(false); RefreshProps(); };
    props.Children.Add(Labelled("名称", name, 44));

    if(node.Type=="input"&&s.Doc.Kind is "skill" or "formula"){
      props.Children.Add(Check("公开为组输入",node.Exposed,v=>s.Edit(()=>node.Exposed=v)));
      if(s.Doc.Kind=="skill"&&node.Unit is not ("text" or "boolean"))
        props.Children.Add(Para("角色工坊编译后，可在「参数反演」选择已接入技能的公开数值。组内输入由调用处提供。"));
    }
    if (node.Type is "input" or "constant") {
      var units=Blueprint.Units;
      var unit = Pick(["数值", "百分比", "文本","整数","布尔","基础量","倍率"], Math.Max(0, Array.IndexOf(units, node.Unit)),
        i => Dispatcher.BeginInvoke(new Action(() => s.Edit(() => node.Unit = units[i]))));
      props.Children.Add(Labelled("单位", unit, 44));
      if(node.Type=="input" && node.Unit is "number" or "percent" && s.Doc.Kind is not ("skill" or "formula" or "enemy"))
        props.Children.Add(Check("公开到装备面板",node.Exposed,v=>s.Edit(()=>node.Exposed=v,false)));
      if (node.Unit == "text") {
        var text = Box(node.Text);
        text.FontSize = 12;
        text.LostKeyboardFocus += (_, _) => { var value = text.Text; s.Edit(() => node.Text = value, false); };
        props.Children.Add(Labelled("文本", text, 44));
      } else {
        var field = new NumericField(Blueprint.Fmt(node.Value), -1e9, 1e9, false, v => {
          if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            s.Edit(() => node.Value = value, false);
        }, 118);
        props.Children.Add(Labelled("数值", field, 44));
      }
    }
    if (node.Type == "output")
      props.Children.Add(Labelled("结果", T(Readout(node), Gold, 13, true), 44));
    if(EnemyGraph.Parts.TryGetValue(node.Type,out var enemy)){
      ParameterRows(node);
      props.Children.Add(Para(enemy.Help,Dim));
    }
    if(node.Type=="formulaGroup")FormulaProperties(node);
    if(node.Type=="divide")props.Children.Add(Para("除数为 0 时返回 0。",Gold));
    if(node.Unit=="boolean")props.Children.Add(Para("0 表示假，1 表示真。"));
    if(BuffClosure.Titles.ContainsKey(node.Type))ClosureProps(node);
    if(MenuCatalog.IsNode(node.Type))MenuProperties(node);
    EquipmentProps(node);
    if(StrikeNodes.Handles(node))StrikeProperties(node);
    else{
      SkillProps(node);
      if(ActorOps.Titles.ContainsKey(node.Type))ActorProperties(node);
    }
    if(ObjectNodes.Titles.ContainsKey(node.Type))ObjectProperties(node);
    if(ClockNodes.Titles.ContainsKey(node.Type))ClockProperties(node);
    if(SharedNodes.Titles.ContainsKey(node.Type))SharedProperties(node);

    ParameterOptions(node);
    var (ins, outs) = Blueprint.Ports(node);
    props.Children.Add(T("端口", Blue, 12, true));
    foreach (var port in ins) {
      var link = s.Doc.Links.FirstOrDefault(l => l.To.Node == node.Id && l.To.Port == port.Id);
      var row = Row(T(port.Label + " · " + Blueprint.PortLabel(port.Type), Dim, 11));
      if (link != null)
        row.Children.Add(Btn("断开", () => s.Edit(() => s.Doc.Links.Remove(link)), false, "删除这条连线"));
      else if (port.Required) row.Children.Add(T("未连接", "#E57070", 11));
      else row.Children.Add(T("可留空", Dim, 11));
      props.Children.Add(row);
    }
    foreach (var port in outs) {
      int count = s.Doc.Links.Count(l => l.From.Node == node.Id && l.From.Port == port.Id);
      props.Children.Add(T(port.Label + " · " + Blueprint.PortLabel(port.Type) + "　连接到 " + count + " 处", Dim, 11));
    }
    props.Children.Add(Wrap(
      Btn("复制", CopySelection, false, "Ctrl + C"),
      Btn("删除", DeleteSelection, false, "Delete"),
      Btn("断开全部", () => s.Edit(() => s.Doc.Links.RemoveAll(l => l.From.Node == node.Id || l.To.Node == node.Id)),
        false, "删除与该节点相连的所有连线")));
  }

  internal static string StatName(string stat) => stat switch {
    "physical_res"=>"物理抗性","movespd%"=>"移动速度加成","taken%"=>"受到伤害变化",
    "pyro_duration_reduction" or "hydro_duration_reduction" or "electro_duration_reduction" or "cryo_duration_reduction"=>
     ActorOps.AuraName(stat.Split('_')[0])+"附着时间缩短",
    "pyro_res" or "hydro_res" or "electro_res" or "cryo_res" or "dendro_res" or "geo_res" or "anemo_res"=>ActorOps.AuraName(stat[..^4])+"抗性",
    "base_atk"=>"基础攻击力","base_hp"=>"基础生命值","base_def"=>"基础防御力",
    "em" => "元素精通", "cd" => "暴击伤害", "cr" => "暴击率", "atk%" => "攻击力%", "atk" => "攻击力",
    "hp%" => "生命值%", "hp" => "生命值", "def%" => "防御力%", "def" => "防御力", "er" => "元素充能",
    "heal" => "治疗加成", "dmg%" => "伤害加成", "phys%"=>"物理伤害加成", "atkspd%"=>"攻击速度",
    "pyro%" or "hydro%" or "cryo%" or "electro%" or "anemo%" or "geo%" or "dendro%" => ActorOps.AuraName(stat[..^1])+"伤害加成", _ => stat
  };

  // Stage 02 fields. Data nodes keep their value editor above; these are the
  // equipment-specific properties the IR compiler reads.
  void EquipmentProps(BlueprintNode node) {
    void TextField(string label, string value, Action<string> set) {
      var box = Box(value);
      box.FontSize = 12;
      box.LostKeyboardFocus += (_, _) => {
        var v=box.Text;
        if(v!=value && s.Doc.Nodes.Contains(node))s.Edit(()=>set(v),true);
      };
      props.Children.Add(Labelled(label, box, s.Doc.Kind=="enemy"?70:44));
    }
    if(SceneGraph.Timer(node.Type))TextField("计时编号",node.Key,v=>node.Key=v.Trim());
    if(SceneGraph.Unit(node.Type)||node.Type=="sceneLink"){
      props.Children.Add(Para("固定编号  "+node.Key,Dim));
      if(s.Doc.Nodes.Any(n=>n!=node&&n.Key==node.Key&&(SceneGraph.Unit(n.Type)||n.Type=="sceneLink")))
       props.Children.Add(Btn("分配独立编号",()=>s.Edit(()=>node.Key=(node.Type=="sceneLink"?"r_":"u_")+Blueprint.NewNodeId())));
    }
    if(node.Type is "scenePick" or "sceneRelation"){
      bool group=node.Type=="sceneRelation";
      var choices=s.Doc.Nodes.Where(v=>group?v.Type=="sceneLink":SceneGraph.Unit(v.Type)).ToList();
      if(choices.Count==0)props.Children.Add(Para(group?"请先建立关系。":"请先声明遭遇对象。",Gold));
      else{
       var picker=Pick(choices.Select(x=>x.Name+"  ·  "+x.Key),choices.FindIndex(v=>v.Key==node.Key),i=>{
         if(i>=0&&i<choices.Count)s.Edit(()=>{node.Key=choices[i].Key;node.Name=choices[i].Name;});
       });
       props.Children.Add(Labelled(group?"关系":"对象",picker,50));
      }
    }
    if(EnemyGraph.Counter(node.Type))TextField("计数器编号",node.Key,v=>node.Key=v.Trim());
    if(EnemyGraph.Tag(node.Type))TextField("增援标签",node.Key,v=>node.Key=v.Trim());
    void IntField(string label, int value, int min, int max, Action<int> set) {
      var field = new NumericField(value.ToString(), min, max, true, v => {
        if (int.TryParse(v, out var n)) s.Edit(() => set(n), false);
      }, 118);
      props.Children.Add(Labelled(label, field, 44));
    }
    void StackRow(string label) {
      var doc=s.Doc;
      var refs=new StackBindings(doc);
      var choices=refs.Declarations.Values.OrderBy(n=>n.Key,StringComparer.Ordinal).ToList();
      var bound=refs.Targets.GetValueOrDefault(node.Id);
      var missing=refs.Missing.GetValueOrDefault(node.Id,"");
      var labels=choices.Select(n=>n.Key+" · "+n.Name+" ("+n.Id+")").Prepend(
        missing.Length>0?"失效引用 "+missing:"未绑定").ToList();
      int current=bound==null?0:choices.IndexOf(bound)+1;
      var pick=Pick(labels,current,i=>{
        if(s.Doc!=doc||!doc.Nodes.Contains(node))return;
        s.Edit(()=>StackBindings.Bind(doc,node,i==0?null:choices[i-1]));
      });
      pick.Tag="stack-target";pick.ToolTip=labels[current];
      props.Children.Add(Labelled(label,pick,44));
      if(bound==null)props.Children.Add(Para(missing.Length>0?"失效引用 "+missing+"，请选择叠层组。":"从组引用拖线到叠层组端口，或在此选择。",Gold));
      var bar=Wrap(Btn("新建并绑定",()=>s.Edit(()=>{
        var group=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="stackGroup",Key=StackBindings.FreeKey(doc),
          Name="叠层",X=node.X-300,Y=node.Y+145};
        doc.Nodes.Add(group);StackBindings.Bind(doc,node,group);
      })));
      if(bound!=null)bar.Children.Add(Btn("定位声明",()=>SelectNode(bound.Id)));
      int count=refs.Missing.Values.Count(x=>x==missing);
      if(missing.Length>0 && choices.Count==1 && count>1){
        var only=choices.Single();
        var fix=Btn($"将 {count} 处改绑到 {only.Key}",()=>s.Edit(()=>StackBindings.RebindMissing(doc,missing,only)),true,
          $"将所有引用「{missing}」的位置绑定到「{only.Name} · {only.Key}」，可撤销");
        fix.Tag="repair-stack";bar.Children.Add(fix);
      }
      props.Children.Add(bar);
      if(missing.Length>0&&count>1){
        props.Children.Add(T("同一失效引用  ·  "+count+" 处",Dim,12));
        foreach(var n in doc.Nodes.Where(n=>refs.Missing.GetValueOrDefault(n.Id)==missing))
          props.Children.Add(Btn(n.Name+" · "+n.Id,()=>SelectNode(n.Id)));
      }
    }
    switch (node.Type) {
      case "event": {
        var names=Blueprint.Events;
        string[] labels = ["元素战技", "元素爆发", "攻击", "任意反应", "绽放", "超绽放", "烈绽放", "月绽放", "治疗","装备生效","套装件数变化","卸下装备","命中敌人","造成伤害","受到外部伤害"];
        props.Children.Add(Labelled("事件", Pick(labels, Math.Max(0, Array.IndexOf(names, node.Event)),
          i => s.Edit(() => {node.Event=names[i];node.Name=labels[i];})), 44));
        if(node.Event is "equip" or "piecesChanged" or "unequip"){
          props.Children.Add(Para("仅对当前装备实例生效。重新模拟时按实际穿戴件数初始化。"));break;
        }
        if(node.Event=="reaction"){
          props.Children.Add(Check("限定反应种类",node.FilterReactions,v=>s.Edit(()=>node.FilterReactions=v)));
          if(node.FilterReactions){
            props.Children.Add(Check("允许装备面板逐项开关",node.PublicSettings,v=>s.Edit(()=>node.PublicSettings=v)));
            var flags=Wrap();
            foreach(var (tag,label) in StackOptions.Reactions)
              flags.Children.Add(Check(label,node.Allowed.Contains(tag),v=>s.Edit(()=>{
                if(v&&!node.Allowed.Contains(tag))node.Allowed.Add(tag);else if(!v)node.Allowed.Remove(tag);
              },false)));
            props.Children.Add(flags);
            props.Children.Add(Para("仅响应已勾选的反应。全部取消会停用此入口。"));
          }
        }
        string[] whos = ["self", "active", "any","sourceActive","sourceBack","background"];
        string[] whoLabels = ["装备者触发", "装备者在场", "任意角色","来源为前台","来源为后台","装备者在后台"];
        props.Children.Add(Labelled("范围", Pick(whoLabels, Math.Max(0, Array.IndexOf(whos, node.Who)),
          i => s.Edit(() => node.Who = whos[i])), 44));
        break;
      }
      case "condition": {
        string[] checks = ["stacksAtLeast", "stacksBelow", "status", "gameStatus", "active", "setCount", "tag"];
        string[] labels = ["层数至少", "层数少于", "蓝图状态", "游戏状态", "装备者在场", "套装件数至少", "攻击类型"];
        props.Children.Add(Labelled("检查", Pick(labels, Math.Max(0, Array.IndexOf(checks, node.Check)),
          i => s.Edit(()=>{
            if(StackBindings.Uses(node) && checks[i] is not ("stacksAtLeast" or "stacksBelow"))
              StackBindings.Bind(s.Doc,node,null);
            node.Check=checks[i];
          })), 44));
        if (node.Check is "stacksAtLeast" or "stacksBelow") {
          StackRow("叠层");
          ParameterRows(node);
        } else if (node.Check is "status" or "gameStatus") {
          TextField("状态键", node.Status, v => node.Status = v);
        } else if (node.Check == "setCount") {
          ParameterRows(node);
        } else if (node.Check == "tag") {
          TextField("标签", node.Tags, v => node.Tags = v);
        }
        break;
      }
      case "addStack":
      case "resetStacks":
      case "stackCount":
        StackRow("叠层");
        break;
      case "stackGroup":
        TextField("编号", node.Key, v => node.Key = v);
        var users=new StackBindings(s.Doc).Users.GetValueOrDefault(node.Id);
        props.Children.Add(T($"引用位置  ·  {users?.Count??0}",Dim,12));
        foreach(var user in users??new())props.Children.Add(Btn(user.Name+" · "+user.Id,()=>SelectNode(user.Id)));
        TextField("绑定效果", node.Status, v => node.Status = v);
        props.Children.Add(Para("可填本蓝图的限时效果键。该效果到期后层数读作 0，重施清层请连接清层节点。"));
        ParameterRows(node);
        props.Children.Add(Check("公开叠层参数到装备面板",node.PublicSettings,v=>s.Edit(()=>node.PublicSettings=v)));
        props.Children.Add(Para("每次加层分别记录持续时间和计时方式。「命中停顿延长」同时作用于该层及其触发间隔。清层不会重置间隔。"));
        props.Children.Add(Para("把「叠层时」输出接到效果节点，可让每次加层附加独立效果。"));
        break;
      case "statMod":
        props.Children.Add(Labelled("属性",Pick(Blueprint.Stats.Select(StatName).ToArray(),
          Math.Max(0,Array.IndexOf(Blueprint.Stats,node.Stat)),i=>s.Edit(()=>node.Stat=Blueprint.Stats[i])),44));
        props.Children.Add(Para("将同一个修正引用连接到挂载、检查和移除节点。"));
        break;
      case "buffEffect":
      case "buff": {
        if(node.Type=="buff"&&!s.Doc.Links.Any(l=>l.To.Node==node.Id&&l.To.Port=="in"))
          props.Children.Add(Check("常驻生效",!node.RequireExec,v=>s.Edit(()=>node.RequireExec=!v)));
        string[] kinds = ["stat", "react", "attack"];
        string[] kindLabels = ["属性", "反应加成", "攻击加成"];
        props.Children.Add(Labelled("类型", Pick(kindLabels, Math.Max(0, Array.IndexOf(kinds, node.BuffKind)),
          i => Dispatcher.BeginInvoke(new Action(() => s.Edit(() => node.BuffKind = kinds[i])))), 44));
        if (node.BuffKind is "stat" or "attack")
          props.Children.Add(Labelled("属性", Pick(Blueprint.Stats.Select(StatName).ToArray(),
            Math.Max(0, Array.IndexOf(Blueprint.Stats, node.Stat)),
            i => s.Edit(() => node.Stat = Blueprint.Stats[i])), 44));
        if (node.BuffKind is "react" or "attack")
          TextField("标签", node.Tags, v => node.Tags = v);
        if(node.Type=="buffEffect"){
          TextField("所需状态",node.Status,v=>node.Status=v);
          ShowEffectUnit(node);
          break;
        }
        TextField("键", node.Key, v => node.Key = v);
        TextField("所需状态", node.Status, v => node.Status = v);
        props.Children.Add(Para("可填引擎状态键，例如 polestar-field（极星辉域）。留空则不限状态。"));
        var value = new NumericField(Blueprint.Fmt(node.Value), -1e9, 1e9, false, v => {
          if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            s.Edit(() => node.Value = d, false);
        }, 118);
        props.Children.Add(Labelled("数值", value, 44));
        IntField("持续帧", node.Duration, 0, 36000, v => node.Duration = v);
        props.Children.Add(Check("受命中停顿影响", node.Hitlag, v => s.Edit(() => node.Hitlag = v, false)));
        IntField("套装件数", node.SetCount, 0, 5, v => node.SetCount = v);
        props.Children.Add(Para("数值输入连线优先于这里的数值；未连线时使用本值。"));
        break;
      }
      case "timer":
        ParameterRows(node);
        props.Children.Add(Para("任务引用可连接到「任务等待中」或「取消任务」。取消会清除此实例中该定时节点尚未执行的任务。"));
        break;
      case "cancelTask":
        props.Children.Add(Para("只取消当前实例指定定时节点尚未执行的任务，之后的新任务仍可触发。"));
        break;
      case "refine":
        ParameterRows(node);
        break;
    }
  }

  // Stage 03B node fields. Only the selected node's own type is shown.
  void SkillProps(BlueprintNode node) {
    ComboBox VarPick(string current, Action<string> set) {
      var keys = s.Doc.Nodes.Where(n => n.Type == "skillVar" && !string.IsNullOrWhiteSpace(n.Key))
        .Select(n => n.Key).Distinct().ToList();
      foreach(var key in s.FragmentVariables.Concat(s.Doc.Kind=="skill"?new[]{"decode","shots","casting","fagio","maxBeams"}:Array.Empty<string>()))
        if(!keys.Contains(key)) keys.Add(key);
      if(!keys.Contains(current)) keys.Insert(0,current??"");
      return Pick(keys, Math.Max(0, keys.IndexOf(current)),
        i => Dispatcher.BeginInvoke(new Action(() => s.Edit(() => set(keys[i])))), 118);
    }
    void TextField(string label, string value, Action<string> set) {
      var box = Box(value);
      box.FontSize = 12;
      box.LostKeyboardFocus += (_, _) => { var v = box.Text; s.Edit(() => set(v), false); };
      props.Children.Add(Labelled(label, box, 60));
    }
    void IntField(string label, int value, int min, int max, Action<int> set) {
      var field = new NumericField(value.ToString(), min, max, true, v => {
        if (int.TryParse(v, out var n)) s.Edit(() => set(n), false);
      }, 118);
      field.Tag=label;
      props.Children.Add(Labelled(label, field, 60));
    }
    void TableField(List<double> table) {
      var box = Box(string.Join(",", table.Select(v => v.ToString("0.########", CultureInfo.InvariantCulture))), double.NaN);
      box.FontSize = 11; box.MinHeight = 44; box.TextWrapping = TextWrapping.Wrap;
      box.ToolTip = "按天赋等级 1 至 15 填写，逗号分隔。";
      box.LostKeyboardFocus += (_, _) => {
        var values = box.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
          .Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN)
          .Where(d => double.IsFinite(d) && d >= 0).ToList();
        if(values.Count!=15 || box.Text.Split(',').Length!=15) {
          box.Text=string.Join(",",table.Select(v=>v.ToString("0.########",CultureInfo.InvariantCulture)));
          Tell("需要填写 15 个非负倍率，已保留原表。",Gold);return;
        }
        s.Edit(() => { table.Clear(); table.AddRange(values); }, false);
      };
      props.Children.Add(Labelled("倍率表", box, 60));
    }
    void VarRow(string label, string current, Action<string> set) {
      var pick = VarPick(current, set);
      if (pick == null) props.Children.Add(Para("先添加一个「技能变量」节点。", Gold));
      else props.Children.Add(Labelled(label, pick, 60));
    }
    void ActionCond(BlueprintNode n) {
      props.Children.Add(T("触发条件", Blue, 12, true));
      void OptionalVar(string label,string current,Action<string> set) {
        var keys=new[]{""}.Concat(s.FragmentVariables).Concat(s.Doc.Nodes.Where(x=>x.Type=="skillVar").Select(x=>x.Key))
          .Concat(new[]{"decode","shots","casting","fagio","maxBeams"}).Distinct().ToList();
        props.Children.Add(Labelled(label,Pick(keys.Select(k=>k==""?"无条件":k),Math.Max(0,keys.IndexOf(current)),
          i=>s.Edit(()=>set(keys[i])),118),60));
      }
      OptionalVar("变量", n.CondVar, v => n.CondVar = v);
      props.Children.Add(Labelled("比较", Pick(["大于等于", "小于"], n.CondOp == "lt" ? 1 : 0,
        i => s.Edit(() => n.CondOp = i == 1 ? "lt" : "gte")), 60));
      IntField("数值", n.CondValue, -100000000, 100000000, v => n.CondValue = v);
      TextField("比较变量", n.CondVarB, v => n.CondVarB = v);
      OptionalVar("变量 2", n.CondVar2, v => n.CondVar2 = v);
      props.Children.Add(Labelled("比较 2",Pick(["大于等于","小于"],n.CondOp2=="lt"?1:0,
        i=>s.Edit(()=>n.CondOp2=i==1?"lt":"gte")),60));
      IntField("数值 2", n.CondValue2, -100000000, 100000000, v => n.CondValue2 = v);
    }
    switch (node.Type) {
      case "skillTransition":{
        string[] acts=["jump","end","cancel"];
        props.Children.Add(Labelled("操作",Pick(["跳至区块","正常退出","中断"],Math.Max(0,Array.IndexOf(acts,node.Text)),i=>s.Edit(()=>node.Text=acts[i])),60));
        if(node.Text=="jump")StatePicker("转到",s.Fragment?s.FragmentClips:StateTracks.Actions(s.Doc),node.Key,v=>node.Key=v,"选择主动作");
        break;
      }
      case "skillConsume":{
        VarRow("主资源",node.Stack,v=>node.Stack=v);
        var keys=s.Doc.Nodes.Where(n=>n.Type=="skillVar").Select(n=>n.Key).Concat(s.FragmentVariables).Prepend("").Distinct().ToArray();
        props.Children.Add(Labelled("备用",Pick(keys.Select(x=>x==""?"无":x),Math.Max(0,Array.IndexOf(keys,node.Status)),i=>s.Edit(()=>node.Status=keys[i])),60));
        ParameterRows(node);
        props.Children.Add(Para("先尝试主资源，成功只扣一份。普通动作每次施放限一次。召唤物和境界可逐次消耗，同一实例的同一节点只保留一份等待，到期或销毁取消。等待设为 0 帧时立即走不足分支。"));
        break;
      }
      case "skillParam":{
        TextField("参数名",node.Key,v=>node.Key=v.Trim());
        ActionParameterSettings(node,true);
        break;
      }
      case "skillClock":{
        var keys=StateTracks.Clocks.Keys.ToArray();
        props.Children.Add(Labelled("读取",Pick(StateTracks.Clocks.Values,Math.Max(0,Array.IndexOf(keys,node.Text)),i=>s.Edit(()=>node.Text=keys[i])),60));
        if(node.Text=="param"){TextField("参数名",node.Key,v=>node.Key=v.Trim());ActionParameterSettings(node,false);}
        if(node.Text=="inState")StatePicker("区块",s.Fragment?s.FragmentClips:s.Doc.Tracks.SelectMany(t=>t.Events).Where(e=>e.Clip!=null),node.Key,v=>node.Key=v,"选择区块");
        if(node.Text=="input")props.Children.Add(Para("0 无输入，1 松手，2 再按，3 中断。输入回调优先于更新。"));
        break;
      }
      case "skillWrite":
        VarRow("变量",node.Stack,v=>node.Stack=v);
        props.Children.Add(Para("执行时取值，舍去小数后写入变量。解算功率用十分之一点计数。"));
        break;
      case "skillDelay":
        ParameterRows(node);
        props.Children.Add(Labelled("归属",Pick(SkillFlow.ScopeLabels,Math.Max(0,Array.IndexOf(SkillFlow.Scopes,node.Text)),i=>s.Edit(()=>node.Text=SkillFlow.Scopes[i])),60));
        if(node.Text is "owner" or "skill" or "ownerCharacter")TextField("任务键",node.Key,v=>node.Key=v);
        props.Children.Add(Para("连接「锁定落点」后，排入任务时保存集合中首个有位置的对象坐标。到时用「事件位置」读取，原目标移动或离场不改变落点。若集合没有可用位置，跳过本次延时任务。"));
        props.Children.Add(Para("「继续」立即执行，「到时执行」在延迟结束时读取输入。选择「本次施放」时，召唤物周期和境界内的任务跟随该实例，到期、替换或销毁即取消。选择「角色」可跨施放、跨实例保留，同键替换。战技提前结算在施放元素战技前触发一次。「直到重施」允许同帧多份任务，动作收尾与切人后仍执行，再次施放同一动作时失效。「独立」按次保留任务与排轴参数，重施不会取消。角色帧受施放者命中停顿影响。「命中敌人帧」从每个目标各自计时，受敌人的命中停顿影响，到时可用「本次命中对象」读取原目标。目标退场后自动取消。「接触检测帧」适用于拾取和碰撞，在该战斗帧的敌人附着衰减与常规计时任务之前执行。直到重施的战斗帧允许 0 帧，表示加入当前帧的任务队列，等当前执行流结束再执行。"));
        break;
      case "skillRepeat":
        ParameterRows(node);props.Children.Add(Para("次数只在进入时读取一次，范围 0 至 256。序号从 1 开始。按顺序提交全部分支后执行一次「继续」，不等待在途任务。"));break;
      case "skillSurvive":
        ParameterRows(node);props.Children.Add(Para("接「扣除生命前」。本次损失将使目标倒下时才生效。代偿上限留空时无限制，代偿不足或已有保护时走未触发。可接召唤物，默认按 1 倍代偿。成功后读取实际代偿。救援期限 0 为直接保护，否则期限内须实际恢复生命或获得护盾。"));break;
      case "skillAfterHit":
        props.Children.Add(Para("接「命中结算前」或发射攻击的逐目标伤害前出口。只登记本目标一次，实际伤害结算后执行，零伤害也会执行。此时不能再修改原命中。没有待结算的单次命中时走「无有效命中」。"));break;
      case "skillHitStat":
        ParameterRows(node);props.Children.Add(Para("接「攻击分发前」时只计算一次，全体目标沿用。接「命中结算前」或发射攻击的「逐目标结算前」时逐目标修改这一击的快照。「特殊反应结算前」可修改本次参与反应的单个角色快照。0.18 表示增加 18%。结算后或延迟回调走「无有效命中」。"));break;
      case "skillHitTaken":
        ParameterRows(node);props.Children.Add(Para("接角色受击结算前的事件。−0.2 表示本次受到的伤害降低 20%，与面板中的受到伤害变化相加，在护盾吸收前计算。延时、已结算的固定伤害和零伤害接触走「无有效受击」。"));break;
      case "skillHitIgnore":
        ParameterRows(node);props.Children.Add(Para("0.4 表示额外无视敌人 40% 防御。接「攻击分发前」作用于整次攻击，接「命中结算前」或「逐目标结算前」只影响当前目标。延时或无有效命中时走失败出口。"));break;
      case "skillHitRate":
        ParameterRows(node);props.Children.Add(Para("用 0.15 把 120% 倍率提高到 135%。接「攻击分发前」时全体目标沿用，接「命中结算前」或发射攻击的「逐目标结算前」时只改当前目标。延时与特殊反应回调走「无有效命中」。"));break;
      case "skillHitFlat":
        ParameterRows(node);props.Children.Add(Para("接「攻击分发前」时全体目标沿用。接「命中结算前」或发射攻击的「逐目标结算前」时只修改当前目标的这一次基础伤害。「特殊反应结算前」修改当前贡献角色的月感电、月结晶或星扩散基础伤害，在暴击与汇总之前生效。结算后或延迟回调走「无有效命中」。需要扣次数时从「已追加」继续。"));break;
      case "skillMitigate":
        ParameterRows(node);props.Children.Add(Para("接「扣除生命前」。0.25 表示将护盾后的本次损失再降低 25%。只在当次生命事务提交前有效。"));break;
      case "skillControlGuard":props.Children.Add(Para("依附对象存续时，持有者抵抗动作中断和控制。多个来源可独立失效，不阻挡伤害。"));break;
      case "skillSequence":
        props.Children.Add(Para("先执行第一条路径，随后执行第二条。第一条路径过滤失败或未能创建 Buff 时，仍会执行第二条。延时任务排入队列后立即返回。结束施放将中止本次施放的后续操作。"));break;
      case "skillTest":
        props.Children.Add(Para("条件成立时继续。接在周期前会在每次触发前检查，条件不成立时停止本轮重复。常驻周期跳过本次。"));break;
      case "skillDecide":
        props.Children.Add(Para("执行到这里时读取条件，只执行所选出口。"));break;
      case "skillEnd":
        props.Children.Add(Para("立即结束当前施放。指定长按帧数时同样生效。"));break;
      case "skillPowerRules":
        props.Children.Add(Para("技能主图只允许一份。功率增加时判断进入，待机过载期间功率减少时判断退出。没有此节点时沿用角色原生条件。"));break;
      case "skillHeld":
        props.Children.Add(Para("排轴明确指定重击持续帧数且本次施放尚未结束时为真。"));break;
      case "skillActive":
      case "skillCons":break;
      case "skillVar":
        TextField("编号", node.Key, v => node.Key = v);
        if(s.Doc.Kind is "modifier" or "weapon" or "set" or "formula"){
          props.Children.Add(Check("同队修改器按编号共享",node.Shared,v=>s.Edit(()=>{node.Shared=v;node.PerCast=false;})));
          props.Children.Add(Check("保留小数（允许负值）",node.Real,v=>s.Edit(()=>{node.Real=v;node.PerCast=false;})));
          props.Children.Add(Para("默认每个挂载各自保存。共享时，同一队伍中开启共享且编号相同的挂载变量读写同一数值，初值、上限与精度须一致。可用逐帧观察检查数值。"));
          IntField("初值",(int)node.Value,0,100000000,v=>node.Value=v);
          IntField("上限",node.Max,1,100000000,v=>node.Max=v);
          break;
        }
        props.Children.Add(Check("每次施放重置",node.PerCast,v=>s.Edit(()=>{node.PerCast=v;if(v)node.Shared=false;})));
        props.Children.Add(Check("角色内跨技能共享",node.Shared,v=>s.Edit(()=>{node.Shared=v;if(v)node.PerCast=false;})));
        props.Children.Add(Check("保留小数（允许负值）",node.Real,v=>s.Edit(()=>node.Real=v)));
        if(node.PerCast)props.Children.Add(Para("每次施放独立保存。已发射的攻击、延迟任务和归角色的时间轴事件沿用原施放的变量。"));
        if(node.Shared){
           props.Children.Add(Check("逐帧显示原值",node.Exposed,v=>s.Edit(()=>node.Exposed=v)));
           props.Children.Add(Para("同名共享变量的初值、上限、精度和显示设置须一致。整数下限为零，实数下限为上限的相反数。隐藏原值后，仍可用逐帧观察输出有效值。"));
        }
        IntField("初值", (int)Math.Round(node.Value), node.Shared?0:-100000000, 100000000, v => node.Value = v);
        IntField("上限", node.Max, 1, 100000000, v => node.Max = v);
        break;
      case "skillEntry": {
        var names=ActorOps.Events.Keys.ToArray();
        var labels=ActorOps.Events.Values.ToArray();
        props.Children.Add(Labelled("事件", Pick(labels, Math.Max(0, Array.IndexOf(names, node.Event)),
          i => s.Edit(() => node.Event = names[i])), 60));
        if(node.Event=="change")VarRow("资源",node.Stack,v=>node.Stack=v);
        else if (node.Event is not ("start" or "global"))
          props.Children.Add(Para("提前退出触发取消，自然收尾触发结束，角色离场触发换人。", Dim));
        else IntField("延迟帧", node.Num, 0, 3600, v => node.Num = v);
        break;
      }
      case "skillPeriod":
        IntField("间隔帧", node.Num, 0, 600, v => node.Num = v);
        TextField("间隔序列", node.Text, v => node.Text = v);
        props.Children.Add(Check("过载周期", node.Overdrive, v => s.Edit(() => node.Overdrive = v, false)));
        props.Children.Add(Para("填写间隔序列后按序循环，忽略间隔帧。", Dim));
        break;
      case "skillIf":
      case "skillBranch":
        VarRow("变量", node.Status, v => node.Status = v);
        props.Children.Add(Labelled("比较", Pick(["大于等于", "小于", "等于"], node.Check switch { "lt" => 1, "eq" => 2, _ => 0 },
          i => s.Edit(() => node.Check = i switch { 1 => "lt", 2 => "eq", _ => "gte" })), 60));
        IntField("数值", node.Num, -100000000, 100000000, v => node.Num = v);
        break;
      case "skillAdd":
      case "skillSet":
      case "varGet":
        VarRow("变量", node.Stack, v => node.Stack = v);
        if (node.Type != "varGet") {
          ParameterRows(node);
          if (node.Type == "skillAdd") ActionCond(node);
        }
        break;
      case "skillState":
        ParameterRows(node);
        break;
      case "skillRange":
        ParameterRows(node);
        props.Children.Add(Para("半径与宽度单位为米。长度只作用于矩形，角度只作用于扇形。上限 0 表示全部，按距离和目标编号排序。"));
        break;
      case "skillProbe":
        ParameterRows(node);
        props.Children.Add(Para("轮换时从范围内所有敌人依次选择，忽略数量上限。每次施放从头开始。"));
        break;
      case "skillAura":
      case "skillDamage":{
        bool aura=node.Type=="skillAura";
        ParameterRows(node);
        if(aura){
          TextField("冷却组",node.Key,v=>node.Key=v);
          props.Children.Add(Para("按敌人单独计时。冷却组留空时按节点区分。默认第 1、4、7 击附着，150 帧后重新开始。冷却帧 0 表示每击附着。"));
        }else{
          TextField("来源",node.Text,v=>node.Text=v);
          props.Children.Add(Para("1 表示攻击力的 100%。连接倍率后使用连线值。单独造成元素伤害不会施加元素。"));
        }
        break;
      }
      case "skillCount":
        ParameterRows(node);
        props.Children.Add(Para("默认每位敌人分别计数。达到次数后归零，施放结束或取消后清空。"));
        break;
      case "skillFollow":props.Children.Add(Para("主攻击达到次数时，对本次命中的敌人追击一次。追击不参与计数。"));break;
      case "skillSubmit":props.Children.Add(Para("伤害和附着至少连接一项。单独施加元素不触发伤害，合并时只结算一次。可在战斗日志查看命中结果。"));break;
      case "skillWindow":
        ParameterRows(node);
        props.Children.Add(Para("仅在受伤打断窗口内，外部扣血会中断施放。重叠时抗打断优先。允许取消供「尝试取消」使用。"));
        break;
      case "skillCancel":props.Children.Add(Para("在允许取消窗口内结束本次施放，窗口外继续执行。"));break;
      case "skillHit": {
        ParameterRows(node);
        props.Children.Add(Para("倍率 1 表示 100%。连接天赋倍率节点后以连线输入为准。",Dim));
        break;
      }
      case "skillCap":
      case "skillRelease":
        ParameterRows(node);
        ActionCond(node);
        break;
      case "talent":
        props.Children.Add(Para("等级留空时按当前动作取值。可连接「战斗数据」的普攻、战技或爆发有效等级，等级从 1 开始。超出表长时使用最后一行。",Dim));
        TableField(node.Table);
        break;
      case "consPick":
        IntField("命座门槛", node.Num, 1, 6, v => node.Num = v);
        break;
      case "activePick":
        props.Children.Add(Para("在场取左侧数值，后台取右侧数值。", Dim));
        break;
      case "skillTimeline": {
        string[] ops = ["start", "pause", "resume", "jump", "stop"];
        string[] labels = ["启动", "暂停", "恢复", "跳转", "终止"];
        props.Children.Add(Labelled("操作", Pick(labels, Math.Max(0, Array.IndexOf(ops, node.Text)),
          i => s.Edit(() => { node.Text = ops[i]; node.Name = "时间轴 · " + labels[i]; })), 60));
        if(node.Text=="jump")ParameterRows(node);
        props.Children.Add(Para("在同帧规则里控制本次施放的时间轴；跳转超过 16 次会终止并记录。", Dim));
        break;
      }
      case "skillGroup": {
        var groups = s.Doc.Groups;
        if (groups.Count == 0) {
          props.Children.Add(Para("还没有节点组。选中一条执行链后点「封装」。", Gold));
          break;
        }
        int index=groups.FindIndex(g=>g.Id==node.Key);
        var choices=groups.Select(g=>g.Name+" · "+g.Id).Prepend(index<0?"失效引用 "+node.Key:"未绑定").ToList();
        props.Children.Add(Labelled("引用",Pick(choices,index+1,i=>{
          if(i<1){
            if(index>=0)s.Edit(()=>{node.Key="";node.Name="节点组";});
            return;
          }
          if(groups[i-1].Id==node.Key)return;
          s.Edit(()=>{
            node.Key=groups[i-1].Id;node.Name=groups[i-1].Name;
            node.Overrides.Clear();
            s.Doc.Links.RemoveAll(l=>l.To.Node==node.Id&&l.To.Port.StartsWith("arg."));
          });
        }),60));
        if(index<0)break;
        GroupValues(node.Arguments,node.Overrides,node.Id);
        if(s.Fragment)break;
        int refs = s.Doc.Tracks.SelectMany(t => t.Events).Count(e => e.Group == node.Key);
        props.Children.Add(Para($"被 {refs} 个时间轴事件引用。", Dim));
        props.Children.Add(Btn("编辑节点组",()=>OpenTimelineGroup(node.Key)));
        foreach(var t in s.Doc.Tracks)
          foreach(var ev in t.Events.Where(e=>e.Group==node.Key))
            props.Children.Add(Btn($"{t.Name} · {ev.Name}  +{ev.Frame} 帧",()=>LocateEvent(ev.Id)));
        break;
      }
    }
  }

  List<Issue> lastIssues;
  void RefreshProblems() {
    lastIssues=s.Issues;
    resizeGraphTree?.Invoke();
    toolPanel.Visibility = hideTools||timelineMode && !SplitVisible && s.Issues.Count==0 ? Visibility.Collapsed : Visibility.Visible;
    problems.ItemsSource = s.Issues.Select(i=>{
      bool error=i.Level==IssueLevel.Error;
      string heading=(error?"错误":"提醒")+(i.Related==null?"":" · "+(i.Related.Length+1)+" 处");
      var label=T(heading+"　"+i.Message,error?"#FF9898":Gold,12);
      label.TextWrapping=TextWrapping.Wrap;
      label.TextTrimming=TextTrimming.None;
      return new ListBoxItem{Content=label,Tag=i,HorizontalContentAlignment=HorizontalAlignment.Stretch,
        ToolTip=i.DiagnosticId+"  "+i.Message};
    }).ToList();
    problemHead.Text = "问题　" + (s.Issues.Count == 0 ? "无" : s.Issues.Count + " 条");
    problemHead.Foreground = B(s.Issues.Any(i=>i.Level==IssueLevel.Error) ? "#E57070" : s.Issues.Count>0 ? Gold : White);
  }

  void UpdateStatus() {
    if(rules!=null)return;
    int errors = s.Issues.Count(i => i.Level == IssueLevel.Error);
    int warns = s.Issues.Count - errors;
    string summary = errors == 0 && warns == 0 ? "校验通过" : errors + " 个错误， " + warns + " 个提醒";
    string values = string.Join("　　", s.Result.Outputs.Select(o => o.Name + " = " + Blueprint.Fmt(o.Value)));
    if (values.Length > 0) summary += "　·　" + values;
    status.Text = summary;
    status.Foreground = B(errors > 0 ? "#E57070" : warns > 0 ? Gold : Green);
  }

  void EncapsulateSelection() {
    if(rules!=null){
      if(rules.Pack(selected) is {} call){SelectOnly(call);RefreshProps();Tell("已成组，按 Tab 编辑组内图。");}
      return;
    }
    string error = null;
    var nodes=s.Doc.Nodes.Where(x=>selected.Contains(x.Id)&&x.Type!="output").ToList();
    if(nodes.Count==0){Tell("先选择要成组的节点。",Gold);return;}
    string id=null;
    if(nodes.All(FormulaGroups.CanWrap)){
      var ids=nodes.Where(n=>n.Type!="input"||!n.Exposed).Select(n=>n.Id).ToHashSet();
      s.Edit(()=>error=FormulaGroups.Wrap(s.Doc,ids,out id));
    }else if(BehaviorGraph.Supports(s.Doc.Kind)&&!(s.Fragment&&s.Doc.Kind=="formula")){
      s.Edit(()=>error=SkillGroups.Encapsulate(s.Doc,selected));
      if(error==null)id=s.Doc.Nodes.Last().Id;
    }else error="公式组只接受纯计算。请将事件、状态和效果留在组外。";
    if(error!=null){Tell(error,Gold);return;}
    SelectOnly(id);RefreshProps();Tell("已封装节点组。按 Tab 或双击进入编辑。");
  }

  void ExpandSelectedGroup() {
    if(rules!=null){
      var inserted=rules.Unpack(selected.Count==1?selected.First():"");
      if(inserted.Count>0){selected.Clear();selected.UnionWith(inserted);SelectionChanged();Tell("已展开组调用。");}
      return;
    }
    var node = s.Doc.Nodes.FirstOrDefault(n => selected.Contains(n.Id) && n.Type is "skillGroup" or "formulaGroup");
    if (node == null) { Tell("先在画布中选中一个节点组引用。", Gold); return; }
    string error = null;
    List<string> newIds=[];
    if(node.Type=="formulaGroup")s.Edit(()=>error=FormulaGroups.Unwrap(s.Doc,node,out newIds));
    else{
      var existing=s.Doc.Nodes.Select(x=>x.Id).ToHashSet();
      s.Edit(()=>error=SkillGroups.Expand(s.Doc,node.Id));
      newIds=s.Doc.Nodes.Where(x=>!existing.Contains(x.Id)).Select(x=>x.Id).ToList();
    }
    if (error != null) { Tell(error, Gold); return; }
    selected.Clear();selected.UnionWith(newIds);SelectionChanged();
    if(node.Type=="skillGroup"&&node.Channels.Count>0)Fit();
    Tell("已展开节点组，可继续编辑内部节点。");
  }

  void Tell(string message, string color = Green) {
    if(rules!=null){rules.Hint?.Invoke(message);return;}
    status.Text = message;
    status.Foreground = B(color);
  }

  // Compile the graph and hand the spec to the main window, which attaches it
  // to a character and starts a new simulation.
  void Attach(int slot, string kind) {
    if (slot < 0) { Tell("先选择角色。", Gold); return; }
    if (kind == "character") {
      Obj spec;
      string abilityType = "charge";
      if (s.Doc.Kind == "skill") {
        var skill = SkillIr.Compile(s.Doc);
        if (!skill.Ok) {
          var first = skill.Issues.FirstOrDefault(i => i.Level == IssueLevel.Error);
          Tell("技能图未通过编译：" + (first?.Message ?? "请检查入口与连线。"), Gold);
          return;
        }
        spec = skill.Spec;
      } else {
        var ability = s.Doc.Ability ?? new CharacterAbility();
        try { spec = AbilityIr.Compile(ability); }
        catch (Exception e) { Tell("参数不合法：" + e.Message, Gold); return; }
        abilityType = ability.Type;
      }
      var result = w.EquipBlueprint(spec, "character", slot, abilityType);
      Tell(result ?? "已用蓝图替换该角色的重击并开始模拟。", result == null ? Green : Gold);
      return;
    }
    var ir = BlueprintIr.Compile(s.Doc);
    if (!ir.Ok) {
      var first = ir.Issues.FirstOrDefault(i => i.Level == IssueLevel.Error);
      Tell("蓝图未通过编译：" + (first?.Message ?? "请补全事件与效果。"), Gold);
      return;
    }
    var error = w.EquipBlueprint(ir.Spec, kind, slot);
    Tell(error ?? (kind == "weapon" ? "已作为武器装备并开始模拟。" : "已作为圣遗物套装装备并开始模拟。"),
      error == null ? Green : Gold);
  }

  // ---------- commands ----------

  void NewSkill() {
    selected.Clear();
    s.LoadTemplate(new BlueprintDoc { Id=Blueprint.NewObjectId(), Name="新建技能", Kind="skill", Ability=new() });
    ResetView();
    Tell("已新建空白技能。添加入口节点或在时间轴添加事件。");
  }

  void NewDoc() {
    s.NewDoc();
    selected.Clear(); ResetView();
    Tell("已新建空白蓝图，上一张蓝图仍保存在 " + IOPath.GetFileName(s.Folder));
  }

  void SaveAs() {
    var dialog = new Microsoft.Win32.SaveFileDialog {
      Filter = "蓝图文件|*.json", FileName = s.Doc.Name, InitialDirectory = s.Folder
    };
    if (dialog.ShowDialog() == true) {
      try{s.SaveAs(dialog.FileName); Tell("已另存为 " + IOPath.GetFileName(s.File));}
      catch(Exception ex){Tell("未能另存为，请使用新文件名。"+ex.Message,Gold);}
    }
  }

  void TemplateMenu(Button anchor) {
    var popup = new Popup {
      PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false,
      AllowsTransparency = true, VerticalOffset = 2
    };
    var menu = new StackPanel { Background = B("#1C1E22") };
    menu.Children.Add(T("模板", Dim, 11, true));
    void Item(string name, Func<BlueprintDoc> make) {
      var button = Btn(name, () => {
        popup.IsOpen = false;
        try{
          var template=make();
          if(!name.Contains("旧图"))template=StrikeMigration.Template(template);
          s.LoadTemplate(template);
        }catch(Exception ex){Tell("模板打开失败 · "+ex.Message,Gold);return;}
        selected.Clear();
        if(s.Doc.Kind=="skill")SetTimeline(s.Doc.Nodes.Count==0&&s.Doc.Tracks.Count>0);
        Fit();
        Tell("已载入" + name + "。");
      }, false);
      button.HorizontalContentAlignment = HorizontalAlignment.Left;
      button.Width = 258; button.Margin = M(0, 1);
      menu.Children.Add(button);
    }
    Item("攻击力 × 倍率 + 固定值（阶段 01）", Blueprint.Example);
    Item("接口 · 双输出与创建 Buff",SocketExample.Complete);
    Item("接口 · 组输入与组输出",SocketExample.Pair);
    Item("公式组 · 连线覆盖与恢复",Blueprint.FormulaExample);
    Item("修正 · 印记与独立绑定",ModifierExamples.Independent);
    Item("修正 · 施放、攻击与命中",ModifierExamples.PerHit);
    Item("修正 · 面板与重击暴击率",()=>ModifierExamples.Attributes(false));
    Item("修正 · 治疗与受治疗加成",()=>ModifierExamples.Attributes(true));
    Item("修正 · 发射快照与实时读取",ModifierExamples.Flight);
    Item("修正 · 双乘区的装备来源",()=>ModifierExamples.Mounted());
    Item("修正 · 双乘区的状态与领域",ObjectExamples.Contribution);
    Item("修正 · 最后一次与双目标",()=>ModifierExamples.Mounted(true));
    Item("修正 · 独立三层",()=>ModifierExamples.Layers(false));
    Item("修正 · 新增时刷新已有层",()=>ModifierExamples.Layers(true));
    Item("05C.1 · 发射攻击",()=>StrikeExamples.Basic());
    Item("交互排轴 · 扫动设置",()=>StrikeExamples.Window());
    Item("交互排轴 · 逐目标间隔",()=>StrikeExamples.Record());
    Item("召唤物退场 · 圈内角色附着",ObjectExamples.SelfAura);
    Item("05C.1 · 单独附着",()=>StrikeExamples.Basic(true));
    Item("05C.1 · 潮汐使者 · 发射后重排",()=>StrikeExamples.Tide("then"));
    Item("05C.1 · 潮汐使者 · 命中时重排",()=>StrikeExamples.Tide("contact"));
    Item("05C.1 · 潮汐使者 · 汇总后重排",()=>StrikeExamples.Tide("complete"));
    Item("05C.1 · 按序读取结算 · 第二个目标",()=>StrikeExamples.Tide("second"));
    Item("05C.1 · 三击追击 · 逐目标",()=>StrikeExamples.Chain());
    Item("05C.1 · 三击追击 · 施放共享",()=>StrikeExamples.Chain(shared:true));
    Item("05C.1 · 三击追击 · 仅正伤害",()=>StrikeExamples.Chain(true));
    Item("05C.1 · 时间轴附着判定",()=>SkillImpact.Example(false,true));
    Item("按次 · 申鹤冰翎",ChargeExamples.Quill);
    Item("按次 · 云堇飞云旗阵",ChargeExamples.Banner);
    Item("直伤 · 独立乘区",()=>RuleOffer.Demo());
    Item("直伤 · 基础伤害附加值",()=>RuleOffer.Demo("extra",1500));
    Item("事件 · 范围采样与广播",SignalExample.Cast);
    Item("事件 · 全队效果监听",SignalExample.Listener);
    Item("事件 · 限时监听与采样",SignalExample.Temporary);
    Item("事件 · 有限回发（三轮）",SignalExample.Countdown);
    Item("组接口 · 提供者 reader",SignalExample.Host);
    Item("组接口 · 调用者 writer",SignalExample.Client);
    Item("公开效果 2 · 提供者 reader",EffectExamples.Provider);
    Item("公开效果 2 · 调用者 writer",EffectExamples.Writer);
    Item("Buff · 四层清空后保留暴击伤害",ClosureExamples.Four);
    Item("Buff · 独立线性衰减",ClosureExamples.Decay);
    Item("Buff · 花海甘露之光四件套",ClosureExamples.Flower);
    Item("定时任务 · 命中后取消",()=>BuffMigration.Template(BlueprintTemplates.CancelOnHit));
    Item("反应 · 独立叠层与到期",()=>BuffMigration.Template(BlueprintTemplates.ReactionStacks));
    Item("套装 · 两件套增加元素精通",BlueprintTemplates.SetThreshold);
    Item("秘星典谕（武器）", ()=>BuffMigration.Template(BlueprintTemplates.Edict));
    Item("乐园遗落之花（套装）", ()=>BuffMigration.Template(BlueprintTemplates.Flower));
    Item("桑多涅重击（角色技能）", BlueprintTemplates.SandroneCharge);
    Item("桑多涅重击 · 分离命中",ChargeRebuild.Create);
    Item("05B.2 · 通用领域与 Buff",ObjectExamples.PortableField);
    Item("05B.2 · 角色创建与移除 Buff",ObjectExamples.SkillBuff);
    Item("05B.2 · 战技触发装备召唤物",ObjectExamples.PortableSummon);
    Item("05B.1 · 召唤物组与间隔序列",()=>ObjectExamples.ClockGroup(false));
    Item("05B.1 · 领域组与场上角色",()=>ObjectExamples.ClockGroup(true));
    Item("05B.1 · 动作参数与菜单",ObjectExamples.ShapeParameter);
    Item("05B.1 · 周期按次数加速",ObjectExamples.Timer);
    Item("05A · 召唤物周期（旧图）",ObjectExamples.Summon);
    Item("05A · 时墟铁墓互斥验证",()=>ObjectExamples.Realm(false));
    Item("05A · 遗世冥域互斥验证",()=>ObjectExamples.Realm(true));
    Item("时间轴 · 节点组控制",SkillFlow.ControlExample);
    Item("桑多涅重击（旧图对照）", SkillTemplates.SandroneCharge);
    popup.Child = new Border {
      Child = new ScrollViewer{Content=menu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=DesktopBounds.Visible.Height*.72}, BorderThickness = new Thickness(1), BorderBrush = B("#535862"),
      Background = B("#1C1E22"), CornerRadius = new CornerRadius(4), Padding = new Thickness(4)
    };
    popup.IsOpen = true;
  }

  void OpenMenu(Button anchor) {
    var popup = new Popup {
      PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false,
      AllowsTransparency = true, VerticalOffset = 2
    };
    var menu = new StackPanel { Background = B("#1C1E22") };
    menu.Children.Add(T("已保存的蓝图", Dim, 11, true));
    int shown = 0;
    foreach (var file in Directory.EnumerateFiles(s.Folder, "*" + Blueprint.Ext)) {
      string title;
      try { title = Blueprint.Parse(System.IO.File.ReadAllText(file)).Name; } catch { continue; }
      var button = Btn(title, () => { popup.IsOpen = false; LoadFile(file); }, false, IOPath.GetFileName(file));
      button.HorizontalContentAlignment = HorizontalAlignment.Left;
      button.Width = 262; button.Margin = M(0, 1);
      menu.Children.Add(button);
      if (++shown >= 20) break;
    }
    if (shown == 0) menu.Children.Add(T("还没有保存过蓝图", Dim, 11));
    string original=s.File+".v1.bak";
    if(File.Exists(original))menu.Children.Add(Btn("从 v1 原件恢复为副本",()=>{popup.IsOpen=false;LoadFile(original);}));
    menu.Children.Add(Btn("从文件打开…", () => { popup.IsOpen = false; OpenFile(); }));
    popup.Child = new Border {
      Child = menu, BorderThickness = new Thickness(1), BorderBrush = B("#535862"),
      Background = B("#1C1E22"), CornerRadius = new CornerRadius(4), Padding = new Thickness(4)
    };
    popup.IsOpen = true;
  }

  void OpenFile() {
    var dialog = new Microsoft.Win32.OpenFileDialog {
      Filter = "蓝图文件|*.json|从备份恢复为副本|*.bak", InitialDirectory = s.Folder
    };
    if (dialog.ShowDialog() == true) LoadFile(dialog.FileName);
  }

  void LoadFile(string path) {
    try {
      s.Load(path);
      selected.Clear(); ResetView();
      Tell("已打开 " + IOPath.GetFileName(path));
      if(StrikeMigration.Has(s.Doc))PreviewStrikes();
    } catch (Exception e) {
      Tell("无法打开蓝图：" + e.Message, Gold);
    }
  }

  void Validate() {
    if (s.Doc.Kind == "character") { AbilityIr.Compile(s.Doc.Ability); Tell("重击规则、间隔与天赋倍率表校验通过。", Green); return; }
    s.Refresh(); Render();
    Tell(s.Issues.Count == 0 ? "校验通过：" + s.Doc.Nodes.Count + " 个节点，" + s.Doc.Links.Count + " 条连线。"
      : "校验完成：" + s.Issues.Count(i => i.Level == IssueLevel.Error) + " 个错误，" +
        s.Issues.Count(i => i.Level == IssueLevel.Warning) + " 个提醒。点击问题可定位到端口。",
      s.Issues.Any(i => i.Level == IssueLevel.Error) ? Gold : Green);
  }

  void Calculate() {
    if (s.Doc.Kind=="skill") { Validate(); return; }
    if (s.Doc.Kind == "character") { DrawAbility(); Fit(); Tell("时间轴已更新。点击「替换重击」运行当前排轴。", Green); return; }
    s.Refresh(); Render();
    Tell(s.Result.Outputs.Count == 0 ? "没有可计算的输出，请先连接输出节点的数值输入。" :
      "计算完成：" + string.Join("　　", s.Result.Outputs.Select(o => o.Name + " = " + Blueprint.Fmt(o.Value))),
      s.Issues.Any(i => i.Level == IssueLevel.Error) ? Gold : Green);
  }

  void Add(string type) {
    if(type=="buff")return;
    if(s.Doc.Kind=="closure"&&!BuffClosure.Pure(type))return;
    if(s.Fragment&&s.Doc.Kind=="skill"&&BehaviorGraph.RootOnly(type)){Tell("请在外层行为蓝图定义入口和声明。",Gold);return;}
    AddAt(type,ViewCenterWorld(),avoidOverlap:true);
  }
  BlueprintNode CreateNode(string type,Point center,string groupId=null){
    var node=DefaultNode(type,center,groupId,s.Doc,()=>
      (s.Fragment?s.FragmentClips:StateTracks.Actions(s.Doc)).FirstOrDefault()?.Id);
    if(node==null){Tell("执行组已移除，请重新选择。",Gold);return null;}
    if(type=="formulaGroup"){
      var dialog=new Microsoft.Win32.OpenFileDialog{Filter="公式蓝图|*.json", InitialDirectory=s.Folder};
      if(dialog.ShowDialog(Window.GetWindow(this)??w)!=true)return null;
      try{
        node.Formula=Blueprint.Parse(File.ReadAllText(dialog.FileName));
        string problem=FormulaOps.Problem(node.Formula);
        if(problem!=null){Tell(problem,Gold);return null;}
        node.Name=node.Formula.Name;
      }catch(Exception ex){Tell(ex.Message,Gold);return null;}
    }
    return node;
  }

  // MCP can construct a detached preview, but cannot open local file pickers.
  internal static BlueprintNode CreateNodeFor(BlueprintSession session,string type,Point center,string groupId=null) =>
    type=="formulaGroup"?null:DefaultNode(type,center,groupId,session.Doc,()=>
      (session.Fragment?session.FragmentClips:StateTracks.Actions(session.Doc)).FirstOrDefault()?.Id);

  // Keep the palette and the offline handbook on one definition. No
  // file picker, live session, inspector, or mutation of the input document.
  internal static BlueprintNode DefaultNode(string type,Point center,string groupId,BlueprintDoc doc,Func<string> initialClip=null){
    string FirstSkillVar()=>doc.Nodes.FirstOrDefault(n=>n.Type=="skillVar")?.Key??"decode";
    if(ObjectGroups.Template(type))return ObjectGroups.Make(type=="fieldGroup",center,groupId);
    var node = new BlueprintNode {
      Id = Blueprint.NewNodeId(), Type = type, Name = Blueprint.Title(type),
      X = Math.Round(center.X - Blueprint.NodeW / 2), Y = Math.Round(center.Y - 40),
      Unit = "number", Value = type == "constant" ? 1 : 0
    };
    SkillImpact.Init(node);StrikeNodes.Init(node,true);EnemyGraph.Init(node);
    if(type is "scenePick" or "sceneRelation"){
      var source=doc.Nodes.FirstOrDefault(n=>type=="scenePick"?SceneGraph.Unit(n.Type):n.Type=="sceneLink");
      if(source!=null){node.Key=source.Key;node.Name=source.Name;}
    }
    if(MenuCatalog.IsNode(type))MenuCatalog.Configure(node,groupId);
    switch (type) {
      case "curve":node.Table=[0,1];break;
      case "bindMod":node.Text="mount";node.Duration=360;break;
      case "readMod" or "revokeMod" or "writeMod":node.Key="first";node.Num=1;break;
      case "constructMod":ModSignature.Select(node,ModSignature.Panel,"em");break;
      case "ruleEffect":node.Offer=new();break;
      case "createBuff":
        node.Key="buff_"+node.Id;node.Formula=BuffClosure.New(empty:true);node.Duration=300;node.Max=1;break;
      case "refreshBuff" or "extendBuff": node.Duration=300;break;
      case "writeBuff" or "readBuff":node.Key="first";break;
      case "event":
        node.Event = "skill"; node.Who = "self"; node.Name = "元素战技";
        break;
      case "condition":
        node.Check = "stacksAtLeast"; node.Num = 1; node.Name = "条件";
        break;
      case "addStack":
      case "resetStacks":
      case "stackCount":
        node.Name = Blueprint.Title(type);
        break;
      case "stackGroup":
        node.Key = StackBindings.FreeKey(doc); node.Name = "叠层"; node.Max = 3;
        break;
      case "timer":
        node.Delay = 60; node.Name = "定时 60 帧";
        break;
      case "refine":
        node.Num = 3; node.Name = "精炼 +3";
        break;
      case "skillVar":
        node.Key = "var" + (doc.Nodes.Count(n => n.Type == "skillVar") + 1);
        node.Value = 0; node.Max = 100; node.Name = "技能变量";
        break;
      case "skillEntry":
        node.Event = "start"; node.Num = 0; node.Name = "技能入口";
        break;
      case "skillPeriod":
        node.Num = 12; node.Name = "每 12 帧";
        break;
      case "skillIf":
      case "skillBranch":
        node.Status = FirstSkillVar(); node.Check = "gte"; node.Num = 1; node.Name = "条件";
        break;
      case "skillAdd":
      case "skillSet":
      case "varGet":
        node.Stack = FirstSkillVar(); node.Name = Blueprint.Title(type);
        break;
      case "skillState":
        node.Num = 2; node.Name = "切换状态";
        break;
      case "skillHit":
        node.Table = new List<double>(new CharacterAbility().BeamMult);
        node.Beam = true; node.Value = 1; node.Name = "伤害";
        break;
      case "skillRepeat":node.Num=2;break;
      case "skillSurvive":node.Value=1;break;
      case "skillMitigate":node.Value=.25;break;
      case "skillConsume":node.Num=1;node.Stack=FirstSkillVar();break;
      case "skillParam":node.Key="param";node.Text="param";node.MenuId=groupId;node.Width=260;break;
      case "skillClock":node.Text="elapsed";break;
      case "skillTransition":node.Text="jump";node.Key=initialClip?.Invoke()??"";break;
      case "skillDelay":
        node.Num=1;node.Text="cast";node.Key=node.Id;break;
      case "skillWrite":
        node.Stack=FirstSkillVar();break;
      case "skillCap":
        node.Num = 15; node.CondVar = "shots"; node.CondVarB = "maxBeams"; node.Name = "补满功率";
        break;
      case "skillRelease":
        node.Num = 1; node.CondVar = "shots"; node.CondVarB = "maxBeams"; node.Name = "结束施放";
        break;
      case "talent":
        node.Table = new List<double>(new CharacterAbility().SweepMult); node.Name = "天赋倍率";
        break;
      case "consPick":
        node.Num = 1; node.Name = "按命座取值";
        break;
      case "skillGroup":
        var definition=groupId==null?doc.Groups.FirstOrDefault():doc.Groups.FirstOrDefault(g=>g.Id==groupId);
        if(groupId!=null&&definition==null)return null;
        node.Key = definition?.Id ?? "";
        node.Name = definition?.Name ?? "节点组";
        break;
      case "skillTimeline":
        node.Text = "pause"; node.Value = 0; node.Name = "时间轴控制";
        break;
    }
    if(type=="skillGroup"){
      var members=doc.Groups.FirstOrDefault(g=>g.Id==node.Key)?.Nodes??[];
      node.Channels=members.Where(p=>ClockNodes.Boundary(p.Type)).ToList();
      node.Arguments=GroupInterface.Exposed(members).ToList();
      node.Returns=GroupInterface.Returns(members).ToList();
    }
    if(type=="output"&&doc.Nodes.Any(n=>n.Type=="output"))node.ResultSocket="out."+node.Id;
    return node;
  }


  void CopySelection() {
    if (selected.Count == 0) { Tell("先选择要复制的节点。", Gold); return; }
    var ids=s.Doc.Nodes.Where(n=>selected.Contains(n.Id)&&!BuffClosure.Boundary(n.Type)).Select(n=>n.Id).ToArray();
    if(ids.Length==0){Tell("组接口和闭包边界随所属节点组复制。",Dim);return;}
    if(rules!=null)rules.Copy(ids);else BlueprintOps.Copy(s.Doc, ids);
    Tell("已复制 " + ids.Length + " 个节点，Ctrl + V 粘贴。");
  }
  void Paste() {
    if(rules!=null){
      List<string> copies=[];
      s.Edit(()=>copies=rules.Paste(38,48));
      if(copies.Count==0){Tell("没有可粘贴的规则节点。",Gold);return;}
      selected.Clear();selected.UnionWith(copies);SelectionChanged();Tell("已粘贴 "+copies.Count+" 个节点。");return;
    }
    if(BlueprintOps.ContainsOldBuff){Tell("旧效果仅供兼容回放。请先转换副本，再复制新节点。",Gold);return;}
    if (s.Doc.Kind == "character") return;
    if (!BlueprintOps.HasClipboard) { Tell("剪贴板为空。", Gold); return; }
    var ids = new List<string>();
    selected.Clear();
    s.Edit(() => ids = BlueprintOps.Paste(s.Doc));
    if (ids.Count == 0) { Tell("剪贴板内容无法粘贴。", Gold); return; }
    selected.UnionWith(ids.Select(CanvasId));
    Render();
    Tell("已粘贴 " + ids.Count + " 个节点。");
  }
  void DeleteSelection() {
    if (selected.Count == 0) { Tell("先选择要删除的节点。", Gold); return; }
    var ids = s.Doc.Nodes.Where(n=>selected.Contains(n.Id)&&!BuffClosure.Boundary(n.Type)).Select(n=>n.Id).ToHashSet();
    if(ids.Count==0){Tell("组接口和闭包边界不能单独删除，请在接口列表中管理插口。",Gold);return;}
    selected.Clear();
    s.Edit(()=>StackBindings.Delete(s.Doc,ids));
    Tell("已删除 " + ids.Count + " 个节点及相连的连线。");
  }

  // ---------- selection and drag ----------

  public void SelectNode(string id) {
    if(dockedNodes.TryGetValue(id,out var owner)&&SocketInterfaces.ExportPanel(owner))selectedExport=id;
    selected.Clear(); selected.Add(CanvasId(id));
    Paint(); SyncTree(); RefreshProps(); CenterOn(id);
  }
  void SelectOnly(string id) { selected.Clear(); selected.Add(id); Paint(); SyncTree(); }
  void Select(string id) {
    bool add = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
    if (add) { if (!selected.Add(id)) selected.Remove(id); }
    else if (!selected.Contains(id)) { selected.Clear(); selected.Add(id); }
    Paint(); SyncTree(); RefreshProps();
  }

  static DependencyObject AncestorOf(DependencyObject d) {
    try { return VisualTreeHelper.GetParent(d); } catch { return null; }
  }
  static T Ancestor<T>(DependencyObject d) where T : DependencyObject {
    for (; d != null; d = AncestorOf(d)) if (d is T hit) return hit;
    return null;
  }
  static T TagOf<T>(DependencyObject d) where T : class {
    for (; d != null; d = AncestorOf(d)) if (d is FrameworkElement f && f.Tag is T hit) return hit;
    return null;
  }

  Point ZoomAnchor(MouseWheelEventArgs e)=>Preferences.ZoomCenter?new(viewport.ActualWidth/2,viewport.ActualHeight/2):e.GetPosition(viewport);
  void WheelZoom(object sender, MouseWheelEventArgs e) {
    ZoomAt(ZoomAnchor(e), Preferences.ZoomIn(e.Delta) ? 1.12 : 1 / 1.12);
    e.Handled = true;
  }
  void ZoomAt(Point p, double factor) {
    if(rules!=null)rules.AutoFrame=false;
    double next = Math.Clamp(scale.ScaleX * factor, .1, 2.5);
    double worldX = (p.X - shift.X) / scale.ScaleX, worldY = (p.Y - shift.Y) / scale.ScaleY;
    scale.ScaleX = scale.ScaleY = next;
    shift.X = p.X - worldX * next; shift.Y = p.Y - worldY * next;
    UpdateZoomText(); PersistView();
  }
  void UpdateZoomText() => zoomText.Text = (scale.ScaleX * 100).ToString("0") + "%";
  public void FitView() => Fit();
  public void SetZoom(double value) {
    double next = Math.Clamp(value, .1, 2.5);
    double factor = next / scale.ScaleX;
    ZoomAt(new Point(viewport.ActualWidth / 2, viewport.ActualHeight / 2), factor);
  }
  void PersistView() {
    if (timelineMode && !SplitVisible) return;
    if (s.Doc == null) return;
    if(workspaceCamera is {} view){
      view.Document=s.Doc.Id;view.Zoom=scale.ScaleX;view.X=shift.X;view.Y=shift.Y;
      return;
    }
    s.Doc.Zoom = scale.ScaleX; s.Doc.PanX = shift.X; s.Doc.PanY = shift.Y;
  }
  void ResetView() {
    double zoom = s.Doc.Zoom is >= .1 and <= 2.5 ? s.Doc.Zoom : 1;
    scale.ScaleX = scale.ScaleY = zoom;
    shift.X = double.IsFinite(s.Doc.PanX) ? s.Doc.PanX : 0;
    shift.Y = double.IsFinite(s.Doc.PanY) ? s.Doc.PanY : 0;
    UpdateZoomText();
  }
  void Fit() {
    if (s.Doc.Kind == "character") { FitAbility(); return; }
    if (visibleNodes.Count == 0) { scale.ScaleX = scale.ScaleY = 1; shift.X = shift.Y = 0; UpdateZoomText(); return; }
    double minX = visibleNodes.Values.Min(n => n.X), minY = visibleNodes.Values.Min(n => n.Y);
    double maxX = visibleNodes.Values.Max(n => n.X + Blueprint.NodeWidth(n) + Blueprint.BorderW * 2);
    double maxY = visibleNodes.Values.Max(n => n.Y + Blueprint.NodeHeight(n));
    double width = Math.Max(1, maxX - minX), height = Math.Max(1, maxY - minY);
    double vw = Math.Max(240, viewport.ActualWidth), vh = Math.Max(180, viewport.ActualHeight);
    double zoom = Math.Clamp(Math.Min((vw - 80) / width, (vh - 80) / height), .1, 1.4);
    scale.ScaleX = scale.ScaleY = zoom;
    shift.X = (vw - width * zoom) / 2 - minX * zoom;
    shift.Y = (vh - height * zoom) / 2 - minY * zoom;
    UpdateZoomText(); PersistView();
  }
  public void Nudge(double dx, double dy) {
    if (selected.Count == 0) return;
    var ids = selected.ToHashSet();
    s.Edit(() => {
      foreach (var node in visibleNodes.Values.Where(n => ids.Contains(n.Id))) ChangeLayout(node,new(node.X+dx,node.Y+dy),node.Width,node.Collapsed);
    });
  }
  void CenterOn(string id) {
    if(rules!=null)rules.AutoFrame=false;
    var node = visibleNodes.GetValueOrDefault(CanvasId(id));
    if (node == null || viewport.ActualWidth < 10) return;
    double zoom = scale.ScaleX;
    shift.X = viewport.ActualWidth / 2 - (node.X + Blueprint.NodeWidth(node) / 2) * zoom;
    shift.Y = viewport.ActualHeight / 2 - (node.Y + Blueprint.NodeHeight(node) / 2) * zoom;
    PersistView();
  }
  Point ViewCenterWorld() => new(
    (viewport.ActualWidth / 2 - shift.X) / scale.ScaleX,
    (viewport.ActualHeight / 2 - shift.Y) / scale.ScaleY);

  void CommitValue(BlueprintNode node, TextBox box) {
    if (node.Unit == "text") {
      var text = box.Text;
      s.Edit(() => node.Text = text, false);
    } else if (double.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
               double.IsFinite(value)) {
      s.Edit(() => node.Value = value, false);
    }
    box.Text = node.Unit == "text" ? node.Text : Blueprint.Fmt(node.Value);
  }

  void Locate(Issue issue) {
    if (issue?.NodeId == null || LocateEvent(issue.NodeId)) return;
    if (timelineMode && !SplitVisible) SetTimeline(false);
    timelineFocus=false;
    var node = s.Doc.Nodes.FirstOrDefault(n => n.Id == issue.NodeId);
    if (node == null) return;
    selected.Clear(); selected.Add(CanvasId(node.Id));
    CenterOn(node.Id); Paint(); RefreshProps(); SyncTree();
    if (issue.PortId == null) { Tell("已定位到节点「" + node.Name + "」。", Gold); return; }
    var (ins, outs) = Blueprint.Ports(node);
    bool input = ins.Any(p => p.Id == issue.PortId);
    var port = (input ? ins : outs).FirstOrDefault(p => p.Id == issue.PortId);
    Tell($"已定位到端口「{node.Name} · {port?.Label ?? issue.PortId}」（{(input ? "输入" : "输出")}）：{issue.Message}", Gold);
  }

  bool NodeCanvasActive=>(!timelineMode||SplitVisible&&!timelineFocus)&&s.Doc.Kind!="character";
  internal bool OwnsJoin(Key key,ModifierKeys modifiers){
    if(key!=Key.J||modifiers!=ModifierKeys.Shift)return false;
    if(activeChild!=null)return activeChild.OwnsJoin(key,modifiers);
    return NodeCanvasActive&&searchLayer==null&&selected.Count(visibleNodes.ContainsKey)>=2;
  }
  internal static bool EditModifier(ModifierKeys mods)=>mods==ModifierKeys.Control;
  public bool HandleKey(KeyEventArgs e) {
    if(activeChild!=null)return activeChild.HandleKey(e);
    if(searchLayer!=null)return false;
    if(mode!=Mode.None){
      if(e.Key==Key.Escape)CancelDrag();
      else if(e.Key==Key.Enter&&modalMove)EndMove(viewport.IsMouseOver?Mouse.GetPosition(world):startWorld);
      e.Handled=true;return true;
    }
    if(Preferences.Matches("blueprint.mute",e)&&e.IsRepeat&&!PreferenceKeys.InputActive){e.Handled=true;return true;}
    if (PreferenceKeys.InputActive||e.Key is Key.ImeProcessed or Key.DeadCharProcessed) return false;
    if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control&&rules==null&&s.Doc.Kind!="character"){
      if(!e.IsRepeat)FindExisting();return e.Handled=true;
    }
    if(e.Key==Key.F9&&Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift){
      if(!e.IsRepeat)TraceSelection(Keyboard.Modifiers==ModifierKeys.Shift?"定位":"断点");
      return e.Handled=true;
    }
    if(NodeMenuKey(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers)){e.Handled=true;return true;}
    if (timelineMode && (!SplitVisible || timelineFocus) && TimelineKey(e)) {e.Handled=true;return true;}
    bool inCanvas=NodeCanvasActive;
    if(inCanvas&&CanvasKey(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers)){
      e.Handled=true;return true;
    }
    bool ctrl = EditModifier(Keyboard.Modifiers);
    if(!inCanvas&&e.Key is Key.Delete or Key.Back or Key.C or Key.V)return false;
    switch (e.Key) {
      case Key.Delete when Keyboard.Modifiers==ModifierKeys.None:
      case Key.Back when Keyboard.Modifiers==ModifierKeys.None:
        DeleteSelection(); e.Handled = true; return true;
      case Key.C when ctrl:
        CopySelection(); e.Handled = true; return true;
      case Key.V when ctrl:
        Paste(); e.Handled = true; return true;
      case Key.Z when ctrl:
        if (!s.Undo()) Tell("没有可撤销的操作。", Dim);
        e.Handled = true; return true;
      case Key.Y when ctrl:
        if (!s.Redo()) Tell("没有可重做的操作。", Dim);
        e.Handled = true; return true;
      case Key.Escape:
        if (mode != Mode.None) { CancelDrag(); e.Handled = true; return true; }
        selected.Clear(); Paint(); SyncTree(); RefreshProps();
        e.Handled = true; return true;
    }
    return false;
  }
}

partial class MainWin {
  BlueprintSession blueprints;

  // One session per run: every blueprint area edits the same document, and its
  // autosave keeps the last usable version on disk.
  public BlueprintSession Blueprints() {
    if (blueprints == null) {
      blueprints = BlueprintSession.Open(IOPath.Combine(Home, "blueprints"), out var notice);
      if (!string.IsNullOrEmpty(notice) && status != null) status.Text = notice;
    }
    return blueprints;
  }

  // The editor owns undo, delete and clipboard keys while the pointer is over
  // it or one of its fields has focus.
  bool BlueprintKey(KeyEventArgs e) {
    var panes=workspace?.Leaves().Select(a=>a.Live?.Content).OfType<BlueprintPane>().Where(p=>p.IsVisible).ToList();
    var pane=panes?.FirstOrDefault(p=>p.IsMouseOver)??panes?.FirstOrDefault(p=>p.IsKeyboardFocusWithin);
    if(pane?.IsMouseOver==true)return pane.HandleKey(e);
    var rules=workspace?.Leaves().Select(a=>a.Live?.Content).OfType<RulesPane>()
      .FirstOrDefault(p=>p.IsVisible&&p.IsKeyboardFocusWithin&&!p.IsMouseOver);
    if(rules!=null)return rules.HandleKey(e);
    var enemyPane=workspace==null?null:EnemyPanes().FirstOrDefault(p=>p.IsVisible&&p.IsKeyboardFocusWithin&&!p.IsMouseOver);
    if(enemyPane!=null)return enemyPane.HandleKey(e);
    return pane != null && pane.HandleKey(e);
  }

  internal (int Start,string Name)? SelectedCast() {
    if(result?["frames"] is not Arr frames || current<0 || current>=frames.Count)return null;
    var f=frames[current];
    return (f[2].I(),f[1].Str());
  }

  public int MemberCount => plan == null ? 0 : Team.Count;
  public string MemberName(int slot) =>
    plan != null && slot >= 0 && slot < Team.Count ? Name(Team[slot]["id"].Str()) : "";
  public string MemberId(int slot) =>
    plan != null && slot >= 0 && slot < Team.Count ? Team[slot]["id"].Str() : "";

  // Blueprint equipment has no row in the weapon table, so the sidebar and
  // dialogs resolve its display name from the plan instead.
  string BlueprintLabel(string who, string kind) {
    var list = plan?["blueprints"] as Arr;
    var item = list?.FirstOrDefault(x => x?["who"]?.Str() == who && x?["kind"]?.Str() == kind);
    var name = item?["spec"]?["name"]?.Str();
    return string.IsNullOrWhiteSpace(name) ? "自定义蓝图" : name;
  }
  string WeaponLabel(J member) {
    var key = member["weapon"].Str();
    if (GearDefinition.ValidId(key)) return member["equipment"]?[key]?["name"].Str() ?? "自定义武器";
    if (key == "labblueprint") return BlueprintLabel(member["id"].Str(), "weapon");
    return db?["weapons"]?[key]?["name"]?.Str() is { Length: > 0 } name ? name : key;
  }

  // Called after the editor compiled a blueprint. The plan carries the compiled
  // spec so the bridge can write the IR file next to the generated config.
  public string EquipBlueprint(JsonObject spec, string kind, int slot, string ability = null) {
    if (plan == null || slot < 0 || slot >= Team.Count) return "没有可用的角色。";
    string who = Team[slot]["id"].Str();
    if (kind == "weapon" && people[who]["type"].Str() != "CATALYST")
      return "蓝图武器目前使用法器模板，请选择法器角色。";
    if (kind == "character" && ability != "charge")
      return "没有可用的技能。";
    var list = plan["blueprints"] as Arr;
    if (list == null) { list = new Arr(); plan["blueprints"] = list; }
    for (int i = list.Count - 1; i >= 0; i--) {
      var item = list[i];
      if (item?["who"]?.Str() != who || item?["kind"]?.Str() != kind) continue;
      if (kind == "character" && item?["ability"]?.Str() != ability) continue;
      list.RemoveAt(i);
    }
    var entry = new Obj { { "who", who }, { "kind", kind } };
    if (kind == "character") entry["ability"] = ability;
    entry["spec"] = spec.DeepClone();
    list.Add(entry);
    if (kind == "weapon") {
      // Replacing the weapon must preserve its configured level and refinement.
      GearLibrary.Select(Team[slot],"labblueprint",null);
    } else if (kind == "set") {
      for(int i=0;i<5;i++)GearLibrary.Select(Team[slot],"labblueprintset",null,i);
    }
    Mark(); Reload(); _ = Simulate();
    return null;
  }

  // Removes a blueprint entry and re-runs so the native behaviour comes back.
  public void RemoveBlueprint(string who, string kind) {
    if (plan == null || string.IsNullOrEmpty(who)) return;
    var list = plan["blueprints"] as Arr;
    if (list == null) return;
    for (int i = list.Count - 1; i >= 0; i--)
      if (list[i]?["who"]?.Str() == who && list[i]?["kind"]?.Str() == kind) list.RemoveAt(i);
    Mark(); Reload(); _ = Simulate();
  }
}
