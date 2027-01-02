using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryShelf {
  sealed record Account(string Uid,InventoryProfile Bag,bool Synced) {
   public string Key=>Uid==""?Bag.Id:Uid;
  }
  internal static string[] RosterIds(){
   var folder=Path.Combine(Home,"roster");
   if(!Directory.Exists(folder))return [];
   return Directory.EnumerateFiles(folder,"*.json").Select(Path.GetFileNameWithoutExtension)
    .Where(x=>Regex.IsMatch(x??"", @"\A[0-9]{9,10}\z")).Order().ToArray();
  }
  readonly List<Account> accounts=[];
  readonly TextBox uidBox=Box("",128);
  readonly TextBlock accountHint=T("选择 UID 或新建档案",Dim,12);
  readonly TextBlock syncStatus=Para("在手机上确认登录，或输入 UID 同步公开展柜。同步只更新返回的角色。",Blue);
  readonly ComboBox element,order=Pick(["等级优先","命之座优先","最近更新"],0,null,122);
  readonly Button toggleSync,import,bind,forget,applyTeam,cancelSync;
  readonly FrameworkElement syncTools;
  readonly Action close;
  int targetSlot;
  internal void Navigate(int slot,bool importing,string prefer){
   targetSlot=slot;importOnSelect=importing;
   if(!IsLoaded)initialUid=prefer;
   if(prefer!=null&&IsLoaded)RefreshList(prefer);
   if(!importing){
     if(category!="characters"||slot>=0)SelectKind("characters");
     if(slot>=0&&TableView.SelectedItem!=null)RefreshParty();
   }else if(IsLoaded&&(Snapshot!=null||Selected is {Bag:null,Synced:true})){
     importOnSelect=false;BeginImport();
   }else status.Text="选择档案后将打开文件导入。";
  }
  string initialUid;
  Obj roster;
  string rosterText;
  Dictionary<string,EquippedBuild> equipment;
  Account Selected=>Profiles.SelectedIndex>=0&&Profiles.SelectedIndex<accounts.Count?accounts[Profiles.SelectedIndex]:null;
  internal string SelectedUid=>Selected?.Uid;
  internal int SyncedCount=>roster?["characters"]?.AsObject().Count??0;
  internal bool HasSelectedUid=>!string.IsNullOrEmpty(SelectedUid);
  internal bool SyncOpen=>syncTools.Visibility==Visibility.Visible;
  bool quickApplying;
  string quickMessage;
  void QuickNotice(string text){quickMessage=status.Text=text;}
  Process process;
  int generation;
  internal void ShowSync(bool show){
   syncTools.Visibility=show?Visibility.Visible:Visibility.Collapsed;
   toggleSync.Content=show?"收起同步 ▴":"同步角色 ▾";
  }
  void ClearSyncInput(){
   uidBox.Clear();
   syncStatus.Text=HasSelectedUid?"不填写 UID 时，同步当前账号的公开展柜。":"扫描二维码、读取手机详情，或输入游戏 UID 同步公开展柜。";
  }
  void Scan(bool phone){
   if(process!=null){syncStatus.Text="请先等待展柜同步完成或取消同步。";return;}
   var update=win.ReadMiyoushe(Owner,phone);
   if(update!=null&&IsLoaded){
    RefreshList(update.Uid);SelectKind("characters");syncStatus.Text=update.Message;
   }
  }
  void CancelSync(){
   generation++;
   var child=process;process=null;
   if(child==null)return;
   try{if(!child.HasExited)child.Kill(true);}catch{}
   cancelSync.IsEnabled=false;
   syncStatus.Text="已停止同步，原有练度保留。";
  }
  internal static bool AcceptReply(string requested,string returned)=>
    Regex.IsMatch(requested??"", @"\A[0-9]{9,10}\z") && requested==returned;
  async Task SyncShowcase(){
   var action=uidBox.Text.Trim();
   if(action.Length==0)action=SelectedUid;
   if(process!=null){syncStatus.Text="已有同步正在进行，请先取消或等待完成。";return;}
   if(!AcceptReply(action,action)){syncStatus.Text="请输入完整的游戏 UID";return;}
   int token=++generation;
   bool current()=>IsLoaded&&generation==token;
   try{
    var dir=Path.Combine(Root,"sync");
    using var child=Process.Start(StartInfo(Path.Combine(dir,"runtime","python.exe"),dir,"-I","-B","-u","account.py",action));
    process=child;child.StandardInput.Close();
    cancelSync.IsEnabled=true;
    var err=child.StandardError.ReadToEndAsync();
    syncStatus.Text="正在同步 UID "+InventoryUid(action)+"…";
    J records=null;bool got=false;
    while(await child.StandardOutput.ReadLineAsync() is string line){
     if(!current())return;
     var msg=J.Parse(line);var kind=msg["type"].Str();var v=msg["data"];
     if(kind=="status"||kind=="error"){if(kind=="error")got=true;syncStatus.Text=v.Str().Replace(action,InventoryUid(action));}
     else if(kind=="showcase"){
      got=true;
      if(!AcceptReply(action,v["uid"].Str()))throw new InvalidDataException("展柜返回的 UID 与请求不一致，未保存。");
      if(v["rows"] is not Arr a||a.Count==0){
       syncStatus.Text=v["error"].Str()==""?"暂无可见角色":v["error"].Str().Replace(action,InventoryUid(action));
       continue;
      }
      records=await Bridge("import",extra:new Obj{{"rows",a.Copy()},{"enka",true}});
      if(!current())return;
     }
    }
    await child.WaitForExitAsync();await err;
    if(!current())return;
    if(!got){syncStatus.Text="同步已停止，已有练度未清空。";return;}
    if(records==null)return;
    var (saved,skipped)=SaveRoster(action,records,"公开展柜");
    process=null;cancelSync.IsEnabled=false;
    if(saved>0){RefreshList(action);SelectKind("characters");}
    syncStatus.Text=$"UID {InventoryUid(action)}  更新 {saved} 人，跳过 {skipped} 人。";
   }catch(Exception ex){if(current())syncStatus.Text="同步失败  "+ex.Message.Replace(action,InventoryUid(action));}
   finally{if(current()){process=null;cancelSync.IsEnabled=false;}}
  }
  void Forget(){
   if(!HasSelectedUid||process!=null||roster==null)return;
   string uid=SelectedUid;
   try{
    if(MessageBox.Show(Owner,$"删除 UID {InventoryUid(uid)} 的 {SyncedCount} 位本机同步角色？\n背包的 {Selected.Bag?.Count??0} 条记录和已保存排轴保留。","删除同步记录",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    if(!CheckRoster(uid))return;
    File.Delete(RosterPath(uid));RefreshList(uid);syncStatus.Text="已删除所选 UID 的同步记录。";
   }catch(Exception ex){status.Text=ex.Message;}
  }
  void BindOffline(){
   var bag=Snapshot?.Profile;
   if(bag==null||bag.Uid!="")return;
   var d=Dialog(Owner,"将离线档案绑定到 UID",490,285);
   var input=Box("",175);input.MaxLength=10;
   var prompt=Para("绑定后此档案只属于填写的 UID，保留全部背包和历史。已有背包的 UID 不能重复绑定。",Blue);
   d.Content=Block(Col(T("离线档案  ·  "+bag.Name,White,15,true),prompt,Labelled("游戏 UID",input),
    Wrap(Btn("确认绑定",()=>{
     try{
      var value=input.Text.Trim();
      if(!AcceptReply(value,value))throw new InvalidDataException("请输入 9 或 10 位游戏 UID。");
      if(MessageBox.Show(d,$"将「{bag.Name}」的 {bag.Count} 条记录和全部历史绑定给 UID {InventoryUid(value)}？绑定后不能改绑。","确认档案归属",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
      InventoryStore.Bind(bag,value);d.Close();RefreshList(value);
     }catch(Exception ex){prompt.Text=ex.Message;}
    },true),Btn("取消",d.Close))),PanelBg,12);
   d.ShowDialog();
  }
  void BeginImport(string[] paths=null){
   if(Snapshot!=null){Import(paths);return;}
   if(!HasSelectedUid||Selected.Bag!=null){status.Text="请先选定目标 UID 或独立离线档案。";return;}
   var uid=SelectedUid;
   if(MessageBox.Show(Owner,$"为 UID {InventoryUid(uid)} 建立独立背包并预览导入？\n现有同步配装保留，导入的装备另行保存。","首次导入",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   try{
    var created=InventoryStore.Create(uid,"");
    RefreshList(uid,created:created);
    Import(paths);
   }catch(Exception ex){status.Text=ex.Message;}
  }
  void UpdateAccountControls(){
   SetEnabled(Snapshot!=null);
   import.IsEnabled=Snapshot!=null||Selected is {Bag:null,Synced:true};
   bind.Visibility=Selected is {Uid:"",Bag:not null}&&(!compact||moreOpen)?Visibility.Visible:Visibility.Collapsed;
   applyTeam.IsEnabled=forget.IsEnabled=HasSelectedUid&&SyncedCount>0;
   accountHint.Text=Selected==null?"选择 UID 或新建档案":!HasSelectedUid?"离线档案 · 独立保存":
    $"同步 {SyncedCount} 人  ·  "+(Selected.Bag==null?"暂无背包":$"库存 {Snapshot?.Items.Count??Selected.Bag.Count} 条");
   Profiles.ToolTip=Selected==null?"账号与档案":accountHint.Text;
  }
  internal void RefreshList(string prefer=null,bool keepView=false,InventorySnapshot created=null){
   try{
    string prior=Selected?.Key;
    switching=true;
    string problem=null;
    profiles=InventoryStore.List(text=>problem=text);
    var synced=RosterIds().ToHashSet();
    accounts.Clear();
    foreach(var bag in profiles)accounts.Add(new(bag.Uid,bag,synced.Remove(bag.Uid)));
    foreach(var uid in synced.Order())accounts.Add(new(uid,null,true));
    string Caption(Account a)=>a.Bag==null?"UID "+InventoryUid(a.Uid)+" · 仅同步":win.InventoryProfileText(a.Bag);
    // Two masked UIDs may end with the same digits. Disambiguate locally
    // without disclosing more account digits or routing by display text.
    var labels=accounts.Select(Caption).ToArray();
    foreach(var group in Enumerable.Range(0,labels.Length).GroupBy(i=>labels[i]).Where(g=>g.Count()>1)){
     int seq=0;foreach(var index in group)labels[index]+=" · "+(++seq);
    }
    if(Profiles.ItemsSource is not string[] current||!labels.SequenceEqual(current))Profiles.ItemsSource=labels;
    Profiles.SelectedIndex=accounts.FindIndex(a=>a.Key==prefer||a.Bag!=null&&a.Bag.Id==prefer);
    switching=false;
    if(keepView&&Selected!=null&&prior==Selected.Key&&Selected.Bag==Snapshot?.Profile&&ReadSynced()==rosterText&&
      (Snapshot!=null||roster!=null)){UpdateAccountControls();return;}
    _=Switch(created,keepView&&prior!=null&&prior==Selected?.Key);
    if(problem!=null)status.Text=problem;
   }catch(Exception e){switching=false;ticket++;CancelSync();ClearSnapshot();status.Text=e.Message;}
  }
  string ReadSynced()=>HasSelectedUid&&Selected.Synced?ReadRoster(SelectedUid).ToJsonString():null;
  void ClearSnapshot(){
   CancelDrop();panelCache.Clear();
   Snapshot=null;equipment=null;roster=null;rosterText=null;lines.Clear();UpdateAccountControls();
   foreach(var (key,button) in filters)button.Content=Label(key);
   Filter();
  }
  async Task Switch(InventorySnapshot created=null,bool keepFilters=false){
   var request=++ticket;var account=Selected;
   CancelSync();ClearSnapshot();ClearSyncInput();
   if(account==null){
    status.Text=importOnSelect?"选择档案后将打开文件导入。":"请选择 UID 或离线档案，也可以先同步角色。";
    if(pendingDrop!=null)PendingStatus();
    return;
   }
   var dropped=pendingDrop;pendingDrop=null;
   if(showingDetails)toggleDetails.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(!keepFilters)ResetFilters();
   string warning=null;
   try{
    rosterText=ReadSynced();
    if(rosterText!=null)roster=J.Parse(rosterText).AsObject();
   }catch(Exception e){warning="同步记录不可用。"+e.Message;}
   if(account.Bag==null){
    SelectKind("characters");UseSnapshot(null);
    if(warning!=null)status.Text=warning;
    if(dropped!=null)await ReceiveDrop(dropped);
    else if(importOnSelect){importOnSelect=false;BeginImport();}
    return;
   }
   status.Text="正在读取本机快照…";
   try{
    var result=created??await Task.Run(()=>InventoryStore.Load(account.Bag.Id));
    if(ticket!=request||!IsLoaded)return;
    if(result.Profile.Id!=account.Bag.Id||result.Profile.Uid!=account.Uid)throw new InvalidOperationException("目标账号已改变，请重新选择档案。");
    UseSnapshot(result);
    if(warning!=null)status.Text=warning;
    if(dropped!=null||pendingDrop!=null)await ReceiveDrop(pendingDrop??dropped);
    else if(importOnSelect){importOnSelect=false;BeginImport();}
   }catch(Exception e){
    if(ticket!=request)return;
    UseSnapshot(null);status.Text="背包不可用。"+e.Message;
   }
  }
 }
}
