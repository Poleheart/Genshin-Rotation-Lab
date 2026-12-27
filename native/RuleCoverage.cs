using static Rotation.RuleBook;
using static Rotation.FormulaNames;
namespace Rotation;

partial class MainWin {
 internal async Task<J> CheckRulePaths(J binding){
    var copy=plan.Copy();
    string stamp=plan.ToJsonString();
    copy["rules"]=binding;
    var manifest=await Bridge("manifest",copy);
    if(stamp!=plan.ToJsonString())throw new InvalidOperationException("方案已修改，请重新核对接管清单。");
    return manifest;
 }
}

sealed partial class RulesPane {
 internal J PlannedPaths {get;private set;}
 internal Task CheckPaths()=>Guard(async()=>{
    var stamp=doc.ToJsonString();
    PlannedPaths=null;
    var paths=await w.CheckRulePaths(RuleBook.Binding(await book.Compile(),"local"));
    if(stamp!=doc.ToJsonString())throw new InvalidOperationException("草稿已修改，请重新核对接管清单。");
    PlannedPaths=paths;SetTab(4);
    Say("已核对当前草稿与队伍的接管清单，未改变方案。");
 });
 static string Route(string key)=>Paths.GetValueOrDefault(key,"其他 · "+key);
 static string Counts(J run){
    if(run?["coverage"] is not Obj counts)return "";
    return string.Join("  ·  ",counts.Select(x=>Route(x.Key)+" "+x.Value.I()));
 }
 void Coverage(){
   var run=Trace?["ruleRun"];
   var coverage=run?["coverage"] as Obj;
   inspect.Children.Add(T("启用当前草稿时",Blue,13,true));
   var m=PlannedPaths;
   if(m==null){
     inspect.Children.Add(Para("点击「接管清单」核对当前队伍、装备挂载和草稿。"));
   }else{
     inspect.Children.Add(Para("蓝图计算　"+string.Join("、",List(m,"steps").Select(x=>Route(x.Str()))),Green));
     if(m["providers"] is Obj sources&&sources.Count>0){
        foreach(var (key,site) in sources){
           inspect.Children.Add(Para(RuleOffer.Builtins.GetValueOrDefault(key,key),Gold));
           inspect.Children.Add(Para("挂载　"+site.Str()));
        }
        inspect.Children.Add(Para("在原生命中时点替代附加值，先于反应判定。原生公式列也会读到本次替代值。要比较原装备效果，请切回原生复算。"));
     }
     inspect.Children.Add(Para("保留原生　"+string.Join("、",List(m,"native").Select(x=>Route(x.Str())))));
     inspect.Children.Add(Para("元素附着、怪物机制、护盾和扣血仍由原生处理。"));
   }
   inspect.Children.Add(T("上次运行的样本",Blue,13,true));
   if(coverage==null){inspect.Children.Add(Para("还没有可用的规则运行记录。"));return;}
   inspect.Children.Add(Para(run["id"].Str()+"  v"+run["revision"].I()+"　"+(standalone?"对照副本":run["mode"].Str()=="local"?"局部启用":"只读对照")));
   var steps=List(run["manifest"],"steps").Select(x=>x.Str()).ToHashSet();
   foreach(var (key,total) in coverage){
      bool local=steps.Contains(key);
      inspect.Children.Add(Para((local?"蓝图　":"原生　")+Route(key)+"　× "+total.I(),local?Green:White));
   }
   if(coverage.ContainsKey("untagged"))inspect.Children.Add(Para("未标注伤害类型的请求包括部分零伤害附着，不能套用普通直伤公式。"));
   if(!run["trace"].Yes())inspect.Children.Add(Para("本次未采集逐击轨迹。使用「对照副本」可查看冻结输入。"));
   foreach(var issue in List(run,"diagnostics").Take(20))
     inspect.Children.Add(Para("F"+issue["frame"].I()+"　"+issue["name"].Str()+"　"+issue["reason"].Str(),Gold));
   var extra=List(run,"diagnostics").Count-20;
   if(extra>0)inspect.Children.Add(Para("其余 "+extra+" 条请查看命中表。"));
 }
}
