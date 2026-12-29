namespace Rotation;

static class SharedReplay {
 internal const int MaxBytes=96*1024*1024;
 internal static Task<J> Export(J plan,int frame,bool editable,CancellationToken token=default)=>
  Bridge("replay",plan,new Obj{["op"]="export",["frame"]=frame,["editable"]=editable},token);
 static Task<J> Inspect(J archive,string op,CancellationToken token)=>Bridge("replay",null,
  new Obj{["op"]=op,["archive"]=archive.Copy()},token);
 internal static async Task<J> Read(string path,CancellationToken ct){
  using var file=File.OpenRead(path);
  if(file.Length is 0 or >MaxBytes)throw new InvalidDataException("文件为空或超过 96 MiB。请选择交互排轴导出的回放。");
  return await J.ParseAsync(file,cancellationToken:ct);
 }
 internal static async Task Write(string path,J a,CancellationToken ct){
  await Task.Run(()=>{
   string text=a.ToJsonString(new JsonSerializerOptions{Encoder=Pretty.Encoder});
   if(Encoding.UTF8.GetByteCount(text)>MaxBytes)throw new InvalidDataException("回放超过 96 MiB。请缩短排轴。");
   ct.ThrowIfCancellationRequested();Atomic(Path.GetFullPath(path),text);
  },ct);
 }
 internal sealed record Playback(FieldScene Scene,int Frame,bool Editable);
 internal static async Task<Playback> Watch(J archive,CancellationToken ct=default){
  // Watching must not unpack blueprints, activate a profile or call a simulator.
  var data=await Inspect(archive,"watch",ct);
  return await Task.Run(()=>{
   J film=data["clip"];
   string[] names=["角色 1","角色 2","角色 3","角色 4"];
   string[] colors=["#63D5C5","#93BEFC","#E9B16B","#DCACF6"];
   var hits=film["hits"].AsArray().Select((h,i)=>new Hit(h[0].I(),h[1].I(),names.ElementAtOrDefault(h[1].I())??"系统",
    h[2].Str(),h[3].Str(),h[4].Str(),h[5].Yes(),h[6].I(),h[7].D(),"",i){
    Kind=h.At(9)?["kind"].Str()??"",DisplayDamage=h.At(9)?["display"].D(h[7].D())??h[7].D()
   }).ToArray();
   var scene=FieldScene.Read(film,names,colors,hits,"目标",0);
   return new Playback(scene,Math.Clamp(data["frame"].I(),0,scene.Last),data["editable"].Yes());
  },ct);
 }
 internal static async Task<J> Resume(J archive,CancellationToken ct=default){
  var data=await Inspect(archive,"resume",ct);var draft=data["plan"].Copy();
  if(data["template"] is {} template){
   var pkg=EnemyLibrary.Package(SceneGraph.FromTemplate(template,false));
   pkg["rehearsal"]=draft["enemyBlueprint"]["rehearsal"].Copy();
   draft["enemyBlueprint"]=pkg;
   // Recheck the actual editor graph after restoring defaults and ports.
   await Bridge("replay",draft,new Obj{["op"]="verify",["proof"]=archive["proof"].Copy()},ct);
  }
  await Bridge("check",draft,token:ct);
  return draft;
 }
}

