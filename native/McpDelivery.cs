namespace Rotation;

partial class MainWin {
 string mcpOptimizeId;
 sealed record McpExportGrant(string Id,McpJob Source,string Destination);
 McpExportGrant mcpExport;

 void ToggleMcpOptimizer(){
  if(mcpDebugId==null)return;
  if(mcpOptimizeId!=null){
   mcpOptimizeId=null;
   foreach(var job in mcpJobs.Values.Where(x=>x.Kind=="optimization").ToArray()){
    job.Stop();mcpJobs.Remove(job.Id);
   }
  }else mcpOptimizeId=McpId();
  Mcp.Notify();
 }
 static Obj McpOptimizerSettings(Obj args,J frozen){
  if(frozen["duration"].D()>60||frozen["targets"].I()>(frozen["monster"]?["id"].I()==9?6:5)||frozen["cycles"].I()>12)throw new McpException("budget_exceeded","请先生成 60 秒、5 个目标、12 个循环以内的临时运行");
  int frame=McpEditCommands.Int(args,"frame",0,(int)Math.Floor(frozen["duration"].D()*60));
  int samples=TrialInt(args,"samples",1,1,2),verify=TrialInt(args,"verify",samples,samples,4);
  var goal=McpText(args,"metric","cumulativeDamage");
  int actor=TrialInt(args,"actorIndex",0,0,frozen["team"].AsArray().Count-1);
  Arr field=goal switch{
   "cumulativeDamage"=>new Arr(5),
   "atk"=>new Arr(6,actor,8),"em"=>new Arr(6,actor,10),"critRate"=>new Arr(6,actor,12),"critDamage"=>new Arr(6,actor,13),
   "energy"=>new Arr(6,actor,2),"hp"=>new Arr(6,actor,0),
   _=>throw new McpException("unsupported_capability","仅支持固定帧累计伤害和已列明的角色面板数值")
  };
  string mode=McpText(args,"mode","max");
  if(mode is not ("min" or "max" or "target" or "ge" or "le"))throw McpEditCommands.Bad("未知目标方向");
  double value=mode is "min" or "max"?0:McpEditCommands.Number(args,"value",-1e12,1e12);
  if(args["pieces"] is not Arr {Count:1 or 2} input)throw McpEditCommands.Bad("一次请选择一到两个圣遗物部位");
  var pieces=new Arr();
  foreach(var item in input){
   if(item is not Obj piece||piece["vars"] is not Arr {Count:>0 and <=4} variables)throw McpEditCommands.Bad("每个待优化部位需要 1 至 4 个副词条行号");
   int who=McpEditCommands.Int(piece,"who",0,frozen["team"].AsArray().Count-1),slot=McpEditCommands.Int(piece,"slot",0,4);
   var vars=new Arr();
   foreach(var raw in variables){
    if(raw is not Obj v)throw McpEditCommands.Bad("副词条变量无效");
    int row=McpEditCommands.Int(v,"row",0,3);
    string key=McpText(v,"key","");
    if(key is not ("" or "*" or "hp" or "hp%" or "atk" or "atk%" or "def" or "def%" or "er" or "em" or "cr" or "cd"))
     throw new McpException("invalid_substats","此属性不是合法圣遗物副词条");
    double low=v.ContainsKey("min")?McpEditCommands.Number(v,"min",0,99999):0;
    double high=v.ContainsKey("max")?McpEditCommands.Number(v,"max",0,99999):99999;
    vars.Add(new Obj{["row"]=row,["key"]=key,["min"]=low,["max"]=high});
   }
   pieces.Add(new Obj{["who"]=who,["slot"]=slot,["vars"]=vars,["initial"]=TrialInt(piece,"initial",-1,-1,4)});
  }
  return new Obj{["seed"]=TrialInt(args,"seed",frozen["fixedSeed"].I(12345),1,int.MaxValue),["budget"]=TrialInt(args,"budget",6,1,16),
   ["samples"]=samples,["verify"]=verify,["pieces"]=pieces,
   ["goals"]=new Arr(new Obj{["kind"]="frame",["frame"]=frame,["path"]=field,["mode"]=mode,["weight"]=1,["value"]=value,["label"]=goal})};
 }
 Obj McpOptimize(Obj args){
  RequireMcpDebug(args);
  if(mcpOptimizeId==null||McpText(args,"optimizationId")!=mcpOptimizeId)throw new McpException("permission_denied","请在桌面单独开启合法副词条优化");
  if(ReplayedJob(args,"optimization") is {} previous)return McpJobSummary(previous);
  var from=McpRunFrom(args);
  var p=(from?.Plan??plan).Copy();
  if(from==null){p.AsObject().Remove("rules");p.AsObject().Remove("elementRules");}
  var settings=McpOptimizerSettings(args,p);
  var job=new McpJob{Kind="optimization",Source=from?.Id??"current",DocumentId=from?.DocumentId,Revision=from?.Revision};
  return StartMcpJob(job,args,async token=>{
   var request=new Obj{["cmd"]="bounds",["settings"]=settings,["plan"]=p};
   try{await OptimizeRequest(request,token,_=>{},job.TempRoot);}
   catch(Exception e)when(!token.IsCancellationRequested){throw new McpException("invalid_substats",e.Message);}
   token.ThrowIfCancellationRequested();
   request["cmd"]="optimize";
   var data=await OptimizeRequest(request,token,progress=>{
    int n=progress["done"].I(),all=Math.Max(1,progress["limit"].I());
    job.Progress=progress["stage"].Str()=="复核"?80+18*n/all:15+65*n/all;
   },job.TempRoot);
   job.Summary=new Obj{["previewOnly"]=true,["seed"]=settings["seed"].Copy(),["inputDigest"]=McpHash(p.ToJsonString()),
    ["goal"]=settings["goals"][0].Copy(),["base"]=data["base"].Copy(),["count"]=data["count"].I(),
    ["exhaustive"]=data["exhaustive"].Yes(),["spaceSize"]=data["size"].Str(),["meta"]=data["meta"].Copy(),
    ["verify"]=data["verify"].Copy(),["evaluationSeed"]=data["evaluationSeed"].Copy(),["candidates"]=data["finalists"].Copy()};
  });
 }
 static bool CanExportRule(McpJob job)=>job?.Kind=="simulation"&&job.Phase=="completed"&&job.Plan?["rules"]?["package"]?["source"]!=null;
 void GrantMcpExport(McpJob job,string file){
  if(mcpDebugId==null||!CanExportRule(job)||!mcpJobs.ContainsKey(job.Id)||mcpWorking!=null)
   throw new McpException("result_unavailable","请选择仍然有效的已完成规则试排，并等待当前任务结束");
  if(!Path.IsPathFullyQualified(file)||!file.EndsWith(".rule.json",StringComparison.OrdinalIgnoreCase)||
     !Directory.Exists(Path.GetDirectoryName(file))||File.Exists(file)||Directory.Exists(file))
   throw new McpException("destination_exists","请在已有文件夹内选择全新的 .rule.json 文件，不允许覆盖旧版本");
  mcpExport=new(McpId(),job,Path.GetFullPath(file));Mcp.Notify();
 }
 void ChooseMcpExport(){
  if(mcpExport!=null){mcpExport=null;Mcp.Notify();return;}
  var choices=mcpJobs.Values.Where(CanExportRule).OrderByDescending(v=>v.Sequence).ToArray();
  if(choices.Length==0){Warn("请先在临时方案中运行一次带直伤规则包的试排（例如冰翎、乘区对照）。");return;}
  var win=Dialog(mcpWindow,"核准一次规则包副本导出",720,430);
  var list=new ListBox{ItemsSource=choices.Select(j=>{
   var s=j.Plan["rules"]["package"]["source"];return $"{j.Id[..8]}    {j.Plan["title"]}   ·   {s["name"]}   v{s["revision"]}";
  }).ToList(),SelectedIndex=0,Background=B(PanelBg),Foreground=B(White)};
  win.Content=Docked(list,top:Block(Para("选择已完成的运行，再指定一个全新的 .rule.json 文件。仅发布源图和编译规则的独立副本，赋予新编号和修订 1。不会替换现有版本、迁移引用或写入默认规则。撤回时保留旧版本即可。",Gold),Bar,10),
   bottom:Block(Wrap(Btn("选择新文件并授权一次",()=>{
    if(list.SelectedIndex<0)return;
    var job=choices[list.SelectedIndex];
    var picker=new Microsoft.Win32.SaveFileDialog{FileName="规则副本-"+job.Id[..8]+".rule.json",AddExtension=true,DefaultExt=".rule.json",Filter="规则包副本|*.rule.json"};
    if(picker.ShowDialog(win)!=true)return;
    try{GrantMcpExport(job,picker.FileName);win.Close();}catch(McpException ex){Warn(ex.Message);}
   },true),Btn("取消",win.Close)),Bar,8));
  win.ShowDialog();
 }
 static void WriteMcpExport(string target,string json){
  string stage=target+"."+McpId()+".tmp";
  try{
   using(var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    stream.Write(Encoding.UTF8.GetBytes(json));stream.Flush(true);
   }
   File.Move(stage,target,false);
  }catch(IOException){throw new McpException("destination_conflict","导出位置已被占用或不可写，未覆盖已有文件");}
  catch(UnauthorizedAccessException){throw new McpException("destination_unavailable","选定位置不可写");}
  finally{try{if(File.Exists(stage))File.Delete(stage);}catch(IOException){}}
 }
 Obj McpExportPackage(Obj args){
  RequireMcpDebug(args);
  if(ReplayedJob(args,"export") is {} previous)return McpJobSummary(previous);
  if(mcpExport is not {} approval||McpText(args,"exportId")!=approval.Id||McpText(args,"runId")!=approval.Source.Id||!mcpJobs.ContainsKey(approval.Source.Id))
   throw new McpException("permission_denied","需由桌面用户单独选择运行和全新目标文件，只允许导出该规则包副本一次");
  var source=approval.Source;
  var job=new McpJob{Kind="export",Source=source.Id};
  mcpExport=null;
  return StartMcpJob(job,args,async token=>{
    var publisher=new RuleBook(Path.Combine(job.TempRoot,"publish"),token);
    var original=source.Plan["rules"]["package"];
    var copy=RuleBook.CloneDefinition(original["source"]);
    var package=RuleBook.Portable(await publisher.PublishSource(copy));
    token.ThrowIfCancellationRequested();job.Progress=35;
    // A clean consumer has no access to the source rule library.
    string json=package.ToJsonString(Pretty);
    var fresh=new RuleBook(Path.Combine(job.TempRoot,"clean"),token);
    await fresh.Start();await fresh.Import(J.Parse(json));
    var validated=await fresh.Compile();
    if(validated["hash"].Str()!=package["hash"].Str())throw new McpException("package_mismatch","独立重编译的规则摘要不一致");
    token.ThrowIfCancellationRequested();job.Progress=65;
    var test=source.Plan.Copy();test["rules"]["package"]=validated.Copy();
    var replay=await Bridge("run",test,null,token,job.TempRoot);
    if(!J.DeepEquals(replay["frames"],source.Data["frames"])||!J.DeepEquals(replay["hits"],source.Data["hits"])||
       replay["total"].D()!=source.Data["total"].D())throw new McpException("replay_mismatch","副本重放与已选运行不同，已取消导出");
    job.Summary=new Obj{["packageId"]=copy["id"].Str(),["revision"]=copy["revision"].I(),["hash"]=package["hash"].Str(),
     ["originalId"]=original["source"]["id"].Str(),["sourceRunId"]=source.Id,["seed"]=test["fixedSeed"].I(),
     ["verifiedReplay"]=true,["hitCount"]=replay["hits"].AsArray().Count,["changedReferences"]=0,["overwritten"]=false};
    job.Commit=()=>WriteMcpExport(approval.Destination,json);
  });
 }
}
