namespace Rotation;

// The action list is authoritative. The two auxiliary tracks refer to its
// stable step ids. Result data never enters this model.
static class InputTape {
 internal const int Limit=300,Last=MaxPlanFrames;
 internal static readonly string[] Keys=["skill","burst","attack","charge","dash","aim","jump","returnpos","swap","wait","high_plunge","low_plunge","walk"];
 internal static readonly string[] Titles=["元素战技","元素爆发","普通攻击","重击","冲刺","瞄准射击","跳跃","回位","切换角色","等待","高空下落","低空下落","步行"];
 internal static readonly string[] Modes=["auto","target","manual","relative"];
 internal static readonly string[] AimTitles=["自动索敌","锁定目标","手动方向","相对目标"];
 internal static readonly string[] OnLoss=["pause","hold","nearest","skip"];
 internal static readonly string[] LossTitles=["暂停录制","保持方向","改选最近","放弃施放"];
 internal static string Title(string key)=>Array.IndexOf(Keys,key) is int i&&i>=0?Titles[i]:key;
 internal static string NewId()=>Guid.NewGuid().ToString("N")[..16];
 internal static bool Enabled(J p)=>p?["interactive"] is J t&&t["enabled"]?.Yes()!=false&&!p["custom"].Yes();
 internal static int Length(J p)=>Math.Clamp((int)(p["duration"].D()*60),1,Last);
 internal static string Field(int lane)=>lane switch{0=>"steps",1=>"moves",2=>"aims",_=>throw new ArgumentOutOfRangeException(nameof(lane))};
 internal static Arr Track(J p,int lane)=>(lane==0?p:p["interactive"])[Field(lane)].AsArray();
 internal static void Prepare(J p,bool clear=false){
  if(p["custom"].Yes()&&!clear)throw new InvalidOperationException("自定义脚本仅可回看。可另开空白录制，原脚本仍留在原方案中。");
  p["fixedSeed"]??=7741;
  if(clear){p["custom"]=false;p["script"]="";p["steps"]=new Arr();p["cycles"]=1;p["interactive"]=null;}
  if(p["interactive"]?["version"].I(1)!=1&&p["interactive"]!=null)throw new InvalidOperationException("当前交互轨版本不受支持。");
  p["interactive"]??=new Obj{{"version",1}};
  var t=p["interactive"];t["enabled"]=true;
  if(p["dummyLayout"] is Arr layout){t["placement"]=layout.Copy();p.AsObject().Remove("dummyLayout");}
  t["initial"]??=p["steps"].AsArray().FirstOrDefault(a=>a["key"].Str() is not ("wait" or "returnpos"))?["who"].I()??0;
  t["moves"]??=new Arr();t["aims"]??=new Arr();
  for(int k=0;k<3;k++)foreach(var row in Track(p,k))row[k==0?"sid":"id"]??=NewId();
 }
 internal static void Reconcile(J p){
  if(p?["interactive"] is not J t||p["steps"] is not Arr steps)return;
  var ids=new HashSet<string>();
  foreach(var a in steps){a["sid"]??=NewId();ids.Add(a["sid"].Str());}
  foreach(var k in new[]{"moves","aims"})
   if(t[k] is Arr rows)for(int i=rows.Count-1;i>=0;i--)
    if(rows[i]["bind"] is J b&&!ids.Contains(b.Str()))rows.RemoveAt(i);
  if(t["initial"].I()>=(p["team"] as Arr)?.Count)t["initial"]=0;
 }
 internal static void CopyStep(J p,J step){
  if(p["interactive"] is not J t||step["sid"] is not J old)return;
  string prev=old.Str(),now=NewId();step["sid"]=now;
  // A duplicate is a new continuation. Do not replay the original timestamp.
  foreach(string name in new[]{"at","press","release","buffer"})step.AsObject().Remove(name);
  foreach(string k in new[]{"moves","aims"}){
   if(t[k] is not Arr rows)continue;
   foreach(var g in rows.Where(g=>g["bind"].Str()==prev).ToList()){
    var clone=g.Copy();clone["bind"]=now;clone["id"]=NewId();rows.Add(clone);
   }
  }
 }
 internal static Obj Step(int slot,string key,int at,int times=1,string args="",int buffer=-1)=>
  new(){{"sid",NewId()},{"at",at},{"zone",2},{"key",key},{"who",slot},{"times",times},{"params",args},{"buffer",buffer}};
 internal static Obj Move(int frame,Vector delta,int frames,double speed=5,bool dash=false){
  if(delta.LengthSquared<.000001)throw new ArgumentException("请在战场拖出一条非零路径。");
  delta.Normalize();
  return new(){{"id",NewId()},{"kind","move"},{"at",frame},{"duration",frames},{"mode",dash?"dash":"walk"},{"speed",speed},{"x",delta.X},{"y",delta.Y}};
 }
 internal static Obj Aim(int frame,string kind,double angle=0,int slot=0,int key=0,string loss="pause",double turn=0,int span=0,double limit=0){
  Obj g=new(){{"id",NewId()},{"at",frame},{"kind",kind},{"angle",angle},{"turn",turn},{"duration",span},{"limit",limit}};
  if(kind is "target" or "relative"){g["target"]=slot;g["instance"]=key;g["loss"]=loss;}
  return g;
 }
 internal static int At(J g,IReadOnlyDictionary<string,int> stamps){
  if(g["bind"] is J anchor){
   if(!stamps.TryGetValue(anchor.Str(),out int start)||start<=0)return 0;
   return start+Math.Max(g["kind"].Str() is "move" or "stop"||g["x"]!=null?1:0,g["offset"].I());
  }
  return g["at"].I() is int at&&at>0?at:stamps.GetValueOrDefault(g["sid"].Str());
 }
 internal static int End(J g,int start)=>start+Math.Max(1,g["duration"].I()+(g["turn"].D()!=0?1:0));
 internal static IEnumerable<J> Linked(J plan,string id)=>new[]{1,2}.SelectMany(k=>Track(plan,k)).Where(g=>g["bind"].Str()==id);
 internal static void Shift(J item,int delta){
  foreach(var k in new[]{"at","press","release"})if(item[k] is J frame&&(k!="at"||frame.I()>0)){
   int to=frame.I()+delta;
   if(to<(k=="at"?1:0)||to>Last)throw new InvalidOperationException("移动后有输入超出可用帧范围。");
   item[k]=to;
  }
 }
 internal static void Expand(J p){
  int cycles=p["cycles"].I(),stride=p["interactive"]["cycleFrames"].I();
  var steps=Track(p,0);var loop=steps.Where(a=>a["zone"].I(1)==1).ToArray();
  if(cycles<=1)return;
  if(steps.Count+loop.Length*(cycles-1)>Limit)throw new InvalidOperationException("展开后超过 300 步，请先缩短循环。");
  int at=steps.TakeWhile(a=>a["zone"].I(1)<2).Count();
  var source=new Dictionary<string,J[]>();
  foreach(var row in loop)source[row["sid"].Str()]=Linked(p,row["sid"].Str()).ToArray();
  for(int i=1;i<cycles;i++)foreach(var row in loop){
   var next=row.Copy();var id=NewId();next["sid"]=id;
   if(row["at"].I()>0)Shift(next,i*stride);
   steps.Insert(at++,next);
   foreach(var g in source[row["sid"].Str()]){
    var fresh=g.Copy();fresh["bind"]=id;fresh["id"]=NewId();
    Track(p,g["kind"].Str() is "move" or "stop"||g["x"]!=null?1:2).Add(fresh);
   }
  }
  p["cycles"]=1;
 }
 // Replace [from,to), preserving the untargeted lanes. A bound interval
 // whose parent was removed is converted to an absolute surviving fragment.
 internal static void Cut(J p,int from,int to,int mask,IReadOnlyDictionary<string,int> stamps,int shift=0,bool release=false){
  if(from<1||to<=from||to>Length(p)+1)throw new ArgumentException("请检查重录区间，结束帧不包含在内。");
  if(mask<=0||mask>7)throw new ArgumentException("至少解锁一条输入轨。");
  if(shift<0||shift>Length(p)+1-to)throw new ArgumentException("顺延后超出排轴末帧，请先延长模拟时长。");
  if(p["cycles"].I()>1)throw new InvalidOperationException("局部重录前请先展开循环。");
  var removed=new HashSet<string>();
  if((mask&1)!=0){
   var rows=Track(p,0);
   for(int i=rows.Count-1;i>=0;i--){
    var a=rows[i];int frame=At(a,stamps);
    if(frame==0)throw new InvalidOperationException("有接续步骤尚未触发。请先回放到该步骤或补请求帧。");
    if(a["release"]!=null){
     int down=a["press"].I(),up=a["release"].I();
     if(down<from&&up>=from||down<to&&up>=to){
      if(!release)throw new InvalidOperationException("有长按跨过重录边界，请确认松开或扩大重录范围。");
      RemoveHold(p,a,Math.Max(0,from-down));
     }
    }
    if(frame>=from&&frame<to){removed.Add(a["sid"].Str());rows.RemoveAt(i);}
    else if(frame>=to&&shift!=0){a["at"]=frame;Shift(a,shift);}
   }
  }
  for(int lane=1;lane<=2;lane++){
   var rows=Track(p,lane);
   var result=new Arr();
   foreach(var raw in rows){
    var a=raw.Copy();int start=At(a,stamps),end=End(a,start);
    bool selected=(mask&(1<<lane))!=0;
    if(removed.Contains(a["bind"].Str())){
     if(start==0){
      if(!selected)throw new InvalidOperationException("将删除的动作未能执行，无法为锁定轨上的绑定输入确定原帧。请同时勾选该轨，或保留动作。");
      continue;
     }
     Unlink(a,start);
    }else if(start==0){
     // A bound input with no actual cast stays dormant, even with an offset.
     result.Add(a);continue;
    }
    if(!selected||end<=from){result.Add(a);continue;}
    if(start>=to){
     if(shift!=0&&a["bind"]==null)Shift(a,shift);
     result.Add(a);continue;
    }
    if(start<from){
     var left=a.Copy();
     Trim(left,0,from-start,lane);
     result.Add(left);
    }
    if(end>to){
     Unlink(a,to);
     Trim(a,to-start,end-to,lane);
     if(start<from)a["id"]=NewId();
     Shift(a,shift);
     result.Add(a);
    }
   }
   p["interactive"][Field(lane)]=result;
  }
  Reconcile(p);
 }
 internal static void Unlink(J a,int start){a.AsObject().Remove("bind");a.AsObject().Remove("offset");a["at"]=start;}
 static void Trim(J g,int skip,int keep,int lane){
  if(lane==1){g["duration"]=keep;return;}
  double rate=g["turn"].D()/Math.Max(1,g["duration"].I());
  g["angle"]=g["angle"].D()+rate*skip;
  g["turn"]=rate*(keep-1);g["duration"]=keep-1;
 }
 static void RemoveHold(J plan,J g,int kept){
  g["release"]=g["press"].I()+kept;
  var args=g["params"].Str().Split(',',StringSplitOptions.RemoveEmptyEntries);
  // Some other skills use hold_frames for *additional* channel time.
  // Only a recorded total duration is shortened directly at a cut.
  var member=plan["team"]?.At(g["who"].I());
  bool paired=g["key"].Str()=="skill"&&member!=null&&(member["avatar"] is J av?
    ActionArguments.HoldOption(ActionArguments.Read(av,"skill"))?.PressFrames==true:member["id"].Str()=="alyosha");
  string Shorten(string arg){
   var key=arg.Trim();
   if(paired&&key.StartsWith("hold_frames=",StringComparison.Ordinal)&&int.TryParse(key["hold_frames=".Length..],out int duration)&&duration>0)
     return "hold_frames="+Math.Min(kept,duration);
   return key.StartsWith("hold=",StringComparison.Ordinal)&&int.TryParse(key[5..],out int n)&&n>1?"hold="+kept:arg;
  }
  g["params"]=string.Join(',',args.Select(Shorten));
 }
}
