namespace Rotation;

// One stdio session for one immutable initial plan. Do not block the dispatcher
// parsing seek replies. Closing stdin also frees the child if the pane goes away.
internal sealed class InteractiveEngine : IDisposable {
 readonly Process worker;
 readonly string id="ui_"+Guid.NewGuid().ToString("N");
 readonly Task<string> error;
 int sequence;
 internal int Frame {get;private set;}
 internal int LockedSlot {get;private set;}
 internal J Head {get;private set;}
 internal bool End=>Head?["end"].Yes()==true;
 internal string Status=>Head?["stop"].Str()??"";
 internal readonly List<Point> Trail=new();
 internal readonly InteractiveFeedback Feedback=new();
 internal readonly List<J> Hits=new(),Markers=new(),Shots=new(),Answers=new(),EnemyActions=new(),EnemyDecisions=new();
 internal J NormalAnswer {get;private set;}
 internal readonly HashSet<string> RequestedNormals=[];
 // The same input yields several receipts. Only a terminal receipt can mark
 // an attempt as unexecuted. A cancelled animation already has its own swing.
 internal readonly List<J> SkippedNormals=new();
 internal readonly Dictionary<int,int> SkippedPerActor=new();
 internal readonly HashSet<string> FinishedNormals=[];
 internal readonly Dictionary<string,int> Executed=new();
 // One entry per actual start. A late hit may correct an older cast, even
 // after a seek that advanced many actions in one reply.
 internal readonly Dictionary<(int who,int frame),MainWin.NormalSwing> NormalHistory=new();
 // Keep the last few actual starts in order. A late arrow only updates
 // NormalHistory, and never pushes a newer swing out of the live list.
 internal const int RecentLimit=5;
 internal readonly Dictionary<int,List<int>> NormalStarts=new();
 void UpdateNormal(int who,MainWin.NormalSwing s){
  if(!NormalHistory.ContainsKey((who,s.Frame))){
   if(!NormalStarts.TryGetValue(who,out var frames))NormalStarts[who]=frames=new(RecentLimit+1);
   int i=frames.BinarySearch(s.Frame);
   if(i<0)frames.Insert(~i,s.Frame);
   if(frames.Count>RecentLimit)frames.RemoveAt(0);
  }
  NormalHistory[(who,s.Frame)]=s;
 }
 internal bool Closed {get;private set;}
 public InteractiveEngine(){
  var launch=StartInfo(Path.Combine(Root,"engine/js/node.exe"),Root,"--max-old-space-size=2048","core/live.cjs");
  worker=Process.Start(launch);
  error=worker.StandardError.ReadToEndAsync();
 }
 internal Task Open(J plan)=>Exchange(new Obj{{"plan",plan.Copy()}},true);
 internal Task Advance(int count=1,string until="",Obj delta=null,string next="",int? slot=null){
  if(End)throw new InvalidOperationException("已到方案末帧。可回放或增加模拟时长。");
  var request=new Obj{{"seq",sequence+1},{"from",Frame},{"count",Math.Clamp(count,1,Last)},{"until",until}};
  if(delta!=null)request["append"]=delta.Copy();
  if(next!="")request["next"]=next;
  if(slot!=null)request["who"]=slot.Value;
  return Exchange(request,false);
 }
 const int Last=MaxPlanFrames;
 async Task Exchange(Obj packet,bool start){
  ObjectDisposedException.ThrowIf(Closed,this);
  packet["id"]=id;
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(start?60:90));
  try {
   string wire=start?await Task.Run(()=>packet.ToJsonString()):packet.ToJsonString();
   await worker.StandardInput.WriteLineAsync(wire.AsMemory(),timeout.Token);
   await worker.StandardInput.FlushAsync(timeout.Token);
   string line=await worker.StandardOutput.ReadLineAsync(timeout.Token);
   if(line==null){
    string reason=(await error.WaitAsync(TimeSpan.FromSeconds(5))).Trim();
    throw new InvalidOperationException(reason==""?"模拟引擎已断开。可从草稿重新演算。":reason);
   }
   var reply=line.Length>120000?await Task.Run(()=>J.Parse(line)):J.Parse(line);
   if(Closed)throw new ObjectDisposedException(nameof(InteractiveEngine));
   if(reply["id"].Str()!=id)throw new InvalidOperationException("返回数据不属于当前录制。");
   if(reply["error"] is J err)throw new InvalidOperationException(err.Str());
   if(reply["seq"].I()!=(start?0:sequence+1)||reply["frame"].I()<Frame||reply["row"]==null)throw new InvalidOperationException("会话帧或回执顺序异常，请重新演算。");
   Head=reply;Frame=reply["frame"].I();sequence=reply["seq"].I();
   foreach(var item in reply["receipts"] as Arr??new Arr()){
    Answers.Add(item.Copy());
    if(item["key"].Str()=="attack"){
     NormalAnswer=Answers[^1];
     string key=item["id"].Str(),status=item["status"].Str();
     RequestedNormals.Add(key);
     if(status is "executed" or "expired" or "rejected" or "noop"){
      if((key==""||FinishedNormals.Add(key))&&status!="executed"){
       int who=item["who"].I();
       SkippedNormals.Add(NormalAnswer);
       SkippedPerActor[who]=SkippedPerActor.GetValueOrDefault(who)+1;
      }
     }
    }
    if(item["status"].Str()=="executed")Executed[item["id"].Str()]=item["frame"].I();
   }
   if(reply["trail"] is Arr path)foreach(var v in path)Trail.Add(new(v["x"].D(),v["y"].D()));
   if(reply["markers"] is Arr changes)foreach(var m in changes){
    if(m["kind"].Str() is "aim" or "lost" or "pause")LockedSlot=m["slot"].I();
   }
   Add("markers",Markers);Add("hits",Hits);Add("attacks",Shots);Add("enemyActions",EnemyActions);Add("enemyDecisions",EnemyDecisions);
   if(reply["normalChanges"] is Arr normals)foreach(var item in normals)
    if(MainWin.NormalSwing.Read(item) is {} swing)UpdateNormal(item["who"].I(),swing);
   Feedback.Receive(reply);
   void Add(string key,List<J> rows){if(reply[key] is Arr a)foreach(var row in a)rows.Add(row.Copy());}
  }catch(OperationCanceledException)when(!Closed){
   Dispose();
   throw new TimeoutException("会话没有及时返回。已暂停，可从最后确认的录制恢复。");
  }
 }
 internal async Task SeekTo(int target){
  while(Frame<target&&!End&&!Closed){
   int f=Frame;
   await Advance(Math.Min(target-Frame,900));
   if(f==Frame)throw new InvalidOperationException("无法向前推进。");
  }
 }
 internal static async Task<InteractiveEngine> Create(J plan,int frame=0){
  await RuntimeHealth.Require("live",plan:plan);
  var engine=new InteractiveEngine();
  try{await engine.Open(plan);await engine.SeekTo(frame);return engine;}
  catch{engine.Dispose();throw;}
 }
 public void Dispose(){
  if(Closed)return;
  Closed=true;
  try{worker.StandardInput.Close();}catch{}
  _=Finish();
 }
 async Task Finish(){
  try{
   using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(5));
   try{await worker.WaitForExitAsync(deadline.Token);}
   catch(OperationCanceledException){if(!worker.HasExited)worker.Kill(entireProcessTree:true);}
  }catch{}finally{worker.Dispose();}
 }
}
