namespace Rotation;

// Measurements are made on the decoded presentation clock. No reference
// rotation, keyboard log or simulator result is available to this tracker.
internal sealed class BattleVideoTrace {
 internal readonly record struct Point(BattleVideoHud.Sample Hud,int Pink,int Arc,int Total,BattleVideoLunar.Gauge Gauge=default){
  internal int Ms=>Hud.Ms;
  internal int Slot=>Hud.Slot;
  internal BattleVideoHud.Icon E=>Hud.E;
 }
 internal sealed record Pulse(int Ms,int Slot,int Amount,int Window) {
  internal bool Claimed;
 }
 readonly List<Point> samples=new();
 readonly List<BattleVideoHud.Sample> coarse=new();
 readonly List<BattleVideoKeys.Choices> buttons=new();
 readonly int size,start;
 readonly bool keys;
 readonly string[] party;
 int next;
 BattleVideoNumbers floating;
 readonly BattleVideoClock clock=new();
 readonly BattleVideoLog log=new();
 readonly BattleVideoTotals totals=new();
 readonly BattleVideoViewport viewport=new();
 internal BattleVideoTrace(int teamSize,int from,bool readButtons,string[] ids=null){
  size=teamSize;next=start=from;keys=readButtons;party=ids;
 }
 internal void Read(BattleVideoReader.Frame f){
  f=viewport.Locate(f,size);
  log.Observe(f);
  if(keys)buttons.Add(BattleVideoKeys.Observe(f));
  var h=BattleVideoHud.Observe(f,size);
  bool lunar=h.Slot>0&&(party==null||h.Slot<=party.Length&&party[h.Slot-1] is "nefer" or "lauma");
  var p=h.Slot>0?new Point(h,BattleVideoMotion.Pink(f),BattleVideoMotion.Arc(f),
   BattleVideoMeter.Visible(f,h.Slot)?BattleVideoMeter.Damage(f,h.Slot):-1,
   lunar?BattleVideoLunar.Observe(f,size):default):new Point(h,0,0,-1);
  samples.Add(p);
  // Do not turn off an independent signal after one plausible counter.
  // It can corroborate the last frame before a burst or a hidden table.
  if(p.Slot>0)(floating??=new BattleVideoNumbers()).Observe(f);
  if(f.Ms<next)return;
  next=start+((f.Ms-start)/67+1)*67;
  if(p.Slot>0)clock.Observe(f);
  totals.Observe(f,size,p.Slot,p.Total);
  coarse.Add(h);
 }
 internal static List<Pulse> ReadPulses(IReadOnlyList<Point> stream){
  // Two independent samples must agree on a new total. Never subtract
  // counters across a cut, an obscured display, a reset or a party switch.
  var result=new List<Pulse>();
  int previous=-1,known=-1,first=-1,actor=0,candidate=-1,appeared=-1,last=-1;
  foreach(var p in stream){
   if(p.Slot>0&&p.Slot!=actor){
    actor=p.Slot;previous=known=candidate=-1;
   }
   if(p.Total<0||p.Slot==0)continue;
   if(p.Ms-known>190)previous=-1;
   // A value already confirmed twice is still the same baseline if it
   // reappears just before a change. Do not lose it after a brief glare.
   if(p.Total==previous){
    candidate=previous;last=known=p.Ms;first=appeared;
    continue;
   }
   if(p.Total!=candidate||p.Ms-last>85){
    first=p.Ms;candidate=p.Total;
   }
   last=p.Ms;
   if(p.Ms-first<15)continue;
   if(previous>=0&&previous<candidate&&first>known&&first-appeared>=45&&first-known<=160)
    result.Add(new(first,p.Slot,candidate-previous,first-known));
   if(previous!=candidate)appeared=first;
   previous=candidate;known=p.Ms;
  }
  return result;
 }
 static int Ms(Obj e)=>e["ms"].GetValue<int>();
 static int Slot(Obj e)=>e["slot"]?.GetValue<int>()??0;
 static string Kind(Obj e)=>e["kind"].ToString();
 static string Key(Obj e)=>e["key"].ToString();
 static Obj Event(int ms,int slot,string key,string kind,string note,string confidence="medium")=>
  new(){["ms"]=ms,["slot"]=slot,["key"]=key,["kind"]=kind,["note"]=note,["source"]="hud",["confidence"]=confidence};
 static bool Active(Obj e)=>Kind(e)=="active";
 static bool Skill(Obj e)=>Key(e)=="skill"&&Kind(e) is "cast" or "cooldown";
 static int Until(List<Obj> list,int ms,int limit)=>
  list.Where(e=>Ms(e)>ms&&(Active(e)||Kind(e)=="gap")).Select(Ms).DefaultIfEmpty(limit).Min();
 // Refine a coarse transition only within the contiguous part of that
 // party member's HUD. An unknown frame cannot move a marker earlier.
 void Refine(List<Obj> list){
  int index=0;
  foreach(var e in list){
   int ms=Ms(e);
   while(index<samples.Count&&samples[index].Ms<ms)index++;
   if(index==0||index>=samples.Count)continue;
   var f=samples[index];
   bool Same(Point p)=>p.Slot==Slot(e)&&p.Slot!=0;
   bool Visible(Point p)=>Kind(e) switch{
    "active"=>Same(p),
    "ready"=>Same(p)&&p.E.Lit&&p.E.Saturated>45,
    "gap"=>p.Slot==0,
    "cast" when Key(e)=="burst"=>p.Slot==0,
    "cooldown" when Key(e)=="burst"=>Same(p)&&p.Hud.Q.Digit,
    _=>Key(e)=="skill"&&f.E.White<=2&&Same(p)&&p.E.White<=2
   };
   int j=index;
   while(j>0&&ms-samples[j-1].Ms<=100&&Visible(samples[j-1]))j--;
   e["ms"]=samples[j].Ms;
   if(j>0)e["windowMs"]=Math.Clamp(samples[j].Ms-samples[j-1].Ms,1,1000);
  }
 }
 // At half resolution the pale leading ring can fall below the strong
 // threshold. Only reclassify an existing low-confidence HUD observation
 // after a verified switch and a sustained change of the centre glyph.
 internal static void StanceAfterSwap(List<Obj> list,IReadOnlyList<Point> samples,Func<int,string> id){
  foreach(var hint in list.Where(e=>Skill(e)&&Kind(e)=="cast"&&e["confidence"]?.ToString()=="low"
   &&e["cue"]==null&&e["source"]?.ToString()=="hud"&&id(Slot(e))=="anastasya")){
   int slot=Slot(hint),mark=Ms(hint);
   var swap=list.FindLast(e=>Active(e)&&Slot(e)==slot&&mark-Ms(e) is >=90 and <=370);
   if(swap==null)continue;
   int entered=Ms(swap);
   if(list.Any(e=>e!=hint&&e!=swap&&Ms(e)>=entered&&Ms(e)<=mark+115&&
    (Active(e)||Skill(e)||Key(e)=="burst"||Kind(e)=="gap")))continue;
   int i=0;
   while(i<samples.Count&&samples[i].Ms<entered)i++;
   if(i==0||i>=samples.Count||samples[i].Ms!=entered||samples[i-1].Slot==slot||
      samples[i-1].Slot<=0||entered-samples[i-1].Ms>50)continue;
   int until=i;
   while(until<samples.Count&&samples[until].Slot==slot&&samples[until].Ms-entered<=75&&samples[until].Pink<16)until++;
   if(until>=samples.Count||samples[until].Ms-entered>75)continue;
   int start=samples[until].Ms,bright=until;
   bool Same(int k)=>k<samples.Count&&samples[k].Slot==slot&&samples[k].Ms-samples[k-1].Ms is >0 and <=50;
   while(Same(bright)&&samples[bright].Pink>=16&&samples[bright].E.White is >=8 and <=19&&
    samples[bright].E.Saturated<12&&samples[bright].Ms-start<310)bright++;
   if(!Same(bright)||bright-until<3||samples[bright].Ms-start is <90 or >300||
      Math.Abs(samples[bright].Ms-mark)>90||samples[bright].Pink<21||
      samples[bright].E.White-samples[bright-1].E.White<6||samples[bright].E.Center-samples[bright-1].E.Center<7)continue;
   int j=bright;
   while(Same(j)&&samples[j].E.White is >=21 and <=39&&samples[j].E.Saturated<22&&samples[j].Ms-samples[bright].Ms<=210)j++;
   if(j-bright<4||samples[j-1].Ms-samples[bright].Ms<83||samples[j-1].Pink>=16)continue;
   hint["ms"]=start;hint["windowMs"]=start-samples[until-1].Ms;
   hint["cue"]="stance";hint["hold"]=true;hint["confidence"]="medium";
   hint["note"]="切人后战技外圈由浅变亮，中心图案持续切换。按长按姿态试排，无法读出实际按住时间。";
  }
 }
 void Stance(List<Obj> list,Func<int,string> id){
  // A downscaled icon may miss the coarse brightness threshold entirely.
  // Check sustained changes around the ring at presentation frame rate.
  static bool Ring(Point p)=>p.Slot>0&&p.Pink>=21;
  for(int i=1;i<samples.Count;i++){
   var p=samples[i];
   if(!Ring(p)||id(p.Slot)!="anastasya"||Ring(samples[i-1]))continue;
   int j=i;
   while(j+1<samples.Count&&Ring(samples[j+1])&&samples[j+1].Slot==p.Slot&&samples[j+1].Ms-samples[j].Ms<=65)j++;
   if(j-i<2||samples[j].Ms-p.Ms is <65 or >350)continue;
   int before=0,after=0;
   for(int a=i-1;a>=0&&p.Ms-samples[a].Ms<=160&&samples[a].Slot==p.Slot;a--)
    if(samples[a].E.White is >=8 and <=19)before++;
   for(int b=j+1;b<samples.Count&&samples[b].Ms-samples[j].Ms<=240&&samples[b].Slot==p.Slot;b++)
    if(samples[b].E.White is >=21 and <=39&&samples[b].E.Saturated<22)after++;
   if(after<3)continue;
   // The party marker can settle just one frame before the ring lights.
   // In this narrow case require the same untransformed icon *inside*
   // the ring as well. Never borrow the previous party member's frames.
   if(before<2){
    if(before!=1||!list.Any(x=>Active(x)&&Slot(x)==p.Slot&&p.Ms-Ms(x) is >=0 and <=75))continue;
    int initial=0;
    for(int a=i;a<=j&&samples[a].Ms-p.Ms<=125&&samples[a].E.White is >=8 and <=19;a++)initial++;
    if(initial<2||samples[j].E.White<21)continue;
   }
   var nearby=list.Find(x=>Skill(x)&&Slot(x)==p.Slot&&Math.Abs(Ms(x)-p.Ms)<395);
   if(nearby!=null&&nearby["confidence"].ToString()!="low")continue;
   var e=nearby??Event(p.Ms,p.Slot,"skill","cast","");
   e["ms"]=p.Ms;e["cue"]="stance";e["hold"]=true;e["confidence"]="medium";
   e["windowMs"]=Math.Clamp(p.Ms-samples[i-1].Ms,1,1000);
   e["note"]="战技外圈连续亮起，随后图案切换。按长按姿态试排，无法读出实际按住时间。";
   if(nearby==null)list.Add(e);
  }
  // A white opening flash can span an entire 30 Hz frame before colour
  // returns. Confirm the sustained lit state before adding the leading edge.
  foreach(var burst in list.Where(e=>Kind(e)=="cast"&&Key(e)=="burst"&&id(Slot(e))=="anastasya").ToArray()){
   int slot=Slot(burst),ms=Ms(burst),end=Math.Min(ms+16000,Until(list,ms,ms+16000));
   for(int i=2;i<samples.Count&&samples[i].Ms<end;i++){
    var p=samples[i];
    if(p.Ms<=ms||p.Slot!=slot||!p.E.Lit||
       samples[i-1].Slot!=slot||samples[i-2].Slot!=slot||samples[i-1].E.White>2||samples[i-2].E.White>2||
       p.Ms-samples[i-2].Ms>110)continue;
    int bright=0;
    for(int j=i;j<samples.Count&&samples[j].Ms<=p.Ms+260&&samples[j].Ms<end;j++){
     var q=samples[j];
     if(q.Slot!=slot||!q.E.Lit)break;
     if(q.E.Saturated>45)bright++;
    }
    if(bright<3||list.Any(e=>Kind(e)=="ready"&&Slot(e)==slot&&Math.Abs(Ms(e)-p.Ms)<350))continue;
    var e=Event(p.Ms,slot,"skill","ready","图标先变白再恢复颜色，不能据此推定按键。");
    e["windowMs"]=Math.Clamp(p.Ms-samples[i-1].Ms,1,1000);list.Add(e);
   }
  }
 }
 void Recast(List<Obj> list,List<Pulse> hits,Func<int,string> id){
  foreach(var first in list.Where(e=>Skill(e)&&Kind(e)=="cooldown"&&id(Slot(e))=="odette").ToArray()){
   int ms=Ms(first),slot=Slot(first),end=Until(list,ms,ms+2700);
   if(list.Any(e=>Skill(e)&&Slot(e)==slot&&Ms(e)>ms&&Ms(e)<Math.Min(end,ms+1800)))continue;
   int j=samples.FindIndex(p=>p.Ms>=ms+420&&p.Ms<Math.Min(end,ms+1800)&&p.Slot==slot&&p.E.Digit);
   if(j<0||j+2>=samples.Count||!samples[j+1].E.Digit||!samples[j+2].E.Digit)continue;
   int time=samples[j].Ms;
   bool relit=samples.Any(p=>p.Slot==slot&&p.Ms>=time-240&&p.Ms<time&&p.E.Lit);
   var volley=hits.Where(h=>h.Slot==slot&&h.Ms>=time+70&&h.Ms<Math.Min(end,time+830)).ToArray();
   bool rapid=volley.Length>=3&&volley[1].Ms-volley[0].Ms is >=90 and <=220&&volley[2].Ms-volley[1].Ms is >=80 and <=215;
   // A transient recast may be visible for less than the coarse HUD
   // sample interval. Require two distinct frost numbers around the onset
   // of continuous cooldown if there is no table or reliable relight.
   bool paired=!relit&&!rapid&&floating?.RecastNumbers(ms,time,end)==true;
   if(!relit&&!rapid&&!paired)continue;
   first["kind"]="cast";first["note"]="战技首次变暗，随后出现二次施放迹象。";
   var second=Event(time,slot,"skill","cooldown",relit?"图标重新亮起后转入持续冷却，候选为二次战技。":paired?"持续冷却前后各有独立冰色飘字，候选为二次战技。":"冷却出现后短时连续三次出伤，候选为二次战技。");
   second["cue"]="recast";second["windowMs"]=Math.Clamp(time-samples[j-1].Ms,1,1000);
   list.Add(second);
  }
 }
 static void Bound(int n){
  if(n>512)throw new InvalidDataException("本段画面中命中与动作超过 512 条，请缩短到一轮战斗。");
 }
 internal static void Edges(List<Obj> list,IReadOnlyList<Point> frames){
  // There is no actor to borrow at a cut. Leave both the lead-in and
  // unfinished tail unassigned, even if the nearest skill looks obvious.
  int start=0,end=frames.Count-1;
  while(start<=end&&frames[start].Slot==0)start++;
  if(start>end)return;
  while(end>start&&frames[end].Slot==0)end--;
  void Gap(int ms,int until,string name){
   if(until-ms<=700)return;
   list.Add(new Obj{["ms"]=ms,["untilMs"]=until,["key"]="unknown",["kind"]="gap",["source"]="hud",["confidence"]="low",
    ["note"]=name+"看不到队伍栏，至 "+until+" ms。请检查裁切、特写或转场。"});
  }
  Gap(frames[0].Ms,frames[start].Ms,"片头");
  if(end+1<frames.Count)Gap(frames[end+1].Ms,frames[^1].Ms,"片尾");
 }
 // Preserve short blackouts that disappear between two coarse samples
 // of the same actor. Never turn the hidden interval into an input. A
 // verified burst transition already explains its own cut.
 internal static void Blackouts(List<Obj> list,IReadOnlyList<Point> frames){
  int before=-1;
  for(int i=0;i<frames.Count;i++){
   if(frames[i].Slot<=0)continue;
   int old=before;before=i;
   if(old<0)continue;
   int until=frames[i].Ms,from=old+1<i?frames[old+1].Ms:frames[old].Ms+1;
   if(until-from<240)continue;
   // The coarse edge may have been moved earlier by Refine. Attach
   // the first visible frame as the end without inventing a duration.
   var existing=list.FirstOrDefault(e=>Kind(e)=="gap"&&Ms(e)>=from-85&&Ms(e)<until);
   if(existing!=null){existing["untilMs"]=until;continue;}
   if(list.Any(e=>Key(e)=="burst"&&Kind(e) is "cast" or "cooldown"&&
      Ms(e)>=from-150&&Ms(e)<=until+140))continue;
   bool noSamples=i==old+1;
   if(!noSamples&&until-from>700)continue;
   // Require corroboration on either side. Adjacent transitions and
   // noisy, unrecognisable HUDs are not useful as separate checkpoints.
   if(old==0||i+1>=frames.Count||frames[old-1].Slot!=frames[old].Slot||
     frames[i+1].Slot!=frames[i].Slot||frames[old].Ms-frames[old-1].Ms>90||frames[i+1].Ms-until>90)continue;
   list.Add(new Obj{["ms"]=from,["untilMs"]=until,["key"]="unknown",["kind"]="gap",["source"]="hud",["confidence"]="low",
    ["note"]=(noSamples?"解码时间不连续":"短时看不到前台标志")+"，约 "+(until-from)+" ms。请检查是否切镜、掉帧或遮挡。"});
  }
 }
 // At capacity retain every action, attempted input, gap and assigned hit.
 // Subsample only unassigned observations, across the entire clip. Keep
 // room for manual edits when a two-minute overlay is very dense.
 internal static int FitEvidence(List<Obj> events){
  if(events.Count<=512)return 0;
  var other=events.Where(e=>Kind(e)=="damage"&&Key(e)=="unknown"&&
   e["source"]?.ToString() is "meter" or "floating").OrderBy(Ms).ToArray();
  int required=events.Count-other.Length;
  Bound(required);
  int keep=Math.Max(0,504-required);
  var omit=other.ToHashSet();
  for(int i=0;i<keep;i++)omit.Remove(other[(int)((2L*i+1)*other.Length/(2L*keep))]);
  return events.RemoveAll(omit.Contains);
 }
 internal BattleVideoHud.Scan Finish(string[] ids=null){
  if(coarse.Count==0)throw new InvalidDataException("未发现可读的画面。");
  ids??=party;
  string Id(int slot)=>ids!=null&&slot>=1&&slot<=ids.Length?ids[slot-1]:"";
  var hud=BattleVideoHud.Detect(coarse);
  var list=hud.OfType<Obj>().ToList();
  var hits=ReadPulses(samples);
  Refine(list);BattleVideoLunar.QuickBursts(list,samples,Id);
  Blackouts(list,samples);
  Stance(list,Id);StanceAfterSwap(list,samples,Id);Recast(list,hits,Id);
  list.Sort((a,b)=>Ms(a).CompareTo(Ms(b)));
  hud.Clear();
  foreach(var e in list)hud.Add(e);
  int inputs=0;string layout="";
  if(keys)(hud,inputs)=BattleVideoKeys.Combine(hud,BattleVideoKeys.Select(buttons,out layout),size);
  list=hud.OfType<Obj>().ToList();
  var labels=floating?.Labels();
  BattleVideoLunar.Detect(list,samples,hits,Id,inputs>0,labels);
  list.Sort((a,b)=>Ms(a).CompareTo(Ms(b)));
  BattleVideoMotion.Dashes(list,samples,inputs>0,Id);
  if(inputs==0)BattleVideoLunar.Combos(list,samples,hits,labels);
  Bound(list.Count);
  BattleVideoStrikes.Resolve(list,hits,inputs>0,Id);
  if(inputs==0&&hits.Count==0)BattleVideoPatterns.Offer(list,samples,labels,Id);
  int skipped=floating?.Resolve(list,inputs>0,Id,hits.Count>0,labels)??0;
  int cursor=0;
  foreach(var marker in list.Where(e=>Kind(e)=="damage"&&e["source"].ToString()=="floating").OrderBy(Ms)){
   while(cursor+1<samples.Count&&samples[cursor].Ms<Ms(marker))cursor++;
   if(cursor>0)marker["windowMs"]=Math.Clamp(samples[cursor].Ms-samples[cursor-1].Ms,1,1000);
  }
  Edges(list,samples);
  skipped+=FitEvidence(list);
  hud.Clear();
  // At 30 Hz the first active marker and its E cooldown may occupy
  // the same decoded frame. Preserve the timestamp and the party order.
  foreach(var e in list.OrderBy(Ms).ThenBy(e=>inputs==0&&Kind(e)=="active"?0:1))hud.Add(e);
  return new(hud,coarse.Count,coarse.Count(f=>f.Hud&&f.Slot>0),coarse[0].Ms,coarse[^1].Ms,inputs,skipped,clock.Finish(),
   viewport.ContentWidth,viewport.ContentHeight,totals.Finish(),layout,log.Finish());
 }
}
