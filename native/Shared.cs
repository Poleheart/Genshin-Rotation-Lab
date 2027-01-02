global using System.IO;
global using System.Windows;
global using System.Windows.Input;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using System.Windows.Controls;
global using System.Windows.Controls.Primitives;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Diagnostics;
global using System.Globalization;
global using System.Text.RegularExpressions;
global using System.Windows.Data;
global using System.Windows.Threading;
global using System.Collections.ObjectModel;
global using J=System.Text.Json.Nodes.JsonNode;
global using Obj=System.Text.Json.Nodes.JsonObject;
global using Arr=System.Text.Json.Nodes.JsonArray;
global using static Rotation.Ui;
global using static Rotation.Store;
namespace Rotation;

static class Store {
 internal const int MaxPlanSeconds=600,MaxPlanFrames=MaxPlanSeconds*60;
 public static string Root=FindRoot(), Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GenshinRotationLab","Native");
 public static JsonSerializerOptions Pretty=new(){WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
 static string FindRoot(){
   var p=new DirectoryInfo(AppContext.BaseDirectory);
   while(p!=null&&!File.Exists(Path.Combine(p.FullName,"core","bridge.cjs"))&&
     !File.Exists(Path.Combine(p.FullName,"RELEASE.json"))&&!File.Exists(Path.Combine(p.FullName,"engine","gcsim.exe")))p=p.Parent;
   return p?.FullName??AppContext.BaseDirectory;
 }
 // Engine reports contain typed JSON. Avoid formatting every point as a
 // string and parsing it again when drawing long timelines. Older imports
 // and editable fields can still supply their values as text.
 public static string Str(this J j)=>j is JsonValue v&&v.TryGetValue<string>(out var text)?text??"":j?.ToString()??"";
 public static double D(this J j,double fallback=0){
   if(j is JsonValue v){
     if(v.TryGetValue<double>(out var d))return double.IsFinite(d)?d:fallback;
     if(v.TryGetValue<int>(out var i))return i;
   }
   return double.TryParse(j.Str(),CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:fallback;
 }
 public static int I(this J j,int fallback=0)=>j is JsonValue v&&v.TryGetValue<int>(out var n)?n:(int)j.D(fallback);
 public static bool Yes(this J j)=>j is JsonValue v&&v.TryGetValue<bool>(out var b)?b:j.Str().Equals("true",StringComparison.OrdinalIgnoreCase);
 public static J At(this J j,int n)=>j is Arr a&&a.Count>n&&n>=0?a[n]:null;
 public static IEnumerable<KeyValuePair<string,J>> Pairs(this J j)=>j is Obj o?o:Enumerable.Empty<KeyValuePair<string,J>>();
 public static J Copy(this J n)=>n?.DeepClone();
 public static string F(double n,int digits=0)=>n.ToString("N"+digits,CultureInfo.InvariantCulture);
 public static void Atomic(string path,string data){
   Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{File.WriteAllText(tmp,data,new UTF8Encoding(false));File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static ProcessStartInfo StartInfo(string exe,string dir,params string[] args){
   var info=new ProcessStartInfo(exe){WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   foreach(var a in args)info.ArgumentList.Add(a);
   info.Environment.Remove("NODE_OPTIONS");info.Environment.Remove("NODE_PATH");
   return info;
 }
 public static void ApplySimulationBudget(ProcessStartInfo info){
   // Preferences belong to this process only. In particular, never edit the
   // parent environment or put hardware-specific settings in a shared plan.
   var limit=Preferences.Saved.Number("compute.workers");
   if(limit>0)info.Environment["ROTATION_WORKERS"]=limit.ToString(CultureInfo.InvariantCulture);
 }
 // The local desktop replay starts with the report and its frame count,
 // followed by each frame as a separate JSON value. Build the normal tree
 // before binding it and reject truncated or duplicate streams. An older
 // bridge sends the complete report in the first value.
 internal static async Task<J> ReadDesktopReplay(Stream input,CancellationToken token){
   Obj report=null;Arr frames=null;int count=0;
   var preparation=Task.CompletedTask;
   try{
    await foreach(var value in JsonSerializer.DeserializeAsyncEnumerable<J>(input,topLevelValues:true,cancellationToken:token)){
     if(report==null){
       report=value as Obj??throw new InvalidDataException("回放报告格式不正确");
       if(report["frames"] is Arr legacy&&legacy.Count is >0 and <=MaxPlanFrames+1)continue;
       if(report["frames"] is not JsonValue size||!size.TryGetValue<int>(out count)||count<1||count>MaxPlanFrames+1)
         throw new InvalidDataException("回放帧数无效");
       report["frames"]=frames=new Arr();
       preparation=ReportFrameIndex.Prepare(report,token);
     }else{
       if(frames==null||frames.Count>=count||value is not Arr)throw new InvalidDataException("回放帧格式不正确");
       frames.Add(value);
     }
    }
   }finally{
     await preparation;
   }
   if(report==null||frames!=null&&frames.Count!=count)throw new InvalidDataException("回放数据不完整");
   return report;
 }
 public static async Task<J> Bridge(string cmd,J plan=null,Obj extra=null,CancellationToken token=default,string tempRoot=null,int maxBytes=32_000_000){
   token.ThrowIfCancellationRequested();
   await RuntimeHealth.Require(cmd,token,plan?["interactive"] is Obj ix&&ix["enabled"]?.Yes()!=false,plan);
   if(cmd=="check"&&plan?["enemyBlueprint"] is J enemy)EnemyLibrary.Unpack(enemy);
   if(cmd=="check"&&EnemyLibrary.OverlayOf(plan) is J overlay)EnemyLibrary.Unpack(overlay);
   Obj q=extra??new();q["cmd"]=cmd;q["plan"]=plan.Copy();
   var info=StartInfo(Path.Combine(Root,"engine/js/node.exe"),Root,"--max-old-space-size=3072","core/bridge.cjs");
   var streamReplay=tempRoot==null&&cmd=="run";
   if(streamReplay)info.ArgumentList.Add("--desktop-replay");
   ApplySimulationBudget(info);
   if(tempRoot!=null)info.Environment["TEMP"]=info.Environment["TMP"]=tempRoot;
   using var p=Process.Start(info);
   using var cancel=token.Register(()=>{try{p.Kill(true);}catch{}});
   // The desktop response can contain tens of thousands of frames. Parse
   // the pipe as UTF-8 off the UI thread, without a second UTF-16 report.
   // For sandboxed requests keep enforcing the byte budget before parsing.
   var output=Task.Run(async ()=>{
    if(tempRoot==null){
      var pipe=p.StandardOutput.BaseStream;
      try{
        return streamReplay?await ReadDesktopReplay(pipe,token):await J.ParseAsync(pipe,cancellationToken:token);
      }catch(Exception error)when(error is JsonException or InvalidDataException){
        // Validation can fail before the child reaches EOF. Keep draining
        // so it can finish writing diagnostics and the exit wait can't hang.
        await pipe.CopyToAsync(Stream.Null,token);
        throw;
      }
    }
    var json=await p.StandardOutput.ReadToEndAsync(token);
    if(Encoding.UTF8.GetByteCount(json)>maxBytes)throw new McpException("budget_exceeded",$"结果超过 {maxBytes/1000000} MB，请缩短时长");
    return J.Parse(json);
   },token);
   try{
    var errors=p.StandardError.ReadToEndAsync();
    await p.StandardInput.WriteAsync(q.ToJsonString());p.StandardInput.Close();
    await p.WaitForExitAsync();token.ThrowIfCancellationRequested();
    if(p.ExitCode!=0)throw new Exception((await errors).Trim());
    return await output;
   }finally{
    // A cancelled write can fail before WaitForExitAsync. Let the owner
    // clean up the sandbox only once the child has actually exited.
    if(!p.HasExited){try{p.Kill(true);}catch(InvalidOperationException){}await p.WaitForExitAsync();}
    // If the child failed, surface its diagnostic instead of a secondary
    // parse error from a partial/empty response. Always finish the reader.
    if(!output.IsCompletedSuccessfully)await ((Task)output).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
   }
 }
 public static string RosterPath(string uid){
   if(!Regex.IsMatch(uid??"",@"\A[0-9]{9,10}\z"))throw new Exception("没有有效的游戏 UID，未写入练度库。");
   return Path.Combine(Home,"roster",uid+".json");
 }
 public static Obj ReadRoster(string uid){
   var f=RosterPath(uid);
   if(!File.Exists(f))return new Obj{{"uid",uid},{"characters",new Obj()}};
   var d=J.Parse(File.ReadAllText(f)).AsObject();
   if(d["uid"].Str()!=uid||d["characters"] is not Obj)throw new Exception("练度文件与 UID 不匹配，已停止写入。");
   return d;
 }
 public static (int saved,int skipped) SaveRoster(string uid,J records,string source){
   var d=ReadRoster(uid);int count=0,skipped=0;
   foreach(var row in records.AsArray()){
     var c=row["c"];string id=c?["id"].Str();
     if(string.IsNullOrEmpty(id)){skipped++;continue;}
     var old=d["characters"][id];
     if(old!=null && (row["count"].I()<old["count"].I() || row["notes"].ToJsonString().Length>2 && old["notes"].AsArray().Count==0 && row["notes"].AsArray().Any(v=>v.Str().Contains("未识别")||v.Str().Contains("缺少")))){skipped++;continue;}
     var entry=new Obj{{"c",c.Copy()},{"notes",row["notes"].Copy()},{"count",row["count"].I()},{"source",source},{"time",DateTime.Now.ToString("yyyy-MM-dd HH:mm")}};
     if(row["panel"] is Obj panel)entry["panel"]=panel.Copy();
     d["characters"][id]=entry;
     count++;
   }
   if(count>0)Atomic(RosterPath(uid),d.ToJsonString(Pretty));
   return (count,skipped);
 }
}
static class Ui {
 public const string Back="#191C20",PanelBg="#24272C",Bar="#30343A",Line="#3C4149",White="#E6E9EE",Dim="#A8B0BC",Blue="#83B9FA",Gold="#E5B75D",Green="#77D5AF";
 public static SolidColorBrush B(string color)=>PreferenceTheme.BrushFor(color);
 public static Dictionary<string,string> Palette=new(){{"electro","#BC9AFF"},{"hydro","#60B5FF"},{"pyro","#FF936C"},{"cryo","#81E8F7"},{"anemo","#5CE3BF"},{"geo","#F9CC71"},{"dendro","#B4D971"}};
 public static Thickness M(double x=4,double y=3)=>new(x,y,x,y);
 public static TextBlock T(string text,string color=White,double size=13,bool strong=false){
  var label=new TextBlock{Text=text,Foreground=B(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,Margin=M(5,3),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  PreferenceTheme.SetTextSize(label,size);return label;
 }
 public static TextBlock Para(string text,string color=Dim){var t=T(text,color,12);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;t.SetResourceReference(TextBlock.LineHeightProperty,"ParagraphHeight");return t;}
 public static Button Btn(string text,Action fn,bool accent=false,string tip=null){
  var x=new Button{Content=text,Margin=M(2,2),Padding=M(9,5),VerticalAlignment=VerticalAlignment.Center,ToolTip=tip,Background=B(accent?"#396AA3":"#363A41"),Foreground=B(White),Cursor=Cursors.Hand};
  x.SetResourceReference(ToolTipService.InitialShowDelayProperty,"HintDelay");
  x.SetResourceReference(Button.PaddingProperty,"NormalPadding");x.Click+=(_,_)=>fn();return x;
 }
 public static TextBox Box(string value="",double w=double.NaN,Action<string> changed=null){
  var x=new TextBox{Text=value??"",Width=w,MinHeight=27,Margin=M(3,2),Padding=M(5,3),VerticalContentAlignment=VerticalAlignment.Center};
  x.SetResourceReference(ToolTipService.InitialShowDelayProperty,"HintDelay");
  if(changed!=null)x.TextChanged+=(_,_)=>changed(x.Text);return x;
 }
 internal static (double Min,double Max) NumberLimits(string k,J j=null)=>k switch {
     "duration"=>(1,MaxPlanSeconds),"cycles"=>(1,200),"iterations"=>(1,1000),"fixedSeed"=>(1d,4294967295d),"delay"=>(1,120),
     "units"=>(.1,4),"targets"=>(1,5),"enemy"=>(1,200),"res"=>(-200,500),"freeze"=>(0,100),"pullWeight"=>(0,10000),"radius"=>(.1,10),"distance"=>(0,20),
     "particles"=>(0,60),"hurt"=>(0,999999),"hurtEvery"=>(.5,60),"hurtPoise"=>(0,9999),
     "level"=>(1,100),"cap"=>(20,100),"wl"=>(1,90),"wcap"=>(20,90),"refine"=>(1,5),
     "hp" when j?["level"]!=null=>(1,100),"hp"=>(1,999999999),"energy"=>(-1,200),"value"=>(0,99999),
     "gate"=>(.1,99999999),"armor"=>(-100,500),"weak"=>(0,200),"back"=>(0,500),
     "start"=>(0,180),"period"=>(.1,600),"window"=>(.1,300),_=>throw new ArgumentOutOfRangeException(nameof(k))
   };
 public static NumericField Number(J j,string k,double w=68,bool integer=true,Action after=null,Action<J> assign=null){
   var (min,max)=NumberLimits(k,j);
   var field=new NumericField(k=="hurtPoise"&&j[k]==null?"0":j[k].Str(),min,max,integer,v=>{
     J value;
     if(k=="fixedSeed")value=long.Parse(v,CultureInfo.InvariantCulture);else if(integer)value=int.Parse(v);else value=double.Parse(v,CultureInfo.InvariantCulture);
     if(assign!=null)assign(value);else j[k]=value;
     after?.Invoke();
   },w,dragScale:max>1000000&&j[k].D()>10000?1000:1);
   return field;
 }
 public static CheckBox Check(string name,bool on,Action<bool> changed){
  var x=new CheckBox{Content=name,IsChecked=on,Foreground=B(White),Margin=M(5,5),VerticalAlignment=VerticalAlignment.Center};
  x.SetResourceReference(FrameworkElement.StyleProperty,"WorkbenchCheck");
  x.Click+=(_,_)=>changed(x.IsChecked==true);return x;
 }
 public static ComboBox Pick(IEnumerable<string> items,int index=0,Action<int> selected=null,double w=double.NaN){
  var cb=new ComboBox{Margin=M(3,2),MinHeight=27,Width=w,ItemsSource=items.ToArray(),MaxDropDownHeight=430};
  cb.SetResourceReference(ToolTipService.InitialShowDelayProperty,"HintDelay");
  cb.SelectedIndex=index;
  if(selected!=null)cb.SelectionChanged+=(_,_)=>{if(cb.SelectedIndex>=0)selected(cb.SelectedIndex);};
  return cb;
 }
 public static ComboBox KeyPick(IEnumerable<(string key,string label)> items,string key,Action<string> pick,double w=double.NaN){
   var a=items.ToArray();return Pick(a.Select(x=>x.label),Array.FindIndex(a,x=>x.key==key),i=>pick(a[i].key),w);
 }
 public static StackPanel Row(params UIElement[] items){var p=new StackPanel{Orientation=Orientation.Horizontal};foreach(var x in items)p.Children.Add(x);return p;}
 public static StackPanel Col(params UIElement[] items){var p=new StackPanel();foreach(var x in items)p.Children.Add(x);return p;}
 public static WrapPanel Wrap(params UIElement[] items){var p=new WrapPanel();foreach(var x in items)p.Children.Add(x);return p;}
 public static Border Block(UIElement child,string color=PanelBg,double pad=0)=>new(){Background=B(color),Child=child,Padding=new Thickness(pad)};
 public static ScrollViewer Scroll(UIElement p)=>new(){Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 public static DockPanel Docked(UIElement center,UIElement top=null,UIElement bottom=null,UIElement left=null,UIElement right=null){
   var panel=new DockPanel{Background=B(PanelBg)};
   foreach(var (el,dock) in new[]{(top,Dock.Top),(bottom,Dock.Bottom),(left,Dock.Left),(right,Dock.Right)})if(el!=null){DockPanel.SetDock(el,dock);panel.Children.Add(el);}
   panel.Children.Add(center);return panel;
 }
 public static FrameworkElement Labelled(string title,FrameworkElement el,double width=120){
  var label=T(title,Dim,12);label.Width=width;return Docked(el,left:label);
 }
 public static DataGrid Table(params (string title,string key,double width)[] fields){
  var g=new PreferenceGrid{IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,CanUserAddRows=false,CanUserReorderColumns=true,CanUserResizeRows=false,AutoGenerateColumns=false,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=28,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,HorizontalGridLinesBrush=B("#30343A"),Background=B(PanelBg),Foreground=B(White),RowBackground=B(PanelBg),AlternatingRowBackground=B("#272B31"),BorderThickness=new Thickness(0),EnableRowVirtualization=true};
  var caption=Application.Current?.TryFindResource("AdaptiveColumnTitle") as DataTemplate;
  bool perHit=fields.Any(f=>f.key=="Critical");
  foreach(var (name,key,w) in fields){
    double minimum=key switch{
      "Frame"=>51,"Who" when perHit=>44,"Amount" when perHit=>84,"SourceDps"=>78,"SourceShare"=>60,
      "Skill" when perHit=>65,"Reaction" when perHit=>32,"Target" when perHit=>33,
      "Who" when name is "角色" or "归属"=>44,
      _=>w==0?110:30
    };
    g.Columns.Add(new BattleColumn(key){Header=name,HeaderTemplate=caption,Binding=new Binding(key),
      Width=w<=0?new DataGridLength(1,DataGridLengthUnitType.Star):new DataGridLength(w),MinWidth=minimum});
  }
  PreferenceTables.Register(g);return g;
 }
 public static GridSplitter Divider(bool vertical)=>new(){ShowsPreview=true,PreviewStyle=Application.Current?.TryFindResource("AreaResizePreview") as Style,Background=B("#101215"),ResizeDirection=vertical?GridResizeDirection.Columns:GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.PreviousAndNext,VerticalAlignment=VerticalAlignment.Stretch,HorizontalAlignment=HorizontalAlignment.Stretch};
 public static void Place(Grid g,UIElement e,int col,int row=0){Grid.SetColumn(e,col);Grid.SetRow(e,row);g.Children.Add(e);}
 public static Grid Split(bool vertical,UIElement a,UIElement b,double n,double min1=100,double min2=100){
   var g=new Grid();var one=n>1?new GridLength(n):new GridLength(n,GridUnitType.Star);var two=new GridLength(n>1?1:1-n,GridUnitType.Star);
   if(vertical){g.ColumnDefinitions.Add(new(){Width=one,MinWidth=min1});g.ColumnDefinitions.Add(new(){Width=new(5)});g.ColumnDefinitions.Add(new(){Width=two,MinWidth=min2});}
   else{g.RowDefinitions.Add(new(){Height=one,MinHeight=min1});g.RowDefinitions.Add(new(){Height=new(5)});g.RowDefinitions.Add(new(){Height=two,MinHeight=min2});}
   Place(g,a,0);Place(g,Divider(vertical),vertical?1:0,vertical?0:1);Place(g,b,vertical?2:0,vertical?0:2);return g;
 }
 public static Window Dialog(Window parent,string title,double width=700,double height=650)=>new(){Owner=parent,Title=title,Background=B(PanelBg),Foreground=B(White),FontFamily=parent.FontFamily,FontSize=13,Width=width,Height=height,MinWidth=Math.Min(490,width),MinHeight=Math.Min(height,320),WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,UseLayoutRounding=true};
 public static void Warn(string msg){
   MessageBox.Show(msg,"排轴工作台",MessageBoxButton.OK,MessageBoxImage.Information);
 }
}
