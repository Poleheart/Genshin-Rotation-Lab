namespace Rotation;

// Authored graphs keep their own editable copies of the growth tables.
static class AtomicGrowth {
  static readonly J data=Read();
  static J Read(){
    using var stream=typeof(AtomicGrowth).Assembly.GetManifestResourceStream("Rotation.AtomicGrowth.json");
    return J.Parse(stream);
  }
  internal static readonly string[] Ascensions=["cr","cd","em","er","atk%","hp%","def%","heal",
    "pyro%","hydro%","cryo%","electro%","dendro%","geo%","anemo%","phys%"];
  internal static IEnumerable<string> ActorIds=>data["profiles"].AsObject().Select(x=>x.Key);
  internal static bool Has(string id)=>data["profiles"]?[id]!=null;
  internal static string PolearmBody(string id){
    var actor=data["profiles"]?[id];
    return actor?["type"].Str()=="POLE"?actor["body"].Str():"";
  }
  internal static string Title(string id,int i)=>data["titles"][id][i].Str();
  internal static List<double> Talent(string id,int ability,int slot){
    var table=data["tables"]?[id]?[ability]?[slot.ToString(CultureInfo.InvariantCulture)];
    if(table==null)throw new InvalidDataException($"找不到 {id} 的天赋表，技能 {ability}，行 {slot}。请核对 AtomicGrowth.json 的技能表。");
    return table.AsArray().Select(v=>v.D()).ToList();
  }

  internal static async Task<J> Create(string id,bool actions=false){
    var profile=data["profiles"][id]??throw new InvalidDataException("没有对应的成长资料。");
    var pkg=await ActorLibrary.Blank();
    var a=pkg["actor"];
    foreach(var (k,v) in profile.Pairs())a[k]=v.Copy();
    a["effectIdentity"]=id;
    if(id is "shikanoinheizou" or "wriothesley" or "vodyanitsa")a["poiseClass"]="melee";
    a["name"]=profile["name"].Str()+(actions?" · 部分节点":" · 仅成长");
    foreach(var (slot,m) in a["moves"].Pairs()){
      string name=ActorLibrary.SlotName(slot);
      if(slot is "skill" or "burst")name+=" · "+Title(id,slot=="skill"?1:2);
      if(slot.StartsWith("attack"))name+=" · "+Title(id,0);
      m["name"]=name+" · 待搭建";
      if(!actions)m["pending"]=true;
      m["ratio"]=0;m["growth"]=0;m["recovery"]=0;m["units"]=0;
      m["element"]=slot is "skill" or "burst"?profile["el"].Str():"physical";
    }
    return pkg;
  }
}
