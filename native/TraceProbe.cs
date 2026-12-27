namespace Rotation;

// Local observation points are editor metadata, not instructions in the
// battle graph. They only inspect recorded operands, including on rewind.
sealed class TraceProbe {
 public string Mode{get;set;}="断点";
 public bool Enabled{get;set;}=true;
 public int? Actor{get;set;}
 public int? Instance{get;set;}
 public int? Target{get;set;}
 public int? AtFrame{get;set;}
 public string WhoId{get;set;}="";
 public string Kind{get;set;}="";
 public string Key{get;set;}="";
 public string State{get;set;}="";
 public string Asset{get;set;}="";
 public string AssetSlot{get;set;}="";
 public string Group{get;set;}="";
 public string Call{get;set;}="";
 public string Node{get;set;}="";
 public string Port{get;set;}="";
 public string EventBlock{get;set;}="";
 public string Mount{get;set;}="";
 public string Cast{get;set;}="";
 public string Slot{get;set;}="";
 public string Field{get;set;}="结果";
 public string Test{get;set;}="每次";
 public double Threshold{get;set;}
 public int Nth{get;set;}
 public string Caption{get;set;}="";
 internal static string[] Modes=["断点","观察","断言","日志","计次"];
 internal static string[] Fields=["结果","修改前","修改后","变化量","战斗帧","局部帧","目标","事件序号","Buff 实例","对象实例","换人请求编号","原生值","差值"];
 internal static string[] Tests=["每次","有变化","==","!=","<","≤",">","≥"];
 internal bool Stops=>Mode is "断点" or "断言";
 internal bool Matches(TraceRow row)=>
   (!Actor.HasValue||row.Actor==Actor)&&(!Instance.HasValue||row.Instance==Instance)&&(!Target.HasValue||row.Target==Target)&&
   (!AtFrame.HasValue||row.Frame==AtFrame)&&(WhoId==""||WhoId==row.Run.Plan["team"].At(row.Actor)?["id"].Str())&&
   (Kind==""||Kind==row.Kind)&&(Key==""||Key==row.Key)&&(State==""||State==row.State)&&(Mount==""||Mount==row.Mount)&&
   (Asset==""||Asset==row.AssetId)&&(AssetSlot==""||AssetSlot==row.AssetSlot)&&(Node==""||Node==row.NodeId||Node==row.Call)&&
   (Group==""||Group==row.GroupId)&&(Call==""||Call==row.Call)&&
   row.HasPort(Port)&&(Cast==""||Cast==row.Cast)&&(Slot==""||Slot==row.Slot)&&
   (EventBlock==""||EventBlock==row.EventBlock);
 internal double? Read(TraceRow row)=>Field switch {
   "修改前"=>row.Before,"修改后"=>row.After,"变化量"=>row.After-row.Before,"战斗帧"=>row.Frame,"局部帧"=>row.Local,"目标"=>row.Target,
   "事件序号"=>row.Event,"换人请求编号"=>row.Kind=="swap"?row.Instance:null,"Buff 实例"=>row.Kind!="swap"&&!row.ObjectRecord&&row.Instance>0?row.Instance:null,"对象实例"=>row.ObjectRecord&&row.Instance>0?row.Instance:null,"原生值"=>row.Native,"差值"=>row.Value-row.Reference,_=>row.Value};
 internal bool? TestRow(TraceRow row){
   if(Test=="每次")return true;
   if(Test=="有变化")return row.Before.HasValue&&row.After.HasValue?row.Before!=row.After:null;
   if(Read(row) is not double x)return null;
   return Test switch{"=="=>x==Threshold,"!="=>x!=Threshold,"<"=>x<Threshold,"≤"=>x<=Threshold,">"=>x>Threshold,"≥"=>x>=Threshold,_=>null};
 }
 internal static TraceProbe For(TraceRow row,string mode="断点")=>new(){
   Mode=mode,Actor=row.Actor,WhoId=row.Run.Plan["team"].At(row.Actor)?["id"].Str()??"",Kind=row.Kind,Key=row.Key,
   Asset=row.AssetId,AssetSlot=row.AssetSlot,Group=row.GroupId,Call=row.Call,Node=row.NodeId,Port=row.Socket,EventBlock=row.EventBlock,Mount=row.Mount,
   Slot=row.Slot,Field=row.After.HasValue?"修改后":"结果",Caption=row.Desc};
 internal bool SamePoint(TraceProbe b)=>Mode==b.Mode&&Actor==b.Actor&&WhoId==b.WhoId&&Instance==b.Instance&&Target==b.Target&&
   AtFrame==b.AtFrame&&Kind==b.Kind&&Key==b.Key&&State==b.State&&Asset==b.Asset&&AssetSlot==b.AssetSlot&&Node==b.Node&&
   Group==b.Group&&Call==b.Call&&Port==b.Port&&EventBlock==b.EventBlock&&Mount==b.Mount&&Slot==b.Slot&&Cast==b.Cast&&
   Test==b.Test&&Nth==b.Nth&&(Test=="每次"||Field==b.Field&&Threshold==b.Threshold);
 internal string Summary=>string.Join(" · ",new[]{Caption!=""?Caption:Key!=""?Key:Node!=""?Node:Kind!=""?Kind:"全部",
   AtFrame.HasValue?"F"+AtFrame:"",Mount,Slot,Instance.HasValue?"实例 "+Instance:"",Test=="每次"?"":Test=="有变化"?Test:Field+" "+Test+" "+TraceRow.Num(Threshold),
   Nth>0?"第 "+Nth+" 次":""}.Where(x=>!string.IsNullOrWhiteSpace(x)));
 internal string Expression=>string.Join("   ",new[]{Actor==null?"":Actor<0?"队伍":"队员 "+(Actor+1),Kind,Key,State,Asset,AssetSlot,Group,Call,Node,Port,EventBlock,
   Target.HasValue?"目标 "+Target:"",Cast,Summary}.Where(x=>x!=""));
}

