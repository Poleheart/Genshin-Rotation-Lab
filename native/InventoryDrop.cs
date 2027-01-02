using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 // Never accept a partial automatic import. Explicit overwrites, unresolved
 // owners, unrecognised items and companion files stay in the review dialog.
 internal static bool OnlyNewInventory(J report)=>
  report?["reviewCount"].I()==0&&report["obtained"]==null&&report["travelerNotice"].Str()==""&&
  report["counts"]?["跳过"].I()==0&&report["batch"]?["changes"] is Arr {Count:>0} changes&&
  changes.All(x=>x["status"].Str()=="新增"&&!x["takeover"].Yes()&&!x["corrected"].Yes());

 sealed partial class InventoryShelf {
  CancellationTokenSource dropRequest;
  DropBatch pendingDrop;
  internal string DropAccount=>Selected?.Key;
  internal string DropLabel=>Profiles.SelectedItem as string;
  internal bool HasPendingDrop=>pendingDrop!=null;
  internal string DropMessage=>status.Text;
  void PendingStatus()=>status.Text=$"已接收 {pendingDrop.Paths.Length} 个文件，选择或新建目标档案后继续。按 Esc 取消。";
  void CancelDrop()=>dropRequest?.Cancel();
  void ShowImport(InventorySnapshot updated,J report){
   if(Selected?.Bag==null){
    if(!HasSelectedUid||updated.Profile.Uid!=SelectedUid)return;
    RefreshList(SelectedUid,created:updated);
   }else{
    if(Selected.Bag.Id!=updated.Profile.Id)return;
    if(showingDetails)toggleDetails.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    UseSnapshot(updated);
   }
   var section=Kinds.FirstOrDefault(k=>report?["sections"]?[k]?["writes"].I()>0);
   if(section!=null){
    ResetFilters();SelectKind(section);
    var imported=report["batch"]?["changes"]?.AsArray().Select(x=>x["id"].Str()).ToHashSet();
    var row=TableView.Items.Cast<InventoryLine>().FirstOrDefault(x=>imported?.Contains(x.Id)==true);
    if(row!=null){TableView.SelectedItem=row;TableView.ScrollIntoView(row);}
   }
   status.Text=$"已保存 {report["batch"]["changes"].AsArray().Count} 条变化，共 {updated.Items.Count} 条库存。可在「更多」中回退最近批次。";
  }
  internal async Task ReceiveDrop(DropBatch batch){
   var paths=batch.Paths;
   if(!IsLoaded||InLesson||paths.Length==0)return;
   if(dropRequest!=null){status.Text="正在处理上一批文件，请稍后再拖入。";return;}
   importOnSelect=false;
   if(Selected==null||Snapshot==null&&Selected.Bag!=null){
    pendingDrop=batch;
    if(Selected==null){PendingStatus();Profiles.Focus();}
    else status.Text="已接收文件，正在等目标档案读取完成…";
    return;
   }
   pendingDrop=null;
   if(batch.Packet is not {} packet){
    BeginImport(paths);return;
   }
   var account=Selected;var prior=Snapshot;
   var basis=prior??InventoryStore.PendingBag(SelectedUid);
   using var run=dropRequest=new CancellationTokenSource();
   var token=run.Token;
   bool Current()=>IsLoaded&&!token.IsCancellationRequested&&Selected==account&&Snapshot==prior;
   try{
    status.Text=$"正在核对 {paths.Length} 个文件…";
    var report=packet.Files.Count==0?null:await Task.Run(()=>InventoryStore.Preview(basis,packet.Files,new(),token),token);
    if(!Current())return;
    if(batch.AllJson&&packet.Wallet==null&&OnlyNewInventory(report)){
     var next=await Task.Run(()=>InventoryStore.Commit(basis,report,"拖入文件",token),token);
     if(!Current())return;
     win.RecordCommandUse("inventory.import");
     ShowImport(next,report);
    }else if(packet.Wallet==null&&report?["reviewCount"].I()==0&&report["obtained"]==null&&
     report["counts"]["跳过"].I()==0&&report["batch"]["changes"] is Arr {Count:0}){
     status.Text="文件已导入或没有新记录，未重复添加。";
    }else{
     status.Text="有更新或需核对的内容，请在预览中确认。";
     var dialog=new InventoryImport(win,Owner,basis,paths,packet:packet);
     dialog.ShowDialog();
     if(Current()&&dialog.Saved is {} saved)ShowImport(saved,dialog.Report);
     else if(Current())status.Text="本次未导入，档案保持不变。";
    }
   }catch(Exception e){if(Current())status.Text="未导入。"+e.Message;}
   finally{if(dropRequest==run)dropRequest=null;}
  }
 }
}
