namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane {
  internal readonly record struct Change(int Frame,string Name);
  internal static List<Change> Changes(J a,J b,J leftTrack=null,J rightTrack=null){
   var parts=new Dictionary<string,int>();
   void Diff(int frame,string label){
    if(frame>=0&&frame<parts.GetValueOrDefault(label,int.MaxValue))parts[label]=frame;
   }
   var rows=a["frames"].AsArray();var compare=b["frames"].AsArray();
   for(int i=0;i<Math.Min(rows.Count,compare.Count);i++)
    if(!J.DeepEquals(rows[i],compare[i])){Diff(i,"逐帧状态");break;}
   if(rows.Count!=compare.Count)Diff(Math.Min(rows.Count,compare.Count),"时长");
   void Lists(Arr x,Arr y,string title,Func<J,int> stamp){
    x??=new();y??=new();
    for(int i=0;i<Math.Max(x.Count,y.Count);i++)if(!J.DeepEquals(x.At(i),y.At(i))){
     Diff(Math.Min(i>=x.Count?int.MaxValue:stamp(x[i]),i>=y.Count?int.MaxValue:stamp(y[i])),title);break;
    }
   }
   Lists(a["hits"] as Arr,b["hits"] as Arr,"逐击伤害",v=>v[0].I());
   Lists(a["spatial"]["attacks"] as Arr,b["spatial"]["attacks"] as Arr,"命中判定",v=>v["f"].I());
   var left=a["spatial"]["tracks"].AsArray();var right=b["spatial"]["tracks"].AsArray();
   for(int j=0;j<Math.Max(left.Count,right.Count);j++){
    J l=left.At(j),r=right.At(j);
    Lists(l?["steps"] as Arr,r?["steps"] as Arr,"位置或朝向",s=>s["f"].I());
    if(l!=null&&r!=null&&l["end"].I()!=r["end"].I())Diff(Math.Min(l["end"].I(),r["end"].I())+1,"对象离场");
   }
   if(leftTrack!=null&&rightTrack!=null){
    foreach(var field in new[]{"actions","gestures"}){
     var lhs=Inputs(leftTrack,a,field);var rhs=Inputs(rightTrack,b,field);
     for(int i=0;i<Math.Max(lhs.Length,rhs.Length);i++){
      if(i<lhs.Length&&i<rhs.Length&&J.DeepEquals(lhs[i],rhs[i]))continue;
      Diff(Math.Min(i<lhs.Length?lhs[i]["at"].I():int.MaxValue,i<rhs.Length?rhs[i]["at"].I():int.MaxValue),
       field=="actions"?"动作请求":"走位或转向输入");
      break;
     }
    }
   }
   return parts.OrderBy(p=>p.Value).Select(p=>new Change(p.Value,p.Key)).ToList();
  }
  // Compare actual sample frames for auto-timed steps, and the explicitly
  // requested frame for delayed ones. Local identifiers are not gameplay.
  static J[] Inputs(J track,J run,string field){
   var requested=new Dictionary<string,int>();var cast=new Dictionary<string,int>();
   foreach(var row in run["inputs"] as Arr??new()){
    string id=row["id"].Str();
    if(row["status"].Str()=="requested")requested[id]=row["frame"].I();
    if(row["status"].Str()=="executed")cast[id]=row["frame"].I();
   }
   var entries=new List<J>();
   foreach(var item in track[field] as Arr??new()){
    int at=item["at"].I();
    if(item["bind"] is J key){
     if(!cast.TryGetValue(key.Str(),out int origin))continue;
     at=origin+Math.Max(item["kind"].Str() is "move" or "stop"?1:0,item["offset"].I());
    }else if(at==0)at=requested.GetValueOrDefault(item["id"].Str());
    if(at<1||at>=run["frames"].AsArray().Count)continue;
    var v=item.Copy().AsObject();
    v.Remove("id");v.Remove("bind");v.Remove("offset");v["at"]=at;entries.Add(v);
   }
   return entries.OrderBy(x=>x["at"].I()).ToArray();
  }
  internal static (int frame,string key) Difference(J a,J b){
   var changes=Changes(a,b);
   return changes.Count>0?(changes[0].Frame,changes[0].Name):(-1,"");
  }
  internal static bool Water(J plan,int index){
   var m=plan["team"].At(index);
   return m?["id"].Str()=="neuvillette"||m?["avatar"]?["effectIdentity"].Str()=="neuvillette";
  }
  static bool HasJet(J plan)=>plan?["steps"] is Arr rows&&rows.Any(a=>a["key"].Str()=="charge"&&Water(plan,a["who"].I()));
  internal static J WaterVariant(J source,string mode){
   var plan=source.Copy();
   if(!HasJet(plan))throw new InvalidOperationException("当前轨道还没有那维莱特的重击。");
   var config=plan["interactive"];
   var sweep=(config["sweep"]??=new Obj());
   string method=sweep["mode"].Str()=="swept"?"swept":"sample";
   sweep["mode"]=mode is "spin" or "original"?"original":method;
   sweep["perWave"]=mode=="wave";sweep["waterFinish"]=mode=="finish";
   foreach(var step in plan["steps"].AsArray()){
    if(step["key"].Str()!="charge"||!Water(plan,step["who"].I()))continue;
    var parts=step["params"].Str().Split(',',StringSplitOptions.RemoveEmptyEntries).Where(s=>!s.StartsWith("spin=",StringComparison.Ordinal)).ToList();
    if(mode=="spin")parts.Add("spin=1");
    step["params"]=string.Join(",",parts);
   }
   return plan;
  }
  internal readonly record struct Contact(int Count,int First,int Last,double Damage){
   public string Span=>Count==0?"未命中":Count==1?"1 次  F"+First:$"{Count} 次  F{First} – {Last}";
  }
  internal static Dictionary<int,Contact> Contacts(J run,J plan,bool jets,bool surges=false){
   bool Accept(J h){
    if(!jets)return true;
    string title=h[2].Str();
    return Water(plan,h[1].I())&&(surges?title.Contains("洪流"):title.Contains("衡平推裁")&&!title.Contains("洪流"));
   }
   return run["hits"].AsArray().Where(h=>h[6].I()>0&&Accept(h)).GroupBy(h=>h[6].I())
    .ToDictionary(g=>g.Key,g=>new Contact(g.Count(),g.Min(h=>h[0].I()),g.Max(h=>h[0].I()),g.Sum(h=>h[7].D())));
  }
  void Compare()=>Run(()=>CompareWith(null,"主方案"));
  void CompareJet(){
   if(!IsOwner||desk.Plan==null||desk.Busy||!HasJet(desk.Plan))return;
   int interval=desk.Plan["interactive"]?["sweep"]?["waterInterval"].I(24)??24;
   string[] names=["原有正面判定","理想环扫 · 半径 15 米",$"逐目标间隔 · {interval} 帧",$"逐目标间隔 · {interval} 帧 + 自然收招","每段各命中一次"];
   string[] modes=["original","spin","interval","finish","wave"];int index=1;
   if(!Form("对照衡平推裁",Col(Section("为对照副本选择判定方式"),
    Pick(names,index,k=>index=k),Words("保留当前队伍、种子、走位与方向轨。适用于那维莱特的全部重击。原有判定和理想环扫会关闭该副本的实验扫动。"),
    Words("理想环扫按圆形范围估算。自然收招在最终帧检查范围，提前停止不追加命中。各项实验仍需实测校准。",Gold)),"计算对照",525,338))return;
   Run(()=>CompareWith(WaterVariant(desk.Plan,modes[index]),names[index]));
  }
  internal Task CompareWith(J other,string name)=>desk.Try(async()=>{
   var current=desk.Plan;var left=other??w.plan.Copy();var next=current.Copy();
   left["fixedSeed"]=next["fixedSeed"].Copy();
   left["iterations"]=1;next["iterations"]=1;
   async Task<J> RunOne(J p)=>await Bridge("run",p,new Obj{{"spatial",true}});
   var a=await RunOne(left);var b=await RunOne(next);
   bool tracks=left["interactive"]?["enabled"].Yes()==true&&next["interactive"]?["enabled"].Yes()==true;
   var x=tracks?await Bridge("track",left):null;var y=tracks?await Bridge("track",next):null;
   var changes=await Task.Run(()=>Changes(a,b,x,y));
   if(desk.Plan!=current||!w.IsLoaded||!IsOwner)return;
   bool jets=other!=null;
   string Squad(J p)=>string.Join("、",p["team"].AsArray().Select(m=>w.people.GetValueOrDefault(m["id"].Str())?["name"].Str()??m["avatar"]?["name"].Str()??m["id"].Str()));
   int Count(J r)=>r["hits"].AsArray().Count(h=>h[6].I()>0);
   string Label(J p,J r)=>$"{Squad(p)}    ·    F0 – {r["frames"].AsArray().Count-1}    ·    {r["total"].D():N1} 伤害    ·    {Count(r)} 击";
   string hint=changes.Count==0?"逐帧、逐击和几何数据相同":$"首次差异   F{changes[0].Frame}   ·   {changes[0].Name}";
   var box=Col(Section("A   "+name),Words(Label(left,a),White),
    Section("B   当前草稿"),Words(Label(next,b),White),
    Words($"两侧按草稿种子 {next["fixedSeed"]} 各算一次。定位时跳到草稿的对应帧。"));
   if(!J.DeepEquals(left["team"],next["team"]))Add(box,Words("两份方案的队伍或练度存在差异。",Gold));
   if(!tracks)Add(box,Words("普通方案没有独立的输入轨，仅对照战斗结果。"));
   if(jets)Add(box,Words("实验对照，理想环扫为范围近似。六命额外洪流另计。",Gold));
   Add(box,Section("首次差异 · 选择定位帧"));
   int[] frames=changes.Select(c=>c.Frame).Distinct().Where(f=>f<=desk.MaxFrame).ToArray();
   int selected=frames.FirstOrDefault(-1);
   if(changes.Count==0)Add(box,Words(hint,Green));
   else{
    var picks=changes.GroupBy(c=>c.Frame).Select(g=>(frame:g.Key,label:"F"+g.Key+"   "+string.Join("、",g.Select(c=>c.Name)))).ToArray();
    var buttons=new List<(Button control,int frame)>();
    void Choose(int frame){
     selected=frame;
     foreach(var (button,f) in buttons){
      button.Background=B(f==frame?"#355D85":"#303944");
      button.Foreground=B(f==frame?White:"#D8E0EB");
     }
    }
    foreach(var entry in picks){
     if(entry.frame>desk.MaxFrame){Add(box,Words(entry.label+"  ·  超出草稿末帧"));continue;}
     var button=Tool(entry.label,()=>Choose(entry.frame));
     button.HorizontalContentAlignment=HorizontalAlignment.Left;
     buttons.Add((button,entry.frame));Add(box,button);
    }
    Choose(selected);
   }
   void Table(string heading,bool extra=false){
    var m=Contacts(a,left,jets,extra);var n=Contacts(b,next,jets,extra);
    if(extra&&m.Count==0&&n.Count==0)return;
    var keys=m.Keys.Concat(n.Keys).Distinct().Order().ToArray();
    Add(box,Section(heading));
    if(keys.Length==0){Add(box,Words("两侧均未命中"));return;}
    var table=new Grid();
    table.ColumnDefinitions.Add(new(){Width=new GridLength(78)});
    foreach(int _ in new[]{1,2})table.ColumnDefinitions.Add(new());
    void RowOf(string slot,string first,string second,bool header=false){
     int i=table.RowDefinitions.Count;
     table.RowDefinitions.Add(new(){Height=GridLength.Auto});
     Put(table,Words(slot,header?Dim:Blue),i,0);
     Put(table,Words(first,header?Dim:White),i,1);
     Put(table,Words(second,header?Dim:first!=second?Gold:White),i,2);
    }
    RowOf("实例","A  次数 · 首末帧 · 伤害","B  次数 · 首末帧 · 伤害",true);
    string Cell(Contact c)=>c.Count==0?c.Span:c.Span+"    "+c.Damage.ToString("N1");
    foreach(var key in keys)RowOf("#"+key,Cell(m.GetValueOrDefault(key)),Cell(n.GetValueOrDefault(key)));
    Add(box,table);
   }
   Table(jets?"衡平推裁 · 各目标命中与伤害":"全队 · 各目标命中与伤害");
   if(jets)Table("洪流 · 各目标命中与伤害",true);
   if(Form("输入与命中对照",box,selected<0?"返回":"定位所选帧",740,603)&&selected>=0)
    _=Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>Go(selected)));
   desk.Note=hint;
  });
 }
}
