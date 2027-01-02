using System.Collections.Specialized;

namespace Rotation;

partial class MainWin {
 // A table knows the order and filters of its own view. A seek may highlight
 // a preceding row, but must never send that row's frame back to the player.
 readonly HashSet<ReportFollower> visibleFollowers=[];
 bool followingTimeline;
 object timelineRow;
 DispatcherOperation followPending;
 UIElement scrubOwner;
 bool scrubbing;
 string followNotice;

 void TrackScrubbing(UIElement source){
   source.IsMouseCaptureWithinChanged+=(_,e)=>{
     if((bool)e.NewValue)scrubOwner=source;
     else if(scrubOwner==source)FinishScrubbing();
   };
 }
 void FinishScrubbing(){
   scrubOwner=null;
   if(!scrubbing)return; // Panning or selecting the frame text did not seek.
   scrubbing=false;
   if(followingTimeline)FollowTables();
 }
 void ClearFollowNotice(){
   if(followNotice!=null&&ReferenceEquals(selectionNotice.Text,followNotice)){
     selectionNotice.Text="";selectionNotice.ToolTip=null;
   }
   followNotice=null;
 }
 void StopTableFollow(){
   if(!followingTimeline)return;
   followingTimeline=false;scrubbing=false;timelineRow=null;
   ClearFollowNotice();
   foreach(var follow in visibleFollowers)follow.ClosePreview();
 }

