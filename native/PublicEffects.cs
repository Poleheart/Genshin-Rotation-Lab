namespace Rotation;

// The visible label, the id of a slot and the authorised port name have
// different lifetimes. Only the latter two cross a modifier boundary.
sealed record EffectSocket(string Slot,string Label,string Kind,string Stat,string Unit,string Target=""){
  internal string Property=>Kind switch{
    "stat"=>BlueprintPane.StatName(Stat), "attack" when string.IsNullOrEmpty(Stat)=>"命中基础伤害附加值","attack"=>"攻击加成 · "+BlueprintPane.StatName(Stat),
    "react"=>"反应加成","healBonus"=>"受治疗加成","shieldBonus"=>"护盾强效","stamina"=>"动作体力消耗","port"=>"修正 · "+Target,_=>"未连接效果"
  };
  internal string Title=>Label==Property?Label:Label+" · "+Property;
}
sealed record PublicSocket(string Source,string Mount,string Client,string Name,int Version,string Unit,bool Write,EffectSocket Effect){
  internal string Summary=>Name+"  /  "+Effect.Title+"  ·  "+(Write?"读写":"只读");
  internal bool Matches(GroupBinding b)=>b!=null&&b.Name==Name&&b.Version==Version&&b.Slot==Effect.Slot&&b.Unit==Unit&&
    (string.IsNullOrEmpty(Mount)||Mount==b.Host);
  internal void Apply(BlueprintNode n){
    var b=n.Binding??=new();
    if(!string.IsNullOrWhiteSpace(Mount))b.Host=Mount;
    b.Name=Name;b.Version=Version;b.Unit=Unit;b.Slot=Effect.Slot;
    if(n.Type=="sharedRead"&&Blueprint.Stats.Contains(Effect.Stat))n.Stat=Effect.Stat;
  }
}
static class PublicEffects {
  internal static readonly Dictionary<string,string> Units=new(){
    ["number"]="数值",["percent"]="百分比",["amount"]="基础量",["factor"]="倍率",["boolean"]="布尔"
  };
  internal static readonly Dictionary<string,string> Picks=new(){
    ["latest"]="最新一层",["oldest"]="最早一层",["soonest"]="最先到期",["index"]="按序号"
  };
  internal static bool Payload(string key)=>key is "stored" or "initial" or "final" or "evaluated" or "sumStored" or "sumInitial" or "sumFinal";
  internal static readonly Dictionary<string,string> Fields=new(){
    ["stored"]="存储值",["initial"]="初始值",["final"]="最终值",["exists"]="有效",["count"]="实例数",
    ["evaluated"]="当前值（需可求值）",["serial"]="实例编号",["born"]="创建帧",
    ["duration"]="设定持续帧",["age"]="已持续帧",["left"]="剩余帧",
    ["sumInitial"]="各层初始值之和",["sumStored"]="各层存储值之和",["sumFinal"]="各层闭包值之和",
    ["remaining"]="剩余次数",["available"]="当前可用次数",["spent"]="已用次数",
    ["lastFrame"]="上次扣次帧",["lastHit"]="上次扣次命中",["lastTarget"]="上次扣次目标",
    ["priority"]="优先级",["sampleFrame"]="采样帧",["receiver"]="接收者编号"
  };
  internal static string FieldName(string key)=>Fields.GetValueOrDefault(key??"","读取值");
  internal static BlueprintNode Input(BlueprintDoc d,BlueprintNode dest,string port){
    string src=d.Links.FirstOrDefault(l=>l.To.Node==dest.Id&&l.To.Port==port)?.From.Node;
    return d.Nodes.FirstOrDefault(n=>n.Id==src);
  }
  internal static string UnitOf(string kind,string stat,string unit=null)=>kind switch{
    "port"=>unit=="percent"?"percent":"number","react" or "healBonus" or "shieldBonus" or "stamina"=>"percent",
    "stat" or "attack" when !string.IsNullOrEmpty(stat)&&ModSignature.StatUnit(stat)=="percent"=>"percent",_=>"number"
  };
  internal static EffectSocket Describe(BlueprintDoc doc,BlueprintNode owner,string slot){
    var source=Input(doc,owner,slot);
    int i=BuffClosure.Slots(owner).ToList().IndexOf(slot);
    string label=i<0?"已失效":BuffClosure.SlotName(owner,slot,i);
    string kind=source?.Type switch{"constructMod"=>ModSignature.Kind(source.Modifier?.Step),"ruleEffect"=>"port","buffEffect"=>source.BuffKind,_=>""};
    string stat=kind is "stat" or "attack"?source.Stat:"";
    string unit=source?.Type=="constructMod"&&source.Modifier!=null?ModSignature.Unit(source):UnitOf(kind,stat,source?.Offer?.Unit);
    return new(slot,label,kind,stat,unit,source?.Offer?.Port);
  }
  internal static PublicSocket Export(BlueprintDoc d,BlueprintNode n,string source,string mount=""){
    if(n.Type!="exposeBuff"||n.Muted||n.Binding is not {} b)return null;
    var creator=Input(d,n,"target");
    if(creator?.Type!="createBuff"||creator.Muted||!BuffClosure.Slots(creator).Contains(b.Slot))return null;
    if(Input(d,creator,b.Slot) is not {Muted:false})return null;
    return new(source,mount,b.Host,b.Name,b.Version,b.Unit,b.Write,Describe(d,creator,b.Slot));
  }
  // Use exactly the runtime address for each current host. A registered
  // template may have several simultaneous mounts or no active instance.
  internal record Host(string Source,string Mount,J Spec);
  internal static IEnumerable<Host> Hosts(J value,string source,string prefix=""){
    if(value is Arr arr){
      foreach(var item in arr)foreach(var h in Hosts(item,source,prefix))yield return h;
      yield break;
    }
    if(value is not Obj obj||obj["enabled"]?.Yes()==false)yield break;
    if(obj["avatar"] is Obj actor){
      foreach(var (key,move) in actor["moves"].Pairs()){
        if(key.StartsWith("attack")&&int.TryParse(key[6..],out int stage)&&stage>actor["normals"].I())continue;
        if(move?["graph"] is Obj graph)yield return new(source+" · "+move["name"].Str(),"skill."+key,graph);
      }
      int[] caps=[0,40,50,60,70,80,90];
      var slots=actor["traitSlots"] as Arr;
      J Definition(string key)=>slots?.FirstOrDefault(t=>t["id"].Str()==key);
      bool On(string k){
        if(slots!=null){
          var row=Definition(k);if(row==null)return false;
          int asc=row["ascension"].I();
          return asc>=0&&asc<caps.Length&&obj["cap"].I()>=caps[asc]&&obj["cons"].I()>=row["cons"].I();
        }
        return k switch{
          "innate"=>true,"a1"=>obj["cap"].I()>=40,"a4"=>obj["cap"].I()>=70,
          _=>k.Length==2&&k[0]=='c'&&obj["cons"].I()>=k[1]-'0'};
      }
      string Title(string key)=>source+" · "+(Definition(key)?["name"].Str()??key);
      foreach(string table in new[]{"traits","passives"})
        foreach(var (key,spec) in actor[table].Pairs())
          if(On(key))yield return new(Title(key),table=="traits"?"skill."+key:"gear.actor_"+key+"_"+spec["id"].Str(),spec);
      foreach(var (key,list) in actor["traitGroups"].Pairs())
        if(On(key))foreach(var child in Hosts(list,Title(key),"trait."+key+"."))yield return child;
    }
    string children=prefix;
    if(obj["spec"] is Obj program){
      string alias=obj["mount"].Str();
      if(alias!=""){
        alias=prefix+alias;
        children=alias+".";
      }else if(obj["kind"].Str() is "set" or "weapon")alias="gear."+obj["id"].Str();
      if(alias!="")yield return new(source+" · "+obj["name"].Str(),alias,program);
    }
    foreach(var (k,v) in obj)
      if(v is Obj or Arr&&k is not ("spec" or "inputs" or "avatar"))
        foreach(var h in Hosts(v,source,children))yield return h;
  }
  internal static IEnumerable<PublicSocket> Mounted(J value,string source){
    foreach(var host in Hosts(value,source)){
      if(host.Spec?["exports"] is not Arr exports)continue;
      foreach(var item in exports){
        if(item["disabled"].Yes())continue;
        string slot=item["slot"].Str(),key=item["key"].Str();
        var spawn=Spawns(host.Spec).FirstOrDefault(x=>x["key"].Str()==key);
        var effects=spawn?["effects"] as Arr;
        var match=effects?.FirstOrDefault(x=>x["id"].Str()==slot);
        if(match?["source"] is not Obj f)continue;
        var kind=f["kind"].Str();
        var effect=new EffectSocket(slot,"效果 "+(effects.IndexOf(match)+1),kind,
          kind is "stat" or "attack"?f["stat"].Str():"",item["unit"].Str(),f["provide"]?["port"].Str());
        yield return new(host.Source,host.Mount,item["client"].Str(),item["name"].Str(),
          item["version"].I(),item["unit"].Str(),item["write"].Yes(),effect);
      }
    }
  }
  internal static IEnumerable<J> Spawns(J value){
    if(value is Arr arr){
      foreach(var item in arr)foreach(var j in Spawns(item))yield return j;
    }else if(value is Obj obj){
      if(obj["spawn"] is Obj spawn && spawn["effects"] is Arr)yield return spawn;
      foreach(var (_,v) in obj)if(v is Obj or Arr)foreach(var j in Spawns(v))yield return j;
    }
  }
}

partial class MainWin {
  internal IEnumerable<PublicEffects.Host> CurrentBehaviorHosts(){
    for(int i=0;i<MemberCount;i++)foreach(var h in PublicEffects.Hosts(Team[i],MemberName(i)))yield return h;
  }
  internal IEnumerable<PublicSocket> MountedPublicPorts(){
    for(int i=0;i<MemberCount;i++)foreach(var x in PublicEffects.Mounted(Team[i],MemberName(i)))yield return x;
  }
}
