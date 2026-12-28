namespace Rotation;

// Model changes are addressed by mount / group / node / field. Never match
// nodes by their caption or position. Only the display layer truncates text.
sealed record SourceChange(string Slot,string Group,string Node,string Name,string Kind,string Path,string Before,string After) {
 public string Category=>Slot switch{
  ""=>"基础", "attack" or "charge" or "aim" or "low_plunge" or "high_plunge"=>"普通攻击",
  "skill"=>"元素战技","burst"=>"元素爆发","steps"=>"动作","equipment"=>"装备","rules"=>"规则",
  _ when Slot.StartsWith("attack")=>"普通攻击",
  _ when Slot.Length==2&&Slot[0]=='c'&&char.IsDigit(Slot[1])=>"命之座",_=>"固有天赋"};
 public string Field=>Path.Split('/').Last();
 public string Label=>Field switch{
  "key" when Name.Contains("显化")=>"附着组","key"=>"标识","icd"=>"间隔帧","icdTag"=>"附着标签","icdGroup"=>"附着冷却",
  "value"=>"数值","duration"=>"持续帧","boxW"=>"半径或宽度","boxL"=>"长度","offsetX"=>"横偏移","offsetY"=>"纵偏移",
  "delay"=>"延迟","hit"=>"命中帧","frames"=>"动作帧","cd"=>"冷却帧","ratio"=>"倍率","muted"=>"禁用","name"=>"名称",
  "x"=>"横坐标","y"=>"纵坐标",_=>Field
 };
 public string SlotName=>Slot switch{"" or "steps" or "equipment" or "rules"=>"",_ when Slot.StartsWith("p")=>"天赋 "+Slot,_=>ActorLibrary.SlotName(Slot)};
 public string Location=>string.Join("  ›  ",new[]{SlotName,Group,
   Name==""?Node:Name,Label}.Where(s=>s.Length>0));
 public string Parameter=>Name==""?Location:Name+" · "+Label;
 public string ValueChange=>Before+" → "+After;
 public bool Cosmetic=>Kind is "布局" or "依据" or "名称";
 public string Search=>string.Join(" ",Category,Kind,Node,Path,Name,Before,After);
 public string Short=>Location+"    "+Before+"   →   "+After;
}
sealed record Impact(string Key,string Name,int Revision,int Depth,string Location,bool Snapshot){
 public string Description=>(Depth==1?"直接":"间接 "+Depth+" 级")+"   "+Name+"   ·   "+Location;
}
static class VersionInspection {
 static string Compact(J j){
  if(j==null)return "—";
  if(j is Obj obj){
   var caption=(obj["name"]??obj["type"]??obj["id"]).Str();
   return (string.IsNullOrEmpty(caption)?"对象":caption)+"  ·  "+obj.Count+" 项";
  }
  if(j is Arr a)return a.Count+" 项";
  var s=j.Str();return s.Length<=144?s:s[..141]+"…";
 }
 static bool StableArray(Arr a,Arr b,out string field){
  foreach(string key in new[]{"mount","id","slot","key"}){
   if(new[]{a,b}.All(x=>x.All(n=>n is Obj&&n[key] is JsonValue&&n[key].Str()!="")&&x.Select(n=>n[key].Str()).Distinct().Count()==x.Count)){
    field=key;return true;
   }
  }
  field="";return false;
 }
 // A pair is only applied at its declared parent path. It is never written
 // back into source files or reused for a different comparison.
 internal static List<SourceChange> Diff(J a,J b,IReadOnlyDictionary<string,string> pairs=null,Action<SourceChange,J,J> capture=null,Func<string,bool> exclude=null){
  List<SourceChange> output=[];
  void Emit(SourceChange row,J left,J right){
   if(capture==null)output.Add(row);else capture(row,left,right);
  }
  void Walk(J left,J right,string path,string slot,string group,string node,string name,string kind,int depth){
   if(depth>72)throw new InvalidDataException("对象层级过深，请缩小对比范围。");
   if(J.DeepEquals(left,right))return;
   string field=path.Split('/').Last();
   if(left is Obj lo&&right is Obj ro){
    foreach(var k in lo.Select(x=>x.Key).Union(ro.Select(x=>x.Key)).Order(StringComparer.Ordinal)){
     if(exclude?.Invoke(k)==true)continue;
     if(k is "created" or "updated" or "sha256" or "runtimeSha256"||k=="revision"&&depth<=2)continue;
     string next=kind;
     if(kind!="依据"){
      if(k=="evidence")next="依据";
      else if(k is "panX" or "panY" or "zoom" or "panels" or "collapsed"||node!=""&&k is "x" or "y" or "width" or "height")next="布局";
      else if(k is "title" or "name" or "note")next="名称";
      else if(k is "links" or "wires")next="连线";
      else if(k is "tracks" or "frames" or "delay" or "duration" or "cd" or "recovery" or "frame" or "start" or "end" or "travelFrames")next="时序";
      else if(k.StartsWith("cond",StringComparison.Ordinal)||k is "check" or "icd" or "icdTag" or "icdGroup" or "muted")next="条件";
      else if(k is "steps" or "cycles")next="动作";
     }
     var mount=field is "sources" or "moves" or "traitGroups" or "traitNames" or "bindings" or "publicInputs"?k:depth==0&&k is "steps" or "rules" or "equipment"?k:slot;
     Walk(lo[k],ro[k],path+"/"+k,mount,group,node,name,next,depth+1);
    }
    return;
   }
   if(left is Arr la&&right is Arr ra){
    if(StableArray(la,ra,out var key)){
     var one=la.ToDictionary(x=>x[key].Str());var two=ra.ToDictionary(x=>x[key].Str());
     var used=new HashSet<string>();
     void Compare(J prior,J after,string id){
      var item=after??prior;
      string here=field=="nodes"?id:node;
      string title=field=="nodes"?item["name"].Str():name;
      var label=kind;
      if(field=="nodes"&&(prior==null||after==null))label=prior==null?"新增节点":"移除节点";
      if(field=="links"&&(prior==null||after==null))label="连线";
      Walk(prior,after,path+"/"+id,slot,field=="groups"?id:group,here,title,label,depth+1);
     }
     foreach(var (id,x) in one){
      string mapped=id;
      if(field=="nodes"&&pairs!=null&&pairs.TryGetValue(path+"/"+id,out var target)){
       if(two.ContainsKey(id)||one.ContainsKey(target)||!two.ContainsKey(target))throw new InvalidDataException("只可配对同一组中一侧已移除、另一侧新增的节点。");
       mapped=target;
      }
      if(!used.Add(mapped))throw new InvalidDataException("一项不能同时对应两个节点。");
      Compare(x,two.GetValueOrDefault(mapped),id);
     }
     foreach(var (id,y) in two)if(!used.Contains(id))Compare(null,y,id);
     if(one.Count==two.Count&&one.Keys.All(two.ContainsKey)&&!one.Keys.SequenceEqual(two.Keys)){
      string Show(IEnumerable<string> order)=>string.Join("、",order.Take(5))+(one.Count>5?"…":"");
      int changed=one.Keys.Zip(two.Keys).TakeWhile(p=>p.First==p.Second).Count();
      var order=new SourceChange(slot,group,node,name,field is "nodes" or "groups"?"排列":kind,path+"/顺序",Show(one.Keys.Skip(changed)),Show(two.Keys.Skip(changed)));
      Emit(order,order.Before,order.After);
     }
    }else{
     for(int i=0;i<Math.Max(la.Count,ra.Count);i++)Walk(la.At(i),ra.At(i),path+"/"+i,slot,group,node,name,kind,depth+1);
    }
    return;
   }
   if(field=="links"||kind=="连线"){
    static string Wire(J x)=>x is Obj&&x["from"] is Obj f&&x["to"] is Obj t?
     $"{f["node"]}.{f["port"]} → {t["node"]}.{t["port"]}":Compact(x);
    Emit(new(slot,group,node,name,kind,path,Wire(left),Wire(right)),left,right);
   }else Emit(new(slot,group,node,name,kind,path,Compact(left),Compact(right)),left,right);
  }
  Walk(a,b,"","","","","","参数",0);
  return output;
 }
 internal static J Source(ModEntry e){
  if(e.Builtin)throw new InvalidDataException("请选择源图或已登记的对象修订。");
  return e.Kind=="actor"?e.Data:e.Source;
 }
 internal static List<Impact> Uses(ModCatalog cat,string key){
  var result=new List<Impact>();
  var pending=new Queue<(string key,int depth,string path)>();
  var seen=new HashSet<string>();
  pending.Enqueue((key,1,""));
  var refs=cat.References.ToLookup(r=>r.Key);
  while(pending.TryDequeue(out var item)){
   if(!seen.Add(item.key))continue;
   foreach(var edge in refs[item.key]){
    string name=edge.Owner.Name;
    string path=item.path+edge.Location;
    result.Add(new(edge.Owner.Key,name,edge.Revision,item.depth,path,edge.Snapshot));
    if(!edge.Snapshot)pending.Enqueue((edge.Owner.Key,item.depth+1,path+" → "+name+" → "));
   }
  }
  return result;
 }
}
