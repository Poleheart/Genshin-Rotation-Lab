namespace Rotation;

// Keep raw intervals in the evidence. Only the 60 Hz preview is discrete.
// The assessment set never participates in deciding the next sample.
static class CalibrationFrames {
 internal static bool Applies(string metric)=>metric is "frames" or "transition" or "gate";
 static double Endpoint(double x){
  // Allow for a few ULPs in (delta / fps) * 60 ± error. This is not the
  // observer's uncertainty, which was already applied by ConvertRow.
  double whole=Math.Round(x);
  return Math.Abs(x-whole)<=4*(Math.BitIncrement(whole)-whole)?whole:x;
 }
 internal static Measurement Discrete(Measurement b){
  if(b.Empty)return b;
  double? low=null,high=null;
  if(b.Low is double lo){
   lo=Endpoint(lo);
   low=b.OpenLow?Math.Floor(lo)+1:Math.Ceiling(lo);
  }
  if(b.High is double hi){
   hi=Endpoint(hi);
   high=b.OpenHigh?Math.Ceiling(hi)-1:Math.Floor(hi);
  }
  return new(low,high);
 }
 internal static string Range(Measurement b){
  if(b.Empty)return "没有整帧";
  if(b.Low==null||b.High==null)return b.Display;
  if(b.Low==b.High)return Measurement.N(b.Low);
  return Measurement.N(b.Low)+" 至 "+Measurement.N(b.High);
 }
 internal static string Hint(CalibrationStudy study,CalibrationResult result){
  string metric=study.Metric;
  if(!Applies(metric)||result.Tests==0||result.State=="证据冲突")return "";
  var window=Discrete(result.Fit);
  if(window.Empty)return "区间里没有可用的整帧。请核实帧率、起止信号与取帧误差。";
  string caption="60 Hz 整帧候选　"+Range(window)+" 帧";
  if(result.Reviews>0&&window.Intersect(Discrete(result.Verify)).Empty)
   return caption+"。测量与复核没有共同的整帧，请核实两组录像。";
  if(metric=="frames")return caption+"。只描述这两个事件之间的间隔。";
  string success=metric=="transition"?"单按成功":"成功触发";
  string failure=metric=="transition"?"按早未出手":"未触发";
  if(window.Low==null)return caption+"。只知道上限，还需要一次"+failure+"的记录。";
  if(window.High==null)return caption+"。只知道下限，还需要一次"+success+"的记录。";
  double a=window.Low.Value,b=window.High.Value;
  if(a==b)return caption+(a>0?$"。可用新录像分别复核第 {a-1:0} 帧和第 {a:0} 帧。":"。请独立核对起始帧。");
  var mid=Math.Floor((a+b)/2);
  return caption+$"。建议在第 {mid:0} 帧"+(metric=="transition"?"单按一次":"测试触发")+
   (mid==a&&study.Samples.Any(q=>!q.Verify&&q.Uncertainty>0)?"，尽量减小取帧误差。":"，进一步缩小范围。");
 }
}
