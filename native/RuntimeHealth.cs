namespace Rotation;

// Contract numbers describe a wire format, independently of marketing versions.
// The status contains only controlled labels. Never echo stderr, local paths,
// registry entries, or any user-supplied plan in an MCP response.
sealed record RuntimePart(string Key,string Name,string Status,string Version,string Message,string[] Functions){
 internal bool Ready=>Status!="error";
 internal bool Has(string feature)=>Functions.Contains(feature,StringComparer.Ordinal);
 internal Obj Describe()=>new(){["id"]=Key,["status"]=Status,["version"]=Version,["message"]=Message};
}
sealed record RuntimeReport(RuntimePart Engine,RuntimePart Adapter,RuntimePart Commands,DateTime Checked){
 internal IEnumerable<RuntimePart> Parts=>[Engine,Adapter,Commands];
 internal bool CanLoad=>Engine.Ready&&Adapter.Ready;
 internal bool Healthy=>Parts.All(p=>p.Status=="ready");
 internal Obj Describe()=>new(){["contract"]=RuntimeHealth.Contract,["canSimulate"]=CanLoad,
  ["parts"]=new Arr(Parts.Select(x=>(J)x.Describe()).ToArray())};
 internal string Problem(string operation,bool track=false,bool behavior=false){
  if(!Adapter.Ready)return Adapter.Name+" · "+Adapter.Message;
  if(operation=="lunaris")return Adapter.Has(operation)?null:"当前数据接口不支持 Lunaris 战斗记录，请同步更新 core 文件夹。";
  if(operation=="rotation-advice"&&!Adapter.Has(operation))return "缺少排轴分析接口，请更新 core 文件夹。";
  if(operation is "macro" or "macro-source" or "macro-compare"&&!Adapter.Has(operation))return "当前数据接口不支持动作宏，请同步 core 文件夹。";
  if(operation=="commands")return Commands.Ready?null:Commands.Message;
  if((behavior||operation=="enemy-behavior")&&!Adapter.Has("enemy-behavior"))return "桌面数据接口缺少敌人行动支持。请同步 core 文件夹。";
  if(operation is "catalog" or "macro" or "enemy-behavior" or "config" or "inventory" or "newAvatar" or "avatarMember" or "scene" or "mobile-character" or "tech" or "import" or "track")return null;
  if(!Engine.Ready)return Engine.Name+" · "+Engine.Message;
  if(behavior&&!RuntimeHealth.EnemyFeatures.All(Engine.Has))return "当前引擎不支持完整的敌人行动、受击反应、招式衔接、诱敌、猎杀、分段倍率与队员倒下。请更新 engine/gcsim.exe 或将敌人设为「沿用原模型」。";
  string flag=operation switch{"debug"=>"lab-trace","live"=>"lab-live","optimize"=>"lab-eval",_=>null};
  if(flag!=null&&!Engine.Has(flag))return "当前引擎不支持"+RuntimeHealth.Label(flag)+"（缺少 -"+flag+"）。";
  if(track&&operation is not ("check" or "manifest" or "rules")&&!Engine.Has("lab-track"))return "当前引擎缺少交互轨道回放（-lab-track）。";
  return null;
 }
}

sealed class RuntimeMismatch(string detail):Exception(detail+"\n打开「帮助 → 运行检查」核对版本。请用同一发行包中的文件修复后重新检查。");