 void SeekTimeline(int frame,object preferred=null){
   if(result==null||archivePane!=null){Seek(frame);return;}
   if(preferred is Item[] markers)preferred=markers.FirstOrDefault();
   if(preferred is not (Hit or Item))preferred=null;
   int target=Math.Clamp(frame,0,chart.Total);
   if(sharedHit!=null&&(sharedHit.Frame!=target||preferred is Hit h&&!ReferenceEquals(sharedHit,h))){
     sharedHit=null;selectionNotice.Text="";selectionNotice.ToolTip=null;
   }
   if(!followingTimeline||target!=current)SeekCore(target);
   followingTimeline=true;timelineRow=preferred;
   // A burst of cursor inputs can arrive before WPF applies even the first
   // scroll command. Only commit the final target for that dispatcher turn.
   scrubbing=scrubOwner!=null;
   if(scrubbing)FollowTables();else QueueTableFollow();
 }
 void QueueTableFollow(){
   if(!followingTimeline||followPending!=null)return;
   followPending=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
     followPending=null;FollowTables();
   }));
 }
 void FollowTables(){
   if(!followingTimeline||linkReports||result==null)return;
   linkReports=true;
   try{
     string notice=null;
     bool exact=false;
     foreach(var follow in visibleFollowers){
       int f=follow.Locate(current,timelineRow);
       if(f<0||!follow.Summary)continue;
       exact=f==current;
       notice=exact?$"{follow.Name} F{f}":$"{follow.Name} 上一条 F{f} · 相差 {current-f} 帧";
     }
     if(notice==null)ClearFollowNotice();
     else if(followNotice!=notice||selectionNotice.Text!=notice){
       selectionNotice.Text=notice;selectionNotice.ToolTip=notice;
       selectionNotice.Foreground=B(exact?Blue:Dim);
       followNotice=selectionNotice.Text;
     }
   }finally{linkReports=false;}
 }

 sealed class ReportFollower {
   readonly MainWin w;
   readonly DataGrid grid;
   internal DataGrid Table=>grid;
   internal string Name{get;}
   internal bool Summary=>grid==w.hits||grid==w.log||grid==w.enemy;
   (int Frame,int Row)[] index;
   object automatic;
   ScrollViewer viewport;
   ReportScrollPreview preview;
   int previewPick=-1;
   internal ReportFollower(MainWin owner,DataGrid target,string name){
     w=owner;grid=target;Name=name;
     ReportScrollPreview.Install(grid);
     grid.IsVisibleChanged+=(_,_)=>{
       if(grid.IsVisible)w.visibleFollowers.Add(this);
       else{w.visibleFollowers.Remove(this);ClosePreview();viewport=null;}
       w.QueueTableFollow();
     };
     ((INotifyCollectionChanged)grid.Items).CollectionChanged+=(_,_)=>{
       index=null;automatic=null;ClosePreview();
       if(grid.IsVisible)w.QueueTableFollow();
     };
     // Clicking an already highlighted row does not fire SelectionChanged.
     // It still has to open the original hit/log frame when the cursor is in a gap.
     grid.PreviewMouseLeftButtonDown+=(_,e)=>{
       if(automatic==null||!ReferenceEquals(grid.SelectedItem,automatic)||
         WorkspaceParent<DataGridRow>(e.OriginalSource as DependencyObject) is not {} row||
         !ReferenceEquals(row.Item,automatic))return;
       var item=automatic;automatic=null;
       if(item is Hit h)w.ReportPosition(h.Frame,h.Index,true);
       else if(item is Item i){
         if(grid==w.enemy)w.Seek(i.Frame);else w.ReportPosition(i);
       }
     };
     grid.SelectionChanged+=(_,_)=>{if(!w.linkReports)automatic=null;};
   }
   void Build(){
     var rows=new (int Frame,int Row)[grid.Items.Count];
     bool chronological=true;
     for(int i=0;i<rows.Length;i++){
       int frame=grid.Items[i] switch{Hit h=>h.Frame,Item a=>a.Frame,_=>int.MaxValue};
       rows[i]=(frame,i);
       if(i>0&&frame<rows[i-1].Frame)chronological=false;
     }
     // Row index breaks ties in the current visible sort order.
     if(!chronological)Array.Sort(rows);
     index=rows;
   }
   internal void ClosePreview(){
     preview?.Finish();preview=null;previewPick=-1;
   }
   internal int Locate(int frame,object preferred){
     if(!grid.IsVisible||grid.IsMouseCaptureWithin||grid.Items.Count==0){
       ClosePreview();return -1;
     }
     if(index==null)Build();
     int lo=0,hi=index.Length;
     while(lo<hi){
       int mid=lo+(hi-lo)/2;
       if(index[mid].Frame<=frame)lo=mid+1;
       else hi=mid;
     }
     int f=lo==0?-1:index[lo-1].Frame;
     int pick=-1;
     int last=preview!=null?previewPick:grid.SelectedIndex;
     for(int i=lo-1;i>=0&&index[i].Frame==f;i--){
       int row=index[i].Row;
       var entry=grid.Items[row];
       if(preferred!=null&&(ReferenceEquals(entry,preferred)||
         entry is Item {RelatedHit:not null} e&&ReferenceEquals(e.RelatedHit,preferred)||
         entry is Item rowEvent&&preferred is Item {Index:>=0} marker&&rowEvent.Index==marker.Index)){
         pick=row;break;
       }
       if(pick!=last||pick<0)pick=row;
     }
     viewport??=Scroller(grid);
     bool live=w.scrubbing&&viewport?.ViewportHeight>0;
     if(live)preview??=ReportScrollPreview.Create(grid,viewport);
     double top=TopFor(pick<0?index[0].Row:pick);
     if(live&&preview!=null){
       previewPick=pick;preview.Show(pick,top);return f;
     }
     ClosePreview();
     if(grid.SelectedIndex!=pick)grid.SelectedIndex=pick;
     automatic=grid.SelectedItem;
     if(viewport!=null&&Math.Abs(top-viewport.VerticalOffset)>.01)viewport.ScrollToVerticalOffset(top);
     return f;
   }
   double TopFor(int row){
     if(viewport==null||viewport.ViewportHeight<=0)return 0;
     double scale=ScrollScale(grid,viewport);
     double start=row*scale,end=start+scale,top=preview?.Offset??viewport.VerticalOffset,height=viewport.ViewportHeight;
     if(start>=top-.01&&end<=top+height+.01)return top;
     // Leave context above the row without forcing synchronous layout or
     // moving the horizontal scrollbar, focus, sort or selection filters.
     return Math.Clamp(start-Math.Floor(height/scale/3)*scale,0,viewport.ScrollableHeight);
   }
 }
}
