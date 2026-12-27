namespace Rotation;

// Resolve optimizer coordinates instead of translating captions. A fixed-frame
// objective becomes a time series with the cursor at the original coordinate.
sealed record CurveGoal(CurveItem Item,int Frame,int Mark=-1){
  static readonly JsonSerializerOptions PathJson=new(){Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
  internal static CurveGoal Resolve(CurveBook book,J goal,int cursor){
    string kind=goal["kind"].Str();
    if(kind=="hit"){
      int first=goal["from"].I(),last=goal["to"].I();
      if(first<0||first>last||last>book.End)return null;
      string op=goal["op"].Str();
      bool single=first==last;
      var query=new StrikeQuery(goal["who"].I(-1),goal["target"].I(),goal["filter"].Str(),goal["clock"].Str()=="contact",
        single?1:0,single?0:first,op is "sum" or "avg" or "peak"?goal["index"].I(6):6,op);
      if(!query.Valid(book))return null;
      var item=query.Describe();book.Describe(item);
      return new(item,last,single?-1:first);
    }
    if(goal["path"] is not Arr fields||fields.Count==0||kind is not ("stat" or "frame"))return null;
    var path=fields.DeepClone().AsArray();bool frame=kind=="frame";
    string origin=frame?"f:":"s:";
    int at=frame?goal["frame"].I():cursor;
    if(at<0||at>book.End)return null;
    if(frame&&path[0].I()==11&&path.At(1).Str() is "auras" or "elapsed" or "shield" or "elementRules" or "rules")path[0]=10;
    CurveItem Lookup(){
      var id=origin+path.ToJsonString(PathJson);
      if(book.ById.TryGetValue(id,out var t))return t;
      // Characters escaped differently by System.Text.Json and JSON.stringify
      // can occur in user-defined names. Compare the actual path in that case.
      if(id.Contains(@"\u",StringComparison.Ordinal))
        return book.Items.FirstOrDefault(x=>x.Id.StartsWith(origin,StringComparison.Ordinal)&&J.DeepEquals(J.Parse(x.Id[2..]),path));
      return null;
    }
    if(Lookup() is CurveItem full)return new(full,at);
    if(frame)return null;
    int col=path[0].Str() switch{"damage_buckets"=>2,"cumu_damage_contrib"=>4,"cumu_damage"=>5,_=>-1};
    if(col<0||col>=path.Count)return null;
    int index=path[col].I(-1);path[col]="*";
    if(Lookup() is not {Kind:"bucket"} bucket||index<0||index>=bucket.Data.Length)return null;
    return new(bucket,Math.Min(index*bucket.Span,book.End));
  }
}

partial class MainWin {
 CurveBook ReportCurves(J data)=>curveBooks.GetValue(data,r=>new(r,chart.Names,chart.Colors,actual));
 string ShowGoal(OptPane owner,J goal){
   if(dirty||result?["series"]==null)return "请先运行当前排轴，再查看目标曲线。";
   var focus=CurveGoal.Resolve(ReportCurves(result),goal,current);
   if(focus==null)return "本次结果未记录该字段或目标超出时间范围。请检查角色、目标和帧号。";
   var panel=workspace.Leaves().FirstOrDefault(a=>a.Live?.Content==owner);
   if(panel==null)return "没有找到目标所在的工作区。";
   var dst=workspace.Leaves().FirstOrDefault(a=>a.Frozen==null&&a.Live?.Content is CurvePane);
   bool newArea=dst==null,full=maximized!=null;
   if(newArea){
     bool side=(panel.Panel?.ActualWidth??0)>1.45*(panel.Panel?.ActualHeight??0);
     DivideArea(panel,side,"数据曲线");dst=panel.B;
     if(dst==null)return "分区数量或嵌套已达上限。请先关闭一个分区或解除曲线固定。";
   }
   if(full&&maximized!=dst)MaxArea(dst);
   RevealArea(dst);
   var pane=(CurvePane)dst.Live.Content;
   pane.PinGoal(focus,newArea);
   Seek(focus.Frame);
   hint.Text=focus.Item.Area=="stats"?"已定位当前排轴统计":"已定位时间轴样本，优化目标可取多次模拟均值";
   return null;
 }
 sealed partial class CurvePane {
   internal void PinGoal(CurveGoal goal,bool fresh){
     if(fresh){lines.Clear();chosen.Clear();}
     if(chosen.TryGetValue(goal.Item.Id,out var old)){
       old.Pin=old.Pin with{Hidden=false};lines.Remove(old);lines.Insert(0,old);
     }else{
       Add(goal.Item);var last=lines[^1];lines.RemoveAt(lines.Count-1);lines.Insert(0,last);
     }
     plot.Fit();plot.Mark(goal.Mark);
     only=true;ClearSearch();SelectionChanged();
     if(legendRows.Items.Count>0)legendRows.ScrollIntoView(legendRows.Items[0]);
   }
 }
}
