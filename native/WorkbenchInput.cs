namespace Rotation;

partial class MainWin {
 // Both a recorded gesture and an assistant gesture use InputTape. In particular,
 // bind to the action's sid, not its position after it has been moved or copied.
 static Obj WorkTape(J p){
  WorkRequire(!p["custom"].Yes(),"自定义脚本只能回看，先选择动作列表方案","script_read_only");
  InputTape.Prepare(p);
  return p["interactive"].AsObject();
 }
 static void RegisterWorkInput(Action<PlanOp> add){
  const int end=InputTape.Last;
  const string section="交互排轴";
  WorkArg Real(string key,string title,double lo,double hi,bool required=false,string unit=null)=>new(key,title,"number",required,lo,hi,unit);
  var index=WorkInt("index","轨道行号",0,99999);
  var at=WorkInt("at","绝对起始帧",1,end);
  var bind=WorkInt("step","绑定动作行号",0,99999);
  var offset=WorkInt("offset","绑定偏移帧",0,end);
  var duration=WorkInt("duration","持续帧",0,end);
  add(new("input.configure","启用交互轨道与初始队员",section,[WorkBool("enabled","启用"),WorkInt("initial","初始队员",0,3),WorkInt("cycleFrames","循环间隔帧",0,end)],
   (p,a)=>{
    WorkRequire(a.Count>0,"请指定交互参数");
    if(a.ContainsKey("initial"))WorkRequire(a["initial"].I()<p["team"].AsArray().Count,"初始队员不存在");
    if(a.ContainsKey("enabled")&&!a["enabled"].Yes()){
     WorkRequire(a.Count==1&&p["interactive"]!=null,"停用时只需 enabled=false，先确认已有轨道");
     p["interactive"]["enabled"]=false;return;
    }
    var t=WorkTape(p);
    foreach(var (k,v) in a)t[k]=v.Copy();
   },"编辑交互轨道会启用固定种子，未设置时用 7741。停用保留输入，但独立位置和扫动也将暂停。"));
  add(new("input.timing","修改动作请求帧、缓冲与按键时段",section,[bind with{Required=true},WorkInt("at","请求帧，0 自动",0,end),
    WorkInt("buffer","缓冲帧，-1 不限",-1,end),WorkInt("press","按下帧",0,end),WorkInt("release","松开帧",0,end),WorkBool("clearKeys","移除按下与松开帧")],
   (p,a)=>{
    WorkTape(p);var step=p["steps"].At(a["step"].I()) as Obj;
    WorkRequire(step!=null&&a.Count>1,"请指定存在的动作和时序");
    if(a["clearKeys"].Yes()){
     WorkRequire(a["press"]==null&&a["release"]==null,"移除与指定按键时段不能同时进行");
     step.Remove("press");step.Remove("release");
    }
    foreach(string k in new[]{"at","buffer","press","release"})if(a[k]!=null)step[k]=a[k].Copy();
    WorkRequire(step["press"]==null&&step["release"]==null||step["press"]!=null&&step["release"]!=null&&step["press"].I()<=step["release"].I(),"按下帧、松开帧需成对且有序");
   }));
  void Put(J p,Obj a,int lane,Obj gesture){
   WorkRequire(a.ContainsKey("at")!=a.ContainsKey("step"),"选择 at 绝对帧，或用 step 绑定动作，两者只能选一个");
   WorkRequire(a["step"]!=null||a["offset"]==null,"只有绑定动作时才能设置偏移帧");
   var track=InputTape.Track(p,lane);
   if(a["step"]!=null){
    var step=p["steps"].At(a["step"].I());
    WorkRequire(step!=null,"绑定的动作不存在");
    gesture["bind"]=step["sid"].Str();gesture["offset"]=a["offset"].I();gesture["at"]=0;
   }
   if(a["index"]!=null){
    int i=a["index"].I();WorkRequire(i<track.Count,"指定轨道行不存在");
    gesture["id"]=track[i]["id"].Str();track[i]=gesture;
   }else track.Add(gesture);
  }
  const string hint="传 at 或 step + offset。省略 index 追加，指定 index 完整替换。动作行号和轨道行号从 0 开始。";
  add(new("input.move","录入走位、冲刺或停止",section,[index,at,bind,offset,duration,Real("x","方向 X",-10000,10000),Real("y","方向 Y",-10000,10000),
    Real("speed","基础速度",.01,30,false,"m/s"),WorkString("mode","移动方式",12,false,["walk","dash","stop"])],
   (p,a)=>{
    WorkTape(p);int f=a["at"].I();var mode=a["mode"].Str();
    if(mode=="stop"){
     WorkRequire(a["x"]==null&&a["y"]==null&&a["speed"]==null&&a["duration"]==null,"停止移动只需指定时刻");
     Put(p,a,1,new Obj{["id"]=InputTape.NewId(),["kind"]="stop",["at"]=f});return;
    }
    var direction=new Vector(a["x"].D(),a["y"].D());
    WorkRequire(direction.LengthSquared>=.000001&&a["duration"].I()>0,"走位需要非零方向和持续帧");
    Put(p,a,1,InputTape.Move(f,direction,a["duration"].I(),a["speed"].D(mode=="dash"?10:5),mode=="dash"));
   },hint+" X、Y 按方向归一化。"));
  add(new("input.aim","录入索敌、定向、锁定或转向",section,[index,at,bind,offset,duration,WorkString("mode","方向模式",12,true,InputTape.Modes),
    Real("angle","起始角度",-360000,360000,false,"°"),Real("turn","总转角",-36000,36000,false,"°"),Real("limit","转速上限",0,3600,false,"°/帧"),
    WorkInt("target","目标槽，从 1 开始",1,256),WorkInt("instance","目标实例",0,int.MaxValue),WorkString("loss","目标失效策略",16,false,InputTape.OnLoss)],
   (p,a)=>{
    WorkTape(p);var mode=a["mode"].Str();
    WorkRequire(a["turn"].D()==0||a["duration"].I()>0,"转向需要持续帧");
    if(mode is "relative" or "target")WorkRequire(a["target"]!=null,"锁定和相对方向需要目标槽 target");
    else WorkRequire(a["target"]==null&&a["instance"]==null&&a["loss"]==null,"只有锁定和相对方向使用目标参数");
    Put(p,a,2,InputTape.Aim(a["at"].I(),mode,a["angle"].D(),a["target"].I(),a["instance"].I(),a["loss"]?.Str()??"pause",a["turn"].D(),a["duration"].I(),a["limit"].D()));
   },hint+" 目标槽从 1 开始。"));
  add(new("input.remove","移除走位或朝向输入",section,[WorkString("track","轨道",8,true,["moves","aims"]),index with{Required=true}],
   (p,a)=>{
    var track=WorkTape(p)[a["track"].Str()].AsArray();int i=a["index"].I();
    WorkRequire(i<track.Count,"指定的输入行不存在");track.RemoveAt(i);
   }));
  add(new("input.sweep","配置射线扫动判定",section,[WorkString("mode","判定方式",12,true,["original","sample","swept"]),
    WorkInt("fire","扫射有效帧",1,60),WorkInt("beam","射线有效帧",1,60),WorkInt("overdrive","过载有效帧",1,60),
    WorkInt("waterInterval","同目标受击间隔帧",1,600),WorkBool("originalOffset","沿用旧偏移"),WorkBool("perWave","逐段取样"),WorkBool("waterFinish","自然收招判定"),
    Real("width","射线宽度",.1,30,false,"m"),Real("length","射线长度",.1,100,false,"m")],
   (p,a)=>{WorkRequire(a["mode"].Str()!="original"||a.Count==1,"原判定不接受额外的扫动参数");WorkTape(p)["sweep"]=a.Copy();},"完整替换，省略长度时保留各攻击自己的射程。"));
  add(new("input.sight","配置取景与多重瞄准",section,[WorkString("mark","标记取景",12,false,["","sample","swept"]),WorkString("stream","连续取景",12,false,["","fixed","dynamic"]),
    WorkBool("volley","击发时锁定"),Real("markRadius","取景半径",.1,120),Real("markAngle","取景视角",.1,360),
    Real("volleyRadius","多重瞄准半径",.1,120),Real("volleyAngle","多重瞄准视角",.1,360)],
   (p,a)=>{var t=WorkTape(p);if(a.Count==0)t.Remove("sight");else t["sight"]=a.Copy();},"完整替换，空参数恢复默认。"));
  add(new("input.expand","展开循环为单次录制",section,[],(p,a)=>{WorkTape(p);InputTape.Expand(p);}));
 }
}
