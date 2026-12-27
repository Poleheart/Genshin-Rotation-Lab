namespace Rotation;

// These are scenario overrides. Leaving the parameter absent lets an editable
// copy use the fallback value wired into its own graph.
static class WeaponArguments {
  internal record Hint(string Key,string Label,params (int Number,string Caption)[] Examples);
  internal static string Identity(string id,J avatar){
    if(avatar==null)return id;
    var parent=avatar["base"].Str();
    if(!string.IsNullOrEmpty(parent))return parent;
    var key=avatar["effectIdentity"].Str();
    if(!string.IsNullOrEmpty(key))return key=="self"?id:key;
    // Legacy node copies of the Traveler predate effectIdentity.
    if(avatar["region"].Str()=="ASSOC_TYPE_MAINACTOR"&&avatar["type"].Str()=="SWORD_ONE_HAND"){
      var prefix=avatar["body"].Str() switch{"BODY_BOY"=>"aether","BODY_GIRL"=>"lumine",_=>""};
      if(StoryArguments.IsTraveler(prefix+avatar["el"].Str()))return prefix+avatar["el"].Str();
    }
    return id;
  }
  internal static Hint Find(string curve,string identity,int refinement)=>curve switch{
    "swordofnarzissenkreuz"=>new("arkhe","始基力（武器参数）",(0,"芒性"),(1,"荒性")),
    "sapwoodblade" or "forestregalia" or "moonpiercer"=>new("pickup_delay","拾取延迟帧",(0,"不拾取"),(30,"30 帧"),(60,"60 帧")),
    "alleyhunter"=>new("stacks","初始层数 0 至 10",(0,"0 层"),(10,"10 层")),
    "serpentspine"=>new("stacks","初始层数 0 至 5",(0,"0 层"),(5,"5 层")),
    "lostprayertothesacredwinds"=>new("stacks","初始层数 0 至 4",(0,"0 层"),(4,"4 层")),
    "sacrificialjade"=>new("stacks","初始增益",(0,"无"),(1,"已生效")),
    "skywardatlas"=>new("travel","流云飞行帧数",(1,"1 帧"),(10,"10 帧")),
    "swordofdescension" or "predator"=>new("passive","平台特效",(0,"关闭"),(1,"开启")),
    "exaiphanesblade" when refinement>=2&&StoryArguments.IsTraveler(identity)=>
      new("elements","星锋剑 · 旅行者掌握的元素数",Enumerable.Range(1,7).Select(i=>(i,i+" 种")).ToArray()),
    "forgedbythegoldenmelody"=>new("buff_type","首个增益",(0,"攻击力"),(1,"元素精通"),(2,"星反应")),
    "ultimateoverlordsmegamagicsword"=>new("melusines","获得帮助的美露莘数量",(0,"0 名"),(6,"6 名")),
    _=>null
  };
  internal static string Set(string text,string key,int? value){
    var kept=(text??"").Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
      .Where(part=>!part.StartsWith(key+"=",StringComparison.Ordinal)).ToList();
    if(value.HasValue)kept.Add(key+"="+value.Value);
    return string.Join(",",kept);
  }
}
