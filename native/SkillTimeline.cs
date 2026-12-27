using System.Windows.Shapes;

namespace Rotation;

// Stage 03C: multi-track skill timeline. Events live on the blueprint document
// so they save, reload and undo with the node graph, and TimelineIr compiles
// them next to the graph rules.
sealed partial class BlueprintPane {
  Grid tlRoot, centreHost;
  Canvas tlCanvas;
  StackPanel tlHeaders;
  bool timelineMode;
  int playhead;
  TimelineTrack selTrack;
  TimelineEvent selEvent;
  double tlPx = 6;
  readonly List<(TimelineEvent Event, TimelineTrack Track, Rect Rect)> tlRects = new();

  const double TlHeader = 26, TlRow = 30, TlPad = 8;
  int TimelineFirst => 1 + (s.Doc.Ability?.Windup ?? 0) + (s.Doc.Ability?.FirstTick ?? 0);

  void BuildTimeline() {
    tlRoot = new Grid { Background = B(Back), Visibility = Visibility.Collapsed };
    tlRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    tlRoot.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

    var tools = Wrap();
    foreach(var (kind,label) in StateTracks.Kinds)
      tools.Children.Add(Btn("＋"+label,()=>AddTrack(kind),false,"创建动作状态轨道"));
    foreach (var (label, kind) in new[] {
      ("＋施放事件","cue"),("＋角色事件","ownerCue"),("＋战斗帧事件","worldCue"),("＋射线", "beam"), ("＋扫射", "sweep"), ("＋升温", "heat"),
      ("＋状态", "state"), ("＋循环", "period"), ("＋结束", "release"),
      ("＋允许取消","cancelWindow"),("＋尝试取消","tryCancel"),("＋受伤打断","vulnerable"),("＋抗打断","resist") })
      tools.Children.Add(Btn(label, () => AddTrack(kind), false, "新建一条该类型的轨道"));
    tools.Children.Add(Btn("＋事件", AddEvent, false, "在当前轨道、播放头位置新建事件"));
    tools.Children.Add(Btn("−", () => SetTimelineZoom(tlPx / 1.25), false, "缩小时间轴"));
    tools.Children.Add(Btn("＋", () => SetTimelineZoom(tlPx * 1.25), false, "放大时间轴"));
    var frame = cursorInput = new NumericField(playhead.ToString(), 0, 10800, true, v => {
      if (int.TryParse(v, out var n)) { playhead = Math.Max(0, n); RenderTimeline(); timelineScroll.ScrollToHorizontalOffset(Math.Max(0, FrameX(playhead)-130)); TimelineProps(); }
    }, 74) { Tag = "播放头" };
    tools.Children.Add(Labelled("帧", frame, 30));
    var castInput=new NumericField("1",0,999999,true,v=>{
      if(int.TryParse(v,out int n)){castStart=n;RenderTimeline();TimelineProps();}
    },76);
    tools.Children.Add(Labelled("起手 F",castInput,52));
    tools.Children.Add(Btn("取当前动作",()=>{
      var action=w.SelectedCast();
      if(action==null){Tell("请先在战斗时间轴中选择一次施放。",Gold);return;}
      castStart=action.Value.Start;castInput.Text=castStart.ToString();
      RenderTimeline();TimelineProps();Tell($"{action.Value.Name} · 起手 F{castStart}");
    },false,"使用逐帧面板中当前动作的起始帧，仅用于换算绝对帧"));
    if(!s.Embedded)tools.Children.Add(Btn("应用到桑多涅",()=>{
      int i=Enumerable.Range(0,w.MemberCount).FirstOrDefault(i=>who(i)=="sandrone",-1);
      if(i<0){Tell("请先把桑多涅加入队伍。",Gold);return;}
      Attach(i,"character");
    },true,"将当前技能应用到队伍中的桑多涅"));
    var rootTop = new Border { Background = B(PanelBg), Child = tools };
    rootTop.Padding = M(6, 4);

    var body = new Grid();
    body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
    body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    tlHeaders = new StackPanel { Background = B(PanelBg), VerticalAlignment=VerticalAlignment.Top };
    var headScroll = new ScrollViewer {
      Content = tlHeaders, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
      HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, CanContentScroll=false
    };
    body.Children.Add(headScroll);
    tlCanvas = new Canvas { Height = 400, Background = B("#1E2126"), ClipToBounds = true };
    tlCanvas.MouseLeftButtonDown += TimelineDown;
    tlCanvas.MouseMove += TimelineMove;
    tlCanvas.MouseLeftButtonUp += TimelineUp;
    tlCanvas.LostMouseCapture += (_, _) => { if (dragging) { dragging = false; s.End(); } };
    tlCanvas.MouseWheel += (_, e) => {
      if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) {
        SetTimelineZoom(Preferences.ZoomIn(e.Delta) ? tlPx * 1.1 : tlPx / 1.1);
        e.Handled = true;
      }
    };
    var scroll = timelineScroll = new ScrollViewer {
      Content = tlCanvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
      VerticalScrollBarVisibility = ScrollBarVisibility.Auto, CanContentScroll = false
    };
    scroll.ScrollChanged+=(_,_)=>headScroll.ScrollToVerticalOffset(scroll.VerticalOffset);
    headScroll.PreviewMouseWheel+=(_,e)=>{scroll.ScrollToVerticalOffset(scroll.VerticalOffset-e.Delta/2.0);e.Handled=true;};
    Point? pan=null;
    tlCanvas.MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){
      pan=e.GetPosition(scroll);tlCanvas.CaptureMouse();e.Handled=true;
    }};
    tlCanvas.MouseMove+=(_,e)=>{if(pan is Point prev){
      var p=e.GetPosition(scroll);
      scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset+prev.X-p.X);
      scroll.ScrollToVerticalOffset(scroll.VerticalOffset+prev.Y-p.Y);pan=p;
    }};
    tlCanvas.MouseUp+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){pan=null;tlCanvas.ReleaseMouseCapture();}};
    tlCanvas.LostMouseCapture+=(_,_)=>pan=null;
    Grid.SetColumn(scroll, 1);
    body.Children.Add(scroll);
    Grid.SetRow(body, 1);
    tlRoot.Children.Add(rootTop);
    tlRoot.Children.Add(body);
  }

  void ResetCentreColumns() {
    if (centreHost == null) return;
    centreHost.ColumnDefinitions.Clear();
    centreHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    Grid.SetColumn(viewport, 0); Grid.SetColumn(tlRoot, 0);
  }

  // Side-by-side view: the node graph and the timeline share the centre area.
  public void ShowSplitView() {
    if (s.Doc.Kind != "skill") { Tell("并排视图用于角色技能蓝图。", Gold); return; }
    wantTimeline=timelineFocus=timelineMode=true;
    viewport.Visibility = Visibility.Visible;
    tlRoot.Visibility = Visibility.Visible;
    centreHost.ColumnDefinitions.Clear();
    centreHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    centreHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    Grid.SetColumn(viewport, 0); Grid.SetColumn(tlRoot, 1);
    RenderTimeline(); TimelineProps(); Render();
  }

  void ShowSplit() => ShowSplitView();

  void SetTimeline(bool on) {
    if (on && s.Doc.Kind != "skill") { Tell("时间轴用于角色技能蓝图。", Gold); return; }
    ResetCentreColumns();
    wantTimeline=timelineFocus=timelineMode=on;
    tlRoot.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    viewport.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
    Render();
  }

  void ToggleTimeline() => SetTimeline(!timelineMode);

  // Test hooks: the toolbar buttons call the same methods.
  public bool ShowTimeline { get => timelineMode; set => SetTimeline(value); }
  public bool SplitVisible => timelineMode && viewport.Visibility == Visibility.Visible && tlRoot.Visibility == Visibility.Visible;
  public void TimelineNewTrack(string kind) => AddTrack(kind);
  public void TimelineNewEvent() => AddEvent();

  void SetTimelineZoom(double value) {
    tlPx = Math.Clamp(value, 2, 24);
    RenderTimeline();
  }

  TimelineTrack CurrentTrack => selTrack ?? s.Doc.Tracks.FirstOrDefault();

  void AddTrack(string kind) {
    var names = new Dictionary<string, string> {
      ["cue"]="施放事件",["ownerCue"]="角色事件",["worldCue"]="战斗帧事件",["beam"] = "冷凝射线", ["sweep"] = "扫射", ["heat"] = "升温",
      ["state"] = "状态", ["period"] = "循环", ["release"] = "结束",["cancelWindow"]="允许取消",["tryCancel"]="尝试取消",["vulnerable"]="受伤打断",["resist"]="抗打断"
    };
    var track = new TimelineTrack {
      Id = "t" + Guid.NewGuid().ToString("N")[..8],
      Kind = kind, Name = names.TryGetValue(kind, out var n) ? n : StateTracks.Kinds.GetValueOrDefault(kind,"轨道")
    };
    s.Edit(() => { s.Doc.Tracks.Add(track); selTrack = track; selEvent = null; });
    RenderTimeline(); TimelineProps();
  }

  void AddEvent() {
    var track = CurrentTrack;
    if (track == null) { Tell("先新建一条轨道。", Gold); return; }
    if (track.Locked) { Tell("轨道已锁定。", Gold); return; }
    var e = NewEvent(track, playhead);
    s.Edit(() => { track.Events.Add(e); selTrack = track; selEvent = e; });
    RenderTimeline(); TimelineProps();
  }

  TimelineEvent NewEvent(TimelineTrack track, int frame) {
    var e = new TimelineEvent {
      Id = "e" + Guid.NewGuid().ToString("N")[..8], Frame = Math.Max(0, frame),
      Name = track.Name
    };
    if(StateTracks.Kinds.ContainsKey(track.Kind)){
      e.Clip=new();e.Duration=60;e.Interval=12;
      if(track.Kind=="action"&&StateTracks.Actions(s.Doc).Length==0)e.Frame=0;
    }
    switch (track.Kind) {
      case "beam": e.Value = 1.2255; break;
      case "sweep": e.Value = 0.43; break;
      case "heat": e.Value = 32; e.Stack = "decode"; break;
      case "state": e.Value = 2; e.Duration = 60; break;
      case "period": e.Phase="period"; e.Value = 32; e.Interval = 24; e.Duration = 120; e.Stack = "decode"; break;
      case "cancelWindow" or "resist" or "vulnerable": e.Duration=60;break;
      case "release": e.Value = 1; break;
    }
    return e;
  }

  void DeleteSelected() {
    if (selEvent == null) { if (selTrack != null) DeleteTrack(selTrack); return; }
    var track = selTrack ?? s.Doc.Tracks.FirstOrDefault(t => t.Events.Contains(selEvent));
    if (track == null || track.Locked) { Tell("轨道已锁定。", Gold); return; }
    s.Edit(() => track.Events.Remove(selEvent));
    selEvent = null;
    RenderTimeline(); TimelineProps();
  }

  void MoveTrack(int delta) {
    if (selTrack == null || selTrack.Locked) return;
    int index = s.Doc.Tracks.IndexOf(selTrack);
    int target = index + delta;
    if (index < 0 || target < 0 || target >= s.Doc.Tracks.Count) return;
    s.Edit(() => { s.Doc.Tracks.RemoveAt(index); s.Doc.Tracks.Insert(target, selTrack); });
    RenderTimeline(); TimelineProps();
  }

  void DeleteTrack(TimelineTrack track) {
    if(track.Locked){Tell("轨道已锁定。",Gold);return;}
    s.Edit(() => s.Doc.Tracks.Remove(track));
    if (selTrack == track) selTrack = null;
    selEvent = null;
    RenderTimeline(); TimelineProps();
  }

  void SplitSelected() {
    if (selEvent == null || selEvent.Duration <= 0) { Tell("选中一个持续事件后再分割。", Gold); return; }
    var offset = playhead - selEvent.Frame;
    if (offset <= 0 || offset >= selEvent.Duration) { Tell("把播放头放到事件块中间再分割。", Gold); return; }
    var track = selTrack ?? s.Doc.Tracks.FirstOrDefault(t => t.Events.Contains(selEvent));
    if (track == null || track.Locked) { Tell("轨道已锁定。", Gold); return; }
    var tail = selEvent.CopyAt(playhead);
    tail.Duration=selEvent.Duration-offset;
    s.Edit(() => {
      selEvent.Duration = offset;
      track.Events.Add(tail);
      selEvent = tail;
    });
    RenderTimeline(); TimelineProps();
  }

  TimelineEvent copied;

  void CopyEvent() {
    if (selEvent == null) { Tell("先选中一个事件。", Gold); return; }
    copied=selEvent.CopyAt(selEvent.Frame);
    Tell("已复制事件，Ctrl + V 粘贴到播放头。", Dim);
  }

  void PasteEvent() {
    if (copied == null) { Tell("剪贴板里没有事件。", Gold); return; }
    var track = CurrentTrack;
    if (track == null) { Tell("先新建一条轨道。", Gold); return; }
    if (track.Locked) { Tell("轨道已锁定。", Gold); return; }
    if((copied.Clip!=null)!=StateTracks.Kinds.ContainsKey(track.Kind)){Tell("请选择匹配的轨道类型。",Gold);return;}
    var e=copied.CopyAt(playhead);
    s.Edit(() => { track.Events.Add(e); selTrack = track; selEvent = e; });
    RenderTimeline(); TimelineProps();
  }

  bool TimelineKey(KeyEventArgs e) {
    if (!timelineMode) return false;
    if (Keyboard.Modifiers==ModifierKeys.None&&e.Key is Key.Delete or Key.Back) { DeleteSelected(); return true; }
    if (EditModifier(Keyboard.Modifiers) && e.Key == Key.C) { CopyEvent(); return true; }
    if (EditModifier(Keyboard.Modifiers) && e.Key == Key.V) { PasteEvent(); return true; }
    if (e.Key == Key.S && Keyboard.Modifiers==ModifierKeys.None) { SplitSelected(); return true; }
    return false;
  }

  double FrameX(int frame) => TlPad + frame * tlPx;
  int FrameAt(double x) => Math.Clamp((int)Math.Round((x - TlPad) / tlPx),0,10800);

  void RenderTimeline() {
    if (tlCanvas == null) return;
    tlRects.Clear();
    tlCanvas.Children.Clear();
    tlHeaders.Children.Clear();
    cursorInput.Text=playhead.ToString();
    tlHeaders.Children.Add(new Border { Height=TlHeader+4,Child=T("轨道                  锁   隐   禁",Dim,11) });
    int frames = Math.Max(Math.Max(240,playhead+30), s.Doc.Tracks.SelectMany(t => t.Events)
      .Select(e => e.Frame + e.Duration + 60).DefaultIfEmpty(0).Max());
    var windows=WindowInterval.From(s.Doc);
    foreach(var interval in windows)if(interval.End is int end)frames=Math.Max(frames,end+60);
    double width = FrameX(frames) + 40;
    tlCanvas.Width = width;
    tlCanvas.Height = Math.Max(360, TlHeader + 8 + (s.Doc.Tracks.Count+windows.Count) * TlRow);
    tlCanvas.VerticalAlignment=VerticalAlignment.Top;
    tlHeaders.Height=tlCanvas.Height+SystemParameters.HorizontalScrollBarHeight;

    var ruler = new Rectangle { Width = width, Height = TlHeader, Fill = B(PanelBg) };
    Canvas.SetTop(ruler, 0); tlCanvas.Children.Add(ruler);
    int step = tlPx >= 10 ? 10 : tlPx >= 5 ? 30 : 60;
    for (int f = 0; f <= frames; f += step) {
      var gridLine=new Rectangle{Width=1,Height=tlCanvas.Height-TlHeader,Fill=B("#424852"),IsHitTestVisible=false};
      Canvas.SetLeft(gridLine,FrameX(f));Canvas.SetTop(gridLine,TlHeader);Panel.SetZIndex(gridLine,1);
      tlCanvas.Children.Add(gridLine);
      var tick = new Rectangle { Width = 1, Height = 8, Fill = B("#5A6472") };
      Canvas.SetLeft(tick, FrameX(f)); Canvas.SetTop(tick, TlHeader - 8);
      tlCanvas.Children.Add(tick);
      var label = T(f.ToString(), Dim, 10);
      Canvas.SetLeft(label, FrameX(f) + 2); Canvas.SetTop(label, 1);
      tlCanvas.Children.Add(label);
    }

    for (int i = 0; i < s.Doc.Tracks.Count; i++) {
      var track = s.Doc.Tracks[i];
      double y = TlHeader + 4 + i * TlRow;
      var lane = new Rectangle { Width = width, Height = TlRow, Fill = B(i % 2 == 0 ? "#24282E" : "#20242A") };
      Canvas.SetTop(lane, y); tlCanvas.Children.Add(lane);
      var header = new Border {
        Height = TlRow, Background = B(i % 2 == 0 ? "#24282E" : "#20242A"), Padding = M(4, 2)
      };
      var row = new StackPanel { Orientation = Orientation.Horizontal };
      var name = T(track.Name, track.Disabled ? Dim : White, 12);
      name.Width = 80; name.VerticalAlignment = VerticalAlignment.Center;
      name.MouseLeftButtonDown += (_, _) => { selTrack = track; selEvent = null; RenderTimeline(); TimelineProps(); };
      row.Children.Add(name);
      void Flag(string label, bool on, Action toggle) {
        var b = new Button {
          Content = label, FontSize = 10, Padding = M(3, 0), Margin = M(1, 0),
          Background = B(on ? "#8A5A2B" : "#2A2F36"), Foreground = B(on ? White : Dim),
          BorderThickness = new Thickness(0), Cursor = Cursors.Hand
        };
        b.Click += (_, _) => { if(track.Locked && label!="锁")return; s.Edit(toggle); };
        row.Children.Add(b);
      }
      Flag("锁", track.Locked, () => track.Locked = !track.Locked);
      Flag("隐", track.Hidden, () => track.Hidden = !track.Hidden);
      Flag("禁", track.Disabled, () => track.Disabled = !track.Disabled);
      header.Child = row;
      tlHeaders.Children.Add(header);

      if (track.Hidden) continue;
      foreach (var e in track.Events) {
        double x = FrameX(e.Frame);
        double w = Math.Max(10, e.Duration * tlPx);
        var block = new Border {
          Width = w, Height = 22, Background = B(EventColor(track.Kind, track.Disabled)),
          BorderBrush = B(selEvent == e ? White : "#00000000"),
          BorderThickness = new Thickness(selEvent == e ? 1.4 : 0),
          CornerRadius = new CornerRadius(3),
          ToolTip = $"{e.Name}  相对 {e.Frame}  持续 {e.Duration}  绝对 F{castStart + e.Frame}"
        };
        var label = T(e.Name, White, 10);
        label.Margin = M(3, 2);
        block.Child = label;
        Canvas.SetLeft(block, x); Canvas.SetTop(block, y + 4);
        Panel.SetZIndex(block,2);tlCanvas.Children.Add(block);
        tlRects.Add((e, track, new Rect(x, y + 4, w, 22)));
        if (e.Phase=="period" || (track.Kind=="period" && e.Phase=="trigger")) {
          int[] seq=(e.Sequence??"").Split(',').Select(v=>int.TryParse(v,out int n)?n:0).Where(n=>n>0).ToArray();
          int f=e.Frame;
          for(int j=1;j<3601 && (e.Count<=0 || j<e.Count);j++){
            f+=seq.Length>0?seq[(j-1)%seq.Length]:Math.Max(1,e.Interval);
            if(f>frames || (e.Duration>0 && f>=e.Frame+e.Duration))break;
            var mark = new Rectangle { Width = 1, Height = 14, Fill = B("#66FFFFFF"), IsHitTestVisible = false };
            Canvas.SetLeft(mark, FrameX(f)); Canvas.SetTop(mark, y + 8);
            Panel.SetZIndex(mark,3);tlCanvas.Children.Add(mark);
          }
        }
      }
    }

    DrawIntervals(windows,width);
    var line = new Rectangle { Width = 1.5, Height = tlCanvas.Height, Fill = B("#E57070"), IsHitTestVisible = false };
    Canvas.SetLeft(line, FrameX(playhead)); Canvas.SetTop(line, 0);
    tlCanvas.Children.Add(line);
    var head = new Polygon {
      Points = new PointCollection { new(FrameX(playhead) - 5, 0), new(FrameX(playhead) + 5, 0), new(FrameX(playhead), 8) },
      Fill = B("#E57070"), IsHitTestVisible = false
    };
    tlCanvas.Children.Add(head);
    var time = T("相对 " + playhead + " · 绝对 F" + (castStart + playhead), White, 11);
    Canvas.SetLeft(time, Math.Min(FrameX(playhead) + 8, width - 150)); Canvas.SetTop(time, 10);
    Panel.SetZIndex(line,4); Panel.SetZIndex(head,4);Panel.SetZIndex(time,4);tlCanvas.Children.Add(time);
  }

  static string EventColor(string kind, bool disabled) => disabled ? "#555B64" : kind switch {
    "beam" => "#C97B4A", "sweep" => "#B08A4A", "heat" => "#4A7BC9",
    "cancelWindow"=>"#337F78","tryCancel"=>"#9D7738","resist"=>"#376899","vulnerable"=>"#A54354",
    "action"=>"#397AA8","motion"=>"#437F66","input"=>"#996C38","guard"=>"#7C59A8","stance"=>"#994967","status"=>"#307F88",
    "state" => "#8A4AC9", "period" => "#3E9A7A", "release" => "#C94A6B", _ => "#5A6472"
  };

  bool dragging;
  int dragMode; // 1 move, 2 resize-left, 3 resize-right, 4 playhead
  Point dragStart;
  int dragFrame, dragDuration, dragIndex;
  TimelineEvent dragEvent;
  TimelineTrack dragTrack;

  void TimelineDown(object sender, MouseButtonEventArgs e) {
    var p = e.GetPosition(tlCanvas);
    BeginTimelineDrag(p,e.ClickCount,true);
  }

  void BeginTimelineDrag(Point p,int clicks,bool capture) {
    if (p.Y < TlHeader) {
      dragMode = 4; dragging = true; playhead = FrameAt(p.X);
      if(capture)tlCanvas.CaptureMouse(); RenderTimeline(); TimelineProps();
      return;
    }
    var hit = tlRects.LastOrDefault(r => r.Rect.Contains(p));
    if (hit.Event == null) {
      selEvent = null;
      int index = (int)((p.Y - TlHeader - 4) / TlRow);
      if (index >= 0 && index < s.Doc.Tracks.Count) selTrack = s.Doc.Tracks[index];
      RenderTimeline(); TimelineProps();
      return;
    }
    if (clicks == 2 && !string.IsNullOrWhiteSpace(hit.Event.Group)) { OpenTimelineGroup(hit.Event.Group); return; }
    selEvent = hit.Event; selTrack = hit.Track;
    if (hit.Track.Locked) { Tell("轨道已锁定。", Gold); RenderTimeline(); TimelineProps(); return; }
    double edge = 4;
    dragMode = hit.Event.Duration > 0 && Math.Abs(p.X - hit.Rect.Left) <= edge ? 2
      : Math.Abs(p.X - hit.Rect.Right) <= edge && hit.Event.Duration > 0 ? 3 : 1;
    dragStart = p; dragFrame = hit.Event.Frame; dragDuration = hit.Event.Duration;
    dragIndex = s.Doc.Tracks.IndexOf(hit.Track); dragEvent = hit.Event; dragTrack = hit.Track;
    dragging = true; s.Begin(); if(capture)tlCanvas.CaptureMouse();
    RenderTimeline(); TimelineProps();
  }

  void TimelineMove(object sender, MouseEventArgs e) {
    if (!dragging) return;
    MoveTimelineTo(e.GetPosition(tlCanvas));
  }

  void MoveTimelineTo(Point p) {
    double dx = p.X - dragStart.X;
    if (dragMode == 4) {
      playhead = FrameAt(p.X);
    } else if (dragMode == 1 && dragEvent != null) {
      dragEvent.Frame = Math.Clamp(dragFrame + (int)Math.Round(dx / tlPx),0,10800);
      int target = Math.Clamp(dragIndex + (int)Math.Round((p.Y - dragStart.Y) / TlRow), 0, s.Doc.Tracks.Count - 1);
      var track = s.Doc.Tracks[target];
      if (track != dragTrack && !track.Locked && (dragEvent.Clip!=null)==StateTracks.Kinds.ContainsKey(track.Kind)) {
        dragTrack.Events.Remove(dragEvent);
        track.Events.Add(dragEvent);
        dragTrack = track; selTrack = track; dragIndex = target;
        dragStart = p; dragFrame = dragEvent.Frame;
      }
    } else if (dragMode == 2 && dragEvent != null) {
      int delta = (int)Math.Round(dx / tlPx);
      int frame = Math.Clamp(dragFrame + delta, Math.Max(0,dragFrame+dragDuration-10800), Math.Min(10800,dragFrame + dragDuration));
      dragEvent.Frame = frame;
      dragEvent.Duration = dragDuration + (dragFrame - frame);
    } else if (dragMode == 3 && dragEvent != null) {
      dragEvent.Duration = Math.Clamp(dragDuration + (int)Math.Round(dx / tlPx),0,10800);
    }
    RenderTimeline();
  }

  internal void CheckTimelineDrag(int index,int delta,bool rightEdge=false) {
    var r=tlRects[index].Rect;
    var p=new Point(rightEdge?r.Right-1:r.Left+r.Width/2,r.Top+9);
    BeginTimelineDrag(p,1,false);
    if(!dragging)throw new Exception("未命中事件块");
    MoveTimelineTo(new Point(p.X+delta*tlPx,p.Y));
    TimelineUp(null,null);
  }

  void TimelineUp(object sender, MouseButtonEventArgs e) {
    if (!dragging) return;
    dragging = false;
    tlCanvas.ReleaseMouseCapture();
    if (dragMode != 4) s.End();
    dragEvent=null;
    RenderTimeline(); TimelineProps();
  }

  // Right panel for the timeline: track settings or the selected event.
  void TimelineProps() {
    props.Children.Clear();
    props.Children.Add(T("时间轴", Blue, 13, true));
    props.Children.Add(Para("60 帧 / 秒。起手 F 用于换算绝对帧。Ctrl + 滚轮缩放，中键平移。拖动块移动，拖两端调整时长。", Dim));
    if(s.Doc.Tracks.Any(t=>t.Kind=="action"))props.Children.Add(Para("主动作从第 0 帧开始。区块含起点、不含终点，数字按 100% 速率标注。",Dim));
    else props.Children.Add(Para("时间轴从施放帧开始。普通重击的节点开始入口预计在 F" + (TimelineFirst+castStart-1) + " 执行。", Dim));
    int first = castStart;
    var ev=selEvent;
    var track=selTrack;
    if(ev!=null)props.Children.Add(Wrap(Btn("定位执行记录",()=>TraceSelection("定位",block:ev.Id)),Btn("事件断点  F9",()=>TraceSelection("断点",block:ev.Id))));
    if(track?.Locked==true){
      props.Children.Add(Para("轨道已锁定。点击左侧「锁」后可编辑。",Gold));return;
    }
    NumericField Num(string label, int value, int min, int max, Action<int> set) {
      var field = new NumericField(value.ToString(), min, max, true, v => {
        if (int.TryParse(v, out var n)) s.Edit(() => set(n), false);
      }, 118);
      field.Tag = label;
      props.Children.Add(Labelled(label, field, 66));
      return field;
    }
    void Pow(string label, double value, Action<double> set) {
      var field = new NumericField(value.ToString("0.####", CultureInfo.InvariantCulture), -9999, 99999, false, v => {
        if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
          s.Edit(() => set(d), false);
      }, 118);
      field.Tag = label;
      props.Children.Add(Labelled(label, field, 66));
    }
    if (ev != null) {
      props.Children.Add(T("事件", Blue, 12, true));
      var name = Box(ev.Name);
      name.FontSize = 12;
      name.LostKeyboardFocus += (_, _) => { var v = name.Text; s.Edit(() => ev.Name = v, false); };
      props.Children.Add(Labelled("名称", name, 66));
      var absolute=Para("绝对 F"+(first+ev.Frame),Dim);
      NumericField duration=null,end=null;
      Num("相对帧",ev.Frame,0,10800,v=>{
        ev.Frame=v;absolute.Text="绝对 F"+(first+v);end.Text=(v+ev.Duration).ToString();
      });
      props.Children.Add(absolute);
      duration=Num("持续帧",ev.Duration,0,10800,v=>{ev.Duration=v;end.Text=(ev.Frame+v).ToString();});
      end=Num("结束帧",ev.Frame+ev.Duration,0,21600,v=>{
        ev.Duration=Math.Clamp(v-ev.Frame,0,10800);duration.Text=ev.Duration.ToString();
        end.Text=(ev.Frame+ev.Duration).ToString();
      });
      if(ev.Clip!=null&&track!=null&&StateTracks.Kinds.ContainsKey(track.Kind)){StateProps(track,ev);return;}
      if (track?.Kind is "heat" or "period" or "beam" or "sweep" or "state" or "release")
        Pow("数值", ev.Value, v => ev.Value = v);
      if(track?.Kind is "cancelWindow" or "resist" or "vulnerable" && string.IsNullOrEmpty(ev.Group))
        props.Children.Add(Para("时间轴窗口随播放头暂停，含起始帧、不含结束帧。抗打断优先。允许取消需配合尝试取消。",Dim));
      if(track?.Kind is "ownerCue" or "worldCue" or "cue")props.Children.Add(Para(track.Kind switch{
        "ownerCue"=>"按角色时钟执行。受命中停顿影响，施放结束后继续执行。",
        "worldCue"=>"起手时按相对帧数加入战斗队列。同帧按排入顺序执行，忽略命中停顿。施放结束或重施后仍保留原定事件。",
        _=>"跟随本次施放的时间轴。可暂停或跳转，施放结束时取消。"
      },Gold));
      string[] phases = ["trigger", "enter", "exit", "period", "cancel"];
      string[] phaseLabels = ["触发", "进入", "退出", "周期", "取消"];
      props.Children.Add(Labelled("阶段", Pick(phaseLabels,
        Math.Max(0, Array.IndexOf(phases, string.IsNullOrWhiteSpace(ev.Phase) ? "trigger" : ev.Phase)),
        i => s.Edit(() => {ev.Phase=phases[i]; if(ev.Phase=="period"&&ev.Interval==0)ev.Interval=24;})), 66));
      var groups = s.Doc.Groups;
      if (groups.Count > 0 || !string.IsNullOrEmpty(ev.Group)) {
        var names = new[] { "使用轨道动作" }.Concat(groups.Select(g => g.Name)).ToArray();
        int gi = string.IsNullOrWhiteSpace(ev.Group) ? 0 : groups.FindIndex(g => g.Id == ev.Group) + 1;
        if (gi==0 && !string.IsNullOrEmpty(ev.Group)) {
          names[0]="失效引用 "+ev.Group;
          props.Children.Add(Btn("清除失效引用",()=>s.Edit(()=>{ev.Group="";ev.Overrides.Clear();})));
        }
        props.Children.Add(Labelled("节点组", Pick(names, Math.Max(0, gi),
          i => s.Edit(() => {ev.Group=i==0?"":groups[i-1].Id;ev.Overrides.Clear();})), 66));
        if(gi>0){
          GroupValues(GroupInterface.Exposed(groups[gi-1].Nodes),ev.Overrides);
          props.Children.Add(Btn("编辑节点组",()=>OpenTimelineGroup(ev.Group)));
          foreach(var t in s.Doc.Tracks)
            foreach(var linked in t.Events.Where(x=>x.Group==ev.Group&&x!=ev))
              props.Children.Add(Btn($"{t.Name} · +{linked.Frame} 帧",()=>LocateEvent(linked.Id)));
        }
      }
      if (track?.Kind == "period" || ev.Phase=="period") {
        Num("次数上限",ev.Count,0,3600,v=>ev.Count=v);
        var stop=Box(ev.UntilVar);
        stop.LostKeyboardFocus+=(_,_)=>{var text=stop.Text.Trim();s.Edit(()=>ev.UntilVar=text,false);};
        props.Children.Add(Labelled("停止变量",stop,66));
        Num("停止阈值",ev.UntilValue,-9999,99999,v=>ev.UntilValue=v);
        props.Children.Add(Para("次数 0 表示不限。触发前变量达到阈值时停止，留空忽略。",Dim));
        Num("循环间隔", ev.Interval, 1, 600, v => ev.Interval = v);
        var seq = Box(ev.Sequence ?? "");
        seq.FontSize = 12;
        seq.ToolTip = "按循环次序填写间隔帧，逗号分隔；填写后忽略循环间隔。";
        seq.LostKeyboardFocus += (_, _) => { var v = seq.Text; s.Edit(() => ev.Sequence = v, false); };
        props.Children.Add(Labelled("间隔序列", seq, 66));
        props.Children.Add(Para("持续帧内按间隔重复，预览中的竖线是重复触发点。", Dim));
      }
      if (track?.Kind is "heat" or "period") {
        var stack = Box(string.IsNullOrWhiteSpace(ev.Stack) ? "decode" : ev.Stack);
        stack.FontSize = 12;
        stack.LostKeyboardFocus += (_, _) => { var v = stack.Text; s.Edit(() => ev.Stack = v, false); };
        props.Children.Add(Labelled("变量", stack, 66));
      }
      props.Children.Add(Wrap(
        Btn("删除", DeleteSelected, false, "删除事件  Delete"),
        Btn("分割", SplitSelected, false, "在播放头处分割  S"),
        Btn("复制", CopyEvent, false, "复制事件  Ctrl + C"),
        Btn("粘贴", PasteEvent, false, "粘贴到播放头  Ctrl + V")));
      return;
    }
    if (track != null) {
      props.Children.Add(T("轨道 · " + track.Name, Blue, 12, true));
      var name = Box(track.Name);
      name.FontSize = 12;
      name.LostKeyboardFocus += (_, _) => { var v = name.Text; s.Edit(() => track.Name = v, false); };
      props.Children.Add(Labelled("名称", name, 66));
      props.Children.Add(Para($"类型 {track.Kind} · {track.Events.Count} 个事件" + (track.Disabled ? " · 已禁用" : ""), Dim));
      props.Children.Add(Wrap(
        Btn("删除轨道", () => DeleteTrack(track), false, "删除整条轨道"),
        Btn("上移", () => MoveTrack(-1), false, "上移轨道"),
        Btn("下移", () => MoveTrack(1), false, "下移轨道"),
        Btn("＋事件", AddEvent, true, "在播放头添加事件")));
      return;
    }
    props.Children.Add(Para("在左侧新建轨道，点「＋事件」在播放头添加事件。", Dim));
  }
}
