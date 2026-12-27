namespace Rotation;

partial class MainWin {
 static async Task ConfigureMcpElements(J p,Obj args,CancellationToken token){
  string mode=McpText(args,"elementMode","native");
  if(mode=="native"){
   if(args.ContainsKey("experiment"))throw new McpException("unsupported_capability","实验改动必须在副本上明确启用 elementMode=local");
   p.AsObject().Remove("elementRules");return;
  }
  if(mode is not ("local" or "compare"))throw McpEditCommands.Bad("未知的元素规则模式");
  if(p["elementRules"]?["package"] is not Obj package||package["source"] is not Obj source)
   throw new McpException("unsupported_capability","方案中没有已绑定的元素规则包，可选择 reaction 教学样例");
  if(args["experiment"] is Obj experiment){
   if(mode!="local")throw new McpException("unsupported_capability","实验参数只允许用于局部启用的临时副本");
   string reaction=McpEditCommands.Text(experiment,"reactionId",96),attribute=McpEditCommands.Text(experiment,"attributeId",96);
   var copy=(Obj)source.Copy();
   string digest=McpHash(copy.ToJsonString()+"|"+experiment.ToJsonString());
   copy["id"]="mcp."+digest[..20];copy["revision"]=1;
   string name=source["name"].Str();copy["name"]=name[..Math.Min(name.Length,70)]+" · MCP 实验";
   var row=(copy["reactions"] as Arr)?.SingleOrDefault(r=>r["id"].Str()==reaction);
   var input=(row?["formula"]?["attributes"] as Arr)?.SingleOrDefault(a=>a["id"].Str()==attribute);
   if(input==null||input["unit"].Str() is not ("number" or "factor" or "amount" or "percent"))
    throw new McpException("unsupported_capability","此反应或数值属性不存在，请先阅读 read_rule_set");
   input["value"]=McpEditCommands.Number(experiment,"value",-10000,10000);
   var request=new Obj{["op"]="element-pack",["set"]=copy};
   package=(await Bridge("rules",null,new Obj{["request"]=request},token)).AsObject();
  }
  p["elementRules"]=ElementLibrary.Binding(package,mode,McpFlag(args,"trace"));
 }
 Obj McpRuleSet(Obj args){
  var job=McpRunFrom(args);
  J p=job?.Plan??plan;
  Obj Cores(string key){
   var binding=p[key];var package=binding?["package"];var src=package?["source"];
   var details=new Obj{["mode"]=binding?["mode"]?.Str()??"native",["trace"]=binding?["trace"]?.Yes()??false,["bound"]=src!=null};
   if(src==null)return details;
   foreach(string field in new[]{"id","revision","name"})details[field]=src[field].Copy();
   details["hash"]=package["hash"].Copy();
   if(key=="rules"){
    details["steps"]=binding["steps"].Copy();details["ports"]=src["ports"].Copy();
   }else{
    details["elements"]=McpArr((src["elements"] as Arr??new Arr()).Select(e=>new Obj{["id"]=e["id"].Str(),["name"]=e["name"].Str(),["code"]=e["code"].I()}));
    details["reactions"]=McpArr((src["reactions"] as Arr??new Arr()).Select(r=>new Obj{["id"]=r["id"].Str(),["name"]=r["name"].Str(),["rulePath"]=r["path"].Str(),
     ["trigger"]=r["trigger"].Str(),["aura"]=r["aura"].Str(),["attributes"]=r["formula"]?["attributes"].Copy()??new Arr()}));
   }
   return details;
  }
  return new Obj{["runId"]=job?.Id,["rules"]=Cores("rules"),["elements"]=Cores("elementRules")};
 }
 Obj McpRuntimeRows(Obj args,bool fields){
  var job=McpRunFrom(args);
  J data=job?.Data??result;
  J report=fields?data?["trace"]:data?["elementRun"];
  var rows=report?[fields?"entries":"records"] as Arr;
  if(rows==null||!fields&&report["trace"]?.Yes()!=true)throw new McpException("trace_unavailable",
    fields?"此结果没有领域记录，请开启 fieldTrace 重新试排":"此结果没有元素记录，请启用元素规则并在试排时开启 trace");
  int start=McpReadInt(args,"fromFrame"),end=McpReadInt(args,"toFrame",int.MaxValue),offset=McpReadInt(args,"offset"),limit=McpBounded(args,"limit",60,1,200);
  if(start>end)throw McpEditCommands.Bad("fromFrame 不得超过 toFrame");
  string state=McpText(args,fields?"state":"kind"),key=McpText(args,fields?"slot":"reactionId");
  int target=McpReadInt(args,"target",-1);
  var matches=rows.Where(r=>(!fields||r["kind"].Str()=="object")&&r["frame"].I()>=start&&r["frame"].I()<=end&&
   (state==""||r[fields?"state":"kind"].Str()==state)&&(key==""||r[fields?"slot":"reaction"].Str()==key)&&(target<0||r["target"].I(-1)==target)).ToList();
  var page=matches.Skip(offset).Take(limit).ToList();
  var items=new Arr();
  foreach(var r in page){
   var entry=r.Copy().AsObject();
   if(entry["path"]!=null){entry["rulePath"]=entry["path"].Copy();entry.Remove("path");}
   items.Add(entry);
  }
  return new Obj{["runId"]=job?.Id,["offset"]=offset,["total"]=matches.Count,["nextOffset"]=McpNextOffset(offset,items.Count,matches.Count),
   ["records"]=items,["dropped"]=report["dropped"]?.I()??0,["excluded"]=report["excluded"]?.I()??0,["counts"]=report["counts"].Copy()};
 }
}