partial class MainWin {
 sealed partial class InteractivePane {
  const string FilmFilter="交互回放|*.irplay";
  void ExportMovie(){
   if(!IsOwner||desk.Plan==null||desk.Busy)return;
   Pause();
   bool editable=false;int frame=desk.Frame;
   var text=Words("不含队伍配装、控制输入、账号、来源路径或蓝图。角色、攻击和对象以编号代替名称。",Green);
   var share=Check("附带可重演输入",false,on=>{
    editable=on;
    text.Foreground=B(on?Gold:Green);
    text.Text=on?"会显示角色、等级、天赋、武器、圣遗物词条、初始状态、布置、种子和操作。仅支持能从随包数据重建的对象。导出前逐帧复算。"
        :"不含队伍配装、控制输入、账号、来源路径或蓝图。角色、攻击和对象以编号代替名称。";
   });
   share.IsEnabled=!desk.ReadOnly;
   if(!Form("导出脱敏回放",Col(Section("本机文件  ·  不会自动上传"),
     Words($"保留整段战斗的相对时间、战场位置、范围、命中、伤害、目标生命与护盾。打开时定位到 F{frame}。",White),
     share,text,Words(desk.ReadOnly?"脚本排轴仅可回看。":"若要保留私有模组和编辑信息，请使用「另存录制副本」。")), "选择保存位置",526,356))return;
   var pick=new Microsoft.Win32.SaveFileDialog{Title="保存脱敏回放",Filter=FilmFilter,FileName=(editable?"可重演":"仅回看")+"-F"+frame+".irplay"};
   if(pick.ShowDialog(w)!=true)return;
   _=BusyMovie("正在准备回放",async ct=>{
    var data=await SharedReplay.Export(desk.Plan,frame,editable,ct);
    await SharedReplay.Write(pick.FileName,data,ct);
    desk.Message(editable?"已保存可重演副本，逐帧复核通过。":"已保存仅供回看的匿名战场。");
   });
  }
  async Task<bool> BusyMovie(string title,Func<CancellationToken,Task> act){
   using var life=new CancellationTokenSource();
   var dlg=Dialog(w,title,435,190);
   dlg.MinHeight=170;dlg.ResizeMode=ResizeMode.NoResize;
   dlg.Content=Block(Col(Words(title+"…",White),new ProgressBar{IsIndeterminate=true,Height=4,Margin=M(8,12)},Tool("取消",()=>dlg.Close())),PanelBg,14);
   Exception failure=null;
   bool done=false;
   dlg.Closing+=(_,_)=>{if(!done)life.Cancel();};
   Task work=null;
   dlg.ContentRendered+=(_,_)=>work??=Work();
   async Task Work(){
    try{await act(life.Token);}
    catch(Exception e){if(!life.IsCancellationRequested)failure=e;}
    finally{done=true;if(dlg.IsVisible)dlg.Close();}
   }
   dlg.ShowDialog();
   if(work!=null)await work;
   if(failure!=null&&w.IsLoaded)MessageBox.Show(w,failure.Message+"\n\n原草稿已保留。"+(title=="正在准备回放"?"可取消勾选「附带可重演输入」，仅保留匿名战场。":""),"交互回放",MessageBoxButton.OK,MessageBoxImage.Information);
   return failure==null&&done&&!life.IsCancellationRequested&&w.IsLoaded;
  }
  async void PlayMovie(){
   Take();Pause();
   if(desk.Busy)return;
   var pick=new Microsoft.Win32.OpenFileDialog{Title="打开匿名战场",Filter=FilmFilter};
   if(pick.ShowDialog(w)!=true)return;
   SharedReplay.Playback playback=null;J film=null;
   if(!await BusyMovie("正在核对回放",async ct=>{
    film=await SharedReplay.Read(pick.FileName,ct);
    playback=await SharedReplay.Watch(film,ct);
   }))return;
   var player=new FilmViewer(w,playback);
   if(player.View.ShowDialog()!=true||!playback.Editable||!IsOwner||desk.Busy)return;
   if(desk.Changed&&!Confirm("从回放创建可编辑副本将替换未应用的草稿。继续？"))return;
   J plan=null;
   if(!await BusyMovie("正在逐帧重演",async ct=>plan=await SharedReplay.Resume(film,ct)))return;
   ResetPreview();
   Run(async()=>{
    await desk.Start(plan,example:true,at:player.Frame);Refresh(true);
    UpdateLayout();map.Fit();map.Focus();
   });
  }

