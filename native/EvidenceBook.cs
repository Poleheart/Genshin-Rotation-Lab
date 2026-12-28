namespace Rotation;

// The graph owns these records. Object ID, revision and mount are supplied by
// its container. A copied graph therefore has an independent annotation list.
sealed record EvidenceNote {
 internal const string Pending="暂定";
 public string Group {get;init;}="";
 public string Node {get;init;}="";
 public string Field {get;init;}="value";
 public string Title {get;init;}="";
 public string Version {get;init;}="";
 public string State {get;init;}=Pending;
 public string Source {get;init;}="";
 public string Date {get;init;}="";
 public string Input {get;init;}="";
 public string Unit {get;init;}="";
 public string Condition {get;init;}="";
 public string Test {get;init;}="";
 public string Checked {get;init;}="";
 public string Recorded {get;init;}="";
 public string Clip {get;init;}="";
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
 public CalibrationStudy Study {get;init;}
 internal (string,string,string) Key=>(Group,Node,Field);
}
sealed record EvidenceRow(string Slot,string Graph,string GroupName,string NodeName,EvidenceNote Note,string Current) {
 internal string Status=>Current==null?"已断开":Note.Recorded!=Current?"待复测":Note.State;
 internal string Path=>string.Join("  ›  ",new[]{Graph,GroupName,NodeName,Note.Field}.Where(x=>!string.IsNullOrEmpty(x)));
 internal string Title=>string.IsNullOrWhiteSpace(Note.Title)?NodeName:Note.Title;
 internal string Amount=>Current==null?"未找到参数":Current+Note.Unit;
 internal string CalibrationStatus=>Calibration.Label(Note.Study,Calibration.Number(Current));
 internal string Search=>string.Join(" ",Slot,Path,Title,Note.Version,Note.Source,Note.Test,Note.Condition,Note.Node,Status,CalibrationStatus,Note.Study?.Subject,Note.Study?.Version);
}
static class EvidenceBook {
 internal static readonly string[] States=["游戏文本","社区资料","本机实测","暂定","来源冲突"];
 internal static readonly string[] Statuses=[..States,"待复测","已断开","未标注"];
 internal static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
 static readonly Dictionary<string,System.Reflection.PropertyInfo> Fields=typeof(BlueprintNode).GetProperties()
   .Where(p=>p.CanWrite&&(p.PropertyType==typeof(double)||p.PropertyType==typeof(int)||p.PropertyType==typeof(bool)))
   .Where(p=>p.Name is not ("X" or "Y" or "Width" or "Height" or "Collapsed" or "Muted" or "AttackVersion" or "Version"))
   .ToDictionary(p=>JsonNamingPolicy.CamelCase.ConvertName(p.Name));
 static readonly BlueprintNode DefaultNode=new();
 internal static void Retain(BlueprintDoc doc){
  if(doc.Evidence==null&&Notes(doc).Count>0)doc.Evidence=Notes(doc).ToList();
 }
 internal static string[] Choices(BlueprintNode n){
  IEnumerable<string> primary=n.Type switch{
   "createBuff"=>["duration","max","icd"],"skillMotion"=>["duration","value","boxW","boxL"],
   "skillDamage"=>["value","flat","ignoreDefense"],"skillRange"=>["boxW","boxL","value","offsetX","offsetY"],"skillStatus" or "skillStat" or "skillHost" or "skillCycle"=>["duration","value","delay","num"],
   "skillParticle"=>["value","icd"],"skillDelay" or "skillFlight"=>["delay"],"skillICD"=>["icd","max"],"constant" or "input" or "talent" or "skillAura"=>["value"],_=>[]
  };
  var result=primary.Concat(Enumerable.Range(0,n.Table?.Count??0).Select(i=>"table."+i))
   .Concat(Fields.Where(x=>!Equals(x.Value.GetValue(n),x.Value.GetValue(DefaultNode))).Select(p=>p.Key))
   .Where(f=>Value(n,f)!=null).Distinct().ToList();
  foreach(var p in ParameterFields.Options(n))
   if(!result.Contains(p.Id)||p.Choices!=null)result.Add("port."+p.Id);
  return result.Distinct().ToArray();
 }
 internal static string Caption(BlueprintNode node,string field)=>field switch{
  _ when field.StartsWith("port.")=>ParameterFields.Options(node).FirstOrDefault(p=>p.Id==field[5..])?.Label??field,
  "value"=>"数值 / 扇形角度","boxW"=>"半径 / 宽度","boxL"=>"长度","duration"=>"持续帧","icd"=>"冷却帧","delay"=>"延迟帧","num"=>"间隔 / 数量","max"=>"上限",
  "offsetX"=>"横偏移","offsetY"=>"纵偏移",_ when field.StartsWith("table.")&&int.TryParse(field[6..],out int i)&&i>=0&&i<4096=>"倍率表 · 第 "+(i+1)+" 项",_=>field
 };
 internal static string Value(BlueprintNode n,string field){
  if(n==null||string.IsNullOrEmpty(field))return null;
  if(field.StartsWith("port.",StringComparison.Ordinal)){
   var p=ParameterFields.Options(n).FirstOrDefault(p=>p.Id==field[5..]);
   if(p==null)return null;
   var raw=p.Read();
   if(raw is double index&&index>=0&&index<(p.Keys?.Length??0)&&index==Math.Truncate(index))return p.Keys[(int)index];
   return Convert.ToString(raw,CultureInfo.InvariantCulture);
  }
  if(Fields.TryGetValue(field,out var f))return Convert.ToString(f.GetValue(n),CultureInfo.InvariantCulture);
  if(field.StartsWith("table.",StringComparison.Ordinal)&&int.TryParse(field[6..],out int i)&&i>=0&&i<(n.Table?.Count??0))
    return Convert.ToString(n.Table[i],CultureInfo.InvariantCulture);
  return null;
 }
 internal static void Check(EvidenceNote entry){
  if(entry==null||string.IsNullOrWhiteSpace(entry.Node)||string.IsNullOrWhiteSpace(entry.Field)||entry.Group==null||
     !States.Contains(entry.State)||entry.Group.Length>128||entry.Node.Length>128||entry.Field.Length>64)
   throw new InvalidDataException("参数依据缺少有效的编号、字段或来源状态。");
  foreach(string s in new[]{entry.Group,entry.Node,entry.Field,entry.Title,entry.Version,entry.Source,entry.Input,entry.Condition,entry.Test,entry.Unit,entry.Recorded,entry.Clip}){
   if(s==null||s.Length>360||s.Any(char.IsControl))throw new InvalidDataException("依据内容请保持在一行，每项最多 360 字。");
   if(Regex.IsMatch(s,@"(?i)(?:[a-z]:[\\/]|\\\\|file:|/users/|/home/|[?&](?:token|secret|key|uid|auth)=)"))
    throw new InvalidDataException("公开依据请使用来源名和时间码，勿填写个人路径或带凭据的链接。");
  }
  if(entry.Study is {} study){
   Calibration.Validate(study);
   if(study.Phase=="demo")throw new InvalidDataException("教学数据只供练习，不可作为实测依据。");
  }
  foreach(var d in new[]{entry.Date,entry.Checked})if(!string.IsNullOrEmpty(d)&&!DateOnly.TryParseExact(d,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
    throw new InvalidDataException("日期使用 年-月-日，例如 2026-12-27。");
 }
 internal static void Validate(List<EvidenceNote> entries){
  if(entries==null)return;
  if(entries.Count>4096)throw new InvalidDataException("单图参数依据超过 4096 条。");
  if(entries.Sum(e=>e?.Study?.Samples?.Length??0)>1024)throw new InvalidDataException("单图最多保留 1,024 条逐次测量，请把更多记录另存为独立校准文件。");
  var seen=new HashSet<(string,string,string)>();
  foreach(var e in entries){Check(e);if(!seen.Add(e.Key))throw new InvalidDataException("同一节点字段有重复依据。");}
 }
 internal static BlueprintNode Node(BlueprintDoc g,string group,string id)=>
   (string.IsNullOrEmpty(group)?g.Nodes:g.Groups.FirstOrDefault(p=>p.Id==group)?.Nodes)?.FirstOrDefault(n=>n.Id==id);

 // Only exact IDs from the original published 7.4 sample are annotated.
 // No mutation on parse, compile, lookup or import of a signed release.
 static readonly Dictionary<string,List<EvidenceNote>> Builtin=Examples();
 static Dictionary<string,List<EvidenceNote>> Examples(){
  var all=new Dictionary<string,List<EvidenceNote>>();
  void Add(string graph,string group,string id,string field,string name,string value,string unit,string source,string test,string condition,string input="",bool guessed=true){
   if(!all.TryGetValue(graph,out var list))all[graph]=list=[];
   list.Add(new(){Group=group,Node="n_"+id+"30d3f39774d1",Field=field,Title=name,State=guessed?EvidenceNote.Pending:"社区资料",
    Source=source,Date="2026-12-27",Version="7.4 V2",Recorded=value,Input=input.Length==0?value+unit:input,Unit=unit,Test=test,Condition=condition});
  }
  Add("bp_0d9830d3f39774d1","aim2","3f9d","value","消耗冰莲的距离","12"," 米","启玄 · 晓角，距离待测","lotus-solo","队伍中仅一名冰元素角色。分别在临界点内外发射霜华矢。");
  int i=0;
  foreach(string id in new[]{"9fba","adba","beba","ccba"})Add("bp_a8b530d3f39774d1","",id,"value","千岩同心范围 · 判定 "+(++i),"8"," 米","启玄 · 天极，距离待测","echo / twin","检查每个岩脊及其衍形与当前角色的距离。");
  foreach(bool q in new[]{false,true}){
   string graph=q?"bp_f18d30d3f39774d1":"bp_c38d30d3f39774d1";
   Add(graph,"vista",q?"088e":"da8d","icd",q?"爆发产球间隔":"战技产球间隔","720"," 帧","外景产球表，是否共享待测","vista0","暂按战技与爆发共用计时。对比单放、连放及 12 秒后施放。","12 秒 × 60");
   Add(graph,"vista",q?"ff8d":"d18d","boxW",q?"爆发范围":"战技范围",q?"6.7":"8.5"," 米","萍末 V1 范围表","vista-arc","按范围表的平面投影，不计高度。",guessed:false);
   if(!q)Add(graph,"vista","d18d","value","战技扇形夹角","132","°","萍末 V1 范围表","vista-arc","朝向正前方，两侧各 66°。",guessed:false);
  }
  Add("bp_c39430d3f39774d1","","d995","value","击蒙 · 提子倍率","4.44"," 倍","青枰 · 击蒙","board0 / board6","暂按替换基础倍率，黑子附加倍率另计。","444%");
  foreach(bool front in new[]{true,false})Add("bp_609530d3f39774d1","",front?"aa95":"b995","duration",front?"前台落子间隔":"后台落子间隔",front?"90":"60"," 帧","青枰 · 楸枰","board-refresh","前台和后台分别计时，需核对切人边界。",front?"1.5 秒 × 60":"1 秒 × 60");
  return all;
 }
 internal static List<EvidenceNote> Notes(BlueprintDoc doc)=>doc.Evidence??Builtin.GetValueOrDefault(doc.Id)??[];
 internal static void Update(BlueprintDoc doc,EvidenceNote note,bool remove=false){
  Check(note);
  var records=Notes(doc).ToList();
  var i=records.FindIndex(x=>x.Key==note.Key);
  if(remove){if(i<0)throw new InvalidDataException("当前字段没有可移除的依据。");records.RemoveAt(i);}
  else{
   if(string.IsNullOrWhiteSpace(note.Source)&&string.IsNullOrWhiteSpace(note.Condition))throw new InvalidDataException("请填写资料来源或说明暂定原因。");
   var value=Value(Node(doc,note.Group,note.Node),note.Field)??throw new InvalidDataException("找不到对应的节点或可记录的参数。");
   var next=note with{Recorded=value};
   if(i<0)records.Add(next);else records[i]=next;
  }
  Validate(records);doc.Evidence=records;
 }
 internal static void Project(BlueprintDoc parent,string group,BlueprintDoc child){
  var projected=Notes(parent).Where(r=>r.Group!="").Select(r=>r.Group==group?r with{Group=""}:r).ToList();
  if(projected.Count>0)child.Evidence=projected;
 }
 internal static void Merge(BlueprintDoc parent,string group,BlueprintDoc child){
  var prev=Notes(parent);
  if(child.Evidence==null)return;
  var mapped=child.Evidence.Select(x=>x.Group==""?x with{Group=group}:x).ToList();
  if(prev.Where(e=>e.Group!="").SequenceEqual(mapped))return;
  var result=prev.Where(x=>x.Group=="").Concat(mapped).ToList();
  Validate(result);parent.Evidence=result;
 }
 internal static IEnumerable<EvidenceRow> Rows(BlueprintDoc doc,string slot=""){
  foreach(var e in Notes(doc)){
   var node=Node(doc,e.Group,e.Node);
   string group=e.Group==""?"":doc.Groups.FirstOrDefault(g=>g.Id==e.Group)?.Name??e.Group;
   yield return new(slot,doc.Name,group,node?.Name??e.Node,e,Value(node,e.Field));
  }
 }
 internal static IEnumerable<(string Slot,J Raw)> Sources(string kind,J data){
  if(kind=="actor"){foreach(var pair in data?["sources"]?.Pairs()??[])if(pair.Value is Obj)yield return(pair.Key,pair.Value);}
  else if(data is Obj){var graph=data["graph"]??data["source"]??data;if(graph is Obj&&graph["format"].Str()==Blueprint.Format)yield return("",graph);}
 }
 internal static List<EvidenceRow> Collect(string kind,J data,string slot=null){
  var found=new List<EvidenceRow>();
  foreach(var (key,graph) in Sources(kind,data)){
   if(!string.IsNullOrEmpty(slot)&&slot!=key||graph["evidence"]==null&&!Builtin.ContainsKey(graph["id"].Str()))continue;
   found.AddRange(Rows(Blueprint.Parse(graph.ToJsonString()),key));
  }
  return found;
 }
}
