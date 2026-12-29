namespace Rotation;

internal sealed class McpDocView {
 internal string DocumentId;
 internal BlueprintSession Session;
 internal readonly List<BlueprintPane> Panes=new();
}

// Live read-only views. Editing commands use a separately granted draft.
partial class MainWin {
 static readonly HashSet<string> McpPrivateKeys=new(StringComparer.OrdinalIgnoreCase){
  "uid","account","accounts","cookie","cookies","token","tokens","ltoken","ltuid","ltmid","ltuid_v2","ltmid_v2","stoken",
  "login_ticket","loginticket","ds","authkey","authkey_ver","game_token","mid","aid","session","authorization","password",
  "access_token","refresh_token","account_id","game_uid","gameuid","playerUid","device_id","path","filePath","folder","directory","roster",
  "account_id_v2","account_mid_v2","cookie_token","cookie_token_v2","ltoken_v2","stuid","stmid","stoken_v2","login_token",
  "ticket","credential","credentials","email","phone","privatePath","userDirectory","homePath","profiles","accountName","clientSecret"
 };
 static readonly HashSet<string> McpSensitiveNames=new(McpPrivateKeys.Select(key=>key.Replace("_","")),StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> McpPlanFields=new(StringComparer.Ordinal){
  "version","title","duration","iterations","fixedSeed","delay","cycles","ignore","hitlag","particles","hurt","hurtEvery","hurtPoise",
  "hurtElement","hurtEnemy","pullWeight","enemy","res","overrides","targets","radius","distance","freeze","script","custom","team","steps",
  "blueprints","interactive","simulateDisplacement","monster","enemyBlueprint","enemyBehavior","dummyAuras","petrifyImmune","polestarFrames","polestarPulseFrames","rules","elementRules"
 };
 static Arr McpArr(IEnumerable<J> items){var a=new Arr();foreach(var item in items)a.Add(item);return a;}
 static Obj McpObj(params (string Key,J Value)[] pairs){var o=new Obj();foreach(var (key,value) in pairs)if(value!=null)o[key]=value;return o;}
 static int McpReadInt(Obj args,string key,int fallback=0){
  var node=args?[key];if(node==null)return fallback;
  double value=node.D(double.NaN);if(node.GetValueKind()!=JsonValueKind.Number||!double.IsFinite(value)||value!=Math.Truncate(value)||value<int.MinValue||value>int.MaxValue)throw new McpException("invalid_argument",key+" 必须是 32 位整数");
  return (int)value;
 }
 static int McpBounded(Obj args,string key,int fallback,int min,int max)=>Math.Clamp(McpReadInt(args,key,fallback),min,max);
 static string McpText(Obj args,string key,string fallback="")=>args?[key]==null?fallback:args[key].Str();
 static bool McpFlag(Obj args,string key,bool fallback=false){
  var node=args?[key];if(node==null)return fallback;
  if(node.GetValueKind() is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False)return node.Yes();
  throw new McpException("invalid_argument",key+" 必须是布尔值");
 }
 static bool? McpOptionalFlag(Obj args,string key){
  if(args?[key]==null)return null;return McpFlag(args,key);
 }
 static J McpNextOffset(int offset,int returned,int total)=>offset+returned<total?JsonValue.Create(offset+returned):null;
 static Obj McpOptional(string key,J value)=>value==null?null:new Obj{{key,value}};

 List<Area> McpVisibleLeaves()=>maximized!=null?[maximized]:(workspace?.Leaves().ToList()??new List<Area>());
 List<McpDocView> McpDocuments(){
  var list=new List<McpDocView>();var map=new Dictionary<string,McpDocView>();
  foreach(var area in McpVisibleLeaves()){
   if(area.Live?.Content is not BlueprintPane pane)continue;
   var session=pane.Session;string baseId="bp:"+session.Doc.Id,id=baseId;int suffix=1;
   while(map.TryGetValue(id,out var existing)&&!ReferenceEquals(existing.Session,session))id=baseId+"~"+(++suffix);
   if(!map.TryGetValue(id,out var view)){view=new McpDocView{DocumentId=id,Session=session};map[id]=view;list.Add(view);}
   view.Panes.Add(pane);
  }
  if(GrantedDraft is {} draft)list.Add(new(){DocumentId=draft.DocumentId,Session=draft.Session,Panes={draft.Pane}});
  if(mcpTracePane!=null)list.Add(new(){DocumentId=TraceDocumentId,Session=mcpTracePane.Session,Panes={mcpTracePane}});
  return list;
 }
 (McpDocView Doc,BlueprintPane Pane)? McpActivePane(){
  var docs=McpDocuments();var panes=docs.SelectMany(d=>d.Panes.Select(p=>(d,p))).ToList();if(panes.Count==0)return null;
  var hit=panes.FirstOrDefault(x=>x.p.IsMouseOver);if(hit.p==null)hit=panes.FirstOrDefault(x=>x.p.IsKeyboardFocusWithin);
  if(hit.p==null&&panes.Count==1)hit=panes[0];
  return hit.p==null?null:(hit.d,hit.p);
 }
 internal List<string> McpDocumentSummaries(){
  var lines=new List<string>();
  foreach(var doc in McpDocuments()){
   var s=doc.Session;int errors=s.Issues.Count(i=>i.Level==IssueLevel.Error),warnings=s.Issues.Count-errors;
   string selection;try{selection="选择 "+McpSelection(doc).Count+" 个";}catch{selection="选择因多视图而不明确";}
   lines.Add($"{s.Doc.Name} · {s.Doc.Kind} · {s.Doc.Nodes.Count} 节点 / {s.Doc.Links.Count} 连线 · 修订 {s.Revision}{(s.Dirty?" · 未保存":"")} · {selection} · 错误 {errors} / 警告 {warnings} · {doc.DocumentId}");
  }
  return lines;
 }
 Obj McpDocSummary(McpDocView doc){
  var s=doc.Session;int errors=s.Issues.Count(i=>i.Level==IssueLevel.Error),warnings=s.Issues.Count-errors;
  var views=new Arr();
  foreach(var pane in doc.Panes)views.Add(new Obj{["mode"]=pane.SplitVisible?"graph+timeline":pane.ShowTimeline?"timeline":"graph",["selectedCount"]=pane.SelectedIds.Count});
  return new Obj{
   ["documentId"]=doc.DocumentId,["id"]=s.Doc.Id,["name"]=s.Doc.Name,["kind"]=s.Doc.Kind,["formatVersion"]=s.Doc.Version,
   ["revision"]=s.Revision,["dirty"]=s.Dirty,["editable"]=GrantedDraft?.Session==s,["nodeCount"]=s.Doc.Nodes.Count,["linkCount"]=s.Doc.Links.Count,
   ["groupCount"]=s.Doc.Groups.Count,["timelineTracks"]=s.Doc.Tracks.Count,["timelineEvents"]=s.Doc.Tracks.Sum(t=>t.Events?.Count??0),
   ["errors"]=errors,["warnings"]=warnings,["canUndo"]=s.CanUndo,["canRedo"]=s.CanRedo,["hasCompilation"]=s.Compilation!=null,["views"]=views
  };
 }
 Obj McpAmbiguousDocDetails(IEnumerable<McpDocView> docs)=>new Obj{["documents"]=McpArr(docs.Select(d=>new Obj{["documentId"]=d.DocumentId,["name"]=d.Session.Doc.Name,["kind"]=d.Session.Doc.Kind}))};
 McpDocView McpResolveDocument(Obj args){
  string requested=McpText(args,"documentId");var docs=McpDocuments();McpDocView doc=null;
  if(requested!=""){
   doc=docs.FirstOrDefault(d=>d.DocumentId==requested);
   if(doc==null)throw new McpException("document_not_found","当前没有可读的文档："+requested,McpAmbiguousDocDetails(docs));
  }else{
   doc=McpActivePane()?.Doc;
   if(doc==null){
    if(docs.Count==1)doc=docs[0];
    else if(docs.Count==0)throw new McpException("no_document","当前可见工作区没有蓝图编辑器或技能时间轴文档。先打开蓝图区域，或调用 get_context/list_documents 查看可用内容。",new Obj{["documents"]=new Arr()});
    else throw new McpException("ambiguous_document","当前有多个蓝图文档，且没有悬停/聚焦的视图。请指定 documentId。",McpAmbiguousDocDetails(docs));
   }
  }
  return doc;
 }
 IReadOnlyList<string> McpSelection(McpDocView doc){
  var active=McpActivePane();
  if(active!=null&&doc.Panes.Contains(active.Value.Pane))return active.Value.Pane.SelectedIds;
  if(doc.Panes.Count==1)return doc.Panes[0].SelectedIds;
  var sets=doc.Panes.Select(p=>p.SelectedIds.OrderBy(id=>id,StringComparer.Ordinal).ToArray()).ToList();
  if(sets.All(s=>s.SequenceEqual(sets[0])))return sets[0];
  throw new McpException("ambiguous_selection","该文档有多个视图，且没有悬停/聚焦的视图来确定选择集。请先在桌面端指向或聚焦其中一个视图。",
   new Obj{["views"]=McpArr(doc.Panes.Select(p=>new Obj{["selectedCount"]=p.SelectedIds.Count,["mode"]=p.ShowTimeline?"timeline":"graph"}))});
 }
 IReadOnlyList<string> McpSelectionOrEmpty(McpDocView doc){try{return McpSelection(doc);}catch{return Array.Empty<string>();}}

 Obj McpResultSummary(McpJob run=null){
  var result=run?.Data??this.result;var names=run?.Names??chart.Names;
  var o=new Obj{["available"]=result!=null,["busy"]=run==null&&busy,["planChangedSinceRun"]=run==null&&dirty,["currentFrame"]=run==null?current:0,["runId"]=run?.Id};
  if(result==null)return o;
  o["title"]=run?.Plan?["title"]?.Str()??actual?["title"]?.Str()??plan?["title"]?.Str()??"";
  o["seconds"]=result?["seconds"]?.D()??0;o["iterations"]=result?["iterations"]?.I()??0;
  o["dps"]=result?["dps"]?.D()??0;o["total"]=result?["total"]?.D()??0;
  o["frameCount"]=result?["frames"]?.AsArray().Count??0;o["totalFrames"]=run==null?chart.Total:result["frames"].AsArray().Count-1;o["hitCount"]=result?["hits"]?.AsArray().Count??0;o["eventCount"]=result?["events"]?.AsArray().Count??0;
  o["warnings"]=result?["warnings"]?.Copy()??new Arr();
  var teams=result?["teams"] as Arr??new Arr();double dps=result?["dps"]?.D()??0;var list=new Arr();
  for(int i=0;i<names.Length;i++){
   double value=teams.At(i)?.D()??0;
   list.Add(new Obj{["slot"]=i,["name"]=names[i],["averageDps"]=value,["sharePercent"]=dps>0?value/dps*100:0});
  }
  o["team"]=list;
  return o;
 }

 Obj McpContext(Obj args,string instanceId=null){
  var docs=McpDocuments();var active=McpActivePane();var areaList=new Arr();
  var all=workspace?.Leaves().ToList()??new List<Area>();var visible=McpVisibleLeaves();
  for(int i=0;i<all.Count;i++){
   var a=all[i];var area=new Obj{["index"]=i,["kind"]=a.Kind,["visible"]=visible.Contains(a),["focused"]=a.Panel?.IsKeyboardFocusWithin==true};
   if(a.Live?.Content is BlueprintPane pane){
    var d=docs.FirstOrDefault(x=>x.Panes.Contains(pane));if(d!=null)area["documentId"]=d.DocumentId;
    area["viewMode"]=pane.SplitVisible?"graph+timeline":pane.ShowTimeline?"timeline":"graph";
   }
   areaList.Add(area);
  }
  var docList=McpArr(docs.Select(d=>McpDocSummary(d)));
  var ctx=new Obj{
   ["instanceId"]=instanceId??Mcp.InstanceId,["app"]=new Obj{["name"]="原神排轴",["bridgeProtocol"]=1},
   ["mode"]=McpMode,["milestone"]=McpStage,["workbench"]=WorkContext(args),
   ["permissions"]=new Arr("read_context","read_documents","read_graph","read_timeline","read_node_types","read_validation","read_plan","read_result","read_frame","read_hits"),
   ["notSupported"]=new Arr("file_system","shell","account_credentials"),
   ["plan"]=new Obj{["title"]=plan?["title"]?.Str()??"",["durationSeconds"]=plan?["duration"]?.D()??0,["iterations"]=plan?["iterations"]?.I()??0,["cycles"]=plan?["cycles"]?.I()??0,["dirty"]=dirty,["busy"]=busy},
   ["result"]=McpResultSummary(),
   ["workspace"]=new Obj{["maximized"]=maximized!=null,["areas"]=areaList},
   ["documents"]=docList,
   ["activeDocumentId"]=active?.Doc.DocumentId,
   ["selectedNodeIds"]=new Arr((active?.Pane.SelectedIds??Array.Empty<string>()).Select(id=>(J)id).ToArray())
  };
  if(WorkOtherClient(args))return ctx;
  if(ctx["workbench"]["sessionId"]!=null){
   ctx["permissions"].AsArray().Add("preview_workbench");
   ctx["permissions"].AsArray().Add("run_workbench");
   if(workGrant.Mode!="experiment")ctx["permissions"].AsArray().Add("apply_workbench");
   if(workGrant.Mode=="full"){
    ctx["permissions"].AsArray().Add("preview_workbench_mod");
    ctx["permissions"].AsArray().Add("apply_workbench_mod");
    ctx["permissions"].AsArray().Add("workbench_file");
    ctx["permissions"].AsArray().Add("apply_workbench_preferences");
   }
  }
  if(mcpDebugId!=null){
   ctx["permissions"].AsArray().Add("run_simulation");
   ctx["debugId"]=mcpDebugId;
   ctx["budget"]=new Obj{["concurrent"]=1,["maxSeconds"]=60,["maxFrames"]=3600,["maxIterations"]=4,["maxTargets"]=5,["maxCycles"]=12,["timeoutSeconds"]=45,["retainedJobs"]=4};
   ctx["jobs"]=McpArr(mcpJobs.Values.OrderBy(item=>item.Sequence).Select(McpJobSummary));
   if(mcpOptimizeId!=null){
    ctx["permissions"].AsArray().Add("start_optimization");ctx["optimizationId"]=mcpOptimizeId;
    ctx["optimizationBudget"]=new Obj{["maxCandidates"]=16,["maxSamples"]=2,["maxVerify"]=4,["maxSlots"]=2};
   }
   if(mcpExport!=null){
    ctx["permissions"].AsArray().Add("export_package");ctx["exportId"]=mcpExport.Id;ctx["exportRunId"]=mcpExport.Source.Id;
   }
  }
  if(mcpViewId!=null){
   ctx["permissions"].AsArray().Add("focus_item");ctx["permissions"].AsArray().Add("set_playhead");
   ctx["viewId"]=mcpViewId;
   var target=docs.FirstOrDefault(d=>d.DocumentId==mcpCaptureDocumentId&&d.Panes.Contains(mcpCapturePane));
   if(mcpCaptureId!=null&&target!=null){
    ctx["permissions"].AsArray().Add("capture_canvas");ctx["captureId"]=mcpCaptureId;ctx["captureDocumentId"]=target.DocumentId;
   }
  }
  if(GrantedDraft is {} draft){
   ctx["permissions"].AsArray().Add("edit_draft");
   ctx["sessionId"]=draft.Grant;
   ctx["draft"]=new Obj{["documentId"]=draft.DocumentId,["revision"]=draft.Session.Revision,["approvalRequired"]=!draft.Continuous,
    ["changeId"]=draft.Pending?.Id,["approved"]=draft.Pending?.Approved??false,["actorSlot"]=draft.Slot,
    ["commandVersion"]=1,["editCommands"]=McpStrings(McpEditCommands.Supported),["fields"]=McpStrings(McpEditCommands.Fields),["trackKinds"]=McpStrings(McpEditCommands.TrackKinds)};
  }
  return ctx;
 }

 Obj McpListDocuments(Obj args)=>new Obj{["documents"]=McpArr(McpDocuments().Select(d=>McpDocSummary(d)))};

 Obj McpPort(PortDef port){
  var o=new Obj{["id"]=port.Id,["label"]=port.Label,["type"]=port.Type.ToString(),["required"]=port.Required};
  if(!string.IsNullOrEmpty(port.MenuId))o["menuId"]=port.MenuId;return o;
 }
 Obj McpPorts(BlueprintNode node){
  var (ins,outs)=Blueprint.Ports(node);
  return new Obj{["inputs"]=McpArr(ins.Select(McpPort)),["outputs"]=McpArr(outs.Select(McpPort))};
 }
 Obj McpLinkSummary(Arr links,HashSet<string> allowed){
  var arr=new Arr();
  foreach(var link in links){
   string from=link.At(0)?.Str()??"";if(!allowed.Contains(from))continue;arr.Add(link.DeepClone());
  }
  return new Obj{["links"]=arr};
 }

 Obj McpReadGraph(Obj args){
  var doc=McpResolveDocument(args);var session=doc.Session;var full=J.Parse(Blueprint.Serialize(session.Doc)).AsObject();
  var docNodes=session.Doc.Nodes.ToDictionary(n=>n.Id);var jsNodes=full["nodes"]?.AsArray()??new Arr();var jsLinks=full["links"]?.AsArray()??new Arr();
  var nodeObjects=jsNodes.OfType<Obj>().ToList();
  var seedIds=new List<string>();bool restricted=false;
  if(args?["nodeIds"] is Arr requested){
   restricted=true;
   foreach(var value in requested){
    string id=value?.Str()??"";if(!docNodes.ContainsKey(id))throw new McpException("unknown_node","文档中没有节点："+id);
    if(!seedIds.Contains(id))seedIds.Add(id);
   }
  }else if(McpFlag(args,"selectionOnly")){
   restricted=true;seedIds.AddRange(McpSelection(doc));
   if(seedIds.Count==0)throw new McpException("no_selection","当前文档的选择集为空；请先在桌面画布选中节点，或省略 selectionOnly。");
  }
  string direction=McpText(args,"direction","none").ToLowerInvariant();
  if(direction is not ("none" or "upstream" or "downstream" or "both"))throw new McpException("invalid_argument","direction 只能是 none / upstream / downstream / both");
  var allowed=new HashSet<string>();
  if(!restricted){allowed.UnionWith(docNodes.Keys);}
  else{
   int depth=direction=="none"?0:McpBounded(args,"depth",1,1,8);var frontier=new HashSet<string>(seedIds);allowed.UnionWith(frontier);
   for(int step=0;step<depth;step++){
    var next=new HashSet<string>();
    foreach(var link in jsLinks){
     string from=link["from"]?["node"]?.Str()??"",to=link["to"]?["node"]?.Str()??"";
     if((direction is "upstream" or "both")&&frontier.Contains(to)&&!allowed.Contains(from))next.Add(from);
     if((direction is "downstream" or "both")&&frontier.Contains(from)&&!allowed.Contains(to))next.Add(to);
    }
    if(next.Count==0)break;allowed.UnionWith(next);frontier=next;
   }
  }
  var ordered=session.Doc.Nodes.Where(n=>allowed.Contains(n.Id)).ToList();
  int total=ordered.Count,offset=Math.Max(0,McpReadInt(args,"offset",0)),limit=McpBounded(args,"limit",60,1,200),includePorts=McpFlag(args,"includePorts",true)?1:0;
  var page=ordered.Skip(offset).Take(limit).ToList();var pageIds=page.Select(n=>n.Id).ToHashSet();
  var selectedSet=McpSelectionOrEmpty(doc).ToHashSet();var outNodes=new Arr();
  var byJson=nodeObjects.GroupBy(o=>o["id"]?.Str()??"").ToDictionary(g=>g.Key,g=>g.First());
  foreach(var node in page){
   Obj copy=byJson.TryGetValue(node.Id,out var original)?(Obj)original.DeepClone():new Obj{["id"]=node.Id,["type"]=node.Type};
   copy["title"]=Blueprint.Title(node.Type);copy["selected"]=selectedSet.Contains(node.Id);
   if(includePorts==1){try{copy["ports"]=McpPorts(node);}catch(Exception ex){copy["portsError"]=ex.Message;}}
   outNodes.Add(copy);
  }
  var outLinks=new Arr();
  foreach(var link in jsLinks){
   string from=link["from"]?["node"]?.Str()??"",to=link["to"]?["node"]?.Str()??"";
   // Each edge belongs to the page of its source, even if the target is on another page.
   if(pageIds.Contains(from)&&allowed.Contains(to))outLinks.Add(link.DeepClone());
  }
  return new Obj{
   ["documentId"]=doc.DocumentId,["id"]=session.Doc.Id,["name"]=session.Doc.Name,["kind"]=session.Doc.Kind,["revision"]=session.Revision,["dirty"]=session.Dirty,
   ["selectionOnly"]=restricted&&args?["nodeIds"]==null,["direction"]=direction,["totalNodes"]=total,["totalLinks"]=jsLinks.Count,
   ["offset"]=offset,["limit"]=limit,["nextOffset"]=McpNextOffset(offset,page.Count,total),
   ["selectedNodeIds"]=McpArr(selectedSet.Select(id=>(J)id)),["nodes"]=outNodes,["links"]=outLinks
  };
 }

 Obj McpReadTimeline(Obj args){
  var doc=McpResolveDocument(args);var full=J.Parse(Blueprint.Serialize(doc.Session.Doc)).AsObject();var tracks=full["tracks"]?.AsArray()??new Arr();
  string trackId=McpText(args,"trackId");int from=McpReadInt(args,"fromFrame",0),to=McpReadInt(args,"toFrame",int.MaxValue);
  if(from>to)throw new McpException("invalid_argument","fromFrame 不能大于 toFrame");
  int offset=Math.Max(0,McpReadInt(args,"offset",0)),limit=McpBounded(args,"limit",100,1,500);
  var headers=new Arr();var events=new List<Obj>();
  foreach(var track in tracks.OfType<Obj>()){
   string id=track["id"]?.Str()??"";if(trackId!=""&&id!=trackId)continue;
   var list=track["events"]?.AsArray()??new Arr();headers.Add(new Obj{["id"]=id,["name"]=track["name"]?.Str()??"",["kind"]=track["kind"]?.Str()??"",["locked"]=track["locked"]?.Yes()??false,["hidden"]=track["hidden"]?.Yes()??false,["disabled"]=track["disabled"]?.Yes()??false,["eventCount"]=list.Count});
   foreach(var ev in list.OfType<Obj>()){
    int frame=ev["frame"]?.I()??0;if(frame<from||frame>to)continue;
    var copy=(Obj)ev.DeepClone();copy["trackId"]=id;copy["trackName"]=track["name"]?.Str()??"";copy["trackKind"]=track["kind"]?.Str()??"";events.Add(copy);
   }
  }
  var page=events.Skip(offset).Take(limit).ToList();
  return new Obj{["documentId"]=doc.DocumentId,["name"]=doc.Session.Doc.Name,["revision"]=doc.Session.Revision,["totalEvents"]=events.Count,["offset"]=offset,["limit"]=limit,["nextOffset"]=McpNextOffset(offset,page.Count,events.Count),["tracks"]=headers,["events"]=new Arr(page.Select(x=>(J)x).ToArray())};
 }

 Obj McpValidateGraph(Obj args){
  var doc=McpResolveDocument(args);return McpValidation(doc.Session,doc.DocumentId);
 }
 Obj McpReferences(Obj args){
  var doc=McpResolveDocument(args);var session=doc.Session;
  string id=McpEditCommands.Text(args,"nodeId");
  var graph=session.Doc;
  var node=graph.Nodes.FirstOrDefault(n=>n.Id==id)??throw new McpException("unknown_node","本图不存在这个节点");
  var links=graph.Links.Where(l=>l.From.Node==id||l.To.Node==id).ToArray();
  var execution=Blueprint.Ports(node).In.Where(port=>port.Type==PortType.Exec).Select(port=>port.Id).ToArray();
  var disconnected=execution.Where(port=>!links.Any(l=>l.To.Node==id&&l.To.Port==port)).ToArray();
  var rows=(session.Compilation?.Sources()??new()).Where(p=>p.Value.Node==id||p.Value.Call==id).ToArray();
  int start=McpReadInt(args,"offset"),limit=McpBounded(args,"limit",60,1,200);
  var page=rows.Skip(start).Take(limit).ToArray();
  return new Obj{["nodeId"]=id,["documentId"]=doc.DocumentId,["revision"]=session.Revision,
   ["executionInputs"]=McpStrings(execution),["disconnectedExecutionInputs"]=McpStrings(disconnected),
   ["connectionCheck"]="static",
   ["links"]=McpArr(links.Select(l=>new Obj{["linkId"]=l.Id,["from"]=l.From.Node,["fromPort"]=l.From.Port,["to"]=l.To.Node,["toPort"]=l.To.Port})),
   ["groupId"]=node.Type=="skillGroup"?node.Key:null,
   ["relatedNodes"]=McpStrings(graph.Nodes.Where(n=>n!=node&&
    ((node.Type=="skillGroup"&&n.Type=="skillGroup"&&n.Key==node.Key)||(node.Type=="skillVar"&&n.Stack==node.Key))).Select(n=>n.Id)),
   ["sourceCount"]=rows.Length,["nextOffset"]=McpNextOffset(start,page.Length,rows.Length),
   ["sources"]=McpArr(page.Select(p=>new Obj{["irPath"]=p.Key,["nodeId"]=p.Value.Node,["portId"]=p.Value.Port,["callId"]=p.Value.Call,["groupId"]=p.Value.Group,["eventId"]=p.Value.Event}))};
 }
 static Obj McpValidation(BlueprintSession s,string documentId){
  var issues=new Arr();
  foreach(var issue in s.Issues){
   var o=new Obj{["code"]=issue.Code,["diagnosticId"]=issue.DiagnosticId,["level"]=issue.Level==IssueLevel.Error?"error":"warning",["message"]=issue.Message};
   if(issue.NodeId!=null)o["nodeId"]=issue.NodeId;if(issue.PortId!=null)o["portId"]=issue.PortId;if(issue.LinkId!=null)o["linkId"]=issue.LinkId;
   if(issue.Related is {Length:>0})o["related"]=new Arr(issue.Related.Select(x=>(J)x).ToArray());issues.Add(o);
  }
  var outputs=new Arr();if(s.Result?.Outputs!=null)foreach(var output in s.Result.Outputs)outputs.Add(new Obj{["nodeId"]=output.NodeId,["name"]=output.Name,["value"]=output.Value});
  int errors=s.Issues.Count(i=>i.Level==IssueLevel.Error);
  return new Obj{["documentId"]=documentId,["revision"]=s.Revision,["ok"]=errors==0,["errorCount"]=errors,["warningCount"]=s.Issues.Count-errors,["issues"]=issues,["outputs"]=outputs,["hasCompilation"]=s.Compilation!=null};
 }

 List<(string Type,string Title)> McpNodeTypes(){
  var seen=new HashSet<string>();var result=new List<(string,string)>();
  foreach(string type in Blueprint.Types.Concat(EnemyGraph.Parts.Keys))if(seen.Add(type)){
   string title;try{title=Blueprint.Title(type);}catch{title=type;}result.Add((type,title));
  }
  return result;
 }
 Obj McpSearchNodeTypes(Obj args){
  string query=McpText(args,"query").Trim();int offset=Math.Max(0,McpReadInt(args,"offset",0)),limit=McpBounded(args,"limit",30,1,100);
  var all=McpNodeTypes();var hits=new List<(string Type,string Title,int Score)>();
  foreach(var (type,title) in all){
   if(query==""){hits.Add((type,title,2));continue;}
   string t=title.ToLowerInvariant(),id=type.ToLowerInvariant(),q=query.ToLowerInvariant();
   int score=id==q||t==q?0:id.StartsWith(q)||t.StartsWith(q)?1:id.Contains(q)||t.Contains(q)?2:-1;
   if(score>=0)hits.Add((type,title,score));
  }
  var ordered=hits.OrderBy(h=>h.Score).ThenBy(h=>h.Title.Length).ThenBy(h=>h.Type,StringComparer.Ordinal).ToList();var page=ordered.Skip(offset).Take(limit).ToList();
  return new Obj{["query"]=query,["total"]=ordered.Count,["offset"]=offset,["limit"]=limit,["nextOffset"]=McpNextOffset(offset,page.Count,ordered.Count),["types"]=McpArr(page.Select(h=>new Obj{["type"]=h.Type,["title"]=h.Title}))};
 }
 Obj McpDescribeNodeType(Obj args){
  string type=McpText(args,"type");if(type=="")throw new McpException("invalid_argument","缺少 type");
  var entry=McpNodeTypes().FirstOrDefault(x=>x.Type==type);if(entry.Type==null)throw new McpException("unknown_node_type","没有节点类型："+type);
  var document=args["documentId"]!=null?McpResolveDocument(args):null;
  var node=(document==null||type=="formulaGroup"?null:BlueprintPane.CreateNodeFor(document.Session,type,new()))??new BlueprintNode{Type=type};Obj defaults=null;
  try{
   var probe=new BlueprintDoc{Id="mcp_probe",Name="mcp_probe",Kind="formula",Nodes=[node],Links=[],Groups=[],Tracks=[]};
   var full=J.Parse(Blueprint.Serialize(probe)).AsObject();defaults=full["nodes"]?.AsArray()[0] as Obj;
  }catch{}
  var result=new Obj{["type"]=type,["title"]=entry.Title,["requiredHost"]=BehaviorGraph.Requirement(type),["units"]=McpStrings(Blueprint.Units)};
  if(document!=null)result["canCreate"]=type!="formulaGroup"&&BlueprintPane.FindNodes(document.Session.Doc.Kind,"",false).Any(p=>p.type==type);
  if(defaults!=null)result["defaultNode"]=defaults.DeepClone();
  try{
   var (ins,outs)=Blueprint.Ports(node);var menus=new Obj();
   foreach(var port in ins.Concat(outs))if(!string.IsNullOrEmpty(port.MenuId)&&!menus.ContainsKey(port.MenuId)){
    var menu=MenuCatalog.Find(port.MenuId);if(menu!=null)menus[port.MenuId]=new Obj{["name"]=menu.Name,["options"]=McpArr(menu.Keys.Select((key,i)=>(J)new Obj{["index"]=i,["key"]=key,["label"]=menu.Labels[i]}))};
   }
   result["ports"]=new Obj{["inputs"]=McpArr(ins.Select(McpPort)),["outputs"]=McpArr(outs.Select(McpPort))};
   if(menus.Count>0)result["menus"]=menus;
  }catch(Exception ex){result["portsError"]=ex.Message;}
  return result;
 }

 static readonly Regex McpPath=new(@"(?i)(?:(?<![a-z])[a-z]:[\\/]|\\\\[^\\/\s]+[\\/]|/users/|/home/|%(?:userprofile|localappdata|appdata)%[\\/]|file:/)[^""\r\n]*",RegexOptions.CultureInvariant);
 static readonly Regex McpUid=new(@"(?i)(?:uid[\s:=：]*|(?<![a-z0-9_.]))\d{9,10}(?![a-z0-9_.])",RegexOptions.CultureInvariant);
 static readonly Regex McpSecretText=new(@"(?i)\b(?:authorization|cookie|set-cookie|(?:cookie_?|access_?|refresh_?|login_?|game_?|s|l)?token(?:_v2)?|authkey|login_ticket|password)\s*[:=：][^\r\n]*",RegexOptions.CultureInvariant);
 static string McpSafeText(string value)=>McpSecretText.Replace(McpUid.Replace(McpPath.Replace(value,"[本地路径]"),"[UID]"),"[已隐藏]");
 static bool McpPrivateName(string key)=>McpSensitiveNames.Contains(key.Replace("_","").Replace("-",""))||McpSafeText(key)!=key;
 internal static J McpStripPrivate(J node){
  if(node is Obj obj){
   foreach(string key in obj.Select(kv=>kv.Key).Where(McpPrivateName).ToList())obj.Remove(key);
   foreach(var key in obj.Select(kv=>kv.Key).ToList()){
    var value=McpStripPrivate(obj[key]);if(value!=obj[key])obj[key]=value;
   }
  }else if(node is Arr arr){
   for(int i=0;i<arr.Count;i++){
    var value=McpStripPrivate(arr[i]);if(value!=arr[i])arr[i]=value;
   }
  }else if(node?.GetValueKind()==JsonValueKind.String){
   string value=node.Str(),safe=McpSafeText(value);
   if(value!=safe)return safe;
  }
  return node;
 }
 Obj McpReadRotation(Obj args){
  var safe=SafeWorkPlan(plan);
  return new Obj{["documentId"]=WorkDocument,["revision"]=planRevision,["plan"]=safe,["currentFrame"]=current,["totalFrames"]=chart.Total,["dirty"]=dirty,["busy"]=busy};
 }
 static string McpWho(string[] names,int index)=>index>=0&&index<names.Length?names[index]:"系统";
 Obj McpHit(Arr hit,int index,bool includeDetails,string[] names=null,DecisionIndex decisions=null){
  var o=new Obj{["index"]=index,["frame"]=hit.At(0).I(),["actorIndex"]=hit.At(1).I(),["actorName"]=McpWho(names??chart.Names,hit.At(1).I()),["skill"]=hit.At(2).Str(),["element"]=hit.At(3).Str(),["reaction"]=hit.At(4).Str(),["critical"]=hit.At(5).Yes(),["target"]=hit.At(6).I(),["damage"]=hit.At(7).D()};
  if(includeDetails){
   o["details"]=hit.At(8).Str();
   if(decisions!=null&&decisions.ByHit.TryGetValue(index,out var facts)){
    o["contact"]=facts.Copy();o["explanation"]=decisions.Explain(facts);
   }
  }
  return o;
 }
 Obj McpEvent(Arr ev,int index,string[] names)=>new Obj{["index"]=index,["frame"]=ev.At(0).I(),["actorIndex"]=ev.At(1).I(),["actorName"]=McpWho(names,ev.At(1).I()),["kind"]=ev.At(2).Str(),["description"]=ev.At(3).Str(),["info"]=ev.At(4).Str()};
 Obj McpFrame(Obj args){
  var run=McpRunFrom(args);var result=run?.Data??this.result;var names=run?.Names??chart.Names;
  if(result==null)throw new McpException("no_result","当前没有模拟结果；请先在桌面端运行一次模拟。");
  int max=result["frames"].AsArray().Count-1;int frame=McpReadInt(args,"frame",run==null?current:0);
  if(frame<0||frame>max)throw new McpException("frame_out_of_range","帧超出本次结果范围 0.."+max,new Obj{["min"]=0,["max"]=max});
  bool includeEvents=McpFlag(args,"includeEvents",true),includeHits=McpFlag(args,"includeHits",true),includeDetails=McpFlag(args,"includeDetails",false);
  var frames=result["frames"].AsArray();var x=frames[frame].AsArray();var party=new Arr();
  for(int i=0;i<names.Length&&i<((x.At(7) as Arr)?.Count??0);i++){
   var u=x.At(7).AsArray()[i] as Arr;if(u==null)continue;
   double hp=u.At(0)?.D()??0,hpMax=u.At(1)?.D()??0,en=u.At(2)?.D()??0,enMax=u.At(3)?.D()??0;
   var p=new Obj{["slot"]=i,["name"]=names[i],["active"]=x.At(0)?.I()==i,["hp"]=hp,["maxHp"]=hpMax,["hpPercent"]=hpMax>0?hp/hpMax*100:null,
    ["energy"]=en,["energyMax"]=enMax,["energyPercent"]=enMax>0?en/enMax*100:null,["skillCooldownFrames"]=u.At(4)?.I()??0,["burstCooldownFrames"]=u.At(5)?.I()??0,
    ["skillCharges"]=u.At(6)?.I()??0,["bondOfLife"]=u.At(7)?.D()??0,["atk"]=u.At(8)?.D()??0,["def"]=u.At(9)?.D()??0,["em"]=u.At(10)?.D()??0,
    ["erPercent"]=u.At(11)?.D()??0,["critRatePercent"]=u.At(12)?.D()??0,["critDamagePercent"]=u.At(13)?.D()??0};
   if(u.At(15)!=null)p["resources"]=u.At(15).DeepClone();party.Add(p);
  }
  var targets=new Arr();
  foreach(var item in (x.At(8) as Arr)??new Arr()){
   if(item is not Arr t)continue;var z=new Obj{["id"]=t.At(0)?.Str()??""};
   void Put(string key,int index){if(t.Count>index&&t[index]!=null)z[key]=t[index].DeepClone();}
   Put("aura",1);Put("hp",2);Put("gauge",3);Put("phase",4);Put("phaseRemainingFrames",5);Put("immune",6);Put("stage",7);Put("bank",8);Put("role",9);Put("name",10);Put("alive",11);Put("maxHp",12);Put("x",13);Put("y",14);Put("owner",15);Put("blocked",16);Put("totalLost",17);Put("details",18);targets.Add(z);
  }
  var shields=new Arr();foreach(var item in (x.At(9) as Arr)??new Arr())if(item is Arr s)shields.Add(new Obj{["name"]=s.At(0)?.Str()??"",["hp"]=s.At(1)?.D()??0,["expiryFrame"]=s.At(2)?.I()??0,["protectedActorIndex"]=s.At(3)?.I()??-1});
  var o=new Obj{["frame"]=frame,["seconds"]=frame/60d,["totalFrames"]=run==null?chart.Total:result["frames"].AsArray().Count-1,["activeActorIndex"]=x.At(0)?.I()??0,["activeActorName"]=McpWho(names,x.At(0)?.I()??0),
   ["action"]=x.At(1)?.Str()??"",["actionElapsedFrames"]=x.At(2)?.I()??0,["stamina"]=x.At(3)?.D()??0,["swapCooldownFrames"]=x.At(4)?.I()??0,
   ["frameDamage"]=x.At(5)?.D()??0,["cumulativeDamage"]=x.At(6)?.D()??0,["party"]=party,["targets"]=targets,["shields"]=shields,
   ["stellar"]=x.At(10)?.DeepClone()??new Arr()};
  if(x.Count>11&&x[11]!=null)o["motion"]=x[11].DeepClone();
  if(includeEvents){
   var rows=result["events"].AsArray();
   o["events"]=McpArr(AtFrame(rows,frame).Select(i=>McpEvent(rows[i].AsArray(),i,names)));
  }
  if(includeHits){
   var rows=result["hits"].AsArray();var list=new Arr();DecisionIndex decisions=null;
   foreach(int i in AtFrame(rows,frame)){
    if(includeDetails)decisions??=DecisionsFor(result,names);
    list.Add(McpHit(rows[i].AsArray(),i,includeDetails,names,decisions));
   }
   o["hits"]=list;
  }
  return o;
 }
 Obj McpListHits(Obj args){
  var run=McpRunFrom(args);var result=run?.Data??this.result;var names=run?.Names??chart.Names;
  if(result==null)throw new McpException("no_result","当前没有模拟结果；请先在桌面端运行一次模拟。");
  int from=McpReadInt(args,"frameFrom",0),to=McpReadInt(args,"frameTo",run==null?chart.Total:result["frames"].AsArray().Count-1);if(from>to)throw new McpException("invalid_argument","frameFrom 不能大于 frameTo");
  int? actor=args?["actorIndex"]!=null?McpReadInt(args,"actorIndex"):null,target=args?["target"]!=null?McpReadInt(args,"target"):null;
  string skill=McpText(args,"skill"),element=McpText(args,"element"),reaction=McpText(args,"reaction");bool? critical=McpOptionalFlag(args,"critical");
  int offset=Math.Max(0,McpReadInt(args,"offset",0)),limit=McpBounded(args,"limit",50,1,200);bool details=McpFlag(args,"includeDetails",false);
  var where=args.ContainsKey("where")?HitSelection.Parse(args["where"] as Obj):null;
  var ids=result["ids"] as Arr;
  var matches=new List<(Arr Hit,int Index)>();int index=0;double sum=0;
  foreach(var row in result["hits"].AsArray()){
   int currentIndex=index++;if(row is not Arr h)continue;
   int frame=h.At(0).I(),who=h.At(1).I();
   if(frame<from||frame>to)continue;if(actor.HasValue&&who!=actor.Value)continue;if(target.HasValue&&h.At(6).I()!=target.Value)continue;
   if(critical.HasValue&&h.At(5).Yes()!=critical.Value)continue;
   if(skill!=""&&!h.At(2).Str().Contains(skill,StringComparison.OrdinalIgnoreCase))continue;
   if(element!=""&&!h.At(3).Str().Contains(element,StringComparison.OrdinalIgnoreCase))continue;
   if(reaction!=""&&!h.At(4).Str().Contains(reaction,StringComparison.OrdinalIgnoreCase))continue;
   if(where!=null&&!where.Matches(who>=0&&who<(ids?.Count??0)?ids[who].Str():"",McpWho(names,who),
     h.At(2).Str(),h.At(4).Str(),h.At(6).I(),h.At(3).Str(),h.At(5).Yes()))continue;
   matches.Add((h,currentIndex));sum+=h.At(7).D();
  }
  var page=matches.Skip(offset).Take(limit).ToList();
  var decisions=details&&page.Count>0?DecisionsFor(result,names):null;
  var response=new Obj{["total"]=matches.Count,["offset"]=offset,["limit"]=limit,["nextOffset"]=McpNextOffset(offset,page.Count,matches.Count),
   ["hits"]=McpArr(page.Select(x=>{var h=McpHit(x.Hit,x.Index,details,names,decisions);int who=h["actorIndex"].I();
    if(where!=null&&who>=0&&who<(ids?.Count??0))h["actorId"]=ids[who].Str();return h;}))};
  if(where!=null)response["sumDamage"]=sum;
  return response;
 }

 internal Obj McpDispatch(string command,Obj args,string instanceId=null){
  var grant=workGrant;
  var reply=command switch{
   "read_workbench_view"=>ReadWorkView(),"read_workbench_series"=>ReadWorkSeries(args),"arrange_workbench"=>ChangeWorkView(args),
   "read_workbench_field"=>ReadWorkField(args),
   "read_workbench_library"=>ReadWorkLibrary(args),"list_workbench_studies"=>WorkStudyCatalog(),
   "read_workbench_study"=>ReadWorkStudy(args),"start_workbench_study"=>StartWorkStudy(args),
   "read_workbench_mods"=>ReadWorkMods(args),
   "list_workbench_capabilities"=>WorkCapabilities(args),"read_workbench_preferences"=>WorkPreferenceList(args),
   "read_workbench_files"=>WorkFileGuide(args),"apply_workbench_preferences"=>ApplyWorkSettings(args),
   "run_workbench"=>StartWorkSimulation(args),"read_workbench_report"=>ReadWorkReport(args),
   "list_workbench_commands"=>WorkList(args),"inspect_workbench"=>InspectWorkbench(args),
   "apply_workbench" or "discard_workbench" or "workbench_history"=>WorkDispatch(command,args),
   "request_inventory_summary" or "read_inventory_summary"=>McpInventory(command,args,instanceId),
   "close_client"=>McpCloseClient(args),"trace_hit"=>McpTraceHit(args),"capture_canvas"=>McpCapture(args),
   "focus_item"=>McpFocus(args),"set_playhead"=>McpPlayhead(args),
   "read_rule_set"=>McpRuleSet(args),"list_field_events"=>McpRuntimeRows(args,true),"list_reactions"=>McpRuntimeRows(args,false),
   "start_optimization"=>McpOptimize(args),"export_package"=>McpExportPackage(args),
   "get_context"=>McpContext(args,instanceId),"list_documents"=>McpListDocuments(args),"read_graph"=>McpReadGraph(args),
   "read_timeline"=>McpReadTimeline(args),"validate_graph"=>McpValidateGraph(args),"search_node_types"=>McpSearchNodeTypes(args),
   "describe_node_type"=>McpDescribeNodeType(args),"read_rotation"=>McpReadRotation(args),"read_result_summary"=>McpResultSummary(McpRunFrom(args)),
   "run_simulation"=>McpSimulate(args),"get_job" or "cancel_job"=>McpJobQuery(command,args),"compare_runs"=>McpCompare(args),
   "read_frame"=>McpFrame(args),"list_hits"=>McpListHits(args),"find_references"=>McpReferences(args),
   "preview_edits" or "apply_edits" or "discard_edits" or "undo_edit" or "redo_edit"=>McpEdit(command,args),
   _=>throw new McpException("unknown_command","当前桌面端未提供此命令")
  };
  if(grant!=null&&grant==workGrant&&grant.Owner==null&&command is "run_simulation" or "start_optimization" or "focus_item" or "set_playhead" or "preview_edits" or "capture_canvas"){
   grant.Owner=McpText(args,"_client");Mcp.Notify();
  }
  return reply;
 }
}
