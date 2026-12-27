namespace Rotation;

// Input IDs are local to the owning slot/mount. A numeric equality is not an
// indication of user intent. Historical values have no override bit.
static class ReleaseInputs {
  // Mark instances at the mounting boundary. Compiled snapshots must still
  // compare byte for byte with the historical programs bundled with 03–07.
  internal static J NewMount(J owner){
    if(owner?["inputs"] is Arr inputs)foreach(var p in inputs)p["overridden"]??=p["value"].D()!=p["default"].D();
    if(owner?["modifiers"] is Arr groups)foreach(var child in groups)NewMount(child);
    return owner;
  }
  internal static J NewMember(J member){
    var a=member["avatar"];
    foreach(var (_,host) in a?["publicInputs"].Pairs()??[])NewMount(host);
    foreach(var (_,groups) in a?["traitGroups"].Pairs()??[])foreach(var row in groups.AsArray())NewMount(row);
    return member;
  }
  internal static bool Inherits(J p)=>p["overridden"]?.GetValueKind()==JsonValueKind.False&&p["value"].D()==p["default"].D();
  internal static void Reset(J p){p["value"]=p["default"].Copy();p["overridden"]=false;}
  internal static void Set(J p,double value){p["value"]=value;p["overridden"]=true;}

  internal static void Merge(J current,J next,string location,List<string> report=null,bool resetBreaking=false){
    static Dictionary<string,J> Inputs(J obj){
      var entries=new Dictionary<string,J>();
      foreach(var input in obj?["inputs"] as Arr??new Arr()){
        string id=input["id"].Str();
        if(id==""||!entries.TryAdd(id,input))throw new InvalidDataException("公开参数缺少固定编号或在同一挂载里重复。");
      }
      return entries;
    }
    var before=Inputs(current);var after=Inputs(next);
    foreach(var (id,p) in before){
      string title=location+" / "+p["name"]+" ["+id+"]";
      void Breaking(string why){
        if(!resetBreaking)throw new InvalidDataException(title+" "+why+"。请保留旧修订，或检查后选择「重置不兼容参数」重新预检。");
        report?.Add(title+" "+why+"，原值 "+p["value"]+"。"+(after.ContainsKey(id)?"采用新定义的值 "+after[id]["value"]:"移除该绑定"));
      }
      if(!after.TryGetValue(id,out var dest)){Breaking("新版删除了端口");continue;}
      if(p["unit"].Str()!=dest["unit"].Str()){Breaking("单位由 "+p["unit"]+" 改为 "+dest["unit"]);continue;}
      if(p["integer"].Yes()!=dest["integer"].Yes()||!J.DeepEquals(p["choices"],dest["choices"])){Breaking("数值类型或菜单选项已改变");continue;}
      if(p["name"].Str()!=dest["name"].Str())report?.Add(title+" 改名为「"+dest["name"]+"」，保留编号");
      if(Inherits(p)){
        if(p["value"].D()!=dest["value"].D())report?.Add(title+" 继承新版默认值  "+p["value"]+" → "+dest["value"]);
        continue;
      }
      var value=p["value"].D(double.NaN);
      if(!double.IsFinite(value)||dest["integer"].Yes()&&value!=Math.Truncate(value)||value<dest["min"].D(-1e9)||value>dest["max"].D(1e9)){
        Breaking("原值超出新范围");continue;
      }
      dest["value"]=p["value"].Copy();dest["overridden"]=true;
      if(p["overridden"]==null)report?.Add(title+" 旧版未记录覆盖状态，保留原值 "+p["value"]);
      else if(p["value"].D()!=dest["default"].D()||p["default"].D()!=dest["default"].D())report?.Add(title+" 保留手动值 "+p["value"]);
    }
    foreach(var (id,p) in after)if(!before.ContainsKey(id))report?.Add(location+" / "+p["name"]+" 新增参数，采用 "+p["value"]);
  }
}
