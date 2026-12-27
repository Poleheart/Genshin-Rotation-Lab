namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractiveDesk {
  internal string OpenLanes=>string.Join("、",new[]{"动作","移动","方向"}.Where((_,i)=>(Allowed&(1<<i))!=0));
  const string EndFirst="请先结束局部重录，再编辑其他片段或设置。";
  void EnsureOutsideSection(){
   if(CutUntil>0)throw new InvalidOperationException(EndFirst);
  }
  internal bool SectionBusy(){
   if(CutUntil==0)return false;
   Message(EndFirst,true);return true;
  }
  void ResetSection(){CutFrom=CutUntil=0;Allowed=7;}
  internal void FinishSection(){
   if(CutUntil==0||Busy||Recording)return;
   ResetSection();
   Message("局部重录已结束 · Ctrl + Z 可撤销整段改动。");
  }
  void CheckRange(Obj delta){
   if(CutUntil==0)return;
   if(Frame+1<CutFrom||Frame+1>=CutUntil)
    throw new InvalidOperationException($"仅可在 F{CutFrom} 至 F{CutUntil-1} 重录，请重新定位或结束重录。");
   for(int k=0;k<3;k++){
    if(delta[Field(k)] is not Arr rows||rows.Count==0)continue;
    if((Allowed&(1<<k))==0)throw new InvalidOperationException("此轨已锁定。当前可重录 "+OpenLanes+"。");
    foreach(var g in rows){
     int start=g["at"].I();
     // Do not trim the duration of combat effects. The boundary applies
     // to input samples, including the last sample of a turning arc.
     if(start<CutFrom||start>=CutUntil||g["press"].I(start)<CutFrom||g["release"].I(start)>=CutUntil||
        k>0&&InputTape.End(g,start)>CutUntil)
      throw new InvalidOperationException($"输入越过重录范围。F{Frame+1} 至 F{CutUntil-1} 剩 {CutUntil-1-Frame} 帧，转向最多 {Math.Max(0,CutUntil-2-Frame)} 个帧间隔。");
    }
   }
  }
  internal Task BeginSection(int from,int to,int mask,int shift,bool release,Func<string,bool> confirm)=>Try(async()=>{
   EnsureWritable();EnsureOutsideSection();
   int token=serial;var q=Plan.Copy();
   if(q["cycles"].I()>1)throw new InvalidOperationException("局部重录前请先展开循环。");
   IReadOnlyDictionary<string,int> stamps=Engine.Executed;
   // A user can open the punch dialog after seeking back to an early
   // frame. Evaluate missing parent times in a separate session.
   if(!Engine.End&&Track(q,0).Any(s=>!Engine.Executed.ContainsKey(s["sid"].Str())&&
       (((mask&1)!=0&&s["at"].I()==0)||Linked(q,s["sid"].Str()).Any()))){
    Note="正在复算绑定动作的实际起手帧…";Notice();
    using var seek=await InteractiveEngine.Create(q,MaxFrame);
    if(token!=serial)return;
    stamps=seek.Executed;
   }
   Cut(q,from,to,mask,stamps,shift,release);
   int freed=0;
   var changes=new List<string>();
   for(int k=0;k<3;k++){
    var before=Track(Plan,k);var after=Track(q,k);
    string name=new[]{"动作","移动","方向"}[k];
    string locked=(mask&(1<<k))==0?" · 锁定":"";
    changes.Add($"{name}   {before.Count} → {after.Count}{locked}");
    if(k>0){
     var linked=before.Where(a=>a["bind"]!=null).Select(a=>a["id"].Str()).ToHashSet();
     freed+=after.Count(a=>a["bind"]==null&&linked.Contains(a["id"].Str()));
    }
   }
   string unlinked=freed>0?$"\n{freed} 条绑定输入将改用原来的实际帧。":"";
   if(!confirm($"重录 F{from} 至 F{to+shift-1}\n{string.Join("\n",changes)}{unlinked}\n后续所选轨道顺延 {shift} 帧。结束后可一次撤销整段。")||token!=serial)return;
   await ReplaceCore(q,from-1,$"局部重录至 F{to+shift-1}，其余轨道锁定。",to+shift,mask);
  },true);
 }
}
