namespace Rotation;

// A replay is a data document. It contains no executable rotation script,
// UI paths, account profile or local breakpoints. Reading it never schedules
// another combat or replaces the user's active plan.
static class TraceArchive {
 const string Format="rotation-debug-report/1";
 internal sealed record Saved(TraceRun Run,int Frame,int Seq,J Report,string Label="历史记录");
 internal static void Write(string path,TraceRun run,J result,int frame,int seq){
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
     using(var stream=File.Create(temp))
     using(var writer=new Utf8JsonWriter(stream,new(){Encoder=Pretty.Encoder})){
       void Field(string name,J value){if(value==null)return;writer.WritePropertyName(name);value.WriteTo(writer);}
       writer.WriteStartObject();
       writer.WriteString("format",Format);
       writer.WriteNumber("frame",frame);writer.WriteNumber("seq",seq);
       writer.WriteNumber("duration",run.Plan["duration"].D());
       writer.WritePropertyName("names");JsonSerializer.Serialize(writer,run.Names);
       Field("trace",run.Meta);
       writer.WriteStartObject("result");
       foreach(string key in new[]{"dps","total","teams","iterations","seconds","ids","hits","events","warnings","frames","mods","enemyInstances","enemySample","encounter","markers","inputs","inputBatch","spatial"})Field(key,result[key]);
       writer.WriteEndObject();
       Field("rules",run.Sources.Formula?.Doc);
       Field("catalog",run.Sources.Formula?.Catalog);
       writer.WriteStartObject("definitions");
       foreach(var (key,source) in run.Sources.Assets){
         writer.WriteStartObject(key);
         Field("program",source.Bound);
         if(source.Document!=null){
           writer.WritePropertyName("graph");
           writer.WriteRawValue(Blueprint.Serialize(source.Document));
         }
         writer.WriteEndObject();
       }
       writer.WriteEndObject();
       writer.WriteEndObject();
     }
     File.Move(temp,path,true);
   }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 internal static void Attach(TraceRun run,J report,string[] names){
   var hits=report["hits"].AsArray();var logs=report["events"].AsArray();
   run.Names=names;
   string Who(int actor)=>actor<0||actor>=names.Length?"系统":run.Names[actor];
   run.Damage=hits.Select((h,i)=>new Hit(h[0].I(),h[1].I(),Who(h[1].I()),h[2].Str(),h[3].Str(),h[4].Str(),h[5].Yes(),h[6].I(),h[7].D(),h[8].Str(),i)).ToArray();
   run.Log=logs.Select((e,i)=>new Item(e[0].I(),Who(e[1].I()),e[2].Str(),e[3].Str(),e[4].Str(),Actor:e[1].I(),Index:i)).ToArray();
 }
 internal static Saved Read(string file){
   using var stream=File.OpenRead(file);
   if(stream.Length>512L*1024*1024)throw new InvalidDataException("调试记录文件超过 512 MiB。");
   var doc=J.Parse(stream);
   if(doc?["format"].Str()!=Format||doc["trace"] is not Obj t||doc["result"] is not Obj report||
      doc["names"] is not Arr names||names.Count is <1 or >4||report["ids"] is not Arr ids||ids.Count!=names.Count||
      report["hits"] is not Arr hits||report["events"] is not Arr logs||doc["definitions"] is not Obj definitions||
      t["entries"] is not Arr entries||entries.Count>200000||t["query"] is not Obj query)
     throw new InvalidDataException("请选择由逐帧调试导出的完整记录。");
   double seconds=doc["duration"].D();
   int total=(int)Math.Floor(seconds*60);
   if(seconds is <1 or >180||t["totalFrames"].I(total)>total||t["totalFrames"].I(total)<0||query["start"].I()<0||query["end"].I(total)>total||query["end"].I(total)<query["start"].I())
     throw new InvalidDataException("记录中的采集帧段无效。");
   var team=new Arr();
   foreach(var id in ids)team.Add(new Obj{["id"]=id.Str()});
   var snapshot=new Obj{["duration"]=seconds,["team"]=team};
   if(doc["rules"] is J rules)
     snapshot["rules"]=new Obj{["package"]=new Obj{["source"]=rules.Copy()}};
   var run=new TraceRun(snapshot,doc,null,doc["catalog"],CancellationToken.None,definitions);
   Attach(run,report,names.Select(x=>x.Str()).ToArray());
   foreach(var row in run.Rows){
     if(row.Frame<run.Start||row.Frame>run.End||row.Actor< -1||row.Actor>=names.Count||
        row.HitIndex< -1||row.HitIndex>=hits.Count||row.Log< -1||row.Log>=logs.Count||
        row.Log>=0&&run.LogAt(row.Log).Frame!=row.Frame||
        row.HitIndex>=0&&run.HitAt(row.HitIndex).Frame!=(row.HitFrame??row.Frame))
       throw new InvalidDataException("记录与命中或日志的索引不一致。");
   }
   int frame=doc["frame"].I(),seq=doc["seq"].I();
   if(frame<0||frame>run.TotalFrames||seq!=0&&run.BySeq.GetValueOrDefault(seq)?.Frame!=frame)
     throw new InvalidDataException("保存的回看位置与采集记录不一致。");
   doc.AsObject().Remove("result");
   return new(run,frame,seq,report);
 }
}

partial class MainWin {
 readonly DebugPane archivePane;
 readonly TraceArchive.Saved archive;
 MainWin(MainWin owner,TraceArchive.Saved history){
   Owner=owner;archive=history;recording=history.Run;plan=recording.Plan;comparison=owner.comparison;
   Title="逐帧调试   /   "+history.Label+"     ·     "+recording.Summary;
   FontFamily=owner.FontFamily;FontSize=owner.FontSize;Background=B(Back);Foreground=B(White);
   Width=Math.Min(1490,SystemParameters.WorkArea.Width);Height=Math.Min(920,SystemParameters.WorkArea.Height);
   MinWidth=720;MinHeight=510;WindowStartupLocation=WindowStartupLocation.CenterOwner;UseLayoutRounding=true;
   result=history.Report;
   chart.Total=recording.TotalFrames;chart.Names=recording.Names;
   chart.Colors=plan["team"].AsArray().Select(v=>v["id"].Str()).Select(id=>owner.people.ContainsKey(id)?owner.ColorOf(id):White).ToArray();
   chart.Hits=recording.Damage;events=recording.Log;
   Points.Evaluate(recording);
   current=history.Frame;instruction=recording.BySeq.GetValueOrDefault(history.Seq);
   archivePane=new DebugPane(this);
   var heading=Docked(T(history.Label+"    ·    此窗口中的断点仅本次有效",Gold,12,true),right:Row(
     Btn("设为主窗口对照",()=>{
       owner.comparison=recording;
       owner.debugNotice="已将"+history.Label+"设为对照";
       owner.EachDebug(p=>p.Present());
       Close();
     },true),Btn("关闭",Close)));
   Content=Docked(archivePane,heading);
   PreviewKeyDown+=(_,e)=>{if(!DebugKey(e)&&e.Key==Key.Escape)Close();};
 }
 async void OpenArchive(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Title="打开逐帧调试记录",Filter="调试记录|*.json"};
   if(dialog.ShowDialog(this)!=true)return;
   try{
     var saved=await Task.Run(()=>TraceArchive.Read(dialog.FileName));
     if(IsLoaded)new MainWin(this,saved).ShowDialog();
   }catch(Exception e){Warn("无法打开调试记录\n"+e.Message);}
 }
}
