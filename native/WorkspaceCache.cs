namespace Rotation;

internal static class WorkspaceCachePolicy {
 internal const string Id="workspace.cache";
 internal const string All="全部缓存",Fast="快速切换",Balanced="平衡",Lean="节省内存";
 // Only tabs opened and visited during this session can own a layer.
 internal static int Limit(string mode)=>mode switch{All=>MainWin.MaxWorkspaceTabs-1,Lean=>0,Balanced=>2,_=>4};
 internal static string Describe(string mode)=>mode switch{
   All=>"保留所有已访问且仍打开的可缓存布局，切回来时直接复用。打开的布局越多，占用的内存越多。关闭标签可释放缓存。",
   Lean=>"不缓存后台布局。离开时释放可重建的分析视图，切回时逐区加载。",
   Balanced=>$"保留最近 {Limit(mode)} 个后台布局。常用布局切换快，较早的布局按需重建。",
   _=>$"保留最近 {Limit(mode)} 个后台布局。适合频繁切换排轴、逐帧、曲线、战场和蓝图，会多占用一些内存。"
 };
}

partial class MainWin {
 // Keep visited ordinary views attached and collapsed, subject to the selected limit.
 // A detached WPF tree pays for styles, templates and Loaded all over again.
 // Editors which use Unloaded to cancel jobs or release devices stay on the
 // normal path. This cache never owns a plan, a snapshot or a new undo stack.
 static int ParkedLimit=>WorkspaceCachePolicy.Limit(Preferences.Saved.Text(WorkspaceCachePolicy.Id));
 sealed record ParkedLayout(WorkspaceTab Tab,Area Root,Grid Layer,Canvas Guide,
   (Area Leaf,AreaView Live,FrameworkElement Panel)[] Panels,Border[] Slots,AreaEdge[] Edges,
   (TextBlock title,string kind)[] Headers,int Theme,long GraphVersion,int Frame,
   (Border Slot,UIElement Content)[] Suspended);
 readonly List<ParkedLayout> parked=[];
 readonly Grid workspaceLayers=new(){ClipToBounds=true};
 Grid activeLayer;

