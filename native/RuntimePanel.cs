namespace Rotation;

partial class MainWin {
 bool runtimeLoaded;
 readonly CancellationTokenSource startupStop=new();
 Window runtimeWindow;
 // A missing engine is not a bad save. Defer loading (and auto-saving) the
 // last plan until the same startup window has a working base installation.
 async Task<bool> PrepareRuntime(){
  status.Text="正在检查本机运行组件…";
  var token=startupStop.Token;
  var report=await RuntimeHealth.Get(true,token);
  if(report.CanLoad)return true;

  var resume=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
  var parent=(Border)Content;
  var shell=RuntimePanel(report,true,token,()=>resume.TrySetResult());
  shell.MaxWidth=790;shell.VerticalAlignment=VerticalAlignment.Center;
  parent.Child=shell;
  await resume.Task.WaitAsync(token);
  token.ThrowIfCancellationRequested();
  parent.Child=status;status.Text="正在载入工作台…";
  return true;
 }
 void ShowRuntimeNote(){
  var report=RuntimeHealth.Latest;
  if(report==null||report.Healthy)return;
  var first=report.Parts.First(p=>p.Status!="ready");
  status.Text=first.Name+" · "+first.Message+"   帮助 → 运行检查";status.Foreground=B(Gold);
 }
 void ShowRuntimeHealth(){
  if(runtimeWindow?.IsVisible==true){runtimeWindow.Activate();return;}
  var dialog=runtimeWindow=Dialog(this,"运行检查",715,560);
  var cancel=new CancellationTokenSource();
  dialog.Closed+=(_,_)=>{cancel.Cancel();cancel.Dispose();runtimeWindow=null;};
  dialog.Content=RuntimePanel(RuntimeHealth.Latest,false,cancel.Token,dialog.Close);
  PreferenceTheme.Scale(dialog);
  dialog.Show();
 }
 static string RuntimeSummary(RuntimeReport r)=>string.Join("\n",new[]{
  $"原神排轴 · 桌面接口 {RuntimeHealth.Contract} · {r.Checked:yyyy-MM-dd HH:mm:ss}"}.Concat(
   r.Parts.Select(p=>p.Name+"  "+p.Version+"  "+p.Message)));
 FrameworkElement RuntimePanel(RuntimeReport initial,bool startup,CancellationToken token,Action complete,
    Func<CancellationToken,Task<RuntimeReport>> inspect=null){
  RuntimeReport current=initial;
  var body=Col();
  var stamp=Para("");
  Button again=null;
  async Task Review(){
   if(token.IsCancellationRequested||!again.IsEnabled)return;
   again.IsEnabled=false;stamp.Text="正在检查…";
   try{
    var refreshed=await (inspect?.Invoke(token)??RuntimeHealth.Get(true,token));
    if(token.IsCancellationRequested)return;
    current=refreshed;Draw();
    if(startup&&current.CanLoad){complete();return;}
    if(!startup&&inspect==null){
     if(!current.Commands.Ready&&mcp?.Running==true)mcp.Stop();
     if(current.Healthy&&status.Text.Contains("运行检查")){
      status.Text="运行检查通过   ·   可重新模拟";status.Foreground=B(Green);
     }else if(!current.Healthy)ShowRuntimeNote();
    }
   }catch(OperationCanceledException)when(token.IsCancellationRequested){}
   catch(Exception e){stamp.Text=e is RuntimeMismatch?e.Message:"检查失败。请核对程序文件并重试。";}
   finally{if(!token.IsCancellationRequested)again.IsEnabled=true;}
  }
  again=Btn(startup?"重新检查并继续":"重新检查",async()=>await Review(),true);
  again.Name="CheckRuntimeAgain";
  var buttons=Wrap(again,Btn("复制检查结果",()=>{
   try{Clipboard.SetText(RuntimeSummary(current));stamp.Text="已复制组件版本和结论，不含路径、方案或登录信息。";}
   catch{stamp.Text="剪贴板正忙，请稍后再试。";}
  }),Btn("打开程序目录",()=>{
   try{Process.Start(new ProcessStartInfo(Path.GetFullPath(Root)){UseShellExecute=true})?.Dispose();}
   catch{stamp.Text="无法打开目录，请在本机找到原神排轴.exe 所在位置。";}
  }),Btn(startup?"退出":"关闭",startup?Close:complete));
  void Draw(){
   body.Children.Clear();
   var message=current.Healthy?"组件匹配":current.CanLoad?"可以模拟，部分功能受限":"需要修复运行组件";
   body.Children.Add(Block(Col(T(message,current.Healthy?Green:Gold,19,true),
    Para((startup?"上次方案尚未打开，退出不会覆盖存档。":"检查只读取本机组件，不读取账号和排轴。")+
     $"    桌面接口 {RuntimeHealth.Contract}")),Back,12));
   foreach(var part in current.Parts){
    string state=part.Status switch{"ready"=>"正常","partial"=>"兼容模式",_=>"需修复"};
    string color=part.Status=="ready"?Green:Gold;
    var detail=Col(Wrap(T(state,color,13,true),T(part.Name,White,14,true),T(part.Version,Dim)),Para(part.Message,White));
    if(part.Status!="ready"){
     string tip=part.Key switch{
      "commands"=>"更新 mcp 文件夹后，在「AI 连接」重新开启本机助手。普通排轴不需要助手。",
      "engine"=>"请从同一版便携包恢复 engine 文件夹，或用同一版本的安装器修复。",
      _=>"请一起恢复 core 和 engine/js 文件夹，避免混用不同版文件。"
     };
     detail.Children.Add(Para(tip,Gold));
    }
    var card=Block(detail,Bar,10);card.Margin=new Thickness(0,5,0,0);
    body.Children.Add(card);
   }
   body.Children.Add(Para("替换文件后点「重新检查」。变更桌面程序本身时，请先保存并关闭，再重新打开。"));
   stamp.Text="最近检查   "+current.Checked.ToString("HH:mm:ss");
  }
  Draw();
  return Block(Docked(Scroll(body),bottom:Col(Block(stamp,PanelBg,5),buttons)),PanelBg,12);
 }
}
