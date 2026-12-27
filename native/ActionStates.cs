namespace Rotation;

// The editable form retains group IDs and per-call overrides. The runtime
// receives only compiled actions and stable destinations within this timeline.
sealed class ClipHook {
 public string Phase {get;set;}="enter";
 public string Group {get;set;}="";
 public Dictionary<string,double> Overrides {get;set;}=new();
}
sealed class ActionClip {
 public string Policy {get;set;}="fixed";
 public string Input {get;set;}="either";
 public string Next {get;set;}="";
 public string Fallback {get;set;}="";
 public int Priority {get;set;}
 public int Rate {get;set;}=100;
 public int Queue {get;set;}
 public string Protection {get;set;}="";
 public List<string> Allow {get;set;}=new();
 public List<ClipHook> Hooks {get;set;}=new();
 internal ActionClip Copy(){
  var q=(ActionClip)MemberwiseClone();
  q.Allow=[..Allow];q.Hooks=Hooks.Select(h=>new ClipHook{Group=h.Group,Phase=h.Phase,Overrides=new(h.Overrides)}).ToList();return q;
 }
}
static class StateTracks {
 internal static readonly Dictionary<string,string> Kinds=new(){
  ["action"]="主动作",["motion"]="移动",["stance"]="姿态",["input"]="输入权限",["guard"]="防护",["status"]="技能状态"
 };
 internal static readonly Dictionary<string,string> Clocks=new(){
  ["frame"]="战斗绝对帧",["elapsed"]="施放经过帧",["cursor"]="播放头",["local"]="状态局部帧",["loop"]="已循环次数",
  ["input"]="当帧输入",["timeout"]="是否超时",["inState"]="区块激活",["param"]="排轴参数",
  ["before"]="资源原值",["after"]="资源新值",["difference"]="资源变化量"
 };
 internal static readonly string[] Phases=["enter","update","period","input","exit","cancel"];
 internal static readonly string[] Policies=["fixed","until","either","input"];
 internal static readonly string[] Permissions=["dash","jump","swap","skill","burst","attack","charge","walk","low_plunge","high_plunge"];
 internal static TimelineEvent[] Actions(BlueprintDoc d)=>d.Tracks.Where(t=>t.Kind=="action"&&!t.Disabled)
     .SelectMany(t=>t.Events).OrderBy(e=>e.Frame).ToArray();
 internal static void Check(BlueprintDoc doc,List<Issue> issues){
   var main=Actions(doc);
   var active=doc.Tracks.Where(t=>!t.Disabled).SelectMany(t=>t.Events).ToList();
   foreach(var g in active.GroupBy(e=>e.Id).Where(g=>g.Count()>1))
     issues.Add(new("state.duplicate",IssueLevel.Error,"区块编号重复 "+g.Key,g.Key));
   for(int i=0;i<main.Length;i++){
     var e=main[i];
     if(i==0&&e.Frame!=0||i>0&&main[i-1].Frame+main[i-1].Duration>e.Frame)
       issues.Add(new("state.range",IssueLevel.Error,"第一个主动作应从第 0 帧开始，主动作之间不能重叠。",e.Id));
   }
   foreach(var n in doc.Nodes.Concat(doc.Groups.SelectMany(g=>g.Nodes))){
     if(n.Type=="skillTransition"&& (main.Length==0 || n.Text=="jump"&&!main.Any(e=>e.Id==n.Key)||n.Text is not ("jump" or "end" or "cancel")))
       issues.Add(new("state.target",IssueLevel.Error,"请选择本图有效的主动作区块。",n.Id));
     if((n.Type=="skillParam"||n.Type=="skillClock"&&n.Text=="param")&&
        (!ActionArguments.ValidKey(n.Key)||n.Type=="skillParam"&&(!double.IsFinite(n.Value)||n.Value!=Math.Truncate(n.Value)||Math.Abs(n.Value)>100000000)))
       issues.Add(new("action.param",IssueLevel.Error,"动作参数名以英文字母或下划线开头，后续可包含数字。缺省值请填整数。",n.Id));
     if(n.Type=="skillClock"&&(!Clocks.ContainsKey(n.Text)||n.Text=="inState"&&!active.Any(e=>e.Clip!=null&&e.Id==n.Key)))
       issues.Add(new("state.query",IssueLevel.Error,"时钟类型、区块或动作参数无效。",n.Id));
   }
   foreach(var t in doc.Tracks.Where(t=>!t.Disabled)){
     foreach(var e in t.Events){
       if(e.Clip==null&&!Kinds.ContainsKey(t.Kind))continue;
       void Error(string message)=>issues.Add(new("state.clip",IssueLevel.Error,message,e.Id));
       var c=e.Clip;
       if(c==null||!Kinds.ContainsKey(t.Kind)){Error("区块与轨道类型不匹配。");continue;}
       if(e.Duration<=0||c.Queue<0||c.Queue>e.Duration||e.Count is <0 or >3600||c.Rate is <1 or >400||c.Hooks.Count>128||!Policies.Contains(c.Policy))Error("区间、排队帧、回调数量或速率不合法。");
       if(t.Kind!="action"&&(c.Policy!="fixed"||e.Count!=0||c.Rate!=100||c.Next!=""||c.Fallback!=""))Error("只有主动作可以改变播放速率、循环或指定结束方式。");
       if(c.Policy=="input"&&c.Input is not ("either" or "release" or "repress"))Error("输入类型无效。");
       if(c.Allow.Any(x=>!Permissions.Contains(x))||c.Protection is not ("" or "resist" or "vulnerable"))Error("动作权限或防护类型无效。");
       if(c.Policy is "until" or "either"&&!doc.Nodes.Any(n=>n.Type=="skillVar"&&n.Key==e.UntilVar))Error("请指定有效的结束条件变量。");
       foreach(var id in new[]{c.Next,c.Fallback})if(id!=""&&!main.Any(m=>m.Id==id))Error("未找到本图的目标主动作 "+id);
       foreach(var h in c.Hooks){
         var g=doc.Groups.FirstOrDefault(g=>g.Id==h.Group);
         if(g==null||!Phases.Contains(h.Phase)){Error("回调阶段或节点组失效 "+h.Group);continue;}
         if(h.Phase=="period"&&e.Interval<=0)Error("周期回调需要正数间隔。");
         GroupInterface.Overrides(GroupInterface.Exposed(g.Nodes),h.Overrides,e.Id,issues);
       }
     }
   }
 }
 internal static Obj Emit(BlueprintDoc d,TimelineTrack track,TimelineEvent e,IrResult r){
   var c=e.Clip;var hooks=new Arr();
   foreach(var h in c.Hooks){
     var actions=SkillIr.GroupActions(d,new TimelineEvent{Id=e.Id,Group=h.Group,Overrides=h.Overrides},r);
     hooks.Add(new Obj{["group"]=h.Group,["phase"]=h.Phase,["do"]=actions});
   }
   var clip=new Obj{["lane"]=track.Kind,["policy"]=c.Policy,["rate"]=c.Rate,["queue"]=c.Queue,
     ["priority"]=c.Priority,["next"]=c.Next,["fallback"]=c.Fallback,["input"]=c.Input,["protection"]=c.Protection,
     ["allow"]=new Arr(c.Allow.Select(x=>(J)x).ToArray()),["hooks"]=hooks};
   if(c.Policy is "either" or "until")clip["test"]=new Arr(new Obj{["var"]=e.UntilVar,["atLeast"]=e.UntilValue});
   return new Obj{["clip"]=clip,["frame"]=e.Frame,["duration"]=e.Duration,["interval"]=e.Interval,["count"]=e.Count,["name"]=e.Name};
 }
}

