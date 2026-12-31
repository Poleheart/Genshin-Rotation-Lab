namespace Rotation;
using Pulse=BattleVideoTrace.Pulse;

// Attribute a counter increment only with independent context. Each recognized
// multi-hit pattern produces one first-hit observation. A model-assisted
// estimate is a separate, removable row and is never a calibration anchor.
internal static class BattleVideoStrikes {
 static string Kind(Obj e)=>e["kind"].ToString();
 static string Key(Obj e)=>e["key"].ToString();
 static int Ms(Obj e)=>e["ms"].GetValue<int>();
 static int Slot(Obj e)=>e["slot"]?.GetValue<int>()??0;
 static bool Separator(Obj e)=>Kind(e) is "active" or "gap";
 internal static Obj Counter(Pulse p,string key,string cue,string note,string level="medium"){
  p.Claimed=true;
  var e=new Obj{["ms"]=p.Ms,["slot"]=p.Slot,["kind"]=key=="unknown"?"damage":"hit",["source"]="meter",
   ["key"]=key,["confidence"]=level,["amount"]=p.Amount,["windowMs"]=p.Window,
   ["note"]="前台累计伤害增加 "+p.Amount+"。"+note};
  if(cue!=null)e["cue"]=cue;
  return e;
 }
 static void Spear(List<Obj> list,Pulse p,int n,bool buttons,bool tentative=false){
  string cue="spear"+n,level=tentative?"low":"medium";
  string why=n==2?"枪击第二段的首次命中，后续同段伤害合并。":"枪击第 "+n+" 段候选。";
  list.Add(Counter(p,"attack",cue,why,level));
  if(buttons)return;
  int lead=n switch{1=>250,2=>217,3=>300,_=>167};
  int ms=p.Ms-lead;
  if(ms<0)return;
  list.Add(new Obj{["ms"]=ms,["observedMs"]=p.Ms,["windowMs"]=140,["slot"]=p.Slot,
   ["kind"]="estimate",["source"]="meter",["key"]="attack",["cue"]=cue,["confidence"]=level,
   ["note"]=why+"依命中节奏估计起手，命中时间保留在单独一行。"});
 }
 static bool Opening(Pulse one,Pulse two,Pulse tail)=>
   two.Ms-one.Ms is >=165 and <=455&&tail.Ms-two.Ms is >=135 and <=395&&
   two.Amount<=.72*one.Amount&&two.Amount<=.72*tail.Amount;
 static void Spears(List<Obj> list,Pulse[] a,bool buttons,bool afterDash){
  if(a.Length==1&&afterDash){
   Spear(list,a[0],1,buttons);
   return;
  }
  for(int i=0;i+2<a.Length;i++){
   var one=a[i];var two=a[i+1];var tail=a[i+2];
   if(!Opening(one,two,tail))continue;
   Spear(list,one,1,buttons);Spear(list,two,2,buttons);
   tail.Claimed=true;
   i+=2;
   if(i+1>=a.Length||a[i+1].Ms-tail.Ms is <355 or >840)continue;
   var three=a[++i];Spear(list,three,3,buttons);
   if(i+2<a.Length&&a[i+1].Ms-three.Ms is >=320 and <=1350&&a[i+2].Ms-a[i+1].Ms is >=170 and <=360&&
      Math.Abs(a[i+1].Amount-a[i+2].Amount)<Math.Max(5,a[i+1].Amount*.06)){
    bool complete=i+3<a.Length&&a[i+3].Ms-a[i+2].Ms is >=60 and <=175&&a[i+3].Amount>a[i+2].Amount*2.2;
    // A matched pair alone may be an interrupted fourth strike. Only
    // include it by default if the close third contact also occurred.
    if(complete||a[i+1].Ms-three.Ms<=900){
     Spear(list,a[++i],4,buttons,!complete);a[++i].Claimed=true;
     if(complete)a[++i].Claimed=true;
    }
   }
  }
 }
 static void Enhanced(Obj[] markers,List<Pulse> hits,List<Obj> list){
  int stage=0,prior=-10000;
  foreach(var e in markers){
   int ms=Ms(e),slot=Slot(e);
   if(ms-prior>4700)stage=0;
   var nearby=hits.Where(h=>!h.Claimed&&h.Slot==slot&&h.Ms>=ms+55&&h.Ms<=ms+805).ToArray();
   int first=-1,last=-1;
   for(int i=0;i<nearby.Length;i++){
    int j=i;
    while(j+1<nearby.Length&&nearby[j+1].Ms-nearby[j].Ms is >=42 and <=174)j++;
    if(j-i>=4&&nearby[j].Amount>nearby[j-1].Amount*2.2){
     first=Math.Max(i,j-5);last=j;break;
    }
   }
   Pulse strike=null;
   if(first>=0){
    stage=1;strike=nearby[first];
    for(int i=first;i<=last;i++)nearby[i].Claimed=true;
   }else if(stage==1){
    stage=2;
    // A committed N3 can land just AFTER the next skill icon disappears.
    // Do not use this residual normal as the second skill's contact.
    var single=nearby.Where(h=>h.Ms-ms>=205).ToArray();
    if(single.Length==1)strike=single[0];
   }else if(stage==2){
    stage=3;
    var delay=hits.Where(h=>!h.Claimed&&h.Slot==slot&&h.Ms-ms is >=980 and <=1890).ToArray();
    if(delay.Length==1)strike=delay[0];
   }else continue;
   prior=ms;
   string cue="verdict"+stage;
   e["cue"]=cue;
   if(strike!=null)list.Add(Counter(strike,"skill",cue,stage==1?
    "裁灭一段密集斩击的首次可见跳数。":"裁灭第 "+stage+" 段的单次跳数，需核对伤害来源。"));
  }
 }
 static void Lances(Obj[] events,List<Pulse> hits,List<Obj> list,bool buttons){
  foreach(var start in events.Where(e=>e["cue"]?.ToString()=="stance")){
   int slot=Slot(start),time=Ms(start);
   int end=events.Where(e=>Ms(e)>time&&(Separator(e)||e["cue"]?.ToString()=="stance"))
    .Select(Ms).Append(time+16000).Min();
   var section=events.Where(e=>Slot(e)==slot&&Ms(e)>time&&Ms(e)<end).ToArray();
   var specials=section.Where(e=>Kind(e)=="cast"&&Key(e)=="skill"&&e["confidence"].ToString()!="low").ToArray();
   var available=hits.Where(h=>h.Slot==slot&&h.Ms>=time&&h.Ms<end).ToList();
   Enhanced(specials,available,list);
   var breaks=new List<(int Before,int After,bool Dash)>{(time,time+925,false)};
   foreach(var e in section){
    int t=Ms(e);
    if(Kind(e)=="cast"&&Key(e)=="burst")breaks.Add((t+110,t+1650,false));
    if(specials.Contains(e))breaks.Add((t+115,t+(e["cue"]?.ToString()=="verdict3"?1640:470),false));
    if(Key(e)=="dash"&&Kind(e) is "input" or "estimate"&&e["confidence"].ToString()!="low")breaks.Add((t+140,t+245,true));
   }
   breaks.Add((end,end,false));
   for(int i=0;i+1<breaks.Count;i++){
    var a=breaks[i];var b=breaks[i+1];
    var group=available.Where(h=>!h.Claimed&&h.Ms>=a.After&&h.Ms<b.Before).ToArray();
    Spears(list,group,buttons,a.Dash&&b.Before-a.After<=1200);
   }
  }
 }
 internal static void Resolve(List<Obj> list,List<Pulse> hits,bool buttons,Func<int,string> id){
  var events=list.OrderBy(Ms).ToArray();
  var markers=events.Where(e=>Separator(e)||Kind(e) is "cast" or "cooldown").ToArray();
  for(int i=0;i<markers.Length;i++){
   var e=markers[i];int slot=Slot(e),t=Ms(e);
   if(Separator(e)||e["confidence"].ToString()=="low")continue;
   string key=Key(e),cue=e["cue"]?.ToString();
   if(key=="skill"&&id(slot)=="anastasya"&&Kind(e)=="cast"&&cue!="stance")continue;
   int end=i+1<markers.Length?Ms(markers[i+1]):int.MaxValue;
   int early=cue=="stance"?440:key=="burst"&&Kind(e)=="cast"?900:120;
   int late=key=="burst"&&Kind(e)=="cast"?2350:cue=="stance"?1120:960;
   var hit=hits.FirstOrDefault(h=>h.Slot==slot&&!h.Claimed&&h.Ms<end&&h.Ms-t>=early&&h.Ms-t<=late);
   // If the table returned too late to see the burst, the first remaining
   // increments can already be N1 and both N2 contacts. Do not take N1
   // away from the chain or use it to calibrate the burst.
   if(hit!=null&&key=="burst"&&id(slot)=="anastasya"&&hit.Ms-t>2150){
    var first=hits.Where(h=>h.Slot==slot&&h.Ms>=hit.Ms&&h.Ms<end).Take(3).ToArray();
    if(first.Length==3&&Opening(first[0],first[1],first[2]))continue;
   }
   if(hit!=null)list.Add(Counter(hit,key,cue,"图标变化后的首次可见跳数，可能包含同帧其他伤害。"));
  }
  Lances(events,hits,list,buttons);
  foreach(var h in hits.Where(p=>!p.Claimed))
   list.Add(Counter(h,"unknown",null,"单次跳数无法区分普攻、追击及其他来源。"));
 }
}