static class RuntimeHealth {
 internal const int Contract=1,PipeProtocol=1;
 internal static readonly string[] EnemyFeatures=["enemy-behavior","enemy-incoming","enemy-chain","enemy-lure","enemy-hunt","enemy-part-power","enemy-defeat"];
 // These fields can be absent from older captures. Surface mismatched
 // installs in the component report without blocking old plans or playback.
 internal static readonly string[] FeedbackFeatures=["enemy-encounter","interactive-feedback","normal-history","normal-forms","normal-targets"];
 internal const string Engine="engine/gcsim.exe",Node="engine/js/node.exe",Adapter="core/bridge.cjs",Server="mcp/server.cjs";
 static readonly string[] Helpers=["core/live.cjs","core/optimizer.cjs","core/compute.cjs","core/trial-pool.cjs"];
 internal sealed record Output(int Exit,string Text,string Error);
 internal static string Label(string flag)=>flag switch{
  "lab-track"=>"轨道回放","lab-live"=>"交互排轴","lab-spatial"=>"二维战场","lab-trace"=>"逐帧调试","lab-eval"=>"圣遗物优化",_=>flag
 };
 static readonly string[] Base=["out","sample","blueprint","lab-rules","lab-seed"];
 static readonly string[] Advanced=["lab-spatial","lab-live","lab-track","lab-trace","lab-eval"];
 static readonly string[] RequiredTools=["get_context","list_workbench_capabilities","list_workbench_commands","preview_workbench",
  "apply_workbench","run_workbench","read_workbench_report","read_workbench_mods","read_workbench_guide","arrange_workbench"];
 static readonly string[] RequiredOperations=["catalog","check","run","rules","replay","track","debug","inventory","release-proof"];
 internal static RuntimePart Error(string key,string message,string version="未知")=>new(key,Title(key),"error",version,message,[]);
 static string Title(string key)=>key switch{"engine"=>"模拟引擎","bridge"=>"桌面数据接口",_=>"MCP 本机助手"};
 static RuntimePart EnginePart(string[] flags,string version,bool legacy){
  string missing=string.Join("、",Base.Except(flags).Select(s=>"-"+s));
  if(missing.Length>0)return Error("engine","缺少基础参数 "+missing+"。请更新 engine/gcsim.exe。",version);
  var extra=Advanced.Except(flags).ToArray();
  string note=extra.Length==0?(legacy?"可使用已有参数，旧版无法核对数据格式。":"模拟、二维战场、逐帧调试、交互与优化均可用。"):
   "缺少 "+string.Join("、",extra.Select(f=>Label(f)+"（-"+f+"）"))+"。普通排轴仍可用。";
  bool old=!EnemyFeatures.All(flags.Contains);
  if(old)note+=" 缺少完整的敌人行动或受击结算支持。";
  else note+=" 支持敌人行动、受击反应、招式衔接、诱敌、猎杀、分段倍率与队员倒下。";
  bool feedback=FeedbackFeatures.All(flags.Contains);
  if(!feedback)note+=" 首领状态、技能反馈、形态段数、普攻记录或目标提示不完整。请同步 engine/gcsim.exe。";
  else note+=" 支持首领机制、形态段数、普攻记录与目标提示。";
  return new("engine",Title("engine"),legacy||old||!feedback||extra.Length>0?"partial":"ready",version,note,flags);
 }
 internal static RuntimePart Parse(string key,Output value){
  if(value.Exit!=0){
   if(key=="engine"&&value.Exit==2&&Regex.IsMatch(value.Error,@"(?m)^flag provided but not defined: -lab-capabilities\r?$")){
    var flags=Regex.Matches(value.Error,@"(?m)^[ \t]+-([a-zA-Z0-9-]+)(?=\s|$)").Select(m=>m.Groups[1].Value).Distinct().ToArray();
    return EnginePart(flags,"旧版参数表",true);
   }
   return Error(key,"检查程序退出（"+value.Exit+"）。请核对配套文件是否完整。");
  }
  try{
   var j=J.Parse(value.Text.TrimStart('\uFEFF')) as Obj;
   if(j==null||j["format"].Str()!="rotationlab/"+key)return Error(key,"未识别的版本信息。请更新同一套文件。");
   var version=j["version"].Str();
   if(!Regex.IsMatch(version,@"\A[A-Za-z0-9._-]{1,32}\z"))return Error(key,"版本字段损坏。");
   if(j["contract"]?.GetValueKind()!=JsonValueKind.Number||j["contract"].D()!=Contract)
    return Error(key,$"接口版本不符，桌面需要第 {Contract} 版。",version);
   string[] Read(string id)=>j[id] is Arr a&&a.Count<=512&&a.All(x=>x?.GetValueKind()==JsonValueKind.String)?
    a.Select(x=>x.Str()).Distinct().ToArray():[];
   if(key=="engine")return EnginePart(Read("flags").Concat(Read("features").Where(f=>EnemyFeatures.Contains(f)||FeedbackFeatures.Contains(f)||
    f is "enemy-decisions" or "enemy-memory" or "enemy-targeting" or "enemy-strategy" or "enemy-poise" or "enemy-coordination" or "enemy-contact-windows" or "scene-defeat-particles" or "normal-restart")).ToArray(),version,false);
   if(key=="commands"){
    var tools=Read("tools");
    if(j["protocol"]?.GetValueKind()!=JsonValueKind.Number||j["protocol"].D()!=PipeProtocol)return Error(key,"本机通信协议不匹配。",version);
    var missing=RequiredTools.Except(tools).FirstOrDefault();
    if(missing!=null||!Read("examples").Contains("icd"))return Error(key,"缺少 "+(missing??"附着复测")+"。请同步 mcp/server.cjs。",version);
    return new(key,Title(key),"ready",version,$"{tools.Length} 项工具，通信协议 {PipeProtocol}。检查不连接助手，也不更改授权。",tools);
   }
   var operations=Read("commands");
   if(RequiredOperations.Except(operations).Any())return Error(key,"命令不完整。请更新 core 文件夹。",version);
   var runtime=j["runtime"].Str();
   if(!Regex.IsMatch(runtime,@"\A\d{1,3}(\.\d{1,4}){2}\z"))return Error(key,"运行环境版本无效。",version);
   bool feedback=FeedbackFeatures.All(Read("features").Contains);
   return new(key,Title(key),feedback?"ready":"partial",version,"已载入排轴、图鉴与规则接口。Node.js "+runtime+"。"+
    (feedback?"":"首领状态、技能反馈、形态段数、普攻记录或目标提示不完整。请同步 core 文件夹。"),operations);
  }catch(JsonException){return Error(key,"版本信息不完整或无法读取。");}
 }

