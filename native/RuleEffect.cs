namespace Rotation;

// Field names are stable port bindings. A display-name change in the rule
// library never silently selects another port with the same title.
sealed class RuleOffer {
 public string Port {get;set;}="zone";
 public string Unit {get;set;}="percent";
 public int Priority {get;set;}
 public string Quota {get;set;}="uses";
 public string Policy {get;set;}="hit";
 public int Limit {get;set;}
 public string Native {get;set;}="";
 internal static readonly Dictionary<string,string> Conditions=new(){
   ["hit"]="有效命中",["selected"]="修正入选",["dealt"]="入选并造成正伤害"};
 internal static readonly Dictionary<string,string> Builtins=new(){
   [""]="额外提供",["shenhe.quill"]="替代申鹤 · 冰翎",["yunjin.banner"]="替代云堇 · 飞云旗阵"};
 internal Obj Pack(){
   var o=new Obj{["port"]=Port,["unit"]=Unit,["priority"]=Priority};
   if(Limit>0){o["quota"]=Quota;o["limit"]=Limit;o["policy"]=Policy;}
   if(!string.IsNullOrEmpty(Native))o["native"]=Native;
   return o;
 }
 internal static void Validate(BlueprintNode n,Action<string> fail){
  if(n.Offer is not {} p||!Regex.IsMatch(p.Port??"","^[A-Za-z_][a-zA-Z_0-9.-]{0,95}$")||
     !FormulaNames.Units.ContainsKey(p.Unit??"")||p.Priority is < -10000 or >10000)
    {fail("提供修正需要有效的公开端口、单位和优先级。");return;}
  if(p.Limit is <0 or >1000000||p.Limit>0&&(!SharedNodes.Identifier(p.Quota)||!Conditions.ContainsKey(p.Policy??"")))
    fail("按次效果须填写有效的扣次组编号与扣次条件。");
  if(!Builtins.ContainsKey(p.Native??"")||!string.IsNullOrEmpty(p.Native)&&(p.Limit==0||p.Policy!="hit"||p.Port!="extra"||p.Unit!="amount"))
    fail("替代原生来源需选择基础伤害附加值，按有效命中扣次。");
 }
 internal static void CheckSlots(J spawn,Dictionary<string,J> slots,IrResult result){
    var shared=new Dictionary<string,J>();
    var owned=new Dictionary<string,string>();
    foreach(var (slot,entry) in slots){
       if(entry["source"]?["provide"] is not J p||p["limit"].I()<=0)continue;
       var id=spawn["key"].Str();string pool=p["quota"].Str();
       if(p["native"] is J replacement&&!owned.TryAdd(replacement.Str(),slot))
          result.Issues.Add(new("closure.duplicate",IssueLevel.Error,"同一原生来源不能由多个槽替代，请检查效果 "+owned[replacement.Str()]+" 与 "+slot+"。",id,slot));
       if(!shared.TryAdd(pool,p)){
          var other=shared[pool];
          if(p["native"]!=null||other["native"]!=null||p["limit"].I()!=other["limit"].I()||
             p["policy"].Str()!=other["policy"].Str()||!J.DeepEquals(p["free"],other["free"]))
            result.Issues.Add(new("closure.pool",IssueLevel.Error,"扣次组 "+pool+" 的次数、扣次条件和免扣条件须一致。原生来源须独立计次。",id,slot));
       }
    }
 }
 internal static BlueprintDoc Demo(string port="zone",double value=20){
   var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="modifier",Name=port=="extra"?"直伤 · 附加值":"直伤 · 独立乘区"};
   var unit=port=="extra"?"amount":"percent";
   d.Nodes.AddRange([
      new(){Id="begin",Type="listen",Name="战斗开始",Signal=SharedNodes.Native["core.begin"].Copy(),X=60,Y=10},
      new(){Id="value",Type="input",Name="每次提供",Unit=unit=="percent"?unit:"number",Value=value,X=60,Y=370},
      new(){Id="port",Type="ruleEffect",Name=d.Name,Offer=new(){Unit=unit,Port=port},X=400,Y=330},
      new(){Id="grant",Type="createBuff",Name="常驻",Key="修正",Max=1,Duration=0,Formula=BuffClosure.New(),X=760,Y=12}]);
   void L(string a,string b,string c,string e)=>BuffClosure.Link(d,a,b,c,e);
   L("begin","then","grant","in");L("value","value","port","value");L("port","effect","grant","first");
   return d;
 }
}

