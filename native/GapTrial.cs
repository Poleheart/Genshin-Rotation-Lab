namespace Rotation;

// Each address identifies a request in the original plan, including the auto-swap
// generated for a row. The engine's seq is local to one simulation only.
readonly record struct GapSpot(int Index,int Cycle=1,int Repeat=1,bool Auto=false){
 internal static GapSpot Read(J a)=>new(a["index"].I(-1),a["cycle"].I(1),a["repeat"].I(1),a["auto"].Yes());
 public override string ToString()=>"第 "+(Index+1)+" 步"+(Cycle>1?" · 第 "+Cycle+" 轮":"")+
  (Repeat>1?" · 第 "+Repeat+" 次":"")+(Auto?" · 自动切换":"");
}

sealed record GapRequest(GapSpot Spot,string Key,int Actor,int Request,int Start,int Blocked,int Hits,int Misses,
 int Auras,bool Cancelled,string State,string Reason,bool After=false,GapBand[] Holds=null,GapTouch[] Targets=null){
 internal static GapRequest Read(J a)=>new(GapSpot.Read(a),a["key"].Str(),a["actor"].I(-1),
  a["requested"].I(-1),a["start"].I(-1),a["blocked"].I(),a["hits"].I(),a["misses"].I(),
  a["applications"].I(),a["cancelled"]!=null,a["state"].Str(),a["reason"].Str() is { Length:>0 } text?text:
  string.Join("、",(a["waits"] as Arr??[]).Where(w=>w["code"].Str() is not ("animation" or "entry" or "delay" or "swap" or "queue")).Select(w=>w["reason"].Str()).Distinct()),a["after"].Yes(),
  (a["waits"] as Arr??[]).Where(w=>w["code"].Str() is not ("animation" or "entry" or "delay" or "swap" or "queue"))
   .Select(w=>new GapBand(w["from"].I(),w["to"].I(),w["reason"].Str(),false)).ToArray());
}

readonly record struct GapHit(int Frame,int Who,string Source,string Element,string Reaction,bool Crit,string Target,double Damage){
 internal static GapHit Read(J h)=>new(h[0].I(),h[1].I(),h[2].Str(),h[3].Str(),h[4].Str(),h[5].Yes(),h[6].Str(),h[7].D());
 public override string ToString()=>$"F{Frame}  队员{Who+1}  {Source}  #{Target}  {Element} {Reaction}  {(Crit?"暴击 ":"")}{F(Damage,1)}";
}

sealed record GapSample(long Seed,double Dps,double Seconds,GapRequest[] Actions,GapHit[] Hits,int Owner,int Explicit=0){
 internal static GapSample Read(long seed,J data,GapSpot spot,J plan){
  if(data?["why"]?["actions"] is not Arr actions||data["hits"] is not Arr hits||data["frames"] is not Arr frames||
   frames.Count==0||data["iterations"].I()!=1||data["seconds"].D()<=0||data["dps"].D(-1)<0)
    throw new InvalidDataException("复测缺少单次样本的完整动作判定。请检查配套引擎。");
  var rows=GapTouch.Attach(actions,data["why"]["contacts"] as Arr);
  if(data["why"]["aligned"]?.Yes()==false||rows.Any(x=>x.Spot.Index<0))throw new InvalidDataException("该样本的输入顺序无法与动作表逐一配对。");
  var selected=rows.FirstOrDefault(a=>a.Spot==spot&&!a.After);
  int owner=selected==null?-1:frames.At(selected.Request).At(0).I(-1);
  int end=data["why"]["end"].I(frames.Count-1);
  int manual=rows.Where(t=>t.Key=="wait"&&t.Start>=0).Sum(t=>Math.Min(Math.Max(0,end-t.Start),plan["steps"].At(t.Spot.Index)?["times"].I()??0));
  return new(seed,data["dps"].D(),data["seconds"].D(),rows,hits.Select(GapHit.Read).ToArray(),owner,manual);
 }
 internal GapRequest Find(GapSpot spot)=>Actions.FirstOrDefault(a=>a.Spot==spot&&!a.After);
 internal int TotalWait=>Explicit+Actions.Sum(a=>a.Blocked);
 internal ComparisonPoint FirstHit(GapSample b){
  for(int i=0;i<Math.Max(Hits.Length,b.Hits.Length);i++){
   var x=i<Hits.Length?(GapHit?)Hits[i]:null;
   var y=i<b.Hits.Length?(GapHit?)b.Hits[i]:null;
   if(x!=y)return new(Math.Min(x?.Frame??int.MaxValue,y?.Frame??int.MaxValue),"逐击",x?.ToString()??"无",y?.ToString()??"无");
  }
  return new(-1,"逐击","","");
 }
}

