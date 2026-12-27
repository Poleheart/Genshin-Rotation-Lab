namespace Rotation;
sealed partial class BlueprintPane {
 BlueprintPane traceParent;
 long traceRevision;
 string traceCall="",traceGroup="";
 void TracePort(PortTag tag,string mode){
   if(tag.Input&&connected.TryGetValue(tag,out var incoming)&&incoming.Count==1)
     TraceSelection(mode,incoming[0].From.Node,incoming[0].From.Port);
   else TraceSelection(mode,tag.NodeId,tag.PortId);
 }
 internal void TraceSelection(string mode,string id=null,string port="",string block=""){
   if(id==null&&block==""&&timelineMode&&(!SplitVisible||timelineFocus))block=selEvent?.Id??"";
   if(id==null&&block=="")id=Picked;
   if(string.IsNullOrEmpty(id)&&block==""){Tell("先选中一个节点或事件块。",Gold);return;}
   var pane=this;
   while(pane.traceParent!=null){
     if(pane.s.Revision!=pane.traceRevision){Tell("组内草稿已修改，请先应用或退出草稿，再定位对应版本。",Gold);return;}
     pane=pane.traceParent;
   }
   string result=w.FromEditor(pane.s,id??"",port,block,traceCall,traceGroup,mode);
   if(result!="")Tell(result,Gold);
 }
}

partial class MainWin {
 internal bool HasRecording=>recording!=null;
 internal void DebugHit(J row){
   if(recording==null||row==null)return;
   ReportPosition(row["frame"].I(),row["index"].I(-1),true);
   OpenDebug(p=>p.Scope(3));
 }
 internal string FromEditor(BlueprintSession session,string node,string port,string block,string call,string group,string mode){
   if(recording==null)return "尚未采集。先在「逐帧调试」采集使用此图的排轴。";
   var run=recording;
   HashSet<string> assets=[];
   if(session.Rules is {} rule){
     if(!J.DeepEquals(rule.Book.Doc,run.Sources.Formula?.Doc))return "战斗规则与本次采集的版本不匹配，可从逐帧调试查看当时的源图。";
     assets.Add("rule");group=rule.Group;
   }else{
     var doc=Blueprint.CopyGraph(session.Doc);
     foreach(var t in run.Sources.Assets.Values){
       if(t.Move!=(doc.Kind=="skill")&&t.Bound?["character"]==null)continue;
       if(!t.Accept(doc,out _))continue;
       if(t.Document==null){
         t.Match(doc);
         foreach(var step in run.Rows.Where(x=>x.Asset==t.Key))run.Locate(step);
       }
       assets.Add(t.Key);
     }
     if(assets.Count==0)return "本次未运行这张图或编译结果不匹配。请检查绑定版本，或从调试记录查看原图。";
   }
   var rows=run.Rows.Where(r=>assets.Contains(r.Asset)&&(block!=""?r.EventBlock==block&&r.Kind=="timeline":
      (r.NodeId==node||r.Call==node)&&(group==""||group==r.GroupId)&&(call==""||call==r.Call)&&
      r.HasPort(port))).ToList();
   if(rows.Count==0)return run.Dropped>0||!run.Full(current)||run.Start!=0||run.End<chart.Total?"未采集到对应指令，请检查帧段、过滤条件和上限。":"未求值 · 这次样本没有执行所选节点或端口。";
   var nearest=rows.OrderBy(r=>Math.Abs(r.Frame-current)).ThenBy(r=>Math.Abs(r.Seq-(instruction?.Seq??0))).First();
   if(mode=="定位"){
     GoTrace(nearest,"对应 "+rows.Count+" 条指令");
     OpenDebug(p=>p.LocateRows(rows));return "";
   }
   var probe=new TraceProbe{Mode=mode,Asset=nearest.AssetId,AssetSlot=nearest.AssetSlot,Group=group,Call=call,Node=node,EventBlock=block,Port=port,
       Kind=block==""?"":"timeline",Caption=nearest.Desc};
   var found=Points.Points.FirstOrDefault(x=>x.SamePoint(probe));
   if(found!=null)Points.Points.Remove(found);else Points.Points.Add(probe);
   ChangePoints();
   return (found!=null?"已移除":"已添加")+mode+" · "+nearest.Desc;
 }
}
