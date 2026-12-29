using System.IO.Pipes;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Rotation;

internal sealed class McpCallRecord {
 public string Time {get;set;}="";
 public string Tool {get;set;}="";
 public bool Ok {get;set;}
 public string Summary {get;set;}="";
 public long DurationMs {get;set;}
}

internal sealed class McpException:Exception {
 public string Code {get;}
 public J Details {get;}
 public McpException(string code,string message,J details=null):base(message){Code=code;Details=details;}
}

internal sealed class McpBridgeReply {
 public bool Ok;
 public Obj Result;
 public string Code,Message;
 public J Details;
}

// Off by default. Opening the listener reuses the chosen preset only.
internal sealed partial class McpBridge {
 // Only authenticated package transfers get the compilation budget. The initial
 // read, ordinary tools and malformed messages retain the short request limit.
 internal static bool IsBundleTransfer(string command,Obj args)=>
  command=="workbench_file"&&args?["action"].Str() is "import" or "bundle";
 internal const int BundleBudgetMs=45000;
 readonly MainWin w;
 CancellationTokenSource cts;
 readonly List<McpCallRecord> recent=new();
 readonly Dictionary<string,CancellationTokenSource> watchers=new();
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint pid);
 internal bool Running {get;private set;}
 internal string InstanceId {get;private set;}="";
 internal string PipeName {get;private set;}="";
 internal string StartedAt {get;private set;}="";
 internal string LastError {get;private set;}
 internal string Token {get;private set;}="";
 internal IReadOnlyList<McpCallRecord> Recent=>recent;
 internal event Action Changed;
 internal event Action LogChanged;
 internal void Notify(){
  foreach(var id in watchers.Keys.Where(key=>!Running||!w.McpClientOwns(key)).ToArray()){
   if(watchers.Remove(id,out var old))old.Cancel();
  }
  Changed?.Invoke();
 }
 // Keep no process handles for read-only clients. An abrupt exit cannot
 // send close_client, so monitor the real local process for pending work.
 async Task WatchClient(string id,int pid){
  using var stop=new CancellationTokenSource();
  watchers.Add(id,stop);
  try{
   using var client=Process.GetProcessById(pid);
   await client.WaitForExitAsync(stop.Token);
  }catch(OperationCanceledException){return;}
  catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  finally{if(watchers.GetValueOrDefault(id)==stop)watchers.Remove(id);}
  if(!stop.IsCancellationRequested&&Running){w.ReleaseMcpClient(id);Notify();}
 }
 internal void UpdateMode(string mode){
  if(Running)try{
   var entry=new Obj{["protocol"]=1,["instanceId"]=InstanceId,["pid"]=Environment.ProcessId,["pipeName"]=PipeName,
    ["token"]=Token,["startedAt"]=StartedAt,["app"]="原神排轴",["mode"]=mode,["workbenchMode"]=w.ActiveWorkMode(this)};
   Store.Atomic(RegistryFile,entry.ToJsonString(Store.Pretty));
  }catch{Stop();LastError="本机授权状态刷新失败，连接已停止";}
  Notify();
 }
 internal string InstancesDir=>AboutInfo.McpDirectory;
 internal string RegistryFile=>string.IsNullOrEmpty(InstanceId)?"":Path.Combine(InstancesDir,InstanceId+".json");

 internal McpBridge(MainWin owner){
  w=owner;
  PreferredMode=LoadMode(ModeFile);
 }

 internal bool Start(string requested=null){
  if(MainWin.InLesson)return false;
  if(Running)return true;
  if(RuntimeHealth.Latest?.Problem("commands") is {} issue){LastError=issue+" 请在帮助菜单重新检查。";Changed?.Invoke();return false;}
  try{
   string suffix=Guid.NewGuid().ToString("N")[..8];
   InstanceId=Environment.ProcessId+"-"+suffix;
   PipeName="GenshinRotationLab.MCP.v1."+InstanceId;
   Token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
   StartedAt=DateTimeOffset.UtcNow.ToString("o",CultureInfo.InvariantCulture);
   Directory.CreateDirectory(InstancesDir);
   LastError=null;Running=true;
   var initial=w.BeginMcpSession(this,requested??PreferredMode);
   var registry=new Obj{
    ["protocol"]=1,["instanceId"]=InstanceId,["pid"]=Environment.ProcessId,["pipeName"]=PipeName,["token"]=Token,
    ["startedAt"]=StartedAt,["app"]="原神排轴",["mode"]=initial,["workbenchMode"]=w.ActiveWorkMode(this)
   };
   Store.Atomic(RegistryFile,registry.ToJsonString(Store.Pretty));
   cts=new CancellationTokenSource();
   var lifetime=cts.Token;string pipe=PipeName,credential=Token;
   _=Task.Run(()=>RunAsync(pipe,credential,lifetime));
   Changed?.Invoke();return true;
  }catch(Exception ex){
   LastError=ex.Message;Stop();TryDeleteRegistry();Changed?.Invoke();return false;
  }
 }

 internal void Stop(){
  if(!Running&&cts==null)return;
  Running=false;
  w.EndMcpSession(this);
  try{cts?.Cancel();}catch{}
  cts?.Dispose();cts=null;
  TryDeleteRegistry();
  Token="";Notify();
 }

 void TryDeleteRegistry(){
  if(string.IsNullOrEmpty(InstanceId))return;
  try{string file=RegistryFile;if(File.Exists(file))File.Delete(file);}catch{}
 }

 async Task RunAsync(string pipe,string credential,CancellationToken token){
  try{
   while(!token.IsCancellationRequested){
    using var server=new NamedPipeServerStream(pipe,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
    await server.WaitForConnectionAsync(token);
    try{await HandleConnectionAsync(server,credential,token);}catch(IOException){} // A dropped client must not stop the listener.
   }
  }catch(OperationCanceledException){}
  catch(Exception ex){
   // An old loop may finish after the user has already opened a new session.
   if(!token.IsCancellationRequested)_=w.Dispatcher.BeginInvoke(new Action(()=>{
    if(!token.IsCancellationRequested&&PipeName==pipe){LastError=ex.Message;Stop();}
   }));
  }
 }

 static bool FixedEquals(string a,string b){
  if(a==null||b==null)return false;
  byte[] x=Encoding.UTF8.GetBytes(a),y=Encoding.UTF8.GetBytes(b);
  return x.Length==y.Length&&CryptographicOperations.FixedTimeEquals(x,y);
 }

 static async Task<string> ReadRequest(Stream stream,CancellationToken lifetime){
  byte[] block=new byte[4096];using var bytes=new MemoryStream();
  while(true){
   int count=await stream.ReadAsync(block,lifetime);
   if(count==0)return null;
   int end=Array.IndexOf(block,(byte)'\n',0,count);
   bytes.Write(block,0,end<0?count:end);
   if(bytes.Length>1_000_000)throw new McpException("request_too_large","请求超过 1 MB 上限");
   if(end>=0)return Encoding.UTF8.GetString(bytes.GetBuffer(),0,(int)bytes.Length);
  }
 }
 async Task HandleConnectionAsync(NamedPipeServerStream server,string credential,CancellationToken token){
  long accepted=Stopwatch.GetTimestamp();
  using var linked=CancellationTokenSource.CreateLinkedTokenSource(token);linked.CancelAfter(10000);
  bool bundle=false;
  Obj response;
  try{
   string line=await ReadRequest(server,linked.Token);
   if(line==null)return;
    Obj request=null;
    try{request=J.Parse(line) as Obj;}catch{}
    if(request==null)response=McpErrorResponse("invalid_request","请求不是 JSON 对象");
    else if(request["protocol"]?.GetValueKind()!=JsonValueKind.Number||request["protocol"].D()!=RuntimeHealth.PipeProtocol)response=McpErrorResponse("protocol_mismatch","本机桥接协议版本必须为 1");
    else if(request["token"]?.GetValueKind()!=JsonValueKind.String||!FixedEquals(request["token"].Str(),credential))response=McpErrorResponse("unauthorized","会话凭据无效，请在桌面端重新开启 MCP 连接");
    else if(request["instanceId"]?.Str()!=InstanceId)response=McpErrorResponse("instance_mismatch","桌面实例编号不匹配，请重新获取上下文");
    else if(!Guid.TryParseExact(request["clientId"]?.Str(),"D",out var clientId))response=McpErrorResponse("invalid_request","需要本机客户端编号");
    else if(request.ContainsKey("commandContract")&&(request["commandContract"]?.GetValueKind()!=JsonValueKind.Number||request["commandContract"].D()!=RuntimeHealth.Contract))
     response=McpErrorResponse("command_mismatch","桌面与助手命令版本不一致，请更新配套文件并重新连接。");
    else if(request["args"] is not Obj)response=McpErrorResponse("invalid_argument","args 必须是对象");
    else if(!GetNamedPipeClientProcessId(server.SafePipeHandle,out uint pid)||pid==0||pid>int.MaxValue)
     response=McpErrorResponse("invalid_request","无法识别本机连接");
    else{
     string command=request["command"]?.Str()??"";
     Obj args=request["args"] as Obj??new Obj();
     string owner=clientId.ToString("N")+"."+pid;
     args["_client"]=owner;
     if(!Regex.IsMatch(command,@"\A[a-z_]{1,48}\z"))response=McpErrorResponse("invalid_request","命令名称无效");
     else{
      bundle=IsBundleTransfer(command,args);
      if(bundle){
       linked.Token.ThrowIfCancellationRequested();
       linked.CancelAfter(Math.Max(0,BundleBudgetMs-(int)Stopwatch.GetElapsedTime(accepted).TotalMilliseconds));
      }
      var reply=await ExecuteAsync(command,args,owner,(int)pid,linked.Token);
      response=reply.Ok?new Obj{["ok"]=true,["result"]=reply.Result??new Obj()}:
       McpErrorResponse(reply.Code??"error",reply.Message??"请求失败",reply.Details);
     }
    }
  }catch(OperationCanceledException)when(bundle&&!token.IsCancellationRequested){
   response=McpErrorResponse("package_timeout","模组包处理超时。请先检查模组管理器或交付文件夹，避免重复导入或导出。");
  }catch(OperationCanceledException){return;}
  catch(McpException error){response=McpErrorResponse(error.Code,error.Message);}
  catch(Exception){response=McpErrorResponse("bridge_error","本机请求处理失败");}
  try{
   // Only capture_canvas can create an image result. Do not apply text
   // redaction to its PNG bytes, even if the encoding contains long digits.
   if(response["result"]?["mimeType"]?.Str()!="image/png")MainWin.McpStripPrivate(response);
   var bytes=Encoding.UTF8.GetBytes(response.ToJsonString()+"\n");
   if(bytes.Length>4_000_000)bytes=Encoding.UTF8.GetBytes(McpErrorResponse("response_too_large","结果超过 4 MB，请缩小查询范围或分页").ToJsonString()+"\n");
   if(bundle){
    // A commit that already finished still needs a receipt. Never keep an
    // expired desktop session open merely to send it.
    using var send=CancellationTokenSource.CreateLinkedTokenSource(token);
    send.CancelAfter(2000);
    await server.WriteAsync(bytes,send.Token);
   }else await server.WriteAsync(bytes,linked.Token);
  }catch{}
 }

 static Obj McpErrorResponse(string code,string message,J details=null){
  var error=new Obj{["code"]=code,["message"]=message};if(details!=null)error["details"]=details.DeepClone();
  return new Obj{["ok"]=false,["error"]=error};
 }

 async Task<McpBridgeReply> ExecuteAsync(string command,Obj args,string owner,int pid,CancellationToken lifetime){
  var watch=Stopwatch.StartNew();
  return await w.Dispatcher.InvokeAsync(async ()=>{
   lifetime.ThrowIfCancellationRequested();
   McpBridgeReply reply;
   try{reply=new McpBridgeReply{Ok=true,Result=await w.McpDispatchAsync(command,args,InstanceId,lifetime)};}
   catch(OperationCanceledException)when(lifetime.IsCancellationRequested){throw;}
   catch(McpException e){reply=new McpBridgeReply{Ok=false,Code=e.Code,Message=e.Message,Details=e.Details};}
   catch(Exception){reply=new McpBridgeReply{Ok=false,Code="internal_error",Message="桌面命令处理失败，请检查当前文档或参数"};}
   if(reply.Ok&&w.McpClientOwns(owner)&&!watchers.ContainsKey(owner))_=WatchClient(owner,pid);
   // Never echo inbound IDs, document text or exception messages into the panel.
   string revision=reply.Result?["revision"]?.GetValueKind()==JsonValueKind.Number?" · 修订 "+reply.Result["revision"].I():"";
   Record(reply.Code=="unknown_command"?"未知命令":command,reply.Ok,(reply.Ok?"完成":reply.Code)+revision,watch.ElapsedMilliseconds);
   if(reply.Ok&&command is "close_client" or "preview_edits" or "apply_edits" or "discard_edits" or "redo_edit" or "undo_edit" or
      "focus_item" or "capture_canvas" or "run_simulation" or "start_optimization" or "export_package" or "cancel_job")Notify();
   return reply;
  },DispatcherPriority.Normal,lifetime).Task.Unwrap();
 }
 void Record(string tool,bool ok,string summary,long elapsed){
  recent.Insert(0,new McpCallRecord{Time=DateTime.Now.ToString("HH:mm:ss"),Tool=tool,Ok=ok,Summary=summary,DurationMs=elapsed});
  if(recent.Count>40)recent.RemoveRange(40,recent.Count-40);
  LogChanged?.Invoke();
 }
}

