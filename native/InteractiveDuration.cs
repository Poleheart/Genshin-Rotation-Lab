namespace Rotation;

partial class MainWin {
 sealed partial class InteractiveDesk {
  internal const string ConflictHint="主方案已更改，草稿只读。请另存草稿，再从「方案」打开副本继续编辑。";
  long document;
  J sourceDuration;
  bool syncingDuration;
  internal Task DurationSync{get;private set;}=Task.CompletedTask;

  // Restore exactly one field on the source, never compare the (usually
  // edited) tape against the main plan. No other differences are allowed.
  static bool SameSourceAt(J source,J duration,string expected){
   if(source?["duration"]==null||duration==null||string.IsNullOrEmpty(expected))return false;
   var previous=source.Copy();
   previous["duration"]=duration.Copy();
   return Fingerprint(previous)==expected;
  }
  bool TryFollowDuration(){
   if(Obsolete||document!=w.planDocument||sourceDuration==null)return false;
   if(!syncingDuration&&J.DeepEquals(sourceDuration,w.plan["duration"]))return false;
   if(!SameSourceAt(w.plan,sourceDuration,original))return false;
   if(syncingDuration)return true;
   syncingDuration=true;
   Owner?.Pause();
   Failure="";Note="正在按新时长重算，录制已暂停。";
   DurationSync=FollowDuration(serial,operation?.Task??Task.CompletedTask);
   Notice();
   return true;
  }
  string DurationNote(bool finish)=>$"已同步主方案时长 {Plan["duration"]} 秒 · 已保留全部输入"+
   (finish?" · 超出末帧，已结束局部重录":HistoryView?$" · 回看中，返回 F{High} 可继续录制":Engine.End?" · 已到新末帧":"");

  async Task FollowDuration(int token,Task previous){
   try{
    // Finish any acknowledged input and flush a held movement before
    // cloning the tape. At most one replacement worker is in flight.
    await previous;
    while(token==serial){
     long rev=w.planRevision;
     await Task.Delay(90);
     if(token!=serial)return;
     if(rev!=w.planRevision)continue;
     if(!SameSourceAt(w.plan,sourceDuration,original))throw new InvalidOperationException(ConflictHint);
     var from=Fingerprint(w.plan);
     var q=Plan.Copy();q["duration"]=w.plan["duration"].Copy();
     int last=InputTape.Length(q);
     InteractiveEngine next;
     try{next=await InteractiveEngine.Create(q,Math.Min(Frame,last));}
     catch(Exception)when(rev!=w.planRevision){continue;}
     if(token!=serial||rev!=w.planRevision){next.Dispose();continue;}
     if(from!=Fingerprint(w.plan)){next.Dispose();throw new InvalidOperationException(ConflictHint);}

     bool finish=CutUntil>last+1;
     if(finish)ResetSection();
     revision=rev;original=from;sourceDuration=q["duration"].Copy();
     Plan=q;High=Math.Min(High,last);Install(next);
     Failure="";Note=DurationNote(finish);
     Persist();
     return;
    }
   }catch(Exception ex){
    if(token!=serial)return;
    Obsolete=true;Failure="同步时长失败，保留原草稿。"+ex.Message;Persist();
   }finally{
    if(token==serial){syncingDuration=false;Notice(true);}
   }
  }
 }
}