// Original requests are matched by row, cycle, repetition, implicit switch,
// character and action. A split row shifts only repetitions from the insertion on.
sealed record GapPatch(string Id,string Label,GapSpot Spot,Arr Commands,int Added=0,int Shorten=0,bool Remove=false,
 bool SwapFirst=false,int Owner=-1){
 internal int First=>Spot.Index+(Split?1:0);
 internal bool Split=>Added>0&&Spot.Repeat>1;
 internal bool Inserted(GapSpot s)=>s.Index>=First&&s.Index<First+Added&&!s.Auto;
 internal GapSpot? Map(GapSpot s){
  if(s.Index<0)return s;
  if(Remove&&s.Index==Spot.Index-1)return null;
  if(s.Index<Spot.Index)return s;
  if(s.Index==Spot.Index){
   if(Split&&s.Repeat<Spot.Repeat)return s;
   if(SwapFirst&&s.Auto)return s;
   if(Split)s=s with{Repeat=s.Repeat-Spot.Repeat+1};
  }
  return s with{Index=s.Index+Added+(Split?1:0)-(Remove?1:0)};
 }
}

sealed record GapPair(long Seed,double Before,double After,int BeforeStart,int AfterStart,int BeforeWait,int AfterWait,
 int TotalBefore,int TotalAfter,int MaxDelay,GapSpot? Delayed,int LostSteps,int LostHits,int AddedHits,int NewMisses,
 int CountBefore,int CountAfter,int EndsAfterHit,ComparisonPoint FirstHit,string[] Issues,GapDiagram Preview,GapCoverage Coverage){
 internal int Saved=>TotalBefore-TotalAfter;
 internal double Change=>After-Before;
 internal static GapPair Compare(GapSample a,GapSample b,GapPatch patch,int manual,bool includePreview=true){
  if(a.Seed!=b.Seed)throw new InvalidDataException("原轴与候选的种子不一致。");
  var spot=patch.Spot;var first=a.Find(spot);var target=b.Find(patch.Map(spot).Value);
  var issues=new List<string>();
  void Issue(string s){if(issues.Count<6&&!issues.Contains(s))issues.Add(s);}
  var coverage=new GapCoverage();
  int delay=0,lostSteps=0,misses=0,ended=0;
  GapSpot? late=null;
  if(Math.Abs(a.Seconds-b.Seconds)>.0001)Issue("两边的结算时长不同");
  if(first==null||first.Start<0)Issue("原轴未实际施放所选动作");
  else if(first.Blocked<=0&&manual==0)Issue("此样本未出现额外等待");
  if(target==null||target.Start<0)Issue("候选未实际施放所选动作");
  if(patch.Added>0&&first!=null&&(spot.Auto||first.Key=="swap")&&patch.Owner!=a.Owner)
   Issue("换人前的前台角色随样本改变");
  var lookup=b.Actions.Where(t=>t.Spot.Index>=0).GroupBy(t=>(t.Spot,t.Actor,t.Key)).ToDictionary(g=>g.Key,g=>new Queue<GapRequest>(g));
  foreach(var old in a.Actions){
   if(old.Spot.Index<0||patch.Map(old.Spot) is not GapSpot mapped)continue;
   if(!lookup.TryGetValue((mapped,old.Actor,old.Key),out var items)||!items.TryDequeue(out var next)){
    if(old.Start>=0){lostSteps++;coverage.Check(old,null,Issue);Issue(old.Spot+" 未再执行");}
    continue;
   }
   if(old.Start<0)continue;
   if(next.Start<0){
    lostSteps++;coverage.Check(old,null,Issue);
    Issue(old.Spot+" "+(next.Reason!=""?next.Reason:"未能起手"));continue;
   }
   if(next.Cancelled&&!old.Cancelled){
    if(next.Hits+next.Auras>0)ended++;
    else{lostSteps++;Issue(old.Spot+" 提前中断");}
   }
   if(next.Start-old.Start>delay&&old.Key!="wait"){delay=next.Start-old.Start;late=old.Spot;}
   coverage.Check(old,next,Issue);
   if(next.Misses>old.Misses){misses+=next.Misses-old.Misses;Issue(old.Spot+" 未命中增加");}
  }
  int addedHits=0;
  if(patch.Added>0){
   var added=b.Actions.Where(t=>patch.Inserted(t.Spot)).ToArray();
   addedHits=added.Sum(t=>t.Hits);
   misses+=added.Sum(t=>t.Misses);
   if(!added.Any(t=>t.Spot.Cycle==spot.Cycle&&t.Start>=0))Issue("此轮未执行补招");
   ended+=added.Count(t=>t.Cancelled&&t.Hits+t.Auras>0);
   if(added.Any(t=>t.Start<0||t.Cancelled&&t.Hits+t.Auras==0))Issue("补招未完成");
   if(added.Any(t=>t.Misses>0))Issue("补招出现未命中");
   if(addedHits==0)Issue("没有记录到补招的直接命中");
  }
  coverage.Summarize(a,b,Issue);
  return new(a.Seed,a.Dps,b.Dps,first?.Start??-1,target?.Start??-1,first?.Blocked??0,target?.Blocked??0,
   a.TotalWait,b.TotalWait,delay,late,lostSteps,coverage.LostHits,addedHits,misses,
   a.Hits.Length,b.Hits.Length,ended,a.FirstHit(b),issues.ToArray(),includePreview?GapDiagram.From(a,b,patch,manual):null,coverage);
 }
}

