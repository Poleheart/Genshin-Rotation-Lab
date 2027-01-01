namespace Rotation;
using System.Text.Json;
using Label=Rotation.BattleVideoNumbers.Label;

// The normal-attack catalog is the same one used by the blueprint editor.
// A relative damage ratio cancels fixed gear, enemy defence and either
// all-critical or all-noncritical hits. A mixed sequence is left unresolved.
internal static class BattleVideoPatterns {
 sealed record Hit(string Element,int At,int Delay,double[] Rate);
 sealed record Step(int Length,Dictionary<string,int> Frames,Hit[] Hits);
 sealed record Combo(Step[] Steps);
 internal sealed record Stage(int Delay,int Next,double Rate,int Contacts);
 internal sealed record Pattern(string Element,int Style,Stage[] Stages);
 static readonly Lazy<Dictionary<string,Pattern>> table=new(Load);
 internal static Pattern Find(string id)=>string.IsNullOrEmpty(id)?null:table.Value.GetValueOrDefault(id);
 static Dictionary<string,Pattern> Load(){
  var result=new Dictionary<string,Pattern>(StringComparer.Ordinal);
  using var stream=typeof(BattleVideoPatterns).Assembly.GetManifestResourceStream("Rotation.AtomicNormals.json");
  if(stream==null)return result;
  var catalog=JsonSerializer.Deserialize<Dictionary<string,Combo>>(stream);
  foreach(var (id,combo) in catalog){
   var stages=new List<Stage>();
   string element=null;
   foreach(var step in combo.Steps){
    if(step.Hits is not {Length:>0})break;
    var h=step.Hits.MinBy(x=>x.At+x.Delay);
    element??=h.Element;
    if(h.Element!=element||h.Rate is not {Length:>0}||h.Rate[0]<=0||h.At+h.Delay<=0)break;
    int next=step.Frames?.GetValueOrDefault("attack",step.Length)??step.Length;
    if(next<=0)break;
    stages.Add(new(h.At+h.Delay,next,h.Rate[0],step.Hits.Length));
   }
   if(stages.Count==0||stages.Count!=combo.Steps.Length)continue;
   // The current palette cannot safely distinguish Anemo from pale
   // reaction labels. Keep its timing data, never match an unknown color.
   int color=element switch{"physical"=>3,"cryo"=>1,"electro"=>2,"pyro"=>4,
    "hydro"=>5,"geo"=>7,"dendro"=>8,_=>-1};
   result[id]=new(element,color,stages.ToArray());
  }
  return result;
 }
 internal static int Ms(int frames)=>(int)Math.Round(frames*1000d/60);
 // All stages must have independent, stable tracks. Within an attack
 // only its first hit is considered. Secondary hits cannot imply new A's.
 internal static IEnumerable<Label[]> Chains(Pattern pattern,IReadOnlyList<Label> labels,int start,int end){
  if(pattern==null||pattern.Style<0||pattern.Stages.Length<3||end<=start)yield break;
  var a=labels.Where(x=>x.Ms>=start&&x.Ms<end&&x.Style==pattern.Style&&x.Frames>=2&&x.Value>0)
   .OrderBy(x=>x.Ms).ToArray();
  var steps=pattern.Stages;
  if(a.Length<steps.Length)yield break;
  for(int i=0;i<=a.Length-steps.Length;i++){
   var chain=new Label[steps.Length];
   chain[0]=a[i];
   int elapsed=0;
   for(int j=1;j<steps.Length;j++){
    int gap=Ms(steps[j-1].Next+steps[j].Delay-steps[j-1].Delay);
    if(gap<100||gap>1800)break;
    elapsed+=gap;
    int target=chain[j-1].Ms+gap;
    int tolerance=Math.Clamp(gap/5+135,150,245);
    double amount=a[i].Value*steps[j].Rate/steps[0].Rate;
    Label match=null;
    for(int k=i+1;k<a.Length&&a[k].Ms<=target+tolerance;k++){
     var mark=a[k];
     if(mark.Ms-chain[j-1].Ms<110||mark.Ms<target-tolerance||
        Math.Abs(mark.Ms-a[i].Ms-elapsed)>240+55*j||
        Math.Abs(mark.Value-amount)>Math.Max(2,amount*.024))continue;
     if(match!=null){match=null;break;}
     match=mark;
    }
    if(match==null)break;
    chain[j]=match;
   }
   if(chain[^1]!=null)yield return chain;
  }
 }
 // General suggestions are opt-in, even if every ratio matched. A
 // background attack, a second enemy or an infusion can share a color.
 // Split at every missing slot, never fill in an interrupted combo.
 // A short sequence can be reviewed only when a different, observed
 // action closes it. A cut, the end of a clip or a missing digit is never
 // enough to decide that a player stopped attacking.
 static IEnumerable<Label[]> Stopped(Pattern pattern,IReadOnlyList<Label> labels,
  IReadOnlyList<Obj> events,int slot,int start,int end){
  var stages=pattern.Stages;
  if(stages.Length<4)yield break;
  foreach(var e in events){
   int at=e["ms"].GetValue<int>();
   if(at<start+360||at>end+90||e["confidence"]?.ToString()=="low"||e["slot"]==null)continue;
   string key=e["key"].ToString(),kind=e["kind"].ToString();
   bool swap=key=="swap"&&kind=="active"&&e["slot"].GetValue<int>()!=slot;
   bool same=e["slot"].GetValue<int>()==slot;
   if(!swap&&!(same&&((key is "skill" or "burst")&&(kind is "cast" or "cooldown")||
      key=="dash"&&kind=="estimate"&&e["cue"]?.ToString()=="stamina")))continue;
   if(at>end&&!swap)continue;
   for(int length=stages.Length-1;length>=3;length--){
    // Additional hits within one action have no independent input evidence.
    if(stages.Take(length).Any(p=>p.Contacts!=1))continue;
    var prefix=pattern with{Stages=stages[..length]};
    int following=Ms(stages[length-1].Next+stages[length].Delay-stages[length-1].Delay);
    if(following<200)continue;
    foreach(var marks in Chains(prefix,labels,start,Math.Min(end,at))){
     int last=marks[^1].Ms;
     if(at-last<75||at-last>Math.Min(640,following-70)||marks.Any(m=>m.Frames<3))continue;
     // Reject a competing track in the sequence or the following beat.
     // The previous projectile may still have landed after switching.
     if(labels.Any(l=>l.Style==pattern.Style&&l.Frames>=2&&l.Ms>=marks[0].Ms-70&&
        l.Ms<=last+following+125&&!marks.Contains(l)))continue;
     // Several characters have almost identical ratios at different
     // stages. A suffix must not be labelled as a fresh first attack.
     bool ambiguous=false;
     for(int offset=1;offset+length<=stages.Length;offset++){
      if(Enumerable.Range(1,length-1).All(k=>{
       double rate=marks[0].Value*stages[offset+k].Rate/stages[offset].Rate;
       return Math.Abs(marks[k].Value-rate)<=Math.Max(2,rate*.035);
      })){ambiguous=true;break;}
     }
     if(!ambiguous)yield return marks;
    }
   }
  }
 }
 internal static void Offer(List<Obj> events,List<BattleVideoTrace.Point> frames,
  IReadOnlyList<Label> labels,Func<int,string> id){
  if(labels==null||labels.Count<3)return;
  int i=0;
  while(i<frames.Count){
   var active=frames[i++];
   if(active.Slot<=0)continue;
   while(i<frames.Count&&frames[i].Slot==active.Slot&&frames[i].Ms-frames[i-1].Ms<=90)i++;
   int end=frames[i-1].Ms+1;
   if(end-active.Ms<450)continue;
   var pattern=Find(id(active.Slot));
   if(pattern==null||pattern.Style<0||pattern.Stages.Length is <3 or >6)continue;
   var groups=Chains(pattern,labels,active.Ms,end)
    .Concat(Stopped(pattern,labels,events,active.Slot,active.Ms,end))
    .DistinctBy(c=>(c[0].Ms,c[^1].Ms,c.Length)).ToArray();
   foreach(var chain in groups){
    if(groups.Any(other=>other!=chain&&other[0].Ms<=chain[^1].Ms&&other[^1].Ms>=chain[0].Ms))continue;
    int[] times=chain.Select((m,k)=>m.Ms-Ms(pattern.Stages[k].Delay)).ToArray();
    if(times[0]<active.Ms||times.Where((time,k)=>k>0&&time-times[k-1]<90).Any())continue;
    if(events.Any(e=>{
     int at=e["ms"].GetValue<int>();
     if(at<active.Ms||at>chain[^1].Ms+70)return false;
     string kind=e["kind"].ToString(),cue=e["cue"]?.ToString();
     if(kind is "damage" or "ready" or "active")return false;
     if(cue is "stance" or "shadow" or "phantasm"||cue?.StartsWith("dance")==true)return true;
     return at>=times[0]-160;
    }))continue;
    // Never displace primary actions when nearing the observation limit.
    if(events.Count+chain.Length>488)return;
    for(int k=0;k<chain.Length;k++){
     var mark=chain[k];
     events.Add(new Obj{["kind"]="estimate",["key"]="attack",["source"]="floating",
      ["cue"]="normal"+(k+1),["slot"]=active.Slot,["confidence"]="low",["ms"]=times[k],
      ["observedMs"]=mark.Ms,["windowMs"]=250,
      ["note"]=(chain.Length<pattern.Stages.Length?"转入其他动作前，同色飘字接近前 "+chain.Length+" 段普攻，第 ":
       "同色飘字的间隔和相对大小接近整套普攻，第 ")+(k+1)+" / "+chain.Length+
       " 段约 "+mark.Value+"。可能有后台、附魔或多目标，请回看后再采用。"});
    }
   }
  }
 }
}