 // Bound both pipes, close stdin even for old servers and kill the entire
 // child tree on timeout. Nothing in a probe needs the active save directory.
 internal static async Task<Output> Read(ProcessStartInfo info,string input,CancellationToken token){
  using var p=Process.Start(info)??throw new IOException();
  using var stop=token.Register(()=>{try{p.Kill(true);}catch{}});
  static async Task<string> Drain(StreamReader reader,CancellationToken ct){
   var result=new StringBuilder();var buffer=new char[4096];
   for(;;){
    int n=await reader.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false);
    if(n==0)return result.ToString();
    if(result.Length+n>65536)throw new InvalidDataException("版本信息过大。");
    result.Append(buffer,0,n);
   }
  }
  try{
   var output=Drain(p.StandardOutput,token);var error=Drain(p.StandardError,token);
   if(input!=null)await p.StandardInput.WriteAsync(input.AsMemory(),token).ConfigureAwait(false);
   p.StandardInput.Close();
   await Task.WhenAll(output,error,p.WaitForExitAsync(token)).WaitAsync(token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();
   return new(p.ExitCode,await output,await error);
  }finally{
   try{if(!p.HasExited)p.Kill(true);}catch{}
  }
 }
 internal static async Task<RuntimeReport> Inspect(string root,int milliseconds=8500,CancellationToken token=default){
  async Task<RuntimePart> Check(string key,string file){
   string path=Path.Combine(root,file),node=Path.Combine(root,Node);
   if(!File.Exists(path))return Error(key,"缺少 "+file+"。");
   if(key!="engine"&&!File.Exists(node))return Error(key,"缺少 "+Node+"。");
   using var stop=CancellationTokenSource.CreateLinkedTokenSource(token);
   stop.CancelAfter(milliseconds);
   try{
    var info=key switch{
     "engine"=>StartInfo(path,root,"-lab-capabilities"),
     "bridge"=>StartInfo(node,root,Adapter),
     _=>StartInfo(node,root,Server,"--lab-capabilities")
    };
    var response=await Read(info,key=="bridge"?"{\"cmd\":\"capabilities\"}":null,stop.Token).ConfigureAwait(false);
    token.ThrowIfCancellationRequested();
    var part=Parse(key,response);
    if(part.Status=="ready"&&key=="engine"){
     var missing=Helpers.Where(f=>!File.Exists(Path.Combine(root,f))).ToList();
     if(missing.Count>0)return part with {Status="partial",Message="缺少 "+string.Join("、",missing)+"。请恢复 core 文件夹。"};
    }
    return part;
   }catch(Exception)when(stop.IsCancellationRequested){
    token.ThrowIfCancellationRequested();
    return Error(key,"检查超时，已停止本次检查。请稍后重试。");
   }catch(InvalidDataException){return Error(key,"检查结果过大。请核对文件。");}
   catch(Exception){return Error(key,"无法读取 "+file+" 的运行信息，请核对文件与访问权限。");}
  }
  token.ThrowIfCancellationRequested();
  var checks=await Task.WhenAll(Check("engine",Engine),Check("bridge",Adapter),Check("commands",Server)).ConfigureAwait(false);
  token.ThrowIfCancellationRequested();
  return new(checks[0],checks[1],checks[2],DateTime.Now);
 }
 static readonly SemaphoreSlim Gate=new(1,1);
 sealed record Snapshot(string stamp,RuntimeReport report);
 static volatile Snapshot cached=new("",null);
 internal static RuntimeReport Latest=>cached.report;
 static string Stamp(string root){
  var mark=new StringBuilder(root);
  foreach(var file in new[]{Engine,Node,Adapter,Server}.Concat(Helpers)){
   try{
    var info=new FileInfo(Path.Combine(root,file));
    mark.Append('|').Append(info.Exists?info.LastWriteTimeUtc.Ticks:0).Append(':').Append(info.Exists?info.Length:0);
   }catch{mark.Append("|?");}
  }
  return mark.ToString();
 }
 internal static async Task<RuntimeReport> Get(bool force=false,CancellationToken token=default){
  await Gate.WaitAsync(token).ConfigureAwait(false);
  try{
   var root=Root;var stamp=Stamp(root);
   if(!force&&cached.report!=null&&cached.stamp==stamp)return cached.report;
   var review=await Task.Run(()=>Inspect(root,token:token),token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();
   if(stamp!=Stamp(root))throw new RuntimeMismatch("检查时文件发生变化，请重新检查。");
   cached=new(stamp,review);return review;
  }finally{Gate.Release();}
 }
 internal static async Task Require(string op,CancellationToken token=default,bool track=false,J plan=null){
  var report=await Get(token:token).ConfigureAwait(false);
  if(report.Problem(op,track,plan?["enemyBehavior"]?["mode"].Str() is "auto" or "fixed") is {} why)throw new RuntimeMismatch(why);
  if(!report.Engine.Has("normal-restart")&&plan?["steps"] is Arr steps&&steps.Any(a=>a?["params"].Str().Contains("restart_gap")==true))
   throw new RuntimeMismatch("本方案含第三枪后重起的录像试验，请更新 engine/gcsim.exe 后重新模拟。");
  if(!report.Engine.Has("scene-defeat-particles")&&plan?["enemyBlueprint"]?["program"]?["scene"]?["units"] is Arr units&&
    units.Any(u=>u?["defeatParticles"].I()>0))
   throw new RuntimeMismatch("本关卡含击破产球，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
  if(plan?["enemyBehavior"]?["mode"].Str() is "auto" or "fixed"){
   var behaviors=plan["enemyBehavior"]?["graph"]?["program"]?["behaviors"]??plan["enemyBlueprint"]?["program"]?["behaviors"];
   if(!report.Engine.Has("enemy-contact-windows")&&(behaviors==null&&plan["monster"]?["id"].I()==9||
    behaviors is Arr attacks&&attacks.Any(a=>a["moves"] is Arr moves&&moves.Any(m=>
     m["continuousCharge"]!=null||m["haltOnHit"]!=null||m["contactFrames"]!=null))))
    throw new RuntimeMismatch("本方案含敌人连续突进或连击倍率，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
   if(!report.Engine.Has("enemy-poise")&&behaviors is Arr actors&&actors.Any(a=>
    a["poiseLimit"].D()>0||a["poiseDelay"].D()>0||a["poiseRegen"].D()>0||a["poiseBreak"].D()>0||
    a["moves"] is Arr moves&&moves.Any(m=>m["armorFrames"].D()>0)))
    throw new RuntimeMismatch("本方案含敌人韧性或霸体设置，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
   if(!report.Engine.Has("enemy-coordination")&&behaviors is Arr teams&&teams.Any(a=>a["moves"] is Arr moves&&
    moves.Any(m=>m["command"]!=null)))
    throw new RuntimeMismatch("本方案含敌人协同出招，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
   if(!report.Engine.Has("enemy-strategy")&&behaviors is Arr choices&&choices.Any(a=>a["moves"] is Arr moves&&
    moves.Any(m=>m["strategy"]!=null)))
    throw new RuntimeMismatch("本方案含敌人选招策略，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
   if(!report.Engine.Has("enemy-targeting")&&behaviors is Arr profiles&&profiles.Any(p=>
    p["sightMargin"]!=null||p["moveMargin"]!=null||p["reacquireFrames"]!=null||p["targetLeader"]!=null))
    throw new RuntimeMismatch("本方案含敌人追击或协同选敌设置，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
   if(!report.Engine.Has("enemy-memory")&&behaviors is Arr all&&all.Any(a=>a["moves"] is Arr moves&&moves.Any(m=>
    m["focusFrames"]!=null||m["restFrames"]!=null||m["streakLimit"]!=null||m["streakFrames"]!=null)))
    throw new RuntimeMismatch("本方案含招式记忆，当前引擎不支持。请更新 engine/gcsim.exe 后重新模拟。");
  }
  string file=op switch{"live"=>"core/live.cjs","optimize"=>"core/optimizer.cjs",_=>null};
  if(file!=null&&!File.Exists(Path.Combine(Root,file)))throw new RuntimeMismatch("缺少 "+file+"。");
 }
}
