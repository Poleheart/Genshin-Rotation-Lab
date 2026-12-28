namespace Rotation;

// Only request-linked contacts can be guaranteed to come from the original
// action. Position, event index and sequence id may all change after edits.
readonly record struct GapTouch(int Target,int Hits,int Auras){
 internal static GapRequest[] Attach(Arr actions,Arr contacts){
  var map=(contacts??[]).Where(e=>e?["kind"].Str() is "damage" or "aura"&&e["request"].I(-1)>=0&&e["target"].I(-1)>=0)
   .GroupBy(e=>e["request"].I()).ToDictionary(g=>g.Key,g=>g.GroupBy(e=>e["target"].I())
    .OrderBy(t=>t.Key).Select(t=>new GapTouch(t.Key,t.Count(e=>e["kind"].Str()=="damage"),t.Count(e=>e["kind"].Str()=="aura"))).ToArray());
  return actions.Select(a=>{
   var row=GapRequest.Read(a);
   var parts=map.GetValueOrDefault(a["seq"].I(-1))??[];
   // Older reports may omit targets. Never treat a partial set as complete.
   if(parts.Sum(p=>p.Hits)!=row.Hits||parts.Sum(p=>p.Auras)!=row.Auras)return row;
   return row with{Targets=parts};
  }).ToArray();
 }
}

readonly record struct GapLoss(GapSpot Spot,int Target,int Hits,int Auras){
 internal string Summary=>Spot+" · 目标 #"+Target+" 少了 "+
  (Hits==0?"":Hits+" 次命中")+(Hits>0&&Auras>0?" 和 ":"")+(Auras==0?"":Auras+" 次单独附着");
}

readonly record struct GapTargetTotal(int Target,int BeforeHits,int AfterHits,double BeforeDamage,double AfterDamage);

sealed class GapCoverage {
 // Reactions and some off-field hits lack an action request. Include them in
 // whole-fight target totals without assigning them to a made-up input.
 internal GapTargetTotal[] Targets {get;private set;}=[];
 internal int LinkedBefore {get;private set;}
 internal int LinkedAfter {get;private set;}
 internal void Summarize(GapSample before,GapSample after,Action<string> issue){
  LinkedBefore=before.Actions.Sum(r=>r.Hits);LinkedAfter=after.Actions.Sum(r=>r.Hits);
  static Dictionary<int,(int Hits,double Damage)> ByTarget(GapSample sample){
   var result=new Dictionary<int,(int,double)>();
   foreach(var h in sample.Hits){
    if(!int.TryParse(h.Target,out int id)||id<0)continue;
    var (hits,amount)=result.GetValueOrDefault(id);
    result[id]=(hits+1,amount+h.Damage);
   }
   return result;
  }
  var a=ByTarget(before);var b=ByTarget(after);
  Targets=a.Keys.Union(b.Keys).Order().Select(id=>{
   var left=a.GetValueOrDefault(id);var right=b.GetValueOrDefault(id);
   if(left.Hits>0&&right.Hits==0)issue($"目标 #{id} 在候选中没有受到任何命中");
   return new GapTargetTotal(id,left.Hits,right.Hits,left.Damage,right.Damage);
  }).ToArray();
 }

 internal int LostHits {get;private set;}
 internal int LostAuras {get;private set;}
 internal int Count {get;private set;}
 internal bool TotalsOnly {get;private set;}
 internal List<GapLoss> Examples {get;}=[];
 internal void Check(GapRequest before,GapRequest after,Action<string> issue){
  if(before.Hits+before.Auras==0)return;
  if(before.Targets==null||after is {Targets:null}){
   TotalsOnly=true;
   int hits=Math.Max(0,before.Hits-(after?.Hits??0)),auras=Math.Max(0,before.Auras-(after?.Auras??0));
   LostHits+=hits;LostAuras+=auras;
   if(hits>0)issue(before.Spot+" 少 "+hits+" 次关联命中");
   if(auras>0)issue(before.Spot+" 单独附着次数减少");
   return;
  }
  foreach(var prior in before.Targets){
   var next=after?.Targets.FirstOrDefault(t=>t.Target==prior.Target)??default;
   int hits=Math.Max(0,prior.Hits-next.Hits),auras=Math.Max(0,prior.Auras-next.Auras);
   if(hits+auras==0)continue;
   Count++;LostHits+=hits;LostAuras+=auras;
   if(Examples.Count<6){
    var item=new GapLoss(before.Spot,prior.Target,hits,auras);
    Examples.Add(item);issue(item.Summary);
   }
  }
 }
}