partial class MainWin {
 McpBridge mcp;
 Window mcpWindow;
 internal McpBridge Mcp {
  get{
   if(mcp==null){
    mcp=new McpBridge(this);
    mcp.Changed+=RefreshWorkspaceConnection;
   }
   return mcp;
  }
 }
 void OpenMcp()=>OpenMcpPanel();
 string McpStatusText()=>mcp?.Running!=true?"MCP · 关闭":
   workGrant!=null?"MCP · "+WorkModeName+(workGrant.Pending!=null?" · 有提案":""):
   GrantedDraft!=null?(mcpDebugId==null?"MCP · 草稿":"MCP · 草稿与调试"):
   mcpDebugId!=null?"MCP · 调试":"MCP · 只读";

 internal string McpClientConfigJson(){
  string node=Path.Combine(Root,"engine","js","node.exe"),server=Path.Combine(Root,"mcp","server.cjs");
  var config=new Obj{["mcpServers"]=new Obj{["genshin-rotation"]=new Obj{["command"]=node,["args"]=new Arr(server)}}};
  return config.ToJsonString(Pretty);
 }

 void OpenMcpPanel(){
  if(mcpWindow!=null&&mcpWindow.IsLoaded){mcpWindow.Activate();mcpWindow.Focus();return;}
  mcpWindow=new McpPanel(this){Owner=this};
  mcpWindow.Closed+=(_,_)=>mcpWindow=null;
  PreferenceTheme.Watch(mcpWindow);mcpWindow.Show();
 }