sealed class GapCandidate(GapPatch patch){
 internal GapPatch Patch=>patch;
 internal readonly List<GapPair> Pairs=[];
 internal string Failure="";
 internal bool Complete=>Failure==""&&Pairs.Count>0;
 internal double Gain=>Complete?Pairs.Average(p=>p.Change):0;
 internal double Dps=>Complete?Pairs.Average(p=>p.After):0;
 internal double Freed=>Complete?Pairs.Average(p=>p.Saved):0;
 internal int MaxDelay=>Complete?Pairs.Max(p=>p.MaxDelay):0;
 internal int Lower=>Pairs.Count(p=>p.Change<-.00001);
 internal string[] Issues=>Pairs.SelectMany(p=>p.Issues).Distinct().ToArray();
 internal bool Fits(int tolerance)=>Complete&&Issues.Length==0&&MaxDelay<=tolerance;
 internal bool Favor(int tolerance)=>Fits(tolerance)&&Lower==0&&Gain>.00001&&Freed>0;
 internal string Status(int tolerance){
  if(!Complete)return Failure==""?"等待复测":"未完成";
  if(Issues.Length>0)return Issues[0];
  if(MaxDelay>tolerance)return "推迟 "+MaxDelay+" 帧";
  if(Gain<=.00001)return "秒伤未提高";
  if(Lower>0)return Lower+" 次秒伤下降";
  if(Freed<=0)return "总等待未减少";
  return Pairs.Count==1?"单次较高":"符合条件";
 }
}

sealed record GapReport(GapSpot Spot,string Reason,long Seed,int Manual,List<GapSample> Originals,List<GapCandidate> Options){
 internal double Base=>Originals.Average(b=>b.Dps);
 internal GapCandidate Best(int tolerance)=>Options.Where(x=>x.Pairs.Count==Originals.Count&&x.Favor(tolerance))
  .OrderByDescending(x=>x.Gain).ThenBy(x=>x.MaxDelay).ThenByDescending(x=>x.Freed).FirstOrDefault();
}
