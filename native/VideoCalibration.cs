namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  Arr validation,clock,validationClock,damageTotals;
  string validationName="",clipCode,validationCode;
  // Paths are session-local. Even an imported observation document has
  // no way to choose a file on disk. Re-linking requires a matching clip.
  readonly Dictionary<string,string> localFiles=new(StringComparer.Ordinal);
  internal sealed record ObservationSet(Arr Primary,string Source,Arr Secondary=null,string Check=null,string Name="",int[] Order=null,
   Arr Clock=null,Arr ValidationClock=null,Arr Totals=null,int? Duration=null,BattleVideoLog.Turn[] Turns=null);
  // Only a local duplicate check. Never put file names or paths in an analysis request.
  static string FileCode(string file){
   using var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
   using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
   var block=new byte[Math.Min(stream.Length,16384)];
   hash.AppendData(BitConverter.GetBytes(stream.Length));
   foreach(long offset in new[]{0,(stream.Length-block.Length)/2,stream.Length-block.Length}){
    stream.Position=offset;stream.ReadExactly(block);hash.AppendData(block);
   }
   return Convert.ToHexString(hash.GetHashAndReset());
  }
  ObservationSet ReadEvents(Window owner,string file){
   using var stream=File.OpenRead(file);
   if(stream.Length>2_000_000)throw new InvalidDataException("记录文件过大，请分段导入。");
   return BindRecords(owner,J.Parse(stream));
  }
  void CheckSource(ObservationSet set){
   if(path!=null&&set.Source!=null&&FileCode(path)!=set.Source)throw new InvalidDataException("记录与当前预览的录像不匹配，请打开对应的录像后再导入。");
   if(set.Secondary!=null&&set.Check!=null&&set.Check==(set.Source??(path==null?null:FileCode(path))))
    throw new InvalidDataException("请选择另一次战斗。同一份录像的片段不能互相复验。");
  }
  void Apply(ObservationSet set){
   Observations=set.Primary;clipCode=set.Source??(path==null?null:FileCode(path));
   if(set.Order!=null){screenOrder=set.Order;DescribeOrder();}
   validation=set.Secondary;validationCode=set.Check;validationName=validation!=null?set.Name:"";
   clock=set.Clock;validationClock=set.ValidationClock;damageTotals=set.Totals;logTurns=set.Turns??[];
   SetDuration(set.Duration);
  }
  Obj Request(ObservationSet set){
   var req=new Obj{["goal"]="录像还原",["reference"]=Reference.IsChecked==true,["events"]=set.Primary.Copy()};
   if(set.Duration is int seconds)req["videoDuration"]=seconds;
   if(set.Secondary!=null)req["validationEvents"]=set.Secondary.Copy();
   if(set.Clock!=null)req["timerRuns"]=set.Clock.Copy();
   if(set.Totals!=null)req["damageTotals"]=set.Totals.Copy();
   if(set.ValidationClock!=null)req["validationTimerRuns"]=set.ValidationClock.Copy();
   return req;
  }
  internal Obj ExportEvents(){
   var obj=new Obj{["events"]=Observations.Copy()};
   if(ReadDuration() is int seconds)obj["videoDuration"]=seconds;
   if(clipCode!=null)obj["recordingId"]=clipCode;
   if(clock!=null)obj["timerRuns"]=clock.Copy();
   if(damageTotals!=null)obj["damageTotals"]=damageTotals.Copy();
   if(recordingOnly)obj["slotCount"]=names.Length;
   else{
    obj["recordingTeam"]=new Arr(ActorIds.Select(s=>(J)s).ToArray());
    obj["screenSlots"]=new Arr(screenOrder.Select(i=>(J)(i+1)).ToArray());
   }
   if(validation!=null){
    obj["validationEvents"]=validation.Copy();
    if(validationClock!=null)obj["validationTimerRuns"]=validationClock.Copy();
    if(validationCode!=null)obj["validationId"]=validationCode;
   }
   return obj;
  }

  internal sealed class CalibrationDesk {
   readonly VideoDesk desk;
   internal readonly Window View;
   internal readonly TextBox Start=Box("0",67),End=Box("120",70);
   internal readonly ComboBox Scope=Pick(["全部区间","图标节奏","同色飘字","出手与命中","按键时机","偏离较大"],0,null,126);
   internal readonly DataGrid Rows=Table(("队员","Actor",115),("动作","Action",106),("测量区间","Clock",179),
    ("实测 / 帧","Actual",84),("模拟","Expected",63),("偏差","Delta",66),("采样范围","Range",97),("复验","Validation",74),("结论","State",0));
   readonly TextBlock header=T("",White,15,true),sourceName=Para(""),status=Para("",Blue),
    detail=Para(""),trial=Para("",Green),notes=Para("");
   readonly TextBlock gateNote=Para("",Blue);
   readonly FrameworkElement gateBar;
   readonly Button save,clear,from,to,release,stop,compare,early,paired;
   readonly Panel tools;
   internal Task Last=Task.CompletedTask;
   CancellationTokenSource work;
   bool closed;
   J Result=>desk.Result?["summary"]?["video"]?["calibration"];
   record Sample(int Index,string Actor,string Action,string Clock,string Actual,string Expected,string Delta,string Range,string Validation,string State);
   List<Sample> samples=[];
   J Point=>Rows.SelectedItem is Sample row?Result?["points"].At(row.Index):null;
   internal CalibrationDesk(VideoDesk parent){
    desk=parent;
    View=Dialog(parent.View,"录像反向校准",Math.Min(1110,SystemParameters.WorkArea.Width-32),Math.Min(670,SystemParameters.WorkArea.Height-48));
    View.MinWidth=Math.Min(873,View.Width);View.MinHeight=Math.Min(520,View.Height);
    from=Btn("看起点",()=>Jump("from"));
    to=Btn("看终点",()=>Jump("to"));
    release=Btn("看松开",()=>{
     if(work!=null||closed||Point is not J point||point["releaseMs"]==null)return;
     Visit(point["from"]);desk.Seek(point["releaseMs"].I());
    },false,"定位到亮键后首个确认松开的画面。");
    early=Btn("看未配对 E",()=>Visit(Point?["gate"]?["first"]?["event"]),false,"定位最早未配到出手的 E 回显，遮挡或连按也可能导致漏配。");
    paired=Btn("看相邻 E",()=>Visit(Point?["gate"]?["pairedEvent"]),false,"定位出手前能单独配对的按键回显。");
    compare=Btn("两段同看…",Compare,false,"并排查看同一类测量的两段录像，按各自实际视频帧前后核对。");
    clear=Btn("清除复验",()=>Last=Replace(null,null,""));
    save=Btn("另存命中试验…",()=>Last=Save(),true,"只在副本上改变这一行的命中帧。动作开始和下一键须复算一致。");
    stop=Btn("取消扫描",()=>work?.Cancel());
    tools=Wrap(T("复验区间 / 秒"),Start,T("—"),End,Btn("另选复验录像…",()=>PickFile(false),true),
      Btn("导入复验记录…",()=>PickFile(true)),clear);
    Scope.ToolTip="图标节奏只量资源变化。同色飘字仍需核对归属。其他可见动作、图标就绪和命中放在出手与命中。";
    var top=Block(Col(Docked(header,right:Scope),sourceName,Docked(tools,right:stop),status),PanelBg,11);
    gateBar=Docked(gateNote,right:Row(early,paired));
    var description=Block(Col(Docked(detail,right:Row(from,release,to,compare)),gateBar,trial,notes),Back,11);
    var bottom=Block(Docked(Para("1 帧约 16.67 毫秒。只用主录像计算候选值，再用另一场同一队序的战斗核对。"),right:Row(save,Btn("返回录像",View.Close))),PanelBg,10);
    var infoPane=new ScrollViewer{Content=description,MaxHeight=205,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
     HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    View.SizeChanged+=(_,_)=>infoPane.MaxHeight=Math.Clamp(View.ActualHeight*.36,155,264);
    View.Content=Docked(Rows,top,Col(infoPane,bottom));
    Rows.SelectionChanged+=(_,_)=>Select();
    Scope.SelectionChanged+=(_,_)=>ShowSamples((Rows.SelectedItem as Sample)?.Index??-1);
    View.Closed+=(_,_)=>{closed=true;work?.Cancel();};
    Render();
   }
   void Jump(string field){
    var p=Point;
    if(work!=null||closed||p==null)return;
    Visit(p[field]);
    if((p["hudOnly"].Yes()||p["resource"].Yes()&&field=="from")&&p[field+"Ms"]!=null)
     desk.Seek(p[field+"Ms"].I());
   }
   void Visit(J number){
    if(work!=null||closed||number==null||number.I()<1||number.I()>desk.Observations.Count)return;
    View.Close();desk.FocusEvent(number.I());
   }
   Arr Counterparts=>Point is J p?Result?["groups"].At(p["group"].I())?["validationSamples"] as Arr:null;
   string Resolve(string code,string purpose){
    if(code==null)return null;
    if(desk.localFiles.TryGetValue(code,out var found)&&File.Exists(found)&&FileCode(found)==code)return found;
    var dialog=new Microsoft.Win32.OpenFileDialog{Title="为记录关联"+purpose,Filter="本机视频|*.mp4;*.mov;*.mkv;*.m4v;*.wmv;*.avi"};
    if(dialog.ShowDialog(View)!=true)return null;
    if(new Uri(dialog.FileName).IsUnc||FileCode(dialog.FileName)!=code)
     throw new InvalidDataException("所选录像与"+purpose+"的记录不符。请重新选择。");
    desk.localFiles[code]=dialog.FileName;return dialog.FileName;
   }
   internal EvidenceViewer Pair(){
    if(work!=null||Point==null||Counterparts?.Count is not >0)return null;
    string main=Resolve(desk.clipCode,"主录像");
    if(main==null)return null;
    string second=Resolve(desk.validationCode,"复验录像");
    if(second==null)return null;
    desk.Pause();
    return new EvidenceViewer(View,main,second,Point,Counterparts,desk.names[Point["slot"].I()-1]);
   }
   void Compare(){
    try{Pair()?.View.ShowDialog();}
    catch(Exception ex){status.Text=ex.Message;}
   }
   void PickFile(bool json){
    var dialog=new Microsoft.Win32.OpenFileDialog{Title=json?"另一场战斗的观察记录":"选择独立的复验录像",
     Filter=json?"观察记录|*.json":"本机视频|*.mp4;*.mov;*.mkv;*.m4v;*.wmv;*.avi"};
    if(dialog.ShowDialog(View)!=true)return;
    if(!json){Last=Validate(dialog.FileName);return;}
    try{
     var set=desk.ReadEvents(View,dialog.FileName);
     if(set==null)return;
     Last=Replace(set.Primary,set.Source,Path.GetFileName(dialog.FileName),timer:set.Clock);
    }catch(Exception ex){status.Text=ex.Message;}
   }
   internal Task Validate(string file)=>Replace(null,null,Path.GetFileName(file),file);
   internal async Task Replace(Arr secondary,string code,string name,string file=null,Arr timer=null){
    if(work!=null||closed)return;
    if(!desk.current()){status.Text="原方案已修改，请重新打开。";return;}
    using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(WorkTimeout,360)));
    work=cts;Update();
    try{
     if(file!=null){
      if(!Path.IsPathFullyQualified(file)||new Uri(file).IsUnc||!File.Exists(file))throw new InvalidDataException("请使用本机录像。");
      code=FileCode(file);
      desk.CheckSource(new(desk.Observations,desk.clipCode,new Arr(),code));
      int a=Millis(Start.Text),b=Millis(End.Text);
      var progress=new Progress<int>(ms=>{if(!closed&&work==cts)status.Text="复验扫描中  "+Seconds(ms)+" / "+Seconds(b)+" 秒";});
      var order=desk.screenOrder;
      bool keys=desk.Keys.IsChecked==true;
      status.Text="正在读取另一次战斗的画面…";
      var scan=await Task.Run(()=>desk.ScanMovie(file,a,b,cts.Token,((IProgress<int>)progress).Report,keys,order),cts.Token);
      if(scan.Events.Count==0)throw new InvalidDataException("复验区间未找到可用动作。请检查队伍栏和时间范围。");
      secondary=scan.Events;timer=scan.Clock;
     }
     var bundle=new ObservationSet(desk.Observations,desk.clipCode,secondary,code,name,Clock:desk.clock,ValidationClock:timer,
      Totals:desk.damageTotals,Duration:desk.ReadDuration(),Turns:desk.logTurns);
     desk.CheckSource(bundle);
     cts.Token.ThrowIfCancellationRequested();status.Text="正在对照区间并复算动作…";
     var data=await AdviceRun(desk.source,desk.Request(bundle),cts.Token,_=>{});
     cts.Token.ThrowIfCancellationRequested();
     if(closed||desk.closed)return;
     if(!desk.current())throw new InvalidDataException("原方案已修改，请重新打开。");
     int index=desk.Selected?.Index??0;
     if(file!=null)desk.localFiles[code]=file;
     desk.Remember();desk.Apply(bundle);desk.Result=data;desk.Render(index);
     desk.status.Text=secondary==null?"已清除复验。":"反向校准已更新。导出记录可保留两段的观察。";
     Render();
    }catch(Exception ex){status.Text=cts.IsCancellationRequested?"复验已取消，保留原记录。":ex.Message;}
    finally{work=null;Update();}
   }
   bool SelectedTrial=>Result?["trial"] is Obj t&&t["canSave"].Yes()&&
     t["point"]!=null&&Rows.SelectedItem is Sample selected&&selected.Index==t["point"].I()&&Point?["trial"].Yes()==true;
   J HoldEdit=>Point?["axis"].Str()=="skillToPhantasm"&&Result?["continuation"]?["steps"] is Arr steps?
    steps.FirstOrDefault(s=>s["step"].I()==Point["step"].I()):null;
   bool SelectedHold=>HoldEdit!=null&&Result["continuation"]["canSave"].Yes();
   async Task Save(){
    bool hold=SelectedHold;
    if(work!=null||!desk.current()||closed||!SelectedTrial&&!hold)return;
    using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));work=cts;Update();
    try{
     var copy=AdviceCopy(desk.source,desk.Result["summary"],desk.Result["rows"].AsArray(),hold?4:3);
     await Bridge("check",copy,token:cts.Token);
     if(!closed&&!cts.IsCancellationRequested&&desk.current()&&SaveAdviceFile(View,hold?"录像持续长按试验":"录像二段命中试验",copy))
      status.Text="已另存试验副本，原方案和角色默认参数保持不变。";
    }catch(Exception ex){status.Text=ex.Message;}finally{work=null;Update();}
   }
   void Update(){
    bool idle=work==null&&!closed;
    tools.IsEnabled=Scope.IsEnabled=idle;stop.Visibility=idle?Visibility.Collapsed:Visibility.Visible;
    clear.IsEnabled=desk.validation!=null;
    from.IsEnabled=to.IsEnabled=idle&&Point!=null;
    release.Visibility=idle&&Point?["releaseMs"]!=null?Visibility.Visible:Visibility.Collapsed;
    var gate=Point?["gate"];
    gateBar.Visibility=gate==null?Visibility.Collapsed:Visibility.Visible;
    gateNote.Text=gate?["text"].Str()??"";
    if(Point?["attemptGroup"] is J at&&Result["attempts"]?.At(at.I()) is J evidence)
     gateNote.Text+="\n"+evidence["text"].Str();
    early.Visibility=gate?["first"]==null?Visibility.Collapsed:Visibility.Visible;
    paired.Visibility=gate?["pairedEvent"]==null?Visibility.Collapsed:Visibility.Visible;
    early.IsEnabled=idle&&gate?["first"]!=null;
    paired.IsEnabled=idle&&gate?["pairedEvent"]!=null;
    compare.IsEnabled=idle&&Counterparts?.Count>0&&desk.clipCode!=null&&desk.validationCode!=null;
    bool hold=Result?["continuation"]!=null&&!SelectedTrial;
    save.Content=hold?"另存长按试验…":"另存命中试验…";
    save.IsEnabled=idle&&desk.current()&&(SelectedTrial||SelectedHold);
    save.ToolTip=hold?(SelectedHold?"仅在校时版副本上给全部试验衔接添加长按参数，默认时间不变。":
     Result["continuation"]["canSave"].Yes()?"请选择一处再施放战技到幻戏的测量。":"请先核对长按后的出手、能量和幻戏形态。"):
     SelectedTrial?"在副本中只改变选中步骤的二段命中帧，原方案保持不变。":
     Result?["trial"]?["canSave"].Yes()==true?"选中第 "+Result["trial"]["step"]+" 步裁灭二段的可见动作到首次命中区间。":"先用另一次战斗复验同一前招的裁灭二段。";
   }
   void Select(){
    var p=Point;
    if(p==null){detail.Text=samples.Count>0&&Rows.Items.Count==0?"这一类没有可比较的区间。可切回「全部区间」。":
     "选择一个测量区间查看起止时刻。只有估计起手或缺少命中的动作无法测量出手到命中。";Update();return;}
    var g=Result["groups"].At(p["group"].I());
    string step=(p["outlier"].Yes()?"偏离较大  ·  ":"")+(p["step"]==null?"":"第 "+p["step"]+" 步  ·  ");
    string ctx=p["displayOnly"].Yes()?"飘字约 "+p["amount"]+"，"+p["readings"]+" 帧相符。点「看终点」核对来源。":
     p["axis"].Str()=="hitToHit"?"包含玩家接招等待，不能用来确定最早打断帧。":
     p["context"].Str().Length==0?"":p["context"]+"  ·  ";
    string releaseNote="";
    if(p["releaseToHitMs"]!=null){
     int diff=p["releaseToHitMs"].I();
     string offset=Math.Abs(diff)+" 毫秒（约 "+Math.Abs(p["releaseToHitFrames"].I())+" 帧）";
     releaseNote="按住 "+p["heldMs"]+" 毫秒，"+(diff==0?"松开与首次命中同帧。":diff>0?
      "松开后 "+offset+" 首次命中。":"首次命中后 "+offset+" 才松开。");
    }
    detail.Text=step+ctx+Seconds(p["fromMs"].I())+" → "+Seconds(p["toMs"].I())+" 秒，间隔 "+p["ms"]+" 毫秒。"+
     (p["axis"].Str()=="inputToHit"&&p["castMs"]!=null?"其中 "+Seconds(p["castMs"].I())+" 秒可见出手。":"")+
     releaseNote+"主样本 "+g["count"]+" 条，中位数 "+g["candidate"]+" 帧，中位绝对偏差 "+g["mad"]+" 帧。"+
     (g["validationCount"].I()==0?"":"复验 "+g["validationCount"]+" 条，"+g["validationLow"]+"–"+g["validationHigh"]+" 帧，首条从 "+Seconds(g["validationMs"].I())+" 秒开始。")+
     (HoldEdit is J edit?"本处常规 "+edit["before"]+" 帧，持续长按试算 "+(edit["after"]?.ToString()??"—")+" 帧。":"")+g["nextCheck"].Str();
    Update();
   }
   void ShowSamples(int preferred){
    var data=Result;
    var visible=samples.Where(r=>{
     var p=data["points"].At(r.Index);
     return Scope.SelectedIndex switch{
      1=>p["hudOnly"].Yes(),2=>p["displayOnly"].Yes(),
      3=>!p["hudOnly"].Yes()&&!p["displayOnly"].Yes(),4=>p["attemptGroup"]!=null,
      5=>p["outlier"].Yes(),_=>true};
    }).ToList();
    var shown=visible.Select(r=>data["points"].At(r.Index)["group"].I()).Distinct().ToArray();
    header.Text="录像反向校准    "+(Scope.SelectedIndex>0?visible.Count+" / ":"")+samples.Count+" 个区间   ·   "+
     shown.Length+" 组    ·    复验相符 "+shown.Count(i=>data["groups"].At(i)["pass"].Yes())+" 组";
    Rows.ItemsSource=visible;
    Rows.SelectedItem=visible.FirstOrDefault(r=>r.Index==preferred)??visible.FirstOrDefault();
    if(Rows.SelectedItem!=null)Rows.ScrollIntoView(Rows.SelectedItem);
    Select();
   }
   void Render(){
    var data=Result;
    var points=data?["points"] as Arr??new Arr();
    var groups=data?["groups"] as Arr??new Arr();
    sourceName.Text=(data?["basis"].Str() switch{"reference"=>"对齐当前排轴","editor"=>"按画面生成的动作顺序复算",_=>"仅依据录像观察"})+"    ·    "+
     (points.Any(p=>p["axis"].Str()=="skillToPhantasm"&&p["expected"]!=null)?"战技至幻戏的模拟值取自校时版    ·    ":"")+
     (desk.validation==null?"未添加复验录像":desk.validationName+"    "+desk.validation.Count+" 条复验观察");
    var v=desk.Result?["summary"]?["video"];
    var timing=(v?["timer"] is Obj mainTime?"主片"+mainTime["text"]+" ":"")+
     (v?["validationTimer"] is Obj testTime?"复验片"+testTime["text"]:"");
    status.Text=points.Count==0?"未找到可比较的区间。可在录像里补记同一动作的可见出手和首次命中。":
     (data["validation"].Str()+"    ·    "+(timing.Length>0?timing:"从列表选中一条，点「看起点」或「看终点」回到主录像。"));
    string Value(J n)=>n?.ToString()??"—";
    samples=points.Select((p,i)=>{
     var g=groups.At(p["group"].I());
     return new Sample(i,desk.names[p["slot"].I()-1],p["label"].Str(),p["clock"].Str(),Value(p["observed"]),
      Value(p["expected"]),p["delta"]==null?"—":p["delta"].I().ToString("+0;-0;0"),p["low"]+"–"+p["high"],
      Value(g["validation"]),p["axis"].Str()=="readyToCast"&&p["gate"]?["first"]!=null&&g["status"].Str()!="需核对计时"?"核对 E 回显":g["status"].Str());
    }).ToList();
    int pick=data?["trial"]?["point"]!=null?data["trial"]["point"].I():
     points.ToList().FindIndex(p=>p["axis"].Str()=="readyToCast"&&p["gate"]?["first"]!=null);
    if(pick<0)pick=points.ToList().FindIndex(p=>p["trial"].Yes());
    if(pick<0&&data?["continuation"]?["steps"] is Arr edits)
     pick=points.ToList().FindIndex(p=>p["axis"].Str()=="skillToPhantasm"&&edits.Any(e=>e["step"].I()==p["step"].I()));
    ShowSamples(pick);
    trial.Text=data?["continuation"]?["text"].Str()??"";
    if(data?["continuation"] is Obj hold&&!hold["canSave"].Yes())trial.Foreground=B(Blue);
    else trial.Foreground=B(Green);
    if(data?["trial"] is Obj t){
     trial.Text=t["before"] is Obj b&&t["after"] is Obj a?
      "第 "+t["step"]+" 步裁灭二段    "+t["current"]+" → "+t["candidate"]+" 帧，命中 F"+b["hit"]+" → F"+a["hit"]+
      "，下一步 F"+b["next"]+" → F"+a["next"]+"，按键变化 "+t["changed"]+" 个。"+t["issue"].Str():t["issue"].Str();
    }
    notes.Text=data?["notes"] is Arr hints?string.Join("  ",hints.Select(n=>n.Str())):"";
    Select();
   }
  }
 }
}
