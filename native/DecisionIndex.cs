namespace Rotation;

partial class MainWin {
 // Shared by the editor, the hit inspector, the workbench and the MCP adapter.
 // All indices point into this sample. A trial must never read the live chart's rows.
 sealed class DecisionIndex {
  internal readonly J Data;
  internal readonly string[] Names;
  internal readonly J[] Actions,Contacts;
  internal readonly Dictionary<int,J> BySeq,ByHit,ByEvent;
  internal readonly ILookup<int,J> ByStep,ByRequest;
  internal readonly HashSet<int> Unrequested;
  internal bool Available=>Data?["why"]!=null;
  internal int End=>Data?["why"]?["end"].I()??0;
  internal DecisionIndex(J data,string[] names){
   Data=data;Names=names??[];
   var detail=data?["why"];
   Actions=(detail?["actions"] as Arr)?.ToArray()??[];
   Contacts=(detail?["contacts"] as Arr)?.ToArray()??[];
   BySeq=Actions.ToDictionary(a=>a["seq"].I());
   ByHit=Contacts.Where(c=>c["index"].I(-1)>=0).ToDictionary(c=>c["index"].I());
   ByEvent=Contacts.Where(c=>c["event"]!=null).ToDictionary(c=>c["event"].I());
   ByStep=Actions.Where(a=>a["index"].I(-1)>=0).ToLookup(a=>a["index"].I());
   ByRequest=Contacts.Where(c=>c["request"]!=null).ToLookup(c=>c["request"].I());
   Unrequested=(detail?["unrequested"] as Arr)?.Select(j=>j.I()).ToHashSet()??[];
  }
  internal static string Time(J f)=>f==null?"—":"F"+f.I();
  internal static string Limit(J a)=>string.Join("、",a["waits"].AsArray().Select(v=>v["reason"].Str()).Distinct());
  internal static string Title(J a)=>a["key"].Str() switch{
   "skill"=>"元素战技","burst"=>"元素爆发","attack"=>"普通攻击","charge"=>"重击","aim"=>"瞄准射击","dash"=>"冲刺","jump"=>"跳跃",
   "walk"=>"行走","low_plunge"=>"低空下落攻击","high_plunge"=>"高空下落攻击","swap"=>"切换角色","wait"=>"等待",var s=>s};
  internal static string Step(J a)=>a["index"].I(-1)>=0?"第 "+(a["index"].I()+1)+" 步"+(a["cycle"].I()>1?" · 第 "+a["cycle"].I()+" 轮":"")+(a["repeat"].I()>1?" · 第 "+a["repeat"].I()+" 次":""):a["id"].Str()!=""?"输入 "+a["id"].Str():"请求 #"+a["seq"].I();
  internal static bool Trouble(J a)=>a["start"]==null||a["blocked"].I()>0||a["misses"].I()>0||a["cancelled"]!=null;
  internal static int Focus(J a){
   if(a["blocked"].I()>0)return a["waits"].AsArray().First(w=>w["code"].Str() is not ("animation" or "entry" or "delay" or "swap" or "queue"))["from"].I();
   return (a["cancelled"]??a["start"]??a["requested"]).I();
  }
  internal string Owner(J row)=>McpWho(Names,row["actor"].I(-1));
  internal static int Until(J a)=>(a["ended"]??a["cancelled"]??a["start"]??a["requested"]).I();
  internal string ActionText(J a){
   if(a==null)return "无直接关联的动作请求";
   string s=Step(a)+"   "+Owner(a)+" · "+Title(a)+(a["auto"].Yes()?"（自动换人）":"")+"   "+a["label"].Str();
   s+="\n请求 "+Time(a["requested"])+"   首次可执行 "+Time(a["ready"])+"   实际起手 "+Time(a["start"]);
   if(a["start"]!=null)s+="   相差 "+(a["start"].I()-a["requested"].I())+" 帧";
   foreach(var w in a["waits"].AsArray())s+=$"\n{Time(w["from"])} – F{w["to"].I()-1}   {w["reason"].Str()}   {w["to"].I()-w["from"].I()} 帧";
   if(a["recast"]!=null)s+="\n"+Time(a["recast"])+"   再次施放，原动作脚本结束";
   if(a["cancelled"]!=null)s+="\n"+Time(a["cancelled"])+"   施放中断，已结算的命中保留";
   if(a["reason"]!=null)s+="\n"+Time(a["ended"])+"   "+a["reason"].Str();
   if(a["hits"].I()+a["misses"].I()+a["applications"].I()>0)
    s+="\n已关联   伤害 "+a["hits"].I()+" 次   单独附着判定 "+a["applications"].I()+" 次   未命中 "+a["misses"].I()+" 次";
   return s;
  }
  internal static string AuraText(J c){
   if(c["kind"].Str()=="miss")return c["reason"].Str() is {Length:>0} why?why:"没有命中敌人";
   var s=c["suppressed"].Str() switch{
    "rules"=>"受元素规则限制","custom"=>"蓝图附着冷却中","native"=>"元素附着冷却中",
    _=>c["intended"].D()<=0?"此击不施加元素":c["applied"].D()>0?"施加 "+c["element"].Str()+" "+F(c["applied"].D(),3)+" U":"未施加元素"};
   if(c["intended"].D()>0&&c["applied"].D()==0)s+="   原定 "+F(c["intended"].D(),3)+" U";
   string g=c["group"].Str().Replace("group:","");
   if(g!=""||c["tag"]!=null){
    s+="\n"+(g!=""?"共享组  "+g:"附着标签 "+c["tag"].I()+"   组 "+c["nativeGroup"].I());
    s+="   本轮第 "+c["position"].I()+" 次";
    if(c["period"].I()>0)s+="\n起算 F"+c["opened"].I()+"   "+c["period"].I()+" 帧   计时重置 "+Time(c["resets"]);
    if(c["timerOnly"].Yes())s+="   仅计时";
    else if(c["every"].I()>1)s+="   每 "+c["every"].I()+" 次";
   }
   return s;
  }
  static string Modifier(J m,string[] names){
   string owner=McpWho(names,m["owner"].I(-1));
   var text=m["port"].Str()+"   "+F(m["value"].D(),5)+"   "+m["unit"].Str()+"   "+owner;
   foreach(var (k,t) in new[]{("holder","持有者"),("source","来源"),("nativeSource","原效果"),("mount","挂载位"),("slot","效果槽"),("key","标识"),("gate","条件"),("status","状态"),("quota","次数")})
    if(m[k].Str()!="")text+="   "+t+" "+m[k].Str();
   if(m["sampleFrame"]!=null)text+="   取值 "+Time(m["sampleFrame"]);
   if(m["before"]!=null)text+="   剩余 "+m["before"].I()+" → "+m["after"].I();
   return text;
  }
  string Identity(int id)=>id switch{
    < -1=>"目标 #"+(-id-1),0 or -1=>"未指定",>4=>"场上对象 #"+(id-4),_=>McpWho(Names,id-1)};
  internal IEnumerable<(string Key,string Text)> Parts(J c){
   var a=BySeq.GetValueOrDefault(c["request"].I());
   var parent=BySeq.GetValueOrDefault(c["triggerRequest"].I());
   if(a!=null||parent==null)yield return ("动作输入",a==null&&c["trigger"]!=null?"由事件触发":a==null&&c["object"]!=null?"由场上对象触发":ActionText(a));
   if(parent!=null&&parent!=a)yield return ("触发动作",ActionText(parent));
   if(c["trigger"]!=null){
    string text="F"+c["triggerFrame"].I()+"   "+(c["trigger"].Str()=="core.animation"?"动作开始":TraceRow.Label(c["trigger"].Str()))+"   事件 #"+c["triggerId"].I();
    if(c["triggerContact"]!=null)text+="   来自接触 #"+c["triggerContact"].I();
    yield return ("触发事件",text+"\n行为来源  "+Identity(c["triggerSource"].I())+"   实际目标  "+Identity(c["triggerTarget"].I()));
   }
   var route="F"+c["frame"].I()+"   "+Owner(c)+" · "+c["label"].Str();
   if(c["object"]!=null)route+="\n"+c["objectName"].Str()+" #"+c["object"].I()+"   创建于 F"+c["objectBorn"].I();
   if(c["cast"]!=null)route+="   施放 #"+c["cast"].I();
   if(c["contact"]!=null)route+="   接触 #"+c["contact"].I();
   if(c["parent"]!=null)route+="   来自接触 #"+c["parent"].I();
   if(c["launched"]!=null)route+="\n来源帧 "+Time(c["launched"])+"   属性快照 "+Time(c["snapshot"]);
   if(c["node"]!=null)route+="\n"+McpWho(Names,c["publisher"].I()-1)+"   "+ActorLibrary.SlotName(c["slot"].Str())+"   节点 "+c["node"].Str();
   if(c["target"].I(-1)>0)route+="\n目标 #"+c["target"].I()+"   "+c["phase"].Str();
   if(c["kind"].Str()=="object"){
    yield return ("场上对象",route+"\n实例 #"+c["instance"].I()+"   创建于 "+Time(c["born"])+"   "+c["state"].Str());
    yield break;
   }
   yield return ("触发与命中对象",route);
   if(c["kind"].Str()=="miss"){yield return ("判定",AuraText(c));yield break;}
   yield return ("元素附着与冷却",AuraText(c));
   var reaction=c["reaction"].Str();
   yield return ("元素反应",reaction!=""&&reaction!="—"?reaction:c["reacted"].Yes()?"已触发，详见同帧战斗日志":"未记录反应");
   if(c["modifiers"] is Arr list&&list.Count>0)
    yield return ("修正来源",string.Join("\n",list.Select(v=>Modifier(v,Names))));
   if(c["kind"].Str()=="damage"){
    var v=Time(c["settled"])+"   "+c["element"].Str()+"伤害   "+F(c["damage"].D(),2)+(c["crit"].Yes()?"   暴击":"");
    if(c["absorbed"].D()>0)v+="   护盾吸收 "+F(c["absorbed"].D(),2);
    else if(c["immune"].Yes()||c["shielded"].Yes())v+="   "+c["state"].Str();
    yield return ("最终结算",v);
   }else yield return ("最终结算","只判定元素附着，没有伤害结算");
  }
  internal string Explain(J c)=>string.Join("\n\n",Parts(c).Select(x=>x.Key+"\n"+x.Text));
  internal Obj Read(Obj args){
   string section=McpText(args,"section"),q=McpText(args,"query");
   int from=McpReadInt(args,"fromFrame",0),to=McpReadInt(args,"toFrame",MaxPlanFrames),actor=McpReadInt(args,"slot",-1),target=McpReadInt(args,"target",-1),
     hit=McpReadInt(args,"hitIndex",-1),step=McpReadInt(args,"stepIndex",-1);
   WorkRequire(from>=0&&from<=to,"帧区间无效");
   WorkRequire(target==-1||target>=1,"敌人编号从 1 开始");
   int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",30,1,100);
   bool Contains(string text)=>q==""||text.Contains(q,StringComparison.OrdinalIgnoreCase);
   bool Fit(J c)=> (actor<0||actor==c["actor"].I())&&(target<0||c["target"].I()==target)
    &&(hit<0||c["index"].I()==hit)&&c["frame"].I()>=from&&c["frame"].I()<=to
    &&(step<0||BySeq.GetValueOrDefault(c["request"].I())?["index"].I()==step)
    &&(q==""||Contains(Explain(c)+" "+c["state"].Str()));
   var contacts=Contacts.Where(Fit).ToList();
   var seqs=contacts.Select(v=>v["request"].I()).ToHashSet();
   var actions=Actions.Where(a=>(actor<0||actor==a["actor"].I())&&(step<0||step==a["index"].I())
    &&(target<0&&hit<0||seqs.Contains(a["seq"].I()))&&(seqs.Contains(a["seq"].I())||Until(a)>=from&&a["requested"].I()<=to&&(q==""||Contains(ActionText(a))))).ToList();
   var outcome=McpObj(("section",section),("available",Available));
   if(!Available){outcome["note"]="此样本没有记录动作判定，请重新模拟。";return outcome;}
   if(section=="explanations"){
    outcome["actions"]=actions.Count;outcome["contacts"]=contacts.Count;
    outcome["blockedFrames"]=actions.Sum(a=>a["waits"].AsArray().Where(w=>w["code"].Str() is not ("animation" or "entry" or "delay" or "swap" or "queue")).Sum(w=>Math.Max(0,Math.Min(Math.Min(to,MaxPlanFrames)+1,w["to"].I())-Math.Max(from,w["from"].I()))));
    outcome["notExecuted"]=actions.Count(a=>a["start"]==null);
    outcome["misses"]=contacts.Count(c=>c["kind"].Str()=="miss");
    outcome["suppressed"]=contacts.Count(c=>c["suppressed"]!=null);
    outcome["unrequested"]=step<0&&actor<0&&target<0&&hit<0&&to>=End&&q==""?Unrequested.Count:0;
    var item=actions.FirstOrDefault(Trouble);
    var issue=contacts.FirstOrDefault(c=>c["kind"].Str()=="miss"||c["suppressed"]!=null||c["immune"].Yes()||c["shielded"].Yes());
    if(item!=null)outcome["firstAction"]=ActionText(item);
    if(issue!=null)outcome["firstContact"]=Explain(issue);
   }else{
    var selected=section=="waits"?actions.Where(a=>Trouble(a)||a["waits"].AsArray().Count!=0).ToList():section=="actions"?actions:contacts;
    var rows=new Arr();int length=0;
    foreach(var v in selected.Skip(offset).Take(limit)){
     var row=v.Copy();
     row["actorName"]=Owner(v);
     row["explanation"]=section=="contacts"?Explain(v):ActionText(v);
     if(section=="contacts"&&BySeq.TryGetValue(v["request"].I(),out var input))row["input"]=input.Copy();
     length+=row.ToJsonString().Length;
     if(length>60000&&rows.Count>0)break;
     rows.Add(row);
    }
    outcome["items"]=rows;outcome["total"]=selected.Count;outcome["nextOffset"]=McpNextOffset(offset,rows.Count,selected.Count);
   }
   return outcome;
  }
 }
}
