using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 // 仅给宿主的本机接口。宿主仍须为背包单独验证接收方、任务及授权字段。
 // 两个令牌都是授权时临时生成，绝不向外返回持久目录号、UID 或历史批次号。
 InventoryAdvice openDigest;
 internal Obj InventoryPreviewGrant(){
   if(!Dispatcher.CheckAccess())return Dispatcher.Invoke(InventoryPreviewGrant);
   return openDigest?.Receipt();
 }
 internal Obj InventoryPreviewSummary(string profileId,string revision,string[] fields){
   if(!Dispatcher.CheckAccess())return Dispatcher.Invoke(()=>InventoryPreviewSummary(profileId,revision,fields?.ToArray()));
   return openDigest?.ReadApproved(profileId,revision,fields)??throw new InvalidOperationException("当前没有可用的背包预览授权。");
 }
 internal void InventoryPreviewRevoke(){
   if(!Dispatcher.CheckAccess()){Dispatcher.Invoke(InventoryPreviewRevoke);return;}
   openDigest?.Revoke("本次只读查询已撤销。");
 }
 sealed partial class InventoryAdvice:Window {
   readonly MainWin win;
   readonly InventoryDigest digest;
   readonly InventoryProfile target;
   readonly Dictionary<string,CheckBox> choices=new();
   readonly TextBox summary=TextArea(100,true),json=TextArea(100,true);
   readonly TextBlock status=Para("默认只在本机查看。复制和导出都需要单独选择。",Blue);
   readonly Button copy,export,allow,revoke;
   string handle,revision;
   string[] approved=[];
   readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
   readonly Func<DateTimeOffset> now;
   DateTimeOffset expires;
   internal Obj Preview{get;private set;}
   readonly TextBlock summaryTitle=T("",White,13,true),jsonTitle=T("",White,13,true);
   Obj displayed;
   internal J DisplayedJson=>J.Parse(json.Text);
   void Display(Obj value,bool request){
     displayed=value;
     summaryTitle.Text=request?"本次申请的字段  ·  本地解读":"本地解读  ·  只基于已选字段";
     jsonTitle.Text=request?"本次申请将读取的内容  ·  JSON":"已勾选的内容  ·  JSON";
     summary.Text=InventoryDigest.Explain(value);
     json.Text=value.ToJsonString(Pretty);
     summary.ScrollToHome();json.ScrollToHome();
   }
   internal InventoryAdvice(MainWin host,Window owner,InventorySnapshot snapshot,InventoryDigest payload,Func<DateTimeOffset> clock=null){
     win=host;digest=payload;target=snapshot.Profile;now=clock??(()=>DateTimeOffset.UtcNow);
     Owner=owner;Title="脱敏摘要  /  仅预览所选字段";
     FontFamily=owner.FontFamily;FontSize=13;Foreground=B(White);Background=B(PanelBg);UseLayoutRounding=true;
     Width=Math.Min(1090,SystemParameters.WorkArea.Width);Height=Math.Min(748,SystemParameters.WorkArea.Height);
     MinWidth=510;MinHeight=360;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
     copy=Btn("复制脱敏文本",CopyText);export=Btn("导出摘要 JSON",Export);
     allow=Btn("允许本次只读查询",Permit);revoke=Btn("撤销",()=>Revoke("授权已撤销，本地预览仍可查看。"));
     var toggles=Wrap();
     foreach(var (key,label) in InventoryDigest.Fields.Where(f=>digest.Available.Contains(f.Key))){
       var cb=Check(label,key is "coverage" or "trial",_=>Refresh());
       choices.Add(key,cb);toggles.Children.Add(cb);
     }
     var header=Block(Col(T("按字段预览",Gold,16,true),toggles,
       Para("默认仅在本机预览。出现 MCP 请求时，下方两栏只显示该请求将读取的字段。角色、队伍与物品使用本次临时编号。"),
       Para("点击允许仅开放本面板所选字段，最长 10 分钟。外部接收方仍需另行授权。改变字段、库存变化、撤销或关闭即失效。")),Bar,7);
     var left=Docked(summary,summaryTitle);
     var right=Docked(json,jsonTitle);
     var footer=Block(Col(sharing,status,Wrap(copy,export,allow,revoke,Btn("关闭",Close))),Bar,5);
     Content=Fit(Docked(Split(true,left,right,.49,285,300),header,footer),710,470);
     PreferenceTheme.Watch(this);
     timer.Tick+=(_,_)=>{UpdateMcp();if(now()>=expires)Revoke("已超过 10 分钟，本次授权失效。");};
     StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Revoke("面板已最小化，本次授权失效。");};
     IsVisibleChanged+=(_,_)=>{if(!IsVisible)Revoke("面板已隐藏，本次授权失效。");};
     Closed+=(_,_)=>Revoke("");
     Refresh();
   }
   bool Current()=>IsLoaded&&IsVisible&&WindowState!=WindowState.Minimized&&InventoryStore.Unchanged(target);
   bool Active()=>win.openDigest==this&&handle!=null&&revision!=null&&now()<expires&&Current();
   void Refresh(){
    Revoke("只在本机预览。选择改变后，旧授权自动失效。");
    var keys=choices.Where(p=>p.Value.IsChecked==true).Select(p=>p.Key).ToArray();
    Preview=digest.Select(keys);Display(Preview,false);
    copy.IsEnabled=export.IsEnabled=allow.IsEnabled=keys.Length>0;
   }
   internal void SelectFields(params string[] fields){
     foreach(var (k,c) in choices)c.IsChecked=fields.Contains(k);
     Refresh();
   }
   internal void Permit(){
     if(!Current()){Revoke("库存已有变化或面板不可用，请重新预览。");return;}
     var keys=Preview["fields"].Pairs().Select(p=>p.Key).ToArray();
     if(keys.Length==0){Revoke("请先选择字段。");return;}
     win.InventoryPreviewRevoke();
     handle=Guid.NewGuid().ToString("N");revision=Guid.NewGuid().ToString("N");
     expires=now().AddMinutes(10);approved=keys;win.openDigest=this;timer.Start();
     session=win.mcp?.Running==true?win.mcp.InstanceId:null;
     allow.IsEnabled=false;revoke.IsEnabled=true;
     status.Text=$"已允许本机查询 {keys.Length} 个字段，到 {expires.LocalDateTime:HH:mm:ss} 失效。"+(session==null?"MCP 未连接，此次只限本机预览。":"如有 MCP 申请，请核对请求码并单独授权。");
   }
   internal void Revoke(string message){
     if(win.openDigest==this)win.openDigest=null;
     timer.Stop();handle=revision=null;approved=[];ResetMcp();
     revoke.IsEnabled=false;allow.IsEnabled=choices.Values.Any(c=>c.IsChecked==true);
     if(message.Length>0)status.Text=message;
   }
   internal Obj Receipt(){
    if(!Active()){Revoke("授权已失效。请检查库存版本或重新预览。");return null;}
    return new Obj{{"profileId",handle},{"revision",revision},{"task","inventory-advice"},
      {"fields",new Arr(approved.Select(x=>(J)x).ToArray())},{"expiresUtc",expires.ToString("O",CultureInfo.InvariantCulture)}};
   }
   internal Obj ReadApproved(string profileId,string rev,string[] fields){
    if(!Active()){Revoke("授权已失效。请检查库存版本或重新预览。");throw new InvalidOperationException("背包预览已失效。");}
    if(handle!=profileId||revision!=rev||fields==null||fields.Length==0||fields.Length>approved.Length||
        fields.Distinct().Count()!=fields.Length||fields.Any(f=>!approved.Contains(f)))throw new InvalidOperationException("本次授权不包含所请求的档案、版本或字段。");
    return digest.Select(fields);
   }
   void CopyText(){
     if(!Current()){Revoke("背包版本已更新，请先刷新。");return;}
     try{Clipboard.SetText(summary.Text);status.Text="已复制本地解读，未附 UID、备注或原始档案。";}catch(Exception e){status.Text=e.Message;}
   }
   void Export(){
     var selected=displayed;
     var file=new Microsoft.Win32.SaveFileDialog{FileName="练度脱敏摘要.json",Filter="所选字段 JSON|*.json"};
     if(file.ShowDialog(this)!=true)return;
     if(!Current()){Revoke("背包版本已更新，请先刷新。");return;}
     if(selected!=displayed){status.Text="预览内容已经改变，请重新核对后导出。";return;}
     try{Atomic(file.FileName,selected.ToJsonString(Pretty));status.Text="已导出当前显示的 JSON。已复制或导出的内容无法随授权撤销。";}
     catch(Exception e){status.Text=e.Message;}
   }
 }
}
