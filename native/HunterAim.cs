namespace Rotation;

// Shared by the capture controls and the editable character template.
// The running graph is driven by its inputs, including user overrides.
static class HunterAim {
 internal const int Start=28,FullFrame=91,Legacy=94,Max=600,Impact=19;
 internal const double Radius=13,Spread=150,Turn=60;
 internal static readonly ActionArgument Duration=new("hold_frames",60,
   "伏袭霆击 · 从按下到松开的总帧数。1～27 按 28 帧处理，28 帧开始展开，91 帧达 13 米，松手后 19 帧命中。填 0 沿用 hold。",Exclusive:"hunterAim",Min:0,Max:Max,PressFrames:true);
 internal static readonly ActionArgument Full=new("hold",1,"0 点按，1 完整长按（第 94 帧松手）。提前松手请用 hold_frames，填正数时优先。",Exclusive:"hunterAim",Min:0,Max:1);
 internal static ActionArgument Option(string key,string hint)=>key switch{
   "hold_frames" when hint==Duration.Help=>Duration,
   "hold" when hint==Full.Help=>Full,
   _=>null
 };
 internal readonly record struct Guide(int First,int Full,double Range,double Width,double Limit){
   internal double Reach(int age){
     int span=Math.Max(1,Full-First+1);
     return Range*Math.Clamp(age-First+1,0,span)/span;
   }
 }
 // An edited copy may have different constants. With a dynamic expression
 // only the engine can know the result, so do not draw a guessed preview.
 internal static Guide? Preview(J avatar){
   if(avatar==null)return new Guide(Start,FullFrame,Radius,Spread,Turn);
   var input=avatar["moves"]?["skill"]?["graph"]?["motion"]?["inputs"];
   if(input==null)return null;
   foreach(var k in new[]{"aimStart","aimFull","aimRadius","aimAngle","aimTurn"})
     if(input[k] is not Obj e||e.Count!=1||e["const"]==null)return null;
   return new Guide(input["aimStart"]["const"].I(),input["aimFull"]["const"].I(),
     input["aimRadius"]["const"].D(),input["aimAngle"]["const"].D(),input["aimTurn"]["const"].D());
 }
}
