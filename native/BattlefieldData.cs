namespace Rotation;

// Per-leaf display state. A duplicate viewport has its own camera and layers
// and shares only the battle result and the timeline cursor.
sealed class BattlefieldSettings {
 public bool Grid {get;set;}=true;
 public bool Names {get;set;}=true;
 public bool Aura {get;set;}=true;
 public bool Facing {get;set;}=true;
 public bool Bodies {get;set;}=true;
 public bool Objects {get;set;}=true;
 public bool Fields {get;set;}=true;
 public bool Threats {get;set;}=true;
 public bool Attacks {get;set;}=true;
 public bool Damage {get;set;}=true;
 public bool Solo {get;set;}
 public bool Trails {get;set;}=true;
 public bool Follow {get;set;}
 public bool? Inspector {get;set;}
 public int Hold {get;set;}=12;
 public double Speed {get;set;}=1;
 public double Zoom {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public BattlefieldSettings Clone()=>(BattlefieldSettings)MemberwiseClone();
}

sealed class FieldShape {
 public string Kind {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public double DX {get;set;}
 public double DY {get;set;}
 public double R {get;set;}
 public double Inner {get;set;}
 public double Width {get;set;}
 public double Length {get;set;}
 public double Angle {get;set;}
 public int Key {get;set;}
 internal Point Center=>new(X,Y);
 // +Y is forward. A box extends from its near edge, not its centre.
 internal Point PointAt(double localX,double localY)=>new(X+DY*localX+DX*localY,Y-DX*localX+DY*localY);
 internal Point[] Corners=>[PointAt(-Width/2,0),PointAt(-Width/2,Length),PointAt(Width/2,Length),PointAt(Width/2,0)];
 internal string Title=>Kind switch{"box"=>"矩形","circle"=>Inner>0?"环形":"圆形","fan"=>"扇形","target"=>"指定目标","set"=>"目标集合",_=>"无空间范围"};
 internal string SizeText=>Kind switch{
   "circle"=>Inner>0?$"内 {Inner:0.###} m · 外 {R:0.###} m":$"半径 {R:0.###} m","box"=>$"宽 {Width:0.###} × 长 {Length:0.###} m",
   "fan"=>$"半径 {R:0.###} m · {Angle:0.#}°","target"=>Key==0?"前台角色":"目标 #"+Key,
   "set"=>"按已选集合判定",_=>""};
 internal double Bearing=>FieldScene.Bearing(DX,DY);
 // A point-in-shape test for picking and the inspector's centre readout only.
 // All contact outcomes come from the engine's collider checks.
 internal bool Contains(Point p){
   Vector v=p-Center;
   double u=v.X*DX+v.Y*DY;
   return Kind switch{
    "circle"=>v.Length>=Inner&&v.Length<=R,
    "fan"=>v.Length<=R&&u>=v.Length*Math.Cos(Angle*Math.PI/360),
    "box"=>Math.Abs(v.X*DY-v.Y*DX)<=Width/2&&u>=0&&u<=Length,
    _=>false
   };
 }
 internal Rect Bounds {
   get{
     if(Kind=="box"){var r=Rect.Empty;foreach(var p in Corners)r.Union(p);return r;}
     if(Kind is "circle" or "fan")return new Rect(X-R,Y-R,R*2,R*2);
     return Rect.Empty;
   }
 }
}

class FieldPose {
 public int Count {get;set;}
 public int F {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public double DX {get;set;}
 public double DY {get;set;}
 public double R {get;set;}
 public bool Primary {get;set;}
 public FieldShape Area {get;set;}
 public FieldIntent Intent {get;set;}
 internal bool ShowArea(BattlefieldSettings layers)=>Area!=null&&(Intent==null?layers.Fields:layers.Threats);
 public string[] Members {get;set;}
 internal Point Center=>new(X,Y);
 internal Rect Bounds=>new(X-R,Y-R,R*2,R*2);
}

sealed class FieldTrack {
 public string Id {get;set;}
 public string Kind {get;set;}
 public string Name {get;set;}
 public int Owner {get;set;}
 public int Slot {get;set;}
 public int Generation {get;set;}
 public double Height {get;set;}
 public int Start {get;set;}
 public int End {get;set;}
 public FieldPose[] Steps {get;set;}
 internal int Occurrence;
 internal int Key=>Id[0]=='t'?int.Parse(Id.AsSpan(1)):-1;
 internal string TypeText=>Kind switch{
  "enigma"=>"待显化的元虚","manifest"=>"元虚显化",
  "player"=>"前台","enemy"=>"敌人","danger"=>"危险区域","core"=>"草原核","field"=>"领域","orbit"=>"环绕攻击","summon"=>"召唤物","construct"=>"岩造物","pickup"=>"拾取物",_=>"场上物件"};
 internal bool Visible(BattlefieldSettings o)=>Kind switch{
   "player" or "enemy"=>true,"danger"=>o.Threats,"field"=>o.Fields,_=>o.Objects};
 internal int Step(int f){
   int left=0,right=Steps.Length;
   while(left<right){int mid=(left+right)/2;if(Steps[mid].F<=f)left=mid+1;else right=mid;}
   return left-1;
 }
 internal FieldPose At(int f)=>f<Start||f>End?null:Steps[Step(f)];
}
sealed class FieldContact {
 public double Part {get;set;}
 public double Angle {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 internal Point Position=>new(X,Y);
}
sealed class FieldSweep {
 public int Until {get;set;}
 public int Number {get;set;}
 public int Start {get;set;}
 public string Kind {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public double PrevX {get;set;}
 public double PrevY {get;set;}
 public double From {get;set;}
 public double To {get;set;}
 public bool Swept {get;set;}
 public double[] Via {get;set;}
 internal Dictionary<int,(int f,FieldTest test)> First=[];
 internal Point Origin(double part)=>new(PrevX+(X-PrevX)*part,PrevY+(Y-PrevY)*part);
 internal double Travel{
   get{
    double at=From,sum=0;
    foreach(var d in (Via??[]).Append(To)){sum+=Math.Abs(d-at);at=d;}
    return sum;
   }
 }
}
sealed class FieldTest {
 public string Detail {get;set;}
 public int Retry {get;set;}
 public int Rank {get;set;}
 public FieldContact Contact {get;set;}
 public int Key {get;set;}
 public string Kind {get;set;}
 public string State {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public double R {get;set;}
 public int Hit {get;set;}
 internal string Id=>"t"+Key;
 internal Point Center=>new(X,Y);
 internal bool Landed=>State is "hit" or "aura";
 internal string Label=>State switch{
  "hit"=>Kind=="gadget"?"接触":"命中","aura"=>"提交附着","outside"=>"范围外","limit"=>"选取上限",
  "interval"=>"同目标受击间隔","duplicate"=>"本束已命中","height"=>"高度不足","picked"=>"已锁定，未接触","filtered"=>"不在选取集合","other"=>"非指定目标","dead"=>"已退场","ignored"=>"排除自身",_=>"未命中"};
}
sealed class SightPoint {
 public int F {get;set;}
 public int Key {get;set;}
 public double Part {get;set;}
 public double Bearing {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public double OriginX {get;set;}
 public double OriginY {get;set;}
 internal Point Origin=>new(OriginX,OriginY);
 internal Point Position=>new(X,Y);
}
sealed class FieldView {
 public int Start {get;set;}
 public int End {get;set;}
 public double Angle {get;set;}
 public double Radius {get;set;}
 public bool Swept {get;set;}
 public SightPoint[] Seen {get;set;}=[];
}
sealed class FieldObserver:FieldPose {
 public int PrimaryKey {get;set;}
}
sealed class FieldSelection {
 public FieldObserver Observer {get;set;}
 public FieldView View {get;set;}
 public FieldSweep Sweep {get;set;}
 public int F {get;set;}
 public bool Only {get;set;}
 public FieldTest[] Checks {get;set;}
}
sealed class FieldAttack {
 public FieldObserver Observer {get;set;}
 public int F {get;set;}
 public int Source {get;set;}
 public int Actor {get;set;}
 public bool Hostile {get;set;}
 public int Origin {get;set;}
 public string Name {get;set;}
 public string Element {get;set;}
 public FieldShape Shape {get;set;}
 public bool Locked {get;set;}
 public bool Aura {get;set;}
 public FieldSelection Selection {get;set;}
 public FieldTest[] Checks {get;set;}
 internal int Number;
 internal FieldTrack Manifest;
 internal string DisplayName=>Aura&&Manifest!=null?Manifest.Name+" · 单独附着":Name;
 internal FieldTest[] Tests;
 internal int Lands=>Tests.Count(x=>x.Landed&&x.Kind!="gadget");
 internal int Candidates=>Tests.Count(x=>x.Kind!="gadget");
 internal string Outcome=>Lands>0?(Aura?"提交附着 ":"命中 ")+Lands:Tests.Any(x=>x.Landed)?"接触物件":"未命中";
 internal string Color=>BattleColors.Element(Element);
 internal void Prepare(int number){
   Number=number;
   Checks??=[];
   // Ordered blueprint attacks have a pre-filtered target list. Prefer the
   // actual contact position for each submitted instance. Preserve any
   // exclusions at the time of selection, including locked targets that left.
   Tests=Selection?.Checks is {Length:>0} earlier?
     [..Checks,..earlier.Where(c=>!Checks.Any(h=>h.Key==c.Key))]:Checks;
 }
}

sealed partial class FieldScene {
 public int Version {get;set;}
 public string Seed {get;set;}
 public int End {get;set;}
 public int? Cut {get;set;}
 public int Invalid {get;set;}
 public FieldTrack[] Tracks {get;set;}=[];
 public FieldAttack[] Attacks {get;set;}=[];
 internal J Report;
 internal string[] Names,Colors;
 internal Hit[] Hits;
 internal int[] Ticks;
 internal Rect Overview;
 internal int Sample;
 internal int Last=>Cut.HasValue?Math.Min(End,Cut.Value-1):End;
 readonly Dictionary<int,FieldAttack[]> groups=new();
 readonly Dictionary<int,J[]> incoming=new();
 readonly Dictionary<int,J[]> choices=new();
 internal J LastChoice(int key,int frame){
  if(!choices.TryGetValue(key,out var records))return null;
  int lo=0,hi=records.Length;
  while(lo<hi){int mid=(lo+hi)/2;if(records[mid]["frame"].I()<=frame)lo=mid+1;else hi=mid;}
  return lo==0?null:records[lo-1];
 }
 internal J[] ThreatsAt(int f)=>incoming.GetValueOrDefault(f)??[];
 readonly Dictionary<string,FieldTrack> byID=new();
 List<FieldTrack>[] seconds;
 string defaultEnemy;
 internal static double Bearing(double x,double y)=>(Math.Atan2(x,y)*180/Math.PI+360)%360;
 static readonly JsonSerializerOptions Reader=new(){PropertyNameCaseInsensitive=true};
 internal static FieldScene Read(J data,string[] names,string[] colors,Hit[] hits,string enemy,int sample){
   var s=data?["spatial"]?.Deserialize<FieldScene>(Reader)??new(){End=data?["frames"]?.AsArray().Count-1??0};
   s.Report=data;s.Names=names;s.Colors=colors;s.Hits=hits;s.defaultEnemy=enemy;s.Sample=sample;
   int n=0;
   foreach(var a in s.Attacks)a.Prepare(++n);
   foreach(var group in s.Attacks.Where(a=>a.Selection?.Sweep!=null).GroupBy(a=>(a.Actor,a.Selection.Sweep.Number,a.Selection.Sweep.Start))){
     Dictionary<int,(int f,FieldTest test)> first=[];
     foreach(var shot in group.OrderBy(a=>a.F)){
       shot.Selection.Sweep.First=first;
       foreach(var test in shot.Selection.Checks??[])if(test.Contact!=null)first.TryAdd(test.Key,(shot.F,test));
     }
   }
   foreach(var g in s.Attacks.Where(a=>a.F<=s.Last).GroupBy(a=>a.F))s.groups[g.Key]=g.ToArray();
   if(data?["enemyDecisions"] is Arr choices)
    foreach(var g in choices.Where(a=>a["slot"].I()>0&&a["frame"].I()<=s.Last).GroupBy(a=>a["target"].I()))s.choices[g.Key]=g.OrderBy(a=>a["frame"].I()).ToArray();
   if(data?["enemyActions"] is Arr actions)
    foreach(var g in actions.Where(a=>a["frame"].I()<=s.Last).GroupBy(a=>a["frame"].I()))s.incoming[g.Key]=g.ToArray();
   s.Ticks=s.groups.Keys.Order().ToArray();
   s.IndexEnigmas();
   s.seconds=Enumerable.Range(0,s.End/60+1).Select(_=>new List<FieldTrack>()).ToArray();
   var bounds=Rect.Empty;
   foreach(var t in s.Tracks){
     s.byID[t.Id]=t;
     for(int i=t.Start/60;i<=t.End/60&&i<s.seconds.Length;i++)s.seconds[i].Add(t);
     foreach(var p in t.Steps)bounds.Union(p.Bounds);
   }
   // Give identical simultaneous objects stable ordinals for their whole
   // lifetime. In particular, deleting #1 must not relabel #2 under the mouse.
   foreach(var group in s.Tracks.Where(t=>t.Kind is not ("player" or "enemy")).GroupBy(t=>(t.Kind,t.Name))){
     var ordered=group.OrderBy(t=>t.Start).ToArray();
     if(ordered.Length<2||!ordered.Skip(1).Where((t,i)=>t.Start<=ordered[i].End).Any())continue;
     var numbers=new Dictionary<string,int>();
     foreach(var t in ordered){
       if(!numbers.TryGetValue(t.Id,out t.Occurrence))numbers[t.Id]=t.Occurrence=numbers.Count+1;
     }
   }
   if(bounds.IsEmpty)bounds=new Rect(-3,-3,6,6);
   s.Overview=bounds;
   return s;
 }
 internal int Next(int f,int direction){
   var n=Array.BinarySearch(Ticks,f);
   int pos=direction<0?(n>=0?n:~n)-1:n>=0?n+1:~n;
   return pos>=0&&pos<Ticks.Length?Ticks[pos]:-1;
 }
 internal FieldAttack[] At(int f,int hold=0){
   if(f>Last||f<0)return [];
   if(groups.TryGetValue(f,out var batch))return batch;
   int prev=Next(f,-1);
   return prev>=0&&prev+hold>=f?groups[prev]:[];
 }
 internal FieldTrack Track(string id,int f){
   if(id==null||f<0||f>Last)return null;
   if(byID.TryGetValue(id,out var t)&&t.Start<=f&&f<=t.End)return t;
   return seconds[f/60].FirstOrDefault(x=>x.Id==id&&x.Start<=f&&f<=x.End);
 }
 internal IEnumerable<FieldTrack> Alive(int f)=>f<0||f>Last?[]:seconds[f/60].Where(t=>t.Start<=f&&f<=t.End);
 internal J Row(int f)=>Report["frames"][f];
 internal int Active(int f)=>Row(f)[0].I();
 internal J Target(int key,int f)=>Row(f)[8].AsArray().FirstOrDefault(t=>t[0].I()==key);
 internal string Who(int i)=>i>=0&&i<Names.Length?Names[i]:"系统";
 internal string ActorColor(int i)=>i>=0&&i<Colors.Length?Colors[i]:White;
 internal string Caption(FieldTrack t,int f){
   if(t.Kind=="enigma")return $"元虚 ×{t.At(f)?.Count??0}";
   if(t.Kind=="manifest")return "显化 · "+t.Name;
   if(t.Kind=="player")return Who(Active(f));
   if(t.Kind=="enemy"){
     var name=Target(t.Key,f).At(10).Str();
     return (name.Length>0?name:defaultEnemy)+" #"+t.Key;
   }
   var label=string.IsNullOrEmpty(t.Name)?t.TypeText:t.Name;
   // Core lifecycle logs use the engine target key, also for single cores.
   // Keep that identity across birth, conversion and expiry.
   if(t.Kind=="core"&&t.Key>=0)return $"{label} #{t.Key}";
   return t.Occurrence>0?$"{label} #{t.Occurrence}":label;
 }
 internal string Caption(string id,int f){
   if(id.StartsWith('a')&&int.TryParse(id.AsSpan(1),out int j))return Who(j);
   if(Track(id,f) is {} t)return Caption(t,f);
   if(byID.TryGetValue(id,out t))return Caption(t,t.End);
   return id.StartsWith('t')?"目标 #"+id[1..]:id;
 }
 internal string Tint(FieldTrack t,int f)=>t.Kind switch{
   "enigma"=>"#68E6FF","manifest"=>t.Name switch{"山中亭"=>"#F7CD81","树下琴"=>"#BEA7FF",_=>"#72F0C3"},
   "player"=>Preferences.Current.Changed("battle.ally")?"@battle.ally":ActorColor(Active(f)),"enemy"=>"@battle.enemy","construct"=>"#F6CA77",
   "pickup"=>"#8ECCFF","core"=>BattleColors.Reaction(t.Name)??"#B7E87F",
   "danger"=>"#FF8765","field"=>"#55D9C3","summon" or "orbit"=>t.Owner>=0?ActorColor(t.Owner):"#B4A1FF",
   _=>BattleColors.Reaction(t.Name)??"#EEC482"};
 internal Hit Damage(FieldTest t)=>t.Hit>0&&t.Hit<=Hits.Length?Hits[t.Hit-1]:null;
 internal string Publisher(FieldAttack a)=>a.Hostile?"敌方":Who(a.Actor);
 internal object Export(int f)=>Version!=1||f<0||f>Last?null:new {
   样本=Sample,种子=Seed,单位="米",坐标系="X 向右，Y 向上，朝向为单位向量",帧=f,
   帧末对象=Alive(f).Select(t=>{
     var p=t.At(f);
     return new{编号=t.Id,名称=Caption(t,f),种类=t.TypeText,归属=t.Owner<0?null:Who(t.Owner),
       首帧=t.Start,末帧=t.End,槽位=t.Slot,登场代次=t.Generation,最低触达高度=t.Height,上次变化帧=p.F,p.X,p.Y,p.DX,p.DY,碰撞半径=p.R,主目标=p.Primary,
       作用范围=p.Area,敌人行动=p.Intent,元虚数量=t.Kind=="enigma"?p.Count:(int?)null,成员=p.Members?.Select(id=>new{编号=id,名称=Caption(id,f)})};
   }),
   敌方行动与受击=ThreatsAt(f),
   当帧判定=At(f).Select(a=>new{
     编号=a.Number,来源帧=a.Source,施加者=Publisher(a),名称=a.Name,元素=a.Element,范围=a.Shape,
     仅附着=a.Aura,锁定目标=a.Locked,选取=a.Selection,
     目标=a.Tests.Select((q,i)=>{
       var h=Damage(q);
       return new{编号=q.Id,名称=Caption(q.Id,f),结果=q.Label,
         观测=Measure(a,q).Export(),位置帧=i<a.Checks.Length?f:a.Selection?.F,q.X,q.Y,碰撞半径=q.R,
         逐击序号=q.Hit==0?(int?)null:q.Hit,伤害=h?.Damage,类别=h?.Category,显示数值=h?.DisplayDamage,暴击=h?.Crit,反应=h?.Reaction};
     })
   })
 };
}

partial class MainWin {
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<J,FieldScene> fieldScenes=new();
 FieldScene SceneFor(J data)=>fieldScenes.GetValue(data,r=>{
   string enemy=actual?["monster"] is {} m?db["monsters"].At(m["id"].I())?["name"].Str()??"敌人":"木桩";
   return FieldScene.Read(r,chart.Names,chart.Colors,chart.Hits,enemy,recording?.Sample??1);
 });
}
