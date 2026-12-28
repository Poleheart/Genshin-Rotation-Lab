namespace Rotation;

// Domain operations are independent of the transport and the selected WPF control.
// The caller owns the document, selection, transaction and history boundary.
partial class MainWin {
 sealed record WorkArg(string Id,string Name,string Type,bool Required=false,double? Min=null,double? Max=null,
                       string Unit=null,string[] Choices=null,string Hint=null){
  internal Obj Describe()=>McpObj(("id",Id),("name",Name),("type",Type),("required",Required),
   ("min",Min),("max",Max),("unit",Unit),("choices",Choices==null?null:McpStrings(Choices)),("hint",Hint));
  internal void Check(Obj data){
   if(!data.ContainsKey(Id)&&!Required)return;
   var v=data[Id];var type=v?.GetValueKind();
   bool Range(double n)=>double.IsFinite(n)&&(Min==null||n>=Min)&&(Max==null||n<=Max);
   bool ok=Type switch{
    "integer"=>type==JsonValueKind.Number&&Range(v.D(double.NaN))&&v.D()==Math.Truncate(v.D()),
    "number"=>type==JsonValueKind.Number&&Range(v.D(double.NaN)),
    "boolean"=>type is JsonValueKind.True or JsonValueKind.False,
    "string"=>type==JsonValueKind.String&&Range(v.Str().Length)&&!v.Str().Any(char.IsControl)&&(Choices==null||Choices.Contains(v.Str())),
    "array"=>v is Arr a&&Range(a.Count),
    "object"=>v is Obj o&&Range(o.Count),
    _=>false
   };
   if(!ok)throw new McpException("invalid_argument",Name+"（"+Id+"）缺失或取值无效",Describe());
  }
 }
 static WorkArg WorkInt(string id,string label,int min,int max,bool required=false,string unit=null)=>new(id,label,"integer",required,min,max,unit);
 static WorkArg WorkNumber(string id,string label,bool integer=true,bool required=false,string unit=null){
  var (min,max)=NumberLimits(id);
  return new(id,label,integer?"integer":"number",required,min,max,unit);
 }
 static WorkArg WorkString(string id,string label,int limit=128,bool required=false,string[] choices=null)=>new(id,label,"string",required,required?1:0,limit,Choices:choices);
 static WorkArg WorkBool(string id,string label,bool required=false)=>new(id,label,"boolean",required);
 static void WorkCheck(Obj data,params WorkArg[] fields){
  if(data==null)throw new McpException("invalid_argument","参数必须为对象");
  foreach(var item in data)if(!fields.Any(a=>a.Id==item.Key))throw new McpException("unknown_field","存在未声明的参数，请核对命令目录");
  foreach(var field in fields)field.Check(data);
 }
 static void WorkRequire(bool ok,string why,string code="invalid_argument"){
  if(!ok)throw new McpException(code,why);
 }
 sealed record PlanOp(string Op,string Name,string Section,WorkArg[] Args,Action<J,Obj> Run,string Hint=null){
  internal Obj Describe()=>McpObj(("op",Op),("name",Name),("section",Section),("target","plan"),("preview","experiment"),
   ("apply","collaborate"),("undoable",true),("hint",Hint),("parameters",McpArr(Args.Select(a=>a.Describe()))));
 }
 Dictionary<string,PlanOp> workCommands;
 Dictionary<string,PlanOp> WorkCommands=>workCommands??=CreateWorkCommands();
 Dictionary<string,PlanOp> CreateWorkCommands(){
  var ops=new Dictionary<string,PlanOp>(StringComparer.Ordinal);
  void Add(PlanOp command)=>ops.Add(command.Op,command);
  Add(new("simulation.configure","调整模拟参数","模拟",[
   WorkNumber("duration","时长",false,unit:"秒"),WorkNumber("iterations","模拟次数"),WorkNumber("cycles","循环次数"),
   WorkNumber("delay","切人延迟",unit:"帧"),WorkNumber("fixedSeed","固定随机种子"),WorkBool("randomSeed","取消固定种子"),
   WorkBool("hitlag","计入命中停顿"),WorkBool("ignore","忽略元素爆发能量限制"),WorkBool("simulateDisplacement","模拟角色强制位移")],
   (target,data)=>{
    WorkRequire(data.Count>0,"至少选择一个参数");
    if(data.ContainsKey("randomSeed"))WorkRequire(data["randomSeed"].Yes()&&!data.ContainsKey("fixedSeed"),"随机种子与固定种子互斥。请传 randomSeed=true 或 fixedSeed");
    foreach(var (key,value) in data)if(key=="randomSeed")target.AsObject().Remove("fixedSeed");else target[key]=value.Copy();
   },"未传参数保持原值。固定种子与 randomSeed 互斥。"));
  RegisterWorkActions(Add);
  RegisterWorkTeam(Add);
  RegisterWorkEnvironment(Add);
  RegisterWorkRun(Add);
  RegisterWorkInput(Add);
  RegisterWorkLibrary(Add);
  RegisterWorkStudy(Add);
  RegisterWorkRules(Add);
  return ops;
 }
 void ExecuteWork(J target,string op,Obj parameters){
  if(!WorkCommands.TryGetValue(op,out var cmd))throw new McpException("unknown_operation","不支持此操作，请查看 list_workbench_commands");
  WorkCheck(parameters,cmd.Args);
  cmd.Run(target,parameters);
 }
 void WorkSetting(J target,string key,J value)=>ExecuteWork(target,"simulation.configure",new Obj{[key]=value});
 Obj WorkList(Obj args){
  string query=McpText(args,"query").Trim();
  var matches=WorkCommands.Values.Where(c=>query.Length==0||(c.Op+" "+c.Name+" "+c.Section).Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",32,1,100);
  var rows=matches.Skip(offset).Take(limit).ToList();
  return McpObj(("workbench",WorkContext(args)),("total",matches.Count),("commands",McpArr(rows.Select(c=>c.Describe()))),
   ("nextOffset",McpNextOffset(offset,rows.Count,matches.Count)),("indices","数组和队伍位置从 0 开始。按顺序执行，后续命令使用前一步执行后的下标。"));
 }
}
