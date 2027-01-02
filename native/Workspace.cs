namespace Rotation;
partial class MainWin {
 // Persist the split tree and editor preferences separately from the combat plan.
 sealed class Area{
   internal string Kind;
   internal string MissingId;
   public string Editor {
     get=>MissingId??EditorId(Kind);
     set{Kind=EditorTitle(value);MissingId=Kind==null?value:null;if(value!=null&&Kind==null)Kind="缺少编辑器";}
   }
   [System.Text.Json.Serialization.JsonExtensionData]
   public Dictionary<string,JsonElement> Extra {get;set;}
   [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
   public CurveSettings Curves {get;set;}
   [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
   public BattlefieldSettings Battlefield {get;set;}
   public Dictionary<string,LocalView> Views {get;set;}
   // Per-leaf selections travel with the layout and never enter a combat plan.
   public Dictionary<string,string> LastEditors {get;set;}
   internal bool PendingRestore,PendingResult;
   internal FrozenComparison Frozen;
   public Area A {get;set;}
   public Area B {get;set;}
   public bool Across {get;set;}
   public double Ratio {get;set;}=.5;
   internal FrameworkElement Panel;
   internal AreaView Live;
   public Area(){}
   public Area(string kind){Kind=kind;}
   public Area(bool across,double ratio,Area a,Area b){Across=across;Ratio=ratio;A=a;B=b;}
   public IEnumerable<Area> Leaves()=>A==null?[this]:A.Leaves().Concat(B.Leaves());
 }
 // Keep unaffected views mounted logically when the split tree changes.
 sealed record AreaView(UIElement Content, Border[] Side, Border[] Actions, Border[] Frames,
    (Timeline view,TextBlock time)[] Charts, Action[] Tables);
 List<Border> slots=new(),sidePanels=new(),actionPanels=new(),framePanels=new();
 List<Action> refreshTables=new();
 List<(Timeline view,TextBlock time)> timelines=new();
 Popup areaPopup;
 void ArrangeAreas(Area changed=null){DrawWorkspace(changed);RefreshWorkspaceStrip();LabelSample();RefreshFrameStatus();SaveWorkspace();}
 void ChangeArea(Area a,string type){
   type=EditorTitle(EditorId(type));
   if(type==null||a.Kind==type||!LeavingDraft([a]))return;
   CaptureWorkspaceState();
   var old=PreviousView(a);
   DetachPriorLeaf(a,old);
   priorLayout=ReplaceLeaf(workspace,a,old);
   if(compactMode)currentTab.CompactLeaf=a;
   RememberEditor(a,type);
   a.Live=null;a.Frozen=null;a.Kind=type;a.MissingId=null;a.Extra=null;ArrangeAreas(a);
 }
 void MaxArea(Area a){maximized=maximized==a?null:a;DrawWorkspace();}
 bool CanBranch(Area a)=>a?.A==null&&workspace.Leaves().Contains(a)&&
   ValidArea(ReplaceLeaf(workspace,a,new Area(true,.5,a,new Area("逐帧"))));
 void DivideArea(Area a,bool across,string newType=null){
   if(!CanBranch(a)){status.Text="分区数量或嵌套层级已达到上限。";return;}
   CaptureWorkspaceState();
   var original=PreviousView(a);
   DetachPriorLeaf(a,original);
   priorLayout=ReplaceLeaf(workspace,a,original);
   if(maximized!=null)maximized=null;
   double width=a.Panel?.ActualWidth??0;
   if(newType=="添加动作"&&across&&width<675&&workspace.B?.B is Area pair&&pair.Across&&pair.A==a&&pair.B?.Panel!=null){
     var total=width+pair.B.Panel.ActualWidth;
     if(total>955){width=Math.Min(705,total-346);pair.Ratio=width/total;}
   }
   a.A=original;a.Live=null;a.Frozen=null;a.Panel=null;
   a.B=newType==null?NewView(original):new(newType);
   if(compactMode)currentTab.CompactLeaf=newType==null?original:a.B;
   a.Views=null;a.LastEditors=null;a.Curves=null;a.Battlefield=null;a.Kind=null;a.MissingId=null;a.Extra=null;a.Across=across;
   a.Ratio=newType=="添加动作"&&across?Math.Clamp(1-278/Math.Max(1,width),.5,.73):.5;ArrangeAreas();
 }
 void CloseArea(Area a){
   if(workspace==a||!LeavingDraft([a]))return;
   Area Drop(Area n){
     if(n.A==null)return n;
     if(n.A==a)return n.B;if(n.B==a)return n.A;
     n.A=Drop(n.A);n.B=Drop(n.B);return n;
   }
   priorLayout=CopySplits(workspace);maximized=null;workspace=Drop(workspace);ArrangeAreas();
 }
 bool AreaKey(KeyEventArgs e){
   if(areaPopup?.IsOpen==true){if(e.Key==Key.Escape){areaPopup.IsOpen=false;e.Handled=true;}return e.Handled;}
   if(workspace==null||PreferenceKeys.InputActive)return false;
   if(e.Key==Key.Escape&&(maximized??workspace).Leaves().FirstOrDefault(a=>a.Panel?.IsMouseOver==true)?.Live?.Content is InventoryShelf shelf&&shelf.HandleBack(e))return true;
   if(interactive?.Owner is {} live&&live.HandleKey(e))return true;
   var area=(maximized??workspace).Leaves().FirstOrDefault(a=>a.Panel?.IsMouseOver==true);
   area??=(maximized??workspace).Leaves().FirstOrDefault(a=>a.Panel?.IsKeyboardFocusWithin==true);
   if(area==null&&Keyboard.Modifiers==ModifierKeys.None&&e.Key is Key.T or Key.N)area=CommandArea();
   if(area==null)return false;
   if(Keyboard.Modifiers==ModifierKeys.None&&e.Key is Key.T or Key.N)
     return WorkspaceSideKey(area,e);
   if(area.Frozen==null&&area.Live?.Content is BattlefieldPane field&&field.HandleKey(e))return true;
   if(area.Frozen==null&&area.Live?.Content is CurvePane curves&&curves.HandleKey(e))return true;
   if(area.Live?.Content is RulesPane rules&&rules.HandleKey(e))return true;
   if(area.Live?.Content is EnemyPane phasePane&&phasePane.HandleKey(e))return true;
   if(Keyboard.FocusedElement is TextBoxBase or ComboBox)return false;
   // Local canvas actions precede editor switching. Shift+J opens the debugger
   // only when there is no selection that can be joined in this canvas.
   if(area.Live?.Content is BlueprintPane blueprint&&
      (WorkspaceMatch("blueprint.search",e,Key.A,ModifierKeys.Shift)||blueprint.OwnsJoin(e.Key,Keyboard.Modifiers)))
     return blueprint.HandleKey(e);
   string command=null;
   if(WorkspaceMatch("area.maximize",e,Key.Space,ModifierKeys.Control))command="area.maximize";
   else if(Keyboard.Modifiers==ModifierKeys.Shift&&e.Key>=Key.F1&&e.Key<=Key.F12)command="editor."+editors[e.Key-Key.F1].Id;
   else foreach(var (id,key) in editorKeys){
     if(WorkspaceMatch("editor."+id,e,key,ModifierKeys.Shift)){command="editor."+id;break;}
   }
   if(command==null)return false;
   if(!e.IsRepeat)DispatchWorkspaceCommand(command,area);
   return e.Handled=true;
 }
 TextBlock AreaIcon(string code){
   var icon=T(code,White,15);icon.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return icon;
 }

 // Changing one editor does not change its split, dividers or corner
 // handles. Detaching the whole tree would fire every sibling's Unloaded,
 // cancelling imports and rebuilding the action and team cells.
 Grid DetachEditor(Area changed){
   if(changed==null||switchingWorkspace||activeLayer==null||maximized!=null||SinglePaneLayout||
      compactMode!=SmallWorkspace()||pendingPanels.Count!=0||dragArea!=null||
      changed.Panel is not DockPanel {Parent:Grid frame} body||!frame.IsDescendantOf(activeLayer)||
      frame.Children[0]!=body||body.Children.OfType<Border>().FirstOrDefault(slots.Contains) is not {} slot)return null;
   blueprintHeaders.RemoveAll(h=>h.title.IsDescendantOf(body));
   slots.Remove(slot);slot.Child=null;
   frame.Children.Remove(body);
   return frame;
 }
 void DrawWorkspace(Area changed=null){
   var frame=DetachEditor(changed);
   CancelPanelLoad();
   EndDock(false);
   foreach(var old in optTasks.Keys.Where(Available).ToArray())optTasks[old].Cancel();
   if(areaPopup!=null)areaPopup.IsOpen=false;
   rootGrid.Child??=workspaceLayers;
   if(frame==null){
     edges.Clear();blueprintHeaders.Clear();
     RemoveLayer(activeLayer,slots);
     activeLayer=null;slots.Clear();
   }
   sidePanels.Clear();actionPanels.Clear();framePanels.Clear();timelines.Clear();refreshTables.Clear();
   foreach(var a in workspace.Leaves()){
     if(frame==null||a==changed)a.Panel=null;
     if(a.Live==null)continue;
     sidePanels.AddRange(a.Live.Side);actionPanels.AddRange(a.Live.Actions);framePanels.AddRange(a.Live.Frames);
     timelines.AddRange(a.Live.Charts);refreshTables.AddRange(a.Live.Tables);
   }
   int existingCharts=timelines.Count;
   foreach(var a in workspace.Leaves().Where(a=>a.Live==null)){
     int ns=sidePanels.Count,na=actionPanels.Count,nf=framePanels.Count,nt=timelines.Count,nr=refreshTables.Count;
     UIElement content=a.Kind switch{
       "蓝图编辑器" or "技能时间轴"=>blueprints==null?BlueprintStart(a.Kind=="技能时间轴"):
          new BlueprintPane(this,blueprints,a.Kind=="技能时间轴",LocalState(a).Camera??=new()),
       "数据曲线"=>new CurvePane(this,a.Curves??=new()),
       "交互排轴"=>new InteractivePane(this),
       "结果对照"=>new DifferencePanel(this),
       "二维战场"=>new BattlefieldPane(this,a.Battlefield??=new()),
       "缺少编辑器"=>Block(Col(T("缺少编辑器",Gold,14,true),Para(a.MissingId),Para("原配置仍在。可通过左上角菜单改用其他编辑器。")),PanelBg,12),
       "使用手册" when manualPane!=null=>(UIElement)manualPane.Invoke(this,null),
       "练度与背包" when inventoryPane!=null=>(UIElement)inventoryPane.Invoke(this,null),
       _=>PaneContent(a.Kind,a)
     };
     PreferenceTheme.Watch(content as FrameworkElement);
     a.PendingRestore=true;
     a.Live=new AreaView(content,sidePanels.Skip(ns).ToArray(),actionPanels.Skip(na).ToArray(),framePanels.Skip(nf).ToArray(),timelines.Skip(nt).ToArray(),refreshTables.Skip(nr).ToArray());
   }
   var visible=LayoutForSize();
   bool stagePanels=CanStagePanels(visible);
   UIElement Build(Area a){
     if(a.A!=null){
       return AreaSplit(a,Build(a.A),Build(a.B));
     }
     var kind=editors.FirstOrDefault(t=>t.Title==a.Kind);
     void Open()=>DispatchWorkspaceCommand("area.menu",a);
     var pick=GroupSelector(a,Open);
     var zoom=StripButton(maximized==null?"⛶":"还原",()=>DispatchWorkspaceCommand("area.maximize",a),"area.maximize","最大化或还原区域   "+ShortcutLabel("area.maximize","Ctrl+Space"));zoom.Padding=M(4,3);zoom.MinHeight=21;zoom.Background=Brushes.Transparent;
     zoom.Content=ToolGlyph(maximized==null?"\uE740":"\uE73F",Dim,13);
     var name=T(a.Kind,White,12,true);name.ToolTip=a.MissingId??EditorHelp(kind.Id)??a.Kind;
     var commands=Row();Button options=null,pin=null;
     if(a.Frozen==null&&HasLocalOptions(a)){
       options=StripButton("视图",()=>DispatchWorkspaceCommand("area.options",a),"area.options",CommandHelp("area.options"));
       options.Padding=M(5,2);options.Background=Brushes.Transparent;options.Foreground=B(Dim);options.MinHeight=21;options.FontSize=11;commands.Children.Add(options);
     }
     if(SupportsComparison(a)){
       pin=StripButton("",()=>DispatchWorkspaceCommand("area.pin",a),"area.pin",a.Frozen==null?"固定此帧用于只读对照":"取消固定",a.Frozen!=null);
       var glyph=AreaIcon(a.Frozen==null?"\uE718":"\uE77A");glyph.Margin=M(1,0);glyph.FontSize=12;
       if(a.Frozen==null){pin.Background=Brushes.Transparent;glyph.Foreground=B(Dim);}
       pin.Content=glyph;pin.Padding=M(4,2);pin.MinHeight=21;commands.Children.Add(pin);
     }
     if(a.Live?.Content is BlueprintPane root&&root.Session==blueprints)commands.Children.Add(BlueprintCloseButton(name,a.Kind));
     commands.Children.Add(zoom);
     var editor=EditorSelector(a,name);
     var head=Docked(editor,left:pick,right:commands);head.Background=B(Bar);head.MinHeight=29;
     head.SizeChanged+=(_,_)=>{
       if(options!=null)options.Visibility=UiUnits(head.ActualWidth)>=245?Visibility.Visible:Visibility.Collapsed;
       if(pin!=null)pin.Visibility=UiUnits(head.ActualWidth)>=198?Visibility.Visible:Visibility.Collapsed;
     };
     head.MouseRightButtonUp+=(_,e)=>{OpenAreaMenu(a,"区域操作",pick);e.Handled=true;};
     head.PreviewKeyDown+=(_,e)=>{
       if(e.Key==Key.Apps||e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){
         e.Handled=true;OpenAreaMenu(a,"区域操作",pick);
       }
     };
     var slot=new Border{ClipToBounds=true};slots.Add(slot);
     if(stagePanels&&SecondaryPanel(a))QueuePanel(a,slot);
     else slot.Child=a.Frozen==null?a.Live.Content:ComparisonView(a);
     var body=Docked(slot,head);body.ClipToBounds=true;a.Panel=body;
     body.MouseEnter+=(_,_)=>lastWorkspaceArea=a;
     body.GotKeyboardFocus+=(_,_)=>lastWorkspaceArea=a;
     return frame==null?Corners(a,body):body;
   }
   bool sameFrame=false;
   if(frame!=null)frame.Children.Insert(0,Build(changed));
   else if(!ResumeLayer(visible,out sameFrame)){
     activeLayer=new Grid{ClipToBounds=true};
     activeLayer.Children.Add(Build(visible));
     activeLayer.Children.Add(dockGuide=new Canvas{IsHitTestVisible=false,ClipToBounds=true});
     workspaceLayers.Children.Add(activeLayer);
   }
   TrimWorkspaceCache();
   ApplyWorkspaceSides();
   RefreshPanelData(existingCharts,initial:true);
   if(!sameFrame)UpdatePanels(only:frame==null?null:changed);
   SyncSelectedHit();RefreshComparisonLabels();RefreshFavoriteLabels();
 }
 bool Available(UIElement element)=>!workspaceBook.Tabs.SelectMany(t=>t.Root.Leaves()).Any(a=>a.Live?.Content==element);
 UIElement PaneContent(string kind,Area owner=null){
   if(kind=="队伍与环境"){
     if(Available(side))return side;
     var b=new Border();sidePanels.Add(b);DrawSide(b);return b;
   }
   if(kind=="目标伤害")return DamageByTarget();
   if(kind is "排轴分析" or "录像转排轴")return new StudyWorkspace(this,kind=="录像转排轴");
   if(kind=="角色工坊")return ActorBrowserPane(this);
   if(kind=="怪物工坊")return new EnemyPane(this);
   if(kind=="圣遗物优化")return new OptPane(this);
   if(kind=="参数反演")return new FitPane(this);
   if(kind=="模组管理器")return new ModManager(this);
   if(kind=="添加动作")return ActionInput();
   if(kind=="逐帧调试")return new DebugPane(this);
   if(kind=="元素与反应")return new ElementWorkspace(this);
   if(kind=="战斗规则")return new RulesPane(this,Rules);
   if(kind=="动作编辑器"){
     if(Available(editHost))return editHost;
     var b=new Border();actionPanels.Add(b);DrawEditor(b,-1);return b;
   }
   if(kind=="战斗时间轴"&&Available(graph))return graph;
   if(kind is "出伤时间轴" or "战斗时间轴")return ExtraTimeline(kind=="出伤时间轴");
   if(kind=="综合分析"){
     if(Available(viewHost))return viewHost;
     var extra=new TabControl();
     foreach(var s in new[]{"逐帧","逐击伤害","战斗日志","伤害构成","能量与等待","敌人阶段"})
       extra.Items.Add(new TabItem{Header=s,Content=PaneContent(s)});
     return extra;
   }
   if(kind=="逐帧"){
     var b=new Border();framePanels.Add(b);
     if(owner!=null){
       var prior=LocalState(owner);var effects=frameEffects.GetOrCreateValue(b);
       effects.Expanded=prior.ExpandEffects;effects.ShowZeros=prior.ShowZeroResources;
     }
     var f=FrameInput();
     b.Tag=f;
     f.ToolTip="点击两端前后移动一帧。左右拖动调整，点击数字可直接输入帧号。";
     var prev=QuietAction("上一击",()=>Jump(-1),"上次命中");
     var next=QuietAction("下一击",()=>Jump(1),"下次命中");
     var bar=Docked(new Border(),left:Row(T("F",Dim,12,true),f),right:Row(prev,next));
     bar.SizeChanged+=(_,_)=>{
       bool narrow=UiUnits(bar.ActualWidth)<236;
       prev.Content=narrow?"|◀":"上一击";next.Content=narrow?"▶|":"下一击";
     };
     return Docked(Scroll(b),LocalBar(bar));
   }
   return AnalysisTable(kind,owner==null?null:LocalState(owner).Tables?.FirstOrDefault());
 }
 UIElement ExtraTimeline(bool damage){
   var t=new Timeline{DisplayMode=damage?2:0,Seek=Seek,Navigate=SeekTimeline,OpenHit=chart.OpenHit,OpenEvents=chart.OpenEvents,Hint=chart.Hint};
   TrackScrubbing(t);
   var label=T("",Blue,12,true);timelines.Add((t,label));
   var numbers=Check("伤害数值",true,v=>{t.ShowNumbers=v;t.InvalidateVisual();});
   timelineTools.Add(t,new(numbers));
   var header=TimelineControls(t,label,numbers);
   return TimelinePanel(t,header);
 }
 void RefreshPanelData(int skipCharts=0,bool initial=false){
   if(result==null)return;
   foreach(var (t,_) in timelines.Skip(skipCharts)){
     t.Names=chart.Names;t.Colors=chart.Colors;t.Total=chart.Total;t.DefeatFrame=chart.DefeatFrame;t.Hits=chart.Hits;t.Bars=chart.Bars;t.Stars=chart.Stars;t.Seeds=chart.Seeds;t.Fit();
   }
   // A large log can cost more to project and filter than the timeline
   // costs to draw. Load it with its panel, including on interrupted visits.
   if(!initial&&pendingPanels.Count==0){
     foreach(var refresh in refreshTables)refresh();
   }else{
     foreach(var area in workspace.Leaves())
       if(area.Live!=null&&(!initial||area.PendingRestore)&&!pendingPanels.ContainsKey(area))
         foreach(var refresh in area.Live.Tables)refresh();
   }
 }
 NumericField FrameInput(){
   var n=new NumericField(current.ToString(),0,chart.Total,true,x=>SeekTimeline(int.Parse(x)),82);
   TrackScrubbing(n);
   n.Preview=f=>SeekTimeline((int)f);n.Accepted=()=>chart.Focus();
   return n;
 }
 void UpdatePanels(bool seek=false,Area only=null){
   if(result==null){ApplyWorkspaceViews();return;}
   foreach(var a in workspace.Leaves()){
     if(only!=null&&a!=only)continue;
     if(a.Live?.Content is CurvePane pane&&!pendingPanels.ContainsKey(a))pane.ShowResult(result,current,seek);
     if(a.Live?.Content is BattlefieldPane field){field.ShowResult(result,current,seek);field.SyncWorkspaceTarget(sharedHit);}
   }
   var auras=result["frames"][current][8].AsArray();
   string TargetText(J t){
     if(EncounterReadout.Duck(t)&&t[18]["slot"].I()>1)
       return $"机关 {t[18]["slot"].I()-1} · {EncounterReadout.Compact(t)}"+(t[1].Str()==""?"":"　"+t[1]);
     if(EncounterReadout.Special(t))return EncounterReadout.Details(t);
     return (t.At(9)!=null?t[9]+" ":actual["monster"]==null?"木桩 ":"目标 ")+t[0]+"    "+(t[1].Str()==""?"无附着":t[1].Str());
   }
   var readout=string.Join("      ",auras.Where(t=>EncounterReadout.Special(t)?EncounterReadout.Visible(t):t.At(11)==null||t[11].Yes()).Select(TargetText));
   if(chart.DefeatFrame>=0&&current>=chart.DefeatFrame)readout=$"已击破 F{chart.DefeatFrame}　"+readout;
   void PaintAura(Timeline t){
     var line=t.AuraReadout;
     if(line.ToolTip as string==readout&&line.Tag is int revision&&revision==PreferenceTheme.Revision)return;
     line.Inlines.Clear();BattleColors.Highlight(line.Inlines,readout);line.ToolTip=readout;line.Tag=PreferenceTheme.Revision;
   }
   if(only==null||only.Live.Content==graph)PaintAura(chart);
   foreach(var (t,l) in only==null?timelines.AsEnumerable():only.Live.Charts){PaintAura(t);if(seek||t.CursorFrame!=current)t.Center(current);l.Text=$"F{current}   {current/60d:0.000} s";}
   foreach(var b in only==null?framePanels.AsEnumerable():only.Live.Frames){
     if(b.Tag is NumericField f){f.Maximum=chart.Total;f.Text=current.ToString();}
     if(pendingPanels.Count==0||!pendingPanels.Keys.Any(a=>a.Live.Frames.Contains(b)))DrawFrame(b);
   }
   if(workspace.Leaves().Any(a=>a.PendingRestore||a.PendingResult))ApplyWorkspaceViews();
 }
 internal static IEnumerable<Item> ReactionRows(IEnumerable<Item> logs,IEnumerable<Hit> strikes){
   // Triggers and damage have different clocks and are independently searchable.
   // Preserve order within each stream without joining unrelated hits by frame.
   foreach(var row in logs){
     if(row.Kind is "星烁反应" or "草种子" or "草露与幻戏")yield return row;
     else if(row.Kind is "元素附着" or "玩家" && row.Desc.StartsWith("触发",StringComparison.Ordinal))
        yield return row with {Kind="反应触发"};
   }
   foreach(var hit in strikes)if(!string.IsNullOrWhiteSpace(hit.Reaction)&&hit.Reaction!="—"){
     var source=hit.Skill==hit.Reaction?hit.Reaction:hit.Reaction+" · "+hit.Skill;
     yield return new Item(hit.Frame,hit.Who,"反应伤害",source+" · "+hit.DisplayLabel,Actor:hit.Actor){RelatedHit=hit};
   }
 }
 UIElement AnalysisTable(string kind,TablePrefs saved=null){
   DataGrid source=kind switch{"逐击伤害"=>hits,"伤害构成"=>sources,"能量与等待"=>energy,"敌人阶段"=>enemy,_=>log};
   var table=Table(source.Columns.Cast<DataGridTextColumn>().Select(c=>(c.Header.ToString(),((Binding)c.Binding).Path.Path,c.Width.IsStar?0d:PreferenceTables.OriginalWidth(source,c).Value)).ToArray());
   bool reactions=kind=="反应记录",logged=source==log;
   if(logged||source==hits||source==enemy)_=new ReportFollower(this,table,kind);
   if(source!=enemy)BattleColumn.UseRoster(table,reportInitials);
   var search=Box(saved?.Query??"",130);search.ToolTip="查找角色、技能或事件";
   var types=Pick(reactions?["全部反应记录","草种子","草露与幻戏","星烁反应","反应触发","反应伤害"]:source==enemy?["全部记录","怪物阶段","敌人行动",EnemyChoice.Kind]:["全部事件"],0,null,128);
   var count=T("",Dim,11);
   Item[] projected=null;
   HitLens lens=null;
   bool bindingTypes=false;
   if(saved?.Filter!=null&&types.Items.Contains(saved.Filter))types.SelectedItem=saved.Filter;
   string restoredType=logged&&!reactions?saved?.Filter:null;
   if(reactions)types.ToolTip=count.ToolTip="反应触发、反应伤害和特殊机制分开记录。条数不代表触发次数。双击查看原始详情。";
   void Refresh(){
     if(result==null||bindingTypes)return;
     var q=LogQuery(search.Text);var filter=types.SelectedIndex>0?types.SelectedItem?.ToString():null;
     bool Matches(string value)=>q==""||value.Contains(q,StringComparison.OrdinalIgnoreCase);
     if(source==hits){lens.Refresh(count);return;}
     else {
       var rows=reactions?(projected??=ReactionRows(events,chart.Hits).OrderBy(row=>row.Frame).ToArray()):logged?events:source.ItemsSource?.Cast<Item>()??Enumerable.Empty<Item>();
       if(filter!=null)rows=rows.Where(i=>i.Kind==filter);
       if(q!="")rows=rows.Where(i=>Matches(i.Who+i.Kind+i.Desc+(source==enemy?i.Info:""))||i.Choice!=null&&EnemyChoice.Match(i.Choice,q));
       table.ItemsSource=rows.ToList();
     }
     count.Text=table.Items.Count+" 条"+(source==enemy?"　"+EnemySummary(result):"");
     if(source==enemy)count.ToolTip=count.Text;
     if(logged&&filter=="草种子"&&q=="")count.Text=SeedSummary(table.Items.Cast<Item>());
     if(logged&&filter=="草露与幻戏"&&q==""){
       count.Text=DewSummary(table.Items.Cast<Item>());
     }
   }
   var batch=kind=="能量与等待"?InputReport():null;
   refreshTables.Add(()=>{
     if(source!=enemy)BattleColumn.UseRoster(table,reportInitials);
     if(batch!=null)UpdateInputReport(batch,result?["inputBatch"]);
     projected=null;
     if(logged&&!reactions&&types.ItemsSource!=eventFilter.ItemsSource){
       // A ComboBox can raise SelectionChanged once for clearing the source
       // and again for restoring it. Project the log only after both changes.
       bindingTypes=true;
       try{
         var old=restoredType??types.SelectedItem;
         types.ItemsSource=eventFilter.ItemsSource;
         types.SelectedItem=old;
         if(types.SelectedIndex<0)types.SelectedIndex=0;
         restoredType=null;
       }finally{bindingTypes=false;}
     }
     Refresh();
   });
   table.SelectionChanged+=(_,_)=>{
     if(table.SelectedItem is Hit h)ReportPosition(h.Frame,h.Index,true);
     if(table.SelectedItem is Item i&&(logged||source==enemy))ReportPosition(i);
   };
   table.MouseDoubleClick+=(_,_)=>{
     if(table.SelectedItem is Hit h)InspectHit(h);
     else if(table.SelectedItem is Item i&&(logged||source==enemy))InspectEvent(i,logged);
   };
   search.TextChanged+=(_,_)=>Refresh();
   types.SelectionChanged+=(_,_)=>{if(!bindingTypes){restoredType=null;Refresh();}};
   if(source==hits){
     LinkDebugTable(table);lens=new(this,table,search,Refresh);
     return RegisterTable(Docked(table,lens.Standalone(count)),table,search,null,lens);
   }
   var tools=Wrap();if(logged||source==enemy)tools.Children.Add(types);
   if(logged)LinkDebugTable(table);
   tools.Children.Add(T("查找",Dim,12));tools.Children.Add(search);tools.Children.Add(count);
   return RegisterTable(Docked(table,batch==null?tools:Col(tools,batch)),table,search,logged||source==enemy?types:null);
 }
}