  internal sealed class FilmViewer {
   internal readonly Window View;
   internal readonly BattleMap Map=new(new(){Hold=0});
   readonly FieldScene scene;
   readonly BattlefieldStrip strip=new();
   readonly TextBlock frame=T("",Green,13,true),info=Words("",White),readout=Words(""),target=Words("",Blue);
   readonly DispatcherTimer ticker=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(16)};
   readonly Stopwatch clock=new();
   readonly Button play;
   int start;
   double speed=1;
   internal int Frame=>Map.Frame;
   internal FilmViewer(MainWin host,SharedReplay.Playback film){
    scene=film.Scene;
    View=Dialog(host,"匿名战场  ·  仅回看",975,705);
    View.MinWidth=485;View.MinHeight=400;
    play=Tool("▶  播放",Toggle);
    var edit=Tool("从此帧继续编辑",()=>{Pause();View.DialogResult=true;},"先按原输入逐帧重演，核对通过后再创建副本。",true);
    edit.Visibility=film.Editable?Visibility.Visible:Visibility.Collapsed;
    var speedSelector=Pick(["0.25×","0.5×","1×","2×"],2,k=>{Pause();speed=new[]{.25,.5,1d,2d}[k];},75);
    var bar=Wrap(Section("匿名战场"),frame,Tool("上次判定",()=>Jump(-1)),Tool("−1",()=>Seek(Frame-1)),play,
     Tool("+1",()=>Seek(Frame+1)),Tool("下次判定",()=>Jump(1)),speedSelector,Tool("适配",Map.Fit),edit);
    var kind=film.Editable?"含可重演输入  ·  仅在继续编辑时复算":"仅回看  ·  不含配装和操作输入";
    var notice=Words(kind+"    "+scene.Tracks.Length+" 条对象轨迹    "+scene.Hits.Length+" 次伤害记录");
    readout.Text="拖动下方时间轴定位，按住 Shift 吸附判定帧。单击对象查看详情。";
    View.Content=Block(Docked(Map,top:Col(bar,notice),
     bottom:Col(strip,info,target,readout)),Back,7);
    Map.Readout=t=>readout.Text=t;
    Map.Changed=Details;Map.Pause=Pause;
    Map.Inspect=h=>Seek(h.Frame);
    strip.Jump=Seek;
    ticker.Tick+=(_,_)=>{
     int f=start+(int)(60*speed*clock.Elapsed.TotalSeconds);
     if(f!=Frame)Show(f);
     if(Frame>=scene.Last)Pause();
    };
    View.Deactivated+=(_,_)=>Pause();
    View.Closed+=(_,_)=>Pause();
    View.PreviewKeyDown+=(_,e)=>{
     if(e.Handled||e.Key==Key.ImeProcessed||Keyboard.Modifiers!=ModifierKeys.None||Keyboard.FocusedElement is ComboBox)return;
     if(e.Key==Key.Space&&!e.IsRepeat)Toggle();
     else if(e.Key==Key.Right)Seek(Frame+1);
     else if(e.Key==Key.Left)Seek(Frame-1);
     else if(e.Key==Key.Escape)View.Close();
     else return;
     e.Handled=true;
    };
    Show(film.Frame);
   }
   void Pause(){ticker.Stop();clock.Stop();play.Content="▶  播放";}
   void Toggle(){
    if(ticker.IsEnabled){Pause();return;}
    if(Frame==scene.Last)Show(0);
    start=Frame;play.Content="Ⅱ  暂停";clock.Restart();ticker.Start();
   }
   void Jump(int way){int f=scene.Next(Frame,way);Seek(f>=0?f:way==1?scene.Last:0);}
   internal void Seek(int n){Pause();Show(n);}
   void Show(int n){
    int f=Math.Clamp(n,0,scene.Last);
    Map.SetScene(scene,f);strip.Show(scene,f);Details();
   }
   void Details(){
    frame.Text=$"F{Frame} / {scene.Last}    {Frame/60d:0.000} 秒";
    var list=Map.Batch;
    info.Text=list.Length==0?"当帧无攻击判定":string.Join("    ",list.Take(4).Select(a=>$"{scene.Publisher(a)}  ·  {a.Name}   {a.Element}   {a.Outcome}"));
    var key=Map.Selection?.Key;
    var summary=scene.Row(Frame)[8].AsArray().Where(row=>key==null||key<=0||row[0].I()==key);
    target.Text=string.Join("     ",summary.Select(r=>{
     if(EncounterReadout.Special(r))return EncounterReadout.Visible(r)?EncounterReadout.Details(r):"";
     string hp=r.At(2)==null?"":"   生命 "+r[2].D().ToString("N0");
     string status=r.At(11)==null?r.At(4).Str():r[11].Yes()?r[3].D()>0?"   盾 "+r[3].D().ToString("0.##"):"":"   离场";
     return $"{r.At(10)} #{r[0]}{hp}{status}   {r[1]}";
    }));
   }
  }
 }
}
