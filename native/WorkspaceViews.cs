using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Rotation;

// A camera belongs to the viewport. Looking around never mutates the graph,
// creates a document undo step or commits an unfinished group.
sealed class WorkspaceCamera {
 public bool Grid {get;set;}=true;
 public bool? TreeOpen {get;set;}
 public bool? InspectorOpen {get;set;}
 public double Zoom {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 internal string Document;
 internal readonly Dictionary<string,(int Frame,double Scale,double Scroll,string Track,string Event)> Tracks=[];
}
sealed partial class BlueprintPane {
 WorkspaceCamera workspaceCamera;
 Dictionary<string,(int Frame,double Scale,double Scroll,string Track,string Event)> TimelineLocations=>workspaceCamera?.Tracks??s.TimelineViews;
 internal void SetWorkspaceGrid(bool enabled){
   workspaceCamera.Grid=enabled;viewport.Background=enabled?DottedGrid(world.RenderTransform):B(Back);
 }
 bool RestoreWorkspaceCamera(){
   var view=workspaceCamera;
   if(view==null)return false;
   SetWorkspaceGrid(view.Grid);
   if(view.Document!=null&&view.Document!=s.Doc.Id)view.Zoom=0;
   view.Document=s.Doc.Id;
   if(view.Zoom is <.1 or >2.5)return false;
   scale.ScaleX=scale.ScaleY=view.Zoom;
   shift.X=Math.Clamp(view.X,-100000,100000);shift.Y=Math.Clamp(view.Y,-100000,100000);
   UpdateZoomText();return true;
 }
}

partial class MainWin {
 sealed record ColumnPrefs(int Index,double Width,bool Star,bool Hidden);
 sealed class TablePrefs {
   public string Query {get;set;}
   public string Filter {get;set;}
   public HitSelection Hits {get;set;}
   public ColumnPrefs[] Columns {get;set;}
   public double ScrollX {get;set;}
   public double ScrollY {get;set;}
   // Keep a manual header sort across a cache eviction, without persisting
   // column binding names in a layout file or retaining any report rows.
   internal SortDescription[] Sort;
   internal string HitOrder;
   internal TablePrefs WithNewHitColumns(DataGrid grid)=>new(){ScrollX=ScrollX,ScrollY=ScrollY,Columns=[..Columns,..ReadTableView(new(grid)).Columns.Skip(6)]};
 }
 sealed class LocalView {
   public int Tab {get;set;}
   public double Zoom {get;set;}=1;
   public double Offset {get;set;}
   public int Display {get;set;}
   public bool Numbers {get;set;}=true;
   public bool? Frames {get;set;}
   public double Scroll {get;set;}
   public int First {get;set;}
   public int Last {get;set;}
   public int Reference {get;set;}=-1;
   public int ActorFilter {get;set;}
   public bool ExpandEffects {get;set;}
   public bool ShowZeroResources {get;set;}
   public WorkspaceCamera Camera {get;set;}
   public TablePrefs[] Tables {get;set;}
 }
 sealed record TableBinding(DataGrid Grid,TextBox Query=null,ComboBox Filter=null){internal HitLens Lens {get;init;}}
 sealed record TimelineBinding(CheckBox Numbers,ComboBox Mode=null);
 readonly ConditionalWeakTable<UIElement,TableBinding> tableTools=new();
 readonly ConditionalWeakTable<Timeline,TimelineBinding> timelineTools=new();
 sealed class EffectVisibility {internal bool Expanded,ShowZeros;}
 readonly ConditionalWeakTable<Border,EffectVisibility> frameEffects=new();
 static ScrollViewer Scroller(DependencyObject root){
   if(root==null)return null;
   if(root is ScrollViewer scroll)return scroll;
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
     if(Scroller(VisualTreeHelper.GetChild(root,i)) is {} found)return found;
   return null;
 }
 UIElement RegisterTable(UIElement container,DataGrid table,TextBox search,ComboBox choices,HitLens lens=null){
   tableTools.Add(container,new(table,search,choices){Lens=lens});return container;
 }
 IEnumerable<TableBinding> TablesFor(Area area){
   if(area.Live?.Content is not {} content)yield break;
   if(content==viewHost){
     yield return new(hits,find,eventFilter){Lens=mainHitLens};
     foreach(var table in new[]{log,sources,energy,enemy})yield return new(table);
   }else if(content is TabControl extra){
     foreach(var item in extra.Items.OfType<TabItem>())
       if(item.Content is UIElement child&&tableTools.TryGetValue(child,out var t))yield return t;
   }else if(tableTools.TryGetValue(content,out var t))yield return t;
   else if(area.Kind=="动作编辑器"&&content is Border {Tag:DataGrid steps})yield return new(steps);
 }
 Timeline ChartFor(Area area)=>area.Live?.Content==graph?chart:area.Live?.Charts.FirstOrDefault().view;
 // Stored offsets for grids are in rows, including layouts saved before
 // hit lists supported pixel scrolling. Preserve the fractional row too.
 static double ScrollScale(FrameworkElement el,ScrollViewer scroll)=>
   el is DataGrid g&&VirtualizingPanel.GetScrollUnit(g)==ScrollUnit.Pixel&&g.Items.Count>0&&scroll?.ExtentHeight>0
     ?scroll.ExtentHeight/g.Items.Count:1;
 static TablePrefs ReadTableView(TableBinding view){
   var scroll=Scroller(view.Grid);
   return new(){
     Query=view.Query?.Text,Filter=view.Filter?.SelectedItem as string,Hits=view.Lens?.Choice,
     ScrollX=scroll?.HorizontalOffset??0,ScrollY=(scroll?.VerticalOffset??0)/ScrollScale(view.Grid,scroll),
     Columns=view.Grid.Columns.Select(c=>new ColumnPrefs(c.DisplayIndex,PreferenceTables.OriginalWidth(view.Grid,c).Value,c.Width.IsStar,c.Visibility!=Visibility.Visible)).ToArray()
   };
 }
 void ApplyTableView(TableBinding view,TablePrefs prefs,bool restoreScroll=true){
   if(prefs==null)return;
   if(view.Query!=null&&view.Query.Text!=(prefs.Query??""))view.Query.Text=prefs.Query??"";
   if(view.Filter!=null&&prefs.Filter!=null&&!Equals(view.Filter.SelectedItem,prefs.Filter)&&
      view.Filter.Items.Contains(prefs.Filter))view.Filter.SelectedItem=prefs.Filter;
   if(view.Lens!=null&&prefs.Hits?.Valid==true){
     var value=prefs.Hits with{Query=LogQuery(prefs.Query??"")};
     if(value.Valid&&value!=view.Lens.Current)view.Lens.Apply(value);
   }
   var cols=view.Grid.Columns;
   if(view.Lens!=null&&prefs.Columns?.Length==6&&cols.Count==8)
     prefs=prefs.WithNewHitColumns(view.Grid);
   if(prefs.Columns?.Length==cols.Count&&prefs.Columns.All(x=>x!=null&&x.Index>=0&&x.Index<cols.Count)&&
      prefs.Columns.Select(c=>c.Index).Distinct().Count()==cols.Count&&prefs.Columns.Any(x=>!x.Hidden)){
     foreach(var pair in cols.Zip(prefs.Columns).OrderBy(p=>p.Second.Index)){
       var c=pair.First;var data=pair.Second;
       if(c.DisplayIndex!=data.Index)c.DisplayIndex=data.Index;
       var visibility=data.Hidden?Visibility.Collapsed:Visibility.Visible;
       if(c.Visibility!=visibility)c.Visibility=visibility;
       var width=data.Star?new DataGridLength(Math.Clamp(data.Width,.01,128),DataGridLengthUnitType.Star):new DataGridLength(Math.Clamp(data.Width,24,2400));
       var prior=PreferenceTables.OriginalWidth(view.Grid,c);
       if(prior.UnitType!=width.UnitType||Math.Abs(prior.Value-width.Value)>.001)
         PreferenceTables.ApplyWidth(view.Grid,c,width);
     }
   }
   if(prefs.Sort is {Length:>0} order&&view.Grid.Items.CanSort&&
      (prefs.HitOrder==null||prefs.HitOrder==Preferences.Current.Text("table.sort"))&&
      order.All(s=>cols.Any(c=>c.SortMemberPath==s.PropertyName))){
     using(view.Grid.Items.DeferRefresh()){
       view.Grid.Items.SortDescriptions.Clear();
       foreach(var col in cols)col.SortDirection=null;
       foreach(var sort in order){
         view.Grid.Items.SortDescriptions.Add(sort);
         cols.First(c=>c.SortMemberPath==sort.PropertyName).SortDirection=sort.Direction;
       }
     }
   }
   if(restoreScroll&&(prefs.ScrollX>0||prefs.ScrollY>0))RestoreScroll(view.Grid,prefs.ScrollX,prefs.ScrollY);
 }
 void RestoreScroll(FrameworkElement container,double x,double y){
   container.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
     if(container.IsVisible&&Scroller(container) is {} scroll){
       scroll.ScrollToHorizontalOffset(Math.Clamp(x,0,1e6));
       // A seek on the first visible timeline supersedes the saved vertical
       // position of a log or hit table which only just finished loading.
       if(followingTimeline&&visibleFollowers.Any(f=>f.Table==container))QueueTableFollow();
       else scroll.ScrollToVerticalOffset(Math.Clamp(y,0,1e6)*ScrollScale(container,scroll));
     }
   }));
 }
 static LocalView LocalState(Area a){
   a.Views??=[];
   if(!a.Views.TryGetValue(a.Editor,out var view)||view==null)a.Views[a.Editor]=view=new(){Display=a.Kind=="出伤时间轴"?2:0,Tab=0};
   return view;
 }
 // Controls are available even when startup or a blank plan skipped simulation.
 // Defer only positions and choices that require a sample. Never replay old
 // editor controls over changes the user made before the first simulation.
 partial void CaptureWorkspaceState(){
   if(workspace==null)return;
   foreach(var area in workspace.Leaves()){
     if(area.Live?.Content is not FrameworkElement content||area.PendingRestore||area.MissingId!=null)continue;
     var state=LocalState(area);
     bool ready=result!=null&&!area.PendingResult;
     if(ChartFor(area) is {} t){
       if(ready){state.Zoom=t.Zoom;state.Offset=t.Offset;}
       state.Display=t.DisplayMode;state.Numbers=t.ShowNumbers;state.Frames=t.FrameUnit;
     }
     if(ready&&content is CurvePane curve){
       state.First=curve.plot.First;state.Last=curve.plot.Last;state.Reference=curve.plot.Reference;
     }
     if(content==viewHost){state.Tab=tabs.SelectedIndex;if(ready)state.ActorFilter=actorFilter.SelectedIndex;}
     else if(content is TabControl group)state.Tab=group.SelectedIndex;
     if((area.Kind=="队伍与环境"||ready&&area.Kind=="逐帧")&&content.IsVisible&&Scroller(content) is {} scroll)
       state.Scroll=scroll.VerticalOffset;
     var tableViews=TablesFor(area).Select(ReadTableView).ToArray();
     if(tableViews.Length>0){
       if(!ready&&area.Kind!="动作编辑器")
         foreach(var (view,prior) in tableViews.Zip(state.Tables??[]))
           if(prior!=null){view.ScrollX=prior.ScrollX;view.ScrollY=prior.ScrollY;}
       state.Tables=tableViews;
     }
     var frame=content==viewHost?frameBody:area.Live.Frames.FirstOrDefault();
     if(frame!=null){
       var visible=frameEffects.GetOrCreateValue(frame);
       state.ExpandEffects=visible.Expanded;state.ShowZeroResources=visible.ShowZeros;
     }
   }
 }
 void ApplyWorkspaceViews(){
   if(workspace==null)return;
   bool ready=result!=null;
   foreach(var area in workspace.Leaves()){
     bool initial=area.PendingRestore;
     if(area.Live==null||pendingPanels.ContainsKey(area)||!initial&&!(ready&&area.PendingResult))continue;
     area.PendingRestore=false;area.PendingResult=!ready&&area.MissingId==null;
     if(area.MissingId!=null)continue;
     var state=LocalState(area);var content=area.Live.Content;
     if(ChartFor(area) is {} t){
       if(initial){
         if(timelineTools.TryGetValue(t,out var buttons)){
           buttons.Numbers.IsChecked=state.Numbers;
           if(buttons.Mode!=null)buttons.Mode.SelectedIndex=Math.Clamp(state.Display,0,2);
         }
         t.ShowNumbers=state.Numbers;t.FrameUnit=state.Frames;
       }
       if(ready){t.Zoom=state.Zoom;t.Offset=state.Offset;t.Clamp();}
     }
     if(ready&&content is CurvePane curve&&state.Last>state.First&&state.First>=0&&state.Last<=MaxPlanFrames){
       curve.plot.Range(state.First,state.Last);curve.plot.Mark(state.Reference);
     }
     var old=changing;changing=true;
     try{
       if(ready&&content==viewHost)actorFilter.SelectedIndex=Math.Clamp(state.ActorFilter,0,Math.Max(0,actorFilter.Items.Count-1));
       foreach(var (view,prefs) in TablesFor(area).Zip(state.Tables??[])){
         if(initial)ApplyTableView(view,prefs,ready||area.Kind=="动作编辑器");
         else if(area.Kind!="动作编辑器"&&prefs!=null&&(prefs.ScrollX>0||prefs.ScrollY>0))
           RestoreScroll(view.Grid,prefs.ScrollX,prefs.ScrollY);
       }
       if(initial){
         if(content==viewHost)tabs.SelectedIndex=Math.Clamp(state.Tab,0,tabs.Items.Count-1);
         else if(content is TabControl group)group.SelectedIndex=Math.Clamp(state.Tab,0,group.Items.Count-1);
       }
     }finally{changing=old;}
     if(ready&&content==viewHost)Filter();
     if((initial&&area.Kind=="队伍与环境"||ready&&area.Kind=="逐帧")&&content is FrameworkElement panel&&state.Scroll>0)RestoreScroll(panel,0,state.Scroll);
     var frame=content==viewHost?frameBody:area.Live.Frames.FirstOrDefault();
     if(initial&&frame!=null){
       var visible=frameEffects.GetOrCreateValue(frame);
       if(visible.Expanded!=state.ExpandEffects||visible.ShowZeros!=state.ShowZeroResources){
         visible.Expanded=state.ExpandEffects;visible.ShowZeros=state.ShowZeroResources;
         DrawFrame(frame);
       }
     }
   }
 }
 Hit sharedHit;
 bool syncHit;
 void SelectWorkspaceHit(int index){
   if(index<0||index>=chart.Hits.Length)return;
   sharedHit=chart.Hits[index];
   selectionNotice.Text=$"第 {index+1} 击　F{sharedHit.Frame}　目标 {sharedHit.Target}　{sharedHit.Skill}";
   selectionNotice.ToolTip=sharedHit.Details;selectionNotice.Foreground=B(Blue);
   SyncSelectedHit();
 }
 void SyncSelectedHit(){
   if(sharedHit==null||syncHit||workspace==null)return;
   syncHit=true;var prior=linkReports;linkReports=true;
   try{
     foreach(var area in workspace.Leaves().Where(a=>a.Kind is "逐击伤害" or "综合分析" or "目标伤害"))
       foreach(var view in TablesFor(area)){
         var grid=view.Grid;
         if(!ReferenceEquals(grid.SelectedItem,sharedHit)&&grid.ItemsSource is IEnumerable<Hit> values&&values.Any(h=>ReferenceEquals(h,sharedHit)))
           grid.SelectedItem=sharedHit;
         if(grid.ItemsSource is IEnumerable<TargetLine> targets){
           var row=targets.FirstOrDefault(r=>r.Target==sharedHit.Target&&r.First.Actor==sharedHit.Actor&&r.Skill==sharedHit.Skill);
           if(row!=null&&!ReferenceEquals(grid.SelectedItem,row))grid.SelectedItem=row;
         }
       }
   }finally{linkReports=prior;syncHit=false;}
 }
 sealed partial class BattlefieldPane {
   Hit linkedHit;
   internal void SyncWorkspaceTarget(Hit hit){
     if(ReferenceEquals(linkedHit,hit))return;
     if(hit==null){linkedHit=null;return;}
     if(map.Frame!=hit.Frame)return;
     linkedHit=hit;
     if(map.VisibleObjects.FirstOrDefault(t=>t.Kind=="enemy"&&t.Key==hit.Target) is {} target)
       map.Select(target.Id);
   }
 }
 void ForgetPreviousHit(){
   if(sharedHit==null){selectionNotice.Text="";selectionNotice.ToolTip=null;return;}
   selectionNotice.Foreground=B(Gold);
   selectionNotice.Text=$"样本已更新，原 F{sharedHit.Frame} 命中已取消选择";
   selectionNotice.ToolTip=selectionNotice.Text+"。跨样本无法确认同一命中，请重新选择。";
   sharedHit=null;
 }
}