sealed partial class BlueprintPane{
  void StatePicker(string title,IEnumerable<TimelineEvent> list,string current,Action<string> set,string blank="顺接或结束"){
    var items=list.ToList();
    var labels=items.Select(e=>$"{e.Name} · +{e.Frame} 帧").Prepend(blank).ToArray();
    var i=items.FindIndex(e=>e.Id==current)+1;
    if(i==0&&!string.IsNullOrEmpty(current))labels[0]="失效 · "+current;
    props.Children.Add(Labelled(title,Pick(labels,i,j=>s.Edit(()=>set(j==0?"":items[j-1].Id))),70));
    if(i==0&&!string.IsNullOrEmpty(current))props.Children.Add(Btn("清除失效引用",()=>s.Edit(()=>set(""))));
  }
  void StateProps(TimelineTrack track,TimelineEvent e){
    var c=e.Clip;
    var main=StateTracks.Actions(s.Doc);
    void Num(string label,int value,int lo,int hi,Action<int> set){
      var field=new NumericField(value.ToString(),lo,hi,true,v=>{if(int.TryParse(v,out int n))s.Edit(()=>set(n),false);},112);
      props.Children.Add(Labelled(label,field,70));
    }
    void Select(string label,string[] keys,string[] names,string value,Action<string> set){
      props.Children.Add(Labelled(label,Pick(names,Math.Max(0,Array.IndexOf(keys,value)),i=>s.Edit(()=>set(keys[i]))),70));
    }
    props.Children.Add(Para(StateTracks.Kinds[track.Kind]+" · "+e.Id,Dim));
    Num("优先级",c.Priority,-1000,1000,v=>c.Priority=v);
    if(track.Kind=="action"){
      Num("速率 %",c.Rate,1,400,v=>c.Rate=v);
      Num("重复次数",e.Count,0,3600,v=>e.Count=v);
      Select("结束方式",StateTracks.Policies,["定长","等条件成立","条件或时限","等待输入"],c.Policy,v=>c.Policy=v);
      if(c.Policy is "until" or "either"){
        var keys=s.Doc.Nodes.Where(n=>n.Type=="skillVar").Select(n=>n.Key).Prepend("").ToArray();
        Select("变量",keys,keys.Select(k=>k==""?"请选择":k).ToArray(),e.UntilVar,v=>e.UntilVar=v);
        Num("大于等于",e.UntilValue,0,999999,v=>e.UntilValue=v);
        if(c.Policy=="until")props.Children.Add(Para("到达末帧时等待条件变为真。安全上限 36,000 战斗帧。",Dim));
      }
      if(c.Policy=="input"){
        Select("输入",["either","release","repress"],["松手或再按","松手","再按"],c.Input,v=>c.Input=v);
        props.Children.Add(Para("动作参数可写 release=42 或 repress=60。hold=0 表示短按。interrupt=30 表示第 30 帧中断。",Dim));
      }
      StatePicker("接续动作",main,c.Next,v=>c.Next=v);
      if(c.Policy is "either" or "input")StatePicker("超时动作",main,c.Fallback,v=>c.Fallback=v);
    }
    if(track.Kind is "action" or "input"){
      Num("排队起点",c.Queue,0,e.Duration,v=>c.Queue=v);
      props.Children.Add(Para("局部帧达到起点后可提前接以下动作，会中断施放。",Dim));
      string[] labels=["冲刺","跳跃","换人","元素战技","元素爆发","普通攻击","重击","行走","低空下落","高空下落"];
      var perms=Wrap();
      foreach(var (key,label) in StateTracks.Permissions.Zip(labels))perms.Children.Add(Check(label,c.Allow.Contains(key),b=>s.Edit(()=>{if(b)c.Allow.Add(key);else c.Allow.Remove(key);})));
      props.Children.Add(perms);
    }
    if(track.Kind=="guard")Select("防护",["","resist","vulnerable"],["仅标记","抗打断","受伤打断"],c.Protection,v=>c.Protection=v);
    props.Children.Add(T("回调节点组",Blue,13,true));
    if(c.Hooks.Any(h=>h.Phase=="period"))Num("周期间隔",e.Interval,1,10800,v=>e.Interval=v);
    foreach(var hook in c.Hooks){
      var i=c.Hooks.IndexOf(hook);
      var g=s.Doc.Groups.FirstOrDefault(g=>g.Id==hook.Group);
      void Move(int d){if(i+d<0||i+d>=c.Hooks.Count)return;s.Edit(()=>{c.Hooks.RemoveAt(i);c.Hooks.Insert(i+d,hook);});}
      props.Children.Add(Wrap(T((i+1).ToString(),Dim),Btn("↑",()=>Move(-1)),Btn("↓",()=>Move(1)),Btn("移除",()=>s.Edit(()=>c.Hooks.Remove(hook)))));
      Select("阶段",StateTracks.Phases,["进入","更新","周期","输入","正常退出","中断"],hook.Phase,v=>{hook.Phase=v;if(v=="period"&&e.Interval<=0)e.Interval=12;});
      Select("节点组",s.Doc.Groups.Select(x=>x.Id).Prepend("").ToArray(),s.Doc.Groups.Select(x=>x.Name).Prepend(g==null?"请选择有效组":"请选择").ToArray(),hook.Group,v=>{hook.Group=v;hook.Overrides.Clear();});
      if(g!=null){
        props.Children.Add(Btn("编辑 · "+g.Name,()=>OpenTimelineGroup(hook.Group)));
        GroupValues(GroupInterface.Exposed(g.Nodes),hook.Overrides);
      }
    }
    props.Children.Add(Wrap(Btn("＋挂载组",()=>s.Edit(()=>c.Hooks.Add(new(){Group=s.Doc.Groups.FirstOrDefault()?.Id??""}))),
      Btn("新建回调组",()=>{
        var g=new BlueprintGroup{Id=Blueprint.NewNodeId(),Name=e.Name+" · 回调 "+(c.Hooks.Count+1)};
        g.Nodes.Add(new(){Id=Blueprint.NewNodeId(),Name="执行",Type="skillSequence",X=40,Y=50});
        s.Edit(()=>{s.Doc.Groups.Add(g);c.Hooks.Add(new(){Group=g.Id});});
        OpenTimelineGroup(g.Id);
      })));
    props.Children.Add(Wrap(Btn("复制",CopyEvent),Btn("粘贴",PasteEvent),Btn("分割",SplitSelected),Btn("删除",DeleteSelected)));
  }
}