 sealed class McpPanel:Window {
  readonly MainWin w;
  readonly TextBlock state=T("",White,14,true),instanceInfo=T("",Dim,11),notice=T("",Dim,11),summary=T("",Dim,12),recentTitle=T("",White,12,true);
  readonly ListBox recentList=new(){Background=B("#171C23"),Foreground=B(White),BorderThickness=new Thickness(0),MinHeight=104};
  readonly StackPanel docs=new();readonly TextBox configBox=new();
  readonly Button toggle;
  readonly WrapPanel draftActions=new();
  readonly WrapPanel debugActions=new();
  readonly StackPanel workActions=new(),liveActions=new();
  readonly Expander extras=new(){Header="资源与单项授权",Foreground=B(Blue),Margin=M(0,5)};
  readonly TextBlock jobProgress=T("",Dim,11);
  readonly CheckBox continuous=new(){Content="该副本连续授权（免逐批批准）",Foreground=B(Gold),VerticalAlignment=VerticalAlignment.Center,Margin=M(6,4)};
  readonly TextBlock scope=Para("",Blue);
  internal McpPanel(MainWin owner){
   w=owner;Title="AI 连接 · MCP";Width=840;Height=Math.Min(820,DesktopBounds.Visible.Height);MinWidth=680;MinHeight=580;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;Background=B("#11161D");Foreground=B(White);FontFamily=owner.FontFamily;FontSize=13;
   toggle=Btn("开启连接",()=>{if(w.Mcp.Running)w.Mcp.Stop();else w.Mcp.Start();Refresh();},true);
   var head=Docked(Col(T("AI 连接 · 本机 MCP","#F1F6FC",19,true),T("外部 AI 客户端通过本机标准输入输出连接这里；关闭服务后手工排轴不受影响。","#8CA2BB",12)),right:toggle);
   head.Margin=new Thickness(0,0,0,8);
   state.Margin=new Thickness(0,4,0,0);instanceInfo.Margin=new Thickness(0,0,0,6);
    var permText=T("客户端可能将已授权内容交给模型。切换方案或重连保留所选档位。练度、截图和文件位置分别授权。","#9EB2C9",11.5);
    permText.TextWrapping=TextWrapping.Wrap;permText.TextTrimming=TextTrimming.None;permText.LineHeight=19;
    extras.Content=Col(scope,draftActions,debugActions,permText);
    var perm=Block(Col(T("连接权限","#9DCBFF",12,true),workActions,liveActions,extras),"#172535",10);
   perm.CornerRadius=new CornerRadius(8);perm.Margin=new Thickness(0,0,0,8);
   docs.Margin=new Thickness(0,0,0,4);
    var docsBox=new Border{Background=B("#151C24"),BorderBrush=B("#263445"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Padding=M(10,7),Child=new ScrollViewer{Content=docs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=126}};
   var docsTitle=Docked(T("当前可读的蓝图文档（选择 / 未保存修订来自桌面实时状态）","#AFC5DE",11.5),right:Btn("刷新",()=>Refresh(),false,"刷新文档和最近调用"));
   recentList.FontSize=11.5;
   configBox.IsReadOnly=true;configBox.TextWrapping=TextWrapping.Wrap;configBox.AcceptsReturn=true;configBox.Background=B("#0C1219");configBox.Foreground=B("#C4D6EB");configBox.BorderBrush=B("#2A3E54");configBox.FontFamily=new FontFamily("Cascadia Mono, Consolas");configBox.FontSize=11.5;configBox.Height=112;configBox.Padding=new Thickness(8);
   configBox.Text=w.McpClientConfigJson();
   var copy=Btn("复制客户端配置",()=>{try{Clipboard.SetText(w.McpClientConfigJson());notice.Text="已复制不含凭据的客户端配置。";}catch(Exception ex){notice.Text="复制失败："+ex.Message;}},false,"只包含本机 node 与 server.cjs 路径，不包含 token 或账号信息");
   var actions=new WrapPanel();actions.Children.Add(copy);actions.Children.Add(Btn("复制注册目录",()=>{try{Clipboard.SetText(w.Mcp.InstancesDir);notice.Text="已复制本机实例注册目录路径。";}catch(Exception ex){notice.Text="复制失败："+ex.Message;}}));
   var body=Col(head,state,instanceInfo,perm,docsTitle,docsBox,T("MCP 客户端配置（示例：Codex / 其他 stdio MCP 客户端）","#9CB4D0",11.5),configBox,actions,notice,summary,recentTitle,recentList);
   body.Margin=new Thickness(18,16,18,14);
   Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   w.Mcp.Changed+=OnChanged;w.Mcp.LogChanged+=RefreshLog;Closed+=(_,_)=>{w.Mcp.Changed-=OnChanged;w.Mcp.LogChanged-=RefreshLog;};
   Refresh();
  }
  void OnChanged(){if(IsLoaded)Dispatcher.BeginInvoke(new Action(Refresh));}
  void Refresh(){
   var b=w.Mcp;bool on=b.Running;
   var draft=w.GrantedDraft;
   w.RenderWorkAccess(workActions,on);
   bool preset=w.workGrant!=null;
   extras.Visibility=on?Visibility.Visible:Visibility.Collapsed;
   extras.Header=preset?"选择练度、蓝图、画布或交付位置":"选择资源或单独授权";
   liveActions.Children.Clear();
   if(w.mcpJobs.Count>0)liveActions.Children.Add(jobProgress);
   if(w.mcpWorking is {} running)liveActions.Children.Add(Btn("取消任务",()=>{running.Stop();Refresh();}));
   if(draft?.Pending!=null&&!draft.Continuous)liveActions.Children.Add(Btn("审阅蓝图改动",()=>w.ReviewMcpChange(draft),true));
   state.Text=on?"● 已连接 · "+w.WorkModeName:"○ 连接已关闭 · 已选"+AccessName(b.PreferredMode);state.Foreground=B(on?Green:Gold);
   debugActions.Children.Clear();
   if(on){
    if(w.workGrant?.Mode=="full")debugActions.Children.Add(Btn("项目与文件夹 ▾",w.ChooseWorkFiles,false,"选择允许打开的文件、交付目录或撤回授权"));
    if(preset)debugActions.Children.Add(Btn(w.workGrant.Profile==null?"选择练度与背包":"更换或停止共享练度",w.ChooseWorkProfile));
    if(w.mcpDebugId==null)debugActions.Children.Add(Btn("开启辅助调试（临时试排）",w.EnableMcpDebug,false,"允许固定种子试排与比较，最多 60 秒、4 次，单次限时 45 秒。不会替换当前结果。"));
    else{
     if(!preset)debugActions.Children.Add(Btn("关闭辅助调试",w.StopMcpDebug));
     if(!preset)debugActions.Children.Add(Btn(w.mcpViewId==null?"允许定位与移动播放头":"停止视图授权",w.ToggleMcpView,false,"允许选择节点、打开只读追踪图、移动桌面或技能时间轴播放头。截图仍需单独授权。"));
     if(w.mcpViewId!=null)debugActions.Children.Add(Btn(w.mcpCaptureId==null?"授权一次画布截图":"撤回截图授权",()=>{
      if(w.mcpCaptureId==null)w.ChooseMcpCapture();else w.AllowMcpCapture(null);
     }));
     if(!preset)debugActions.Children.Add(Btn(w.mcpOptimizeId==null?"允许副词条优化":"停止优化授权",w.ToggleMcpOptimizer,false,"固定帧目标，仅返回合法候选。最多两个部位、16 个候选，不替换配装。"));
     debugActions.Children.Add(Btn(w.mcpExport==null?"核准规则包副本导出":"撤回导出授权",w.ChooseMcpExport));

    }
   }
   draftActions.Children.Clear();
   if(!on||preset)continuous.IsChecked=w.workGrant?.Mode=="full";
   scope.Text=!on?"开启连接后可创建单独的临时副本。":draft==null?"需要改蓝图时，选择一份副本。原图保留。":
    $"{draft.Session.Doc.Name}   ·   修订 {draft.Session.Revision}   ·   {(draft.Continuous?"连续授权":"逐批审阅")}   ·   "+(draft.Pending==null?"没有待应用差异":draft.Pending.Approved?"已批准，待客户端应用":"有待应用差异");
   if(on&&draft==null){
    if(w.mcpDraft==null){
     draftActions.Children.Add(Btn("复制当前蓝图",()=>{
      try{w.OpenDraft(w.McpResolveDocument(new()).Session.Doc,continuous.IsChecked==true);}catch(Exception ex){Warn(ex.Message);}
     }));
     draftActions.Children.Add(Btn("霜印战技示例",async()=>{
      string id=b.InstanceId;bool allow=continuous.IsChecked==true;
      try{
       var actor=await ActorExample();
       if(b.Running&&b.InstanceId==id&&IsLoaded&&w.mcpDraft==null)
        w.OpenFrostDraft(actor,allow);
      }catch(Exception ex){Warn(ex.Message);}
     }));
     draftActions.Children.Add(Btn("选择工坊角色挂载位",()=>{
      try{w.ChooseActorDraft(continuous.IsChecked==true);}catch(Exception ex){Warn(ex.Message);}
     }));
    }else draftActions.Children.Add(Btn("重新授权现有副本",()=>w.AuthorizeDraft(w.mcpDraft,continuous.IsChecked==true)));
    if(!preset)draftActions.Children.Add(continuous);
   }else if(draft!=null){
    continuous.IsChecked=false;
    draftActions.Children.Add(Btn("查看草稿",()=>draft.Window.Activate()));

    draftActions.Children.Add(Btn("停止编辑副本",w.RevokeDraft));
   }
   toggle.Content=on?"停止连接":"开启连接 · "+AccessName(b.PreferredMode);toggle.Background=B(on?"#5A3438":"#2F68A6");
   instanceInfo.Text=on?$"实例 {b.InstanceId}  ·  PID {Environment.ProcessId}  ·  仅当前用户可连接":
    "启动软件不会开启连接。开启后生成新的实例编号与临时凭据。";
   if(b.PreferenceError!=null)instanceInfo.Text+="\n"+b.PreferenceError;
   if(b.LastError!=null)instanceInfo.Text+="\n错误："+b.LastError;
   docs.Children.Clear();
   var list=w.McpDocumentSummaries();
   if(list.Count==0)docs.Children.Add(Para("当前工作区没有蓝图编辑器/技能时间轴区域。打开蓝图后这里会列出其文档；其他数据仍可通过 get_context / read_frame 等只读工具查看。","#8195AD"));
   foreach(var d in list)docs.Children.Add(Para(d,"#C8D9EC"));
   RefreshLog();
   notice.Text="先开启连接，再启动或重连 MCP 客户端。客户端无需在配置文件中保存会话凭据。";
  }
  void RefreshLog(){
   var b=w.Mcp;
   var last=w.mcpJobs.Values.MaxBy(item=>item.Sequence);
   string phase=last?.Phase switch{"completed"=>"已完成","running"=>"运行中","cancelled"=>"已取消","cancelling"=>"正在取消","failed"=>"失败","timed_out"=>"超时",_=>"排队中"};
   string kind=last?.Kind switch{"optimization"=>"优化","export"=>"规则包导出",_=>"试排"};
   jobProgress.Text=last==null?"可试排临时副本，单次限时 45 秒":$"最近{kind}  {last.Id[..8]} · {phase}   {last.Progress}%  （保留 {w.mcpJobs.Count}/4）";
   if(last?.CleanupFailed==true)jobProgress.Text+=" 临时文件未能全部清理";
   summary.Text=$"最近调用（{b.Recent.Count}） · 仅在内存中保留最近 40 条记录";
   recentList.Items.Clear();
   foreach(var r in b.Recent)recentList.Items.Add($"{r.Time}  {r.Tool,-20}  {(r.Ok?"✓":"✕")}  {r.DurationMs,4}ms  {r.Summary}");
  }
 }
}
