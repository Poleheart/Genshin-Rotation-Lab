using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryImport:Window {
  readonly MainWin win;
  readonly InventorySnapshot original;
  readonly ComboBox format=Pick(["自动识别","GOOD","莫娜","原魔","材料 CSV"],0,null,114);
  readonly ComboBox traveler=Pick(["旅行者 · 自动","旅行者 · 空","旅行者 · 荧"],0,null,133);
  readonly ComboBox filter=Pick(["全部状态","待复核与错误","新增","沿用","更新","重复","未扫描与未找到","跳过","仅存档的圣遗物"],0,null,135);
  readonly ComboBox mode=Pick(["材料快照","增加流水","减少流水"],0,null,115);
  readonly CheckBox[] scope;
  readonly CheckBox missing,clear,subtract,repeat;
  readonly TextBox search=Box("",142);
  internal readonly DataGrid GridView=Table(("处理","Status",82),("类别","Kind",66),("名称 / 路径","Name",0),("数值","Value",160),("装备者","Who",90),("原因","Reason",210));
  readonly TextBlock message=Para("先预检，再确认导入。预检不会修改练度库或当前排轴。",Blue);
  readonly TextBlock summary=Para("仅导入有效记录。遇到重塑、强化、同部位占用或来源冲突时，需要逐件确认。",Dim);
  readonly TextBlock info=Para("",White);
  readonly StackPanel detail=Col(),actions=Col();
  readonly UniformGrid sections=new(){Rows=1,Columns=4};
  string section="";
  internal void SelectSection(string kind){
   if(showDates||WalletVisible){showDates=false;RefreshKamera();}
   section=section==kind?"":kind;
   ShowSections();
   Filter();
  }
  void ShowSections(){
   sections.Children.Clear();
   if(Report?["sections"] is not Obj groups)return;
   foreach(string key in Kinds){
    var s=groups[key];
    bool absent=s["mode"].Str()=="omitted",empty=s["mode"].Str()=="empty",off=!s["selected"].Yes();
    int unknown=s["unknown"].I(),review=s["review"].I();
    var headline=Label(key)+"    "+s["base"].I()+"  →  "+s["after"].I();
    string state=off?"未勾选":absent?"未提供":empty?"空栏目":"提供 "+s["incoming"].I()+" 项";
    string text=off||absent||empty&&s["writes"].I()==0?state+" · 已保留 "+s["retained"].I()+" 项":
      "新增 "+s["added"].I()+"  更新 "+s["updated"].I()+"  未识别 "+unknown;
    if(s["dateEdits"].I()>0)text="补录日期 "+s["dateEdits"].I()+" 位 · 练度更新 "+s["updated"].I();
    string when=s["lastScan"]!=null?"上次采样 "+Day(s["lastScan"]):"上次导入 "+Day(s["lastImport"]);
    string tail=off||absent||empty&&s["writes"].I()==0?(s["base"].I()>0?when:"无已有记录"):
     "待复核 "+review+"  未扫描 "+s["absent"].I()+"  未找到 "+s["missing"].I();
    var button=Btn("",()=>SelectSection(key),false,state+"  ·  "+when+"\n已保留 "+s["retained"].I()+"  沿用 "+s["unchanged"].I()+"  重复 "+s["repeated"].I()+"  跳过 "+s["skipped"].I()+
      "\n单击只看本栏，再次单击查看全部。未扫描到的记录保留，标记未找到的记录不计入试配。");
    button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    button.Content=Col(T(headline,section==key?Green:White,13,true),T(text,unknown>0?Gold:Dim,12),T(tail,review>0||s["missing"].I()>0?Gold:Dim,12));
    button.Background=B(key==section?"#30506B":"#252E38");button.Tag="import-section-"+key;
    sections.Children.Add(button);
   }
  }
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
  internal InventoryImport(MainWin main,Window owner,InventorySnapshot snapshot,string[] paths=null,Arr input=null,int flow=0,KameraFiles packet=null){
   win=main;original=snapshot;startPaths=paths;files=input;
   fromRoster=files?.At(0)?["roster"]!=null;
   manual=files!=null&&!fromRoster;
   if(input!=null)names=[fromRoster?"本机展柜":"本机补录"];
   Owner=owner;Title="导入圣遗物与背包  /  "+win.InventoryProfileText(original.Profile);
   FontFamily=owner.FontFamily;FontSize=13;Foreground=B(White);Background=B(PanelBg);UseLayoutRounding=true;
   Width=Math.Min(1280,DesktopBounds.Visible.Width);Height=Math.Min(838,DesktopBounds.Visible.Height);
   MinWidth=512;MinHeight=350;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
   choose=Btn("选择文件",PickFiles,true,"选择一个或多个 JSON / CSV 文件  ·  Ctrl+O");
   folder=Btn("扫描目录…",PickFolder,false,"按时间选择 Inventory Kamera 导出的 GenshinData 文件  ·  Ctrl+Shift+O");
   help=Btn("支持的文件",()=>ToggleGuide(true),false,"查看格式和文件名示例，保留本次预检。");
   back=Btn("返回预检",()=>ToggleGuide(false),true);
   cancel=Btn("关闭",Close);
   run=Btn("重新预检",async()=>await Prepare());
   stop=Btn("停止",()=>running?.Cancel(),false,"停止当前操作  ·  Esc");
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
   traveler.Tag="inventory-traveler";repeat.Tag="inventory-repeat";
   traveler.ToolTip="扫描文件未区分空和荧时自动沿用当前档案。首次使用按空预览，也可改选荧。";
   traveler.SelectionChanged+=(_,_)=>{
    // An approval for a particular Traveler must not carry over to the other one.
    foreach(var row in rows)
     if(row.Token!=""&&row.Type=="characters"&&GearOwner(row.Item?["key"].Str())=="traveler"&&
        decisions[row.Token].Str()=="accept")decisions.Remove(row.Token);
    InvalidatePreview();
   };
   foreach(var b in new[]{format,mode})b.SelectionChanged+=(_,_)=>InvalidatePreview();
   if(input!=null)format.Visibility=subtract.Visibility=Visibility.Collapsed;
   if(fromRoster)mode.Visibility=Visibility.Collapsed;
   var profile=Para(win.InventoryProfileText(original.Profile),Gold);
   profile.FontWeight=FontWeights.SemiBold;
   var heading=Docked(profile,left:T("目标档案",Dim,12),right:Row(previewSources,help,back));
   heading.Background=B(Bar);
   extraOptions=Col(Wrap(format,mode,subtract,repeat),Wrap(missing,clear));
   extraOptions.Visibility=manual||flow!=0?Visibility.Visible:Visibility.Collapsed;
   toggleOptions=Btn("导入选项 ▾",()=>{
    extraOptions.Visibility=extraOptions.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    UpdateOptions();
   },false,"格式、材料流水、重复文件与全量盘点");
   if(manual)traveler.Visibility=Visibility.Collapsed;
   options=Col(Wrap(T("导入范围",Dim),scope[0],scope[1],scope[2],scope[3],traveler,toggleOptions),extraOptions,optionNote);
   UpdateOptions();
   var fileInfo=Scroll(Block(info,Back,5));fileInfo.MaxHeight=84;
   var controls=Wrap(filter,T("搜索"),search,Btn("清除筛选",()=>{
    section="";filter.SelectedIndex=0;search.Clear();ShowSections();Filter();
   }));
   search.ToolTip="名称、装备者、词条或复核原因  ·  Ctrl+F";
   search.TextChanged+=(_,_)=>Filter();filter.SelectionChanged+=(_,_)=>Filter();
   tabs.Visibility=Visibility.Collapsed;
   var header=Block(Col(options,fileInfo,sections,tabs,summary),Bar,6);
   GridView.SelectionChanged+=(_,_)=>ShowRow();
   GridView.SizeChanged+=(_,_)=>{
     GridView.Columns[5].Visibility=GridView.ActualWidth>=710?Visibility.Visible:Visibility.Collapsed;
     GridView.Columns[4].Visibility=GridView.ActualWidth>=535?Visibility.Visible:Visibility.Collapsed;
   };
   GridView.Columns[3].SortMemberPath="Rank";
   Correction.MaxLength=16384;Correction.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;Correction.MaxHeight=220;
   toggleCorrection=Btn("纠正原始字段 ▾",ToggleCorrection,false,"查看并纠正当前行的 JSON，原文件保持不变。");
   correctionPane=Col(Correction,
    Wrap(Btn("校验并采用纠正",async()=>await Correct(),true),Btn("恢复原始行",async()=>{
     if(GridView.SelectedItem is InventoryLine r&&r.Token!=""){fixes.Remove(r.Token);decisions.Remove(r.Token);takeover.Remove(r.Token);await Prepare(r.Token);}
    })),Para("点上方按钮后才采用纠正，原文件保持不变。GOOD 与原魔按显示百分数，莫娜按比例填写。"));
   correctionPane.Visibility=Visibility.Collapsed;
   side=Scroll(Block(Col(detail,actions,toggleCorrection,correctionPane),PanelBg,8));
   var feedback=Scroll(message);feedback.MaxHeight=76;feedback.VerticalContentAlignment=VerticalAlignment.Center;
   var footer=Docked(feedback,right:Row(stop,run,cancel,commit));footer.Background=B(Back);
   listPane=Docked(Split(true,GridView,side,.69,486,304),controls);body.Children.Add(listPane);
   guide=BuildGuide();
   var notice=Col(noticeTitle,noticeBody);notice.MaxWidth=540;notice.Margin=M(18,16);
   notice.VerticalAlignment=VerticalAlignment.Center;
   pending=notice;pending.Tag="inventory-pending";
   var resultPane=new Grid();resultPane.Children.Add(body);resultPane.Children.Add(pending);
   preview=Fit(Docked(resultPane,header),852,560);
   var center=new Grid();center.Children.Add(guide);center.Children.Add(preview);
   Content=Docked(center,Block(heading,Bar,7),Block(footer,Back,7));
   RefreshImportView();
   KeyDown+=ImportKeys;
   AllowDrop=true;
   Loaded+=async(_,_)=>{
     if(startPaths!=null)await Open(startPaths,packet:packet);
     else if(files!=null)await Prepare();
   };
   Closing+=(_,e)=>{
    if(writing){e.Cancel=true;running?.Cancel();message.Text="正在停止写入，请稍候…";return;}
    closing=true;running?.Cancel();ResetKamera();
   };
  }
  void InvalidatePreview(bool keepEdit=false){
   Report=null;ShowSections();dateChoices.Clear();
   if(!keepEdit){
    rows.Clear();Filter();summary.Text="";info.Text=string.Join("、",names);
    noticeTitle.Text="导入条件已改变";
    noticeBody.Text="调整好范围或选项后，点右下角「重新预检」。上次结果已清除，当前档案保持不变。";
   }
   UpdateOptions();RefreshKamera();
   if(files!=null)message.Text="导入条件已改变，请重新预检。";
  }
  async void PickFiles(){
   if(running!=null)return;
   var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="选择背包文件（可多选，Inventory Kamera 优先选 genshinData_GOOD）",
    Filter="可导入的文件（JSON、材料 CSV）|*.json;*.csv|Inventory Kamera 主文件|genshinData_GOOD_*.json|背包或圣遗物（GOOD、莫娜、原魔）|*.json|材料 CSV|*.csv"};
   if(dialog.ShowDialog(this)==true)await Open(dialog.FileNames);
  }
  void Busy(bool busy){
   preview.IsEnabled=!busy;
   RefreshImportView();
  }
  internal bool AcceptsFiles=>!manual&&!fromRoster;
  internal string DropLabel=>win.InventoryProfileText(original.Profile);
  internal bool DefaultDropOptions=>format.SelectedIndex==0&&mode.SelectedIndex==0&&
   scope.All(c=>c.IsChecked==true)&&traveler.SelectedIndex==0&&
   new[]{missing,clear,repeat,subtract}.All(c=>c.IsChecked!=true);
  internal async Task Open(string[] paths,bool dropped=false,KameraFiles packet=null){
   if(running!=null||manual||fromRoster||closing)return;
   if(paths.Length==1&&packet==null){
    try{
     var path=InventoryStore.LocalInput(paths[0]);
     if(Directory.Exists(path)){
      paths=await PickBatch(path);
      if(paths==null||closing)return;
     }
    }catch(Exception e){
     if(files!=null)ToggleGuide(true);
     message.Text=e.Message;return;
    }
   }
   showGuide=false;filter.SelectedIndex=0;search.Clear();summary.Text="";
   files=null;Report=null;section="";ShowSections();rows.Clear();Filter();fixes.Clear();decisions.Clear();takeover.Clear();expandToken="";info.Text="";
   names=[];ResetKamera();
   using var cts=running=new CancellationTokenSource();Busy(true);
   try{
    message.Text="正在只读载入…";
    packet??=await Task.Run(()=>KameraFiles.Open(paths,cts.Token));
    cts.Token.ThrowIfCancellationRequested();if(closing)return;
    files=packet.Files;names=packet.Labels;Wallet=packet.Wallet;
   }catch(Exception e){files=null;message.Text=cts.IsCancellationRequested?"读取已停止。":e.Message;}
   finally{running=null;Busy(false);}
   if(files!=null&&!closing)await Prepare();
   if(dropped&&!closing&&Wallet==null&&DefaultDropOptions&&OnlyNewInventory(Report))
    await Save();
  }
  internal async Task Prepare(string prefer=null){
   if(running!=null)return;
   if(files==null){message.Text="请先选择或拖入 JSON / CSV 文件。";return;}
   if(files.Count==0){
    info.Text="检测到独立货币文件 · 数值不保存";summary.Text="未选择背包数据。";message.Text="仅查看，无需导入。";RefreshKamera();return;
   }
   using var cts=running=new CancellationTokenSource();
   noticeTitle.Text="正在预检";noticeBody.Text="正在与本机快照逐件对照…";
   Report=null;ShowSections();Busy(true);summary.Text="";message.Text="可随时停止。";
   info.Text=string.Join("、",names);
   try{
    var hint=new[]{"auto","good","mona","genmo","csv"}[format.SelectedIndex];
    foreach(var file in files)file["hint"]=hint;
    var selected=new Arr();
    for(int i=0;i<Kinds.Length;i++)if(scope[i].IsChecked==true)selected.Add(Kinds[i]);
    var opts=new Obj{{"scope",selected},{"markMissing",missing.IsChecked==true},{"clear",clear.IsChecked==true?selected.Copy():new Arr()},
      {"traveler",traveler.SelectedIndex switch{1=>"aether",2=>"lumine",_=>"auto"}},{"subtract",subtract.IsChecked==true},{"repeat",repeat.IsChecked==true},
      {"delta",mode.SelectedIndex switch{1=>"add",2=>"subtract",_=>null}},{"expandToken",expandToken},{"decisions",decisions.Copy()},{"fixes",fixes.Copy()},
      {"includeDates",includeDates},{"dateChoices",dateChoices.Copy()},
      {"takeover",new Arr(takeover.Select(x=>(J)x).ToArray())}};
    var report=await Task.Run(()=>InventoryStore.Preview(original,files,opts,cts.Token));
    cts.Token.ThrowIfCancellationRequested();if(closing)return;
    var prepared=new List<InventoryLine>();
    foreach(var row in report["rows"].AsArray()){
     prepared.Add(new InventoryLine(win,row["item"],row));
     if(prepared.Count%400==0){await Dispatcher.Yield(DispatcherPriority.Background);cts.Token.ThrowIfCancellationRequested();}
    }
    Report=report;rows=prepared;
    if(prepared.Count==0&&report["obtained"]!=null)showDates=true;
    ShowSections();RefreshKamera();
    info.Text=string.Join("\n",report["files"].AsArray().Select((f,i)=>{
      if(f["format"].Str()=="obtained")return $"{i+1}　{names.ElementAtOrDefault(i)}　获取日期 {f["dateCount"]} 条 · 不新增角色，请核对档案";
      string Range(string k)=>Label(k)+" "+(f["sections"][k]==null?"未提供":f["sections"][k].I()==0?"空":f["sections"][k].Str());
      return $"{i+1}　{names.ElementAtOrDefault(i)}　{InventoryView.Source(f)}　{string.Join(" · ",Kinds.Select(Range))}　采样 {Day(f["stamp"])}　{(f["hasUid"].Yes()?"UID 一致":"未提供 UID，请核对档案")}"+
       (f["extraFields"].I()>0?$"　略过 {f["extraFields"]} 个额外字段":"");
    }));
    if(report["travelerNotice"].Str() is {Length:>0} noticeText)info.Text+="\n"+noticeText;
    summary.Text=string.Join("　",report["counts"].Pairs().Select(pair=>pair.Key+" "+pair.Value));
    if(summary.Text.Length==0&&showDates)summary.Text="仅核对获取日期 · 不改变练度";
    if(report["sections"]["characters"]["dateEdits"].I()>0)summary.Text+="　补录日期 "+report["sections"]["characters"]["dateEdits"].I();
    if(Wallet!=null)summary.Text+="　货币仅本次查看";
    var changes=report["batch"]["changes"].AsArray().Count;
    string notice=report["reviewCount"].I()==0?"":$"　{report["reviewCount"]} 条物品或练度待核对。";
    if(report["obtained"] is J days&&days["enabled"].Yes()){
     int errors=days["unmatched"].I()+days["missing"].I()+days["review"].I();
     if(errors>0)notice+=$"　{errors} 条日期提示，详见「获取日期」。";
    }
    message.Text=(changes==0?"没有待写入的变化。":$"确认后将写入 {changes} 处变化。")+notice+
     (report["reviewCount"].I()>0||report["counts"]["无法识别"].I()>0?" 未确认或无法识别的记录将跳过。":"");
    Filter(prefer);
   }catch(Exception e){
    Report=null;rows.Clear();Filter();RefreshKamera();
    noticeTitle.Text=cts.IsCancellationRequested?"已停止预检":"未通过预检";
    noticeBody.Text=cts.IsCancellationRequested?"点「重新预检」可以再次核对。":FileProblem(e.Message);
    message.Text="当前档案保持不变。"+(manual||fromRoster?"":"可更换文件，或点「支持的文件」查看格式示例。");
   }finally{running=null;Busy(false);}
  }
  void Filter(string prefer=null){
    var words=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    var shown=rows.Where(r=>(section==""||r.Type==section)&&words.All(w=>r.Search.Contains(w,StringComparison.OrdinalIgnoreCase))&&filter.SelectedIndex switch{
      1=>r.Status is "复核" or "无法识别",2=>r.Status=="新增",3=>r.Status=="沿用",4=>r.Status=="更新",5=>r.Status=="重复",
      6=>r.Status is "未扫描到" or "标记未找到",7=>r.Status=="跳过",8=>r.Type=="artifacts"&&r.Item?["usable"]?.Yes()==false&&r.Token!=""&&r.Status!="跳过",_=>true}).ToList();
    var previous=GridView.SelectedItem as InventoryLine;
    GridView.ItemsSource=shown;
    GridView.SelectedItem=(prefer==null&&previous!=null&&shown.Contains(previous)?previous:shown.FirstOrDefault(r=>r.Token==prefer))??shown.FirstOrDefault();
    if(GridView.SelectedItem!=null)GridView.ScrollIntoView(GridView.SelectedItem);
    ShowRow();
  }
  void ShowRow(){
    side.ScrollToTop();
    toggleCorrection.Visibility=Visibility.Collapsed;
    if(GridView.SelectedItem is not InventoryLine {Token.Length:>0} selected||selected.Preview["excluded"].Yes()){
     correctionPane.Visibility=Visibility.Collapsed;toggleCorrection.Content="纠正原始字段 ▾";
    }
    detail.Children.Clear();actions.Children.Clear();Correction.Clear();Correction.IsReadOnly=true;
    if(GridView.SelectedItem is not InventoryLine row){
     detail.Children.Add(Para(rows.Count>0?"没有符合当前条件的记录。点「清除筛选」查看全部。":"选择一行对照原始记录和换算结果。"));return;
    }
    var r=row.Preview;
    detail.Children.Add(T(row.Status+"  ·  "+row.Kind,row.Status is "无法识别" or "复核"?Gold:Green,15,true));
    if(row.Token!="")detail.Children.Add(Para("文件 "+(r["file"].I()+1)+"　"+r["path"]));
    if(row.Reason!="")detail.Children.Add(Para(row.Reason,Gold));
    if(r["note"]!=null)detail.Children.Add(Para(r["note"].Str(),Gold));
    bool matching=r["candidates"] is Arr options&&options.Count>0&&row.Status=="复核"&&r["occupied"]==null;
    if((decisions.ContainsKey(row.Token)&&row.Status!="跳过")||takeover.Contains(row.Token))
      detail.Children.Add(Btn("撤回本行选择",async()=>await Decide(row,""),false,"保留纠正的原始字段，重新核对本行归属。"));
    var scanned=Para(win.InventoryDetail(row.Item),White);
    if(!matching)detail.Children.Add(scanned);
    var prior=original.Items.FirstOrDefault(v=>v["id"].Str()==r["target"].Str());
    if(prior!=null&&row.Status is "更新" or "复核")detail.Children.Add(Para("原记录\n"+win.InventoryDetail(prior),Dim));
    if(row.Token==""||r["excluded"].Yes())return;
    toggleCorrection.Visibility=Visibility.Visible;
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
       AddMatchChoices(row,candidates,scanned,choices);
       return;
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
    InvalidatePreview(keepEdit:true);
    if(correctionPane.Visibility!=Visibility.Visible)ToggleCorrection();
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
   if(running!=null||WalletVisible||report?["state"]==null)return;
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
