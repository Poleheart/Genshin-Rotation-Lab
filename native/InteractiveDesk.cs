namespace Rotation;
using static InputTape;

partial class MainWin {
 InteractiveDesk interactive;
 InteractiveDesk Interactive()=>interactive??=new(this);
 sealed partial class InteractiveDesk {
  readonly MainWin w;
  internal InteractivePane Owner;
  internal event Action<bool> Sync;
  internal J Plan,Preview;
  internal InteractiveEngine Engine;
  internal bool Obsolete,Changed,Recording,ReadOnly,HistoryView;
  TaskCompletionSource operation;
  internal bool Busy=>operation!=null||syncingDuration;
  internal string Note="",Failure="";
  internal int MaxFrame=>Plan==null?0:InputTape.Length(Plan);
  internal int Frame=>Engine?.Frame??0;
  internal int High;
  internal string Seed=>Plan?["fixedSeed"].Str()??"";
  long revision;
  string original;
  int serial;
  bool closed;
  internal bool CanEdit=>!ReadOnly&&!Obsolete&&Plan!=null&&!Busy;
  internal readonly record struct Backup(string Json,int Frame,int High,long SourceRevision);
  readonly List<Backup> undo=new(),redo=new();
  internal bool CanUndo=>undo.Count>0;
  internal bool CanRedo=>redo.Count>0;
  internal string Recovery=>Path.Combine(Home,"interactive-draft.json");
  internal bool HasRecovery=>File.Exists(Recovery);
  internal int CutFrom{get;private set;}
  internal int CutUntil{get;private set;}
  internal int Allowed{get;private set;}=7;
  internal InteractiveDesk(MainWin window){
   w=window;
   w.Deactivated+=(_,_)=>Owner?.Pause();
   w.Closed+=(_,_)=>{Owner?.Pause();Persist();closed=true;serial++;Engine?.Dispose();Engine=null;};
  }
  static string Fingerprint(J p)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(p.ToJsonString())));
  void Persist(){
   if(Plan==null||!Changed||ReadOnly||closed)return;
   try{
    var copy=new Obj{{"from",original},{"fromDuration",sourceDuration?.Copy()},{"conflict",Obsolete},
     {"frame",Frame},{"high",High},{"draft",Plan.Copy()}};
    Atomic(Recovery,copy.ToJsonString());
   }catch(Exception ex){Failure="草稿无法写入本机 · "+ex.Message;}
  }
  internal void PersistIfNeeded(){if(Changed)Persist();}
  void RemoveRecovery(){
   if(!HasRecovery)return;
   try{File.Delete(Recovery);}catch(IOException ex){Note="保留了恢复文件 · "+ex.Message;}
  }
  internal void Notice(bool full=false)=>Sync?.Invoke(full);
  internal void Message(string text,bool error=false){
   Failure=error?text:"";Note=error?"":text;Notice();
  }
  internal void ChangedOutside(){
   if(Plan==null){Notice(true);return;}
   if(revision==w.planRevision||TryFollowDuration())return;
   if(!Changed){Clear(false);return;}
   CancelOperation();Obsolete=true;Failure=ConflictHint;Persist();Notice(true);
  }
  void CancelOperation(){
   Owner?.Pause();serial++;operation=null;syncingDuration=false;
  }
  internal void Clear(bool discard){
   CancelOperation();
   Engine?.Dispose();Engine=null;Plan=null;Preview=null;undo.Clear();redo.Clear();
   Changed=Obsolete=ReadOnly=HistoryView=false;High=0;ResetSection();takeStart=null;Note=Failure="";
   if(discard)RemoveRecovery();
   Notice(true);
  }
  internal async Task Try(Func<Task> task,bool full=false){
   if(Busy||closed)return;
   var done=operation=new(TaskCreationOptions.RunContinuationsAsynchronously);Failure="";int token=serial;
   Notice();
   try{await task();}
   catch(Exception ex){
    if(serial==token){
     Failure=ex.Message.Trim();if(Failure.Length>900)Failure=Failure[..900]+"…";
     if(Recording)Owner?.Pause();
    }
   }finally{
    done.TrySetResult();
    if(token==serial){operation=null;Notice(full);}
   }
  }
  internal Task Start(J source,bool clear=false,bool example=false,int at=0,J recovery=null)=>Try(async()=>{
   var q=source.Copy();bool script=q["custom"].Yes()&&!clear;
   if(script)q["fixedSeed"]??=7741;
   else Prepare(q,clear);
   long rev=w.planRevision;
   string from=Fingerprint(w.plan);
   // Old recoveries carried only a digest. Prove the previous duration by
   // matching that digest before accepting any change to the draft.
   string restoreFrom=recovery?["from"].Str();
   var priorDuration=recovery?["fromDuration"]??source["duration"];
   bool protectedDraft=recovery?["conflict"].Yes()??false;
   bool retimed=!protectedDraft&&restoreFrom!=null&&restoreFrom!=from&&
    SameSourceAt(w.plan,priorDuration,restoreFrom);
   if(retimed)q["duration"]=w.plan["duration"].Copy();
   int token=serial;
   var engine=await InteractiveEngine.Create(q,Math.Clamp(at,0,InputTape.Length(q)));
   if(token!=serial||rev!=w.planRevision){engine.Dispose();return;}
   Plan=q;revision=rev;ReadOnly=script;
   document=w.planDocument;
   original=retimed?from:restoreFrom??from;
   Obsolete=protectedDraft||original!=from;
   sourceDuration=(Obsolete?priorDuration:w.plan["duration"])?.Copy();
   Changed=!script&&(clear||example||restoreFrom!=null||Fingerprint(q)!=from);
   ResetSection();takeStart=null;
   undo.Clear();redo.Clear();High=Math.Clamp(recovery?["high"].I()??0,0,MaxFrame);Install(engine);
   Note=Obsolete?ConflictHint:retimed?DurationNote(false):script?"自定义脚本 · 只读回放":"在画布上定向、拖动走位或右键选目标。";
   if(Changed)Persist();
  },true);
  internal async Task Restore(){
   try{
    var json=J.Parse(File.ReadAllText(Recovery,Encoding.UTF8));
    await Start(json["draft"],at:json["frame"].I(),recovery:json);
   }catch(Exception e){Message("无法打开上次草稿 · "+e.Message,true);}
  }
  void Install(InteractiveEngine value){
   var old=Engine;Engine=value;old?.Dispose();
   High=Math.Max(High,Frame);HistoryView=Frame<High;
   Preview=null;
  }
  internal Backup Snap()=>new(Plan.ToJsonString(),Frame,High,revision);
  internal void Remember(Backup b){
   if(CutUntil>0)return; // Keep the snapshot taken just before the entire punch-in.
   redo.Clear();undo.Add(b);if(undo.Count>48)undo.RemoveAt(0);
  }
  internal void RegisterChange(int priorHigh=0){
   Changed=true;High=Math.Clamp(priorHigh,Frame,MaxFrame);HistoryView=Frame<High;
   if(!Recording)Persist();
  }
  internal Task Travel(int frame)=>Try(async()=>{
   if(Plan==null)return;
   int f=Math.Clamp(frame,0,MaxFrame);
   if(f<Frame||Engine.Closed){
    int token=serial;
    var copy=await InteractiveEngine.Create(Plan,f);
    if(token!=serial){copy.Dispose();return;}
    Install(copy);
   }else{await Engine.SeekTo(f);Preview=null;}
   if(Plan==null)return;
   High=Math.Max(Frame,High);HistoryView=Frame<High;
   Note=HistoryView?"回看中 · 编辑前请开始局部重录":"已定位";
   Follow();
  });
  internal void Follow(){
   if(!Changed&&!Obsolete&&w.result!=null&&!w.dirty&&w.current!=Frame&&w.planRevision==revision)w.Seek(Frame);
  }
  internal Task Play(int count=1,string until="",string next="",int? who=null)=>Try(async()=>{
   if(Plan==null||Engine.End){Note="已到末帧";Owner?.Pause();return;}
   Preview=null;
   var active=Engine;
   int end=CutUntil>0?CutUntil-1:MaxFrame;
   if(Frame>=end){Owner?.Pause();Note="已到重录终点，请结束重录。";return;}
   await active.Advance(Math.Min(count,end-Frame),until,null,next,who);
   if(active!=Engine)return;
   High=Math.Max(Frame,High);HistoryView=Frame<High;Summarize();
   if(!Recording)Follow();
  });
  internal Task Replace(J q,int frame,string label)=>Try(()=>ReplaceCore(q,frame,label),true);
  async Task ReplaceCore(J q,int frame,string label,int end=0,int mask=7){
   EnsureWritable();EnsureOutsideSection();
   var prior=Snap();int token=serial;
   int originalHigh=High;
   bool keepHistory=end==0&&HistoryView&&!J.DeepEquals(q["duration"],Plan["duration"]);
   var next=await InteractiveEngine.Create(q,frame);
   if(token!=serial){next.Dispose();return;}
   Remember(prior);Plan=q;Install(next);CutFrom=end>0?frame+1:0;CutUntil=end;Allowed=mask;
   RegisterChange(keepHistory?originalHigh:0);Note=label;
  }
  internal Task History(bool back)=>Try(async()=>{
   EnsureWritable();
   var src=back?undo:redo;var dst=back?redo:undo;
   if(src.Count==0)return;
   var saved=src[^1];var q=J.Parse(saved.Json);int token=serial;
   // Action undo must not undo an independent edit in the main duration field.
   if(saved.SourceRevision!=revision)q["duration"]=sourceDuration.Copy();
   var next=await InteractiveEngine.Create(q,Math.Min(saved.Frame,InputTape.Length(q)));
   if(token!=serial){next.Dispose();return;}
   src.RemoveAt(src.Count-1);dst.Add(Snap());
   Plan=q;Install(next);ResetSection();RegisterChange(saved.High);
   Note=back?"已撤销本次编辑":"已重做本次编辑";
  },true);
  void EnsureWritable(){
   if(Plan==null||ReadOnly)throw new InvalidOperationException("当前操作需要可编辑的录制。");
   if(Obsolete||revision!=w.planRevision)throw new InvalidOperationException("原方案已修改，请另存草稿。");
  }
  internal void Summarize(){
   string stop=Engine.Status;
   var last=(Engine.Head["receipts"] as Arr)?.LastOrDefault();
   var pause=(Engine.Head["markers"] as Arr)?.LastOrDefault(m=>m["kind"].Str()=="pause");
   if(pause!=null||stop is "target" or "rejected" or "expired" or "end")Owner?.Pause();
   Note=pause?["text"].Str()??(stop switch {
    "ready"=>"已开放接招","hit"=>"发生命中","cast"=>"已施放","end"=>"达到模拟时长","event"=>"发生战斗事件","enemy"=>"敌方行动发生变化",
    "expired" or "rejected"=>last?["reason"].Str()??"输入未能执行",_=>""});
  }
  int AddAt(Obj delta){
   if(delta["steps"] is not Arr rows||rows.Count==0)return -1;
   var dst=Track(Plan,0);
   if(rows.Count+dst.Count>InputTape.Limit)throw new InvalidOperationException("动作表最多 300 步。请分段保存。");
   if(Plan["cycles"].I()>1)throw new InvalidOperationException("请先在轨道菜单展开循环，或从空白开始录制。");
   var sent=Engine.Answers.Where(r=>r["status"].Str()=="requested").Select(r=>r["id"].Str()).ToHashSet();
   int insert=0;
   // Under load the engine may still be waiting on an earlier action.
   // A missing "requested" receipt doesn't make an older click a future edit.
   int when=rows[0]["at"].I(Frame+1);
   while(insert<dst.Count){
    var prior=dst[insert];
    int at=prior["at"].I();
    if(!sent.Contains(prior["sid"].Str())&&(at<=0||at>when))break;
    insert++;
   }
   if(insert<dst.Count)delta["before"]=dst[insert]["sid"].Str();
   foreach(var a in rows)a["zone"]=insert<dst.Count?dst[insert]["zone"].I(1):2;
   return insert;
  }
  static void ApplyDelta(J p,Obj delta,int insert){
   if(delta["steps"] is Arr rows)foreach(var a in rows)Track(p,0).Insert(insert++,a.Copy());
   foreach(int lane in new[]{1,2})if(delta[Field(lane)] is Arr add)foreach(var g in add)Track(p,lane).Add(g.Copy());
  }
  internal Task PreviewAction(Obj delta)=>Try(async()=>{
   EnsureWritable();CheckRange(delta);int token=serial;
   var q=Plan.Copy();ApplyDelta(q,delta,AddAt(delta));
   using var test=await InteractiveEngine.Create(q,Frame);
   int who=delta["steps"][0]["who"].I();
   if(test.End)throw new InvalidOperationException("已到末帧。");
   int start=Frame;
   await test.Advance(Math.Min(MaxFrame-Frame,600),"cast");
   int launched=test.Frame;
   if(!test.End&&test.Status=="cast")await test.Advance(Math.Max(1,Math.Min(300,MaxFrame-launched)));
   if(token!=serial)return;
   var shot=test.Shots.FirstOrDefault(v=>!v["hostile"].Yes()&&v["actor"].I()==who&&v["source"].I()>=launched&&v["f"].I()>start);
   Preview=shot?.Copy();
   var sid=delta["steps"][0]["sid"].Str();
   var answer=test.Answers.LastOrDefault(a=>a["id"].Str()==sid);
   bool blocked=answer?["status"].Str() is "rejected" or "expired" or "waiting" or "noop";
   Note=blocked&&answer["reason"].Str()!=""?"试算 · "+answer["reason"]+" · 未写入":
    shot==null?"预览中尚无可显示判定 · 可能在冷却或等待发射":$"副本试算  F{shot["f"]}  {shot["name"]}   ·   未写入";
  });
  Backup? takeStart;
  InteractivePane writer;
  int priorMoves;
  internal int TapeRevision{get;private set;}
  internal void BeginTake(InteractivePane who){
   writer=who;takeStart=Snap();priorMoves=Track(Plan,1).Count;
  }
  internal void EndTake(InteractivePane who){
   if(writer!=who)return;
   writer=null;
   if(takeStart is not {} snap||Plan==null){Notice();return;}
   takeStart=null;
   bool reload=false;
   var moves=Track(Plan,1);
   int close=Frame+1;
   for(int i=moves.Count-1;i>=priorMoves;i--){
    var m=moves[i];int at=m["at"].I();
    if(m["kind"].Str()=="move"&&at+m["duration"].I()>close){
     if(close<=at)moves.RemoveAt(i);else m["duration"]=close-at;
     reload=true;
    }
    close=at;
   }
   if(reload)TapeRevision++;
   if(snap.Json!=Plan.ToJsonString()){
    Remember(snap);RegisterChange();
    if(reload&&!Obsolete){if(Busy)w.Dispatcher.BeginInvoke(new Action(()=>_ = RefreshAfterPause()));else _=RefreshAfterPause();}
   }
   Notice(true);
  }
  async Task RefreshAfterPause(){
   if(Busy||Plan==null||Obsolete)return;
   await Try(async()=>{
    int token=serial;
    var copy=await InteractiveEngine.Create(Plan,Frame);
    if(token!=serial){copy.Dispose();return;}
    Install(copy);
   },true);
  }
  internal Task CorrectHold(Obj delta,int target)=>Try(async()=>{
   EnsureWritable();CheckRange(delta);var next=Plan.Copy();int token=serial;
   if(delta["steps"] is Arr added){
    var dst=Track(next,0);
    if(added.Count+dst.Count>InputTape.Limit)throw new InvalidOperationException("动作达到 300 步，请另存片段。");
    var stamps=new Dictionary<string,int>(Engine.Executed);
    foreach(var r in Engine.Answers.Where(r=>r["status"].Str()=="requested"))
     stamps[r["id"].Str()]=r["frame"].I();
    foreach(var row in added){
     int when=row["at"].I(),n=0;
     while(n<dst.Count&&InputTape.At(dst[n],stamps) is int at&&at>0&&at<=when)n++;
     var a=row.Copy();a["zone"]=n<dst.Count?dst[n]["zone"].I(1):2;dst.Insert(n,a);
    }
   }
   delta.Remove("steps");ApplyDelta(next,delta,0);
   var driver=await InteractiveEngine.Create(next,target);
   if(token!=serial){driver.Dispose();return;}
   var required=driver.Answers.Where(a=>a["code"].Str()=="require-normal").Select(a=>a["id"].Str()).ToHashSet();
   var tape=Track(next,0);bool inserted=false;
   for(int i=tape.Count-1;i>=0;i--){
    var a=tape[i];
    if(a["release"]==null||a["key"].Str()!="charge"||!required.Contains(a["sid"].Str())||a["at"].I()==0)continue;
    if(tape.Count>=InputTape.Limit){driver.Dispose();throw new InvalidOperationException("需要前置普攻，动作超过 300 步。");}
    var lead=Step(a["who"].I(),"attack",a["at"].I(),1,"",a["buffer"].I(-1));lead["zone"]=a["zone"].I(1);
    a["at"]=0;a["buffer"]=-1;tape.Insert(i,lead);inserted=true;
   }
   if(inserted){
    driver.Dispose();driver=await InteractiveEngine.Create(next,target);
    if(token!=serial){driver.Dispose();return;}
   }
   Plan=next;Install(driver);RegisterChange();Note=inserted?"长按 · 已按角色要求补前置普攻":"已按模拟帧校正点按或长按";
  });
  internal Task Send(Obj delta,int frames=1,string until="",bool toReady=false)=>Try(async()=>{
   EnsureWritable();
   if(Engine.End)throw new InvalidOperationException("已到末帧，请延长时间或选择重录区间。");
   if(HistoryView)throw new InvalidOperationException("正在回看，请先选择重录区间。");
   CheckRange(delta);
   int lanes=0;
   for(int k=0;k<3;k++)if(delta[Field(k)] is Arr a&&a.Count>0)lanes|=1<<k;
   if((lanes&1)!=0&&(Engine.Head["receipts"] as Arr)?.Count>2000)throw new InvalidOperationException("动作过多。");
   int index=AddAt(delta);
   var prior=Recording?default:Snap();
   var driver=Engine;
   int room=(CutUntil>0?CutUntil-1:MaxFrame)-Frame;
   await driver.Advance(Math.Clamp(frames,1,room),until,delta);
   if(driver!=Engine||Obsolete)return;
   if(lanes!=0){
    if(takeStart==null)Remember(prior);
    ApplyDelta(Plan,delta,index);
    RegisterChange();
   }
   Preview=null;
   if(toReady&&driver.Status=="cast"&&!driver.End&&Frame+1<(CutUntil>0?CutUntil:MaxFrame+1)){
    await driver.Advance(Math.Min(600,(CutUntil>0?CutUntil-1:MaxFrame)-Frame),"ready");
    if(driver!=Engine)return;
   }
   High=Math.Max(Frame,High);
   Summarize();
   if(!Recording&&lanes!=0)Persist();
   if(CutUntil>0&&Frame+1>=CutUntil){Owner?.Pause();Note="已到重录终点，确认或撤销后继续。";}
  });
  internal async Task Commit(){
   if(!CanEdit||w.busy||SectionBusy())return;
   var q=Plan.Copy();var cursor=Frame;long checkedRevision=revision;
   try{
    await Bridge("check",q);
    if(!CanEdit||checkedRevision!=revision||revision!=w.planRevision||w.busy)return;
    Clear(true);
    w.plan=q;w.planDocument++;w.Mark();w.Reload();
    await w.Simulate();
    if(!w.dirty)w.Seek(cursor);
    if(Owner?.IsVisible==true)await Start(w.plan,at:cursor);
   }catch(Exception e){Message(e.Message,true);}
  }
  internal void SaveCopy(){
   if(Plan==null)return;
   var pick=new Microsoft.Win32.SaveFileDialog{FileName="交互排轴-F"+Frame+".json",Filter="排轴方案|*.json",Title="另存录制副本，保留当前方案"};
   if(pick.ShowDialog(w)==true){Atomic(pick.FileName,Plan.ToJsonString(Pretty));Message("已另存到 "+pick.FileName);}
  }
 }
}
