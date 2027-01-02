namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane : Grid {
  internal readonly InteractiveDesk desk;
  readonly MainWin w;
  internal readonly InputMap map;
  internal readonly InputStrip strip;
  internal bool IsOwner=>desk.Owner==this;
  internal bool Editable=>IsOwner&&desk.Plan!=null&&!desk.Obsolete&&!desk.ReadOnly;
  internal int Slot,Member;
  internal Obj Walk,Aiming;
  internal string KeyName="";
  string arguments="";
  int repeats=1;
  int Next=>desk.Frame+1;
  int Remaining=>Math.Max(0,(desk.CutUntil>0?desk.CutUntil-1:desk.MaxFrame)-desk.Frame);
  J Team=>desk.Plan?["team"];
  readonly Border choices=Block(null,"#232931"),details=Block(null,"#20262F"),welcome=Block(null,"#181F28");
  readonly ColumnDefinition first=new(),last=new();
  readonly RowDefinition tracks=new();
  readonly StackPanel body=new();
  readonly TextBlock frame=T("F0",Green,13,true),state=T("",Blue,12,true),position=T("",Dim,11);
  readonly TextBlock banner=T("",White,12),prompt=Para(""),teamInfo=Para("");
  readonly WrapPanel command=Wrap(),tools=Wrap();
  readonly Border footer=Block(null,"#252C35");
  readonly Button play,back,forward,nextHit,readyAction,nextEvent,apply,take,undo,redo,confirm,trial,finish,saveDraft,returnToTip,settings;
  int leftState,rightState;
  bool showTracks=true;
  bool Attached,wasReady;
  int painted=-1;
  string headerState="";
  internal Vector? SketchVector {
   get{
    if(Walk!=null)return new Vector(Walk["x"].D(),Walk["y"].D())*(Walk["speed"].D()*Walk["duration"].I()/60);
    if(Aiming==null)return null;
    if(Aiming["kind"].Str() is "target" or "relative"){
     var b=Targets().FirstOrDefault(t=>t.slot==Slot).body;
     if(b==null)return null;
     var dir=TapeCanvas.Pos(TapeCanvas.Body(b))-map.Player;
     return TapeCanvas.Dir(TapeCanvas.Angle(dir)+Aiming["angle"].D())*dir.Length;
    }
    return Aiming["kind"].Str()=="auto"?null:TapeCanvas.Dir(Aiming["angle"].D())*5;
   }
  }
  static Button Tool(string text,Action cb,string hint="",bool accent=false){
   var button=Btn(text,cb,accent,string.IsNullOrEmpty(hint)?text:hint);
   button.MinHeight=26;button.MinWidth=28;button.Padding=M(8,3);button.Margin=M(1.5,1);button.FontSize=12;
   System.Windows.Automation.AutomationProperties.SetName(button,text);
   return button;
  }
  static void Current(Button button,bool on){button.Background=B(on?"#355D85":"#303944");button.Foreground=B(on?White:"#D8E0EB");}
  static void Put(Grid grid,UIElement el,int row,int col=0,int span=1){SetRow(el,row);SetColumn(el,col);SetColumnSpan(el,span);grid.Children.Add(el);}
  static TextBlock Section(string label){var text=T(label,Blue,12,true);text.Margin=new(7,11,6,5);return text;}
  static void Add(Panel container,params UIElement[] items){foreach(var i in items)if(i!=null)container.Children.Add(i);}
  static TextBlock Words(string text,string color=Dim){var t=Para(text,color);t.Margin=M(7,5);return t;}
  static NumericField NumberOf(double v,double lo,double hi,Action<double> cb,bool integral=true,double width=double.NaN)
   =>new(v.ToString("0.####",CultureInfo.InvariantCulture),lo,hi,integral,s=>cb(double.Parse(s,CultureInfo.InvariantCulture)),width);
  internal InteractivePane(MainWin owner){
   w=owner;desk=w.Interactive();map=new(this);strip=new(this);
   ClipToBounds=true;Background=B(Back);
   ColumnDefinitions.Add(first);ColumnDefinitions.Add(new());ColumnDefinitions.Add(last);
   RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new());RowDefinitions.Add(tracks);RowDefinitions.Add(new(){Height=GridLength.Auto});
   back=Tool("−1",()=>Go(desk.Frame-1),"上帧，进入回看");
   forward=Tool("+1",()=>Run(()=>desk.Play()),"推进 1 帧    →");
   nextHit=Tool("下次命中",()=>Run(()=>desk.Play(Math.Max(Remaining,1),"hit")),"包括后台命中");
   play=Tool("● 录制",TogglePlay,"空格开始或暂停，录制仅在战场获得焦点时有效");
   undo=Tool("↶",()=>Run(()=>desk.History(true)),"撤销录制或编辑    Ctrl + Z");
   redo=Tool("↷",()=>Run(()=>desk.History(false)),"重做    Ctrl + Y");
   apply=Tool("应用并模拟",()=>Run(()=>desk.Commit()),"整段应用到动作表，重新运行完整模拟",true);
   take=Tool("接管录制",Take);
   saveDraft=Tool("另存草稿…",()=>{Pause();desk.SaveCopy();},"保存后可从「方案 → 打开练习或其他方案」继续编辑",true);
   returnToTip=Tool("返回录制帧",()=>Go(desk.High),"离开回看，定位到录制进度，不自动播放");
   settings=Tool("设置",Options,"修改草稿时长、固定种子、走位和判定参数");
   finish=Tool("结束重录",FinishSection,"保留本次重录。Ctrl + Z 可撤销整段改动。",true);
   var rate=Pick(["0.25×","0.5×","1×"],2,k=>Speed=new[]{.25,.5,1d}[k],74);rate.ToolTip="模拟推进速度";
   readyAction=Tool("可接招",()=>Run(()=>desk.Play(Math.Max(Remaining,1),"ready",KeyName,Member)),"前台队员等到动作可接招，后台队员等到可以切换上场");
   nextEvent=Tool("下个事件",()=>Run(()=>desk.Play(Math.Max(Remaining,1),"event")));
   Add(command,Tool("方案 ▾",Menu),state,frame,saveDraft,returnToTip,back,forward,readyAction,nextHit,nextEvent,play,rate,undo,redo,take,finish,apply);
   Add(tools,Tool("动作",()=>ToggleSidebar(true),"选择队员和下一步动作。T 收放左栏。"),
       Tool("适配",map.Fit,"缩放到当前战场范围。"),FeedbackTool(),
       Tool("轨道",()=>{showTracks=!showTracks;ArrangePane();},"显示或隐藏底部的动作轨道。"),
       Tool("详情",()=>ToggleSidebar(false),"查看战斗状态与判定详情。N 收放右栏。"));
   var toolbar=Docked(command,right:tools);toolbar.Margin=M(4,4);
   Put(this,Block(Col(toolbar,compactHud),"#252D37"),0,0,3);Put(this,map,1,1);
   Put(this,choices,1);Put(this,details,1,2);
   trial=Tool("试算",PreviewNow,"只在独立副本上预测，不推进当前帧");
   confirm=Tool("确认",ConfirmNow,"将选择的操作写入草稿    Enter",true);
   SetupHud();
   Put(this,strip,2,0,3);
   banner.TextTrimming=TextTrimming.CharacterEllipsis;
   footer.Child=Docked(banner,left:position,right:Wrap(Tool("轨道编辑 ▾",TrackMenu),Tool("遭遇",Encounter,"对象与指定交互"),settings));Put(this,footer,3,0,3);
   Put(this,welcome,0,0,3);SetRowSpan(welcome,4);
   Loaded+=(_,_)=>Attach();
   Unloaded+=(_,_)=>Detach();
   IsVisibleChanged+=(_,_)=>{if(!IsVisible){Pause();map.Cancel();}else if(Attached){if(desk.Owner?.IsVisible!=true)Take();Refresh(true);}};
   SizeChanged+=(_,_)=>ArrangePane();
   SetupRecording();
  }
  void Attach(){
   if(Attached)return;Attached=true;desk.Sync+=Refresh;
   if(desk.Owner?.IsVisible!=true)Take();
   Refresh(true);ArrangePane();
  }
  void Detach(){
   Pause();map.Cancel();strip.Cancel();if(!Attached)return;
   Attached=false;desk.Sync-=Refresh;
   if(IsOwner){desk.Owner=null;desk.PersistIfNeeded();desk.Notice(true);}
  }
  void Take(){
   if(IsOwner)return;
   var prior=desk.Owner;
   prior?.Pause();prior?.ResetPreview();desk.Owner=this;ResetPreview();desk.Notice(true);
  }
  internal void ToggleSidebar(bool left){
   if(left){
    leftState=first.Width.Value>0?-1:1;
    if(leftState==1&&ActualWidth<760)rightState=-1;
   }else{
    rightState=last.Width.Value>0?-1:1;
    if(rightState==1&&ActualWidth<760)leftState=-1;
   }
   ArrangePane();
  }
  void ArrangePane(){
   double width=ActualWidth;
   bool l=leftState>0||leftState==0&&width>=640&&ActualHeight>=530;
   bool r=rightState>0||rightState==0&&width>=910&&ActualHeight>=530;
   if(width<760&&l&&r){if(rightState>0)l=false;else r=false;}
   first.Width=new GridLength(l?Math.Min(width*.53,Math.Clamp(width*.19,212,268)):0);
   last.Width=new GridLength(r?Math.Min(width*.53,Math.Clamp(width*.205,228,320)):0);
   choices.Visibility=l?Visibility.Visible:Visibility.Collapsed;details.Visibility=r?Visibility.Visible:Visibility.Collapsed;
   bool tiny=ActualHeight<515;
   tracks.Height=new GridLength(showTracks&&(!tiny||!l&&!r)?Math.Min(ActualHeight*.38,strip.Desired):0);
   position.Visibility=width>800?Visibility.Visible:Visibility.Collapsed;
   tools.Visibility=width>=345?Visibility.Visible:Visibility.Collapsed;
   compactHud.Visibility=(!l||width<345)&&ActualHeight>=260?Visibility.Visible:Visibility.Collapsed;
   compactName.Visibility=width>=430?Visibility.Visible:Visibility.Collapsed;
   map.InvalidateVisual();strip.InvalidateVisual();
  }
  void Welcome(){
   var plan=w.plan;if(plan==null)return;
   bool script=plan["custom"].Yes();
   var card=Col(T("交互排轴",White,24,true),Words("在二维战场试放技能，检查每个目标的命中与反应。",White),
    Section("当前方案"),Words($"{plan["title"]}   ·   {plan["duration"]} 秒   ·   {plan["targets"]} 个目标   ·   种子 {plan["fixedSeed"]?.Str()??"7741"}"),
    Wrap(Tool(script?"回放脚本":"接着当前方案",()=>Begin(w.plan),"保留当前队伍与动作",true),
      Tool("空白录制",()=>Begin(w.plan,true),"在副本中保留队伍与环境，清空动作和轨道"),Tool("打开练习 ▾",Exercises),Tool("打开回放…",PlayMovie)),
    Words(script?"自定义脚本仅可回放。空白录制不会修改原有脚本。":"草稿和已应用的方案分别保存。应用前，普通模拟和优化器仍使用原有动作。"),
    Section("使用画布"),Words("单击定方向，右键锁定目标，拖出行走路径。滚轮缩放，中键平移。确认前可修改输入。"),
    Words("按空格开始连续录制。离开战场自动暂停。"));
   if(desk.HasRecovery)Add(card,Tool("恢复上次未提交的草稿",()=>Run(desk.Restore)));
   if(desk.Busy)Add(card,Words("正在准备模拟…",Green));
   if(desk.Failure!="")Add(card,Words(desk.Failure,Gold));
   var wrap=new Border{Child=card,MaxWidth=575,Margin=M(14,16),Padding=M(19,16),BorderBrush=B(Line),BorderThickness=new(1),CornerRadius=new(6),Background=B("#222A34"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   welcome.Child=Scroll(wrap);welcome.IsHitTestVisible=!desk.Busy;
  }
  internal async void Run(Func<Task> action){
   if(!IsOwner||desk.Busy)return;
   try{await action();}catch(Exception e){desk.Message(e.Message,true);}
  }
  internal void Begin(J source,bool clear=false,bool exercise=false){
   Take();
   if(desk.Changed&&!Confirm("打开另一份录制将替换上次草稿，已应用的方案保留。"))return;
   ResetPreview();Member=clear?0:source["interactive"]?["initial"].I()??0;
   Run(async()=>{await desk.Start(source,clear,exercise);if(desk.Plan!=null){Member=desk.Plan["interactive"]?["initial"].I()??0;Refresh(true);UpdateLayout();map.Fit();map.Focus();}});
  }
  bool Confirm(string text)=>MessageBox.Show(w,text,"交互排轴",MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK;
  internal void Go(int f){if(!IsOwner||desk.Busy)return;Pause();ResetPreview();Run(()=>desk.Travel(f));}
  internal void Coordinate(Point p,Vector v,bool drag){
   position.Text=drag?$"路径 {v.Length:0.00} 米  ·  {TapeCanvas.Angle(v):0.#}°":$"X {p.X:0.00}   Y {p.Y:0.00}   ·   {TapeCanvas.Angle(v):0.#}°";
  }
  // Timed encounters keep their statistics slots after a defeat, including
  // paired enemies that can revive. Test the current frame, not a cached key.
  internal bool Defeated(int slot){
   var row=EnemyAt(slot);
   return row.At(4).Str()=="已击破"&&row.At(2).D(-1)==0;
  }
  internal IEnumerable<(int slot,J body)> Targets(bool includeDefeated=false){
   int i=0;
   foreach(var b in desk.Engine?.Head?["bodies"] as Arr??new Arr())if(b["kind"].Str()=="enemy"){
    int slot=b["slot"].I(++i);
    if(includeDefeated||!Defeated(slot))yield return (slot,b);
   }
  }
  internal string NativeName(J monster)=>w.db["monsters"].At(monster["id"].I())?["name"].Str()??"目标";
  internal string TargetName(int slot,J b){
   string label=b["name"].Str();
   if(EncounterReadout.Duck(EnemyAt(slot)))label=EnemyAt(slot)[10].Str();
   else if(EncounterReadout.Anchor(EnemyAt(slot)))label="浪涛锚定者";
   else if(label=="")label=desk.Plan["monster"] is {} monster?NativeName(monster):"木桩";
   return slot+"  "+label;
  }
  internal J EnemyAt(int slot)=>desk.Engine?.Head?["row"].At(7).At(slot-1);
  internal static string ContactLine(J h){
   var extra=h.At(8);
   string label=extra?["kind"].Str() switch{
    "duck"=>"机关承伤","shield"=>"削盾","feedback"=>extra["wave"].I()>0?"撞击返伤":"反噬",_=>""
   };
   double value=label==""?h[6].D():extra["display"].D(h[6].D());
   string title=label==""?h[2].Str():label;
   return $"#{h[5]}  {title}  {F(value,value>0&&value<1?2:0)}";
  }
  internal string TargetState(int slot){
   if(Defeated(slot))return "已击破";
   var enemy=EnemyAt(slot);var meta=enemy.At(18);
   string aura=desk.Engine?.Head?["auras"].At(slot-1).Str()??"";
   if(meta==null)return aura;
   if(EncounterReadout.Special(enemy)){
    string state=EncounterReadout.Compact(enemy);
    return aura==""?state:state+" · "+aura;
   }
   string ward=meta["ward"].Str() switch{
    "hydro"=>"水","dendro"=>"草","cryo"=>"冰","electro"=>"雷","pyro"=>"火","anemo"=>"风","geo"=>"岩",_=>""};
   string shield=enemy[3].D()>0?$"{ward}{(meta["armor"].Yes()?"甲":"盾")} {enemy[3].D():0.##}":
    meta["sharedShield"].D()>0?$"共用盾 {meta["sharedShield"].D():0.##}":"";
   return string.Join(" · ",new[]{shield,aura}.Where(s=>s!=""));
  }
  internal void Refresh(bool full=false){
   if(!Attached)return;
   bool ready=desk.Plan!=null&&desk.Engine?.Head!=null;
   welcome.Visibility=ready?Visibility.Collapsed:Visibility.Visible;
   if(!ready){
    wasReady=false;painted=-1;headerState="";hudParty=null;
    sendingNormal=null;cancelledNormal=null;NormalLine=null;
    Welcome();return;
   }
   if(!wasReady){ResetPreview();wasReady=true;full=true;Member=desk.Engine.Head["row"][0].I();strip.Reset();}
   if(FollowHudMember())full=true;
   int frameNow=desk.Frame;
   string current=desk.Obsolete?"主方案已变更 · 只读":!IsOwner?"跟随":desk.Recording?(writing?"正在录制":"回放"):desk.Busy?"重算中":desk.ReadOnly||desk.HistoryView?"回放":desk.CutUntil>0?"局部重录":"暂停编排";
   state.MaxWidth=225;state.ToolTip=desk.Plan["title"].Str()+"\n"+string.Join("、",Team.AsArray().Select((_,i)=>Card(i)))+"\n顶部结果属于主方案，应用后才重新模拟。";state.Text=current+(desk.Changed?" · "+desk.Plan["title"]+" *":"");state.Foreground=B(desk.Recording?"#FF9785":desk.Obsolete?Gold:Blue);
   frame.Text=(desk.Changed?"草稿  F":"录制  F")+frameNow+$"  /  {desk.Plan["duration"].D():0.#########} 秒";frame.ToolTip=$"{frameNow/60d:0.0000} 秒，共 {desk.MaxFrame} 帧，固定种子 {desk.Seed}";
   command.IsEnabled=!desk.Busy||desk.Recording;take.Visibility=!IsOwner?Visibility.Visible:Visibility.Collapsed;
   play.Content=desk.Recording?"Ⅱ 暂停":desk.ReadOnly||desk.HistoryView?"▶ 回放":"● 录制";
   play.IsEnabled=IsOwner&&!desk.Obsolete&&!desk.Engine.End;
   saveDraft.Visibility=IsOwner&&desk.Obsolete?Visibility.Visible:Visibility.Collapsed;
   returnToTip.Visibility=Editable&&desk.HistoryView&&!desk.Recording?Visibility.Visible:Visibility.Collapsed;
   if(returnToTip.Visibility==Visibility.Visible)returnToTip.Content=$"返回 F{desk.High}";
   settings.IsEnabled=Editable&&!desk.Busy;
   undo.IsEnabled=Editable&&desk.CanUndo&&!desk.Recording;redo.IsEnabled=Editable&&desk.CanRedo&&!desk.Recording;
   bool cutting=desk.CutUntil>0;
   finish.Visibility=IsOwner&&cutting?Visibility.Visible:Visibility.Collapsed;
   finish.IsEnabled=Editable&&!desk.Busy&&!desk.Recording;
   apply.IsEnabled=Editable&&desk.Changed&&!desk.Recording&&!cutting;
   body.IsEnabled=Editable&&!desk.Recording&&!desk.Busy&&!desk.HistoryView;
   editButtons.IsEnabled=body.IsEnabled;
   back.IsEnabled=IsOwner&&!desk.Recording&&!desk.Busy&&frameNow>0;
   forward.IsEnabled=nextHit.IsEnabled=readyAction.IsEnabled=nextEvent.IsEnabled=IsOwner&&!desk.Engine.End&&!desk.Recording&&Remaining>0;
   trial.IsEnabled=!desk.Engine.End&&KeyName!=""&&Editable&&!desk.HistoryView;
   confirm.IsEnabled=!desk.Engine.End&&Editable&&!desk.HistoryView&&(KeyName!=""||Aiming!=null||Walk!=null);
   string text=desk.Failure!=""?desk.Failure:desk.Note;
   if(desk.Obsolete&&desk.Failure=="")text=InteractiveDesk.ConflictHint;
   if(!desk.Obsolete&&desk.Failure==""&&desk.Engine.End&&desk.Engine.Head["inputCounts"] is J stats&&stats["unstarted"].I()+stats["waiting"].I()>0)
    text=$"末帧只结算已有动作 · {stats["waiting"].I()+stats["unstarted"].I()} 个输入仍待执行，可在右下角「设置」延长时长";
   if(text=="")text=desk.Recording?"WASD 移动   ·   鼠标定向   ·   空格暂停":"单击定向   ·   拖线走位   ·   右键选目标   ·   空格录制";
   if(LiveLock>0&&desk.Failure==""&&IsOwner)text=$"锁定 {LiveLock} · 右键空地解除   "+text;
   if(cutting&&desk.Failure=="")text=$"F{desk.CutFrom}–{desk.CutUntil-1} · 可重录{desk.OpenLanes}   "+text;
   banner.Text=text;banner.ToolTip=text;banner.Foreground=B(desk.Failure!=""||desk.Obsolete?Gold:Dim);
   if(full||headerState!=IsOwner.ToString()){BuildChoices();headerState=IsOwner.ToString();}
   RefreshHud();
   RefreshNormal();
   bool newSwing=shownSwings!=CurrentSwings()||normalReadoutHeader==null&&reviewMode<0&&
    desk.Engine.SkippedPerActor.GetValueOrDefault(shownNormal)>0;
   if(full||newSwing||painted!=frameNow&&(!desk.Recording||frameNow-painted>=6||frameNow<painted)){
    painted=frameNow;RefreshReadout();
   }else{
    RefreshClock(desk.Engine);
    // Keep the two totals on the exact same frame without rebuilding the pane on every click.
    if(normalReadoutHeader!=null)normalReadoutHeader.Text=NormalSummary();
   }
   map.InvalidateVisual();strip.InvalidateVisual();
  }
 }
}
