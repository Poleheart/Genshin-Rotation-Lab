using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryImport {
  readonly WrapPanel tabs=Wrap();
  readonly Grid body=new();
  readonly Obj dateChoices=new();
  bool includeDates=true;
  UIElement listPane;
  internal KameraWallet Wallet{get;private set;}
  internal bool WalletVisible{get;private set;}
  internal DataGrid Dates{get;private set;}
  bool showDates;
  string selectedDay="";
  sealed record DayLine(J Record){
   public string Name=>Record["name"].Str();
   public string Status=>Record["status"].Str();
   public string Key=>Record["key"].Str();
   public string FileDay=>Values("main");
   public string ExtraDay=>Values("side");
   public string OldDay=>Values("existing");
   public string Result=>Record["day"]?.Str()??OldDay;
   public string Note=>Record["error"].Str();
   string Values(string group)=>Record[group] is Arr a&&a.Count>0?string.Join("、",a.Select(v=>v.Str())):"—";
  }
  void ResetKamera(){
   Wallet=null;showDates=false;dateChoices.Clear();selectedDay="";
   WalletVisible=false;Dates=null;tabs.Children.Clear();sections.Visibility=Visibility.Visible;
   body.Children.Clear();body.Children.Add(listPane);
  }
  void RefreshKamera(){
   tabs.Children.Clear();body.Children.Clear();Dates=null;WalletVisible=false;
   commit.IsEnabled=running==null&&Report?["state"]!=null;
   var summary=Report?["obtained"];var pieces=Report?["sections"]?["artifacts"]?["storedOnly"].I()??0;
   if(summary==null||summary["rows"]?.AsArray().Count==0)showDates=false;
   if(files is not {Count:0}){
    if(summary!=null||Wallet!=null||pieces>0)tabs.Children.Add(Btn("物品与角色",()=>{
     showDates=false;section="";filter.SelectedIndex=0;search.Clear();ShowSections();Filter();RefreshKamera();
    },!showDates&&filter.SelectedIndex!=8));
    if(summary!=null){
     int concerns=summary["review"].I()+summary["unmatched"].I()+summary["missing"].I();
     string note=concerns>0?$" · 提示 {concerns}":"";
     var label=summary["enabled"].Yes()?$"获取日期  {summary["changed"].I()} 处变化"+note:"获取日期 · 已停用";
     var button=Btn(label,()=>{showDates=true;RefreshKamera();},showDates,"主文件和日期表按角色核对。单独导入日期不会创建新角色。");
     button.Tag="import-dates";tabs.Children.Add(button);
     if(!showDates&&concerns>0)button.Foreground=B(Gold);
    }
    if(pieces>0){
     var button=Btn($"仅存档  {pieces} 件",()=>{
      showDates=false;section="artifacts";search.Clear();filter.SelectedIndex=8;ShowSections();Filter();RefreshKamera();
     },!showDates&&filter.SelectedIndex==8,"可以存档。当前模拟器未实现这些套装效果，不能用于自动试配。");
     button.Tag="import-unsupported";tabs.Children.Add(button);
    }
   }
   if(Wallet!=null){
    var button=Btn("查看货币 · 仅本次",ShowWallet,false,"来自独立货币文件。本机临时查看，数值不会导入。");
    button.Tag="import-wallet";tabs.Children.Add(button);
   }
   if(tabs.Children.Count==0)tabs.Visibility=Visibility.Collapsed;
   else tabs.Visibility=Visibility.Visible;
   sections.Visibility=showDates?Visibility.Collapsed:Visibility.Visible;
   if(showDates)BuildDates(summary);
   else if(files is {Count:0}&&Wallet!=null)body.Children.Add(Block(Col(T("已识别货币文件",Blue,17,true),
    Para("选择「查看货币」可在本机核对读取结果。要导入角色与装备，请选择同一批扫描的 GOOD 文件。",Dim)),PanelBg,16));
   else body.Children.Add(listPane);
  }
  internal void ShowWallet(){
   if(Wallet==null||running!=null)return;
   if(WalletVisible){RefreshKamera();return;}
   body.Children.Clear();WalletVisible=true;commit.IsEnabled=false;
   sections.Visibility=Visibility.Collapsed;tabs.Visibility=Visibility.Collapsed;
   var rows=Col(Wrap(T("祈愿与货币",Blue,16,true),Btn("隐藏并返回",RefreshKamera)),
     Para("仅供本机核对。数值不会写入背包或交给助手。未读出表示文件中没有可靠数量。",Dim));
   foreach(var line in Wallet.Summary().Split('\n')){
    var pair=line.Split('　');
    var qty=T(pair[1],pair[1]=="未读出"?Gold:White,15,true);
    qty.HorizontalAlignment=HorizontalAlignment.Right;
    rows.Children.Add(Block(Docked(qty,left:T(pair[0],Dim,14)),PanelBg,6));
   }
   rows.Children.Add(Para("活动祈愿次数直接取自导出文件，可能包含兑换无主的星辉。",Dim));
   rows.MaxWidth=620;rows.HorizontalAlignment=HorizontalAlignment.Left;
   body.Children.Add(Scroll(Block(rows,PanelBg,12)));
  }
  internal async Task SelectDate(string key,string choice){
   if(running!=null||Report==null)return;
   if(choice=="")dateChoices.Remove(key);else dateChoices[key]=choice;
   selectedDay=key;showDates=true;await Prepare();
  }
  void BuildDates(J summary){
   var data=summary["rows"].AsArray().Select(x=>new DayLine(x))
    .OrderBy(x=>x.Status switch{"待核对"=>0,"未匹配"=>1,"未提供"=>2,"补日期" or "改日期"=>3,_=>4}).ThenBy(x=>x.Name).ToList();
   var table=Dates=Table(("处理","Status",72),("角色","Name",0),("主文件","FileDay",104),
    ("日期表","ExtraDay",104),("原记录","OldDay",104),("保存后","Result",104));
   var details=Col();
   void Selection(){
    details.Children.Clear();
    if(table.SelectedItem is not DayLine v)return;
    selectedDay=v.Key;var row=v.Record;
    details.Children.Add(T(v.Name+"  ·  "+v.Status,Blue,15,true));
    if(v.Note!="")details.Children.Add(Para(v.Note,Gold));
    if(v.Key=="traveler")details.Children.Add(Para("旅行者的各元素使用同一获取日期。",Dim));
    if(v.Status=="未提供")details.Children.Add(Para("没有读到获取日期，保留已有记录。",Dim));
    if(v.Status=="未匹配")details.Children.Add(Para("保持原档，不按顺序猜测角色，不新增练度。",Dim));
    if(!summary["enabled"].Yes()||v.Status is "未匹配" or "未提供")return;
    foreach(var val in row["choices"].AsArray()){
     var text=val.Str();
     details.Children.Add(Btn("使用 "+text,async()=>await SelectDate(v.Key,text),row["day"].Str()==text));
    }
    if(row["choices"].AsArray().Count>0)details.Children.Add(Btn("保留原日期",async()=>await SelectDate(v.Key,"keep")));
    if(dateChoices.ContainsKey(v.Key))details.Children.Add(Btn("恢复自动核对",async()=>await SelectDate(v.Key,"")));
    details.Children.Add(Para("这里只选择日期。点击「确认导入」后才会保存。",Dim));
   }
   table.SelectionChanged+=(_,_)=>Selection();
   table.ItemsSource=data;
   table.SelectedItem=data.FirstOrDefault(x=>x.Key==selectedDay)??data.FirstOrDefault();
   if(table.SelectedItem!=null)table.ScrollIntoView(table.SelectedItem);
   Selection();
   var line=summary["enabled"].Yes()?
    $"两表相同 {summary["paired"]}　沿用 {summary["unchanged"]}　无日期 {summary["missing"]}　未匹配 {summary["unmatched"]}　待核对 {summary["review"]}":
    "同时勾选「角色」和「保存获取日期」后可补录。";
   var accept=Check("保存获取日期",includeDates,async on=>{if(running!=null)return;includeDates=on;await Prepare();});
   accept.Tag="import-dates-enabled";
   var heading=Wrap(accept,T(line,Dim,12));
   var main=Split(true,table,Scroll(Block(details,PanelBg,8)),.73,614,190);
   body.Children.Add(Docked(main,heading));
  }
 }
}
