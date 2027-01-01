namespace Rotation;

partial class MainWin {
 static WorkArg WorkReal(string key,string label,double low,double high,bool required=false)=>new(key,label,"number",required,low,high);
 static WorkArg WorkListArg(string id,string label,int low,int high,bool required=false)=>new(id,label,"array",required,low,high);
 static WorkArg[] StudyGoalFields()=>[
  WorkString("kind","统计、逐帧或逐击",8,true,["stat","frame","hit"]),WorkString("label","名称",120),
  WorkListArg("field","从 fields 任务读取的字段编号数组",1,40),WorkInt("frame","取样帧",0,MaxPlanFrames),
  WorkString("mode","方向",12,false,["max","min","target","ge","le"]),WorkReal("value","目标值",-1e18,1e18),
  WorkReal("weight","权重",1e-12,1e12),WorkReal("scale","反演误差尺度",1e-12,1e12),WorkBool("optional","缺失按零处理"),
  WorkString("op","逐击运算",10,false,["sum","count","peak","crit","avg","first","last"]),
  WorkInt("who","逐击队员，-1 全队",-1,3),WorkInt("target","目标槽，0 全部",0,256),WorkInt("from","起始帧",0,MaxPlanFrames),
  WorkInt("to","结束帧",0,MaxPlanFrames),WorkString("filter","技能或反应名称",128),WorkInt("index","逐击字段，6 伤害，10 至 13 其他指标",6,13),
  WorkString("clock","逐击时点",12,false,["contact","settled"])];
 static WorkArg[] StudyPieceFields()=>[WorkInt("who","队员",0,3,true),WorkInt("slot","部位",0,4,true),WorkInt("initial","初始条数，-1 自动",-1,4),WorkInt("star","星级",1,5),WorkInt("level","圣遗物等级",0,20),WorkListArg("vars","副词条",1,4,true)];
 static WorkArg[] StudySubFields()=>[WorkInt("row","副词条行",0,3,true),WorkString("key","保留种类留空，任意用 *",12,false,["","*","hp","hp%","atk","atk%","def","def%","em","er","cr","cd"]),
  WorkReal("min","下限",0,99999),WorkReal("max","上限",0,99999)];
 static WorkArg[] StudyVarFields()=>[WorkString("id","公开输入编号",100,true),WorkReal("min","下限",-1e15,1e15,true),WorkReal("max","上限",-1e15,1e15,true),WorkReal("step","步长",1e-12,1e15,true)];
 static WorkArg[] StudyFields(string mode){
  WorkArg seed=new("seed","随机种子","integer",false,1,mode is "optimize" or "bounds"?int.MaxValue:4294967295);
  var samples=WorkInt("samples","样本数",1,mode=="inventory"?100:1000);
  var goals=WorkListArg("goals","目标",1,128,true);
  var budget=WorkInt("budget","搜索预算",1,mode=="inventory"?512:5000);
  var pieces=WorkListArg("pieces","圣遗物",1,20,true);
  return mode switch{
   "advice"=>[WorkString("goal","分析目标",300,true),WorkString("focus","方向",12,false,["auto","timing","damage","energy","encounter","video"]),
    seed,WorkInt("samples","对照种子数",1,5),WorkInt("budget","最多试算次数",1,96),WorkInt("step","动作步数，从 1 起",1,100000),
    WorkInt("endStep","检查起手到第几步",1,100000),WorkInt("slot","队伍位置，从 1 起",1,4),WorkInt("cycle","轮次",1,9999),
    WorkInt("repeat","动作内次数",1,50),WorkListArg("offsets","偏移帧",1,20),
    WorkString("pacing","按键节奏",12,false,["auto","original","short","relaxed","measured"]),
    WorkString("shiftMode","只移动该键或整个后段",8,false,["both","single","tail"]),WorkListArg("events","录像画面观察",1,512),
    WorkListArg("validationEvents","另一次战斗的复验观察",1,512),WorkBool("reference","与当前动作对齐"),
    WorkListArg("timerRuns","主片可见倒计时",1,1600),WorkListArg("validationTimerRuns","复验可见倒计时",1,1600),
    WorkInt("videoDuration","录像复算时长 / 秒",5,600),WorkListArg("damageTotals","木桩累计伤害",1,1600)],
   "fields"=>[seed,samples,WorkInt("frame","观测帧",0,MaxPlanFrames,true)],
   "bounds"=>[pieces],
   "optimize"=>[pieces,goals,budget,samples,WorkInt("verify","候选复核样本数",1,1000),seed],
   "inputs"=>[WorkString("validationRunId","独立验证运行")],
   "measure"=>[goals,samples,seed],
   "fit"=>[WorkListArg("variables","反演变量",1,32,true),goals,budget,samples,seed,new("validation","独立验证组","object")],
   "inventory"=>[seed,samples,budget,..BagStudyFields()],
   "verify"=>[WorkString("jobId","背包试配任务",96,true),WorkInt("index","候选行",0,999,true)],
   _=>throw new McpException("unknown_operation","请选择公开的实验类型")
  };
 }
 static readonly string[] StudyKinds=["fields","bounds","optimize","inputs","measure","fit","inventory","verify","advice"];
 static WorkArg[] HoldoutFields()=>[WorkString("runId","独立验证运行",96,true),WorkListArg("goals","独立观测值",1,128,true),
   WorkInt("samples","验证样本数",1,1000),new("seed","验证种子","integer",false,1,4294967295)];
 static Obj WorkStudyCatalog(){
  static Arr Describe(WorkArg[] fields)=>McpArr(fields.Select(o=>o.Describe()));
  return McpObj(("modes",McpArr(StudyKinds.Select(k=>McpObj(("mode",k),("settings",Describe(StudyFields(k))))))),
   ("goals",Describe(StudyGoalFields())),("pieces",Describe(StudyPieceFields())),("vars",Describe(StudySubFields())),("variables",Describe(StudyVarFields())),
   ("validation",Describe(HoldoutFields())),("roles",Describe(BagRoleFields())),("gapFilters",Describe(BagGapFields())),("limits",Describe(BagLimitFields())),("targets",Describe(BagUpgradeFields())),
   ("note","fields 查询字段，bounds 检查强化，optimize 只改副词条。inputs 列公开输入，measure 取值，fit 拟合，独立验证不参与拟合。inventory 使用所选库存搜索，verify 按原库存复核。"));
 }
 static Arr StudyGoals(Arr input,string mode,J p){
  var result=new Arr();
  foreach(var item in input){
   WorkCheck(item as Obj,StudyGoalFields());var row=item.Copy().AsObject();
   var kind=row["kind"].Str();var direction=row["mode"]?.Str()??(mode=="optimize"?"max":"target");
   WorkRequire(mode=="optimize"||direction=="target","反演只接受实测目标值");
   WorkRequire(mode=="measure"||direction is "min" or "max"||row["value"]!=null,"缺少目标值 value");
   row["mode"]=direction;row["value"]??=0;row["weight"]??=1;
   if(kind=="hit"){
    WorkRequire(row["field"]==null&&row["frame"]==null&&row["index"].I(6) is 6 or 10 or 11 or 12 or 13,"逐击目标请指定区间和指标");
    row["from"]??=0;row["to"]??=InputTape.Length(p);row["who"]??=-1;row["target"]??=0;row["op"]??="sum";row["index"]??=6;row["filter"]??="";
   }else{
    WorkRequire(row["field"] is Arr&&kind=="frame"==row.ContainsKey("frame"),"逐帧目标需要 frame 和 field，统计目标只需 field");
    WorkRequire(!new[]{"from","to","op","who","target","filter","index","clock"}.Any(row.ContainsKey),"逐击参数只能用于 hit 目标");
    foreach(var key in row["field"].AsArray())
     WorkRequire(key?.GetValueKind()==JsonValueKind.Number&&key.D()==key.I()&&key.I() is >=0 and <=1000000||
      key?.GetValueKind()==JsonValueKind.String&&key.Str().Length is >0 and <=256&&key.Str() is not ("__proto__" or "constructor" or "prototype")&&!key.Str().Any(char.IsControl),"请从 fields 结果选择有效字段");
    row["path"]=row["field"].Copy();row.Remove("field");
   }
   result.Add(row);
  }
  return result;
 }
 static void StudyPieces(Arr pieces){
  foreach(var piece in pieces){
   WorkCheck(piece as Obj,StudyPieceFields());
   piece["initial"]??=-1;
   foreach(var sub in piece["vars"].AsArray()){
    WorkCheck(sub as Obj,StudySubFields());sub["key"]??="";sub["min"]??=0;sub["max"]??=99999;
    WorkRequire(sub["min"].D()<=sub["max"].D(),"副词条下限不能高于上限");
   }
  }
 }
 static J WorkOptimized(J source,J candidate){
  var copy=source.Copy();
  if(candidate!=null)foreach(var x in candidate["patch"].AsArray())
   copy["team"][x["who"].I()]["pieces"][x["slot"].I()]["subs"]=x["subs"].Copy();
  return copy;
 }
}
