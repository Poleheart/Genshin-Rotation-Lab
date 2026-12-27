namespace Rotation;
partial class MainWin {
 TraceRun recording,comparison;
 TraceRow instruction;
 TracePoints debugPoints;
 TracePoints Points=>debugPoints??=new();
 string debugNotice="";
 bool locatingTrace,linkReports;
 Obj capturePrefs=new(){["sample"]=1,["start"]=0,["limit"]=50000,["values"]=true,["port"]=""};
 IEnumerable<DebugPane> DebugViews()=>archivePane!=null?[archivePane]:workspace?.Leaves().Select(a=>a.Live?.Content).OfType<DebugPane>()??[];
 void EachDebug(Action<DebugPane> update){
   foreach(var p in DebugViews().ToArray())if(p.IsLoaded)update(p);
 }
 void OpenDebug(Action<DebugPane> afterOpen=null){
   var leaf=workspace.Leaves().FirstOrDefault(a=>a.Kind=="逐帧调试");
   if(leaf==null){
     leaf=workspace.Leaves().FirstOrDefault(a=>a.Kind=="综合分析")??workspace.Leaves()
       .Where(x=>x.Kind is not ("战斗规则" or "蓝图编辑器" or "技能时间轴" or "圣遗物优化" or "参数反演" or "模组管理器"))
       .OrderByDescending(a=>(a.Panel?.ActualWidth??0)*(a.Panel?.ActualHeight??0)).FirstOrDefault();
     if(leaf==null){
       var area=workspace.Leaves().First();
       DivideArea(area,false,"逐帧调试");leaf=area.B;if(leaf==null)return;
     }
     ChangeArea(leaf,"逐帧调试");if(leaf.Kind!="逐帧调试")return;
   }
   if(maximized!=leaf&&(maximized!=null||leaf.Panel==null||leaf.Panel.ActualHeight<430||leaf.Panel.ActualWidth<840)){
     maximized=leaf;DrawWorkspace();
   }
   leaf.Live?.Content.Focus();
   if(afterOpen!=null&&leaf.Live?.Content is DebugPane debug){
     var run=recording;
     if(debug.IsLoaded)afterOpen(debug);
     else debug.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
       if(debug.IsLoaded&&recording==run)afterOpen(debug);
     }));
   }
 }
 void BindDebug(){
   instruction=null;debugNotice="";
   if(recording!=null){
     recording.Names=chart.Names;recording.Damage=chart.Hits;recording.Log=events;
     Points.Evaluate(recording);
     if(Points.Stops.Count!=0){
       instruction=recording.BySeq[Points.Stops.Min];debugNotice="停在首个断点或失败的断言";
     }else instruction=recording.Rows.FirstOrDefault();
   }else debugPoints?.Evaluate(null);
   EachDebug(p=>p.Rebind());
 }
 void FollowFrame(){
   if(recording==null||locatingTrace)return;
   if(instruction?.Frame!=current){
     instruction=recording.At(current).FirstOrDefault();
     debugNotice=instruction==null?recording.Absent(current)+" · 本帧无可用指令":"";
   }
   EachDebug(p=>p.Present());
 }
 void GoTrace(TraceRow row,string notice="",int? at=null,bool reveal=true){
   if(recording==null||row!=null&&row.Run!=recording)return;
   instruction=row;
   int frame=row?.Frame??at??current;
   debugNotice=notice!=""?notice:row==null?recording.Absent(frame)+" · 本帧无可用指令":"";
   locatingTrace=true;
   try{if(frame!=current)Seek(frame);}finally{locatingTrace=false;}
   EachDebug(p=>p.Present(reveal));
 }
 void TraceStep(string mode,int dir=1){
   if(recording==null)return;
   var run=recording;
   int pos=instruction==null?run.Lower(current+(dir>0?1:0)):run.Index[instruction.Seq]+(dir>0?1:0);
   int index=dir>0?pos:pos-1;
   if(mode=="frame"){
     int frame=Math.Clamp(current+dir,0,chart.Total);
     GoTrace(run.At(frame).FirstOrDefault(),at:frame);return;
   }
   if(mode=="continue"){
     int lower=dir>0?instruction?.Seq+1??run.At(current+1).FirstOrDefault()?.Seq??(index<run.Rows.Length?run.Rows[index].Seq:int.MaxValue):0;
     int upper=dir<0?instruction?.Seq-1??(index>=0?run.Rows[index].Seq:0):int.MaxValue;
     if(upper>=lower){
       var range=Points.Stops.GetViewBetween(lower,upper);
       if(range.Count>0){GoTrace(run.BySeq[dir>0?range.Min:range.Max],"已停在断点或失败的断言");return;}
     }
     GoTrace(dir>0?run.Rows.LastOrDefault():run.Rows.FirstOrDefault(),dir>0?"已到记录结尾，后续没有断点":"已到记录开头，此前没有断点");return;
   }
   while(index>=0&&index<run.Rows.Length){
     var row=run.Rows[index];
     if(mode=="step"||mode=="event"&&row.Event!=instruction?.Event||mode=="hit"&&row.HitIndex>=0&&row.HitIndex!=instruction?.HitIndex){
       GoTrace(row);return;
     }
     index+=dir;
   }
   GoTrace(instruction,dir>0?"已到记录结尾":"已到记录开头");
 }
 bool DebugKey(KeyEventArgs e){
   if(e.Handled||Keyboard.FocusedElement is TextBoxBase or ComboBox||Keyboard.Modifiers is not (ModifierKeys.None or ModifierKeys.Shift))return false;
   var active=DebugViews().FirstOrDefault(x=>x.IsVisible&&(x.IsMouseOver||x.IsKeyboardFocusWithin));
   if(active==null||recording==null)return false;
   int dir=Keyboard.Modifiers==ModifierKeys.Shift?-1:1;
   switch(e.Key==Key.System?e.SystemKey:e.Key){
     case Key.F5:TraceStep("continue",dir);break;
     case Key.F8:TraceStep("frame",dir);break;
     case Key.F9:TogglePoint();break;
     case Key.F10:TraceStep("step",dir);break;
     case Key.F11:TraceStep("event",dir);break;
     default:return false;
   }
   return e.Handled=true;
 }
 void ChangePoints(){
   if(archivePane==null)Points.Save();
   Points.Evaluate(recording);
   EachDebug(p=>p.PointsChanged());
 }
 void TogglePoint(string mode="断点"){
   if(instruction==null)return;
   var point=TraceProbe.For(instruction,mode);
   var stored=Points.Points.FirstOrDefault(p=>p.SamePoint(point));
   if(stored!=null)Points.Points.Remove(stored);else Points.Points.Add(point);
   debugNotice=(stored==null?"已添加":"已移除")+mode+" · "+point.Summary;
   ChangePoints();
 }
 void ReportPosition(Item row){
   if(row.RelatedHit is {} hit)ReportPosition(hit.Frame,hit.Index,true);
   else ReportPosition(row.Frame,row.Index,false);
 }
 void ReportPosition(int frame,int index,bool hit){
   if(linkReports)return;
   if(hit)SelectWorkspaceHit(index);
   if(recording==null||index<0){Seek(frame);if(!hit)LocateMarker(frame,index);return;}
   var row=hit?recording.ByHit.GetValueOrDefault(index):recording.FromLog(index);
   GoTrace(row,row==null?"未采集 · 本条"+(hit?"命中":"日志")+"无对应的节点记录":"已定位"+(hit?"命中":"日志")+" #"+(index+1)+(hit&&row.Frame!=frame?$"   ·   命中 F{frame}，当前记录 F{row.Frame}":""),frame);
   if(!hit)LocateMarker(frame,index);
 }
 void LocateMarker(int frame,int index){
   var origin=result?["events"].At(index).At(5);
   if(origin is not Obj||origin["instance"].I()<=0||workspace==null||current!=frame)return;
   int key=origin["instance"].I();string id="t"+key;
   bool any=false,found=false;
   foreach(var area in workspace.Leaves()){
    if(area.Frozen!=null||area.Live?.Content is not BattlefieldPane field||field.map.Frame!=frame||field.map.Scene==null)continue;
    any=true;
    var target=field.map.Scene.Track(id,frame);
    if(target!=null&&target.Kind=="enemy"){field.map.Select(id);found=true;}
    else field.map.Select(null);
   }
   if(any){
    selectionNotice.Text=$"F{frame}　实例 #{key}　"+(found?"已定位":"本帧无该实例");
    selectionNotice.ToolTip=selectionNotice.Text;selectionNotice.Foreground=B(found?Blue:Gold);
   }
 }
 void LinkDebugTable(DataGrid table){
   var item=new MenuItem{Header="在逐帧调试中定位"};
   item.Click+=(_,_)=>{
     if(table.SelectedItem is Item a)ReportPosition(a);
     if(table.SelectedItem is Hit h)ReportPosition(h.Frame,h.Index,true);
     OpenDebug();
   };
   table.ContextMenu=new ContextMenu{Items={item}};
   table.ContextMenuOpening+=(_,_)=>item.IsEnabled=table.SelectedItem!=null;
 }
 void ShowRecordedLog(int index,bool damage){
   if(recording==null||index<0)return;
   if(archivePane!=null){
     string text=damage?recording.HitAt(index)?.Details:recording.LogAt(index)?.Details;
     if(text!=null)Info(damage?"逐击分析":"战斗日志",text);
     return;
   }
   linkReports=true;
   try{
     var table=damage?hits:log;
     object entry=damage?recording.HitAt(index):recording.LogAt(index);
     if(entry==null)return;
     changing=true;find.Clear();actorFilter.SelectedIndex=eventFilter.SelectedIndex=0;
     tabs.SelectedIndex=damage?1:2;changing=false;Filter();
     table.SelectedItem=entry;if(table.IsVisible)table.ScrollIntoView(entry);
     if(!table.IsVisible)Info(damage?"逐击分析":"战斗日志",damage?((Hit)entry).Details:((Item)entry).Details);
   }finally{changing=false;linkReports=false;}
 }
}
