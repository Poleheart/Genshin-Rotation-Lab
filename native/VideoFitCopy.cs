namespace Rotation;

partial class MainWin {
 // Desktop and workbench reconstruct the candidate from the verified
 // zero-buffer draft. The trial can supply integer frame changes only.
 static J FitTrialCopy(J original,J summary,Arr rows){
  var video=summary["video"];var result=video["reliability"];
  InvalidDataException Invalid()=>new("微调帧与当前录像、校时版或复测样本不一致，请重新试调。");
  if(result?["fitTrial"] is not Obj trial||!trial["canSave"].Yes()||
   original["ignore"].Yes()||video["inputs"].I()!=0||video["restarts"].I()!=0||
   video["afterTimer"].I()!=0||video["timer"]?["issue"]!=null||video["retimed"]?["formChanges"].I()!=0||
   trial["trials"] is not Arr opts||opts.Count is <1 or >8||opts.Count!=trial["tested"].I()||
   opts.At(trial["selected"].I(-1)) is not Obj chosen||chosen["reason"]!=null||
   trial["after"] is not Obj after||trial["before"] is not Obj before||!J.DeepEquals(after,chosen["after"])||
   trial["edits"] is not Arr edits||edits.Count<1||trial["holdout"] is not Obj test||
   result["samples"] is not Arr all||all.Count is <2 or >32||all.Count!=result["tested"].I()||
   test["samples"] is not Arr peers||peers.Count!=all.Count-1||peers.Count!=test["tested"].I()||
   !uint.TryParse(summary["seed"].Str(),out uint seed)||seed==0||
   trial["seed"].Str()!=summary["seed"].Str()||trial["seed"].Str()!=all[0]["seed"].Str()||all[0]["strict"]!=null)
   throw Invalid();
  var copy=AdviceCopy(original,summary,rows,2);
  var steps=copy["steps"].AsArray();
  var focus=rows.Where(r=>r["retimed"]!=null).ToArray();
  if(result["steps"].I()!=steps.Count||result["duration"].I()!=copy["duration"].I())throw Invalid();
  int passed=0,baseline=0,better=0,worse=0;
  int Fault(J fault){
   if(fault==null)return steps.Count+1;
   if(!int.TryParse(fault.Str(),out int n)||n<1||n>steps.Count)throw Invalid();
   return n;
  }
  for(int i=0;i<peers.Count;i++){
   var sample=peers[i];var old=all[i+1];
   seed=seed==uint.MaxValue?1:seed+1;
   if(sample["seed"].Str()!=seed.ToString()||sample["seed"].Str()!=old["seed"].Str()||
      !J.DeepEquals(sample["before"],old["strict"]))throw Invalid();
   int a=Fault(sample["before"]),b=Fault(sample["after"]);
   if(a>steps.Count)baseline++;
   if(b>steps.Count)passed++;
   if(a<b)better++;
   if(a>b)worse++;
  }
  if(test["original"].I(-1)!=baseline||test["passed"].I(-1)!=passed||
     test["improved"].I(-1)!=better||test["worse"].I(-1)!=worse)throw Invalid();
  int last=0,changed=0;
  foreach(var edit in edits){
   int n=edit["step"].I(),e=edit["event"].I();
   if(n<=last||n>steps.Count||e<=0||e>rows.Count||!int.TryParse(edit["to"].Str(),out int to)||
      !int.TryParse(edit["offset"].Str(),out int offset)||offset is <-3 or >3)throw Invalid();
   var row=focus[n-1];var step=steps[n-1];last=n;
   if(row!=rows[e-1]||row["event"].I()!=e||row["draftStep"].I()!=n||
      row["frame"].I()!=edit["observed"].I()||row["ms"].I()!=edit["ms"].I()||
      step["at"].I()!=edit["from"].I()||step["who"].I()+1!=edit["slot"].I()||
      step["key"].Str()!=edit["key"].Str()||step["buffer"].I(-1)!=0||
      row["slot"].I()!=edit["slot"].I()||row["key"].Str()!=edit["key"].Str())throw Invalid();
   if(offset!=0){
    if(n==1||row["evidence"].Str()!="estimate"||row["source"].Str() is not ("hud" or "floating" or "meter")||
       row["key"].Str() is not ("attack" or "charge" or "dash" or "skill")||
       row["confidence"].Str()=="low"||row["restart"].Yes()||Math.Abs(offset)*1000>row["windowMs"].I()*60)
     throw Invalid();
    changed++;
   }else if(to==step["at"].I())throw Invalid();
   step["at"]=to;
  }
  if(changed==0||chosen["adjusted"].I()!=changed)throw Invalid();
  void Metrics(J metrics,bool adjusted){
   int max=0,imax=0,sum=0,warnings=0,lastFrame=0;
   for(int i=0;i<steps.Count;i++){
    var row=focus[i];int actual=(adjusted?steps[i]:row["retimed"])["at"].I();
    if(actual<=lastFrame||actual>copy["duration"].I()*60||row["candidate"]?["at"].I()!=row["frame"].I())throw Invalid();
    lastFrame=actual;
    int distance=Math.Abs(actual-row["frame"].I());
    sum+=distance;
    if(distance>max){max=distance;imax=i+1;}
    if(distance>Math.Max(12,Math.Ceiling(row["windowMs"].I()*.06)))warnings++;
   }
   if(metrics["max"].I(-1)!=max||metrics["maxStep"].I(-1)!=imax||metrics["warnings"].I(-1)!=warnings||
      metrics["total"].I(-1)!=sum)throw Invalid();
  }
  Metrics(before,false);Metrics(after,true);
  if(after["max"].I()>=before["max"].I()||after["warnings"].I()>before["warnings"].I()||
     after["total"].I()>before["total"].I())throw Invalid();
  string title=original["title"].Str();
  if(title.Length>48)title=title[..(char.IsHighSurrogate(title[47])?47:48)];
  copy["title"]=title+" · 微调起手试验"+(worse>0?"·有退化":passed<peers.Count||after["warnings"].I()>0?"·待核对":"");
  return copy;
 }
}
