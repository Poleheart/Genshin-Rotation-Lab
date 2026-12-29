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
 internal readonly List<J> Hits=new(),Markers=new(),Shots=new(),Answers=new(),EnemyActions=new();
 internal readonly Dictionary<string,int> Executed=new();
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
    if(item["status"].Str()=="executed")Executed[item["id"].Str()]=item["frame"].I();
   }
   if(reply["trail"] is Arr path)foreach(var v in path)Trail.Add(new(v["x"].D(),v["y"].D()));
   if(reply["markers"] is Arr changes)foreach(var m in changes){
    if(m["kind"].Str() is "aim" or "lost" or "pause")LockedSlot=m["slot"].I();
   }
   Add("markers",Markers);Add("hits",Hits);Add("attacks",Shots);Add("enemyActions",EnemyActions);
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
