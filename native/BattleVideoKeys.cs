namespace Rotation;

// Optional support for the compact, teal input display visible in some PC
// recordings. Only in-frame battle controls are sampled. There is no access
// to system input or to text outside these fixed rectangles.
internal static class BattleVideoKeys {
 static readonly (string Key,int Slot,int X,int Y)[] Buttons=[
  ("swap",1,2261,272),("swap",2,2303,272),("swap",3,2345,272),("swap",4,2387,272),
  ("skill",0,2214,272),("burst",0,2126,272),("attack",0,2433,291),
  ("dash",0,2507,291),("dash",0,2137,348),("jump",0,2354,348)];
 internal readonly record struct Sample(int Ms,int Bits,bool Visible);
 internal readonly record struct Press(int Ms,int End,string Key,int Slot);
 internal readonly record struct Choices(Sample Normal,Sample Compact,int Difference);
 internal static Choices Observe(BattleVideoReader.Frame f){
  if(f.Height<540||Math.Abs(f.Width/(double)f.Height-16d/9)>.025)return new(new(f.Ms,0,false),new(f.Ms,0,false),0);
  // Top-right anchored palettes. Look for repeated keycap edges on the
  // number row (including unlit keys), independent of which key is down.
  // Do not combine bits from two scales in the same frame.
  int X(int x,int scale)=>((2538*5+(x-2538)*scale)*f.Width+6400)/12800;
  int Y(int y,int scale)=>((22*5+(y-22)*scale)*f.Height+3600)/7200;
  int EdgeScore(int scale){
   int score=0;
   for(int k=0;k<7;k++){
    int x=k<3?2126+44*k:2261+42*(k-3);
    for(int j=-10;j<=10;j+=5){
     int Bright(int y){
      var(r,g,b)=f.Color(X(x+j,scale),Y(y,scale));
      return r+g+b;
     }
     if(Bright(261)-Bright(253)>14)score++;
     if(Bright(283)-Bright(291)>14)score++;
    }
   }
   return score;
  }
  Sample Read(int scale){
   int mask=0,visible=0;
   for(int k=0;k<Buttons.Length;k++){
    var b=Buttons[k];
    int lit=0,dark=0;
    for(int y=-10;y<=10;y+=5)for(int x=-12;x<=12;x+=4){
     var (r,g,blue)=scale==5?f.Color((b.X+x)*f.Width/2560,(b.Y+y)*f.Height/1440):f.Color(X(b.X+x,scale),Y(b.Y+y,scale));
     if(g>155&&g-r>65&&blue-r>47&&g>blue-12&&g<blue+90)lit++;
     else if(r<=65&&g<=80&&blue<=100&&blue>=r+7&&blue<=r+48&&g>=r)dark++;
    }
    if(lit>=19)mask|=1<<k;
    // At the smaller scale the white legend occupies more sampled pixels.
    // The key-down threshold is identical for both palettes.
    if(lit+dark>=(scale==4?18:24))visible++;
   }
   bool valid=visible>=8&&System.Numerics.BitOperations.PopCount((uint)mask)<=4;
   return new(f.Ms,valid?mask:0,valid);
  }
  var small=Read(4);
  return new(Read(5),small,small.Visible?EdgeScore(4)-EdgeScore(5):0);
 }
 // A burst cut-in can hide some edges. Select one palette for the whole
 // recording so an occlusion cannot splice two unrelated controls.
 internal static List<Sample> Select(List<Choices> frames){
  bool compact=frames.Count>0&&frames.Count(x=>x.Compact.Visible)>=frames.Count*.25&&
   frames.Count(x=>x.Difference>=14)>Math.Max(2,frames.Count(x=>x.Difference<=-14)*2);
  return frames.Select(x=>compact?x.Compact:x.Normal).ToList();
 }
 internal static List<Press> Pulses(List<Sample> samples,int team,bool singles=false){
  var presses=new List<Press>();
  for(int k=0;k<Buttons.Length;k++){
   var b=Buttons[k];
   if(b.Slot>team)continue;
   int first=-1;
   for(int i=0;i<=samples.Count;i++){
    bool down=i<samples.Count&&(samples[i].Bits&(1<<k))!=0;
    if(down&&first<0)first=i;
    if(!down&&first>=0){
     bool isolated=i-first==1&&first>0&&i<samples.Count&&samples[first].Visible&&
      samples[first-1].Visible&&samples[i].Visible&&samples[i].Ms-samples[first-1].Ms<=105;
     if(singles?isolated:i-first>=2)presses.Add(new(samples[first].Ms,samples[i-1].Ms,b.Key,b.Slot));
     first=-1;
    }
   }
  }
  return presses.OrderBy(x=>x.Ms).ToList();
 }
 internal static (Arr Events,int Inputs) Combine(Arr hud,List<Sample> samples,int team){
  if(samples.Count<3||samples.Count(s=>s.Visible)<samples.Count*.25)return(hud,0);
  var keys=Pulses(samples,team);
  if(keys.Count<2)return(hud,0);
  var actors=hud.OfType<Obj>().Where(e=>e["kind"].ToString()=="active")
    .Select(e=>(Time:e["ms"].GetValue<int>(),Slot:e["slot"].GetValue<int>())).ToArray();
  if(actors.Length==0)return(hud,0);
  var recorded=hud.Select(e=>e.DeepClone()).ToList();
  // A swap keystroke can fail. Until the party indicator changes, use the
  // observed active character as the authority, with a small HUD lag allowance.
  foreach(var press in keys.Concat(Pulses(samples,team,true)).OrderBy(x=>x.Ms)){
   int actor=press.Slot;
   bool nearSwap=false;
   if(actor==0){
    var last=actors.LastOrDefault(a=>a.Time<=press.Ms+100);
    if(last.Slot<1||press.Ms<actors[0].Time-100)continue;
    actor=last.Slot;
    // A late party marker alone cannot justify assigning an earlier
    // attempt to the next slot. Require a preceding request for that
    // exact slot, with no competing swap in the transition.
    if(last.Time<press.Ms){
     var request=keys.LastOrDefault(x=>x.Slot>0&&x.Ms<=press.Ms);
     var next=actors.FirstOrDefault(a=>a.Time>press.Ms);
     if(request.Slot>0&&request.Ms>last.Time&&press.Ms-request.Ms<=260&&
        next.Slot==request.Slot&&next.Time-press.Ms<=190&&
        !keys.Any(x=>x.Slot>0&&x.Slot!=request.Slot&&x.Ms>press.Ms&&x.Ms<=next.Time)){
      actor=request.Slot;nearSwap=true;
     }
    }
   }
   int lit=press.End-press.Ms;
   var item=new Obj{["ms"]=press.Ms,["slot"]=actor,["key"]=press.Key,["kind"]="input",
    ["source"]="overlay",["confidence"]="medium",["note"]="录像按键亮起约 "+lit+" 毫秒。仅代表尝试，不保证施放。"};
   if(press.Key=="skill"&&lit>=300){
    item["hold"]=true;item["note"]="E 持续亮起约 "+lit+" 毫秒，暂按长按处理，请确认。";
   }
   if(press.Key=="attack"&&lit>=340){
    item["confidence"]="low";item["note"]="左键持续亮起约 "+lit+" 毫秒，需核对普攻、重击或持续动作。";
   }
   if(nearSwap){
    item["confidence"]="low";
    item["note"]="前台标记晚于按键，暂按刚请求切入的 "+actor+" 号位记录，请核对。"+item["note"];
   }
   if(lit==0){
    item["confidence"]="low";
    item["note"]="按键仅亮一帧，可能是短按或画面干扰。默认不增加动作，核对后再采用。"+
     (nearSwap?"前台标记较晚，另请核对切入位置。":"");
   }
   recorded.Add(item);
   if(recorded.Count>512)throw new InvalidDataException("按键与画面记录超过 512 条，请缩短区间。");
  }
  return(new Arr(recorded.OrderBy(e=>e["ms"].GetValue<int>()).ThenBy(e=>e["kind"].ToString()=="input"?0:1).ToArray()),recorded.Count-hud.Count);
 }
}
