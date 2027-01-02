namespace Rotation;

partial class MainWin {
 // Handle shell files at the window boundary. Internal drag formats (team
 // members, graph nodes, action rows) must still reach their own controls.
 void InstallFileDrops(){
  EventManager.RegisterClassHandler(typeof(Window),LoadedEvent,new RoutedEventHandler((sender,_)=>{
   var window=(Window)sender;
   window.SetCurrentValue(AllowDropProperty,true);
  }));
  EventManager.RegisterClassHandler(typeof(Window),DragDrop.PreviewDragEnterEvent,new DragEventHandler(FileOver));
  EventManager.RegisterClassHandler(typeof(Window),DragDrop.PreviewDragOverEvent,new DragEventHandler(FileOver));
  EventManager.RegisterClassHandler(typeof(Window),DragDrop.PreviewDropEvent,new DragEventHandler(ReceiveFiles));
 }
 static TControl DropParent<TControl>(DependencyObject obj) where TControl:DependencyObject{
  for(var item=obj;item!=null;item=item is Visual or System.Windows.Media.Media3D.Visual3D?
   VisualTreeHelper.GetParent(item):LogicalTreeHelper.GetParent(item))
   if(item is TControl control)return control;
  return null;
 }
 void FileOver(object sender,DragEventArgs e){
  if(!e.Data.GetDataPresent(DataFormats.FileDrop,false))return;
  e.Handled=true;
  e.Effects=plan!=null&&!InLesson&&!confirmingDrop?e.AllowedEffects&DragDropEffects.Copy:DragDropEffects.None;
 }
 async void ReceiveFiles(object sender,DragEventArgs e){
  if(!e.Data.GetDataPresent(DataFormats.FileDrop,false))return;
  e.Handled=true;e.Effects=DragDropEffects.None;
  if(sender is not Window owner||plan==null||InLesson||confirmingDrop||!e.AllowedEffects.HasFlag(DragDropEffects.Copy))return;
  try{
   if(e.Data.GetData(DataFormats.FileDrop,false) is not string[] {Length:>0} paths)return;
   e.Effects=DragDropEffects.Copy;
   var target=DropParent<InventoryShelf>(e.OriginalSource as DependencyObject);
   // Leave the OLE drop loop before a preview opens its own message loop.
   await Dispatcher.Yield(DispatcherPriority.Background);
   await RouteFiles(owner,target,paths);
  }catch(JsonException ex){
   var line=ex.LineNumber is long index?$"（第 {index+1} 行）":"";
   if(owner.IsVisible)MessageBox.Show(owner,$"JSON 格式不正确{line}，请检查文件后重试。","未能导入文件",MessageBoxButton.OK,MessageBoxImage.Warning);
  }catch(Exception ex){
   if(owner.IsVisible)MessageBox.Show(owner,ex.Message,"未能导入文件",MessageBoxButton.OK,MessageBoxImage.Warning);
  }
 }
 enum FileDestination { Inventory, Plan, Lunaris, Release }
 static FileDestination Destination(J doc){
  if(IsLunarisRecord(doc))return FileDestination.Lunaris;
  if(doc is not Obj obj)return FileDestination.Inventory;
  if(obj["team"] is Arr&&obj["steps"] is Arr)return FileDestination.Plan;
  if(obj["format"].Str() is ReleaseCodec.Format or ReleaseCodec.Equipment or ReleaseCodec.Rules or
   Blueprint.Format or ActorLibrary.Format or EnemyLibrary.Format or ElementLibrary.Format or ElementLibrary.SetFormat||
   obj["source"] is Obj embedded&&embedded["format"].Str() is ReleaseCodec.Rules or ElementLibrary.SetFormat)
   return FileDestination.Release;
  return FileDestination.Inventory;
 }
 // Keep the files we described, even if the user selects a profile later.
 sealed record DropBatch(string[] Paths,FileDestination Kind=FileDestination.Inventory,J Data=null,KameraFiles Packet=null,string Summary=null){
  internal bool AllJson=>Paths.All(IsJson);
 }
 static bool IsJson(string path)=>Path.GetExtension(path).Equals(".json",StringComparison.OrdinalIgnoreCase);
 static DropBatch InspectDrop(string[] paths){
  if(paths.Length is <1 or >16)throw new InvalidDataException("排轴、战斗记录和模组请单独拖入。背包每批最多 16 个文件。");
  if(paths.Length==1){
   string path=InventoryStore.LocalInput(paths[0]);
   if(Directory.Exists(path)||Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase))return new(paths);
   if(!IsJson(path))throw new InvalidDataException("请拖入排轴、Lunaris、模组或背包 JSON，也可使用材料 CSV 和 GenshinData 文件夹。");
   // Large plans and release bundles have a larger limit than inventory JSON.
   using var stream=File.OpenRead(path);
   if(stream.Length>64*1024*1024)throw new InvalidDataException("请使用不超过 64 MiB 的 JSON。");
   if(stream.Length>16*1024*1024){
    var data=J.Parse(stream,documentOptions:new(){AllowDuplicateProperties=false,MaxDepth=64});
    if(Destination(data)==FileDestination.Inventory)throw new InvalidDataException("单个背包文件不能超过 16 MiB。");
    return Document(data,stream.Length);
   }
  }
  if(!paths.Any(IsJson))return new(paths);
  var raw=InventoryStore.ReadFiles(paths,CancellationToken.None);
  var totals=new int[4];
  for(int i=0;i<paths.Length;i++){
   if(!IsJson(paths[i]))continue;
   var text=raw[i]["text"].Str();
   var doc=J.Parse(text.TrimStart('\uFEFF'),documentOptions:new(){AllowDuplicateProperties=false,MaxDepth=64});
   if(Destination(doc)!=FileDestination.Inventory){
    if(paths.Length>1)throw new InvalidDataException("排轴、战斗记录和模组请单独拖入，本批文件未导入。");
    return Document(doc,Encoding.UTF8.GetByteCount(text));
   }
   if(doc is Arr parts)totals[2]+=parts.Count;
   if(doc is not Obj o)continue;
   for(int k=0;k<totals.Length;k++)
    totals[k]+=o[InventoryView.Kinds[k]] switch{Arr rows=>rows.Count,Obj dict=>dict.Count,_=>0};
   if(o["artifacts"]==null)foreach(var slot in new[]{"flower","feather","sand","cup","head"})
     if(o[slot] is Arr rows)totals[2]+=rows.Count;
  }
  var packet=KameraFiles.Parse(paths,raw,CancellationToken.None);
  var contents=string.Join("　",Enumerable.Range(0,4).Where(i=>totals[i]>0).Select(i=>$"{InventoryView.Labels[i]} {totals[i]:N0}"));
  int csv=paths.Count(p=>!IsJson(p));
  if(csv>0)contents=(contents+"　材料 CSV "+csv+" 份").Trim();
  return new(paths,Packet:packet,Summary:contents);
  DropBatch Document(J doc,long length){
   var kind=Destination(doc);
   if(kind==FileDestination.Lunaris&&length>8*1024*1024)throw new InvalidDataException("战斗记录不能超过 8 MiB。");
   return new(paths,kind,doc);
  }
 }
 async Task RouteFiles(Window owner,InventoryShelf shelf,string[] paths){
  bool Ready()=>owner.IsVisible&&owner.IsEnabled&&!InLesson&&plan!=null;
  if(!Ready()||confirmingDrop)return;
  shelf??=owner.Content as InventoryShelf;
  if(shelf==null&&owner==this){
   var opened=OwnedWindows.Cast<Window>().Where(d=>d.IsVisible&&d.IsEnabled).Select(d=>d.Content).OfType<InventoryShelf>().ToList();
   if(opened.Count==1)shelf=opened[0];
  }
  var selected=shelf?.DropAccount;
  var initialPlan=planRevision;
  var batch=await Task.Run(()=>InspectDrop(paths));
  if(!Ready()||confirmingDrop)return;
  var kind=batch.Kind;var data=batch.Data;
  if(kind==FileDestination.Inventory){
   var preview=owner as InventoryImport;
   if(preview?.AcceptsFiles!=true)preview=null;
   void CheckAccount(){
    if(shelf!=null&&(!shelf.IsLoaded||selected!=shelf.DropAccount))
     throw new InvalidOperationException("目标档案已更改，请重新拖入文件。");
   }
   CheckAccount();
   if(batch.Packet!=null&&!ConfirmDrop(owner,batch,shelf?.DropLabel,preview))return;
   if(!Ready())return;
   CheckAccount();
   if(preview!=null){
    await preview.Open(paths,dropped:batch.AllJson,packet:batch.Packet);return;
   }
   if(shelf==null){
    var d=Dialog(owner,"练度与背包",1120,754);
    d.Content=shelf=new InventoryShelf(this,close:d.Close);
    d.Show();
    await Dispatcher.Yield(DispatcherPriority.Loaded);
   }else if(Window.GetWindow(shelf) is {} host&&host!=owner)host.Activate();
   await shelf.ReceiveDrop(batch);
   return;
  }
  if(!ConfirmDrop(owner,batch)||!Ready())return;
  if(busy||initialPlan!=planRevision||!FinishWorkspaceInput())
   throw new InvalidOperationException("当前排轴正在运行或已经变化，请稍后重新拖入。");
  if(kind==FileDestination.Lunaris){ShowLunaris(data,paths[0],owner);return;}
  if(kind==FileDestination.Release){
   var desk=new ReleaseDesk(this);
   desk.View.Owner=owner;
   desk.View.Loaded+=(_,_)=>desk.Start(()=>desk.LoadBundle(paths[0],data));
   desk.View.ShowDialog();return;
  }
  var revision=planRevision;
  await Bridge("check",data);
  if(!Ready())return;
  if(busy||revision!=planRevision)throw new InvalidOperationException("核对时排轴已更新，未替换当前方案。");
  Use(data);OnPlanOpened(paths[0]);
 }
}
