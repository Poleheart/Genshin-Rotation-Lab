using System.Windows.Media.Imaging;

namespace Rotation;

partial class MainWin {
 static readonly string[] ChartColors=["#67D9B3","#FFB56F","#82BFF6","#CE9DFF","#F27F92","#E6D975","#7BDDE8","#B9E38B",
  "#F08BDB","#ACBFFF","#B0B98C","#FFCDC1","#8F94FC","#DE9C68","#9DDDC8","#CFA5C2"];
 byte[] WorkChart(WorkGrant g,McpJob job,Obj args,bool png){
  var a=WorkSeries(job);var fields=WorkSeriesSelection(a,args["ids"]);
  var b=args["rightRunId"]!=null?WorkSeries(WorkRun(g,McpEditCommands.Text(args,"rightRunId"))):null;
  var right=b==null?null:WorkSeriesSelection(b,args["ids"]);
  int end=Math.Min(a.End,b?.End??a.End);
  int first=McpReadInt(args,"first",0),last=McpReadInt(args,"last",end);
  WorkRequire(first>=0&&first<=last&&last<=end&&(!png||first<last),"请选择两份数据都覆盖的帧区间。图片至少需要两帧");
  WorkRequire(!png||fields.Length*(b==null?1:2)<=ChartColors.Length,"一张图片最多绘制 16 条曲线");
  var curves=new List<CurveLine>();
  void Add(CurveBook book,CurveItem item,string prefix){
   string caption=prefix+item.Caption;string color=ChartColors[curves.Count%ChartColors.Length];
   var target=new CurveItem{Id=prefix+item.Id,Caption=caption,Name=item.Name,Who=item.Who,Kind=item.Kind,
     Unit=item.Unit,Group=item.Group,Area=item.Area,Span=item.Span,Hint=item.Hint};
   curves.Add(new CurveLine(book,target,new(target.Id,caption,color),item.Expand(book),colorByReaction:b==null));
  }
  for(int i=0;i<fields.Length;i++){
   Add(a,fields[i],b==null?"":"A  ");
   if(b!=null){
    WorkRequire(fields[i].Unit==right[i].Unit,"两份报告曲线单位不同","incompatible_series");
    Add(b,right[i],"B  ");
   }
  }
  if(png)return RenderWorkChart(curves,end,first,last,job.Plan["title"].Str());
  using var output=new MemoryStream();
  using(var w=new StreamWriter(output,new UTF8Encoding(true),4096,true))CurveCsv.Write(w,curves,first,last);
  return output.ToArray();
 }
 static byte[] RenderWorkChart(List<CurveLine> curves,int end,int first,int last,string title){
  var plot=new CurvePlot();plot.Bind(curves,end,true);plot.Range(first,last);plot.PointAt(first);
  plot.Height=Math.Max(480,plot.BandCount*190+48);
  var head=new StackPanel{Margin=M(32,18)};
  head.Children.Add(T(title+"     ·     F"+first+" – F"+last+"     ·     60 帧 / 秒",White,20,true));
  var labels=new WrapPanel{Margin=M(0,10)};
  foreach(var line in curves){
   var row=new StackPanel{Orientation=Orientation.Horizontal,Width=486,Margin=M(0,4)};
   row.Children.Add(new Border{Width=16,Height=5,Background=B(line.Ink),Margin=new Thickness(0,0,10,0)});
   var key=T(line.Name+(line.Item.Unit==""?"":"  ("+line.Item.Unit+")"),White,15);
   key.MaxWidth=446;key.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(key);
   labels.Children.Add(row);
  }
  head.Children.Add(labels);
  var body=new Border{Background=B("#191D23"),Child=Col(head,plot),Width=1560};
  body.Measure(new Size(1560,double.PositiveInfinity));int height=(int)Math.Ceiling(body.DesiredSize.Height);
  body.Arrange(new Rect(0,0,1560,height));body.UpdateLayout();
  var bitmap=new RenderTargetBitmap(1560,height,96,96,PixelFormats.Pbgra32);bitmap.Render(body);
  if(!CheckImage.HasContent(bitmap))throw new McpException("plot_empty","曲线未能绘制，已取消导出。");
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
  using var stream=new MemoryStream();encoder.Save(stream);return stream.ToArray();
 }
 sealed class PackageCheckpoint(CancellationToken token):IProgress<string>{
  public void Report(string value)=>token.ThrowIfCancellationRequested();
 }
 async Task<Obj> WorkFileOperation(Obj args,CancellationToken token){
  const string command="workbench_file";
  var g=RequireWork(args,true,true);string request=McpEditCommands.Text(args,"requestId",96);
  if(g.Seen.ContainsKey(request))return WorkOnce(command,args,g,()=>throw new InvalidOperationException());
  var shelf=g.Shelf;string key=McpEditCommands.Text(args,"shelfId");
  string action=McpEditCommands.Text(args,"action");WorkRequire(FileOps.Contains(action),"未知文件操作");
  string[] optional=action switch{
   "new"=>["name"],"open" or "layoutImport"=>["fileId"],"import"=>["fileId","copy"],"layout"=>["name","all"],
   "plan" or "verification" or "report"=>["name","runId"],"frame"=>["name","runId","frame"],
   "energyReview" or "gapReview"=>["name","jobId"],"differenceReview"=>["name","runId","rightRunId"],
   "curveCsv" or "curvePng"=>["name","runId","rightRunId","ids","first","last"],"bundle"=>["name","entryIds","runId"],_=>[]};
  WorkRequire(args.All(p=>p.Key is "sessionId" or "documentId" or "instanceId" or "baseRevision" or "requestId" or "_client" or "shelfId" or "action"||optional.Contains(p.Key)),
   "此文件操作不接受所给的多余参数","unknown_field");
  var before=plan.ToJsonString();
  void Check(){
   token.ThrowIfCancellationRequested();
   WorkRequire(g==workGrant&&RequireWork(args,true,true)==g&&g.Shelf==shelf&&shelf.Id==key,"资源已更改，请重新读取本次授权","permission_denied");
   WorkRevision(args,true);
   WorkRequire(previous==before&&plan.ToJsonString()==before,"桌面方案已变化或尚未完成编辑","revision_conflict");
  }
  Check();WorkRequire(!g.Validating,"请等待上一批校验完成","busy");g.Validating=true;
  try{
   if(action is "new" or "open"){
    WorkRequire(g.Pending==null&&g.Mod==null,"请先处理当前提案","pending_change");
    WorkRequire(!mcpJobs.Values.Any(j=>j.Phase is "queued" or "running" or "cancelling"),"请等待试算结束","busy");
    CheckWorkRemove(workspace.Leaves());
    var input=action=="new"?BlankPlan(Preferences.Saved):shelf.Open(McpEditCommands.Text(args,"fileId"),"plan");
    CheckFilePlan(input);
    if(action=="new"&&args["name"]!=null)input["title"]=McpEditCommands.Text(args,"name",64);
    if(input["steps"].AsArray().Count>0)await Bridge("check",input,token:token);
    else if(action=="open"){
     var probe=input.Copy();
     ExecuteWork(probe,"rotation.insert",McpObj(("who",0),("key","attack")));
     await Bridge("check",probe,token:token);
    }
    Check();CheckWorkRemove(workspace.Leaves());
    WorkRequire(g.Pending==null&&g.Mod==null&&!mcpJobs.Values.Any(j=>j.Active),"已有新任务或提案，请先处理","busy");
    return WorkOnce(command,args,g,()=>{
     WorkAtomic(()=>UsePlanData(input));
     RenewWorkSession(g,McpText(args,"_client"));
     return McpObj(("opened",true),("documentId",WorkDocument),("revision",planRevision),("sessionEnded",true),("refreshContext",true),("mode",workGrant?.Mode),("title",plan["title"].Copy()));
    });
   }
   if(action=="layoutImport"){
    var book=ParseWorkspaceBook(shelf.Open(McpEditCommands.Text(args,"fileId"),"layout").AsObject(),out _,true);
    return WorkOnce(command,args,g,()=>{
     WorkRequire(AppendLayouts(book),"请结束当前编辑，并检查工作区总数是否超过 40","busy");
     return WorkViewState();
    });
   }
   if(action=="import"){
    var doc=shelf.Open(McpEditCommands.Text(args,"fileId"),"bundle");
    var catalog=new ModCatalog(Home,plan);var stamp=ModStamp(catalog);
    var progress=new PackageCheckpoint(token);
    var bundle=await ReleaseCodec.Open(Home,doc,db,progress);
    var batch=await ReleasePreview.Import(catalog,bundle,McpFlag(args,"copy")?ReleaseMode.Copy:ReleaseMode.Parallel,db,progress);
    WorkRequire(batch.Edits.All(e=>e.Before==null),"导入需要替换已有对象，请在桌面发布管理器中核对","approval_required");
    Check();
    var receipt=WorkOnce(command,args,g,()=>{
     using var gate=ReleaseStore.Enter();
     WorkRequire(stamp==ModStamp(new ModCatalog(Home,plan)),"导入期间模组已变化","catalog_conflict");
     token.ThrowIfCancellationRequested();
     var id=ReleaseStore.Commit(Home,batch);g.Mod=null;
     return McpObj(("batchId",id),("imported",batch.Edits.Count),("reused",batch.Reads.Count),
      ("items",McpArr(batch.Edits.Take(200).Select(e=>ModInfo(e.After)))),("verifiedExample",bundle.Proof!=null));
    });
    if(batch.Edits.Count>0)try{await RefreshPublishedObjects();}catch{receipt["notice"]="导入已写入，请刷新模组管理器。";}
    return receipt;
   }
   WorkRequire(shelf.Folder!=null,"请在「AI 连接」选择交付文件夹","folder_not_selected");
   string name=McpEditCommands.Text(args,"name",80),ext=".json";byte[] bytes;
   var job=args["runId"]!=null?WorkRun(g,McpEditCommands.Text(args,"runId")):null;
   WorkRequire(job!=null||action is "plan" or "bundle" or "layout" or "energyReview" or "gapReview","需要已完成的工作台试算 runId");
   static byte[] Json(J value)=>JsonSerializer.SerializeToUtf8Bytes(value,Pretty);
   switch(action){
    case "layout":bytes=Encoding.UTF8.GetBytes(SerializeLayoutGroup(McpFlag(args,"all")?null:currentTab));ext=".workspaces.json";break;
    case "plan":{
     var snapshot=job?.Plan??plan;
     CheckFilePlan(snapshot);bytes=Encoding.UTF8.GetBytes(PlanFileText(ReleaseCodec.StandalonePlan(snapshot)));break;
    }
    case "curveCsv":case "curvePng":
     bool png=action=="curvePng";ext=png?".png":".csv";bytes=WorkChart(g,job,args,png);break;
    case "energyReview":{
     var study=WorkStudyJob(g,McpEditCommands.Text(args,"jobId",96));
     WorkRequire(study.Study=="advice"&&study.Summary?["focus"].Str()=="energy",
      "需要本次授权下已完成的充能诊断。","job_not_found");
     WorkRequire(study.Revision==planRevision,"方案已变化，请重新做充能诊断。","revision_conflict");
     // Use all rows from the local job, never the agent's paged subset or supplied data.
     bytes=Encoding.UTF8.GetBytes(ReviewPage.Energy(new Obj{["summary"]=study.Summary.Copy(),["rows"]=study.StudyRows.Copy()}));
     ext=".html";break;
    }
    case "gapReview":{
     string task=McpEditCommands.Text(args,"jobId",96);
     if(!mcpJobs.TryGetValue(task,out var gap)||gap.Owner!=g.Owner||gap.WorkSession!=g.Id||gap.DocumentId!=WorkDocument||
       gap.Kind!="comparison"||gap.Phase!="completed"||gap.Source is not ("gap_current" or "gap_preview" or "gap_practice")||
       gap.Summary?["type"].Str()!="gap")
      throw new McpException("job_not_found","需要本次授权下已完成的空档试排任务。");
     WorkRequire(!McpJobSummary(gap)["stale"].Yes(),"试排方案或待审副本已变化，请重新试排。","revision_conflict");
     bytes=Encoding.UTF8.GetBytes(ReviewPage.Gap(gap.Summary));ext=".html";break;
    }
    case "differenceReview":{
     var other=WorkRun(g,McpEditCommands.Text(args,"rightRunId"));
     WorkRequire(job!=other,"请指定基准与当前两次不同的模拟。");
     WorkRequire((job.PublishedAt??job.Revision)==planRevision&&(other.PublishedAt??other.Revision)==planRevision,
      "对照结果来自其他修订，请在同一修订中重新试算。","revision_conflict");
     ReportSample From(McpJob j)=>ReportSample.Create(j.Data,j.Plan,j.Names,planDocument,-1);
     bytes=Encoding.UTF8.GetBytes(ReviewPage.Difference(new(From(job),From(other))));ext=".html";break;
    }
    case "report":bytes=Json(job.Data);break;
    case "frame":{
     var f=McpEditCommands.Int(args,"frame",0,job.Data["frames"].AsArray().Count-1);
     var query=args.Copy().AsObject();query["debugId"]=mcpDebugId;query["includeDetails"]=true;
     var report=McpFrame(query);report["field"]=JsonSerializer.SerializeToNode(SceneFor(job.Data).Export(f));bytes=Json(report);break;
    }
    case "verification":{
     var proof=await ReleaseCodec.Proof(job.Plan);
     bytes=Json(McpObj(("summary",McpResultSummary(job)),("planDigest",job.InputDigest),("singleSample",proof)));
     break;
    }
    case "bundle":{
     var catalog=new ModCatalog(Home,plan);
     var list=args["entryIds"] as Arr??new();
     WorkRequire(list.Count<=128&&list.Count+(job==null?0:1)>0,"请选择最多 128 个对象或提供示例试算");
     var entries=list.Select(x=>ModPick(catalog,x.Str())).ToArray();
     var archive=await ReleaseCodec.Build(catalog,entries,job?.Plan,false,db,new PackageCheckpoint(token));
     token.ThrowIfCancellationRequested();
     bytes=Json(archive.Document);ext=".release.json";break;
    }
    default:throw McpEditCommands.Bad("请检查导出类型");
   }
   Check();
   return WorkOnce(command,args,g,()=>McpObj(("file",shelf.SaveNew(name,action,ext,bytes).Info()),("saved",true)));
  }catch(McpException){throw;}
  catch(Exception e)when(e is not OperationCanceledException){
   throw new McpException("file_operation_failed",e is IOException or UnauthorizedAccessException?"读写失败，请检查文件占用和文件夹权限":McpSafeText(e.Message.Split('\n')[0]));
  }finally{g.Validating=false;}
 }
}