sealed class ProbeResult(TraceProbe point){
 internal TraceProbe Point=point;
 internal List<TraceRow> Rows=[];
 internal int Evaluated,Missing,Matched;
 internal TraceRow Previous(int seq){
   int left=0,right=Rows.Count;
   while(left<right){int m=(left+right)/2;if(Rows[m].Seq<=seq)left=m+1;else right=m;}
   return left==0?null:Rows[left-1];
 }
 internal string Count=>!Point.Enabled?"停用":Point.Mode=="断言"?
   Evaluated==0?"未验证":Rows.Count>0?$"失败 {Rows.Count}/{Evaluated}":Missing>0?$"通过 {Evaluated} · 未知 {Missing}":$"通过 {Evaluated}":Rows.Count.ToString("N0")+" 次";
}

sealed class TracePoints {
 readonly string file=Path.Combine(Home,"debug-points.json");
 internal List<TraceProbe> Points=[];
 internal List<ProbeResult> Results=[];
 internal SortedSet<int> Stops=[];
 internal string Warning="";
 internal TracePoints(){
   if(!File.Exists(file))return;
   try{Points=(JsonSerializer.Deserialize<List<TraceProbe>>(File.ReadAllText(file))??[]).Where(x=>x!=null&&TraceProbe.Modes.Contains(x.Mode)).ToList();}
   catch(Exception e){Warning="调试偏好读取失败  "+e.Message;}
 }
 internal void Save(){
   try{Atomic(file,JsonSerializer.Serialize(Points,Pretty));Warning="";}
   catch(Exception e){Warning="调试偏好未保存  "+e.Message;}
 }
 internal void Evaluate(TraceRun run){
   Results.Clear();Stops.Clear();run?.Marks.Clear();
   foreach(var p in Points){
     var result=new ProbeResult(p);Results.Add(result);
     if(run==null||!p.Enabled)continue;
     int count=0;
     var rows=p.AtFrame.HasValue?run.At(p.AtFrame.Value):run.Rows;
     foreach(var row in rows){
       if(!p.Matches(row))continue;
       result.Matched++;
       if(p.Mode=="断言"&&p.Nth>0&&result.Matched!=p.Nth)continue;
       if(p.TestRow(row) is not bool ok){result.Missing++;continue;}
       result.Evaluated++;
       if(p.Mode=="断言"?ok:!ok)continue;
       if(p.Nth>0&&p.Mode!="断言"&&++count!=p.Nth)continue;
       result.Rows.Add(row);
       if(p.Stops){
         Stops.Add(row.Seq);run.Marks[row.Seq]=p.Mode=="断言"?"!":"●";
       }else run.Marks.TryAdd(row.Seq,p.Mode=="观察"?"◉":p.Mode=="计次"?"#":"◆");
     }
   }
 }
}
