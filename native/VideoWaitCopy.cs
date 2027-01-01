namespace Rotation;

partial class MainWin {
 // Check the unchanged baseline, both seed batches, and the contiguous
 // timing changes. No parameters or action definitions come from the trial.
 static J WaitSequenceCopy(J original,J summary,Arr rows){
  InvalidDataException Invalid()=>new("连续等球需要两批都有更多样本完整执行、没有更早受阻，且当前录像与校时帧一致。");
  var video=summary["video"];var report=video["reliability"];
  if(report?["sequenceTrial"] is not Obj study||!study["canSave"].Yes()||
     study["verdict"].Str()!="improved"||original["ignore"].Yes()||
     video["afterTimer"].I()!=0||video["timer"]?["issue"]!=null||video["restarts"].I()!=0||
     video["inputs"].I()!=0||video["retimed"]?["formChanges"].I()!=0||
     !uint.TryParse(summary["seed"].Str(),out uint seed)||seed==0||study["seed"].Str()!=summary["seed"].Str()||
     report["samples"] is not Arr samples||samples.Count is <4 or >32||report["tested"].I()!=samples.Count||
     (study["expanded"].Yes()?samples.Count==32||study["tested"].I()!=64:study["tested"].I()!=samples.Count*2)||
     study["waits"] is not Arr waits||waits.Count is <1 or >4||
     study["edits"] is not Arr edits||edits.Count<waits.Count||study["attempts"] is not Arr attempts||
     attempts.Count is <1 or >4||study["selected"].I(-1)<0||study["selected"].I()>=attempts.Count)
   throw Invalid();
  var copy=AdviceCopy(original,summary,rows,2);var steps=copy["steps"].AsArray();
  if(report["steps"].I()!=steps.Count||report["duration"].I()!=copy["duration"].I())throw Invalid();
  int Stop(J item){
   if(item==null)return steps.Count+1;
   int n=item["step"].I();
   if(n<=0||n>steps.Count)throw Invalid();
   return n;
  }
  foreach(string key in new[]{"same","holdout"}){
   int expected=key=="same"?samples.Count:study["tested"].I()-samples.Count;
   if(study[key] is not Obj batch||batch["samples"] is not Arr pairs||pairs.Count!=expected||
      batch["tested"].I()!=pairs.Count||batch["worse"].I(-1)!=0||batch["loss"].I(-1)!=0)throw Invalid();
   int before=0,after=0;
   for(int i=0;i<pairs.Count;i++){
    var pair=pairs[i];
    int a=Stop(pair["original"]),b=Stop(pair["trial"]);
    if(b<a||pair["seed"].Str()!=seed.ToString()||!pair.AsObject().ContainsKey("original")||
       !pair.AsObject().ContainsKey("trial"))throw Invalid();
    if(key=="same"&&(samples[i]["seed"].Str()!=seed.ToString()||
       samples[i]["strict"].I(steps.Count+1)!=a||i==0&&a!=steps.Count+1))throw Invalid();
    if(a>steps.Count)before++;
    if(b>steps.Count)after++;
    seed=seed==uint.MaxValue?1:seed+1;
   }
   if(after<=before||batch["before"].I(-1)!=before||batch["after"].I(-1)!=after||batch["gain"].I()!=after-before)throw Invalid();
  }
  int cursor=0,last=0,peak=0;
  foreach(var basis in waits){
   int n=basis["step"].I(),frames=basis["frames"].I(),follow=basis["follow"].I(-1);
   var proof=attempts.Take(study["selected"].I()+1).FirstOrDefault(a=>a["step"].I()==n);
   if(n<=last||n>steps.Count||frames is <1 or >120||follow<0||follow>steps.Count-n||
      n+follow>steps.Count||cursor+follow>=edits.Count||basis["count"].I()<2||basis["count"].I()>samples.Count||
      proof==null||proof["count"].I()!=basis["count"].I()||proof["frames"].I()!=frames||
      proof["follow"].I(-1)!=follow||!samples.Any(s=>s["seed"].Str()==basis["seed"].Str()))throw Invalid();
   for(int j=0;j<=follow;j++){
    var edit=edits[cursor++];int step=n+j,ev=edit["event"].I();var r=rows.At(ev-1);var s=steps[step-1];
    if(edit["step"].I()!=step||r?["draftStep"].I()!=step||r["event"].I()!=ev||
       r["frame"].I()!=edit["observed"].I()||r["ms"].I()!=edit["ms"].I()||
       r["slot"].I()!=edit["slot"].I()||s["who"].I()+1!=edit["slot"].I()||
       s["key"].Str()!=edit["key"].Str()||r["key"].Str()!=s["key"].Str()||
       s["buffer"].I(-1)!=0||s["at"].I()!=edit["from"].I()||!int.TryParse(edit["to"].Str(),out int to))throw Invalid();
    int diff=to-s["at"].I();
    if(diff<=0||diff>frames||j==0&&(diff!=frames||s["key"].Str()!="burst"||
       ev!=basis["event"].I()||s["at"].I()!=basis["from"].I()||s["who"].I()+1!=basis["slot"].I()||
       to!=basis["to"].I()||step<steps.Count&&to>=steps[step]["at"].I()))throw Invalid();
    s["at"]=to;peak=Math.Max(peak,diff);last=step;
   }
  }
  if(cursor!=edits.Count||peak!=study["maxShift"].I())throw Invalid();
  int prev=0;
  foreach(var s in steps){
   int at=s["at"].I();
   if(at<=prev||at>copy["duration"].I()*60||s["buffer"].I(-1)!=0)throw Invalid();
   prev=at;
  }
  string title=original["title"].Str();
  if(title.Length>48)title=title[..(char.IsHighSurrogate(title[47])?47:48)];
  copy["title"]=title+" · 连续等球试验";
  return copy;
 }
}
