namespace Rotation;

sealed partial class BlueprintPane {
 internal void McpLocate(BlueprintNode node,string port){
  if(EditingChildOrDragging)throw new McpException("view_busy","请先结束当前拖动或子图编辑");
  SetTimeline(false);UpdateLayout();
  if(ZoomFactor<.75)SetZoom(.85);
  SelectNode(node.Id);
  if(!string.IsNullOrEmpty(port)&&portDots.TryGetValue(PortKey(node.Id,port),out var dot)){
   dot.BorderBrush=B(Gold);dot.BorderThickness=new Thickness(2.5);
  }
  Tell($"定位到 {node.Name}"+(string.IsNullOrEmpty(port)?"":"   ·   "+port),Gold);
 }
 internal void McpSeek(int frame){
  if(EditingChildOrDragging)throw new McpException("view_busy","请先结束当前拖动或子图编辑");
  SetTimeline(true);playhead=frame;RenderTimeline();TimelineProps();
  timelineScroll.ScrollToHorizontalOffset(Math.Max(0,FrameX(playhead)-130));
 }
 internal Obj McpCanvas(){
  if(!viewport.IsVisible||viewport.ActualWidth<8||viewport.ActualHeight<8)throw new McpException("canvas_hidden","请先在桌面显示该蓝图的节点画布");
  double scale=Math.Min(1,Math.Min(1280/viewport.ActualWidth,900/viewport.ActualHeight));
  int width=(int)(viewport.ActualWidth*scale),height=(int)(viewport.ActualHeight*scale);
  var bmp=new RenderTargetBitmap(width,height,96*scale,96*scale,PixelFormats.Pbgra32);
  bmp.Render(viewport);
  if(!CheckImage.HasContent(bmp,2))throw new McpException("canvas_hidden","画布暂无可见内容，请展开节点画布后重试");
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
  using var stream=new MemoryStream();encoder.Save(stream);
  if(stream.Length>1_500_000)throw new McpException("budget_exceeded","画布 PNG 超过 1.5 MB，请缩小视图");
  return new Obj{["width"]=width,["height"]=height,["mimeType"]="image/png",["pngBase64"]=Convert.ToBase64String(stream.ToArray())};
 }
}

