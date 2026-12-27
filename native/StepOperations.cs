namespace Rotation;

partial class MainWin {
 const int MaxActionSteps=300;
 // Gap is a boundary in the *original* list, 0 before the first and Count
 // after the last. Both the preview and the write use this exact calculation.
 readonly record struct StepTarget(int Gap,int Zone);
 readonly record struct StepPlacement(int At,string Problem){
   public bool Allowed=>string.IsNullOrEmpty(Problem);
 }
 static int[] SelectedSteps(DataGrid grid)=>grid.SelectedItems.Cast<StepRow>().Select(r=>r.Index-1).Order().ToArray();
 StepPlacement PlaceSteps(int[] rows,StepTarget target,bool copy){
   int gap=target.Gap,z=target.Zone;
   if(rows.Length==0||rows[0]<0||rows[^1]>=Steps.Count||gap<0||gap>Steps.Count||z<0||z>=Areas.Length)
     return new(-1,"移回动作表或分区标签");
   if(copy&&rows.Length+Steps.Count>MaxActionSteps)return new(-1,$"最多 {MaxActionSteps} 步，无法复制");
   if(gap>0&&Zone(Steps[gap-1])>z||gap<Steps.Count&&Zone(Steps[gap])<z)return new(-1,"分区或位置已变化");
   int at=copy?gap:gap-rows.Count(i=>i<gap);
   if(!copy&&rows[0]==at&&rows[^1]-at+1==rows.Length&&rows.All(i=>Zone(Steps[i])==z))
     return new(at,"当前位置");
   return new(at,null);
 }
 bool ApplyStepPlacement(Border host,int[] rows,StepTarget target,bool copy){
   var chosen=PlaceSteps(rows,target,copy);
   if(!chosen.Allowed)return false;
   var items=rows.Select(i=>copy?Steps[i].Copy():Steps[i]).ToArray();
   if(copy)foreach(var step in items)InputTape.CopyStep(plan,step);
   if(!copy)for(int i=rows.Length-1;i>=0;i--)Steps.RemoveAt(rows[i]);
   for(int i=0;i<items.Length;i++){
     if(Zone(items[i])!=target.Zone)items[i]["zone"]=target.Zone;
     Steps.Insert(chosen.At+i,items[i]);
   }
   zone=target.Zone;
   CommitSteps(host,chosen.At,items.Length);
   return true;
 }
 void CommitSteps(Border host,int start,int count=1){
   CommitStep(start);
   if(start>=0)FocusSteps(host,start,count);
 }
 void FocusSteps(Border host,int start,int count=1){
   if(host.Tag is not DataGrid table||start<0||start>=table.Items.Count)return;
   table.SelectedIndex=start;
   for(int i=1;i<count&&start+i<table.Items.Count;i++)
     if(!table.SelectedItems.Contains(table.Items[start+i]))table.SelectedItems.Add(table.Items[start+i]);
   table.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
     if(!table.IsVisible||host.Tag!=table||start>=table.Items.Count)return;
     var row=table.Items[start];table.ScrollIntoView(row);
     table.CurrentCell=new DataGridCellInfo(row,table.Columns[3]);
     table.Focus();
   }));
 }
 static void KeepStepScroll(DataGrid previous,DataGrid next){
   if(previous?.IsVisible!=true||Scroller(previous) is not {} scroll)return;
   double y=scroll.VerticalOffset,x=scroll.HorizontalOffset;
   if(x==0&&y==0)return;
   next.Loaded+=Restore;
   void Restore(object sender,RoutedEventArgs e){
     next.Loaded-=Restore;
     if(Scroller(next) is not {} scroller)return;
     scroller.ScrollToVerticalOffset(y);
     scroller.ScrollToHorizontalOffset(x);
     next.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
       if(next.IsVisible&&next.SelectedItem!=null)next.ScrollIntoView(next.SelectedItem);
     }));
   }
 }
 string ActionTitle(J step){
   string member=Id(step["who"].I()),key=step["key"].Str();
   string title=step["dashAfter"].Yes()&&member=="nefer"&&key=="charge"?
     step["lateDash"].Yes()?"重击·二段后闪避":"重击·提前闪避":people[member]["actions"][key].Str();
   return step["params"].Str()!=""?title+"  "+step["params"]:title;
 }
 string ActionBadge(int i){
   var step=Steps[i];
   string key=step["key"].Str(),name=Name(Id(step["who"].I()));
   return key switch{
     "wait"=>"等待 "+step["times"]+" 帧",
     "returnpos"=>name+" · 回位 "+step["times"]+" 帧",
     _=>name+" · "+db["actions"][key][0].Str()+(step["dashAfter"].Yes()?"D":"")+" ×"+step["times"]
   };
 }
}
