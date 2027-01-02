namespace Rotation;

partial class MainWin {
 // The clip and decoder stay on this computer. Only time-stamped observations
 // are sent to the same local analysis process used by the workbench.
 sealed partial class VideoDesk {
  internal readonly Window View;
  internal readonly Border Surface=new(){ClipToBounds=true,Background=B(PanelBg)};
  internal bool Busy=>work!=null;
  internal bool HasData=>path!=null||Observations.Count!=0;
  Obj exported;
  bool Exported(){
   if(exported==null||ReadDuration(false)<0)return false;
   return J.DeepEquals(exported,ExportEvents());
  }
  internal bool ConfirmDiscard(){
   if(Observations.Count==0||Exported())return true;
   if(Busy)return MessageBox.Show(View,"录像仍在分析，当前观察记录尚未导出。要停止并退出吗？","退出前确认",
     MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
   var answer=MessageBox.Show(View,"当前录像还有未导出的观察记录。是否先导出？\n选择“否”将放弃这页记录。",
    "保留录像记录",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
   if(answer==MessageBoxResult.No)return true;
   if(answer!=MessageBoxResult.Yes)return false;
   SaveEvents();
   return Exported();
  }
  internal void PausePreview()=>Pause();
  internal void RefreshAvailability()=>Update();
  internal void StartWithGood()=>Last=OpenGood();
  internal void Release(){
   if(closed)return;
   closed=true;work?.Cancel();Pause();player.Source=null;
  }
  internal readonly DataGrid Rows=Table(("步","Step",46),("秒","Time",79),("队员","Actor",110),("动作","Move",80),
    ("依据","Evidence",88),("状态","State",91),("草稿帧","Frame",76),("与原轴比较","Drift",0));
  internal readonly TextBox Start=Box("0",67),End=Box("120",68);
  internal readonly TextBox ReplaySeconds=Box("",45);
  internal readonly ComboBox Member;
  internal readonly CheckBox Keys=Check("识别录像按键",false,_=>{});
  internal readonly CheckBox Reference=Check("对齐当前排轴",true,_=>{});
  readonly ComboBox evidence=Pick(["可见出手","按键回显","首次命中"],0,null,104);
  internal J Result;
  internal Arr Observations=new();
  internal Task Last=Task.CompletedTask;
  readonly Func<bool> current;
  readonly string[] names;
  readonly J source;
  readonly Image player=new(){Stretch=Stretch.Uniform};
  readonly TextBlock title=T("选择本机战斗录像，或导入观察记录",White,15,true),
   hint=Para("建议选取重置后的一轮。自动识别适用于完整的电脑横屏队伍栏和 E、Q 图标。",Blue),
   info=Para("选择一条记录可回看原画面。普攻段数、长按与遮挡处需要核对。"),
   preview=Para("视频预览"),stamp=T("0.000 秒",Blue,13,true),
   status=Para("选好视频后点「扫描画面」。无需按键显示，录像留在本机。");
  readonly Slider cursor=new(){Minimum=0,Maximum=120000,IsMoveToPointEnabled=true,Margin=new Thickness(4)};
  readonly ProgressBar bar=new(){Height=3,Maximum=1,Background=B(Back),Foreground=B(Green),BorderThickness=new Thickness(0)};
  readonly Button stop,scan,refresh,save,order,report,inspect,export,confirm,remove,retime,undo,play,exclude,retries,
   calibrated,retimed,showEvidence,restart,assign,correct,trimEnd,trimBattle,nextIssue,edge,acceptGroup,markMiss;
  internal readonly ComboBox filter=Pick(["全部记录","仅看动作","仅看命中","需核对","估计起手","飘字推测","待选普攻","仅看按键","按键重叠","长按 ≥ 300 ms"],0,null,144);
  internal readonly TextBox JumpNumber=Box("",46);
  readonly Panel header,edit,jump;
  readonly Stack<ObservationSet> history=new();
  bool playing,pausedUpdate,opened,closed,adjustEnd;
  CancellationTokenSource work;
  string path;
  internal record Entry(int Index,int? Step,string Time,string Actor,string Move,string Evidence,string State,string Frame,string Drift,string Detail);
  Entry Selected=>Rows.SelectedItem as Entry;
  internal int TimeMs=>Convert.ToInt32(cursor.Value);
  bool settingDuration;
  int? ReadDuration(bool validate=true){
   string value=ReplaySeconds.Text.Trim();
   if(value.Length==0)return null;
   if(int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int n)&&n is >=5 and <=600)return n;
   if(validate)throw new InvalidDataException("复算时长请填 5 至 600 的整数秒。清空后自动计算。");
   return -1;
  }
  void SetDuration(int? value){
   settingDuration=true;
   try{ReplaySeconds.Text=value?.ToString(CultureInfo.InvariantCulture)??"";}
   finally{settingDuration=false;}
  }
  static string Seconds(int ms)=>(ms/1000d).ToString("0.000",CultureInfo.InvariantCulture);
  static int Millis(string s){
   if(!double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||!double.IsFinite(v)||v<0||v>10800)
    throw new InvalidDataException("请输入 0 至 10800 之间的秒数。");
   return Convert.ToInt32(v*1000);
  }
  internal VideoDesk(Window owner,J p,string[] labels,Func<bool> fresh,int slots=0,bool temporary=false,bool docked=false){
   if(slots is <0 or >4)throw new ArgumentOutOfRangeException(nameof(slots));
   recordingOnly=slots>0;
   if(recordingOnly)labels=Enumerable.Range(1,slots).Select(n=>"槽位 "+n).ToArray();
   source=p;names=labels;current=fresh;fromGood=temporary;
   screenOrder=Enumerable.Range(0,names.Length).ToArray();
   DescribeOrder();
   View=docked?owner:Dialog(owner,"录像转排轴",Math.Min(1230,SystemParameters.WorkArea.Width-32),Math.Min(772,SystemParameters.WorkArea.Height-46));
   if(!docked){View.MinWidth=Math.Min(932,View.Width);View.MinHeight=Math.Min(583,View.Height);}
   Member=Pick(labels.Select((s,i)=>(i+1)+"  "+s),0,null,142);
   scan=Btn("扫描画面",()=>Last=Scan(),true,"读取队伍栏、技能图标和体力弧。能读到木桩伤害时同时核对命中。重扫后可以撤销。");
   stop=Btn("停止",()=>work?.Cancel());
   refresh=Btn("复核草稿",()=>Last=Review(),true,"用当前队伍重新模拟。勾选「对齐当前排轴」时再与原轴对照。");
   save=Btn("另存时间版…",()=>Last=SaveDraft(0),false,"以观察时刻生成交互排轴，保留连点和未按时执行的尝试。");
   order=Btn("另存顺序版…",()=>Last=SaveDraft(1),false,"普通动作排轴。合并连续普攻，保留换人和输入次数，按能量和冷却排队。");
   retimed=Btn("另存校时版…",()=>Last=SaveDraft(2),true,"仅无按键画面。保留动作顺序，依模拟可执行间隔调整帧号。逐步复算通过后可另存。");
   calibrated=Btn("反向校准…",()=>{Pause();new CalibrationDesk(this).View.ShowDialog();},false,"查看可见出手到命中的时间。另选一段独立录像，验证主录像的候选值。");
   compareDamage=Btn("木桩对照…",()=>{Pause();new DamageDesk(this).View.ShowDialog();},false,"比较录像和模拟的累计伤害。选择一个区间查看队员明细，回到原片核对。");
   reliability=Btn("掉招复测…",()=>{Pause();new ReliabilityDesk(this).View.ShowDialog();},false,"换一组随机种子，同时复算校时版和顺序版。按最先受阻的步骤回看原片。");
   showEvidence=Btn("看依据",()=>{if(Selected is Entry e)Seek((Observations[e.Index]["releaseMs"]??Observations[e.Index]["observedMs"]).I());});
   restart=Btn("试从第一枪重起",()=>Last=TryHypothesis(),true);
   assign=Btn("标为首次命中…",Assign,true,"确认出伤的角色和招式。只记录命中时刻，保留原数字。");
   correct=Btn("修正动作…",Correct,false,"修正角色、招式或段数，保留录像时刻。估计起手仍是估计。");
   report=Btn("保存报告…",()=>{try{if(Result!=null&&SaveAdviceFile(View,"录像核对报告",Result))status.Text="已导出对照报告。";}catch(Exception ex){status.Text=ex.Message;}});
   inspect=Btn("定位疑点",Inspect,false,"定位优先核对的第一处疑点。");
   nextIssue=Btn("下一处",NextIssue,false,"按优先级逐处查看疑点。再点一次可回到第一处。");
   edge=Btn("区间末尾",JumpEdge,false,"切换到这处疑点的另一端。保留当前选中的观察。");
   markMiss=Btn("确认未出手",()=>Last=ToggleMiss(),false,"核对原片后，标明这次点按战技确实未出手。缺少图标反馈时请先排除遮挡和连续按键。保留原输入。");
   acceptGroup=Btn("试采这组",()=>Last=TryNormals(),false,"仅将这组已观测的普攻候选放入录像草稿复算，保留原排轴。可用撤销恢复。");
   retries=Btn("暂忽略连点",()=>Last=TrimRetries(),false,"只忽略 235 毫秒内重复、没有关联画面且模拟未执行的按键。观察仍保留，可撤销。");
   trimEnd=Btn("暂忽略计时后动作",()=>Last=TrimEnd(),false,"从木桩计时持续归零的第一帧起忽略后续动作和出伤。保留原观察，可撤销。");
   trimBattle=Btn("只取计时段",()=>Last=TrimBattle(),true,"忽略首招之前和计时归零后的观察，再按木桩时长校时。原观察可撤销恢复。");
   export=Btn("导出记录…",SaveEvents);
   confirm=Btn("采用",()=>Mark("include",true));
   exclude=Btn("忽略",()=>Mark("include",false));
   retime=Btn("移到当前帧",()=>Mark("ms",TimeMs));
   remove=Btn("删除",()=>Mark("delete",null));
   undo=Btn("撤销",Undo);
   play=Btn("播放",Toggle);
   Keys.ToolTip="可选。适用于 16∶9 录像右上角或左下角带青绿色亮键的键鼠面板。只读录像内的战斗键，连点逐次记录，选中后可跳到松开画面。";
   Reference.IsChecked=Reference.IsEnabled=!recordingOnly&&p["steps"] is Arr actions&&actions.Count>0;
   Reference.ToolTip="取消勾选后，复核只使用队伍、环境和录像记录。现有动作不参与对齐。";
   Reference.Click+=(_,_)=>{Result=null;Render(Selected?.Index??0);};
   var import=Btn("导入记录…",Import);
   for(Window w=owner;w!=null;w=w.Owner)if(w is MainWin main){host=main;break;}
   provide=Btn("供 MCP 分析",Provide,false,"将已复核的动作、时间与可见木桩读数留给当前会话。录像、文件名、路径和手写备注不会提供。更换会话或修改方案后失效。");
   var mapOrder=Btn("录像队序…",OrderDialog);
   var good=Btn("从 GOOD 组队…",()=>Last=OpenGood(),false,"临时读取本机 GOOD。识别战斗区间开头的队员名，选用对应武器和圣遗物。不会导入练度库。");
   if(fromGood||host==null){good.IsEnabled=false;good.Visibility=Visibility.Collapsed;}
   var slotsOnly=Btn("只记槽位…",()=>{Pause();CaptureSlots(View,source,current);},false,"暂时没有对应队伍时先按槽位记录，再到配好的方案里导入。");
   if(fromGood){
    if(!docked)View.Title="录像转排轴 · GOOD 临时队伍";
    slotsOnly.Visibility=Reference.Visibility=Visibility.Collapsed;
   }
   if(recordingOnly){
    if(!docked)View.Title="录像转排轴 · 只记槽位";
    Rows.Columns[0].Visibility=Visibility.Collapsed;
    foreach(var c in Rows.Columns.Skip(6))c.Visibility=Visibility.Collapsed;
    foreach(var c in new UIElement[]{import,mapOrder,slotsOnly,Reference,refresh,calibrated,inspect,report,order,retimed,save})
     c.Visibility=Visibility.Collapsed;
   }
   var open=Btn("打开录像…",Open,true,"选择本机录像。");
   var setStart=Btn("设为起点",()=>Start.Text=Seconds(TimeMs));
   var setEnd=Btn("设为终点",()=>End.Text=Seconds(TimeMs));
   if(!docked){
     header=Col(Docked(title,right:Row(Keys,open,good,import)),
       Wrap(T("区间 / 秒"),Start,setStart,T("—"),End,setEnd,T("复算 / 秒"),ReplaySeconds,Reference,scan,refresh,calibrated,compareDamage,reliability),
       Docked(lineup,right:Row(provide,mapOrder,slotsOnly)));
   }else{
     var commands=host.LibraryMenus("video",
       ("文件",[LibraryCommand.From(good),LibraryCommand.From(import),LibraryCommand.From(export),LibraryCommand.From(report)]),
       ("队伍",[LibraryCommand.From(mapOrder),LibraryCommand.From(slotsOnly),LibraryCommand.From(provide)]),
       ("区间",[LibraryCommand.From(setStart),LibraryCommand.From(setEnd),LibraryCommand.From(trimBattle),LibraryCommand.From(trimEnd)]),
       ("校准",[LibraryCommand.From(calibrated),LibraryCommand.From(compareDamage),LibraryCommand.From(reliability)]));
     header=Col(Wrap(commands,open,scan,refresh,Keys,Reference),
       Wrap(T("区间 / 秒"),Start,T("—"),End,T("复算 / 秒"),ReplaySeconds),
       Docked(title,right:lineup));
     lineup.MaxWidth=380;lineup.TextTrimming=TextTrimming.CharacterEllipsis;
     lineup.TextWrapping=TextWrapping.NoWrap;
   }
   var top=Block(Col(header,Docked(status,right:stop),bar),PanelBg,docked?4:9);
   preview.HorizontalAlignment=HorizontalAlignment.Center;preview.VerticalAlignment=VerticalAlignment.Center;
   var panel=new Grid{Background=B("#101318"),ClipToBounds=true,MinHeight=110};
   panel.Children.Add(player);panel.Children.Add(preview);
   recent=Btn("出伤登记…",OpenLog,false,"按木桩「近期出伤顺序」的换行画面逐条核对。可对照累计计数并补记首次命中。");
   var transport=Col(Playback(),cursor,Wrap(play,Btn("−1 帧",()=>Step(-1),false,"回看上一帧原片"),Btn("+1 帧",()=>Step(1),false,"查看下一帧原片"),stamp,recent));
   Button Add(string name,string key,bool hold=false)=>Btn(name,()=>Insert(key,hold));
   edit=Col(Wrap(T("补记",White,14,true),Member,evidence),
    Wrap(Add("切人","swap"),Add("普攻","attack"),Add("战技","skill"),Add("长按 E","skill",true),Add("爆发","burst")),
    Wrap(Add("重击","charge"),Add("冲刺","dash"),Add("跳跃","jump"),Add("待核对","unknown")),
    Para(recordingOnly?"选择录像中的位置。暂时只记录通用动作，导入方案后可复核。":"请选择对应角色。未确认的低置信动作、命中与图标就绪只留作证据。"));
   var left=Block(Docked(panel,bottom:Col(transport,edit)),Back,9);
   JumpNumber.ToolTip="输入录像草稿的步号，按回车回看这一招。连续普攻逐次编号。";
   JumpNumber.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;JumpStep();}};
   jump=Row(JumpNumber,Btn("按步定位",JumpStep,false,JumpNumber.ToolTip.ToString()));
   var reviewActions=docked?
     Wrap(host.LibraryMenus("video.review",
       ("核对",[LibraryCommand.From(edge),LibraryCommand.From(acceptGroup),LibraryCommand.From(markMiss),LibraryCommand.From(showEvidence),LibraryCommand.From(restart)]),
       ("编辑",[LibraryCommand.From(assign),LibraryCommand.From(correct),LibraryCommand.From(retime),LibraryCommand.From(remove),LibraryCommand.From(retries)])),
       inspect,nextIssue,confirm,exclude,undo):
     Wrap(inspect,nextIssue,edge,acceptGroup,markMiss,showEvidence,restart,assign,correct,confirm,exclude,retime,remove,retries,trimBattle,trimEnd,undo);
   var right=Docked(Rows,Block(docked?Col(Wrap(filter,jump),hint):Docked(hint,right:Col(filter,jump)),Back,docked?4:9),
     Block(Col(reviewActions,new ScrollViewer{Content=info,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=74}),PanelBg,docked?4:9));
   if(docked){
     var grid=Split(true,left,right,.40,0,0);
     var divider=grid.Children.OfType<GridSplitter>().Single();
     int page=0;
     Button previewTab=null,dataTab=null;
     bool narrow=false;
     previewTab=Btn("画面",()=>Show(0),true,"预览和补记录像。");
     dataTab=Btn("记录",()=>Show(1),false,"核对动作与伤害记录。");
     var tabs=Row(previewTab,dataTab);
     GridLength share=grid.ColumnDefinitions[0].Width;
     void Show(int index){
       page=index;
       if(!narrow)return;
       if(index==1)Pause();
       grid.ColumnDefinitions[0].Width=new GridLength(index==0?1:0,GridUnitType.Star);
       grid.ColumnDefinitions[2].Width=new GridLength(index==1?1:0,GridUnitType.Star);
       MainWin.Display(left,index==0);MainWin.Display(right,index==1);
       previewTab.Background=B(index==0?"#396AA3":Bar);dataTab.Background=B(index==1?"#396AA3":Bar);
     }
     void Layout(){
       double width=UiUnits(Surface.ActualWidth);
       bool stack=width<852;
       MainWin.Display(tabs,stack);MainWin.Display(divider,!stack);
       MainWin.Display(lineup,width>=682);
       grid.ColumnDefinitions[1].Width=new GridLength(stack?0:5);
       if(stack!=narrow){
         if(stack)share=grid.ColumnDefinitions[0].Width;
         narrow=stack;
         if(stack){
           grid.ColumnDefinitions[0].MinWidth=grid.ColumnDefinitions[2].MinWidth=0;
           Show(page);
         }else{
           MainWin.Display(left,true);MainWin.Display(right,true);
           grid.ColumnDefinitions[0].Width=share;
           grid.ColumnDefinitions[2].Width=new GridLength(Math.Max(.2,1-share.Value),GridUnitType.Star);
         }
       }
       if(!stack){
         grid.ColumnDefinitions[0].MinWidth=310;grid.ColumnDefinitions[2].MinWidth=390;
       }
     }
     Surface.SizeChanged+=(_,_)=>Layout();Surface.Loaded+=(_,_)=>Layout();
     var bottom=Wrap(tabs,recordingOnly?export:save,order,retimed);
     Surface.Child=Docked(grid,top,Block(bottom,PanelBg,4));
   }else Surface.Child=Docked(Split(true,left,right,.37,312,448),top,
     Block(Docked(Para(fromGood?"临时队伍仅在此窗口有效。请另存并打开方案后再供 MCP 分析。":recordingOnly?"先导出记录，再在配好队伍的方案中导入。":"保留原方案。时间版保留观测，顺序版自动排队，校时版逐步复算。"),right:Row(export,report,save,order,retimed,Btn("关闭",View.Close))),PanelBg,9));
   filter.SelectionChanged+=(_,_)=>Render(Selected?.Index??0);
   cursor.ValueChanged+=(_,_)=>{
    stamp.Text=Seconds(TimeMs)+" 秒";
    AtTime(TimeMs);
    if(!pausedUpdate&&path!=null)PreviewTask=Display(false);
   };
   End.TextChanged+=(_,_)=>adjustEnd=false;
   ReplaySeconds.ToolTip="指定 5 至 600 秒，开头只有自动识别的初始前台时从同角色的首招候选算起。已有按键、切人或手工记录时保留草稿起点。留空时使用已选木桩计时，或按末步另留约 3 秒。";
   ReplaySeconds.TextChanged+=(_,_)=>{
    if(settingDuration||work!=null||closed)return;
    if(Result!=null){Result=null;Render(Selected?.Index??0);}
    else Update();
    status.Text=ReadDuration(false)==-1?"复算时长需为 5 至 600 的整数秒，留空自动计算。":
     Observations.Count>0?"复算时长已变更。点「复核草稿」即可重新计算，无需重扫录像。":"区间只决定扫描哪些画面。复算按首招或已记录的起点计时。";
   };
   Rows.SelectionChanged+=(_,_)=>Select();
   if(!docked){View.Content=Surface;View.Closed+=(_,_)=>Release();}
   else Surface.Unloaded+=(_,_)=>Pause();
   Update();
  }
  static BitmapSource Snapshot(BattleVideoReader.Frame frame,int width=896){
   int w=Math.Min(width,frame.Width),h=Math.Max(1,w*frame.Height/frame.Width);
   var pixels=new int[w*h];
   for(int y=0;y<h;y++){
    int sourceY=y*frame.Height/h;
    for(int x=0;x<w;x++){
     var (r,g,b)=frame.Color(x*frame.Width/w,sourceY);
     pixels[y*w+x]=(r<<16)|(g<<8)|b;
    }
   }
   var bmp=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,pixels,w*4);bmp.Freeze();return bmp;
  }
  internal bool HasFrame=>player.Source!=null;
  internal Task PreviewTask=Task.CompletedTask;
  CancellationTokenSource video;
  readonly SemaphoreSlim decoder=new(1,1);
  // Use the scanner's decoder for preview as well. A Windows installation
  // without the optional Media Player can still play and seek H.264 footage.
  async Task Display(bool run){
   Pause();
   if(path==null||closed)return;
   var file=path;shownMs=-1;
   using var cts=new CancellationTokenSource();video=cts;
   var token=cts.Token;
   playing=run;play.Content=run?"暂停":"播放";
   if(!run){
    preview.Text="正在定位 "+Seconds(TimeMs)+" 秒…";preview.Visibility=Visibility.Visible;
    player.Opacity=.36;
   }
   int start=Math.Max(0,TimeMs-1),duration=0;
   try{
    if(!run)await Task.Delay(65,token);
    await decoder.WaitAsync(token);
    try{
     var clock=new Stopwatch();
     int first=0;
     await Task.Run(()=>BattleVideoReader.Read(file,start,Math.Min(start+600000,10800000),run?67:1,f=>{
      token.ThrowIfCancellationRequested();
      var bitmap=Snapshot(f);
      if(!clock.IsRunning){clock.Start();first=f.Ms;}
      if(run){
       int delay=Math.Clamp(f.Ms-first-(int)clock.ElapsedMilliseconds,0,500);
       if(delay>0&&token.WaitHandle.WaitOne(delay))token.ThrowIfCancellationRequested();
      }
      View.Dispatcher.InvokeAsync(()=>{
       if(closed||cts!=video)return;
       preview.Visibility=Visibility.Collapsed;player.Opacity=1;player.Source=bitmap;shownMs=f.Ms;
       pausedUpdate=true;
       try{
        if(duration>0){
         opened=true;cursor.Maximum=Math.Max(1,duration-1);
         if(adjustEnd)End.Text=Seconds(Math.Min(600000,duration));
        }
        if(run)cursor.Value=f.Ms;
       }finally{pausedUpdate=false;}
       stamp.Text=Seconds(TimeMs)+" 秒";
       stamp.ToolTip="画面时间 "+Seconds(f.Ms)+" 秒";
      },DispatcherPriority.Background,token).Task.GetAwaiter().GetResult();
     },token,ms=>duration=ms,run?int.MaxValue:1),token);
    }finally{decoder.Release();}
   }catch(Exception ex){
    if(closed||cts!=video||token.IsCancellationRequested)return;
    player.Source=null;preview.Visibility=Visibility.Visible;preview.Text="此处无法预览。"+ex.Message;
   }finally{if(video==cts){video=null;playing=false;play.Content="播放";}}
  }
  void Pause(){
   video?.Cancel();video=null;stepping=false;pendingStep=0;playing=false;play.Content="播放";
  }
  void Toggle(){
   if(path==null)return;
   if(playing){Pause();return;}
   if(cursor.Value>=cursor.Maximum-76)Seek(0);
   PreviewTask=Display(true);
  }
  internal void Seek(double ms){
   Pause();if(!opened)cursor.Maximum=Math.Max(cursor.Maximum,ms);
   double val=Math.Clamp(ms,0,cursor.Maximum);
   if(val==cursor.Value&&path!=null)PreviewTask=Display(false);
   else cursor.Value=val;
  }
  void Open(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择战斗录像",Filter="本机视频|*.mp4;*.mov;*.mkv;*.m4v;*.wmv;*.avi"};
   if(dialog.ShowDialog(View)!=true)return;
   try{Load(dialog.FileName);}catch(Exception ex){status.Text=ex.Message;}
  }
  internal void Load(string file){
   if(!Path.IsPathFullyQualified(file)||new Uri(file).IsUnc||!File.Exists(file))throw new InvalidDataException("请使用本机录像。");
   string identity=FileCode(file);
   if(Observations.Count>0&&MessageBox.Show(View,"打开另一段录像会清除当前窗口的观察记录。已导出的文件会保留。","打开录像",
     MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;
   Pause();opened=false;neighbourhood=[];player.Source=null;path=file;title.Text=Path.GetFileName(path);
   pausedUpdate=true;cursor.Maximum=120000;cursor.Value=0;pausedUpdate=false;Start.Text="0";End.Text="120";adjustEnd=true;
   logTurns=[];history.Clear();Observations=new();Result=null;Rows.ItemsSource=null;bar.Value=0;JumpNumber.Clear();SetDuration(null);
   SetPlayback();
   validation=clock=validationClock=damageTotals=null;validationName="";clipCode=identity;validationCode=null;filter.SelectedIndex=0;
   localFiles.Clear();localFiles[identity]=file;
   Update();status.Text="检查录像中的队伍顺序，设定战斗区间后扫描。一次最长 600 秒。";
   hint.Text="先核对录像队序。未打开按键识别时，只使用战斗画面。可手动补记遮挡的动作。";
   preview.Text="正在载入预览…";preview.Visibility=Visibility.Visible;
   PreviewTask=Display(false);
  }
  void Import(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择按时间排列的观察记录",Filter="观察记录|*.json"};
   if(dialog.ShowDialog(View)!=true)return;
   try{
    var imported=ReadEvents(View,dialog.FileName);
    if(imported==null)return;
    Last=ImportEvents(imported);
   }catch(Exception ex){status.Text=ex.Message;}
  }
  void Update(){
   bool idle=work==null&&!closed,any=Observations.Count>0;
   UpdateRecording(idle);
   recent.Visibility=path!=null&&logTurns.Length>0?Visibility.Visible:Visibility.Collapsed;
   recent.Content="出伤登记 "+logTurns.Length+"…";recent.IsEnabled=idle;
   header.IsEnabled=edit.IsEnabled=idle;stop.IsEnabled=work!=null;
   play.IsEnabled=path!=null;scan.IsEnabled=path!=null&&current();refresh.IsEnabled=any&&current();undo.IsEnabled=idle&&history.Count>0;
   export.IsEnabled=idle&&any;
   inspect.IsEnabled=idle&&(Result?["summary"]?["video"]?["inspect"]!=null||Checkpoints?.Count>0);
   UpdateIssue(idle);
   int repeated=Result?["summary"]?["video"]?["retries"].I()??0;
   retries.IsEnabled=idle&&repeated>0;retries.Visibility=repeated>0?Visibility.Visible:Visibility.Collapsed;
   retries.Content="暂忽略连点 "+repeated;
   int tail=Result?["summary"]?["video"]?["afterTimer"].I()??0;
   trimEnd.IsEnabled=idle&&tail>0&&current();trimEnd.Visibility=tail>0?Visibility.Visible:Visibility.Collapsed;
   trimEnd.Content="暂忽略计时后 "+tail+" 步";
   var battle=Result?["summary"]?["video"]?["timer"]?["battle"];
   bool canCut=battle!=null&&(!battle["applied"].Yes()||ReadDuration(false)!=null);
   trimBattle.IsEnabled=idle&&canCut&&current();trimBattle.Visibility=canCut?Visibility.Visible:Visibility.Collapsed;
   if(canCut)trimBattle.Content="只取计时段 "+battle["duration"].I()+" 秒";
   order.IsEnabled=idle&&Result?["summary"]?["video"]?["editor"]?["steps"].I()>0&&current();
   calibrated.IsEnabled=idle&&Result!=null&&any&&current();
   compareDamage.Visibility=!recordingOnly&&Result?["summary"]?["video"]?["damage"]!=null?Visibility.Visible:Visibility.Collapsed;
   compareDamage.IsEnabled=calibrated.IsEnabled;
   var v=Result?["summary"]?["video"];
   reliability.Visibility=!recordingOnly&&v?["retimed"] is Obj fitData&&fitData["formChanges"].I()==0&&
    v["afterTimer"].I()==0?Visibility.Visible:Visibility.Collapsed;
   reliability.IsEnabled=calibrated.IsEnabled;
   filter.IsEnabled=idle&&any;
   jump.IsEnabled=idle;
   jump.Visibility=!recordingOnly&&v?["steps"].I()>0?Visibility.Visible:Visibility.Collapsed;
   retimed.IsEnabled=idle&&Result?["summary"]?["video"]?["retimed"]?["steps"].I()>0&&current();
   retimed.Visibility=recordingOnly||Result?["summary"]?["video"]?["inputs"].I()>0?Visibility.Collapsed:Visibility.Visible;
   if(Result?["summary"]?["video"]?["retimed"] is Obj fit)
    retimed.ToolTip=(Result?["summary"]?["video"]?["review"]?["text"].Str()??"")+"已执行 "+fit["executed"]+" 步，最大移动 "+fit["maxShift"]+" 帧，段数不符 "+fit["formChanges"]+" 步，时差偏大 "+fit["reviewShifts"]+" 步。"+
     (fit["energyWaits"] is Arr waits&&waits.Count>0?"其中有 "+waits.Count+" 步等待能量，换种子后请复算。":"");
   else retimed.ToolTip="仅用于没有按键输入的录像，按当前队伍重新模拟。校时失败时请核对漏招、能量和冷却。";
   if(Result?["summary"]?["video"]?["editor"] is Obj seq)
    order.ToolTip="共 "+seq["steps"]+" 行，模拟执行 "+seq["executed"]+" 次，受阻 "+seq["blocked"]+
     " 次，未请求 "+seq["unrequested"]+" 行。连点也保留，检查后另存。";
   report.IsEnabled=idle&&Result!=null&&current();
   bool selected=idle&&Selected!=null;
   assign.Visibility=selected&&Observations.At(Selected.Index)?["kind"].Str()=="damage"?Visibility.Visible:Visibility.Collapsed;
   correct.Visibility=selected&&Observations.At(Selected.Index)?["key"].Str()!="unknown"?Visibility.Visible:Visibility.Collapsed;
   var evidence=selected?Observations.At(Selected.Index):null;
   showEvidence.Content=evidence?["releaseMs"]!=null?"看松开":"看依据";
   showEvidence.Visibility=(evidence?["releaseMs"]??evidence?["observedMs"])!=null?Visibility.Visible:Visibility.Collapsed;
   var suggestion=selected?Result?["rows"].At(Selected.Index):null;
   bool marked=selected&&Observations.At(Selected.Index)?["confirmedMiss"].Yes()==true;
   markMiss.Visibility=marked||suggestion?["canMarkMiss"].Yes()==true?Visibility.Visible:Visibility.Collapsed;
   markMiss.IsEnabled=idle&&current();markMiss.Content=marked?"撤掉未出手标记":"确认未出手";
   bool active=selected&&Observations.At(Selected.Index)?["restart"].Yes()==true;
   bool extra=suggestion?["hypothesis"]?["field"].Str()=="include";
   restart.Visibility=active||extra||suggestion?["restartGap"].I()>0&&suggestion["formMismatch"].Yes()&&Result["summary"]["video"]["inputs"].I()==0?Visibility.Visible:Visibility.Collapsed;
   restart.Content=active?"撤掉重起假设":extra?"试采第四枪":"试从第一枪重起";
   restart.ToolTip=active?"撤掉本步假设并复算。":suggestion?["hypothesis"]?["detail"].Str()??
    "仅本次按两次起手相隔 "+suggestion?["restartGap"]+" 帧试算，不改变其他连段，也不添加冲刺或切人。";
   confirm.Visibility=extra?Visibility.Collapsed:Visibility.Visible;
   remove.IsEnabled=retime.IsEnabled=exclude.IsEnabled=selected;
   confirm.IsEnabled=selected&&evidence?["key"].Str()!="unknown"&&evidence?["cue"].Str()!="toggle"&&evidence?["clippedStart"].Yes()!=true&&
    Observations.At(Selected.Index)?["kind"].Str() is not ("ready" or "hit" or "gap");
   save.IsEnabled=idle&&Result?["summary"]?["video"]?["steps"].I()>0&&Result["summary"]["video"]["notExecuted"]!=null&&current();
  }
  async Task TryHypothesis(){
   if(work!=null||Selected is not Entry row||!current())return;
   int i=row.Index;
   var next=Observations.Copy().AsArray();
   bool extra=Result?["rows"].At(i)?["hypothesis"]?["field"].Str()=="include";
   if(extra)next[i]["include"]=true;
   else if(next[i]["restart"].Yes())next[i].AsObject().Remove("restart");
   else next[i]["restart"]=true;
   var before=Result?["summary"]?["video"]?["retimed"];
   await Review(next);
   if(!ReferenceEquals(Observations,next)||closed)return;
   FocusEvent(i+1);
   if(before!=null&&Result?["summary"]?["video"]?["retimed"] is Obj after)
    status.Text=(extra?"已试采第四枪，可点撤销恢复":next[i]["restart"].Yes()?"本步试从第一枪重起":"已撤掉重起假设")+"。段数不符 "+before["formChanges"]+" → "+after["formChanges"]+
      " 步，最大调整 "+before["maxShift"]+" → "+after["maxShift"]+" 帧。原轴和默认连段均保留。";
  }
  internal async Task TrimRetries(){
   if(work!=null||Result==null||!current())return;
   var next=Observations.Copy().AsArray();
   foreach(var r in Result["rows"].AsArray().Where(r=>r["retry"].Yes()))next[r["event"].I()-1]["include"]=false;
   await Review(next);
  }
  internal async Task TrimBattle(){
   if(work!=null||!current()||Result?["summary"]?["video"]?["timer"]?["battle"] is not Obj battle)return;
   int start=battle["startMs"].I(),stop=battle["endMs"].I();
   var next=Observations.Copy().AsArray();
   foreach(var e in next)if(e["ms"].I()<start||e["ms"].I()>=stop)e["include"]=false;
   // Explicitly choosing the recorded interval replaces a manual duration.
   // Process applies this only on success and preserves the override in undo.
   await ImportEvents(new(next,clipCode,validation,validationCode,validationName,
    Clock:clock,ValidationClock:validationClock,Totals:damageTotals));
  }
  internal async Task TrimEnd(){
   if(work!=null||Result==null||!current())return;
   var next=Observations.Copy().AsArray();
   foreach(var r in Result["rows"].AsArray().Where(r=>r["afterTimer"].Yes()))next[r["event"].I()-1]["include"]=false;
   await Review(next);
  }
  void Inspect(){
   if(Result?["summary"]?["video"]?["inspect"] is not Obj target){NextIssue();return;}
   FocusEvent(target["event"].I());
   Seek(target["ms"].I());
  }
  Arr Checkpoints=>Result?["summary"]?["video"]?["checkpoints"] as Arr;
  J CurrentIssue{
   get{
    if(Selected is not Entry row||Checkpoints is not Arr all)return null;
    int id=Result["rows"].At(row.Index)?["checkpoint"].I()??0;
    return id>0?all.FirstOrDefault(x=>x["event"].I()==id):null;
   }
  }
  string IssueText(J issue){
   int index=Checkpoints.IndexOf(issue);
   int from=issue["fromMs"].I(),to=issue["toMs"].I();
   return (index+1)+" / "+Checkpoints.Count+"   "+issue["category"].Str()+"   "+Seconds(from)+
    (to>from?"–"+Seconds(to):"")+" 秒    "+issue["reason"].Str();
  }
  void UpdateIssue(bool idle){
   var all=Checkpoints;var issue=CurrentIssue;
   nextIssue.Visibility=all?.Count>1?Visibility.Visible:Visibility.Collapsed;
   nextIssue.IsEnabled=idle;
   nextIssue.Content=issue!=null?"下一处 "+(all.IndexOf(issue)+1)+"/"+all.Count:"查看 "+(all?.Count??0)+" 处";
   edge.Visibility=issue!=null&&issue["toMs"].I()>issue["fromMs"].I()?Visibility.Visible:Visibility.Collapsed;
   edge.IsEnabled=idle;
   edge.Content="切换两端";
   var list=issue?["events"] as Arr;
   acceptGroup.Visibility=list?.Count>=3?Visibility.Visible:Visibility.Collapsed;
   acceptGroup.IsEnabled=idle&&current();acceptGroup.Content="试采 "+list?.Count+" 次普攻";
  }
  void NextIssue(){
   if(work!=null||Checkpoints is not {Count:>0} all)return;
   int index=CurrentIssue is J currentItem?all.IndexOf(currentItem):-1;
   var item=all[(index+1)%all.Count];
   FocusEvent(item["event"].I());Seek(item["fromMs"].I());
  }
  void JumpEdge(){
   if(work!=null||CurrentIssue is not J item)return;
   int from=item["fromMs"].I(),to=item["toMs"].I();
   Seek(Math.Abs(TimeMs-from)<=Math.Abs(TimeMs-to)?to:from);
  }
  internal async Task ToggleMiss(){
   if(work!=null||Selected is not Entry row||!current())return;
   int i=row.Index;
   var next=Observations.Copy().AsArray();
   if(next[i]["confirmedMiss"].Yes())next[i].AsObject().Remove("confirmedMiss");
   else if(Result?["rows"]?.At(i)?["canMarkMiss"].Yes()==true)next[i]["confirmedMiss"]=true;
   else return;
   await Review(next);
   if(!closed&&ReferenceEquals(Observations,next))FocusEvent(i+1);
  }
  internal async Task TryNormals(){
   if(work!=null||!current()||CurrentIssue is not J issue||issue["events"] is not Arr ids||ids.Count is <3 or >6)return;
   var next=Observations.Copy().AsArray();
   for(int i=0;i<ids.Count;i++){
    int n=ids[i].I()-1;
    if(n<0||n>=next.Count||next[n] is not Obj e||e["key"].Str()!="attack"||e["cue"].Str()!="normal"+(i+1)||
       e["source"].Str()!="floating"||e["include"]!=null||e["slot"].I()!=issue["slot"].I()||
       e["confidence"].Str()!="low"||e["observedMs"].I()<=e["ms"].I()||e["kind"].Str()!="estimate")return;
    e["include"]=true;
   }
   int before=Result["summary"]["video"]["steps"].I();
   await Review(next);
   if(closed||!ReferenceEquals(next,Observations)||Result==null)return;
   FocusEvent(ids[0].I());
   var after=Result["summary"]["video"];
   int added=after["steps"].I()-before;
   status.Text="试采 "+ids.Count+" 次普攻，草稿增加 "+added+" 步。"+
    (added==ids.Count?"请核对段数与出手。":"有动作未能进入草稿，请核对帧冲突。")+"可撤销，原排轴未修改。";
  }
  void JumpStep(){
   if(work!=null||Result?["rows"] is not Arr records)return;
   int count=Result["summary"]["video"]["steps"].I();
   if(!int.TryParse(JumpNumber.Text,out int step)||step<1||step>count||
      records.FirstOrDefault(r=>r["draftStep"].I()==step) is not J target){
    status.Text="请输入 1 至 "+count+" 之间的录像步号。连续普攻按每次出手编号。";
    JumpNumber.SelectAll();return;
   }
   FocusEvent(target["event"].I());
   status.Text="录像第 "+step+" 步，原片 "+Seconds(target["ms"].I())+" 秒。";
   JumpNumber.SelectAll();
  }
  void FocusEvent(int number){
   if(number<1||number>Observations.Count)return;
   filter.SelectedIndex=0;
   if(Rows.Items.OfType<Entry>().FirstOrDefault(r=>r.Index==number-1) is not Entry row)return;
   if(ReferenceEquals(Rows.SelectedItem,row))Seek(Observations[number-1]["ms"].I());
   else Rows.SelectedItem=row;
   Rows.ScrollIntoView(row);
  }
  void Select(){
   if(Selected is Entry r){
    var e=Observations.At(r.Index);
    if(e==null)return;
    info.Text=r.Detail;
    if(CurrentIssue is J issue)info.Text=IssueText(issue)+"\n"+info.Text;
    JumpNumber.Text=r.Step?.ToString()??"";
    if(e["slot"].I()>0)Member.SelectedIndex=e["slot"].I()-1;
    if(!tracking)Seek(e["ms"].I());
   }else info.Text="选中记录可回看画面。更改后点「复核草稿」。";
   Update();
  }
  static string Move(string key)=>key switch{
   "swap"=>"切人","skill"=>"战技","burst"=>"爆发","attack"=>"普攻","charge"=>"重击","dash"=>"冲刺",
   "jump"=>"跳跃","aim"=>"瞄准","low_plunge"=>"低空下落","high_plunge"=>"高空下落",_=>"待核对"};
  static string Kind(J e)=>e["kind"].Str() switch{
   "hit"=>"首次命中","active"=>"前台变化","cooldown"=>"冷却出现","ready"=>"图标就绪","gap"=>"遮挡",
   "damage"=>"未归属出伤","estimate"=>"估计起手",
   "input"=>"按键",_=>e["key"].Str() switch{"swap"=>"前台变化","unknown"=>"遮挡",_=>"可见动作"}};
  static string Caption(J e){
   var cue=e["cue"].Str();
   if(cue.StartsWith("verdict"))return "裁灭 "+cue[^1];
   if(cue.StartsWith("spear"))return e["restart"].Yes()?"重起 1":"枪击 "+cue[^1];
   if(cue.StartsWith("normal"))return "普攻 "+cue[^1];
   if(cue=="toggle")return "R 开关瞄准";
   if(cue=="shadow")return "战技 · 次数消耗";
   if(cue=="phantasm")return "重击 · 幻戏";
   if(cue=="ordinary")return "普通重击";
   if(cue.StartsWith("dance"))return cue=="dance0"?"战技 · 起舞":"旋舞步 "+cue[^1];
   if(e["kind"].Str()=="damage")return e["source"].Str()=="floating"?"≈"+e["amount"]:"出伤";
   return e["hold"].Yes()?"长按 E":cue=="recast"?"二次 E":Move(e["key"].Str());
  }
  void Render(int index){
   var report=Result?["rows"] as Arr;
   bool showTiming=Result?["summary"]?["video"] is Obj video&&!video["reference"].Yes()&&video["retimed"]!=null;
   var overlaps=new HashSet<int>();
   int? upcoming=null;
   for(int i=Observations.Count-1;i>=0;i--){
    var e=Observations[i];
    if(e["kind"].Str()=="gap"){upcoming=null;continue;}
    if(e["kind"].Str()!="input"||e["include"]?.Yes()==false)continue;
    if(!e["clippedStart"].Yes()&&upcoming<e["releaseMs"].I())overlaps.Add(i);
    upcoming=e["clippedStart"].Yes()?null:e["ms"].I();
   }
   Rows.Columns[^1].Header=showTiming?"校时帧 / 调整":"与原轴比较";
   var items=Observations.Select((e,i)=>{
    int slot=e["slot"].I();var r=report?.At(i);
    var state=e["include"]?.Yes()==false?"已忽略":r?["status"].Str()??(recordingOnly?(e["confidence"].Str()=="low"?"待核对":"仅记录"):"待复核");
    var confidence=e["confidence"].Str() switch{"high"=>"高","low"=>"低",_=>"中"};
    var origin=e["source"].Str() switch{"hud"=>"画面识别","meter"=>"木桩计数","floating"=>"中央飘字","overlay"=>"录屏按键","manual"=>"手动标记",_=>"Agent"};
    if(e["releaseMs"]!=null)origin+=" · "+(e["clippedStart"].Yes()?"可见至少 ":"按住 ")+(e["releaseMs"].I()-e["ms"].I())+" ms";
    var detail=origin+"  ·  置信度"+confidence+"  ·  "+(r?["detail"].Str()??Kind(e))+
      (e["note"].Str()==""?"":"  /  "+e["note"].Str());
    if(r?["outsideWindow"].Yes()==true)state="时长范围外";
    else if(r?["afterTimer"].Yes()==true)state="计时结束后";
    else if(e["confirmedMiss"].Yes())state=r?["canMarkMiss"].Yes()==true?"未出手":"标记冲突";
    else if(r?["timingWarning"]!=null)state="优先回看";
    else if(r?["formMismatch"].Yes()==true)state="段数不符";
    else if(r?["energyWait"].I()>0)state="等待能量";
    else if(r?["shiftWarning"].Yes()==true)state="时差偏大";
    else if(r?["retimed"]!=null&&state=="需复核"&&Result?["summary"]?["video"]?["retimed"]?["executed"].I()==Result?["summary"]?["video"]?["retimed"]?["steps"].I())state="校时可用";
    string drift=r?["step"]!=null?"第 "+r["step"]+" 步  "+r["drift"].I().ToString("+0;-0;0")+" F":"—";
    if(showTiming&&r?["retimed"] is Obj adjusted)
     drift="F"+adjusted["at"]+(r["shift"].I()==0?"":"  "+r["shift"].I().ToString("+0;-0;0")+" F");
    return new Entry(i,r?["draftStep"]==null?null:r["draftStep"].I(),Seconds(e["ms"].I()),slot>0?slot+"  "+names[slot-1]:"—",Caption(e),
     Kind(e),state,r?["candidate"]!=null?"F"+r["frame"]:"—",drift,detail);
   }).Where(item=>filter.SelectedIndex switch{
    1=>report?.At(item.Index)?["candidate"]!=null||report==null&&Observations[item.Index]["kind"].Str() is not ("hit" or "damage" or "ready" or "gap"),
    2=>item.Evidence is "首次命中" or "未归属出伤",
    3=>item.State is "需复核" or "待核对" or "帧冲突" or "段数不符" or "时差偏大" or "仅按键" or "超出范围" or "优先回看" or "计时结束后" or "等待能量" or "标记冲突",
    4=>item.Evidence=="估计起手",
    5=>item.Evidence=="估计起手"&&Observations[item.Index]["source"].Str()=="floating",
    6=>Observations[item.Index]["cue"].Str().StartsWith("normal")&&Observations[item.Index]["include"]==null&&
       Observations[item.Index]["confidence"].Str()=="low"&&item.State!="时长范围外",
    7=>Observations[item.Index]["kind"].Str()=="input",
    8=>overlaps.Contains(item.Index),
    9=>Observations[item.Index] is Obj held&&!held["clippedStart"].Yes()&&held["releaseMs"].I()-held["ms"].I()>=300,
    _=>true
   }).ToList();
   SetPlayback();Rows.ItemsSource=items;
   if(items.Count>0){
    int selected=items.FindIndex(x=>x.Index>=index);
    Rows.SelectedIndex=selected<0?items.Count-1:selected;
    Rows.ScrollIntoView(Rows.SelectedItem);
   }
   hint.Text=Result?["summary"]?["advice"].Str()??(Observations.Count==0?"尚未添加观察。":Observations.Count+(recordingOnly?" 条观察，按录像位置保存。":" 条观察待复核，改完后点「复核草稿」。"));
   Update();
  }
  void Remember(){
   if(history.Count==32){
    var keep=history.Take(31).Reverse().ToArray();history.Clear();
    foreach(var item in keep)history.Push(item);
   }
   int? duration=ReadDuration(false);
   history.Push(new(Observations,clipCode,validation,validationCode,validationName,screenOrder,clock,validationClock,damageTotals,
    duration>0?duration:null,logTurns));
  }
  void Edit(Arr events,int index){
   Remember();Observations=events;Result=null;bar.Value=0;Render(index);
   status.Text=recordingOnly?"已更新观察，可随时导出记录。":"已更新观察。可继续标记，也可复核后另存。";
  }
  internal void Undo(){
   if(work!=null||history.Count==0)return;
   Apply(history.Pop());Result=null;Render(Selected?.Index??0);
   status.Text="已恢复上一次观察记录。";
  }
  static readonly string[] contactKeys=["attack","skill","burst","charge","aim","low_plunge","high_plunge"];
  void Assign(){
   if(work!=null||Selected is not Entry row||Observations.At(row.Index)?["kind"].Str()!="damage")return;
   Pause();
   var e=Observations[row.Index];
   var dlg=Dialog(View,"确认首次命中",480,276);
   var actor=Pick(names.Select((s,i)=>(i+1)+"  "+s),e["slot"].I()-1,null,165);
   var action=Pick(contactKeys.Select(Move),-1,null,119);
   var accept=Btn("记录命中",()=>{AssignHit(actor.SelectedIndex,contactKeys[action.SelectedIndex]);dlg.Close();},true);
   void Enable()=>accept.IsEnabled=actor.SelectedIndex>=0&&action.SelectedIndex>=0;
   actor.SelectionChanged+=(_,_)=>Enable();action.SelectionChanged+=(_,_)=>Enable();Enable();
   dlg.Content=Block(Docked(Col(T(row.Time+" 秒    ·    "+(e["source"].Str()=="floating"?"飘字约 ":"出伤 +")+e["amount"],White,15,true),
     Para("只在能确认是这次出手的第一段伤害时标记。后台协同、反应和后续多段出伤可继续保留为未归属。"),
     Wrap(T("队员"),actor,T("招式"),action),Para("保留这一帧与原始读数，不增加操作。若要测量出手到命中的时间，请另标可见出手。",Blue)),
     bottom:Wrap(accept,Btn("返回",dlg.Close))),PanelBg,15);
   dlg.ShowDialog();
  }
  internal void AssignHit(int actor,string key){
   if(work!=null||Selected is not Entry row||Observations.At(row.Index)?["kind"].Str()!="damage"||
      actor<0||actor>=names.Length||!contactKeys.Contains(key))return;
   var next=Observations.Copy().AsArray();var e=next[row.Index].AsObject();
   var note=(e["source"].Str()=="floating"?"手动确认中央飘字。":"手动确认木桩计数。")+e["note"].Str();
   e["slot"]=actor+1;e["key"]=key;e["kind"]="hit";e["source"]="manual";
   e.Remove("tint");e.Remove("readings");
   e["confidence"]="medium";e["note"]=note.Length<=160?note:note[..(char.IsHighSurrogate(note[159])?159:160)];
   e.Remove("include");
   Edit(next,row.Index);
   status.Text="已记录命中。可撤销，也可在可见起手处补记动作后复核。";
  }
  internal void Insert(string key,bool hold=false){
   if(work!=null||Member.SelectedIndex<0)return;
   if(Observations.Count>=512){status.Text="本段记录已满，请分段整理。";return;}
   if(evidence.SelectedIndex==2&&key is "swap" or "dash" or "jump"){
    status.Text="切人、冲刺或跳跃请标记出手或按键。";return;
   }
   Pause();
   string kind=evidence.SelectedIndex switch{1=>"input",2=>"hit",_=>key=="swap"?"active":"cast"};
   var e=new Obj{["slot"]=Member.SelectedIndex+1,["key"]=key,["ms"]=TimeMs,["source"]="manual",
     ["confidence"]=key=="unknown"?"low":"high",["kind"]=key=="unknown"?"gap":kind};
   if(hold)e["hold"]=true;
   var next=Observations.Copy().AsArray();
   int i=next.TakeWhile(x=>x["ms"].I()<=TimeMs).Count();next.Insert(i,e);Edit(next,i);
  }
  internal void Mark(string op,J value){
   if(work!=null||Selected is not Entry row)return;
   var next=Observations.Copy().AsArray();int i=row.Index;
   var e=next.At(i);next.RemoveAt(i);
   if(op!="delete"){
    e[op]=value;
    if(op=="ms"){
     e["source"]="manual";e.AsObject().Remove("confirmedMiss");e.AsObject().Remove("untilMs");e.AsObject().Remove("releaseMs");e.AsObject().Remove("clippedStart");e.AsObject().Remove("observedMs");e.AsObject().Remove("windowMs");e.AsObject().Remove("observedWindowMs");
     e.AsObject().Remove("tint");e.AsObject().Remove("readings");
     i=next.TakeWhile(x=>x["ms"].I()<=value.I()).Count();
    }
    next.Insert(i,e);
   }
   Edit(next,i);
  }
  internal Task Scan()=>Process(true,null);
  internal Task Review(Arr incoming=null)=>Process(false,incoming);
  internal Task ImportEvents(ObservationSet imported)=>Process(false,imported.Primary,imported);
  async Task Process(bool read,Arr incoming,ObservationSet imported=null,int[] newOrder=null){
   if(work!=null||closed)return;
   if(!current()){status.Text="方案已经修改，请重新打开录像。";Update();return;}
   using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(WorkTimeout,360)));
   work=cts;if(playing)Pause();Update();bar.Value=0;
   try{
    string stats="";
    int? duration=imported==null?ReadDuration():imported.Duration;
    var events=incoming??Observations;
    Arr scanClock=null,scanTotals=null;
    BattleVideoLog.Turn[] scanned=null;
    if(read){
     int from=Millis(Start.Text),to=Millis(End.Text);
     status.Text="正在本机扫描，请稍候…";
     var progress=new Progress<int>(ms=>{
      if(closed||work!=cts||bar.Value>=.9)return;
      bar.Value=Math.Clamp(.9*(ms-from)/Math.Max(1d,to-from),0,.9);
      status.Text="扫描中  "+Seconds(ms)+" / "+Seconds(to)+" 秒";
     });
     bool keys=Keys.IsChecked==true;
     var order=newOrder??screenOrder;
     var scan=await Task.Run(()=>ScanMovie(path,from,to,cts.Token,((IProgress<int>)progress).Report,keys,order),cts.Token);
     cts.Token.ThrowIfCancellationRequested();
     stats="识别到队伍栏 "+scan.Visible+" / "+scan.Count+" 个采样点。";
     if(scan.ContentWidth>0)stats+=" 已排除黑边，战斗区域 "+scan.ContentWidth+" × "+scan.ContentHeight+"。";
     if(scan.Events.Any(e=>e["source"].Str()=="floating"))stats+=" 使用中央飘字辅助，伤害归属待核对。";
     if(scan.Omitted>0)stats+=" 另有 "+scan.Omitted+" 条未归属的伤害跳数或飘字未列出。可缩短区间查看。";
     if(keys){
      var weak=scan.Events.Count(e=>e["kind"].Str()=="input"&&e["confidence"].Str()=="low");
      stats+=scan.KeyboardLayout==""?" 未识别到按键面板，仅用战斗界面。":
       scan.Inputs==0?" 检测到"+scan.KeyboardLayout+"按键面板，缺少可关联的按键或队伍信息。":
       " "+scan.KeyboardLayout+"按键回显 "+scan.Inputs+" 次。"+
       (weak>0?"其中 "+weak+" 次待核对。":"");
     }
     if(scan.Visible==0)stats+=" 看不到队伍栏。请检查是否为原速电脑横屏，或手动标记。";
     if(scan.Events.Count==0)throw new InvalidDataException(stats+" 未发现可用动作，可缩小区间。已有记录保留。");
     events=scan.Events;scanClock=scan.Clock;scanTotals=scan.Totals;scanned=scan.Log;
     if(scanned?.Length>0)stats+=" 可查看 "+scanned.Length+" 处木桩换行。";
    }
    if(events.Count==0)throw new InvalidDataException("请先扫描或标记至少一个动作。");
    bar.Value=.9;status.Text=Reference.IsChecked==true?"正在复核动作并对齐原轴…":"正在按录像动作独立复算…";
    var bundle=imported??(read?new ObservationSet(events,FileCode(path),Order:newOrder,Clock:scanClock,Totals:scanTotals,Duration:duration,Turns:scanned):
     new ObservationSet(events,clipCode,validation,validationCode,validationName,Clock:clock,ValidationClock:validationClock,Totals:damageTotals,Duration:duration,Turns:logTurns));
    CheckSource(bundle);
    if(recordingOnly){
     if(!read||closed||!current())return;
     Remember();Apply(bundle);Result=null;Render(0);bar.Value=1;
     status.Text=stats+" 已按槽位记录，当前没有套用任何角色或装备。";
     return;
    }
    var data=await AdviceRun(source,Request(bundle),cts.Token,_=>{});
    cts.Token.ThrowIfCancellationRequested();
    if(!current())throw new InvalidDataException("原方案已更改，请重新打开。");
    int index=Selected?.Index??0;
    if(events!=Observations){
     Remember();Apply(bundle);
     index=Math.Max(0,events.ToList().FindIndex(r=>r["include"]?.GetValue<bool>()!=false));
    }
    var summary=data["summary"];var v=summary["video"];
    if(v["window"]?["introMs"]!=null&&data["rows"].At(index)?["outsideWindow"].Yes()==true&&
       events.At(index)?["ms"].I()<v["startMs"].I())
     index=Math.Max(0,data["rows"].AsArray().ToList().FindIndex(r=>r["draftStep"].I()==1));
    Result=data;Render(index);bar.Value=1;
    string mode=v["durationSource"].Str() switch{"manual"=>"指定时长","timer"=>"木桩计时",_=>"自动留尾"};
    string length=v["duration"].I()>0?"复算 "+v["duration"]+" 秒（"+mode+"）"+(v["window"]?["excluded"].I()>0?
     "，范围外 "+v["window"]["excluded"]+" 步":"")+"。":"";
    status.Text=stats+length+(v["window"]?["introMs"]!=null?"从首招 "+Seconds(v["startMs"].I())+" 秒算起。":"")+
     (v["timer"]?["text"].Str()??"")+(!v["reference"].Yes()?" 仅使用当前队伍、环境和观察。":
     v["anchorMs"]!=null?" 以 "+Seconds(v["anchorMs"].I())+" 秒对齐原轴 F"+v["anchorFrame"]+"。偏移只表示相对时间差。":" 没有匹配的参照动作。")+
     (v["steps"].I()>0&&v["notExecuted"]==null?" 未通过复算，请检查动作和参数。":"")+
     (v["editor"] is Obj seq?" 顺序版 "+seq["steps"]+" 行"+(seq["blocked"].I()+seq["unrequested"].I()>0?"，有动作未执行。":"。"):"");
   }catch(Exception ex){
    status.Text=cts.IsCancellationRequested?"操作已取消或超时，原记录已保留。":ex.Message;
   }finally{work=null;Update();}
  }
  void SaveEvents(){
   if(work!=null||Observations.Count==0)return;
   try{
    var copy=ExportEvents();
    if(SaveAdviceFile(View,"录像观察记录",copy)){
     exported=copy;status.Text="已导出时间与动作记录，不包含视频。";
    }
   }catch(Exception ex){status.Text=ex.Message;}
  }
  async Task SaveDraft(int variant){
   if(work!=null||Result==null||!current())return;
   if(variant==2&&Result["summary"]?["video"]?["review"] is Obj warning&&warning["severe"].Yes()&&
    MessageBox.Show(View,warning["text"].Str()+"\n仍要另存为待核对的副本吗？点「否」回看疑点。","校时幅度过大",
     MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){Inspect();return;}
   using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));work=cts;Update();
   try{
    var copy=AdviceCopy(source,Result["summary"],Result["rows"].AsArray(),variant);
    await Bridge("check",copy,token:cts.Token);
    var v=Result["summary"]["video"];
    var label=(variant switch{1=>"战斗录像动作顺序",2=>"战斗录像校时复算",_=>"战斗录像时间草稿"})+
     (v["restarts"].I()>0?"·重起试验":"")+
     (variant==2&&(v["retimed"]["formChanges"].I()>0||v["retimed"]["reviewShifts"].I()>0)?"·待核对":"");
    if(!closed&&current()&&!cts.IsCancellationRequested&&SaveAdviceFile(View,label,copy))
     status.Text="已另存草稿，用「打开方案」查看并补齐动作。";
   }catch(Exception e){status.Text=e.Message;}finally{work=null;Update();}
  }
 }
}
