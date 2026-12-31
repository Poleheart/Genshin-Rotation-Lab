namespace Rotation;

// The clock of an expanding damage number usually trails combat. It can
// justify a motion hypothesis, never an input timestamp or a trial setting.
internal sealed partial class BattleVideoNumbers {
 static int Time(Obj e)=>e["ms"].GetValue<int>();
 static int Slot(Obj e)=>e["slot"]?.GetValue<int>()??0;
 static string Kind(Obj e)=>e["kind"].ToString();
 static string Key(Obj e)=>e["key"].ToString();
 // Keep the visible evidence for suggested actions before distributing
 // the remaining budget over the entire recording, including its tail.
 internal static IEnumerable<Label> Retain(Label[] marks,int limit,IEnumerable<Obj> events){
  if(marks.Length<=limit)return marks;
  if(limit<=0)return [];
  var preferred=events.Where(e=>e["source"]?.ToString()=="floating"&&e["observedMs"]!=null)
   .Select(e=>e["observedMs"].GetValue<int>()).ToHashSet();
  var saved=marks.Where(m=>preferred.Contains(m.Ms)).ToArray();
  var pool=saved.Length>=limit?saved:marks.Where(m=>!preferred.Contains(m.Ms)).ToArray();
  if(saved.Length>=limit)saved=[];
  int n=limit-saved.Length;
  return saved.Concat(Enumerable.Range(0,n).Select(i=>pool[(int)((2L*i+1)*pool.Length/(2L*n))])).OrderBy(x=>x.Ms);
 }
 internal int Resolve(List<Obj> list,bool buttons,Func<int,string> id,bool meter,List<Label> labels=null){
  labels??=Labels();
  if(labels.Count==0&&tracks.Count==0)return 0;
  var stable=labels.ToHashSet();
  var candidates=labels.Concat(Support(labels)).OrderBy(m=>m.Ms).ToArray();
  var ordered=list.OrderBy(Time).ToArray();
  var claimed=new HashSet<Label>();
  foreach(var begin in ordered.Where(e=>e["cue"]?.ToString()=="stance"&&id(Slot(e))=="anastasya")){
   int actor=Slot(begin),time=Time(begin),end=time+16000;
   var section=ordered.Where(e=>Time(e)>time&&Time(e)<end).TakeWhile(e=>
    Kind(e) is not ("active" or "gap")&&e["cue"]?.ToString()!="stance").ToArray();
   end=Math.Min(end,ordered.Where(e=>Time(e)>time&&(Kind(e) is "active" or "gap"||e["cue"]?.ToString()=="stance"))
      .Select(Time).DefaultIfEmpty(end).Min());
   int start=time+925,stage=0;
   bool burst=false,ready=false,afterDash=false;
   foreach(var e in section){
    int at=Time(e);
    if(Slot(e)!=actor)continue;
    if(Kind(e)=="ready"&&Key(e)=="skill"&&burst){ready=true;continue;}
    if(Key(e)=="dash"&&Kind(e) is "input" or "estimate"&&e["confidence"].ToString()!="low"){
     Segment(at+176);start=at+315;afterDash=true;
    }else if(Key(e)=="burst"&&Kind(e) is "cast" or "cooldown"){
     Segment(at+145,at);start=at+2040;burst=true;stage=0;ready=afterDash=false;
    }else if(Key(e)=="skill"&&Kind(e)=="cast"&&e["confidence"]?.ToString()!="low"){
     Segment(at+185);
     if(e["cue"]?.ToString() is "verdict1" or "verdict2" or "verdict3")
      stage=e["cue"].ToString()[^1]-'0';
     else if(ready&&stage<3){
      e["cue"]="verdict"+(++stage);
      e["note"]="爆发后第 "+stage+" 次强化图标从就绪变暗。请核对施放与状态结束。";
     }
     start=at+(stage switch{2=>820,3=>1680,_=>660});
     ready=afterDash=false;
    }
   }
   Segment(end);
   void Segment(int until,int cut=-1){
    if(buttons||until<=start)return;
    if(afterDash&&cut>start&&cut-start<=710){
     // A very short N1 -> Q can leave exactly one legible frame.
     // Isolate a sharp expanding Cryo label at the cut. A smaller,
     // earlier off-field number does not justify this motion.
     var last=tracks.Where(t=>t.First.Style==0&&cut-t.First.Time is >=0 and <=125&&
       t.First.Time-start>=115&&t.First.Height>=62&&t.First.Width>=t.First.Height*2.7&&
       t.First.Error<=110&&t.First.Margin>=145&&t.First.Top>=0&&t.First.Top<H*.44).ToArray();
     if(last.Length==1){
      var x=last[0];var mark=x.First;
      var label=labels.Find(m=>m.Ms==mark.Time&&m.Style==0&&m.Value==mark.Amount)??
       new Label(mark.Time,mark.Amount,mark.Style,mark.Height,x.Count);
      if(!claimed.Contains(label))Suggest(label,1,283,x.Count==1?
       "冲刺后，爆发特写前仅一帧出现清晰的大号冰色飘字，请回看。":"冲刺后，爆发特写前出现清晰的大号冰色飘字。",false);
      return;
     }
    }
    // Match the cadence inside this uninterrupted stance. Require both
    // main labels and either a corroborating weak hit, the expected ratio
    // or clear changes between a small and large (critical) label.
    var a=candidates.Where(m=>m.Ms>=start&&m.Ms<Math.Min(until,end)&&m.Style<=1&&!claimed.Contains(m)).ToArray();
    for(int i=0;i<a.Length;i++){
     var one=a[i];
     if(claimed.Contains(one))continue;
     if(!stable.Contains(one)&&one.Style!=0)continue;
     if(one.Style==1&&a.Any(b=>b.Style==0&&Math.Abs(b.Ms-one.Ms)<106))continue;
     Label tail=null,early=null,third=null;
     int score=0;
     foreach(var b in a.Where(b=>b.Style==one.Style&&b.Ms-one.Ms is >=405 and <=765)){
      if(!stable.Contains(one)&&!stable.Contains(b))continue;
      double scale=b.Value/(double)one.Value;
      var small=a.FirstOrDefault(d=>d.Style==1&&d.Ms-one.Ms is >=166 and <=420&&b.Ms-d.Ms>=112&&d.Value<one.Value*.42&&stable.Contains(d));
      bool matched=scale is >=1.032 and <=1.065;
      if(!stable.Contains(one)||!stable.Contains(b))
       matched=scale is >=1.041 and <=1.055&&(one.Frames>=3||b.Frames>=3||one.Frames>=2&&b.Frames>=2||
        one.Frames>=2&&small is {Frames:>=3}&&small.Value/(double)one.Value is >=.025 and <=.115);
      if(one.Style==0&&one.Size>=45&&b.Size>=40&&one.Frames>=3&&b.Frames>=3&&scale is >=.1043 and <=.1053)
       matched=true; // last digit hidden, same observed ratio after scaling
      bool sizeChange=one.Size<40&&b.Size>=46&&scale is >=2 and <=6&&one.Style==0&&b.Frames>=2;
      if(one.Style==0&&one.Size>=55&&one.Frames>=4&&b.Size<34&&scale is >=.19 and <=.39&&
       b.Ms-one.Ms is >=490 and <=720&&a.Any(m=>m.Style==1&&m.Frames>=3&&Math.Abs(m.Ms-b.Ms)<90&&m.Value/scale<one.Value*.3))
       matched=true;
      if(b.Frames==1&&!matched)continue;
      int rank=matched?4:sizeChange?2:0;
      if(small!=null)rank+=scale is >=.21 and <=5.7?3:1;
      if(small!=null&&small.Value/(double)one.Value is >=.025 and <.115&&scale is >=.095 and <.135)
       rank+=2; // substantial match except for a potentially obscured final digit
      if(rank>score){score=rank;tail=b;early=small;}
     }
     var weak=a.FirstOrDefault(b=>b.Style==1&&b.Ms-one.Ms is >=182 and <=401&&b.Value<one.Value*.24&&
      !a.Any(s=>s.Style==0&&stable.Contains(s)&&s.Value>one.Value*.8&&Math.Abs(s.Ms-b.Ms)<115));
     // A partly occluded second label may leave only the small first
     // sub-hit. It has to be bracketed by two substantial damage labels.
     if(score<2&&weak!=null&&one.Style==0&&(stable.Contains(one)||one.Frames>=3&&stable.Contains(weak))){
      third=a.FirstOrDefault(b=>b.Style==0&&stable.Contains(b)&&b.Ms-one.Ms is >=892 and <=1270&&b.Value>=one.Value*.46);
      if(third!=null||weak.Value/(double)one.Value is >=.025 and <=.095&&weak.Ms-one.Ms is >=218 and <=382
        &&(weak.Size>=41&&one.Size>=47||one.Frames>=3&&weak.Frames>=3&&until-weak.Ms<720)){
       early=weak;tail=null;score=3;
      }
     }
     if(score<2){
      if(afterDash&&stable.Contains(one)&&one.Style==0&&until-start<1020&&one.Ms-start is >=115 and <455&&a.Count(b=>b.Style==0&&stable.Contains(b))==1)
       Suggest(one,1,283,"冲刺后紧接一次冰色飘字。",false);
      continue;
     }
     if(tail!=null)third=a.Where(b=>b.Style==one.Style&&(stable.Contains(b)||b.Frames>=3&&score>=4&&stable.Contains(one))&&
       b.Ms-tail.Ms is >=310 and <=779&&
       b.Ms-one.Ms is >=883 and <=1410&&b.Value>=Math.Max(one.Value,tail.Value)*.23)
       .OrderBy(b=>Math.Abs(b.Ms-one.Ms-1100)).FirstOrDefault();
     // On 30 Hz footage a non-critical third hit may be readable only
     // once. Require both large labels to be stable and exactly one
     // sharp track near the expected third contact, before any cancel.
     if(third==null&&tail!=null&&one.Style==0&&score>=4&&one.Size>=48&&tail.Size>=48&&
       one.Frames>=3&&tail.Frames>=3&&stable.Contains(one)&&stable.Contains(tail)&&
       tail.Value/(double)one.Value is >=1.032 and <=1.065){
      var shortHits=a.Where(b=>b.Style==0&&b.Frames==1&&b.Size<34&&b.Ms-one.Ms is >=1020 and <=1180&&
        b.Ms-tail.Ms is >=390 and <=660&&b.Value/(double)one.Value is >=.25 and <=.4&&
        tracks.Any(t=>t.First.Time==b.Ms&&t.First.Style==0&&t.First.Amount==b.Value&&
         t.Best<205&&t.First.Margin>=200&&t.First.Width>=b.Size*2.3)).Take(2).ToArray();
      if(shortHits.Length==1)third=shortHits[0];
     }
     bool tentative=score==2&&third==null&&
      !(one.Style==0&&one.Size<=36&&tail.Size>=46&&one.Frames>=2&&tail.Frames>=6&&until-tail.Ms<310);
     if(one.Frames==1&&score<4&&third==null)tentative=true;
     Suggest(one,1,283,"相邻冰色飘字符合枪击节奏。",tentative);
     Suggest(early??tail,2,early!=null?250:505,early!=null?"按弱伤害与后续飘字间隔推测。":"按第二段末次飘字推测。",tentative);
     if(tail!=null)claimed.Add(tail);
     if(third!=null){
      Suggest(third,3,333,third.Frames==1?"前两段后仅一帧能读出第三次冰色飘字，请回看。":"第二段后出现另一组冰色飘字。",tentative);
      // A partial weak/strong pair cannot establish all three contacts.
      // Offer it for inspection only, never to lengthen a combo silently.
      if(!tentative&&!meter){
       var middle=a.FirstOrDefault(x=>stable.Contains(x)&&x.Ms-third.Ms is >=650 and <=1530&&x.Style==1&&x.Frames>=3&&
        x.Size>=44&&x.Value<third.Value*.22&&a.Any(y=>y.Style==0&&
        (y.Frames>=3&&stable.Contains(y)||y.Frames==2&&x.Frames>=6&&x.Size>=48&&y.Size>=23&&
         tracks.Any(t=>t.First.Time==y.Ms&&t.First.Style==0&&t.First.Amount==y.Value&&t.Best<=195&&t.First.Margin>=180))&&
        y.Ms-x.Ms is >=65 and <=190&&y.Value>x.Value*2.2));
       if(middle!=null)Suggest(middle,4,500,"第三枪后只看见两次相邻飘字，可能是第四枪后两击。核对后再采用。",true);
      }
     }
     int last=(third??tail??early).Ms;
     while(i+1<a.Length&&a[i+1].Ms<=last+150)i++;
    }
   }
   void Suggest(Label m,int n,int lead,string reason,bool low){
    if(m.Ms-lead<time||!claimed.Add(m))return;
    // A table-based assignment has priority. Never fill a different
    // segment over an existing attack or collapse two actual inputs.
    if(meter&&ordered.Any(e=>Slot(e)==actor&&Key(e)=="attack"&&Kind(e)=="estimate"&&
      (Math.Abs(Time(e)-(m.Ms-lead))<202||e["cue"]?.ToString()=="spear"+n&&Math.Abs(Time(e)-(m.Ms-lead))<440)))return;
    list.Add(new Obj{["ms"]=m.Ms-lead,["slot"]=actor,["key"]="attack",["kind"]="estimate",
     ["observedMs"]=m.Ms,["windowMs"]=190,["source"]="floating",["cue"]="spear"+n,
     ["confidence"]=low?"low":"medium",["note"]=reason+"飘字候选 "+m.Value+"，可能混有后台或反应伤害。"});
   }
  }
  // Only stable numbers are retained. With no ownership signal, never
  // attribute them to the active actor or silently feed them into calibration.
  if(meter)return 0;
  int limit=Math.Clamp(512-list.Count,0,180);
  var other=labels.Where(x=>!claimed.Contains(x)&&x.Frames>=3).ToArray();
  foreach(var m in Retain(other,limit,ordered))
   list.Add(new Obj{["ms"]=m.Ms,["key"]="unknown",["kind"]="damage",["amount"]=m.Value,
    ["source"]="floating",["confidence"]="medium",
    ["tint"]=m.Style switch{0=>"frost",1=>"cyan",2=>"violet",3=>"white",4=>"orange",5=>"blue",6 or 8=>"green",7=>"gold",_=>"other"},
    ["readings"]=m.Frames,
    ["note"]=Tint(m.Style)+"飘字约 "+m.Value+"（"+m.Frames+" 帧读数相符）。归属未知，可能是后台、反应或其他目标。"});
  return Math.Max(0,other.Length-limit);
 }
}
