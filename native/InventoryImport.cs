using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed class InventoryImport:Window {
  readonly MainWin win;
  readonly InventorySnapshot original;
  readonly ComboBox format=Pick(["自动识别","GOOD","莫娜","原魔","材料 CSV"],0,null,114);
  readonly ComboBox traveler=Pick(["旅行者 · 空","旅行者 · 荧"],0,null,122);
  readonly ComboBox filter=Pick(["全部状态","待复核与错误","新增","沿用","更新","重复","未扫描与未找到","跳过"],0,null,135);
  readonly ComboBox mode=Pick(["材料快照","增加流水","减少流水"],0,null,115);
  readonly CheckBox[] scope;
  readonly CheckBox missing,clear,subtract,repeat;
  readonly TextBox search=Box("",142);
  internal readonly DataGrid GridView=Table(("处理","Status",82),("类别","Kind",66),("名称 / 路径","Name",0),("数值","Value",160),("装备者","Who",90),("原因","Reason",210));
  readonly TextBlock message=Para("选择一个或多个本机文件，也可以拖入此窗口。预检不会修改已保存的背包。",Blue);
  readonly TextBlock summary=Para("仅导入有效记录。遇到重塑、强化、同部位占用或来源冲突时，需要逐件确认。",Dim);
  readonly TextBlock info=Para("",White);
  readonly StackPanel detail=Col(),actions=Col();
  readonly Button commit,stop,run,choose;
  readonly StackPanel options;
  internal readonly TextBox Correction=TextArea(134);
  readonly Obj fixes=new(), decisions=new();
  readonly HashSet<string> takeover=new();
  readonly string[] startPaths;
  readonly bool fromRoster,manual;
  Arr files;
  string[] names=[];
  List<InventoryLine> rows=[];
  CancellationTokenSource running;
  bool closing,writing;
  internal J Report{get;private set;}
  internal InventorySnapshot Saved{get;private set;}
  internal InventoryImport(MainWin main,Window owner,InventorySnapshot snapshot,string[] paths=null,Arr input=null,int flow=0){
   win=main;original=snapshot;startPaths=paths;files=input;
   fromRoster=files?.At(0)?["roster"]!=null;
   manual=files!=null&&!fromRoster;
   if(input!=null)names=[fromRoster?"本机展柜":"本机补录"];
   Owner=owner;Title="导入圣遗物与背包  /  "+win.InventoryProfileText(original.Profile);
   FontFamily=owner.FontFamily;FontSize=13;Foreground=B(White);Background=B(PanelBg);UseLayoutRounding=true;
   Width=Math.Min(1280,SystemParameters.WorkArea.Width);Height=Math.Min(838,SystemParameters.WorkArea.Height);
   MinWidth=512;MinHeight=350;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
   choose=Btn("选择文件",PickFiles,true);
   run=Btn("重新预检",async()=>await Prepare());
   stop=Btn("停止",()=>running?.Cancel());stop.IsEnabled=false;
   commit=Btn("确认导入",async()=>await Save(),true);commit.IsEnabled=false;
   mode.SelectedIndex=flow;
   scope=Labels.Select(v=>Check(v,true,_=>InvalidatePreview())).ToArray();
   subtract=Check("扣除命座天赋加成",false,_=>InvalidatePreview());
   missing=Check("全量盘点后标记未找到",false,_=>InvalidatePreview());
   clear=Check("显式清空空分区",false,_=>InvalidatePreview());
   repeat=Check("重新处理已导入文件",manual,_=>InvalidatePreview());
   missing.ToolTip="仅标记本次有有效数据且没有待复核行的完整分区。未选择的分区始终保留。";
   clear.ToolTip="只处理显式空列表或空材料对象。标为未找到并保留可回退批次。";
   subtract.ToolTip="仅当文件中的天赋已包含命座加成时勾选。展柜已保存基础天赋。";
   repeat.ToolTip="重复快照一般无需勾选。需要重新核对旧文件或再次记入流水时使用。";
   foreach(var b in new[]{format,traveler,mode})b.SelectionChanged+=(_,_)=>InvalidatePreview();
   choose.IsEnabled=input==null;format.IsEnabled=input==null;subtract.IsEnabled=!fromRoster&&!manual;mode.IsEnabled=!fromRoster;
   var heading=Wrap(T("目标档案",Dim,12),T(win.InventoryProfileText(original.Profile),Gold,14,true),
    T("  预检 → 逐件核对 → 保存批次",Dim,12));
   options=Col(heading,Wrap(choose,format,traveler,mode,subtract,repeat),Wrap(T("范围"),scope[0],scope[1],scope[2],scope[3],missing,clear));
   var fileInfo=Scroll(Block(info,Back,5));fileInfo.MaxHeight=84;
   var controls=Wrap(run,stop,filter,T("筛选"),search);
   search.ToolTip="名称、装备者、词条或复核原因";
   search.TextChanged+=(_,_)=>Filter();filter.SelectionChanged+=(_,_)=>Filter();
   var header=Block(Col(options,fileInfo,controls,summary),Bar,6);
   var table=Docked(GridView,bottom:Block(message,Back,5));
   GridView.SelectionChanged+=(_,_)=>ShowRow();
   GridView.SizeChanged+=(_,_)=>{
     GridView.Columns[5].Visibility=GridView.ActualWidth>=710?Visibility.Visible:Visibility.Collapsed;
     GridView.Columns[4].Visibility=GridView.ActualWidth>=535?Visibility.Visible:Visibility.Collapsed;
   };
   GridView.Columns[3].SortMemberPath="Rank";
   Correction.MaxLength=16384;Correction.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;Correction.MaxHeight=220;
   var side=Scroll(Block(Col(detail,actions,T("可纠正的原始字段",Blue,12,true),Correction,
    Wrap(Btn("校验并采用纠正",async()=>await Correct(),true),Btn("恢复原始行",async()=>{
     if(GridView.SelectedItem is InventoryLine r&&r.Token!=""){fixes.Remove(r.Token);decisions.Remove(r.Token);takeover.Remove(r.Token);await Prepare(r.Token);}
    })),Para("点上方按钮后才采用纠正，原文件保持不变。GOOD 与原魔按显示百分数，莫娜按比例填写。")),PanelBg,8));
   var footer=Block(Wrap(commit,Btn("取消并关闭",Close),T("无法识别及未确认的冲突会跳过。排轴快照不会随库存变化。",Dim,12)),Bar,6);
   Content=Fit(Docked(Split(true,table,side,.69,486,304),header,footer),852,565);
   AllowDrop=input==null;
   Drop+=async(_,e)=>{if(running==null&&e.Data.GetData(DataFormats.FileDrop) is string[] list){e.Handled=true;await Open(list);}};
   Loaded+=async(_,_)=>{
     if(startPaths!=null)await Open(startPaths);
     else if(files!=null)await Prepare();
   };
   Closing+=(_,e)=>{
    if(writing){e.Cancel=true;running?.Cancel();message.Text="正在停止写入，请稍候…";return;}
    closing=true;running?.Cancel();
   };
  }
  void InvalidatePreview(){
   commit.IsEnabled=false;Report=null;
   if(files!=null)message.Text="导入条件已改变，请重新预检。";
  }
  async void PickFiles(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="选择圣遗物或背包导出文件",Filter="原神背包与材料|*.json;*.csv|JSON|*.json|材料 CSV|*.csv"};
   if(dialog.ShowDialog(this)==true)await Open(dialog.FileNames);
  }
  void Busy(bool busy){
   options.IsEnabled=!busy;run.IsEnabled=!busy;stop.IsEnabled=busy;commit.IsEnabled=!busy&&Report?["state"]!=null;
   actions.IsEnabled=!busy;Correction.IsEnabled=!busy;GridView.IsEnabled=!busy;
  }
  async Task Open(string[] paths){
   if(running!=null)return;
   files=null;Report=null;rows.Clear();Filter();fixes.Clear();decisions.Clear();takeover.Clear();info.Text="";
   names=paths.Select(Path.GetFileName).ToArray();
   using var cts=running=new CancellationTokenSource();Busy(true);
   try{
    message.Text="正在只读载入…";
    files=await Task.Run(()=>InventoryStore.ReadFiles(paths,cts.Token));
    cts.Token.ThrowIfCancellationRequested();
   }catch(Exception e){files=null;message.Text=cts.IsCancellationRequested?"读取已停止。":e.Message;}
   finally{running=null;Busy(false);}
   if(files!=null&&!closing)await Prepare();
  }
  internal async Task Prepare(string prefer=null){
   if(running!=null)return;
   if(files==null){message.Text="请先选择或拖入 JSON / CSV 文件。";return;}
   using var cts=running=new CancellationTokenSource();
   Report=null;Busy(true);summary.Text="正在与本机快照逐件对照…";message.Text="可随时停止。";
   try{
    var hint=new[]{"auto","good","mona","genmo","csv"}[format.SelectedIndex];
    foreach(var file in files)file["hint"]=hint;
    var selected=new Arr();
    for(int i=0;i<Kinds.Length;i++)if(scope[i].IsChecked==true)selected.Add(Kinds[i]);
    var opts=new Obj{{"scope",selected},{"markMissing",missing.IsChecked==true},{"clear",clear.IsChecked==true?selected.Copy():new Arr()},
      {"traveler",traveler.SelectedIndex==1?"lumine":"aether"},{"subtract",subtract.IsChecked==true},{"repeat",repeat.IsChecked==true},
      {"delta",mode.SelectedIndex switch{1=>"add",2=>"subtract",_=>null}},{"decisions",decisions.Copy()},{"fixes",fixes.Copy()},
      {"takeover",new Arr(takeover.Select(x=>(J)x).ToArray())}};
    var report=await Task.Run(()=>InventoryStore.Preview(original,files,opts,cts.Token));
    cts.Token.ThrowIfCancellationRequested();if(closing)return;
    var prepared=new List<InventoryLine>();
    foreach(var row in report["rows"].AsArray()){
     prepared.Add(new InventoryLine(win,row["item"],row));
     if(prepared.Count%400==0){await Dispatcher.Yield(DispatcherPriority.Background);cts.Token.ThrowIfCancellationRequested();}
    }
    Report=report;rows=prepared;
    info.Text=string.Join("\n",report["files"].AsArray().Select((f,i)=>{
      string Range(string k)=>Label(k)+" "+(f["sections"][k]==null?"未提供":f["sections"][k].I()==0?"空":f["sections"][k].Str());
      return $"{i+1}　{names.ElementAtOrDefault(i)}　{InventoryView.Source(f)}　{string.Join(" · ",Kinds.Select(Range))}　采样 {Day(f["stamp"])}"+
       (f["extraFields"].I()>0?$"　略过 {f["extraFields"]} 个额外字段":"");
    }));
    summary.Text=string.Join("　",report["counts"].Pairs().Select(pair=>pair.Key+" "+pair.Value));
    var changes=report["batch"]["changes"].AsArray().Count;
    message.Text=changes==0?"没有待写入的变化。已处理的快照、缺省分区及空列表默认不改库存。":
      $"将写入 {changes} 处变化，{report["reviewCount"]} 条未通过复核。核对右侧详情后确认。";
    Filter(prefer);
   }catch(Exception e){
    Report=null;rows.Clear();Filter();summary.Text="未通过预检，原记录保留。";
    message.Text=cts.IsCancellationRequested?"已停止预检。":e.Message;
   }finally{running=null;Busy(false);}
  }
  void Filter(string prefer=null){
    var words=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    var shown=rows.Where(r=>words.All(w=>r.Search.Contains(w,StringComparison.OrdinalIgnoreCase))&&filter.SelectedIndex switch{
      1=>r.Status is "复核" or "无法识别",2=>r.Status=="新增",3=>r.Status=="沿用",4=>r.Status=="更新",5=>r.Status=="重复",
      6=>r.Status is "未扫描到" or "标记未找到",7=>r.Status=="跳过",_=>true}).ToList();
    GridView.ItemsSource=shown;
    GridView.SelectedItem=shown.FirstOrDefault(r=>r.Token==prefer)??shown.FirstOrDefault();
    if(GridView.SelectedItem!=null)GridView.ScrollIntoView(GridView.SelectedItem);
    ShowRow();
  }
  void ShowRow(){
    detail.Children.Clear();actions.Children.Clear();Correction.Clear();Correction.IsReadOnly=true;
    if(GridView.SelectedItem is not InventoryLine row){detail.Children.Add(Para("选择一行对照原始记录和换算结果。"));return;}
    var r=row.Preview;
    detail.Children.Add(T(row.Status+"  ·  "+row.Kind,row.Status is "无法识别" or "复核"?Gold:Green,15,true));
    if(row.Token!="")detail.Children.Add(Para("文件 "+(r["file"].I()+1)+"　"+r["path"]));
    if(row.Reason!="")detail.Children.Add(Para(row.Reason,Gold));
    if(r["note"]!=null)detail.Children.Add(Para(r["note"].Str(),Gold));
    detail.Children.Add(Para(win.InventoryDetail(row.Item),White));
    var prior=original.Items.FirstOrDefault(v=>v["id"].Str()==r["target"].Str());
    if(prior!=null&&row.Status is "更新" or "复核")detail.Children.Add(Para("原记录\n"+win.InventoryDetail(prior),Dim));
    if(row.Token==""||r["excluded"].Yes())return;
    Correction.IsReadOnly=false;Correction.Text=r["raw"]?.ToJsonString(Pretty)??"{}";
    var choices=Wrap(Btn(row.Status=="跳过"?"恢复导入":"跳过此行",async()=>await Decide(row,row.Status=="跳过"?"":"skip")));
    if(r["occupied"]!=null){
     var old=original.Items.FirstOrDefault(v=>v["id"].Str()==r["occupied"].Str());
     detail.Children.Add(Para("原占用　"+old?["name"]+"，仅解除背包装备关系。",Gold));
     choices.Children.Add(Btn("确认换装",async()=>{takeover.Add(row.Token);await Prepare(row.Token);},true));
    }else if(row.Status=="复核"){
      if(row.Type is "artifacts" or "weapons")choices.Children.Add(Btn("确认另存一件",async()=>await Decide(row,"new")));
      else choices.Children.Add(Btn("确认采用此条",async()=>await Decide(row,"accept"),true));
      if(r["candidates"] is Arr candidates&&candidates.Count>0){
       var items=candidates.Select(k=>original.Items.First(x=>x["id"].Str()==k.Str())).ToArray();
       var pick=Pick(items.Select(x=>{
         var item=new InventoryLine(win,x);return item.Id[..8]+" · "+item.Value+" · "+item.Who;
       }),0,null,268);
       var previous=Para(win.InventoryDetail(items[0]));
       pick.SelectionChanged+=(_,_)=>{if(pick.SelectedIndex>=0)previous.Text=win.InventoryDetail(items[pick.SelectedIndex]);};
       actions.Children.Add(Col(T("可能对应的旧件",Blue,12,true),pick,previous,Btn("关联所选旧件",async()=>await Decide(row,"link:"+items[pick.SelectedIndex]["id"]),true)));
      }
    }
    actions.Children.Add(choices);
  }
  internal async Task Correct(){
   if(running!=null||GridView.SelectedItem is not InventoryLine row||row.Token==""||Correction.IsReadOnly)return;
   try{
    if(Correction.Text.Length>16384||J.Parse(Correction.Text,documentOptions:new JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=32}) is not Obj)
     throw new InvalidDataException("请输入一条 JSON 对象，最多 16384 个字符。");
   }catch(Exception e)when(e is JsonException or InvalidDataException or ArgumentException){
    InvalidatePreview();
    message.Text="这次纠正尚未采用，请修正后重试。"+e.Message;
    return;
   }
   fixes[row.Token]=Correction.Text;decisions.Remove(row.Token);takeover.Remove(row.Token);await Prepare(row.Token);
  }
  async Task Decide(InventoryLine row,string action){
   if(running!=null)return;
   if(action=="")decisions.Remove(row.Token);else decisions[row.Token]=action;
   takeover.Remove(row.Token);await Prepare(row.Token);
  }
  internal async Task Save(){
   var report=Report;
   if(running!=null||report?["state"]==null)return;
   var excluded=report["counts"]["标记未找到"].I();
   if(excluded>0&&MessageBox.Show(this,$"将 {excluded} 件未扫描的物品标为未找到？它们将退出试配和预算，仍能回退。","确认本次全量盘点",MessageBoxButton.YesNo,
      MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   using var cts=running=new CancellationTokenSource();writing=true;Busy(true);
   try{
    Saved=await Task.Run(()=>InventoryStore.Commit(original,report,manual?"材料补录":fromRoster?"展柜导入":"文件导入",cts.Token));
   }catch(Exception e){message.Text=cts.IsCancellationRequested?"保存已取消，未发布此批次。":e.Message;}
   finally{running=null;writing=false;Busy(false);}
   if(Saved!=null)Close();
  }
 }
}
