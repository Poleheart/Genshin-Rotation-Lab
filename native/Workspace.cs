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
 void ArrangeAreas(){DrawWorkspace();RefreshWorkspaceStrip();LabelSample();RefreshFrameStatus();SaveWorkspace();}
 void ChangeArea(Area a,string type){
   if(a.Kind==type||EditorId(type)==null||!LeavingDraft([a]))return;
   CaptureWorkspaceState();
   var old=PreviousView(a);
   DetachPriorLeaf(a,old);
   priorLayout=ReplaceLeaf(workspace,a,old);
   if(compactMode)currentTab.CompactLeaf=a;
   a.Live=null;a.Frozen=null;a.Kind=type;a.MissingId=null;a.Extra=null;ArrangeAreas();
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
   a.Views=null;a.Curves=null;a.Battlefield=null;a.Kind=null;a.MissingId=null;a.Extra=null;a.Across=across;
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
   if(interactive?.Owner is {} live&&live.HandleKey(e))return true;
   var area=(maximized??workspace).Leaves().FirstOrDefault(a=>a.Panel?.IsMouseOver==true);
   area??=(maximized??workspace).Leaves().FirstOrDefault(a=>a.Panel?.IsKeyboardFocusWithin==true);
   if(area==null)return false;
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
 void OpenAreaMenu(Area a){
   if(AreaButton(a,"area.menu") is not {} anchor)return;
   HideWorkspacePopup();areaPopup=MenuFor(a,anchor);areaPopup.IsOpen=true;
 }
 Popup MenuFor(Area a,Button anchor){
   var pop=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=false,VerticalOffset=2};
   var menu=new StackPanel{Orientation=Orientation.Horizontal,Background=B("#1C1E22")};
   StackPanel Section(string name){
     var c=Col(T(name,Dim,12,true));c.Margin=M(5,6);menu.Children.Add(c);return c;
   }
   Button Entry(StackPanel col,string name,string icon,string key,Action go,bool active=false){
     var btn=Btn("",()=>{pop.IsOpen=false;go();},active);
     if(!active)btn.Background=B("#1C1E22");
     btn.Margin=M(0,1);btn.Padding=M(4,2);
     var line=Docked(T(name,White,13),left:AreaIcon(icon),right:T(key,active?"#E3EFFC":Dim,11));
     line.Background=Brushes.Transparent;line.Width=188;btn.Content=line;col.Children.Add(btn);return btn;
   }
   foreach(var group in editors.GroupBy(o=>o.Group)){
     var section=Section(group.Key);
     foreach(var item in group){
       int i=Array.IndexOf(editors,item);
       var entry=Entry(section,item.Title,item.Icon,AreaHint(item.Title,i),()=>DispatchWorkspaceCommand("editor."+item.Id,a),a.Kind==item.Title);
       WorkspaceControl(entry,"editor."+item.Id,item.Title);
     }
   }
   var ops=Section("区域");
   void Operation(string id,string icon){
     var cmd=CommandList(a).First(c=>c.Id==id);
     var button=Entry(ops,cmd.Title,icon,cmd.Keys,()=>DispatchWorkspaceCommand(id,a));
     WorkspaceControl(button,id,cmd.Tip);button.IsEnabled=cmd.Enabled;ToolTipService.SetShowOnDisabled(button,true);
   }
   if(LessonEntry(a.Kind))Operation("help.learn","\uE897");
   Operation("area.splitX","\uE7C4");Operation("area.splitY","\uE8FD");Operation("area.maximize","\uE740");Operation("area.close","\uE711");
   Operation("layout.undo","\uE7A7");Operation("layout.redo","\uE7A6");
   if(SupportsComparison(a))Operation("area.pin","\uE718");
   if(a.Frozen==null&&HasLocalOptions(a))Operation("area.options","\uE713");
   if(FeatureAction("OpenPreferences")!=null)Operation("preferences","\uE713");
   pop.Child=new Border{Child=new ScrollViewer{Content=menu,MaxWidth=DesktopBounds.Visible.Width*.91,MaxHeight=DesktopBounds.Visible.Height*.85,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto},BorderThickness=new Thickness(1),BorderBrush=B("#535862"),Background=B("#1C1E22"),CornerRadius=new CornerRadius(4),Padding=new Thickness(4)};
   return pop;
 }
 void DrawWorkspace(){
   EndDock(false);edges.Clear();
   foreach(var old in optTasks.Keys.Where(Available).ToArray())optTasks[old].Cancel();
   if(areaPopup!=null)areaPopup.IsOpen=false;
   rootGrid.Child=null;
   foreach(var holder in slots)holder.Child=null;
   slots.Clear();sidePanels.Clear();actionPanels.Clear();framePanels.Clear();timelines.Clear();refreshTables.Clear();
   foreach(var a in workspace.Leaves()){
     a.Panel=null;
     if(a.Live==null)continue;
     sidePanels.AddRange(a.Live.Side);actionPanels.AddRange(a.Live.Actions);framePanels.AddRange(a.Live.Frames);
     timelines.AddRange(a.Live.Charts);refreshTables.AddRange(a.Live.Tables);
   }
   int existingCharts=timelines.Count,existingTables=refreshTables.Count;
   foreach(var a in workspace.Leaves().Where(a=>a.Live==null)){
     int ns=sidePanels.Count,na=actionPanels.Count,nf=framePanels.Count,nt=timelines.Count,nr=refreshTables.Count;
     UIElement content=a.Kind switch{
       "蓝图编辑器" or "技能时间轴"=>new BlueprintPane(this,Blueprints(),a.Kind=="技能时间轴",LocalState(a).Camera??=new()),
       "数据曲线"=>new CurvePane(this,a.Curves??=new()),
       "交互排轴"=>new InteractivePane(this),
       "结果对照"=>new DifferencePanel(this),
       "二维战场"=>new BattlefieldPane(this,a.Battlefield??=new()),
       "缺少编辑器"=>Block(Col(T("缺少编辑器",Gold,14,true),Para(a.MissingId),Para("原配置仍在。可通过左上角菜单改用其他编辑器。")),PanelBg,12),
       "使用手册" when manualPane!=null=>(UIElement)manualPane.Invoke(this,null),
       "练度与背包" when inventoryPane!=null=>(UIElement)inventoryPane.Invoke(this,null),
       _=>PaneContent(a.Kind)
     };
     PreferenceTheme.Watch(content as FrameworkElement);
     a.PendingRestore=true;
     a.Live=new AreaView(content,sidePanels.Skip(ns).ToArray(),actionPanels.Skip(na).ToArray(),framePanels.Skip(nf).ToArray(),timelines.Skip(nt).ToArray(),refreshTables.Skip(nr).ToArray());
   }
   UIElement Build(Area a){
     if(a.A!=null){
       return AreaSplit(a,Build(a.A),Build(a.B));
     }
     var kind=editors.FirstOrDefault(t=>t.Title==a.Kind);
     void Open()=>DispatchWorkspaceCommand("area.menu",a);
     var pick=WorkspaceControl(Btn("",Open,false,"更换编辑器类型或拆分区域"),"area.menu","更换编辑器类型或拆分区域");
     pick.Padding=M(5,2);pick.Background=Brushes.Transparent;pick.Content=Row(ToolGlyph(kind.Icon??"\uE7BA",Dim,14),ToolGlyph("\uE70D",Dim,8));
     var zoom=StripButton(maximized==null?"⛶":"还原",()=>DispatchWorkspaceCommand("area.maximize",a),"area.maximize","最大化或还原区域   "+ShortcutLabel("area.maximize","Ctrl+Space"));zoom.Padding=M(4,3);zoom.MinHeight=21;zoom.Background=Brushes.Transparent;
     zoom.Content=ToolGlyph(maximized==null?"\uE740":"\uE73F",Dim,13);
     var name=T(a.Kind,White,12,true);name.ToolTip=a.MissingId??a.Kind;
     var commands=Row();Button options=null,pin=null;
     if(a.Frozen==null&&HasLocalOptions(a)){
       options=StripButton("视图",()=>DispatchWorkspaceCommand("area.options",a),"area.options","仅调整当前视图");
       options.Padding=M(5,2);options.Background=Brushes.Transparent;options.Foreground=B(Dim);options.MinHeight=21;options.FontSize=11;commands.Children.Add(options);
     }
     if(SupportsComparison(a)){
       pin=StripButton("",()=>DispatchWorkspaceCommand("area.pin",a),"area.pin",a.Frozen==null?"固定此帧用于只读对照":"取消固定",a.Frozen!=null);
       var glyph=AreaIcon(a.Frozen==null?"\uE718":"\uE77A");glyph.Margin=M(1,0);glyph.FontSize=12;
       if(a.Frozen==null){pin.Background=Brushes.Transparent;glyph.Foreground=B(Dim);}
       pin.Content=glyph;pin.Padding=M(4,2);pin.MinHeight=21;commands.Children.Add(pin);
     }
     commands.Children.Add(zoom);
     var head=Docked(name,left:pick,right:commands);head.Background=B(Bar);head.MinHeight=27;
     head.SizeChanged+=(_,_)=>{
       if(options!=null)options.Visibility=head.ActualWidth>=207?Visibility.Visible:Visibility.Collapsed;
       if(pin!=null)pin.Visibility=head.ActualWidth>=158?Visibility.Visible:Visibility.Collapsed;
     };
     head.MouseRightButtonUp+=(_,e)=>{Open();e.Handled=true;};
     var slot=new Border{ClipToBounds=true};slots.Add(slot);
     slot.Child=a.Frozen==null?a.Live.Content:ComparisonView(a);
     var body=Docked(slot,head);body.ClipToBounds=true;a.Panel=body;
     body.MouseEnter+=(_,_)=>lastWorkspaceArea=a;
     body.GotKeyboardFocus+=(_,_)=>lastWorkspaceArea=a;
     return Corners(a,body);
   }
   var layout=new Grid{ClipToBounds=true};layout.Children.Add(Build(LayoutForSize()));
   layout.Children.Add(dockGuide=new Canvas{IsHitTestVisible=false,ClipToBounds=true});
   rootGrid.Child=layout;
   RefreshPanelData(existingCharts,existingTables);UpdatePanels();SyncSelectedHit();RefreshComparisonLabels();RefreshFavoriteLabels();
 }
 bool Available(UIElement element)=>!workspaceBook.Tabs.SelectMany(t=>t.Root.Leaves()).Any(a=>a.Live?.Content==element);
 UIElement PaneContent(string kind){
   if(kind=="队伍与环境"){
     if(Available(side))return side;
     var b=new Border();sidePanels.Add(b);DrawSide(b);return b;
   }
   if(kind=="目标伤害")return DamageByTarget();
   if(kind=="敌人蓝图")return new EnemyPane(this);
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
   return AnalysisTable(kind);
 }
 UIElement ExtraTimeline(bool damage){
   var t=new Timeline{DisplayMode=damage?2:0,Seek=Seek,OpenHit=chart.OpenHit,OpenEvents=chart.OpenEvents,Hint=chart.Hint};
   var label=T("",Blue,12,true);timelines.Add((t,label));
   var numbers=Check("伤害数值",true,v=>{t.ShowNumbers=v;t.InvalidateVisual();});
   timelineTools.Add(t,new(numbers));
   var header=TimelineControls(t,label,numbers);
   return TimelinePanel(t,header);
 }
 void RefreshPanelData(int skipCharts=0,int skipTables=0){
   if(result==null)return;
   foreach(var (t,_) in timelines.Skip(skipCharts)){
     t.Names=chart.Names;t.Colors=chart.Colors;t.Total=chart.Total;t.DefeatFrame=chart.DefeatFrame;t.Hits=chart.Hits;t.Bars=chart.Bars;t.Stars=chart.Stars;t.Seeds=chart.Seeds;t.Fit();
   }
   foreach(var refresh in refreshTables.Skip(skipTables))refresh();
 }
 NumericField FrameInput(){
   var n=new NumericField(current.ToString(),0,chart.Total,true,x=>Seek(int.Parse(x)),82);
   n.Preview=f=>Seek((int)f);n.Accepted=()=>chart.Focus();
   return n;
 }
 void UpdatePanels(bool seek=false){
   if(result==null){ApplyWorkspaceViews();return;}
   foreach(var a in workspace.Leaves()){
     if(a.Live?.Content is CurvePane pane)pane.ShowResult(result,current,seek);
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
     var line=t.AuraReadout;line.Inlines.Clear();BattleColors.Highlight(line.Inlines,readout);line.ToolTip=readout;
   }
   PaintAura(chart);
   foreach(var (t,l) in timelines){PaintAura(t);if(seek||t.CursorFrame!=current)t.Center(current);l.Text=$"F{current}   {current/60d:0.000} s";}
   foreach(var b in framePanels){
     if(b.Tag is NumericField f){f.Maximum=chart.Total;f.Text=current.ToString();}
     DrawFrame(b);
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
 UIElement AnalysisTable(string kind){
   DataGrid source=kind switch{"逐击伤害"=>hits,"伤害构成"=>sources,"能量与等待"=>energy,"敌人阶段"=>enemy,_=>log};
   var table=Table(source.Columns.Cast<DataGridTextColumn>().Select(c=>(c.Header.ToString(),((Binding)c.Binding).Path.Path,c.Width.IsStar?0d:PreferenceTables.OriginalWidth(source,c).Value)).ToArray());
   bool reactions=kind=="反应记录",logged=source==log;
   var search=Box("",130);search.ToolTip="查找角色、技能或事件";
   var types=Pick(reactions?["全部反应记录","草种子","草露与幻戏","星烁反应","反应触发","反应伤害"]:source==enemy?["全部记录","怪物阶段","敌人行动",EnemyChoice.Kind]:["全部事件"],0,null,128);
   var count=T("",Dim,11);
   Item[] projected=null;
   HitLens lens=null;
   if(reactions)types.ToolTip=count.ToolTip="反应触发、反应伤害和特殊机制分开记录。条数不代表触发次数。双击查看原始详情。";
   void Refresh(){
     if(result==null)return;
     var q=LogQuery(search.Text);var filter=types.SelectedIndex>0?types.SelectedItem?.ToString():null;
     bool Matches(string value)=>q==""||value.Contains(q,StringComparison.OrdinalIgnoreCase);
     if(source==hits){lens.Refresh(count);return;}
     else {
       var rows=reactions?(projected??=ReactionRows(events,chart.Hits).OrderBy(row=>row.Frame).ToArray()):logged?events:source.ItemsSource?.Cast<Item>()??Enumerable.Empty<Item>();
       table.ItemsSource=rows.Where(i=>(filter==null||i.Kind==filter)&&(Matches(i.Who+i.Kind+i.Desc+(source==enemy?i.Info:""))||i.Choice!=null&&EnemyChoice.Match(i.Choice,q))).ToList();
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
     if(batch!=null)UpdateInputReport(batch,result?["inputBatch"]);
     projected=null;
     if(logged&&!reactions){
       var old=types.SelectedItem;types.ItemsSource=eventFilter.ItemsSource;types.SelectedItem=old;if(types.SelectedIndex<0)types.SelectedIndex=0;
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
   search.TextChanged+=(_,_)=>Refresh();types.SelectionChanged+=(_,_)=>Refresh();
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
