namespace Rotation;
partial class MainWin:Window {
 [STAThread] public static void Main(string[] args){
  CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
  if(args.Length==1&&args[0]=="--build-manual-index"){
    Environment.Exit(HandbookIndex.BuildBundle(args).GetAwaiter().GetResult());return;
  }
  if(args.Length==1&&args[0] is "--build-examples" or "--build-library"){
    Environment.Exit(ReleaseExport.Run(args[0]=="--build-library").GetAwaiter().GetResult());return;
  }
  if(args.Length>0&&!args.Contains("--lesson")){Environment.ExitCode=2;return;}
  Home=AboutInfo.DataDirectory;
  if(AboutInfo.Portable){
    try{
      Directory.CreateDirectory(Home);
      using var write=new FileStream(Path.Combine(Home,Guid.NewGuid().ToString("N")+".probe"),FileMode.CreateNew,
        FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
    }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
      Warn("便携版需要写入程序旁的 Data 文件夹。请将整包解压到可写目录后重试。");return;
    }
  }
  if(!PrepareLessonLaunch(args))return;
  var app=new Application();
  app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("Theme.xaml",UriKind.Relative)});
  Preferences.Start(Home,!InLesson&&Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
  PreferenceTheme.Install(app);
  app.DispatcherUnhandledException+=(_,e)=>{Warn(e.Exception.Message);e.Handled=true;};
  try{app.Run(new MainWin());}finally{ReleaseLessonHome();}
 }
 J db,plan,result,actual;
 Dictionary<string,J> people;
 new string Name(string id)=>people[id]["name"].Str();
 string ColorOf(string id)=>PreferenceTheme.NameBrush(Palette.GetValueOrDefault(people[id]["el"].Str(),White));
 string Who(int i)=>i>=0&&i<chart.Names.Length?chart.Names[i]:"系统";
 Arr Team=>plan["team"].AsArray();
 Arr Steps=>plan["steps"].AsArray();
 string SavePath=>Path.Combine(Home,"last.json");
 int current,zone=1;
 bool dirty,busy,changing;
 CancellationTokenSource cancellation;
 Stack<string> undo=new(),redo=new();
 string previous;
 double baseline=>baselineSample?.BatchDps??0;
 Border side=new(),editHost=new(),viewHost=new();
 Border rootGrid=new();
 UIElement graph;
 Timeline chart=new();
 TextBlock legend=T("",Dim,11);
 TextBlock status=T("正在读取角色与敌人数据…",Dim,12),hint=T("滚轮缩放  ·  右键平移  ·  单击定位  ·  双击看详情",Dim,12),frameLabel=T("F0",Blue,13,true);
 NumericField frameNum;
 TextBox title;
 Slider timelineSlider=new(){Minimum=0,Maximum=1320,VerticalAlignment=VerticalAlignment.Center,Margin=M(6,1)};
 Button run;
 readonly StackPanel metrics=Row();
 MainWin(){
  Title="原神排轴   /   "+AboutInfo.Badge+(AboutInfo.Portable?"   ·   便携版":"");FontFamily=new FontFamily(PreferenceTheme.FontStack);FontSize=Preferences.Current.Number("appearance.font");Background=B(Back);Foreground=B(White);
  Width=Math.Min(1580,DesktopBounds.Visible.Width);Height=Math.Min(960,DesktopBounds.Visible.Height);
  MinWidth=680;MinHeight=440;WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
  WindowState=WindowState.Maximized;
  Content=Block(status,Back,12);
  Loaded+=async(_,_)=>{
   try{
    if(!await PrepareRuntime())return;
    ReleaseStore.Recover(Home);
    db=await Bridge("catalog");manualSeed=db.Copy();BattleColors.Initialize(db);people=db["people"].AsArray().ToDictionary(v=>v["id"].Str());
    showLessonWelcome=!InLesson&&!File.Exists(SavePath);
    string startup=Preferences.Saved.Text("save.start");
    preserveLast=startup!="上次方案";
    plan=startup=="新建空白方案"?BlankPlan(Preferences.Saved):db["presets"][0].Copy();
    if(!preserveLast&&File.Exists(SavePath)){
      try{var p=J.Parse(File.ReadAllText(SavePath));await Bridge("check",p);plan=p;}
      catch(RuntimeMismatch){throw;}
      catch(Exception e){File.Copy(SavePath,SavePath+".backup",true);Warn("上次方案无法打开，已保留备份。\n"+e.Message);}
    }
    actors=new ActorLibrary(Path.Combine(Home,"characters"));await actors.Read();RefreshActors();
    ((Border)Content).Child=null;Layout();PreferenceTheme.Scale(this);AttachPreferences();Reload();
    runtimeLoaded=true;
    if(InLesson){await BeginLesson();return;}
    ShowFirstNotice();
    if(Environment.GetCommandLineArgs().Contains("--miyoushe"))OpenMiyoushe();
    await SimulateIfReady();OfferTutorials();
   }catch(OperationCanceledException)when(startupStop.IsCancellationRequested){}
   catch(Exception e){Warn("启动遇到问题\n"+e.Message);}
  };
  Closing+=(_,e)=>{
   if(!runtimeLoaded){startupStop.Cancel();return;}
   if(lessonCoach!=null&&!lessonCoach.Exiting){e.Cancel=true;lessonCoach.Pause();return;}
   if(e.Cancel||(!InLesson&&!ConfirmWorkspaceExit())){e.Cancel=true;return;}
   lessonCoach?.Dispose();
   foreach(var job in optTasks.Values.ToArray())job.Cancel();
   mcp?.Stop();SaveWorkspace();cancellation?.Cancel();if(plan!=null)Save();
  };
  PreviewKeyDown+=(_,e)=>{
   if(!runtimeLoaded)return;
   if(activeStepDrag is {} moving){moving.KeyDown(e);return;}
   if(lessonCoach?.Handle(e)==true)return;
   if(e.Handled||DockKey(e)||PreferenceKey(e)||WorkspaceKey(e))return;
   if(Handbook.Ancestor<GuideReader>(e.OriginalSource as DependencyObject)!=null&&Keyboard.Modifiers!=ModifierKeys.Shift)return;
   if(e.Key is Key.ImeProcessed or Key.DeadCharProcessed||PreferenceKeys.InputActive)return;
   if(DebugKey(e)||AreaKey(e))return;
   if(BlueprintKey(e))return;
   if(WorkspaceMatch("run",e,Key.Enter,ModifierKeys.Control)){
     e.Handled=true;if(!e.IsRepeat)ExecuteWorkspaceCommand("run");return;
   }
   if(Keyboard.FocusedElement is NumericField or GridSplitter&&e.Key is Key.Left or Key.Right)return;
   if(e.Key is Key.Left or Key.Right){Seek(current+(e.Key==Key.Left?-1:1)*(Keyboard.Modifiers==ModifierKeys.Shift?60:1));e.Handled=true;}
   if(WorkspaceMatch("undo",e,Key.Z,ModifierKeys.Control)){e.Handled=true;ExecuteWorkspaceCommand("undo");}
   else if(WorkspaceMatch("redo",e,Key.Y,ModifierKeys.Control)){e.Handled=true;ExecuteWorkspaceCommand("redo");}
  };
 }
 void Layout(){
  InitDocking();
  chart.Seek=Seek;chart.OpenHit=InspectHit;chart.Hint=s=>{hint.Text=s;hint.ToolTip=s;};
  chart.OpenEvents=rows=>Info($"F{rows[0].Frame} · {rows[0].Kind} · {rows.Length} 条",string.Join("\n\n",rows.Select(e=>e.Details)),rows[0].Frame);
  var mode=Pick(["动作 + 出伤","仅看动作","仅看出伤"],0,i=>{chart.DisplayMode=i;chart.InvalidateVisual();},119);
  frameNum=FrameInput();
  var numbers=Check("伤害数值",true,b=>{chart.ShowNumbers=b;chart.InvalidateVisual();});
  timelineTools.Add(chart,new(numbers,mode));
  var top=TimelineControls(chart,frameLabel,numbers,mode,frameNum);
  timelineSlider.ValueChanged+=(_,_)=>{if(!changing)Seek((int)Math.Round(timelineSlider.Value));};
  timelineSlider.SetResourceReference(FrameworkElement.StyleProperty,"TimelineScrubber");
  timelineSlider.IsMoveToPointEnabled=true;
  System.Windows.Automation.AutomationProperties.SetName(timelineSlider,"拖动定位");
  graph=TimelinePanel(chart,top,Docked(timelineSlider,left:T("拖动定位",Dim,11),right:legend));
  InitTabs();
  InitWorkspaceControls();
  InitWorkspace();
  BuildWorkspaceShell();
 }
 void Save(){if(!preserveLast)Atomic(SavePath,plan.ToJsonString(Pretty));}
 void Mark(){
  InputTape.Reconcile(plan);
  preserveLast=false;planRevision++;WorkPlanChanged();UpdateDecisionCells();interactive?.ChangedOutside();
  lessonCoach?.Lab?.PlanEdited();
  dirty=true;status.Text="配置已修改   ·   请重新模拟，当前结果仍对应上次运行";status.Foreground=B(Gold);
  var now=plan.ToJsonString();if(previous!=null&&now!=previous){undo.Push(previous);redo.Clear();}previous=now;
  RefreshPlanStatus();Save();
 }
 void History(bool back){
   var a=back?undo:redo;var b=back?redo:undo;if(a.Count==0)return;
   b.Push(plan.ToJsonString());plan=J.Parse(a.Pop());previous=plan.ToJsonString();Mark();Reload();
 }
 void UsePlanData(J p){planDocument++;plan=p.Copy();zone=1;Mark();Reload();}
 void Use(J p){UsePlanData(p);_=SimulateIfReady();}
 void Reload(){
  SyncActorSnapshots();
  previous=plan.ToJsonString();ReloadWorkspaceHeader();
  Sidebar();Editor();foreach(var opt in Optimizers())opt.RefreshPlan();
 }
 void Sidebar(){foreach(var holder in sidePanels)DrawSide(holder);DrawSide(side);if(workspace!=null)foreach(var p in EnemyPanes())p.Paint();}
 void RefreshSides(Border current){
   foreach(var holder in sidePanels.Append(side))if(current!=holder)DrawSide(holder);
 }
 void DrawSide(Border side){
  var p=plan;
  var col=Col(TeamHeading("队伍   "+Team.Count+" / 4",QuietAction("练度库",Accounts,"按 UID 查看已导入的角色练度",true)));
  DrawRoster(col);
  var m=p["monster"];string mon=m==null?"训练目标":db["monsters"][m["id"].I()]["name"].Str();
  var info=m==null?"无限生命":ModeName(m["difficulty"].Str())+"    "+F(m["hp"].D());
  if(p["enemyBlueprint"]?["program"] is {} target){
    mon=target["name"].Str()+" · 蓝图";info=target["scene"]!=null?"主目标 "+F(target["hp"].D())+"　·　"+p["targets"]+" 个对象":"生命值 "+F(target["hp"].D())+"　× "+p["targets"];
  }
  col.Children.Add(TeamHeading("敌人与环境",QuietAction("环境设置",EnvironmentEditor,"等级、抗性、目标位置和元素附着",true)));
  col.Children.Add(TeamChoice(mon,Blue,info,"Lv."+p["enemy"],Enemies,mon+"　·　"+info+"　·　选择敌人"));
  var behavior=QuietAction("敌人行动　·　"+BehaviorTitle(p),OpenEnemyBehavior,"行动方式、受击强度与招式一览",BehaviorMode(p)!="legacy");
  behavior.Tag="behavior.open";behavior.HorizontalAlignment=HorizontalAlignment.Stretch;behavior.Margin=M(7,3);
  col.Children.Add(behavior);
  var enemyActions=Wrap();
  enemyActions.Margin=M(5,1);
  bool encounter=p["enemyBlueprint"]?["program"]?["scene"]!=null;
  if(m==null&&!encounter)enemyActions.Children.Add(QuietAction("木桩附着",EnvironmentEditor,"木桩元素附着"));
  enemyActions.Children.Add(QuietAction(SceneGraph.Known(p)?"预览多目标版本":"遭遇设置",OpenEncounter,"对象、护盾、关系交互和升级试算",encounter||SceneGraph.Known(p)));
  enemyActions.Children.Add(QuietAction("敌人蓝图",OpenEnemyEditor,"新建、注册、导入和选择敌人蓝图",p["enemyBlueprint"]!=null||EnemyLibrary.OverlayOf(p)!=null));
  if(p["enemyBlueprint"]!=null||EnemyLibrary.OverlayOf(p)!=null)enemyActions.Children.Add(QuietAction(EnemyLibrary.OverlayOf(p)==null?"切回原敌人":"移除行动方案",()=>{EnemyLibrary.Restore(plan);EnemyChanged();}));
  col.Children.Add(enemyActions);
  if(p["polestarFrames"] is {} timer&&timer.I()!=360)
    col.Children.Add(Para($"极星辉域  ·  持续 {timer.I()} 帧（{timer.I()/60.0:0.##} 秒）",Blue));
  if(p["polestarPulseFrames"] is {} pulse&&pulse.I()!=240)
    col.Children.Add(Para($"极星辉域  ·  每 {pulse.I()} 帧结算（{pulse.I()/60.0:0.##} 秒）",Blue));
  if(m==null){
    if(p["dummyAuras"] is Arr entries)foreach(var (a,i) in entries.Take(p["targets"].I()).Select((a,i)=>(a,i))){
      var k=a["element"].Str();if(k!="")col.Children.Add(T("木桩 "+(i+1)+"   "+db["elements"][k]+" "+a["units"]+" U   "+(a["fixed"].Yes()?"持续":"开局"),Palette[k],12));
    }
  }
  var parameters=TeamHeading("模拟参数");
  parameters.ToolTip="每轮只重复循环区内的动作。到达模拟时长后停止，排轴结束后的剩余时间会继续结算后台伤害。";
  col.Children.Add(parameters);
  foreach(var (label,key) in new[]{("时长 / 秒","duration"),("循环次数","cycles"),("模拟次数","iterations"),("切人延迟 / 帧","delay")})
  {
    var field=Number(p,key,double.NaN,key!="duration",()=>{Mark();RefreshSides(side);if(key=="cycles")Editor(stepsGrid?.SelectedIndex??-1);},v=>WorkSetting(p,key,v));
    var caption=T(label,Dim,12);caption.ToolTip=label;
    var row=Docked(field,left:caption);
    row.SizeChanged+=(_,e)=>{
      if(!e.WidthChanged)return;
      double width=e.NewSize.Width,scale=Math.Max(1,PreferenceTheme.FontRatio);
      bool stack=width<151*scale;
      DockPanel.SetDock(caption,stack?Dock.Top:Dock.Left);
      caption.Width=stack?double.NaN:Math.Min(101*scale,width-76*scale);
      caption.Text=!stack&&key=="delay"&&caption.Width<86*scale?"切人 / 帧":label;
    };
    row.Margin=M(5,0);col.Children.Add(row);
  }
  var fixedSeed=Check("固定随机种子",p["fixedSeed"]!=null,v=>{
     if(v)WorkSetting(p,"fixedSeed",12345);else WorkSetting(p,"randomSeed",true);
     Mark();Sidebar();
  });
  fixedSeed.ToolTip="用于复现暴击与随机事件。时间轴展示第一个样本，平均伤害统计整个批次。优化器种子请单独设置。";
  col.Children.Add(fixedSeed);
  if(p["fixedSeed"]!=null)col.Children.Add(Labelled("种子",Number(p,"fixedSeed",double.NaN,true,()=>{Mark();RefreshSides(side);},v=>WorkSetting(p,"fixedSeed",v)),62));
  col.Children.Add(Check("计入命中停顿",p["hitlag"].Yes(),v=>{WorkSetting(p,"hitlag",v);Mark();RefreshSides(side);}));
  col.Children.Add(WorkspaceControl(Check("忽略元素爆发能量限制",p["ignore"].Yes(),v=>{WorkSetting(p,"ignore",v);Mark();RefreshSides(side);}),"plan.ignoreEnergy","忽略元素爆发能量限制"));
  var motion=Check("模拟角色强制位移",p["simulateDisplacement"]==null||p["simulateDisplacement"].Yes(),v=>{
    WorkSetting(p,"simulateDisplacement",v);Mark();RefreshSides(side);
  });
  motion.ToolTip="控制技能引起的突进、后退与瞬移。位移后留在落点，下一招可原地转向。需要时在动作中插入「回位」。\n关闭后仍保留主动绕行、手填移动距离与敌人位移。旧方案默认开启。";
  col.Children.Add(motion);
  foreach(var check in col.Children.OfType<CheckBox>())check.Margin=M(10,5);
  col.Children.Add(new Border{Height=8});
  side.Child=Scroll(col);
 }
 void SavePlan()=>SavePlanAs();
 void LoadPlan(){
  var d=new Microsoft.Win32.OpenFileDialog{Filter="排轴方案|*.json"};if(d.ShowDialog(this)==true)OpenRecentPlan(d.FileName);
 }
 bool WriteFile(string filter,string file,string data){
  var d=new Microsoft.Win32.SaveFileDialog{Filter=filter,FileName=string.Concat(file.Split(Path.GetInvalidFileNameChars()))};
  if(d.ShowDialog(this)!=true)return false;
  File.WriteAllText(d.FileName,data,new UTF8Encoding(file.EndsWith(".csv")));return true;
 }
 async Task<TraceRun> PrepareTrace(J snapshot,J data,string draft,CancellationToken token){
   var catalog=snapshot["rules"]==null?null:ruleBook?.Catalog??await RuleBook.Tool("catalog");
   var recorded=await Task.Run(()=>new TraceRun(snapshot,data,draft,catalog,token),token);
   // A pinned comparison should not retain all 10,801 panel snapshots.
   data.AsObject().Remove("trace");
   token.ThrowIfCancellationRequested();
   return recorded;
 }
 async Task Simulate(Obj capture=null,long replaySeed=0){
   if(busy||plan==null)return;
   PauseReportViews();
   busy=true;cancellation=new();RefreshPlanStatus();status.Text="模拟中…";status.Foreground=B(Blue);
   var snapshot=plan.Copy();var before=plan.ToJsonString();long document=planDocument;
   try{
     TraceRun recorded=null;
     if(capture!=null&&replaySeed>0&&snapshot["fixedSeed"]==null)snapshot["fixedSeed"]=replaySeed;
     var draft=capture!=null&&blueprints!=null?Blueprint.Serialize(blueprints.Doc):null;
     var data=await RunPlanModel(snapshot,cancellation.Token,capture);
     if(capture!=null){
       var token=cancellation.Token;
       status.Text="整理逐帧记录与节点来源…";
       recorded=await PrepareTrace(snapshot,data,draft,token);
     }
     InstallReport(snapshot,data,before,document,recorded);
   }catch(Exception e){
    if(e is RuntimeMismatch&&!cancellation.IsCancellationRequested){
     status.Text="模拟未启动   ·   请查看运行检查"+(result!=null?"   ·   保留上次结果":"");status.Foreground=B(Gold);
     ShowRuntimeHealth();return;
    }
    status.Text=cancellation.IsCancellationRequested?"本次模拟已停止":"模拟失败，请核对设置";status.Foreground=B(Gold);if(!cancellation.IsCancellationRequested)Warn(e.Message);
   }finally{busy=false;RefreshPlanStatus();cancellation.Dispose();cancellation=null;}
 }
 void Help()=>Info("排轴操作","点击任一区域左上角选择编辑器，可左右或上下拆分、关闭区域。拖动边界改大小，Ctrl + 空格最大化或还原指针下的区域。布局单独保存。Shift + B 打开蓝图编辑器。在蓝图中按 Shift + A 搜索，左键放置。把连线拖到空心 ＋ 新建接口，拖到空白处搜索兼容节点。选中节点按 Ctrl + G 成组，Tab 进入或应用返回，Esc 取消。模板「接口 · 双输出与创建 Buff」可直接试用。\n\n角色工坊的 05A 样例可编辑召唤物和独占境界。技能图按 Shift + A，在「对象与集合」中选择「召唤物与领域」。独占境界冲突时跳过这次爆发，保留资源和冷却。战斗日志点击「领域」查看原因。\n\n按 Shift + J 打开逐帧调试，点击采集。F10 单步，F11 下一事件，F8 下一帧，F5 继续，Shift 加上述按键可回看。F9 在当前指令切换断点。普通模拟关闭追踪。\n\nShift + O 将指针所在区域切换为圣遗物优化。选择副词条范围和目标，搜索后可另存候选或应用到当前排轴。\n\n在普通排轴区域按 Shift + A 可切到添加动作面板。动作编辑器的添加和插入按钮可直接打开此面板。数值框可左右拖动、点击两侧微调或单击中间输入。Shift 精调，Ctrl 按整档调整，Esc 取消。\n\n动作分为起手、循环和收尾。选择分区后添加动作，也可将选中动作移入其他区。循环次数包含第一次。时长与循环次数分别控制截止时间和动作执行次数。能量不足、冷却等待也会阻塞后续动作。\n\n时间轴上方显示动作，下方的竖线是实际命中。同帧合计，按全队峰值的平方根缩放高度。滚轮缩放，右键平移，左键定位。上下帧可按 ← →，Shift 加方向键跨一秒。双击出伤点查看单次命中详情。\n\n二维战场　Shift + V 在当前区域打开。空格播放或暂停，↑ ↓ 跳转判定，滚轮缩放，拖动平移。M 测距，N 详情，Home 全览，A 适配范围，F 跟随前台。\n\n日志顶部点击星烁，查看极星辉域的冻存和释放、星辉风旋的生成和引爆。逐帧可看剩余时间。\n\n日志顶部选择草种子，可跟踪草原核生成、转化及反应。「目标伤害」按实例、归属角色与来源拆分，单击跳到首次命中。时间轴、目标伤害和帧记录来自同一样本，顶部与伤害构成是多次运行的均值。敌人基础数值和阶段模型请分开看，阶段为近似模拟。\n\n本机练度库和自动保存目录\n"+Home);
}