sealed partial class BlueprintPane {
 void OfferProps(BlueprintNode n,bool typed=false){
   var a=n.Offer??=new();
   if(!typed){
   props.Children.Add(Para("接到「创建 Buff」。只在方案绑定战斗规则时向公开端口提供数值。实时输入在命中时读取。",Green));
   var choices=w.RulePorts().Where(ModSignature.IsDirect).ToArray();
   if(choices.Length>0){
     props.Children.Add(Labelled("已知端口",Pick(choices.Select(j=>j["name"].Str()+"  ·  "+j["id"].Str()).Prepend("手动指定"),
       1+Array.FindIndex(choices,j=>j["id"].Str()==a.Port&&j["unit"].Str()==a.Unit),i=>{
         if(i>0)s.Edit(()=>{a.Port=choices[i-1]["id"].Str();a.Unit=choices[i-1]["unit"].Str();});
       }),77));
   }
   var id=Box(a.Port);
   id.LostKeyboardFocus+=(_,_)=>{if(a.Port!=id.Text.Trim())s.Edit(()=>a.Port=id.Text.Trim());};
   props.Children.Add(Labelled("端口编号",id,77));
   var units=FormulaNames.Units;
   props.Children.Add(Labelled("输入单位",Pick(units.Values,Array.IndexOf(units.Keys.ToArray(),a.Unit),i=>s.Edit(()=>a.Unit=units.Keys.ElementAt(i))),77));
   }
   props.Children.Add(Labelled("优先级",new NumericField(a.Priority.ToString(),-10000,10000,true,v=>{if(int.TryParse(v,out var k))s.Edit(()=>a.Priority=k,false);},95),77));
   props.Children.Add(T("按次触发",Blue,13,true));
   var native=RuleOffer.Builtins;
   props.Children.Add(Labelled("来源",KeyPick(native.Select(v=>(v.Key,v.Value)),a.Native,k=>s.Edit(()=>{
      a.Native=k;
      if(k!=""){a.Unit="amount";a.Port="extra";a.Policy="hit";if(a.Limit==0)a.Limit=k=="shenhe.quill"?5:30;}
   })),77));
   if(!string.IsNullOrEmpty(a.Native))
     props.Children.Add(Para("局部启用时由本图独占对应角色的附加值。原生与只读模式使用内建效果。请将本组挂在来源角色。",Gold));
   props.Children.Add(Labelled("触发上限",new NumericField(a.Limit.ToString(),0,1000000,true,v=>{
      if(int.TryParse(v,out var k))s.Edit(()=>a.Limit=k);
   },105),77));
   if(a.Limit>0){
     var quota=Box(a.Quota);
     quota.LostKeyboardFocus+=(_,_)=>{var v=quota.Text.Trim();if(a.Quota!=v)s.Edit(()=>a.Quota=v);};
     props.Children.Add(Labelled("扣次组",quota,77));
     props.Children.Add(Labelled("扣次条件",KeyPick(RuleOffer.Conditions.Select(x=>(x.Key,x.Value)),a.Policy,k=>s.Edit(()=>a.Policy=k)),77));
     props.Children.Add(Para("同一个绑定来源中，扣次组相同的效果槽共用次数。受益角色之间独立。免扣仍需有可用次数。"));
   }else props.Children.Add(Para("0 表示不限次数。触发次数、实例上限和持续帧相互独立。"));
   props.Children.Add(Para("条件在每次命中时判断，可接「匹配伤害类型」「匹配伤害元素」。接入目标集合后，只给集合内的敌人计算。接收角色由绑定时的接收集合决定。"));
   props.Children.Add(Para(a.Unit=="percent"?"使用百分比输入。20 表示 20%，数值闭包收到 0.2。":"输入值按所选单位原样传入。"));
 }
}
partial class MainWin {
  internal IEnumerable<J> RulePorts(){
    var ports=plan?["rules"]?["package"]?["source"]?["ports"] as Arr;
    if(ports!=null)return ports.Where(p=>p["public"].Yes());
    return new (string id,string label,string unit)[]{
     ("extra","基础伤害附加值","amount"),("bonus","额外伤害加成","percent"),("force","强制暴击","boolean"),
     ("zone","独立乘区 A","percent"),("zoneB","独立乘区 B","percent")
    }.Select(a=>new Obj{["id"]=a.id,["name"]=a.label,["unit"]=a.unit});
  }
}
