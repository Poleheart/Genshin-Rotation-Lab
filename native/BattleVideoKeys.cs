namespace Rotation;

// Only the keys drawn in the frame are sampled. Never read system input.
// One layout is selected per scan. A dim outline on key-up is not a new press.
internal static class BattleVideoKeys {
 // IDs 0..9 belong to the original two layouts. R toggles aim, it is not a shot.
 static readonly (string Key,int Slot,int X,int Y,int LeftX,int LeftY)[] Buttons=[
  ("swap",1,2261,272,144,984),("swap",2,2303,272,175,984),("swap",3,2345,272,206,984),("swap",4,2387,272,238,984),
  ("skill",0,2214,272,107,984),("burst",0,2126,272,43,984),("attack",0,2433,291,272,999),
  ("dash",0,2507,291,327,999),("dash",0,2137,348,51,1040),("jump",0,2354,348,212,1040),
  ("aim",0,2261,310,144,1012)];
 internal readonly record struct Sample(int Ms,int Bits,bool Visible);
 // End is the last frame on which the key is lit. Release requires an observed
 // unlit frame. A gap, occlusion, or end of file is not evidence of a release.
 internal readonly record struct Press(int Ms,int End,string Key,int Slot,int? Release=null,bool Partial=false);
 internal readonly record struct Choices(Sample Normal,Sample Compact,int Difference,int Edges=0,int SmallEdges=0,
  Sample Lower=default,int LowerEdges=0);
 internal static Choices Observe(BattleVideoReader.Frame f){
  var absent=new Sample(f.Ms,0,false);
  if(f.Height<540||Math.Abs(f.Width/(double)f.Height-16d/9)>.025)return new(absent,absent,0,0,0,absent);
  // The original palettes scale about the upper right corner. The new
  // palette is anchored to the bottom left of the 16:9 content rectangle.
  int X(int x,int scale)=>scale==0?(x*f.Width+960)/1920:((2538*5+(x-2538)*scale)*f.Width+6400)/12800;
  int Y(int y,int scale)=>scale==0?(y*f.Height+540)/1080:((22*5+(y-22)*scale)*f.Height+3600)/7200;
  int EdgeScore(int scale){
   int score=0;
   for(int k=0;k<7;k++){
    int x=scale==0?(k<3?43+32*k:144+(k-3)*31):(k<3?2126+44*k:2261+42*(k-3));
    for(int j=-2;j<=2;j++){
     int sx=X(x+j*(scale==0?4:5),scale);
     int Bright(int y){
      var(r,g,b)=f.Color(sx,Y(y,scale));
      return r+g+b;
     }
     if(Bright(scale==0?976:261)-Bright(scale==0?969:253)>14)score++;
     if(Bright(scale==0?992:283)-Bright(scale==0?998:291)>14)score++;
    }
   }
   return score;
  }
  Sample Read(int scale){
   int mask=0,visible=0;
   for(int k=0;k<Buttons.Length;k++){
    var b=Buttons[k];
    int lit=0,dark=0;
    for(int j=-2;j<=2;j++){
     int y=scale==0?b.LeftY+4*j:b.Y+5*j;
     int sy=scale==5?y*f.Height/1440:Y(y,scale);
     for(int i=-3;i<=3;i++){
      int x=scale==0?b.LeftX+3*i:b.X+4*i;
      var(r,g,blue)=f.Color(scale==5?x*f.Width/2560:X(x,scale),sy);
      if(g>155&&g-r>65&&blue-r>47&&g>blue-12&&g<blue+90)lit++;
      else if(r<=65&&g<=80&&blue<=100&&blue>=r+7&&blue<=r+48&&g>=r)dark++;
     }
    }
    if(lit>=19)mask|=1<<k;
    if(k<10&&lit+dark>=(scale==4?18:24))visible++;
    // If the first three keys in the row are all absent, eight valid
    // keys are no longer possible. Do not scan the rest of a bare HUD.
    if(k<10&&visible+(9-k)<8)return absent;
   }
   bool valid=visible>=8&&System.Numerics.BitOperations.PopCount((uint)mask)<=4;
   return new(f.Ms,valid?mask:0,valid);
  }
  var normal=Read(5);var small=Read(4);var lower=Read(0);
  int smallEdges=small.Visible?EdgeScore(4):0,edges=normal.Visible||small.Visible?EdgeScore(5):0;
  return new(normal,small,smallEdges-edges,edges,smallEdges,lower,lower.Visible?EdgeScore(0):0);
 }
 internal static List<Sample> Select(List<Choices> frames)=>Select(frames,out _);
 internal static List<Sample> Select(List<Choices> frames,out string layout){
  // An unrelated dark area can have the same colour as a keycap. Require
  // support from the row edges across the recording, not just at a flash.
  int minimum=Math.Max(3,(int)Math.Ceiling(frames.Count*.20));
  int normal=0,small=0,lower=0,larger=0,smaller=0;
  foreach(var x in frames){
   if(x.Normal.Visible&&x.Edges>=26)normal++;
   if(x.Compact.Visible&&x.SmallEdges>=26)small++;
   if(x.Lower.Visible&&x.LowerEdges>=26)lower++;
   if(x.Difference>=14)smaller++;
   if(x.Difference<=-14)larger++;
  }
  bool bottom=lower>=minimum&&lower>Math.Max(normal,small);
  bool compact=small>=minimum&&(normal<minimum||smaller>Math.Max(2,larger*2));
  bool found=Math.Max(Math.Max(small,normal),lower)>=minimum;
  layout=!found?"":bottom?"左下角":compact?"右上角紧凑":"右上角";
  var samples=new List<Sample>(frames.Count);
  foreach(var x in frames){
   var s=bottom?x.Lower:compact?x.Compact:x.Normal;
   int edges=bottom?x.LowerEdges:compact?x.SmallEdges:x.Edges;
   samples.Add(found&&s.Visible&&edges>=12?s:new(x.Normal.Ms,0,false));
  }
  return samples;
 }
 internal static List<Press> Pulses(List<Sample> samples,int team,bool singles=false){
  var presses=new List<Press>();
  bool Adjacent(int a,int b)=>a>=0&&b<samples.Count&&samples[a].Visible&&samples[b].Visible&&
   samples[b].Ms-samples[a].Ms is >0 and <=105;
  for(int k=0;k<Buttons.Length;k++){
   var b=Buttons[k];
   if(b.Slot>team)continue;
   int first=-1;
   for(int i=0;i<=samples.Count;i++){
    bool down=i<samples.Count&&samples[i].Visible&&(samples[i].Bits&(1<<k))!=0;
    if(first>=0&&(!down||!Adjacent(i-1,i))){
     bool observed=Adjacent(first-1,first);
     int? release=Adjacent(i-1,i)?samples[i].Ms:null;
     bool isolated=i-first==1&&observed&&release.HasValue&&release.Value-samples[first-1].Ms<=105;
     if(singles?isolated:i-first>=2)
      presses.Add(new(samples[first].Ms,samples[i-1].Ms,b.Key,b.Slot,release,!observed));
     first=-1;
    }
    if(down&&first<0)first=i;
   }
  }
  return presses.OrderBy(x=>x.Ms).ToList();
 }
 internal static (Arr Events,int Inputs) Combine(Arr hud,List<Sample> samples,int team){
  if(samples.Count<3||samples.Count(s=>s.Visible)<samples.Count*.25)return(hud,0);
  var keys=Pulses(samples,team);
  // One isolated input is usable when the panel has stayed clearly visible.
  // Do not let an R-only or clipped sequence replace the HUD-only path.
  if(!keys.Any(p=>!p.Partial&&p.Key!="aim"))return(hud,0);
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
   int lit=(press.Release??press.End)-press.Ms;
   var item=new Obj{["ms"]=press.Ms,["slot"]=actor,["key"]=press.Key,["kind"]="input",
    ["source"]="overlay",["confidence"]="medium",["note"]="只记录亮键，施放情况需结合画面判断。"};
   if(press.Release is int released)item["releaseMs"]=released;
   if(press.Key=="skill"&&!press.Partial&&lit>=300){
    item["hold"]=true;item["note"]="E 持续亮起，暂按长按处理，请确认。";
   }
   if(press.Key=="attack"&&lit>=340){
    item["confidence"]="low";item["note"]="左键持续亮起，需核对普攻、重击或持续动作。";
   }
   if(press.Key=="aim"){
    item["cue"]="toggle";item["confidence"]="low";
    item["note"]="R 切换瞄准状态，不计为射击。";
   }
   if(nearSwap){
    item["confidence"]="low";
    item["note"]="前台标记较晚，暂按刚请求切入的 "+actor+" 号位记录。"+item["note"];
   }
   if(press.End==press.Ms){
    item["confidence"]="low";item["note"]="仅亮一帧，可能是短按或画面干扰。"+item["note"];
   }
   if(press.Partial){
    item["clippedStart"]=true;item["confidence"]="low";item["note"]="首次可见时已亮，按下时刻不明。"+item["note"];
   }
   if(!press.Release.HasValue){
    item["confidence"]="low";item["note"]="未见松开，需核对按键时长。"+item["note"];
   }
   recorded.Add(item);
   if(recorded.Count>512)throw new InvalidDataException("按键与画面记录超过 512 条，请缩短区间。");
  }
  return(new Arr(recorded.OrderBy(e=>e["ms"].GetValue<int>()).ThenBy(e=>e["kind"].ToString()=="input"?0:1).ToArray()),recorded.Count-hud.Count);
 }
}
