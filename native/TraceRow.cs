namespace Rotation;

// A single observed operation. Numbers remain nullable so a real zero can
// never be confused with an unobserved input or a discarded record.
sealed record TraceHealing(double Base,double Given,double Received,double Raw,double BeforeDebt,double AfterDebt,double Accepted,double Actual,double Overflow);
sealed record TraceUse(int Hit,int Target,int Frame,bool Pending) {
 internal string Label=>$"F{Frame} · 第 {Hit} 击 · 目标 {Target}"+(Pending?" 已预留":" 已扣除");
}

sealed partial class TraceRow {
 public int BindingId{get;set;}
 public int Generation{get;set;}
 public int Priority{get;set;}
 public int? SampleFrame{get;set;}
 public int? SourceFrame{get;set;}
 public string Holder{get;set;}="";
 public string Scope{get;set;}="";
 public string Definition{get;set;}="";
 public string Sample{get;set;}="";
 public TraceHealing Healing{get;set;}
 public TraceUse BlockedBy{get;set;}
 public int Seq{get;set;}
 public int Frame{get;set;}
 public int Event{get;set;}
 public int Parent{get;set;}
 public int Cause{get;set;}
 public int Actor{get;set;}
 public int? Owner{get;set;}
 public int? Recipient{get;set;}
 public int[] Grants{get;set;}=[];
 public int? Target{get;set;}
 public int? Local{get;set;}
 public int Instance{get;set;}
 public int Signal{get;set;}
 public int Ticket{get;set;}
 public int Strike{get;set;}
 public int Contact{get;set;}
 public int ParentHit{get;set;}
 public int Hit{get;set;}
 public int HitIndex{get;set;}=-1;
 public int? HitFrame{get;set;}
 public int Log{get;set;}=-1;
 public string Kind{get;set;}="";
 public string State{get;set;}="";
 public string Asset{get;set;}="";
 public string Path{get;set;}="";
 public string Key{get;set;}="";
 public string Node{get;set;}="";
 public string Group{get;set;}="";
 public string Port{get;set;}="";
 public string Track{get;set;}="";
 public string Block{get;set;}="";
 public string Slot{get;set;}="";
 public string Cast{get;set;}="";
 public string Mount{get;set;}="";
 public string Provider{get;set;}="";
 public string Quota{get;set;}="";
 public string Probe{get;set;}="";
 public string Unit{get;set;}="";
 public string Note{get;set;}="";
 public string[] Inputs{get;set;}=[];
 public double? Before{get;set;}
 public double? After{get;set;}
 public double? Value{get;set;}
 public double? Native{get;set;}
 public double? Baseline{get;set;}
 internal TraceRun Run;
 internal TraceSource Source=>Run.Sources.Assets.GetValueOrDefault(Asset);
 internal CodeLocation Location;
 internal string NodeId=>Location?.Node??Node;
 internal string GroupId=>Location?.Group??Group;
 internal string Socket=>Location?.Port??Port;
 internal string EventBlock=>Location?.Event??Block;
 internal string Call=>Location?.Call??"";
 internal string AssetId=>Source?.Id??Asset;
 internal string AssetSlot=>Source?.Slot??"";
 internal bool BuiltIn=>Asset.StartsWith("native/");
 internal bool ObjectRecord=>Kind=="object"||Mount.StartsWith("object/",StringComparison.Ordinal)||Kind=="value"&&Key.StartsWith("object.",StringComparison.Ordinal);
 internal bool Mutation=>Kind is "hitIgnore" or "hitTaken" or "hitRate" or "hitFlat" or "hitStat" or "healing" or "selfAura" or "selfReact" or "selfSwirl"||Kind=="modifier"&&State is not ("sample" or "filtered")||Kind=="vitality"||Kind=="swap"&&State=="completed"||Kind=="enemyPhase"||Kind=="object"&&State is not ("blocked" or "pulse" or "enter" or "join" or "leave" or "memberPulse" or "stay" or "factor")||Kind is "write" or "gain" or "consume" or "reset" or "set" or "window" or "expire" or "store" or "grant" or "stack" or "reserve" or "settle" or "resource";
 internal bool Resource=>Asset is "native/lunar" or "native/nefer" or "native/columbina"||Kind is "resource" or "decision"||Key.Contains("露")||Key.Contains("幻戏");
 internal bool CombatRule=>Kind=="modifier"||Asset=="rule"||Kind is "offer" or "settle" or "reserve" or "selected" or "dealt" or "skip";
 internal double? Reference=>Native??Baseline;
 internal bool Diverges=>Value is double v&&Reference is double c&&Math.Abs(v-c)>Math.Max(1e-6,Math.Abs(c)*1e-9);
 internal bool IsDifference=>Kind=="difference"||Diverges&&Asset=="rule";
 public string Time=>"F"+Frame;
 public string Who=>Run.Who(Actor);
 public string Operation=>Kind switch{
   "hitTaken"=>"修改本次受伤","hitIgnore"=>"追加本击无视防御","hitRate"=>"追加本击倍率","hitFlat"=>"追加本击基础伤害","hitStat"=>"追加本击快照属性","selfSwirl"=>"触发自身扩散","selfReact"=>"触发自身反应","selfAura"=>"角色元素附着","healing"=>"治疗结算","healRequest"=>"治疗请求",
   "modifier"=>State switch{"bind"=>"绑定修正","sample"=>"采样修正","filtered"=>"修正未入选","write"=>"写入修正","expire"=>"修正到期",_=>"撤销修正"},
   "attack"=>Key,"attackInput"=>"攻击设置",
   "rescue"=>State switch{"pending"=>"等待救援","healed"=>"治疗解除","shielded"=>"护盾解除",_=>"救援失败"},
   "loss"=>Key=="survive"?"致命保护":"减免损失","repeat"=>"重复执行","vitality"=>"召唤物生命值",
   "enemyPhase"=>"敌人阶段","enemyRequest"=>"敌人攻击与爆发代价",
   "swap"=>State switch{"accepted"=>"换人受理","rejected"=>"换人拒绝","completed"=>"换人到场","canceled"=>"换人取消",_=>"换人请求"},
   "object"=>State switch{"entryGate"=>"限制上场","claim"=>"占用境界","enter"=>"进入境界","blocked"=>"拒绝施放","spawn"=>"创建召唤物",
      "depleted"=>"生命值耗尽","command"=>"执行召唤指令","finishing"=>"退场前","renew"=>"刷新存续","expired"=>"自然到期","dismissed"=>"主动销毁","replaced"=>"替换旧实例","pulse"=>"周期触发",
      "cycle"=>"启动周期","completed"=>"达到次数上限","actionEnd"=>"随动作停止",
      "field"=>"展开领域","join"=>"成员进入","leave"=>"成员离开","stay"=>"成员持续","memberPulse"=>"成员周期",
      "grant"=>"授予效果","revoke"=>"撤销效果","restore"=>"补发效果","purge"=>"驱散效果","update"=>"更新效果",
      "lost"=>"失去依附对象","factor"=>"领域易伤","retime"=>"重排下次触发",_=>"对象"},
   "action"=>"动作","reaction"=>"元素反应","refresh"=>"刷新","drop"=>"移除","resume"=>"任务触发","log"=>"战斗日志","dealt"=>"实际伤害","hit"=>"命中","decision"=>"判定",
   "write"=>"写入","set"=>"设置","gain"=>"获得","consume"=>"消耗","window"=>"生成窗口",
   "expire"=>"到期","reset"=>"重置","progress"=>"进度","resource"=>"资源","rule"=>"入口",
   "exec"=>"执行","timeline"=>"事件块","schedule"=>"定时","publish"=>"广播","receive"=>"接收",
   "filter"=>"筛选","skip"=>"跳过","field"=>"事件字段","random"=>"随机","branch"=>"分支",
   "value"=>"求值","store"=>"存储写入","access"=>"公开端口","stack"=>"叠层","grant"=>"创建 Buff",
   "capture"=>"捕获","effect"=>"Buff 生效","input"=>"输入","formula"=>"公式","port"=>"公式端口",
   "result"=>"直伤结果","difference"=>"公式差异","offer"=>"候选修正","selected"=>"采用修正",
   "reserve"=>"预留","settle"=>"结算","remove"=>"移除","trigger"=>"触发",_=>Kind};
 internal static string Label(string value)=>value switch {
   "bindMod"=>"绑定修正","alterMod"=>"更改修正","readMod"=>"读取修正","bind"=>"绑定","filtered"=>"未满足条件","castEnd"=>"施放结束","attackEnd"=>"攻击结束","settled"=>"本次结算完成","revoke"=>"主动撤销","replace"=>"替换","dealt"=>"造成伤害扣次","noDamage"=>"零伤释放","targetGone"=>"目标失效","unselected"=>"未入选释放","aborted"=>"中止释放",
   "claim"=>"占用","blocked"=>"拒绝","spawn"=>"创建召唤物","renew"=>"刷新存续时间","expired"=>"自然到期","dismiss"=>"销毁对象","dismissed"=>"主动销毁","replaced"=>"替换","pulse"=>"周期触发",
   "press"=>"点按","hold"=>"长按","skill"=>"元素战技","burst"=>"元素爆发","attack"=>"普通攻击","charge"=>"重击","dash"=>"冲刺","jump"=>"跳跃","swap"=>"切换角色",
   "phantasm_windup"=>"幻戏起手","basic_windup"=>"重击起手","charges"=>"剩余次数","held_windup"=>"按住等待","check"=>"检查","pay"=>"支付","basic"=>"普通重击","phantasm"=>"幻戏","slither"=>"影舞","on"=>"开启","off"=>"关闭","cancel"=>"取消",
   "enter"=>"进入","exit"=>"退出","trigger"=>"触发","period"=>"周期","begin"=>"开始","start"=>"开始","end"=>"结束","global"=>"全局","shared"=>"共享",
   "true"=>"是","false"=>"否","hit"=>"命中","empty"=>"次数耗尽","reserved"=>"已预留","exempt"=>"豁免","local"=>"局部启用","compare"=>"只读对照","native"=>"原生",
   "core.begin"=>"战斗开始","core.beforeReaction"=>"特殊反应结算前","core.beforeHit"=>"命中结算前","core.hit"=>"命中敌人","core.damage"=>"造成伤害","atk%"=>"攻击力百分比","em"=>"元素精通","casting"=>"施放中","shots"=>"已命中段数",
   "decode"=>"解算功率","extra"=>"附加值","bonus"=>"增伤","talent"=>"天赋倍率","damage"=>"伤害","const"=>"常量","add"=>"加法","sub"=>"减法","mul"=>"乘法","div"=>"除法",

   "atk"=>"攻击力","nonExtraAtk"=>"非额外攻击力","fagio"=>"法洁欧状态","action"=>"动作","init"=>"初始化","base"=>"基础值",
   "and"=>"与","or"=>"或","eq"=>"等于","ge"=>"大于等于","gt"=>"大于","lt"=>"小于",
   "le"=>"小于等于","abs"=>"绝对值","floor"=>"向下取整","divide"=>"除法","field"=>"对象属性","event"=>"事件数据",
   "stat"=>"属性","set"=>"设置","change"=>"变更","read"=>"读取","write"=>"写入","list"=>"查表",
   "item"=>"集合取项","self"=>"自身","active"=>"当前场上角色","team"=>"全队","enemies"=>"场上敌人","undefeated"=>"未被击败的敌人","contains"=>"包含",
   "count"=>"计数","filter"=>"过滤","input"=>"输入","heldSkill"=>"长按元素战技","source"=>"行为来源","owner"=>"拥有者",
   "target"=>"实际目标","flag"=>"状态标记","particle"=>"元素微粒","choose"=>"选择","select"=>"选择","submit"=>"提交",
   "schedule"=>"设置定时任务","behavior"=>"进入行为流程","changeBuff"=>"更新 Buff","eachMember"=>"逐个领域成员","param"=>"动作参数",
   "survive"=>"致命保护","mitigate"=>"减免本次损失","poise"=>"抵抗控制","repeat"=>"重复执行","vitality"=>"召唤物生命值","shield"=>"生成护盾","requestSwap"=>"请求换人","launch"=>"发射攻击","createBuff"=>"创建 Buff","store"=>"存储","listen"=>"监听","publish"=>"发布","cancelTask"=>"取消任务",
   "strikeWrite"=>"写入命中计数","snapshot"=>"快照","kept"=>"保留","rejected"=>"排除","preview"=>"预览","missing"=>"未找到","insufficient"=>"不足",
   "waiting"=>"等待","consume"=>"消耗","update"=>"更新","retry"=>"重试","unavailable"=>"条件不足","preSkill"=>"元素战技前",
   "preBurst"=>"元素爆发前","elapsed"=>"已持续帧","reaction"=>"元素反应","react"=>"反应","sample"=>"采样","difference"=>"资源变化量",
   "branch"=>"条件分支","wait"=>"等待","grant"=>"授予","maxBeams"=>"最大射线数","tag"=>"攻击标签","key"=>"标识",
   "skillType"=>"攻击类型","element"=>"元素","skillTalent"=>"元素战技天赋等级","isElement"=>"元素相同","damageSource"=>"伤害来源",
   _ when value.StartsWith("stored.")=>"存储值 · "+value[7..],_ when value.StartsWith("live.")=>"实时值 · "+value[5..],_=>value};
 static readonly Dictionary<string,string> Commands=ActorOps.Commands.ToDictionary(x=>x.Value,x=>ActorOps.Titles.GetValueOrDefault(x.Key,x.Value));
 static readonly Dictionary<string,string> ReadFields=StrikeNodes.Titles.Keys.Where(StrikeNodes.Reader)
   .SelectMany(k=>StrikeNodes.Ports(new(){Type=k}).Out).GroupBy(p=>p.Id).ToDictionary(g=>g.Key,g=>g.First().Label);
 public string Desc {
   get{
     if(Kind=="modifier")return $"#{BindingId} · {PortTitle} · {ReceiverTitle}";
     if(Kind is "healing" or "healRequest")return Key+" · "+Who+" → "+ReceiverTitle;
     if(Kind=="swap")return $"请求 #{Instance} · {Run.Who(Owner??-1)} → {(Recipient is >=0?Run.Who(Recipient.Value):"未指定")} · {Key}";
     if(Kind=="attack")return (Strike>0?"攻击 #"+Strike:"请求被拒绝")+(Contact>0?" · 命中 #"+Contact:"")+(Target is int t?" · 目标 "+t:"");
     if(Kind=="value"&&Key.StartsWith("attack."))return ReadFields.GetValueOrDefault(Key[7..],Key[7..] switch{"cursor"=>"轮换游标","byTarget"=>"逐目标计数","byCast"=>"本次施放计数",_=>Key[7..]});
     if(Kind=="selfSwirl")return "风"+(Recipient is int fieldMember?" · "+Run.Who(fieldMember):"");
     if(Kind is "selfAura" or "selfReact")return ActorOps.AuraName(Key)+(Recipient is int index?" · "+Run.Who(index):"");
     if(Kind=="value"&&Key.StartsWith("selfAura."))return "场上角色 · "+ActorOps.AuraName(Key[9..])+"附着量 U";
     if(Kind=="value"&&Key.StartsWith("object.",StringComparison.Ordinal))return ObjectNodes.Fields.GetValueOrDefault(Key[7..],Key[7..]);
     if(Kind=="object"){
       var who=Target!=null?" · 目标 "+Target:Recipient!=null?" · "+Run.Who(Recipient.Value):"";
       return (State=="factor"&&Inputs.Length>1?Provider+" · "+Inputs.Length+" 个来源":Key)+who;
     }
     if(Kind=="log"&&Run.LogAt(Log) is {} item)return item.Desc;
     if(Asset=="rule")return Run.RuleTitle(GroupId,NodeId,Port,Key);
     if(Provider!=""&&Kind is "reserve" or "settle" or "offer" or "selected" or "effect" or "skip")return Provider;
     if(Kind=="timeline"&&Key=="")return Run.BlockName(this);
     if(Kind=="value"&&(StateTracks.Clocks.TryGetValue(Key,out var read)||ActorOps.Queries.TryGetValue(Key,out read)))return read;
     if(Kind=="exec"&&Key is "objects" or "move" or "purge" or "retime" or "grant")
       return Key switch{"objects"=>"遍历所属对象","move"=>"设置对象位置","purge"=>"驱散领域效果","retime"=>"重排下次触发",_=>"授予领域效果"};
     if(Kind=="exec"&&Key is "spawn" or "changeBuff" or "dismiss"&&
        Source?.Graph(Location)?.Nodes.FirstOrDefault(n=>n.Id==NodeId) is {} step)return Blueprint.Title(step.Type);
     if(Kind=="exec"&&Commands.TryGetValue(Key,out var operation))return operation;
     if(Kind=="rule"&&ActorOps.Events.TryGetValue(Key,out var trigger))return trigger;
     string desc=Label(Key);
     if(Unit=="tenth"&&desc.EndsWith("×10",StringComparison.Ordinal))desc=desc[..^3];
     if(desc==""&&NodeId!="")desc=NodeId;
     return desc==""?Operation:desc;
   }
 }
 internal static string Num(double? v,string format="0.######")=>v?.ToString(format,CultureInfo.InvariantCulture)??"—";
 internal string Display(double? v)=>v==null?"—":Unit switch{
   "tenth"=>Num(v/10),"frame"=>"F"+Num(v),"/146"=>Num(v)+"/146","percent"=>Num(v*100)+"%","factor"=>"×"+Num(v),"bool" or "boolean"=>v==0?"否":"是",
   "units"=>Num(v)+" U","count"=>Num(v)+" 次","frames"=>Num(v)+" 帧","attribute" when State!=""&&State!="missing"=>Label(State)+" ("+Num(v)+")",_=>Num(v)};
 // Some operations carry two quantities. The operand is an amount or
 // reset frame, while the state being changed is a count of uses.
 internal bool ResetAt=>Kind=="write"&&Key=="山月草露可生成"&&Unit=="frame";
 internal string DisplayState(double? value)=>value==null?"—":
   Kind=="object"&&State=="factor"?Num(value):ResetAt?Num(value)+" 枚":Kind is "reserve" or "settle"?Num(value)+" 次":Display(value);
 internal string ValueTitle=>ResetAt?"下次重置":Kind switch{
   "object" when State=="factor"=>"领域倍率","object" when State=="blocked"&&Owner!=null=>"占用剩余","object" when State=="pulse"=>"已触发",
   "attack"=>State switch{"launch"=>"预计命中帧","ready"=>"快照攻击力","contact"=>"实际伤害","applied"=>"附着成功","complete"=>"本次总伤害","rejected"=>"拒绝码",_=>"记录值"},
   "hitTaken"=>"受伤变化比例","hitIgnore"=>"无视防御增量","hitRate"=>"倍率增量","hitFlat"=>"附加伤害","hitStat"=>"属性增量","selfAura" or "selfSwirl" or "selfReact"=>"输入元素量","hit"=>"伤害发起帧","write" or "consume" or "gain"=>"变化量",
   "reserve" or "settle"=>"修正数值","dealt"=>"实际伤害",_ when Node=="dew.pick"=>"需要消耗",_=>"记录值"};
 public string Result {
   get{
     if(Kind is "selfSwirl" or "selfReact")return Note;
     if(Kind=="selfAura")return Display(Before)+" → "+Display(After)+" · "+Note;
     if(Healing is {} heal)return $"恢复 {Num(heal.Actual)} · 溢出 {Num(heal.Overflow)}";
     if(Kind=="modifier")return State switch{
        "sample" or "bind" or "write"=>Display(Value)+(SampleFrame is int f?" · F"+f:""),
        "filtered"=>Note,_=>Label(State)};
     if(Kind=="attack")return State switch{
       "applied"=>Note,"launch"=>"预计命中 "+Display(Value),"ready"=>"攻击力 "+Display(Value),"rejected"=>"拒绝码 "+Display(Value),
       "submitted" or "then" or "missed"=>Note,_=>Display(Value)};
     if(Kind=="attackInput"&&Value==null)return Note;
     if(Kind=="value"&&State=="unavailable"&&Value==null)return "不可读取";
     if(Kind=="object"&&State=="blocked")return Owner.HasValue?Run.Who(Owner.Value)+" · "+Display(Value):"资源不足";
     if(Kind=="object"&&State=="factor")return Num(Before,"0.##")+" × "+Num(Value)+" → "+Num(After,"0.##");
     if(Kind=="object"&&State=="leave")return Value>0?"宽限 "+Display(Value):"立即离开";
     if(Kind=="object"&&State is "join" or "memberPulse" or "stay")return "实例 #"+Instance;
     if(Kind=="object"&&State is "grant" or "restore" or "revoke" or "purge" or "update"){
       string Format(double? v)=>Unit is "taken" or "defense" or "resist"?Num(v*100)+"%":Num(v);
       return Provider+" · "+Format(Before)+" → "+Format(After);
     }
     if(Kind=="object"&&State=="pulse")return "第 "+Display(Value);
     if(Kind=="object"&&State is "completed" or "actionEnd")return "已触发 "+Display(Value);
     if(Kind=="object"&&State=="cycle"&&After==0)return "按次数或依附关系结束";
     if(Kind=="object"&&State=="expired")return "已结束";
     if(Node=="dew.pick")return "合计 "+Num(Before)+" 枚，需 "+Num(Value)+" 枚";
     string text=Before!=null&&After!=null?DisplayState(Before)+" → "+DisplayState(After):
       (After??Before)!=null?DisplayState(After??Before):Display(Value);
     if(State!=""&&(text=="—"||Kind is "decision" or "branch" or "reserve" or "resource" or "timeline" or "settle"))
       text=Label(State)+(text=="—"?"":"  "+text);
     return text;
   }
 }
 public string Detail=>string.Join("  ",new[]{Time,"#"+Seq,Who,Operation,Desc,Result,Note==Result?"":Note,BindingId>0?BindingTitle:"",BlockedBy?.Label??""}.Where(x=>x!=""));
 public string Mark=>Run.Marks.GetValueOrDefault(Seq)??(IsDifference?"Δ":"");
 public string Left=>Display(Reference);
 public string Right=>Display(Value);
 public string Delta=>Value==null||Reference==null?"—":Num(Value-Reference,"+0.######;-0.######;0");
 internal bool HasPort(string port)=>string.IsNullOrEmpty(port)||port==Socket||port==Port||Asset=="rule"&&port=="value";
 internal bool Contains(string q)=>q.Length==0||string.Join(" ",Detail,Asset,NodeId,Key,Port,Probe,GroupId,Socket,Mount,Slot,Cast,Path,State,Provider,Source?.Name,Holder,Sample,Definition,Scope,BindingId>0?"#"+BindingId:"").Contains(q,StringComparison.OrdinalIgnoreCase);
 internal bool SameStep(TraceRow b)=>BindingId==b.BindingId&&Generation==b.Generation&&Holder==b.Holder&&Definition==b.Definition&&Scope==b.Scope&&Priority==b.Priority&&Sample==b.Sample&&SampleFrame==b.SampleFrame&&SourceFrame==b.SourceFrame&&Healing==b.Healing&&BlockedBy==b.BlockedBy&&Frame==b.Frame&&Event==b.Event&&Parent==b.Parent&&Cause==b.Cause&&Local==b.Local&&Actor==b.Actor&&Target==b.Target&&Owner==b.Owner&&Kind==b.Kind&&Key==b.Key&&
   AssetId==b.AssetId&&AssetSlot==b.AssetSlot&&Track==b.Track&&Path==b.Path&&Node==b.Node&&Group==b.Group&&Port==b.Port&&State==b.State&&Block==b.Block&&Cast==b.Cast&&Unit==b.Unit&&
   Mount==b.Mount&&Slot==b.Slot&&Instance==b.Instance&&Before==b.Before&&After==b.After&&Value==b.Value&&Native==b.Native&&Baseline==b.Baseline&&
   Note==b.Note&&HitFrame==b.HitFrame&&HitIndex==b.HitIndex&&(Log==b.Log&&(Log<0||Run.LogAt(Log)==b.Run.LogAt(b.Log)))&&
   Recipient==b.Recipient&&Grants.SequenceEqual(b.Grants)&&Signal==b.Signal&&Ticket==b.Ticket&&Strike==b.Strike&&Contact==b.Contact&&ParentHit==b.ParentHit&&Hit==b.Hit&&Provider==b.Provider&&Quota==b.Quota&&Probe==b.Probe&&Inputs.SequenceEqual(b.Inputs);
}
