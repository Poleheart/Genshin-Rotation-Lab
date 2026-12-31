namespace Rotation;

partial class MainWin {
 // Only the explicitly selected observation set lives in the current grant.
 // No location, clip identity, screenshot, audio, or free-form note is kept.
 sealed record WorkRecording(long Revision,Arr Events,Arr Validation,bool Reference,Arr Timer=null,Arr ValidationTimer=null,Arr Totals=null,int? Duration=null){
  internal Obj Description()=>new(){["observations"]=Events.Count,["validation"]=Validation?.Count??0,["reference"]=Reference};
  internal Obj Snapshot()=>new(){["events"]=Events.Copy(),["validationEvents"]=Validation?.Copy(),["reference"]=Reference,
    ["timerRuns"]=Timer?.Copy(),["validationTimerRuns"]=ValidationTimer?.Copy(),["damageTotals"]=Totals?.Copy(),["videoDuration"]=Duration};
 }
 WorkRecording CurrentRecording=>workGrant?.Document==planDocument&&workGrant?.Recording?.Revision==planRevision?workGrant.Recording:null;
 void ClearRecording(WorkRecording clip){
  if(clip==null||!ReferenceEquals(workGrant?.Recording,clip))return;
  workGrant.Recording=null;
  mcp?.Notify();
 }
 sealed partial class VideoDesk {
  readonly MainWin host;
  readonly Button provide;
  WorkRecording published;
  Arr publishedPrimary,publishedSecondary;
  static Arr WithoutNotes(Arr src){
   if(src==null)return null;
   var arr=src.Copy().AsArray();
   foreach(var obj in arr.OfType<Obj>())obj.Remove("note");
   return arr;
  }
  bool MayProvide=>!recordingOnly&&!fromGood&&host?.mcp?.Running==true&&host.workGrant?.Document==host.planDocument&&
   host.mcpOptimizeId!=null&&host.mcpDebugId!=null&&!host.plan["custom"].Yes();
  void UpdateRecording(bool idle){
   if(published!=null&&(!ReferenceEquals(Observations,publishedPrimary)||!ReferenceEquals(validation,publishedSecondary)||
       published.Reference!=(Reference.IsChecked==true)||published.Duration!=ReadDuration(false))){
    host.ClearRecording(published);
    published=null;publishedPrimary=publishedSecondary=null;
   }
   bool on=published!=null&&ReferenceEquals(host?.CurrentRecording,published);
   provide.Visibility=MayProvide?Visibility.Visible:Visibility.Collapsed;
   provide.Content=on?"取消录像选择":host?.CurrentRecording!=null?"替换 MCP 记录":"供 MCP 分析";
   provide.IsEnabled=idle&&MayProvide&&(on||Result!=null&&Observations.Count>0&&current());
  }
  void Provide(){
   if(!MayProvide||work!=null||closed)return;
   if(published!=null&&ReferenceEquals(host.CurrentRecording,published)){
    host.ClearRecording(published);published=null;publishedPrimary=publishedSecondary=null;
    status.Text="已收回录像选择。以后新建的任务不会使用这份记录。";
   }else{
    if(!current()||Result==null||Observations.Count==0)return;
    publishedPrimary=Observations;publishedSecondary=validation;
    published=new WorkRecording(host.planRevision,WithoutNotes(Observations),WithoutNotes(validation),Reference.IsChecked==true,
     clock?.Copy().AsArray(),validationClock?.Copy().AsArray(),damageTotals?.Copy().AsArray(),ReadDuration());
    host.workGrant.Recording=published;
    host.mcp?.Notify();
    status.Text="当前 MCP 会话可按目标分析 "+Observations.Count+" 条观察"+(damageTotals?.Count>0?"及 "+damageTotals.Count+" 组木桩读数":"")+"。仅提供结构化记录，在「AI 连接」可取消。";
   }
   UpdateRecording(true);
  }
 }
}
