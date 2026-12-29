using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryShelf:ContentControl {
  readonly MainWin win;
  internal readonly ComboBox Profiles=Pick([],-1,null,224);
  internal readonly DataGrid TableView=Table(("物品 / 角色","Name",0),("练度 / 数量","Value",160),("持有 / 性质","Who",88),("标记","Status",68),("来源","SourceLabel",81),("上次变化","Time",132));
  internal readonly TextBox Search=Box("",184);
  readonly TextBlock status=Para("先手工选定本机档案，或新建一个离线档案。",Blue),count=T("",Dim,12);
  readonly StackPanel menu=Col(),details=Col();
  readonly List<Button> needProfile=[];
  readonly string[] categories=["",..Kinds,"history"];
  readonly Dictionary<string,Button> filters=new();
  readonly ComboBox compactCategory=Pick([],0,null,94);
  readonly Button toggleDetails,more;
  bool compact,moreOpen,showingDetails;
  readonly ComboBox availability=Pick(["全部状态","在库","未找到","空闲装备","已装备","禁借或预留"],0,null,116);
  List<InventoryProfile> profiles=[];
  List<InventoryLine> lines=[];
  string category="";
  bool switching,importOnSelect;
  int ticket;
  internal InventorySnapshot Snapshot{get;private set;}
  Window Owner=>Window.GetWindow(this)??win;
  internal InventoryShelf(MainWin main,bool importing=false,int slot=-1,Action close=null,bool showcase=false,string prefer=null){
   win=main;importOnSelect=importing;
   HorizontalContentAlignment=HorizontalAlignment.Stretch;VerticalContentAlignment=VerticalAlignment.Stretch;
   Button Requires(string caption,Action action,bool primary=false,string tip=null){
    var b=Btn(caption,action,primary,tip);needProfile.Add(b);b.IsEnabled=false;return b;
   }
   this.close=close;targetSlot=slot;initialUid=prefer;
   var title=T("账号",White,13,true);
   System.Windows.Automation.AutomationProperties.SetName(Profiles,"UID 与离线档案");
   var refresh=Btn("刷新",()=>RefreshList(Selected?.Key,keepView:true));
   var delete=Requires("删除背包",Delete);
   bind=Btn("绑定 UID",BindOffline,false,"只给当前离线档案指定一个尚无背包的 UID。");
   element=Pick(new[]{"全部元素"}.Concat(win.db["elements"].Pairs().Select(v=>v.Value.Str()).Where(v=>v!="物理")),0,null,108);
   element.SelectionChanged+=(_,_)=>Filter();order.SelectionChanged+=(_,_)=>Filter();
   toggleSync=Btn("同步角色 ▾",()=>ShowSync(!SyncOpen));
   var scan=Btn("米游社扫码",()=>Scan(false),true,"在米游社 App 中确认登录，选择国服角色，预览后再保存。");
   if(!MiyousheImport.Available){
    scan.IsEnabled=false;scan.Focusable=false;scan.ToolTip=MiyousheImport.SetupHint;
   }
   ToolTipService.SetShowOnDisabled(scan,true);
   var phonePage=Btn("手机详情页",()=>Scan(true));
   if(!MiyousheImport.PhoneAvailable){
    phonePage.IsEnabled=false;phonePage.Focusable=false;phonePage.ToolTip=MiyousheImport.SetupHint;
    ToolTipService.SetShowOnDisabled(phonePage,true);
   }
   uidBox.ToolTip="输入 9 或 10 位游戏 UID 查看公开展柜";
   uidBox.MaxLength=10;uidBox.KeyDown+=async(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;await SyncShowcase();}};
   cancelSync=Btn("取消同步",CancelSync);cancelSync.IsEnabled=false;
   forget=Btn("删除同步记录",Forget);
   applyTeam=Btn("更新全队同名角色",async()=>await EquipSyncedTeam(),false,"使用当前 UID 的完整同步配装。缺件、未匹配和自定义队员保留原配装。");
   import=Btn("导入圣遗物与背包",()=>BeginImport(),true);
   syncTools=Block(Col(Wrap(scan,phonePage,T("展柜 UID",Dim),uidBox,Btn("同步公开展柜",async()=>await SyncShowcase()),cancelSync),
    Wrap(applyTeam,forget),syncStatus),PanelBg,4);
   ShowSync(showcase&&prefer==null);
   Button[] extra=[Requires("同步配装转入背包",Showcase,false,"只预览当前 UID 的同步记录，确认后才写入背包。"),Requires("补录材料",Manual),Requires("导出材料",Export),
     Requires("脱敏摘要",Summary),Requires("回退最近批次",Undo),delete];
   more=Btn("更多 ▾",()=>{moreOpen=!moreOpen;UpdateHeader();});
   if(importing)status.Text="导入前请选定目标档案。无 UID 的文件也可导入离线档案。";
   foreach(var key in categories){
    var b=Btn(Label(key),()=>SelectKind(key));b.HorizontalContentAlignment=HorizontalAlignment.Left;
    filters[key]=b;menu.Children.Add(b);
   }
   var searchLabel=T("搜索");
   compactCategory.ItemsSource=categories.Select(Label);
   compactCategory.SelectedIndex=0;
   compactCategory.ToolTip="物品类别与导入历史";
   compactCategory.SelectionChanged+=(_,_)=>{
    int n=compactCategory.SelectedIndex;
    if(n>=0&&n<categories.Length&&category!=categories[n])SelectKind(categories[n]);
   };
   System.Windows.Automation.AutomationProperties.SetName(compactCategory,"背包分类");
   System.Windows.Automation.AutomationProperties.SetName(Search,"搜索库存");
   var controls=Wrap(compactCategory,searchLabel,Search,availability,element,order,count);
   Search.ToolTip="查找角色、地区、武器、套装、副词条、来源或编号";
   Search.TextChanged+=(_,_)=>Filter();availability.SelectionChanged+=(_,_)=>Filter();
   bool resizeQueued=false;
   TableView.SizeChanged+=(_,_)=>{
    if(resizeQueued)return;
    resizeQueued=true;
    TableView.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
      resizeQueued=false;if(TableView.IsVisible)AdaptColumns();
    }));
   };
   TableView.Columns[1].SortMemberPath="Rank";TableView.SelectionChanged+=(_,_)=>Show();
   var categoriesPanel=Block(menu,Back,3);
   var list=Docked(TableView,top:Block(controls,Back,4),left:categoriesPanel);
   var info=Scroll(Block(details,PanelBg,7));
   var center=Split(true,list,info,.72,496,226);
   var footer=Block(Wrap(T("操作只影响选定的本机档案。排轴中的练度快照独立保存。",Dim,12)),Back,4);
   // On slim docks use the same controls and the same virtualized table.
   // Avoid replacing their data or bringing the selection back to the first row.
   var cols=center.ColumnDefinitions;
   GridLength leftRatio=cols[0].Width,rightRatio=cols[2].Width;
   void Details(bool open){
    showingDetails=compact&&open;
    toggleDetails.Content=showingDetails?"返回列表":"查看详情";
    list.Visibility=showingDetails?Visibility.Collapsed:Visibility.Visible;
    info.Visibility=compact&&!open?Visibility.Collapsed:Visibility.Visible;
    if(compact){
      cols[0].Width=new GridLength(showingDetails?0:1,GridUnitType.Star);
      cols[2].Width=new GridLength(showingDetails?1:0,GridUnitType.Star);
    }
    if(moreOpen){moreOpen=false;UpdateHeader();}
   }
   toggleDetails=Btn("查看详情",()=>Details(!showingDetails),false,"双击物品或在列表中按回车查看详情");
   void UpdateHeader(){
     var extended=moreOpen?Visibility.Visible:Visibility.Collapsed;
     refresh.Visibility=compact?extended:Visibility.Visible;
     bind.Visibility=Selected is {Uid:"",Bag:not null}&&(!compact||moreOpen)?Visibility.Visible:Visibility.Collapsed;
     foreach(var b in extra)b.Visibility=extended;
     accountHint.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
     toggleDetails.Visibility=compact?Visibility.Visible:Visibility.Collapsed;
     more.Content=moreOpen?"收起 ▴":"更多 ▾";
     status.TextWrapping=compact&&!moreOpen?TextWrapping.NoWrap:TextWrapping.Wrap;
     status.TextTrimming=TextTrimming.CharacterEllipsis;
   }
   status.SetBinding(ToolTipProperty,new Binding("Text"){Source=status});
   var header=Block(Col(
    Wrap(title,Profiles,Btn("新建档案",NewProfile),bind,refresh,accountHint),
    Wrap(toggleSync,import,Requires("已装备配装",()=>Equipped(),false,"按当前队伍核对扫描配装，确认后带入排轴"),Requires("从背包试配",Trial),toggleDetails,more),syncTools,
    Wrap(extra),
    status),Bar,5);
   var headerView=Scroll(header);
   var root=Docked(center,headerView,footer);
   void Reflow(){
    double width=root.Width;
    bool narrow=width<760;
    if(narrow!=compact){
      if(narrow){leftRatio=cols[0].Width;rightRatio=cols[2].Width;}
      compact=narrow;
      center.Children[1].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
      cols[0].MinWidth=compact?0:496;
      cols[2].MinWidth=compact?0:226;
      cols[1].Width=new GridLength(compact?0:5);
      if(!compact){cols[0].Width=leftRatio;cols[2].Width=rightRatio;}
      Details(false);
    }
    bool tiny=width<500;
    categoriesPanel.Visibility=searchLabel.Visibility=tiny?Visibility.Collapsed:Visibility.Visible;
    compactCategory.Visibility=tiny?Visibility.Visible:Visibility.Collapsed;
    Profiles.Width=compact?Math.Clamp(width-155,156,248):280;
    Search.Width=tiny?Math.Clamp(width-306,70,184):184;
    count.Visibility=width<377?Visibility.Collapsed:Visibility.Visible;
    footer.Visibility=compact||root.Height<340?Visibility.Collapsed:Visibility.Visible;
    headerView.MaxHeight=Math.Max(114,root.Height-164);
    UpdateHeader();
   }
   Content=Fit(root,338,308);
   root.SizeChanged+=(_,_)=>Reflow();
   Reflow();
   TableView.MouseDoubleClick+=(_,e)=>{
    if(compact&&e.OriginalSource is DependencyObject item&&ItemsControl.ContainerFromElement(TableView,item) is DataGridRow){
     e.Handled=true;Details(true);toggleDetails.Focus();
    }
   };
   TableView.PreviewKeyDown+=(_,e)=>{
    if(compact&&e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None&&TableView.SelectedItem!=null){
     e.Handled=true;Details(true);toggleDetails.Focus();
    }
   };
   Profiles.SelectionChanged+=async(_,_)=>{if(!switching)await Switch();};
   Loaded+=(_,_)=>{
    RefreshList(Selected?.Key??initialUid,keepView:true);initialUid=null;
   };
   Unloaded+=(_,_)=>{ticket++;CancelSync();};
   AllowDrop=true;Drop+=(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] paths){e.Handled=true;BeginImport(paths);}};
   SelectKind(showcase?"characters":"");
  }
  void AdaptColumns(){
   // The item and its value have priority. Extra columns use whatever space
   // is left after accounting for the user's table scale and the scrollbar.
   var columns=TableView.Columns;
   double required=Math.Max(columns[0].MinWidth,132)+20;
   bool changed=false;
   for(int n=1;n<columns.Count;n++){
    var c=columns[n];
    required+=c.Width.IsAbsolute?c.Width.Value:Math.Max(c.MinWidth,80);
    var show=n==1||TableView.ActualWidth>=required;
    if(show!=(c.Visibility==Visibility.Visible)){c.Visibility=show?Visibility.Visible:Visibility.Collapsed;changed=true;}
   }
   // WPF may retain compressed display widths from a smaller viewport even
   // after hiding extra columns. Recalculate from logical widths just once.
   if(changed){
    foreach(var c in columns.Where(x=>x.Visibility==Visibility.Visible&&x.Width.IsAbsolute))
      c.Width=new DataGridLength(c.Width.Value);
    if(columns[0].Width.IsStar)columns[0].Width=new DataGridLength(columns[0].Width.Value,DataGridLengthUnitType.Star);
   }
  }
  void SetEnabled(bool selected){foreach(var b in needProfile)b.IsEnabled=selected;}
  internal void UseSnapshot(InventorySnapshot snapshot){
   Snapshot=snapshot;
   equipment=null;
   lines=AccountRows(snapshot).ToList();
   var total=lines.Count;
   if(snapshot!=null)lines.AddRange(snapshot.History.Reverse().Select(x=>new InventoryLine(win,x,history:true)));
   var stats=lines.GroupBy(x=>x.Type).ToDictionary(g=>g.Key,g=>g.Count());
   foreach(var k in categories)filters[k].Content=Label(k)+"  "+(k==""?total:stats.GetValueOrDefault(k));
   var updates=snapshot?.State["updates"].Pairs().Select(pair=>Label(pair.Key)+" "+Day(pair.Value)).ToList();
   status.Text=snapshot==null?"可直接载入同步角色。导入背包后可在同一角色下切换配装来源。":
    updates.Count==0?"可在上方导入或拖入文件，背包和同步配装分别保留。":"最近更新  ·  "+string.Join("    ",updates);
   UpdateAccountControls();Filter();
  }
  internal void SelectKind(string key){
   category=key;
   compactCategory.SelectedIndex=Array.IndexOf(categories,key);
   foreach(var (k,b) in filters)b.Background=B(key==k?"#396AA3":"#29313C");
   availability.Visibility=key is "characters" or "history"?Visibility.Collapsed:Visibility.Visible;
   element.Visibility=order.Visibility=key=="characters"?Visibility.Visible:Visibility.Collapsed;
   Filter();
  }
  internal void Filter(){
   if(element==null)return;
   var words=Search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
   var visible=lines.Where(x=>(category==""?x.Type!="history":x.Type==category)&&words.All(w=>x.Search.Contains(w,StringComparison.OrdinalIgnoreCase)));
   if(category=="characters"){
    if(element.SelectedIndex>0)visible=visible.Where(x=>x.Who==element.SelectedItem+"元素");
    visible=order.SelectedIndex switch{1=>visible.OrderByDescending(x=>x.Item["cons"].I()),2=>visible.OrderByDescending(x=>x.Time),_=>visible.OrderByDescending(x=>x.Rank)};
   }else visible=visible.Where(x=>x.Type=="history"||availability.SelectedIndex switch{
     1=>!x.Item["missing"].Yes(),2=>x.Item["missing"].Yes(),
     3=>x.Item["location"]!=null&&x.Item["location"].Str()==""&&!x.Item["missing"].Yes(),
     4=>x.Item["location"].Str()!=""&&!x.Item["missing"].Yes(),
     5=>x.Item["pinned"].Yes()||x.Item["reserve"].Str()!="",_=>true});
   var view=visible.ToList();
   count.Text=$"{view.Count} 条";
   TableView.ItemsSource=view;TableView.SelectedIndex=view.Count==0?-1:0;Show();
  }
  void Show(){
   choiceVersion++;
   if(quickMessage!=null&&status.Text==quickMessage)status.Text=accountHint.Text;
   quickMessage=null;
   details.Children.Clear();
   if(TableView.SelectedItem is not InventoryLine row){
    var empty=Selected==null;
    details.Children.Add(T(empty?"选择目标档案":"没有匹配记录",White,15,true));
    details.Children.Add(Para(empty?"在上方选择一个 UID，或新建离线档案。文件导入前会显示完整预览。":"可调整筛选条件或导入文件。没有扫描到的物品默认保留。"));
    details.Children.Add(Para("可读取 GOOD 1–3、Amenoma 材料包、莫娜、原魔及工作台材料 CSV。未复核项不会自动入库。",Blue));
    return;
   }
   if(row.Type=="history"){ShowBatch(row);return;}
   if(row.Type=="characters"){
    if(equipment==null&&Snapshot!=null)equipment=win.EquippedIndex(Snapshot);
    ShowCharacter(row,row.SyncedOnly||row.Sync!=null&&(row.Item["missing"].Yes()||equipment?.GetValueOrDefault(row.Item["key"].Str())?.Ready!=true));
    return;
   }
   details.Children.Add(T(row.Item["name"].Str(),Gold,15,true));
   details.Children.Add(Para(win.InventoryDetail(row.Item),White));
   if(row.Type is "weapons" or "artifacts"){
    var protect=Check("禁止拆借",row.Item["pinned"].Yes(),_=>{});
    var reserve=Box(row.Item["reserve"].Str(),136);reserve.MaxLength=32;
    details.Children.Add(Block(Col(protect,Wrap(T("预留队伍"),reserve),Btn("保存占用限制",async()=>{
      var current=Snapshot;
      try{
       var team=reserve.Text.Trim();var pinned=protect.IsChecked==true;
       var next=await Task.Run(()=>InventoryStore.Reserve(current,row.Id,pinned,team));
       if(Snapshot!=current)return;
       UseSnapshot(next);
       TableView.SelectedItem=lines.FirstOrDefault(r=>r.Id==row.Id);
       status.Text="已记录预留。游戏内锁定与本机禁止拆借分别生效。";
      }catch(Exception e){status.Text=e.Message;}
    })),Bar,4));
   }
   if(row.Type=="materials")details.Children.Add(Btn("调整该项",()=>ManualItem(row.Item)));
  }
  async void ShowBatch(InventoryLine row){
   var panel=Col(T(row.Name,Gold,15,true),Para(row.Time+"   "+row.Value+"   "+row.Who,White));
   details.Children.Add(panel);var snapshot=Snapshot;
   try{
    var report=await Task.Run(()=>InventoryStore.History(snapshot.Profile,row.Id));
    if(TableView.SelectedItem!=row||Snapshot!=snapshot)return;
    var batch=report["batch"];
    if(batch["files"] is Arr fileList)foreach(var f in fileList)panel.Children.Add(Para(Source(f),Blue));
    var changes=batch["changes"].AsArray();
    var items=report["state"]["items"].AsArray().ToDictionary(x=>x["id"].Str());
    panel.Children.Add(Btn("查看逐项差异",()=>{
      var dialog=Dialog(Owner,"批次明细  /  "+row.Time,850,584);
      var text=TextArea(200,true);
      text.Text=string.Join("\n",changes.Select(c=>{
        var x=new InventoryLine(win,items[c["id"].Str()]);
        return $"{c["status"]}　{x.Id[..8]}　{x.Name}　{x.Value}　{x.Who}"+(c["corrected"].Yes()?"　已纠错，原始数值 "+c["observed"]:"")+(c["confirmed"].Yes()?"　已确认":"");
      }));
      dialog.Content=Block(text,PanelBg,8);dialog.ShowDialog();
    }));
    foreach(var c in changes.Take(16)){
      var item=items[c["id"].Str()];
      panel.Children.Add(Para(c["status"]+"  "+item["name"]+" "+c["id"].Str()[..8],White));
    }
   }catch(Exception e){panel.Children.Add(Para(e.Message,Gold));}
  }
  void NewProfile(){
   var d=Dialog(Owner,"新建本机档案",490,345);
   var uid=Box("",176);uid.MaxLength=10;
   var name=Box("",256);name.MaxLength=42;
   var prompt=Para("不连接游戏账号。仅使用离线档案时，UID 留空并填写名称。",Blue);
   var known=RosterIds().Where(k=>!profiles.Any(p=>p.Uid==k)).ToArray();
   var local=Pick(new[]{"手工输入或留空"}.Concat(known.Select(k=>"已有展柜 "+InventoryUid(k))),0,null,198);
   local.SelectionChanged+=(_,_)=>{uid.Clear();uid.IsEnabled=local.SelectedIndex==0;};
   d.Content=Block(Col(T("绑定 UID 或离线使用",White,16,true),prompt,
      Labelled("本机展柜",local),Labelled("游戏 UID（可空）",uid),Labelled("档案名称",name),
      Wrap(Btn("创建并选定",()=>{
        try{
          var value=local.SelectedIndex>0?known[local.SelectedIndex-1]:uid.Text;
          var created=InventoryStore.Create(value,name.Text);d.Close();RefreshList(created.Profile.Id);
        }catch(Exception e){prompt.Text=e.Message;prompt.Foreground=B(Gold);}
      },true),Btn("取消",d.Close))),PanelBg,16);
   d.ShowDialog();
  }
  void Delete(){
   var profile=Snapshot?.Profile;if(profile==null)return;
   try{
    var n=profile.Uid==""?0:ReadRoster(profile.Uid)["characters"].AsObject().Count;
    if(MessageBox.Show(Owner,$"删除「{win.InventoryProfileText(profile)}」的 {profile.Count} 条背包记录和全部历史？\n独立展柜内 {n} 位角色和已保存排轴均保留。此操作不能回退。","删除这个背包",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    InventoryStore.Delete(profile);RefreshList(profile.Uid);
   }catch(Exception e){status.Text=e.Message;}
  }
  void Undo(){
   if(Snapshot?.History.LastOrDefault() is not J last){status.Text="当前档案没有可回退批次。";return;}
   try{
    if(MessageBox.Show(Owner,$"回退「{win.InventoryProfileText(Snapshot.Profile)}」最近的{last["operation"]}？\n{Day(last["time"])}   {last["changed"]} 处变化。已保存排轴不变。","回退本机背包",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
      UseSnapshot(InventoryStore.Undo(Snapshot));
   }catch(Exception e){status.Text=e.Message;}
  }
  void Showcase(){
   var uid=Snapshot?.Profile.Uid;
   if(string.IsNullOrEmpty(uid)){status.Text="离线档案不关联展柜。请选择绑定 UID 的档案。";return;}
   try{
    var roster=ReadRoster(uid);
    if(roster["characters"].AsObject().Count==0){status.Text="当前 UID 没有本机展柜记录。";return;}
    Import(files:new Arr(new Obj{{"roster",roster}}));
   }catch(Exception e){status.Text=e.Message;}
  }
  internal void Import(string[] paths=null,Arr files=null){
   if(Snapshot==null)return;
   var dlg=new InventoryImport(win,Owner,Snapshot,paths,files);
   dlg.ShowDialog();
   if(dlg.Saved is InventorySnapshot updated){if(Selected?.Bag?.Id!=updated.Profile.Id)return;UseSnapshot(updated);if(updated.Items.Any(x=>x["kind"].Str()=="characters")){Search.Clear();SelectKind("characters");}status.Text=$"本机批次已保存，共 {updated.Items.Count} 条库存。可在历史中核对或回退。";}
  }
  void Summary(){
   if(Snapshot==null)return;
   if(!InventoryStore.Unchanged(Snapshot.Profile)){status.Text="档案已有变化，请刷新后重新预览。";return;}
   new InventoryAdvice(win,Owner,Snapshot,new InventoryDigest(Snapshot)).ShowDialog();
  }
  void Equipped(string key=null){
   if(Snapshot==null)return;
   try{
    if(!InventoryStore.Unchanged(Snapshot.Profile))throw new InvalidOperationException("档案已有变化，请刷新后重新核对。");
    var view=new EquippedWindow(win,Owner,Snapshot,key);
    view.ShowDialog();
    if(view.Applied>0)status.Text=$"已带入 {view.Applied} 名队员的配装。重新模拟即可查看结果，背包未修改。";
   }catch(Exception e){status.Text=e.Message;}
  }
  void Trial(){
   if(Snapshot==null)return;
   try{
    if(!InventoryStore.Unchanged(Snapshot.Profile))throw new InvalidOperationException("档案已有变化，请刷新后重试。");
    new InventoryTrials(win,Owner,Snapshot).ShowDialog();
   }catch(Exception e){status.Text=e.Message;}
  }
  void Manual()=>ManualItem(null);
  async void ManualItem(J item){
   var basis=Snapshot;if(basis==null)return;
   try{
    var catalog=await Bridge("inventory",extra:new Obj{{"op","materials"}});
    if(Snapshot!=basis||!IsLoaded)return;
    var d=Dialog(Owner,"补录材料",535,422);var query=Box("",192);
    var options=Pick([],-1,null,320);var list=catalog.Pairs().OrderBy(p=>p.Value[1].I()).ToArray();
    var keys=Array.Empty<string>();
    void FilterItems(){
      var subset=list.Where(p=>(p.Key+" "+p.Value[0]+" "+p.Value[1]+" "+p.Value[2]).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
      options.ItemsSource=subset.Select(p=>p.Value[0]+"　"+p.Key).ToArray();keys=subset.Select(p=>p.Key).ToArray();
      options.SelectedIndex=Math.Max(0,Array.IndexOf(keys,item?["key"].Str()));
    }
    query.TextChanged+=(_,_)=>FilterItems();FilterItems();
    var states=new[]{"owned","reserved","expected"};
    var state=Pick(["实有","预留","预计获取"],Math.Max(0,Array.IndexOf(states,item?["state"].Str())),null,146);
    var quantity=Box(item?["count"].Str()??"",136);
    var date=Box(DateTime.Today.ToString("yyyy-MM-dd"),136);
    var result=Para("留空表示未知，0 表示已核实为零。默认为库存快照。",Blue);
    var flow=Pick(["替换快照","增加流水","减少流水"],0,null,146);
    d.Content=Block(Col(T("本机补录",White,16,true),result,Labelled("查找道具",query),
      Labelled("材料",options),Labelled("库存性质",state),Labelled("记录方式",flow),Labelled("数量",quantity),Labelled("采样日期",date),
      Wrap(Btn("下一步 · 预检",()=>{
       if(options.SelectedIndex<0||!Regex.IsMatch(quantity.Text.Trim(),@"\A[0-9]{0,10}\z")||!DateOnly.TryParseExact(date.Text.Trim(),"yyyy-MM-dd",out _)){result.Text="请选择材料并检查非负整数与日期。";return;}
       var csv=$"key,count,state,date,source\n{keys[options.SelectedIndex]},{quantity.Text.Trim()},{states[state.SelectedIndex]},{date.Text.Trim()},补录\n";
       d.Close();
       var dlg=new InventoryImport(win,Owner,basis,null,new Arr(new Obj{{"text",csv}}),flow.SelectedIndex);
       dlg.ShowDialog();if(dlg.Saved is InventorySnapshot updated)UseSnapshot(updated);
      },true),Btn("取消",d.Close))),PanelBg,15);
    d.ShowDialog();
   }catch(Exception e){status.Text=e.Message;}
  }
  async void Export(){
   var current=Snapshot;if(current==null)return;
   var file=new Microsoft.Win32.SaveFileDialog{FileName="材料清单.csv",Filter="工作台材料清单或模板|*.csv"};
   if(file.ShowDialog(Owner)!=true)return;
   try{
    var result=await Bridge("inventory",extra:new Obj{{"op","csv"},{"state",current.ForBridge()}});
    Atomic(file.FileName,result["text"].Str());
    status.Text="已导出材料与预留。未附 UID、备注和其他分区。";
   }catch(Exception e){status.Text=e.Message;}
  }
 }
}
