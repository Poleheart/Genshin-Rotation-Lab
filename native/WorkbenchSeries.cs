namespace Rotation;

partial class MainWin {
 CurveBook WorkSeries(McpJob job){
  var data=job?.Data??result;
  WorkRequire(data?["series"]?["items"] is Arr&&data["frames"] is Arr {Count:>0},"该报告不含逐帧曲线，请通过 run_workbench 重新模拟","no_series");
  if(job==null||job.Data==result)return ReportCurves(data);
  return curveBooks.GetValue(data,r=>new CurveBook(r,job.Names,job.Names.Select(x=>"#6CA9DF").ToArray(),job.Plan));
 }
 static CurveItem[] WorkSeriesSelection(CurveBook book,J ids){
  WorkRequire(ids is Arr {Count:>0 and <=16},"一次选择 1 至 16 条曲线");
  var items=new List<CurveItem>();
  foreach(var id in ids.AsArray()){
   WorkRequire(id?.GetValueKind()==JsonValueKind.String&&id.Str().Length is >0 and <=1024&&!items.Any(x=>x.Id==id.Str()),"曲线编号应为不重复的字符串");
   var t=book.Find(id.Str());WorkRequire(t!=null,"选择的曲线在本次结果中不存在，请重新查询目录","series_not_found");
   items.Add(t);
  }
  return [..items];
 }
 static Obj WorkSeriesMeta(CurveItem t)=>McpObj(("id",t.Id),("name",t.Caption),("area",t.Area),("group",t.Group),("slot",t.Who),
  ("unit",t.Unit),("kind",t.Kind),("note",t.Note),("hint",t.Hint));
 Obj ReadWorkSeries(Obj args){
  var left=McpRunFrom(args);var b=WorkSeries(left);
  var reply=McpObj(("runId",left?.Id),("reportRevision",left==null?(J)reportRevision:null),("endFrame",b.End),("samples",b.Samples));
  int limit=McpBounded(args,"limit",50,1,500);
  if(args["ids"]==null){
   WorkRequire(args["rightRunId"]==null,"对照需要指定 ids");
   string query=McpText(args,"query").Trim();int actor=McpReadInt(args,"slot",-2),offset=McpBounded(args,"offset",0,0,int.MaxValue);
   var items=b.Items.Where(t=>(actor==-2||t.Who==actor)&&(query==""||t.Search.Contains(query,StringComparison.OrdinalIgnoreCase))).ToArray();
   var page=items.Skip(offset).Take(Math.Min(limit,100)).ToArray();
   reply["items"]=McpArr(page.Select(WorkSeriesMeta));reply["total"]=items.Length;reply["nextOffset"]=McpNextOffset(offset,page.Length,items.Length);return reply;
  }
  var selection=WorkSeriesSelection(b,args["ids"]);var values=selection.Select(x=>x.Expand(b)).ToArray();
  int end=b.End;double[][] other=null;
  if(args["rightRunId"]!=null){
   var target=args.Copy().AsObject();target["runId"]=args["rightRunId"].Str();
   var right=McpRunFrom(target);var r=WorkSeries(right);var rs=WorkSeriesSelection(r,args["ids"]);
   WorkRequire(rs.Select(x=>x.Unit).SequenceEqual(selection.Select(x=>x.Unit)),"两组曲线的单位不一致","incompatible_series");
   end=Math.Min(b.End,r.End);other=rs.Select(x=>x.Expand(r)).ToArray();
   reply["rightRunId"]=right.Id;reply["rightEndFrame"]=r.End;reply["rightItems"]=McpArr(rs.Select(WorkSeriesMeta));
  }
  int lo=McpReadInt(args,"fromFrame",0),hi=McpReadInt(args,"toFrame",end),stride=McpReadInt(args,"stride",1);
  WorkRequire(lo>=0&&lo<=hi&&hi<=end&&stride>=1&&stride<=MaxPlanFrames,"请输入两份结果均覆盖的有效帧范围，步长至少为 1");
  reply["items"]=McpArr(selection.Select(WorkSeriesMeta));var frames=new Arr();
  static J Value(double v)=>double.IsFinite(v)?(J)v:null;
  int frame=lo;
  for(;frame<=hi&&frames.Count<limit;frame+=stride){
   var row=McpObj(("frame",frame),("values",McpArr(values.Select(x=>Value(x[frame])))));
   if(other!=null){row["right"]=McpArr(other.Select(x=>Value(x[frame])));row["delta"]=McpArr(other.Select((x,i)=>Value(x[frame]-values[i][frame])));}
   frames.Add(row);
  }
  reply["frames"]=frames;if(frame<=hi)reply["nextFrame"]=frame;
  return reply;
 }
 sealed partial class CurvePane {
  // An A/B overlay is an in-memory display of another report. Its pins must
  // never be saved as references to channels in the current plan.
  internal void CompareTrial(CurveBook trial,CurveItem[] selected){
   foreach(var item in selected){
    var extra=new CurveItem{Id="trial:"+item.Id,Caption="试排 B · "+item.Caption,Name=item.Name,Who=item.Who,
     Kind=item.Kind,Unit=item.Unit,Group=item.Group,Area=item.Area,Span=item.Span,Hint=item.Hint};
    var pin=new CurvePin(extra.Id,extra.Caption,FreeColor());
    var line=new CurveLine(book,extra,pin,item.Expand(trial));
    chosen.Add(extra.Id,line);lines.Add(line);
   }
   SelectionChanged();
  }
  internal Obj WorkView()=>McpObj(("ids",McpStrings(lines.Select(l=>l.Id))),("scale",settings.Scale),("seconds",settings.Seconds),
   ("fromFrame",plot.First),("toFrame",plot.Last));
 }
}