partial class MainWin {
 string mcpViewId,mcpCaptureId,mcpCaptureDocumentId;
 BlueprintPane mcpCapturePane;
 McpJob mcpTraceJob;
 Window mcpTraceWindow;
 BlueprintPane mcpTracePane;
 string TraceDocumentId=>mcpTraceJob==null?null:"trace:"+mcpTraceJob.Id;
 void ToggleMcpView(){
  if(mcpViewId==null&&Mcp.Running&&mcpDebugId!=null)mcpViewId=McpId();
  else EndMcpView();
  Mcp.Notify();
 }
 void EndMcpView(){
  mcpViewId=null;mcpCaptureId=null;mcpCapturePane=null;mcpCaptureDocumentId=null;
  mcpTraceWindow?.Close();
 }
 void AllowMcpCapture(BlueprintPane pane){
  if(mcpViewId==null)return;
  var doc=pane==null?null:McpDocuments().FirstOrDefault(d=>d.Panes.Contains(pane));
  mcpCaptureDocumentId=doc?.DocumentId;
  mcpCapturePane=doc==null?null:pane;mcpCaptureId=doc==null?null:McpId();Mcp.Notify();
 }
 void ChooseMcpCapture(){
  var list=McpDocuments();var win=Dialog(mcpWindow,"授权一次蓝图画布截图",680,430);
  var body=Col(Para("下一次截图只包含所选视图中的节点画布，可能包含自定义文字。请确认这些内容可以发送给客户端及其模型。",Gold));
  foreach(var doc in list)foreach(var pane in doc.Panes){
   var selected=pane;
   body.Children.Add(Btn($"允许一次 · {doc.Session.Doc.Name} · 第 {doc.Panes.IndexOf(pane)+1} 个视图",()=>{
    AllowMcpCapture(selected);win.Close();
   }));
  }
  body.Children.Add(Btn("取消",win.Close));win.Content=Block(Scroll(body),Bar,12);win.ShowDialog();
 }
 void RequireView(Obj args){
  RequireMcpDebug(args);
  if(mcpViewId==null||McpText(args,"viewId")!=mcpViewId)throw new McpException("permission_denied","请在桌面单独允许定位和移动播放头");
 }
 Obj McpCapture(Obj args){
  RequireView(args);
  var doc=McpResolveDocument(args);
  if(mcpCaptureId==null||mcpCaptureId!=McpText(args,"captureId")||doc.DocumentId!=mcpCaptureDocumentId||!doc.Panes.Contains(mcpCapturePane))
   throw new McpException("permission_denied","仅允许对桌面指定的蓝图视图截图一次");
  var pane=mcpCapturePane;AllowMcpCapture(null);
  var picture=pane.McpCanvas();picture["documentId"]=doc.DocumentId;picture["revision"]=doc.Session.Revision;
  return picture;
 }
 static void MountMcpQuill(McpJob job,J p){
  string file=Path.Combine(Root,"examples","03H","quill-modifier.json");
  if(!File.Exists(file))throw new McpException("unsupported_capability","缺少 03H 冰翎修改器源图");
  var package=JsonSerializer.Deserialize<GearPackage>(File.ReadAllText(file),GearDefinition.Options);
  package.Compile();
  var original=p["team"][0]["pieces"][0]["modifiers"][0];
  if(package.Gear.Id!=original["id"].Str()||package.Gear.Revision!=original["revision"].I())
   throw new McpException("asset_mismatch","冰翎源图和排轴所选修改器的版本不一致");
  var mounted=GearDefinition.Instance(package.Snapshot);mounted["mount"]=original["mount"].Str();
  p["team"][0]["pieces"][0]["modifiers"][0]=mounted;
  job.TraceGraph=package.Graph;job.TraceMount=mounted["mount"].Str();
 }
 static Obj McpHitSource(McpJob job,J contribution){
  if(job?.TraceGraph is not {} graph||contribution["mount"].Str()!=job.TraceMount)return null;
  string key=contribution["key"].Str(),slot=contribution["slot"].Str();
  var targets=graph.Nodes.Where(n=>n.Type=="createBuff"&&n.Key==key).ToArray();
  if(targets.Length!=1)return null;
  var links=graph.Links.Where(l=>l.To.Node==targets[0].Id&&l.To.Port==slot).ToArray();
  if(links.Length!=1)return null;
  var edge=links[0];
  var src=graph.Nodes.SingleOrDefault(n=>n.Id==edge.From.Node);
  if(src?.Offer==null||src.Offer.Native!=contribution["nativeSource"].Str()||src.Offer.Port!=contribution["port"].Str())return null;
  return new Obj{["documentId"]="trace:"+job.Id,["nodeId"]=src.Id,["nodeName"]=src.Name,["portId"]=edge.From.Port,["linkId"]=edge.Id,
   ["targetNodeId"]=edge.To.Node,["targetPortId"]=edge.To.Port,["rulePort"]=src.Offer.Port,["assetId"]=graph.Gear.Id,["assetRevision"]=graph.Gear.Revision};
 }
 Obj McpTraceHit(Obj args){
  var job=McpRunFrom(args);var data=job?.Data??result;
  int index=McpEditCommands.Int(args,"index",0,int.MaxValue);
  if(data?["hits"].At(index) is not Arr hit)throw new McpException("unknown_hit","没有此逐击索引，请用 list_hits 查找");
  var record=(data["ruleHits"] as Arr)?.FirstOrDefault(r=>r["index"].I(-1)==index);
  if(record==null)throw new McpException("trace_unavailable","本击没有规则追踪记录，不能推断未触发原因。请用带规则包的方案开启追踪重新试排");
  if(record["frame"].I()!=hit.At(0).I()||record["target"].I()!=hit.At(6).I()||record["actor"].I()!=hit.At(1).I())
   throw new McpException("trace_mismatch","命中记录与追踪快照不匹配");
  var details=(Obj)record.Copy();
  foreach(var contribution in details["contributions"] as Arr??new Arr())
   if(McpHitSource(job,contribution) is {} source)contribution["location"]=source;
  return new Obj{["runId"]=job?.Id,["hit"]=McpHit(hit,index,false,job?.Names),["record"]=details,
   ["ruleMode"]=data["ruleRun"]?["mode"].Copy(),["seed"]=data["ruleRun"]?["batchSeed"].Copy()};
 }
 void ShowMcpTrace(McpJob job){
  if(job.TraceGraph==null)throw new McpException("source_unavailable","任务没有匹配的冻结源图");
  if(mcpTraceJob==job&&mcpTraceWindow?.IsLoaded==true)return;
  mcpTraceWindow?.Close();
  var session=new BlueprintSession(Home,Blueprint.CopyGraph(job.TraceGraph)){Embedded=true};
  var pane=new BlueprintPane(this,session){IsHitTestVisible=false,Focusable=false};
  var win=Dialog(this,"命中追踪   /   "+session.Doc.Name,Math.Min(1400,DesktopBounds.Visible.Width),Math.Min(875,DesktopBounds.Visible.Height));
  win.ShowActivated=false;win.ShowInTaskbar=false;
  win.Content=Docked(pane,top:Block(Docked(Para("只读运行快照   ·   "+job.Source+"   ·   种子 "+job.Plan["fixedSeed"]+"   ·   不改变手工模拟"),right:Wrap(
   Btn("适应画布",pane.FitView),Btn("关闭",win.Close))),Bar,5));
  KeyboardNavigation.SetTabNavigation(pane,KeyboardNavigationMode.None);
  win.Closed+=(_,_)=>{
   if(mcpCapturePane==pane)AllowMcpCapture(null);
   mcpTraceJob=null;mcpTraceWindow=null;mcpTracePane=null;Mcp.Notify();
  };
  mcpTracePane=pane;mcpTraceJob=job;mcpTraceWindow=win;win.Show();win.UpdateLayout();
 }
 BlueprintPane McpChooseView(McpDocView doc){
  if(doc.Panes.Count==1)return doc.Panes[0];
  var pane=McpActivePane()?.Pane;
  if(pane==null||!doc.Panes.Contains(pane))throw new McpException("ambiguous_view","请先聚焦目标视图");
  return pane;
 }
 Obj McpFocus(Obj args){
  RequireView(args);
  string id=McpEditCommands.Text(args,"documentId"),node=McpText(args,"nodeId"),port=McpText(args,"portId"),ev=McpText(args,"eventId");
  if((node=="")== (ev=="")||ev!=""&&port!="")throw McpEditCommands.Bad("请选择一个节点或一个时间轴事件");
  void CheckTarget(BlueprintDoc graph){
   if(node=="")return;
   var n=graph.Nodes.FirstOrDefault(n=>n.Id==node)??throw new McpException("unknown_node","找不到目标节点");
   var ports=Blueprint.Ports(n);
   if(port!=""&&!ports.In.Concat(ports.Out).Any(p=>p.Id==port))throw new McpException("unknown_port","找不到指定端口");
  }
  if(id.StartsWith("trace:",StringComparison.Ordinal)){
   var job=RequireJob(args,"runId",true);
   if("trace:"+job.Id!=id||job.TraceGraph==null||ev!="")throw new McpException("source_unavailable","目标与运行快照不匹配");
   CheckTarget(job.TraceGraph);ShowMcpTrace(job);
  }
  var doc=McpResolveDocument(args);var pane=McpChooseView(doc);
  CheckTarget(doc.Session.Doc);
  if(node!="")pane.McpLocate(doc.Session.Doc.Nodes.First(n=>n.Id==node),port);
  else if(!pane.LocateEvent(ev))throw new McpException("unknown_event","没有此时间轴事件");
  return new Obj{["documentId"]=id,["revision"]=doc.Session.Revision,["nodeId"]=node,["portId"]=port,["eventId"]=ev,["selectedNodeIds"]=McpStrings(pane.SelectedIds)};
 }
 Obj McpPlayhead(Obj args){
  RequireView(args);
  int frame=McpEditCommands.Int(args,"frame",0,MaxPlanFrames);
  if(args.ContainsKey("documentId")){
   var doc=McpResolveDocument(args);
   if(frame>10800||doc.Panes.Contains(mcpTracePane)||doc.Session.Doc.Tracks.Count==0)throw new McpException("frame_out_of_range","该蓝图没有可定位的时间轴或目标帧超出了时间轴范围");
   McpChooseView(doc).McpSeek(frame);
   return new Obj{["documentId"]=doc.DocumentId,["frame"]=frame};
  }
  if(result==null||frame>chart.Total)throw new McpException("frame_out_of_range","目标帧超出桌面结果范围");
  Seek(frame);return new Obj{["frame"]=current};
 }
}
