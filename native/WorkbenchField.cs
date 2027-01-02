namespace Rotation;

partial class MainWin {
 static Obj WorkShape(FieldShape s)=>s==null?null:McpObj(("kind",s.Kind),("name",s.Title),("x",s.X),("y",s.Y),("dx",s.DX),("dy",s.DY),
  ("radius",s.R),("inner",s.Inner),("angle",s.Angle),("width",s.Width),("length",s.Length),("key",s.Key));
 Obj ReadWorkField(Obj args){
  var job=McpRunFrom(args);var data=job?.Data??result;
  if(McpText(args,"section")=="layout"){
   var source=job?.Plan??(job==null?actual:null);
   WorkRequire(source!=null,"请先运行模拟","no_report");
   var custom=PlacementOf(source);
   bool dummy=source["monster"]==null&&source["enemyBlueprint"]==null;
   return McpObj(("runId",job?.Id),("reportRevision",job==null?(J)reportRevision:null),("targets",source["targets"].I()),
    ("mode",!dummy?"encounter":custom==null?"automatic":"custom"),("interactive",InputTape.Enabled(source)),
    ("positions",dummy?(custom??DefaultLayout(source)).Copy():null),
    ("units","方案起始坐标和半径为米，第一个目标为 #1。图鉴或遭遇目标请查 objects，frame 取 0。"));
  }
  WorkRequire(data?["spatial"]!=null,"此报告没有二维战场数据，请通过 run_workbench 重新模拟","no_spatial");
  var scene=job==null||job.Data==result?SceneFor(data):job.Field??=FieldScene.Read(data,job.Names,[],[],"目标",1);
  int f=McpReadInt(args,"frame",job==null?current:0),offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",30,1,100);
  WorkRequire(f>=0&&f<=scene.Last,"该帧不在已记录的战场数据范围内","frame_out_of_range");
  var output=McpObj(("runId",job?.Id),("reportRevision",job==null?(J)reportRevision:null),("frame",f),("lastFrame",scene.Last),("cutAt",scene.Cut),("invalid",scene.Invalid),
   ("units","位置单位为米，朝向以 +Y 为 0°，朝 +X 顺时针转动。命中判定取单次样本。"));
  string query=McpText(args,"query");
  bool Match(string name)=>query.Length==0||name.Contains(query,StringComparison.OrdinalIgnoreCase);
  if(McpText(args,"section")=="objects"){
   var list=scene.Alive(f).Where(t=>Match(scene.Caption(t,f)+" "+t.Kind+" "+t.Id)).ToArray();
   var rows=list.Skip(offset).Take(limit).Select(t=>{
    var pos=t.At(f);
    return McpObj(("id",t.Id),("kind",t.Kind),("name",scene.Caption(t,f)),("owner",t.Owner),("slot",t.Slot),("start",t.Start),("end",t.End),
     ("generation",t.Generation),("x",pos.X),("y",pos.Y),("radius",pos.R),("dx",pos.DX),("dy",pos.DY),
     ("enigmaCount",t.Kind=="enigma"?(J)pos.Count:null),("anchor",t.Kind is "enigma" or "manifest"?"primary":null),
     ("bearing",FieldScene.Bearing(pos.DX,pos.DY)),("primary",pos.Primary),("area",WorkShape(pos.Area)),("intent",pos.Intent is {} act?McpObj(("state",act.State),("node",act.Node),("move",act.Move),("start",act.Start),("lock",act.Lock),("strike",act.Strike),("end",act.End),("part",act.Part),("aimX",act.X),("aimY",act.Y)):null),("members",McpStrings(pos.Members??[])));
   }).ToArray();
   output["items"]=McpArr(rows);output["total"]=list.Length;output["nextOffset"]=McpNextOffset(offset,rows.Length,list.Length);
   return output;
  }
  WorkRequire(McpText(args,"section")=="attacks","请选择 layout、objects 或 attacks");
  int hi=McpReadInt(args,"toFrame",f),actor=McpReadInt(args,"slot",-1),target=McpReadInt(args,"targetKey",-1);
  WorkRequire(hi>=f&&hi<=scene.Last,"终点超出已记录的战场范围","frame_out_of_range");
  bool misses=McpFlag(args,"missesOnly",false);
  bool partial=misses&&McpFlag(args,"includePartial",false);
  var items=new Arr();int total=0;
  foreach(var attack in scene.Attacks){
   if(attack.F<f||attack.F>hi||actor>=0&&attack.Actor!=actor||!Match(attack.Name??"")&&!Match(attack.DisplayName??""))continue;
   var tests=attack.Tests.Where(t=>target<0||t.Key==target);
   if(partial)tests=tests.Where(t=>!t.Landed&&t.Kind!="gadget");
   if((target>=0||partial)&&!tests.Any()||misses&&!partial&&(target>=0?tests.Any(x=>x.Landed):attack.Lands>0))continue;
   if(total++<offset||items.Count>=limit)continue;
   items.Add(McpObj(("frame",attack.F),("number",attack.Number),("name",attack.Name),("slot",attack.Actor),("hostile",attack.Hostile),("source",attack.Source),
     ("manifestId",attack.Manifest?.Id),("manifestName",attack.Manifest?.Name),
    ("element",attack.Element),("shape",WorkShape(attack.Shape)),("outcome",attack.Outcome),("selectionFrame",attack.Selection?.F),
    ("tests",McpArr(tests.Select(t=>McpObj(("targetKey",t.Key),("kind",t.Kind),("landed",t.Landed),("state",t.State),("label",t.Label),("x",t.X),("y",t.Y),("radius",t.R),
     ("hit",t.Hit),("contactAngle",t.Contact?.Angle),("contactPart",t.Contact?.Part),("measurement",JsonSerializer.SerializeToNode(scene.Measure(attack,t).Export()))))))));
  }
  output["items"]=items;output["total"]=total;output["nextOffset"]=McpNextOffset(offset,items.Count,total);return output;
 }
}
