using static Rotation.InventoryView;
namespace Rotation;

// 从白名单重新构造所有字段。角色、装备、材料和队伍编号只在本次预览内稳定。
// 不接收原始文件，不将备注、标题、角色名、物品名、脚本或事件消息复制到摘要。
sealed class InventoryDigest {
 internal static readonly (string Key,string Label)[] Fields=[
    ("coverage","覆盖与更新时间"),("limits","占用与缺失统计"),("trial","基线与试算"),
    ("team","所选角色练度"),("equipment","装备与借用关系"),("resources","成本、余额和缺口"),("cycle","能量、等待与关键帧")];
 readonly Obj sections=new();
 readonly Dictionary<string,string> aliases=new();
 string Alias(string type,string key){
   string id=type+"."+key;
   if(!aliases.TryGetValue(id,out var value)){
    do{value=type+"-"+Guid.NewGuid().ToString("N")[..6];}while(aliases.ContainsValue(value));
    aliases[id]=value;
   }
   return value;
 }
 public string[] Available=>Fields.Select(f=>f.Key).Where(sections.ContainsKey).ToArray();
 static J OptionalNumber(J n)=>n==null?null:n.D();
 static string DayOnly(J time)=>DateTimeOffset.TryParse(time.Str(),CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)?day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):null;
 static string ActorKey(string id)=>id.StartsWith("aether",StringComparison.Ordinal)||id.StartsWith("lumine",StringComparison.Ordinal)?"traveler":id;
 static string Group(string type)=>type switch{"now" or "upgrade" or "need" or "risk"=>type,_=>"unknown"};
 static string Slot(int n)=>n switch{0=>"flower",1=>"plume",2=>"sands",3=>"goblet",4=>"circlet",5=>"weapon",_=>"unknown"};
 public InventoryDigest(InventorySnapshot snapshot,Arr plans=null,J report=null,J selected=null,J verified=null){
   var items=snapshot.Items;
   var coverage=new Obj();
   foreach(var kind in Kinds){
    var rows=items.Where(x=>x["kind"].Str()==kind&&!x["missing"].Yes()).ToList();
    var stamp=DayOnly(snapshot.State["updates"]?[kind]);
    coverage[kind]=new Obj{{"records",rows.Count},{"provided",stamp!=null},{"lastImport",stamp}};
   }
   sections["coverage"]=coverage;
   sections["limits"]=new Obj{
     {"notFound",items.Count(x=>x["missing"].Yes())},{"notVerifiedInLastBatch",snapshot.History.LastOrDefault(b=>b["operation"].Str()!="调整预留")?["review"].I()??0},
     {"unknownQuantities",items.Count(x=>x["kind"].Str()=="materials"&&x["count"]==null&&!x["missing"].Yes())},
     {"cannotBorrow",items.Count(x=>x["pinned"].Yes()&&!x["missing"].Yes())},{"reservedGear",items.Count(x=>x["reserve"].Str()!=""&&!x["missing"].Yes())}};
   if(plans==null||report==null||selected==null)return;
   var map=items.ToDictionary(x=>x["id"].Str());
   var before=report["base"];var after=selected["outcome"];
   var goal=report["goal"].Str() switch{"window"=>"window","wait"=>"wait","total"=>"total",_=>"dps"};
   var sign=goal=="wait"?-1:1;
   var checkedAgain=verified!=null&&verified["row"]?["proof"].Str()==selected["proof"].Str();
   var reportId=Alias("N",selected["number"].Str());
   var stat=report["stats"];
   sections["trial"]=new Obj{{"candidate",reportId},{"source","inventory"},{"goal",goal},{"status",Group(selected["group"].Str())},
     {"teams",plans.Count},{"samples",report["samples"].I()},{"evaluated",stat["assessed"].I()},{"limit",stat["budget"].I()},
     {"complete",stat["complete"].Yes()},{"baseline",before[goal].D()},{"result",after[goal].D()},{"delta",selected["delta"].D()*sign},
     {"upgradeDelta",selected["upgradeDelta"].D()*sign},{"replayed",checkedAgain},{"canApply",checkedAgain&&verified["applicable"].Yes()},
     {"constraintsPassed",after["losses"].AsArray().Count==0},{"payable",selected["payment"]["ok"].Yes()}};
   bool gap=report["gap"]!=null,swap=report["gap"]?["baseline"].Str()=="equipped";
   if(gap){
    sections["trial"][swap?"swapEquipped":"emptySlots"]=true;
    if(swap&&report["gap"]["solo"].Yes()){
     sections["trial"]["practice"]=true;
     sections["trial"]["canApply"]=false;
    }
    if(swap&&report["gap"]["allParts"].Yes())sections["trial"]["allParts"]=true;
    if(report["gap"]["filters"] is Arr filters){
     sections["trial"]["filteredSlots"]=filters.Count;
     sections["trial"]["specifiedSlots"]=filters.Count(x=>x["specified"].Yes());
     sections["trial"]["combinations"]=report["gap"]["combinations"].Str();
    }
   }
   string Team(int t)=>Alias("T",t.ToString());
   string Actor(string id)=>Alias("C",ActorKey(id));
   var roles=new Arr();var rosters=new Dictionary<string,string>();
   foreach(var info in report["roles"].AsArray()){
    var t=info["team"].I();var who=info["who"].I();
    var c=plans[t]["team"][who];var id=c["id"].Str();
    var reference=info["ref"].Str();
    rosters[reference]=Actor(id);
    var record=info["character"].Yes()?items.First(x=>x["kind"].Str()=="characters"&&x["key"].Str()==id&&!x["missing"].Yes()):c;
    roles.Add(new Obj{{"team",Team(t)},{"role",Actor(id)},{"inventoryLevel",gap||info["character"].Yes()},
     {"level",record["level"].I()},{"cap",record["cap"].I()},{"constellation",record["cons"].I()},
     {"baseTalents",new Arr(record["talents"].AsArray().Take(3).Select(x=>(J)x.I()).ToArray())}});
   }
   sections["team"]=roles;
   var gear=new Arr();
   foreach(var choice in selected["swaps"].AsArray()){
    var x=map[choice["id"].Str()];
    string from=x["location"].Str();
    gear.Add(new Obj{{"team",Team(choice["team"].I())},{"role",Actor(choice["owner"].Str())},
      {"slot",Slot(choice["slot"].I())},{"item",Alias("I",x["id"].Str())},{"star",x["star"].I()},{"level",x["level"].I()},
      {"borrowed",choice["borrowed"].Yes()},{"from",from==""?null:Actor(from)},{"ownerKnown",x["location"]!=null},
      {"reserved",x["reserve"].Str()!=""},{"fixed",x["pinned"].Yes()}});
   }
   sections["equipment"]=gear;
   var payment=selected["payment"];
   var expenses=new Arr();var steps=new Arr();var xp=new Arr();var synthesis=new Arr();
   foreach(var line in payment["lines"].AsArray()){
     var item=new Obj{{"item",Alias("M",line["key"].Str())},{"currency",line["key"].Str()=="Mora"}};
     foreach(var key in new[]{"actual","held","available","need","used","made","left","gap"})item[key]=OptionalNumber(line[key]);
     expenses.Add(item);
   }
   foreach(var request in selected["requests"].AsArray())foreach(var step in request["steps"].AsArray()){
    var key=step["kind"].Str();
    if(key is not ("auto" or "skill" or "burst" or "level" or "ascension" or "weaponLevel" or "weaponAscension"))continue;
    steps.Add(new Obj{{"role",rosters[request["role"].Str()]},{"kind",key},{"from",step["from"].I()},{"to",step["to"].I()}});
   }
   foreach(var v in payment["experience"].AsArray())xp.Add(new Obj{{"role",rosters[v["role"].Str()]},{"weapon",v["kind"].Str()=="weapon"},
     {"need",v["count"].I()},{"spent",v["spent"].I()},{"uncovered",v["uncovered"].I()},{"unknown",v["unknown"].Yes()},{"estimated",true}});
   foreach(var v in payment["crafts"].AsArray())synthesis.Add(new Obj{{"input",Alias("M",v["low"].Str())},{"used",v["count"].I()},
      {"output",Alias("M",v["key"].Str())},{"made",v["qty"].I()},{"mora",v["mora"].I()}});
   sections["resources"]=new Obj{{"payable",payment["ok"].Yes()},{"upgrades",steps},{"materials",expenses},{"experience",xp},{"crafts",synthesis}};
   var measurements=new Arr();var constraints=new Arr();var windows=new Arr();
   foreach(var team in after["teams"].AsArray()){
    int t=team["team"].I();var old=before["teams"][t];
    var window=new Obj{{"team",Team(t)},{"seconds",team["duration"].D()},{"ignoredEnergy",team["ignore"].Yes()},
      {"firstChangedHitFrame",OptionalNumber(team["first"])},{"baselineHits",old["hits"].I()},{"candidateHits",team["hits"].I()}};
    if(checkedAgain){
      var evidence=verified["details"][t];
      window["truncated"]=evidence["truncated"].Yes();
      foreach(var which in new[]{"before","after"}){
        var spans=new Arr();
        foreach(var mark in evidence[which].AsArray()){
          var phase=mark[2].Str()=="怪物阶段";
          if(!phase&&mark[2].Str()!="动作等待")continue;
          var refId=t+"."+mark[1].I();
          spans.Add(new Obj{{"kind",phase?"phase":"wait"},{"role",phase?null:rosters.GetValueOrDefault(refId,"fixed")},
            {"frame",mark[0].I()},{"to",mark[4].I()},{"energy",OptionalNumber(mark[5])},{"cap",OptionalNumber(mark[6])}});
        }
        window[which]=spans;
      }
    }
    if(team["range"] is J range&&range["active"].Yes()){
      window["from"]=range["from"].I();window["to"]=range["to"].I();window["contact"]=range["clock"].Str()=="contact";
      window["damage"]=new Arr((J)old["window"].D(),(J)team["window"].D());
    }
    windows.Add(window);
    foreach(var (a,i) in team["actors"].AsArray().Select((a,i)=>(a,i))){
      string key=a["ref"].Str();if(!rosters.TryGetValue(key,out var who))continue;
      var b=old["actors"][i];
      var line=new Obj{{"team",Team(t)},{"role",who},{"frame",a["energyFrame"].I()},{"beforeFrame",b["energyFrame"].I()},{"checks",a["energyChecks"].I()}};
      foreach(var field in new[]{"energy","er","crit","wait","bursts"})line[field]=new Arr((J)b[field].D(),(J)a[field].D());
      if(checkedAgain){
        var details=verified["details"][t];
        foreach(string name in new[]{"beforeBursts","afterBursts"})line[name]=new Arr(details[name].AsArray().Where(row=>row[1].I()==i).Select(row=>(J)row[0].I()).ToArray());
      }
      measurements.Add(line);
    }
   }
   foreach(var loss in after["losses"].AsArray()){
    var key=loss["kind"].Str();
    if(key is not ("crit" or "er" or "energy" or "wait" or "bursts" or "cycle" or "set" or "dps" or "window"))continue;
    constraints.Add(new Obj{{"role",loss["team"]!=null?Team(loss["team"].I()):rosters.GetValueOrDefault(loss["role"].Str(),"fixed")},{"kind",key},
      {"value",loss["value"].D()},{"need",loss["need"].D()},{"frame",OptionalNumber(loss["frame"])},{"to",OptionalNumber(loss["to"])}});
   }
   sections["cycle"]=new Obj{{"windows",windows},{"baselineToCandidate",measurements},{"failed",constraints}};
   if(gap)sections["cycle"][swap?"swapEquipped":"emptySlots"]=true;
 }
 public Obj Select(IEnumerable<string> fields){
  var selected=new Obj();
  foreach(var name in fields){
    if(string.IsNullOrEmpty(name)||!sections.ContainsKey(name)||selected.ContainsKey(name))throw new InvalidOperationException("摘要字段不在本次预览中。");
    selected[name]=sections[name].Copy();
  }
  return new Obj{{"format","genshin-rotation/inventory-summary"},{"version",1},{"fields",selected}};
 }
 public static string Explain(J doc){
   var s=doc["fields"];var result=new StringBuilder();
   void Put(string value)=>result.AppendLine(value);
   if(s["trial"] is J trial){
    var goal=trial["goal"].Str();
    var name=goal switch{"window"=>"指定帧伤害","total"=>"总伤害","wait"=>"平均缺能等待（秒）",_=>"秒伤"};
    var delta=trial["delta"].D();
    var better=goal=="wait"?delta<0:delta>0;
    if(trial["allParts"].Yes())Put("全部位单件对比。每个候选与同一套原装比较，只换一件。各部位的收益不能相加。");
    else if(trial["swapEquipped"].Yes())Put("试换一件。原装指扫描时本人穿戴的整套装备。只比较同一部位的空闲实物。");
    if(trial["practice"].Yes())Put("单人普攻练习只读。请在原队伍验证实际收益。");
    if(trial["emptySlots"].Yes())Put("试补缺件。基准使用扫描到的练度和装备，缺件部位按空位计算。");
    if(trial["filteredSlots"]!=null)Put($"已筛选 {trial["filteredSlots"]} 个部位，其中 {trial["specifiedSlots"]} 个指定实物。筛选范围内共 {trial["combinations"]} {(trial["allParts"].Yes()?"件":"种组合")}。");
    Put($"本机候选 {trial["candidate"]}　{name} {F(trial["baseline"].D(),2)} → {F(trial["result"].D(),2)}，差值 {delta:+0.00;-0.00;0.00}。");
    if(!trial["constraintsPassed"].Yes())Put("有约束未通过，请先核对套装、充能、爆发次数和时间窗。");
    else if(!trial["payable"].Yes())Put("存在缺口或未核实的材料，暂不能按库存执行。");
    else if(!better&&trial["swapEquipped"].Yes())Put("该候选未超过原装，可保留原件。");
    else if(!better&&trial["emptySlots"].Yes())Put("目标未优于空位基准。可再核对漏扫和缺件部位。");
    else if(!better)Put("目标未优于原排轴。若当前装备已经可用，优先保留原方案。");
    else if(!trial["replayed"].Yes())Put("当前结果来自候选试算，应用前请复算。");
    else if(trial["practice"].Yes())Put("单人候选已通过复算。");
    else Put("候选通过本机复算，符合已选约束，可另存副本对照。");
    Put($"每个方案 {trial["samples"]} 个样本。已评估 {trial["evaluated"]} 个候选。"+(trial["complete"].Yes()?"已遍历所选范围。":"达到本次预算，可能遗漏其他组合。"));
   }
   if(s["cycle"] is J cycle){
    foreach(var w in cycle["windows"].AsArray()){
      Put($"{w["team"]}　{w["seconds"]} 秒，首样本命中 {w["baselineHits"]} → {w["candidateHits"]}。"+
        (w["firstChangedHitFrame"]!=null?"首个逐击变化 F"+w["firstChangedHitFrame"]+"。":"未观察到逐击变化。"));
      if(w["damage"] is Arr interval)Put($"F{w["from"]}–F{w["to"]} {(w["contact"].Yes()?"命中":"结算")}伤害 {F(interval[0].D(),2)} → {F(interval[1].D(),2)}。");
      if(w["ignoredEnergy"].Yes())Put("本轮忽略爆发能量，无法证明循环稳定。");
      foreach(var which in new[]{"before","after"})if(w[which] is Arr spans){
        var title=which=="before"?(cycle["emptySlots"].Yes()?"空位基准":cycle["swapEquipped"].Yes()?"原装":"原轴"):"候选";
        foreach(var span in spans){
          var kind=span["kind"].Str()=="phase"?"敌方阶段":span["role"]+" 动作等待";
          var until=span["to"].I()==span["frame"].I()?"":"–F"+span["to"];
          var energy=span["energy"]==null?"":"，开始能量 "+F(span["energy"].D(),1)+" / "+F(span["cap"].D(),1);
          Put($"{title} F{span["frame"]}{until}　{kind}{energy}。");
        }
      }
      if(w["truncated"].Yes())Put("每组仅列前 64 个等待或阶段区间。");
    }
    foreach(var a in cycle["baselineToCandidate"].AsArray()){
      var probe=a["checks"].I()>1?$"{a["checks"]} 次检查最低能量（F{a["beforeFrame"]} → F{a["frame"]}）":"F"+a["frame"]+" 能量";
      Put($"{a["role"]}　{probe} {F(a["energy"][0].D(),1)} → {F(a["energy"][1].D(),1)}，缺能等待 {F(a["wait"][0].D(),2)} → {F(a["wait"][1].D(),2)} 秒。");
    }
    foreach(var loss in cycle["failed"].AsArray()){
      var label=loss["kind"].Str() switch{"window"=>"指定帧伤害","dps"=>"全队平均秒伤","er"=>"充能","crit"=>"暴击","energy"=>"能量","wait"=>"缺能等待","bursts"=>"爆发次数","cycle"=>"本轮爆发",_=>"套装"};
      Put(loss["role"]+" 的"+label+"未达标"+(loss["frame"]==null?"":"，请核对 F"+loss["frame"])+"。");
    }
   }
   if(s["team"] is Arr actors){
    foreach(var a in actors){
      var source=a["inventoryLevel"].Yes()?"背包":"原轴";
      Put($"{a["team"]} / {a["role"]}　{source} Lv.{a["level"]}/{a["cap"]}，{a["constellation"]} 命，基础天赋 {string.Join("/",a["baseTalents"].AsArray().Select(v=>v.Str()))}。");
    }
   }
   if(s["equipment"] is Arr equipment){
    Put($"本次涉及 {equipment.Count} 件装备，其中借用 {equipment.Count(x=>x["borrowed"].Yes())} 件，原装备者未知 {equipment.Count(x=>!x["ownerKnown"].Yes())} 件。");
    foreach(var item in equipment){
      var slot=item["slot"].Str() switch{"flower"=>"花","plume"=>"羽","sands"=>"沙","goblet"=>"杯","circlet"=>"冠",_=>"武器"};
      var note=item["borrowed"].Yes()?"从 "+item["from"]+" 借用":!item["ownerKnown"].Yes()?"占用未知":item["from"]==null?"空闲":"本人装备";
      Put($"{item["team"]} / {item["role"]}　{slot} {item["item"]}，{note}。");
    }
   }
   if(s["resources"] is J resources){
     if(resources["materials"].AsArray().Count==0)Put("换装无需额外升级消耗。");
     foreach(var step in resources["upgrades"].AsArray()){
       var target=step["kind"].Str() switch{"auto"=>"普攻","skill"=>"元素战技","burst"=>"元素爆发","level"=>"角色等级","ascension"=>"角色突破","weaponLevel"=>"武器等级",_=>"武器突破"};
       Put($"{step["role"]}　{target} {step["from"]} → {step["to"]}。");
     }
     foreach(var m in resources["materials"].AsArray())Put((m["currency"].Yes()?"摩拉":m["item"].Str())+$"　需 {m["need"]}，余额 {Qty(m["left"])}，缺口 {Qty(m["gap"])}。");
     if(resources["experience"].AsArray().Count>0)Put("经验按当前等级零进度估算。未知数量仍需核实。");
   }
   if(s["coverage"] is J coverage)foreach(var (k,v) in coverage.Pairs())Put(Label(k)+"　"+(v["provided"].Yes()?v["records"]+" 条，上次导入 "+v["lastImport"]:"未提供"));
   if(s["limits"] is J limits)Put($"未找到 {limits["notFound"]} 件，材料数量未知 {limits["unknownQuantities"]} 项，最近导入待复核 {limits["notVerifiedInLastBatch"]} 行。");
   return result.Length==0?"请勾选要预览的字段。":result.ToString().Trim();
 }
}
