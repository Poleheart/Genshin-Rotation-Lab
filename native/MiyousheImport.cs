namespace Rotation;

// A single, disposable pipe to the optional SDK. Only UI states, the selected
// game UID and projected equipment cross it. Never pass credentials on the CLI.
sealed class MiyousheImport {
 static string Folder=>Path.Combine(Root,"sync");
 static string Runtime=>Path.Combine(Folder,"runtime");
 static bool Embedded=>File.Exists(Path.Combine(Runtime,"python.exe"));
 internal static string Python=>Embedded?Path.Combine(Runtime,"python.exe"):Path.Combine(Runtime,"Scripts","python.exe");
 static string Packages=>Embedded?Runtime:Path.Combine(Runtime,"Lib","site-packages");
 static bool HasPackage(string name)=>File.Exists(Path.Combine(Packages,name,"__init__.py"));
 internal static bool PhoneAvailable=>File.Exists(Python)&&HasPackage("PIL")&&File.Exists(Path.Combine(Folder,"mobile.py"))
     &&File.Exists(Path.Combine(Folder,"artifact-names.json"));
 internal static bool Available=>File.Exists(Python)&&HasPackage("genshin")&&HasPackage("PIL")&&HasPackage("qrcode")
     &&File.Exists(Path.Combine(Folder,"account.py"))&&File.Exists(Path.Combine(Folder,"verify.html"));
 internal const string SetupHint="尚未配置角色同步组件。请参阅程序目录下的「docs → 开发 → 构建与复测.md」中的「可选的角色同步组件」。仍可用 UID 同步公开展柜。";
 internal static ProcessStartInfo Worker()=>StartInfo(Python,Folder,"-I","-B","-u","account.py","mys");
 readonly Func<ProcessStartInfo> start;
 readonly ContentControl body=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
 readonly TextBlock[] steps=[T("1  扫码登录"),T("2  选择账号"),T("3  预览练度")];
 readonly Button refresh;
 readonly Button close;
 readonly TextBlock note=Para("使用第三方开源库 genshin.py 连接米游社。仅在手机上确认登录，请勿分享二维码。登录凭据只用于本次会话。");
 CancellationTokenSource attempt;
 internal Window Window {get;}
 internal string SavedUid {get;private set;}
 internal string SelectedUid {get;private set;}
 internal bool UsePhone {get;private set;}
 internal int Saved {get;private set;}
 internal int Skipped {get;private set;}
 internal MiyousheImport(Window owner, Func<ProcessStartInfo> worker=null){
   Window=Dialog(owner,"米游社扫码  /  国服原神",720,584);
   Window.MinHeight=422;
   start=worker??Worker;
   refresh=Btn("刷新二维码",Begin);
   close=Btn("取消",Window.Close);
   close.IsCancel=true;
   Window.Content=Docked(Block(body,PanelBg,15),
     Block(Wrap(steps[0],T("›",Dim),steps[1],T("›",Dim),steps[2]),Bar,8),
     Block(Docked(note,right:Wrap(refresh,close)),Bar,6));
   Window.ContentRendered+=(_,_)=>Begin();
   Window.Closed+=(_,_)=>{Stop();body.Content=null;};
 }
 void Stop(){
   var previous=attempt;
   attempt=null;
   previous?.Cancel();
   previous?.Dispose();
 }
 void Step(int index){
   for(int i=0;i<steps.Length;i++){
     steps[i].Foreground=B(i==index?Blue:i<index?Green:Dim);
     steps[i].FontWeight=i==index?FontWeights.SemiBold:FontWeights.Normal;
   }
   refresh.Visibility=index==0?Visibility.Visible:Visibility.Collapsed;
 }
 void Center(params UIElement[] items){
   var center=Col(items);
   foreach(var item in items.OfType<FrameworkElement>()){
     item.HorizontalAlignment=HorizontalAlignment.Center;
     if(item is TextBlock label){label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.Wrap;}
   }
   center.HorizontalAlignment=HorizontalAlignment.Center;
   center.VerticalAlignment=VerticalAlignment.Center;
   center.MaxWidth=460;
   body.Content=Scroll(center);
 }
 void Progress(string text){
   Center(T(text,Blue,15,true),new ProgressBar{IsIndeterminate=true,Height=4,Width=235,Margin=M(5,15),Foreground=B(Blue)});
 }
 void Error(string text){
   refresh.Visibility=Visibility.Visible;
   refresh.Content="重新扫码";
   Center(T("未完成同步",Gold,17,true),Para(text,White),Para("原练度已保留。可从安卓手机导入，或返回同步公开展柜。"),
     Btn("从手机详情页导入…",()=>{UsePhone=true;Window.Close();}));
 }
 internal static bool VerificationAddress(string url)=>
   Regex.IsMatch(url??"",@"\Ahttp://127\.0\.0\.1:[1-9][0-9]{3,4}/[-A-Za-z0-9_]{32}/\z")&&
   Uri.TryCreate(url,UriKind.Absolute,out var target)&&target.Port>=1024;
 void Verification(string url){
   if(!VerificationAddress(url))throw new InvalidDataException();
   var msg=Para("点击下方按钮，在电脑浏览器完成一次人机验证。请保持此窗口开启，无需等待手机推送。",White);
   var button=Btn("在浏览器验证",()=>{
     try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true})?.Dispose();}
     catch{msg.Text="无法打开浏览器，请检查系统默认浏览器后重试。";}
   },true);
   Center(T("战绩读取需要验证",Gold,17,true),msg,button,Para("此本机页面只处理本次验证，无需填写密码或短信验证码。"));
 }
 static BitmapImage Decode(string value){
   if(value.Length>100_000)throw new InvalidDataException();
   var bytes=Convert.FromBase64String(value);
   try{
     using var stream=new MemoryStream(bytes,false);
     var bmp=new BitmapImage();
     bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=stream;bmp.EndInit();
     if(bmp.PixelWidth!=bmp.PixelHeight||bmp.PixelWidth is < 100 or > 1536)throw new InvalidDataException();
     bmp.Freeze();return bmp;
   }finally{Array.Clear(bytes);}
 }
 void Code(string value){
   var image=new Image{Source=Decode(value),Width=245,Height=245,Stretch=Stretch.Uniform,SnapsToDevicePixels=true};
   RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
   var border=new Border{Background=Brushes.White,Child=image,HorizontalAlignment=HorizontalAlignment.Center,Margin=M(4,12),CornerRadius=new(4),Padding=new(3)};
   Center(T("请用米游社 App 扫一扫",White,17,true),border,
          Para("在手机上核对登录信息后确认。二维码失效时，请点击「刷新二维码」。"));
 }
 static bool IsUid(string uid)=>Regex.IsMatch(uid??"",@"\A[0-9]{9,10}\z");
 async Task<string> Choose(Arr roles,CancellationToken token){
   if(roles==null||roles.Count==0||roles.Any(item=>!IsUid(item["uid"].Str())))throw new InvalidDataException();
   var selected=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
   var choices=roles.Select(item=>item["server"].Str()+"    UID "+Preferences.ShowUid(item["uid"].Str())).ToArray();
   var list=Pick(choices,choices.Length==1?0:-1,null,315);
   var confirm=Btn("读取角色详情",()=>{
     if(list.SelectedIndex>=0)selected.TrySetResult(roles[list.SelectedIndex]["uid"].Str());
   },true);
   confirm.IsEnabled=list.SelectedIndex>=0;
   list.SelectionChanged+=(_,_)=>confirm.IsEnabled=list.SelectedIndex>=0;
   Step(1);
   Center(T("选择要同步的账号",White,17,true),Para("仅请求选中 UID 的角色、武器、天赋、命之座和已装备的圣遗物。"),
          list,confirm,Para("请在两分钟内选择。预览时可核对数据，再决定是否保存。"));
   return await selected.Task.WaitAsync(TimeSpan.FromSeconds(120),token);
 }
 async void Begin(){
   Stop();
   SelectedUid=null;
   attempt=new CancellationTokenSource();
   var token=attempt.Token;
   refresh.Content="刷新二维码";Step(0);Progress("正在获取二维码…");
   try{
     var result=await Receive(token);
     token.ThrowIfCancellationRequested();
     if(result!=null)await Preview(result,token);
   }catch(OperationCanceledException) when(token.IsCancellationRequested){}
    catch(TimeoutException){if(!token.IsCancellationRequested)Error("本次操作已超时，请重新扫码。");}
    catch(Exception){if(!token.IsCancellationRequested)Error("无法读取同步结果。请检查 sync 目录中的扫码组件和本机网络。");}
 }
 async Task<Obj> Receive(CancellationToken token){
   using var child=Process.Start(start());
   static void Kill(Process p){try{if(!p.HasExited)p.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
   using var canceled=token.Register(()=>Kill(child));
   // A traceback can contain private SDK data. Never display or save it.
   var drained=child.StandardError.BaseStream.CopyToAsync(Stream.Null);
   string uid=null;
   try{
     while(await child.StandardOutput.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(215),token) is string line){
       token.ThrowIfCancellationRequested();
       var msg=J.Parse(line);var data=msg["data"];
       switch(msg["type"].Str()){
         case "qr" when uid==null: Code(data.Str());break;
         case "scanned" when uid==null:
           Progress("已扫码，请在手机上确认登录");break;
         case "status":Step(1);Progress(data.Str());break;
         case "roles" when uid==null:
           uid=await Choose(data as Arr,token);
           token.ThrowIfCancellationRequested();
           SelectedUid=uid;
           Progress("正在读取所选账号的角色…");
           await child.StandardInput.WriteLineAsync(uid);
           child.StandardInput.Close();
           break;
         case "verification" when uid!=null:Verification(data.Str());break;
         case "account" when uid!=null&&data is Obj&&data["uid"].Str()==uid&&data["rows"] is Arr {Count:>0}:
           return data.AsObject();
         case "error":Error(data.Str());return null;
         default:throw new InvalidDataException();
       }
     }
     token.ThrowIfCancellationRequested();
     Error("同步进程已结束，未收到角色详情。请重新扫码。");return null;
   }finally{
     Kill(child);
     await child.WaitForExitAsync();
     await drained;
   }
 }
 internal static string ExportData(Arr rows)=>new Obj{
     ["format"]="RotationLab.Miyoushe.Characters",["version"]=1,["rows"]=rows.Copy()
 }.ToJsonString(Pretty);
 async Task Preview(Obj account,CancellationToken token){
   Step(2);Progress("正在核对武器、圣遗物和天赋…");
   var uid=account["uid"].Str();var rows=account["rows"].AsArray();
   var table=Table(("角色","Who",0),("等级","Level",50),("命座","Cons",50),("天赋","Skills",100),("武器","Weapon",136),("圣遗物","Parts",65),("核对项","Notes",165));
   var summary=Para("",Green);var message=Para("只更新此 UID 中本次识别的角色。新数据缺件更多时保留旧练度。");
   var detail=Para("选择角色查看完整核对项。",Blue);
   Arr records=null;
   table.SelectionChanged+=(_,_)=>{
     if(table.SelectedValue is not int index||records?.At(index) is not J row)return;
     var name=rows[index]["name"].Str();
     detail.Text=name+"   "+(row["notes"] is Arr notes?
       notes.Count==0?"未发现需要核对的项目。":string.Join(" · ",notes.Select(x=>x.Str())):"角色未识别，保存时跳过。");
   };
   table.SelectedValuePath="Index";
   void Save(){
     if(records==null||token.IsCancellationRequested)return;
     try{
       (Saved,Skipped)=SaveRoster(uid,records,"米游社");
       if(Saved==0){message.Text="没有可更新的练度，已有记录已保留。";return;}
       SavedUid=uid;Window.Close();
     }catch{message.Text="无法写入此 UID 的练度文件，请检查文件与目录权限。";}
   }
   void Export(){
     var file=new Microsoft.Win32.SaveFileDialog{Title="导出角色数据",Filter="角色数据 JSON|*.json",FileName="米游社-角色数据.json"};
     if(file.ShowDialog(Window)!=true)return;
     try{Atomic(file.FileName,ExportData(rows));message.Text="已导出角色数据。不含 UID、二维码或登录凭据。";}
     catch{message.Text="导出失败，请检查目标文件是否可写。";}
   }
   var save=Btn("保存到练度库",Save,true);
   var export=Btn("导出角色数据",Export,false,"仅导出筛选后的角色、武器、天赋、命之座与圣遗物数据，不含 UID 和登录信息。");
   CheckBox subtract=null;
   async Task ConvertRows(bool deduct){
     save.IsEnabled=false;subtract.IsEnabled=false;
     try{
       records=(await Bridge("import",extra:new Obj{{"rows",rows.Copy()},{"enka",false},{"subtract",deduct}},token:token)).AsArray();
       token.ThrowIfCancellationRequested();
       var count=records.Count(x=>x["c"]!=null);
       summary.Text=$"UID {Preferences.ShowUid(uid)}    返回 {rows.Count} 人    识别 {count} 人    未识别 {rows.Count-count} 人";
       table.ItemsSource=records.Select((record,i)=>{
         var c=record["c"];var raw=rows[i];
         return new{Index=i,Who=raw["name"].Str() is {Length:>0} name?name:raw["id"].Str(),Level=raw["level"].Str(),
           Cons=raw["actived_constellation_num"].Str(),Skills=c==null?"—":string.Join(" / ",c["talents"].AsArray().Select(x=>x.Str())),
           Weapon=raw["weapon"]?["name"].Str(),Parts=record["count"].I()+" / 5",
           Notes=c==null?"角色未识别，跳过":string.Join(" · ",record["notes"].AsArray().Select(x=>x.Str()))};
       }).ToArray();
       table.SelectedIndex=0;
       save.IsEnabled=count>0;
     }catch(OperationCanceledException) when(token.IsCancellationRequested){}
      catch{records=null;table.ItemsSource=null;summary.Text="无法解析角色练度，可导出角色数据进行核对。";}
     finally{subtract.IsEnabled=true;}
   }
   subtract=Check("扣除命座天赋加成",false,async value=>await ConvertRows(value));
   subtract.ToolTip="勾选后按命座扣除额外 3 级。单个角色有天赋超过 10 级时会自动扣除，勾选不会重复扣除。";
   close.Content="关闭";
   body.Content=Docked(table,Col(summary,Wrap(subtract,T("表中显示基础天赋等级",Dim,12))),Col(detail,message,Wrap(save,export)));
   await ConvertRows(false);
 }
}
