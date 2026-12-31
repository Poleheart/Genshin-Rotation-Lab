namespace Rotation;

// A clip is identified by an anonymous label. The recording and all account
// identifiers stay outside the plan. Anchor and Frame are zero based video
// positions, not engine frames. Tolerance applies to the final observed amount.
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
sealed record Observation {
 public string Clip {get;init;}="";
 public bool Verify {get;init;}
 public double Fps {get;init;}=60;
 public int Anchor {get;init;}
 public int Frame {get;init;}
 public int? Press {get;init;}
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public bool Isolated {get;init;}
 public int? Pickup {get;init;}
 public int? Particles {get;init;}
 public double Uncertainty {get;init;}=1;
 public double? Measured {get;init;}
 public double Tolerance {get;init;}
 public double? X {get;init;}
 public double? Y {get;init;}
 public double? Radius {get;init;}
 public bool? Hit {get;init;}
 public string Note {get;init;}="";
}
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
sealed record CalibrationStudy {
 public string Format {get;init;}="rotation/calibration";
 public int Schema {get;init;}=1;
 public string Metric {get;init;}="frames";
 public string Phase {get;init;}="unknown";
 public string Subject {get;init;}="";
 public string Version {get;init;}="";
 public string AnchorEvent {get;init;}="";
 public string Condition {get;init;}="";
 public int? Constellation {get;init;}
 public int? Level {get;init;}
 public string Gear {get;init;}="";
 public string Panel {get;init;}="";
 public string Unit {get;init;}="";
 public double? Reference {get;init;}
 public Observation[] Samples {get;init;}=[];
}
sealed record Measurement(double? Low,double? High,bool OpenLow=false,bool OpenHigh=false){
 internal static string N(double? n)=>n?.ToString("0.####",CultureInfo.InvariantCulture)??"—";
 public bool Empty=>Low>High||Low==High&&Low!=null&&(OpenLow||OpenHigh);
 public bool Bounded=>!Empty&&Low!=null&&High!=null;
 public string Display=>Empty?"无交集":Low==null&&High==null?"待测":Low==null?(OpenHigh?"< ":"≤ ")+N(High):
  High==null?(OpenLow?"> ":"≥ ")+N(Low):Low==High?N(Low):(OpenLow?"(":"[")+N(Low)+", "+N(High)+(OpenHigh?")":"]");
 public bool Contains(double d)=>(Low==null||d>Low||d==Low&&!OpenLow)&&(High==null||d<High||d==High&&!OpenHigh);
 internal Measurement Intersect(Measurement b){
  var low=Low==null?b.Low:b.Low==null?Low:Math.Max(Low.Value,b.Low.Value);
  var high=High==null?b.High:b.High==null?High:Math.Min(High.Value,b.High.Value);
  return new(low,high,low==Low&&OpenLow||low==b.Low&&b.OpenLow,high==High&&OpenHigh||high==b.High&&b.OpenHigh);
 }
}
sealed record ClipCheck(string Clip,bool Verify,int Anchor,int Frame,double Frames,double? PressAt,double? PickupAt,
 int? Particles,Measurement Bounds,double? Estimate,bool? Matches,string Note,bool Usable=true){
 public string Kind=>!Usable?"仅记录":Verify?"复核":"测量";
 public string Source=>$"{Clip}    {Anchor} → {Frame}";
 public string Event=>Measurement.N(Frames);
 public string Value=>Measurement.N(Estimate);
 public string Interval=>Bounds.Display;
 public string Check=>Matches==null?"—":Matches==true?"符合":"不符";
 public string Drops=>Particles==null?"—":Particles+" 枚"+(PickupAt is double v?"  /  +"+Measurement.N(v)+" 帧":"");
}
sealed record CalibrationResult(string State,string Message,string Unit,double? Reference,Measurement Fit,Measurement Verify,ClipCheck[] Rows){
 public int Tests=>Rows.Count(x=>x.Usable&&!x.Verify);
 public int Reviews=>Rows.Count(x=>x.Usable&&x.Verify);
 public bool Disagrees=>State is "与当前值不同" or "正式服不同";
 public bool Confirmed=>State=="正式服复核相符";
 public string Caption=>State+"   ·   "+Fit.Display+" "+Unit;
}
static class Calibration {
 internal static readonly Dictionary<string,string> Metrics=new(){
  ["frames"]="事件间隔 · 帧",["transition"]="动作接续 · 按下帧",["gate"]="维持或冷却边界 · 帧",["edge"]="受击边缘 · 米",["center"]="目标中心 · 米",
  ["speed"]="连续转向 · °/帧",["value"]="数值或段数"
 };
 internal static readonly Dictionary<string,string> Phases=new(){
  ["unknown"]="版本待核对",["beta"]="测试服",["live"]="正式服",["demo"]="教学数据"
 };
 internal static bool Space(string metric)=>metric is "edge" or "center";
 internal static string Units(CalibrationStudy s)=>s.Metric switch{"frames" or "gate" or "transition"=>"帧","edge" or "center"=>"米","speed"=>"°/帧",_=>s.Unit};
 internal static string Hint(string metric)=>metric switch{
  "frames"=>"填两个可观察事件的录像帧号。用帧差乘 60 再除以录制帧率。误差按两个事件之间的总误差填写。",
  "transition"=>"从前招开始到下一键按下估算接招边界。记录游戏是否接收和确认结果的帧号。连续按键、预输入、能量或解封状态不确定的片段只作记录。",
  "gate"=>"以首次有效触发为锚，再次成功给出冷却上界，满足其他条件却未触发给出下界。请确认两次动作都能命中且能正常产球。",
  "edge"=>"以检测起点为原点。目标中心距减去受击半径，最低为零。命中给出下界，未命中给出开上界。",
  "center"=>"按参考点到目标中心的距离判定，不扣受击半径。保持同一方向与高度，从内外两侧测试。",
  "speed"=>"填写沿实际转向累计的角度，可超过 360°。用累计转角除以相对模拟帧数。起转和稳定转动应分开测量。",
  _=>"填写能直接观察或已独立换算的数值。记录换算依据，命中伤害数字不能直接当作技能倍率。"
 };
 static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void Safe(string s,int cap=180){
  Require(s!=null&&s.Length<=cap&&!s.Any(char.IsControl)&&
   !Regex.IsMatch(s,@"(?i)(?:[a-z]:[\\/]|\\\\|file:|/users/|/home/|/storage/|https?://|(?:token|secret|cookie|key|uid|auth)\s*[=:：]|(?<!\d)\d{8,}(?!\d))"),
    "请使用简短的匿名文字，移除个人路径、账号、链接和登录信息。每项最多 "+cap+" 字。");
 }
 internal static void Validate(CalibrationStudy s){
  Require(s is {Format:"rotation/calibration",Schema:1,Metric:not null,Phase:not null}&&Metrics.ContainsKey(s.Metric)&&Phases.ContainsKey(s.Phase),"不支持此校准格式、测量方式或版本类型。");
  Require(s.Samples is {Length:<=64},"每次最多支持 64 条测量。");
  foreach(var text in new[]{s.Subject,s.AnchorEvent,s.Gear,s.Panel,s.Condition})Safe(text);
  Safe(s.Unit,20);Safe(s.Version,50);
  Require(s.Constellation==null||s.Constellation is >=0 and <=6,"命之座范围是 0 至 6。");
  Require(s.Level==null||s.Level is >=1 and <=100,"角色等级范围是 1 至 100。");
  Require(s.Reference==null||s.Reference is >=-1e10 and <=1e10,"对照值超出可用范围。");
  var groups=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
  var seen=new HashSet<(string,int,int)>();
  var presses=new HashSet<(string,int)>();
  foreach(var sample in s.Samples){
   Require(sample!=null,"样本不能为空。");Safe(sample.Clip,52);Safe(sample.Note);
   Require(!string.IsNullOrWhiteSpace(sample.Clip),"请给每段录像取一个匿名代号。");
   string clip=sample.Clip.Trim().Normalize();
   Require(!groups.TryGetValue(clip,out var kind)||kind==sample.Verify,"同一段录像不可同时用于测量与独立复核。");
   if(s.Samples.Any(other=>other!=null&&string.Equals(other.Clip?.Trim(),clip,StringComparison.OrdinalIgnoreCase)&&other.Fps!=sample.Fps))throw new InvalidDataException("同一录像的帧率不一致。");
   groups[clip]=sample.Verify;
   Require(seen.Add((clip.ToUpperInvariant(),sample.Anchor,sample.Frame)),"这对起止帧已在同一段录像中使用。");
   if(s.Metric is "frames" or "speed"&&s.Samples.Any(other=>other!=null&&other!=sample&&
    string.Equals(other.Clip?.Trim(),sample.Clip.Trim(),StringComparison.OrdinalIgnoreCase)&&
    other.Frame>sample.Anchor&&other.Anchor<sample.Frame))throw new InvalidDataException("同一录像的测量窗口重叠，不能重复计入。");
   ValidateRow(s.Metric,sample);
   if(s.Metric=="transition"&&sample.Press is int press)
    Require(presses.Add((clip.ToUpperInvariant(),press)),"同一段录像中这次按下已记录，请编辑原记录核对起始和反馈帧。");
  }
 }
 internal static void ValidateRow(string metric,Observation q){
  Require(q.Fps is >=1 and <=2000&&q.Anchor>=0&&q.Frame>=q.Anchor&&q.Frame<=100_000_000,"录制帧率应在 1 至 2000 之间，观测帧不能早于锚点。");
  Require(q.Uncertainty is >=0 and <=99999&&q.Tolerance is >=0 and <=1e10,"测量误差需为非负数。");
  Require(q.Press==null||q.Press is >=0&&q.Press<=q.Frame,"输入帧不能晚于观测帧。");
  Require(q.Particles==null||q.Particles is >=0 and <=100,"微粒数应在 0 至 100 之间。");
  Require(q.Pickup==null||q.Particles>0&&q.Pickup>=q.Frame,"只有产球时可记拾取帧，拾取帧不能早于产球帧。");
  if(metric=="transition"){
   Require(q.Press is int p&&p>=q.Anchor,"请填写下一键按下帧，不能早于前招起始。");
   Require(q.Hit!=null,"请选择下一招是否出手。");
   Require(q.Particles==null&&q.Pickup==null,"接招测量不使用产球数据。");
  }else Require(!q.Isolated,"仅接招测量可标记独立单次按键。");
  if(metric is "gate" or "edge" or "center")Require(q.Hit!=null,"请记录是否触发。");
  if(metric=="gate"&&q.Particles!=null)Require(q.Hit==(q.Particles>0),"冷却试验的触发结果与产球数不符。");
  if(metric=="speed")Require(q.Measured is >0 and <=1e9&&q.Frame-q.Anchor>q.Uncertainty,"请填写累计角度，帧间隔须大于时间误差。");
  if(metric=="value")Require(q.Measured is >=-1e10 and <=1e10,"请填写观测值。");
  if(Space(metric))Require(q.X is >=-200 and <=200&&q.Y is >=-200 and <=200&&q.Radius is >=0 and <=100,"请填写相对坐标与受击半径，点状参照物可填零。");
 }
 static ClipCheck ConvertRow(string metric,Observation q,double? reference){
  double scale=60/q.Fps,time=(q.Frame-q.Anchor)*scale,err=q.Uncertainty*scale;
  double? Offset(int? value)=>value==null?null:(value-q.Anchor)*scale;
  double? estimate=time;Measurement interval;
  switch(metric){
   case "edge":case "center":
    double distance=Math.Sqrt(q.X.Value*q.X.Value+q.Y.Value*q.Y.Value);
    estimate=Math.Max(0,distance-(metric=="edge"?q.Radius.Value:0));
    interval=q.Hit==true?new(Math.Max(0,estimate.Value-q.Tolerance),null):new(null,estimate+q.Tolerance,false,true);
    break;
   case "transition":
    estimate=Offset(q.Press);
    if(!q.Isolated)return new(q.Clip,q.Verify,q.Anchor,q.Frame,time,estimate,null,null,new(null,null),estimate,null,q.Note,false);
    // Input time gives the bound. A later visible response is retained
    // for review but its latency cannot be added to the recovery window.
    interval=q.Hit==true?new(null,estimate+err):new(Math.Max(0,estimate.Value-err),null,true);
    break;
   case "gate":
    interval=q.Hit==true?new(null,time+err):new(Math.Max(0,time-err),null,true);
    break;
   case "speed":
    estimate=q.Measured/time;interval=new(Math.Max(0,q.Measured.Value-q.Tolerance)/(time+err),(q.Measured+q.Tolerance)/(time-err));
    break;
   case "value":estimate=q.Measured;interval=new(estimate-q.Tolerance,estimate+q.Tolerance);break;
   default:interval=new(Math.Max(0,time-err),time+err);break;
  }
  return new(q.Clip,q.Verify,q.Anchor,q.Frame,time,Offset(q.Press),Offset(q.Pickup),q.Particles,interval,estimate,
    reference is double d?interval.Contains(d):null,q.Note);
 }
 internal static CalibrationResult Analyze(CalibrationStudy s,double? current=null){
  Validate(s);double? reference=current??s.Reference;
  var rows=s.Samples.Select(q=>ConvertRow(s.Metric,q,reference)).ToArray();
  Measurement Collect(bool verify)=>rows.Where(r=>r.Usable&&r.Verify==verify).Aggregate(new Measurement(null,null),(m,r)=>m.Intersect(r.Bounds));
  var fit=Collect(false);var verify=Collect(true);
  CalibrationResult Result(string state,string msg)=>new(state,msg,Units(s),reference,fit,verify,rows);
  if(rows.Length==0)return Result("待测","请记录第一次可观察事件和后续变化，另留一段独立录像复核。");
  if(rows.All(r=>!r.Usable))return Result("仅记录","尚无可限定接招边界的独立按键。单次成功不代表最早可用帧。");
  if(fit.Intersect(verify).Empty)return Result("证据冲突","区间无交集，请分开核对版本、状态、目标条件和取帧误差。");
  if(s.Metric=="transition"&&!fit.Bounded)return Result("待补边界","同一条件下需要一次按早失败和一次按下成功。连按及未排除状态阻挡的记录不参与计算。");
  if(!fit.Bounded)return Result("待补边界","测量仍缺少一侧边界，请补一条相反结果，复核组不参与拟合。");
  if(reference==null)return Result("待填对照值","已算出区间，请填入当前模拟参数。");
  if(!verify.Bounded)return Result("待独立复核",(fit.Contains(reference.Value)?"对照值落在区间内。":"对照值落在区间外。")+"请使用另一段录像验证。");
  bool match=fit.Contains(reference.Value)&&verify.Contains(reference.Value);
  if(s.Phase=="demo")return Result("教学数据",match?"示例对照值符合两组记录。":"示例对照值与记录不同。");
  if(s.Phase=="unknown")return Result("版本待核对","未指定录制时的版本类型，仅显示区间。");
  if(new[]{s.Subject,s.AnchorEvent,s.Version,s.Condition,s.Gear,s.Panel}.Any(string.IsNullOrWhiteSpace)||s.Constellation==null||s.Level==null)
   return Result("待补条件","请补充对象、版本、装备、面板、命之座、等级、取帧事件和测试条件。");
  var prefix=s.Phase=="live"?(match?"正式服复核相符":"正式服不同"):(match?"复核相符":"与当前值不同");
  return Result(prefix,match?"对照值分别落在测量和独立复核区间内。":"对照值与至少一组记录不符，请查看明细。保留原参数供复现。");
 }
 internal static string Label(CalibrationStudy s,double? current){
  if(s==null)return "";
  if(current==null)return "无数值";
  var result=Analyze(s,current);
  return result.State;
 }
 internal static CalibrationStudy Parse(J value){
  if(value is not Obj||value["format"].Str()!="rotation/calibration"||value["schema"].I()!=1)throw new InvalidDataException("请选择校准记录文件。");
  try{var study=value.Deserialize<CalibrationStudy>(EvidenceBook.Options);Validate(study);return study;}
  catch(JsonException){throw new InvalidDataException("校准记录字段或类型无效，请按示例检查。");}
 }
 internal static double? Number(string text)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)&&double.IsFinite(x)?x:null;
}