 // On first use present the timeline / primary editor before measuring the
 // secondary tables. Background priority yields to rendering and to input.
 // A different layout cancels unfinished mounts instead of attaching to it.
 readonly Dictionary<Area,Border> pendingPanels=[];
 DispatcherOperation panelLoad;
 bool CanStagePanels(Area visible)=>switchingWorkspace&&visible.A!=null&&
   visible.Leaves().Any(a=>a.Kind is "战斗时间轴" or "出伤时间轴" or "二维战场" or "蓝图编辑器" or "动作编辑器");
 static bool SecondaryPanel(Area a)=>a.PendingRestore&&a.Frozen==null&&
   a.Kind is "逐帧" or "逐击伤害" or "战斗日志" or "反应记录" or "敌人阶段" or "目标伤害" or "数据曲线" or "综合分析";
 void QueuePanel(Area area,Border slot){
   var loading=T("正在载入…",Dim,11);
   loading.Margin=M(10,7);loading.VerticalAlignment=VerticalAlignment.Top;
   slot.Child=loading;pendingPanels.Add(area,slot);
   panelLoad??=Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(LoadNextPanel));
 }
 void LoadNextPanel(){
   panelLoad=null;
   if(pendingPanels.Count==0)return;
   var (area,slot)=pendingPanels.First();
   pendingPanels.Remove(area);
   var view=area.Live;
   if(result!=null){
     if(view.Content is CurvePane curve)curve.ShowResult(result,current,false);
     foreach(var refresh in view.Tables)refresh();
     foreach(var frame in view.Frames)DrawFrame(frame);
   }
   slot.Child=view.Content;
   ApplyWorkspaceViews();
   if(area.Kind is "逐击伤害" or "目标伤害" or "综合分析")SyncSelectedHit();
   if(pendingPanels.Count!=0)
     panelLoad=Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(LoadNextPanel));
 }
 void CancelPanelLoad(){
   panelLoad?.Abort();panelLoad=null;pendingPanels.Clear();
 }

 static bool CanPark(Area a)=>a.Panel!=null&&a.Live!=null&&a.Frozen==null&&(a.Kind is
   "队伍与环境" or "动作编辑器" or "综合分析" or "战斗时间轴" or "出伤时间轴" or "逐帧" or
   "逐击伤害" or "战斗日志" or "反应记录" or "目标伤害" or "敌人阶段" or "能量与等待" or
   "伤害构成" or "数据曲线" or "二维战场" or "蓝图编辑器" or "技能时间轴" or "模组管理器" or
   "逐帧调试" or "战斗规则" or "元素与反应"||a.Live.Content is InventoryShelf {CanPark:true});

 void ParkWorkspace(){
   if(ParkedLimit==0||activeLayer==null||maximized!=null||SinglePaneLayout||TemporaryWorkspace||pendingPanels.Count!=0)return;
   var leaves=workspace.Leaves().ToArray();
   if(leaves.Any(a=>a.Panel==null||a.Live==null||a.Frozen!=null))return;
   // An editor with its own job/device lifecycle still receives Unloaded.
   // It no longer forces every neighbouring editor out of the visual tree.
   var suspend=leaves.Where(a=>!CanPark(a)).ToArray();
   if(suspend.Length>0&&(suspend.Length==leaves.Length||Preferences.Saved.Text(WorkspaceCachePolicy.Id)!=WorkspaceCachePolicy.All))return;
   var suspended=new List<(Border Slot,UIElement Content)>();
   foreach(var a in suspend){
     var content=a.Live.Content;
     if(VisualTreeHelper.GetParent(content) is not Border slot||!slots.Contains(slot)||slot.Child!=content)return;
     suspended.Add((slot,content));
   }
   var graphs=leaves.Select(a=>a.Live.Content).OfType<BlueprintPane>().ToArray();
   if(graphs.Any(p=>!p.CanPark))return;
   foreach(var (slot,_) in suspended)slot.Child=null;
   foreach(var a in leaves){
     if(a.Live.Content is InventoryShelf shelf&&shelf.CanPark)shelf.Park();
     if(a.Live.Content is RulesPane rules)rules.Park();
     if(a.Live.Content is ElementWorkspace elements)elements.Park();
   }
   foreach(var graph in graphs)graph.Park();
   parked.Add(new(currentTab,workspace,activeLayer,dockGuide,
     leaves.Select(a=>(a,a.Live,a.Panel)).ToArray(),slots.ToArray(),edges.ToArray(),
     blueprintHeaders.ToArray(),PreferenceTheme.Revision,blueprints?.Revision??0,current,suspended.ToArray()));
   activeLayer.Visibility=Visibility.Collapsed;
   activeLayer=null;slots.Clear();
 }

 void RemoveLayer(Grid layer,IEnumerable<Border> holders){
   if(layer!=null)workspaceLayers.Children.Remove(layer);
   foreach(var holder in holders)holder.Child=null;
 }
 void DiscardLayer(ParkedLayout layer){
   parked.Remove(layer);
   RemoveLayer(layer.Layer,layer.Slots);
 }
 void ForgetBlueprintLayouts(){
   foreach(var layer in parked.Where(l=>l.Panels.Any(p=>p.Leaf.Kind is "蓝图编辑器" or "技能时间轴")).ToArray())
     DiscardLayer(layer);
 }
 void ResetWorkspaceCache(){
   foreach(var layer in parked.ToArray())DiscardLayer(layer);
 }
 // Only release read-only views whose settings were captured by
 // CaptureWorkspaceState. Editors, tasks, comparisons and undo history stay
 // with their tab. A new panel will bind to the latest sample on demand.
 void ReleaseReportViews(WorkspaceTab tab){
   if(tab==null||tab==currentTab)return;
   foreach(var a in tab.Root.Leaves()){
     if(a.Live==null||a.Frozen!=null)continue;
     if(a.Live.Content is ModManager manager)manager.ReleaseCatalog();
     if(a.Kind is "逐帧" or "逐击伤害" or "战斗日志" or "反应记录" or "敌人阶段" or "目标伤害" or
        "伤害构成" or "能量与等待"||a.Live.Content is CurvePane {CanReleaseView:true}){
       if(!a.PendingRestore&&LocalState(a).Tables is {} tables){
         foreach(var (view,state) in TablesFor(a).Zip(tables)){
           if(state==null||view.Grid.Items.SortDescriptions.Count==0)continue;
           state.Sort=view.Grid.Items.SortDescriptions.ToArray();
           if(view.Lens!=null)state.HitOrder=Preferences.Current.Text("table.sort");
         }
       }
       a.Live=null;
     }
   }
 }
 void TrimWorkspaceCache(bool changed=false){
   int limit=ParkedLimit;
   while(parked.Count>limit){
     var oldest=parked[0];
     DiscardLayer(oldest);
     if(!changed)ReleaseReportViews(oldest.Tab);
   }
   if(changed&&workspaceBook!=null){
     foreach(var tab in workspaceBook.Tabs)
       if(!parked.Any(layer=>layer.Tab==tab))ReleaseReportViews(tab);
   }
 }
 bool ResumeLayer(Area layout,out bool sameFrame){
   sameFrame=false;
   var layer=parked.FirstOrDefault(l=>l.Tab==currentTab);
   if(layer==null)return false;
   if(layer.Root!=layout||layer.Theme!=PreferenceTheme.Revision||
     layer.Panels.Any(p=>p.Live!=p.Leaf.Live||p.Leaf.Frozen!=null)){
     DiscardLayer(layer);return false;
   }
   parked.Remove(layer);
   activeLayer=layer.Layer;dockGuide=layer.Guide;
   slots.AddRange(layer.Slots);edges.AddRange(layer.Edges);
   blueprintHeaders.AddRange(layer.Headers);
   foreach(var (slot,content) in layer.Suspended)slot.Child=content;
   bool reportChanged=currentTab.ReportVersion!=reportRevision;
   foreach(var (leaf,live,panel) in layer.Panels){
     leaf.Panel=panel;
     if(live.Content is BlueprintPane graph)graph.Resume(layer.GraphVersion);
     if(live.Content is InventoryShelf shelf)shelf.Resume(currentTab.PlanVersion!=planRevision);
     if(live.Content is RulesPane rules)rules.Resume(reportChanged);
     if(live.Content is ElementWorkspace elements)elements.Resume(currentTab.PlanVersion!=planRevision,reportChanged);
     if(live.Content is DebugPane debug){
       if(reportChanged)debug.Rebind();
       else if(layer.Frame!=current)debug.Present();
     }
   }
   sameFrame=currentTab.PlanVersion==planRevision&&currentTab.ReportVersion==reportRevision&&layer.Frame==current;
   UpdateBlueprintHeaders();
   activeLayer.Visibility=Visibility.Visible;
   return true;
 }

 sealed partial class InventoryShelf {
   bool parkedShelf;
   internal bool CanPark=>IsLoaded&&!quickApplying&&!switching&&!importOnSelect&&pendingDrop==null&&dropRequest==null&&
     process==null&&(Selected?.Bag==null||Snapshot!=null);
   internal void Park(){parkedShelf=true;win.RosterChanged-=RefreshParty;}
   internal void Resume(bool teamChanged){
     if(!parkedShelf)return;
     parkedShelf=false;
     win.RosterChanged+=RefreshParty;
     RefreshList(Selected?.Key,keepView:true);
     if(teamChanged)RefreshParty();
   }
 }

 sealed partial class CurvePane {
   // Search, custom hit queries and a reversible clear are transient edits.
   internal bool CanReleaseView=>!Searching&&!only&&removed==null&&closed.Count==0&&settings.Page!="hit";
 }
}

sealed partial class BlueprintPane {
 internal bool CanPark=>IsLoaded&&attached&&activeChild==null&&searchLayer==null&&mode==Mode.None;
 internal void Park(){
   RememberTimeline();PersistView();
   s.Changed-=OnChanged;attached=false;
 }
 internal void Resume(long revision){
   if(!attached){s.Changed+=OnChanged;attached=true;}
   if(s.Revision!=revision)Render();
 }
}
