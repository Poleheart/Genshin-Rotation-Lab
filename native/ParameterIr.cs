namespace Rotation;

static partial class SkillIr {
  // Only wired properties are serialized. Existing plans keep their literal
  // representation and the editor keeps the previous value when unplugging.
  internal static Obj WiredNode(Obj dest,BlueprintNode n,Dictionary<string,BlueprintNode> nodes,
      Dictionary<string,BlueprintLink> links,IrResult r,params string[] ports){
    Wired(dest,n,nodes,links,r,ports.Length!=0?ports:ParameterFields.For(n).Where(x=>x.Id!="value"||n.Type is "skillSet" or "skillTimeline").Select(x=>x.Id).ToArray());
    if(dest["inputs"]!=null)dest["node"]=n.Id;
    return dest;
  }
  internal static void Wired(Obj dest,BlueprintNode n,Dictionary<string,BlueprintNode> nodes,
      Dictionary<string,BlueprintLink> links,IrResult r,params string[] ports){
    foreach(var id in ports){
      var port=ParameterFields.Input(n,id);
      if(!links.ContainsKey(n.Id+"\u0001"+port))continue;
      dest["inputs"]??=new Obj();
      var value=r.GearParameters?BlueprintIr.Expr(n,port,0,nodes,links,r):Expr(n,port,0,nodes,links,r);
      var field=ParameterFields.For(n).FirstOrDefault(x=>x.Id==port);
      if(field!=null&&value is Obj c&&c["query"]==null&&c["const"] is {} raw&&
        (raw.D()<field.Min||raw.D()>field.Max||field.Integer&&raw.D()!=Math.Truncate(raw.D())))
        r.Issues.Add(new("parameter.invalid",IssueLevel.Error,$"「{field.Label}」应为 {field.Min} 至 {field.Max} 的{(field.Integer?"整数":"数值")}。",n.Id,port));
      dest["inputs"][ParameterFields.Canonical(port)]=value;
    }
  }
  internal static Obj AreaAt(BlueprintNode n,string port,Dictionary<string,BlueprintNode> nodes,
      Dictionary<string,BlueprintLink> links,IrResult r){
    if(!links.TryGetValue(n.Id+"\u0001"+port,out var edge)||!nodes.TryGetValue(edge.From.Node,out var area))return null;
    return Range(area,nodes,links,r);
  }
  static Obj Range(BlueprintNode n,Dictionary<string,BlueprintNode> nodes,Dictionary<string,BlueprintLink> links,IrResult r,string pick=null){
    if(n.Type=="skillAreaIn")return r.Sockets?.Area(n.Id);
    if(n.Type!="skillRange"||!SkillImpact.Shapes.Contains(n.Text)||n.BoxW is <0 or >120||n.Text!="box"&&n.BoxW==0||n.Num is <0 or >64||
       n.Text=="box"&&n.BoxL is <=0 or >120||n.Text=="fan"&&n.Value is <=0 or >360||
       Math.Abs(n.OffsetY)>120||Math.Abs(n.OffsetX)>120||!double.IsFinite(n.RotationDegrees)||Math.Abs(n.RotationDegrees)>360)
      r.Issues.Add(new("field.area",IssueLevel.Error,"请检查范围、角度、偏移和目标上限。",n.Id,"area"));
    var a=new Obj{["shape"]=n.Text,["width"]=n.BoxW,["length"]=n.BoxL};
    if(n.RotationDegrees!=0)a["rotation"]=n.RotationDegrees;
    if(pick==null)a["angle"]=n.Value;
    a["offsetX"]=n.OffsetX;a["offsetY"]=n.OffsetY;
    if(pick!=null)a["angle"]=n.Value;
    if(pick!=null||n.Num!=0)a["limit"]=n.Num;
    if(pick!=null)a["pick"]=pick;
    Wired(a,n,nodes,links,r,"shape","width","length","angle","rotation","offsetX","offsetY","limit");
    if(a["inputs"]!=null)a["node"]=n.Id;
    return r.Mark(a,n.Id,"area");
  }
}
