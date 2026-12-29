namespace Rotation;

// Registry entries contain editable sources. Exported packages additionally
// carry an execution snapshot for read-only clients, never private file paths.
sealed class ActorLibrary {
  internal const string Format="genshin-rotation/actor";
  internal static string NewId()=>"labactor"+Guid.NewGuid().ToString("N");
  internal static readonly string[] Passives=["a1","a4","c1","c2","c3","c4","c5","c6","innate"];
  internal static readonly string[] Slots=["attack1","attack2","attack3","attack4","attack5","attack6","charge","low_plunge","high_plunge","skill","burst"];
  internal static readonly string[] OptionalSlots=["dash","aim","walk","jump"];
  // Match the passive numeric subset used by the simulator for combo hints.
  // No cast parameters, event context, random rolls or result objects here.
  static bool PassiveHint(J value){
    if(value is not Obj e)return false;
    if(e["query"] is {} query)return query.Str() switch{
      "actor"=>e["key"].Str() is "nightActive" or "nightPoints" or "nightLimit" or "normalIndex" or "normalState" or
        "burstState" or "ownerDashing" or "ownerCastingSkill" or "ownerCastingBurst",
      "variable" or "status" or "hasStatus" or "active" or "cons" or "frame"=>true,
      _=>false
    };
    if(e["const"]!=null||e["stack"]!=null||e["frame"]!=null)return true;
    if(e["op"].Str()=="menu")return false;
    foreach(var key in new[]{"args","add","mul","min","max"})
      if(e[key] is Arr {Count:>0} a)return a.All(PassiveHint);
    return false;
  }
  internal static J OptionalMove(string slot,string el){
    bool aim=slot=="aim";
    return new Obj{["name"]=SlotName(slot),["frames"]=aim?90:slot=="walk"?4:35,["hit"]=0,
      ["ratio"]=0,["growth"]=0,["element"]=el,["units"]=0,["cd"]=0,["recovery"]=0};
  }
  readonly string folder;
  public Dictionary<string,J> Packages {get;}=new();
  public Dictionary<string,J> Members {get;}=new();
  public List<string> Errors {get;}=new();
  internal ActorLibrary(string path){folder=path;}
  static string Id(J pkg){
    var id=pkg["actor"]?["id"].Str();
    if(!Regex.IsMatch(id??"",@"\Alabactor[0-9a-f]{32}\z"))throw new Exception("角色编号无效");
    return id;
  }
  internal static bool MissingAction(J actor,string key){
    if(actor?["moves"] is not Obj moves)return false;
    if(key=="attack")return moves.Pairs().Any(kv=>kv.Key.StartsWith("attack")&&kv.Value["pending"].Yes());
    return moves[key]?["pending"].Yes()==true;
  }
  internal static async Task<J> New(string parent=""){
    var def=await Bridge("newAvatar",null,new Obj{["id"]=NewId(),["base"]=parent});
    if(parent=="")def["traitNames"]=new Obj();
    return new Obj{["format"]=Format,["version"]=1,["enabled"]=true,["actor"]=def,["sources"]=new Obj(),["bindings"]=new Arr()};
  }
  internal static async Task<J> Blank(string parent=""){
    var pkg=await New(parent);
    var rows=ActorLayout.Traits(pkg);
    foreach(var row in rows.Where(x=>x["cons"].I()>0).ToArray())rows.Remove(row);
    return pkg;
  }
  internal static J Duplicate(J pkg){
    var copy=pkg.Copy();
    copy.AsObject().Remove("compiledActor");
    copy["actor"]["id"]=NewId();
    copy["actor"]["revision"]=1;
    copy["actor"]["name"]=copy["actor"]["name"].Str()+" · 副本";
    copy["enabled"]=true;
    return copy;
  }
  // Bind a private snapshot. Changing the mounting target must not alter a
  // registered package, the open document or a different slot's version.
  internal static BlueprintDoc ForSlot(J pkg,string slot,BlueprintDoc doc){
    bool passive=ActorLayout.IsTrait(pkg,slot);
    bool action=!passive||pkg["actor"]?["base"].Str()==""&&
      (doc.Kind=="skill"||doc.Nodes.Any(n=>n.Type=="skillEntry"));
    return BehaviorGraph.Target(doc,action?"skill":"modifier");
  }
  internal static string SlotName(string slot)=>slot switch{
    "innate"=>"固有天赋 · 常驻","a1"=>"固有天赋 · 突破一","a4"=>"固有天赋 · 突破四","skill"=>"元素战技","burst"=>"元素爆发","charge"=>"重击",
    "dash"=>"冲刺","aim"=>"瞄准射击","walk"=>"行走","jump"=>"跳跃","low_plunge"=>"低空下落攻击","high_plunge"=>"高空下落攻击",_=>slot.StartsWith("attack")?"普通攻击 · 第 "+slot[^1]+" 段":"命之座 · 第 "+slot[^1]+" 层"};
  internal static IEnumerable<string> MountSlots(J pkg){
    var actor=pkg["actor"];
    if(actor["base"].Str()==""){
      foreach(string slot in new[]{"skill","burst","charge"})yield return slot;
      foreach(string slot in Slots.Concat(OptionalSlots))
        if(slot is not ("skill" or "burst" or "charge")&&(!slot.StartsWith("attack")||slot[^1]-'0'<=actor["normals"].I()))yield return slot;
    }
    foreach(string slot in ActorLayout.PassiveKeys(pkg))yield return slot;
  }
  internal static void Attach(J pkg,string slot,BlueprintDoc graph){
    if(!MountSlots(pkg).Contains(slot))throw new Exception("该角色没有可编辑的"+SlotName(slot)+"。");
    graph=ForSlot(pkg,slot,graph);
    if(ActorLayout.IsTrait(pkg,slot)&&graph.Kind=="modifier"&&graph.Gear?.Modifiers is Arr {Count:>0} list&&graph.Nodes.Count==0&&graph.Links.Count==0){
      foreach(var child in list)GearDefinition.CheckGroup(child);
      Bind(pkg,slot,graph);return;
    }
    var preview=graph.Kind=="skill"?SkillIr.Compile(graph):BlueprintIr.Compile(graph);
    if(!preview.Ok)throw new Exception(ActorLayout.Label(pkg,slot)+" · "+preview.Issues.First(i=>i.Level==IssueLevel.Error).Message);
    if(slot!="burst"&&preview.Spec?["character"]?["realm"]!=null)throw new Exception("「独占境界」只能挂载到元素爆发。");
    if(ActorLayout.IsTrait(pkg,slot)&&graph.Kind=="skill"&&(graph.Tracks.Count!=0||graph.Nodes.Any(n=>n.Type=="skillMotion")))
      throw new Exception(ActorLayout.Label(pkg,slot)+" 不占用动作。请选择角色初始化、资源变化等事件入口。");
    Bind(pkg,slot,graph);
  }
  internal static void Bind(J pkg,string slot,BlueprintDoc doc){
    if(doc!=null&&pkg["actor"]["traitSlots"] is Arr&&!ActorLayout.IsTrait(pkg,slot)&&Regex.IsMatch(slot,"^c[1-6]$"))
      ActorLayout.AddCons(pkg,slot[1]-'0');
    var sources=pkg["sources"].AsObject();
    if(OptionalSlots.Contains(slot)){
      var moves=pkg["actor"]["moves"].AsObject();
      if(doc==null)moves.Remove(slot);
      else moves[slot]??=OptionalMove(slot,pkg["actor"]["el"].Str());
    }
    if(doc==null)sources.Remove(slot);
    else sources[slot]=J.Parse(Blueprint.Serialize(ForSlot(pkg,slot,doc)));
    pkg["bindings"]=new Arr(sources.Select(kv=>(J)kv.Key).ToArray());
  }
  internal static async Task<J> Portable(J package,CancellationToken cancellation=default){
    // Always rebuild from this copy, including when re-exporting an older
    // package that may have been edited since its snapshot was attached.
    var copy=package.Copy();
    copy.AsObject().Remove("compiledActor");
    var member=await Compile(copy,cancellation);
    copy["compiledActor"]=member["avatar"].Copy();
    return copy;
  }
  internal static Task<J> Compile(J pkg)=>Compile(pkg,default);
  internal static async Task<J> Compile(J pkg,CancellationToken cancellation){
    if(pkg?["format"].Str()!=Format||pkg["version"]?.ToJsonString()!="1"||pkg["sources"] is not Obj sources||pkg["bindings"] is not Arr bindings||
       pkg["enabled"]?.ToJsonString() is not ("false" or "true"))throw new Exception("角色包格式或版本不兼容，请导入 v1 角色包。");
    Id(pkg);
    var def=pkg["actor"].Copy();
    if(bindings.Count!=sources.Count||!bindings.Select(x=>x.Str()).Order().SequenceEqual(sources.Select(kv=>kv.Key).Order()))
      throw new Exception(def["name"]+" 的绑定清单与源图不符，请恢复完整角色包。");
    def["passives"]=new Obj();def.AsObject().Remove("traits");def.AsObject().Remove("traitGroups");def.AsObject().Remove("publicInputs");
    if(def["traitNames"] is Obj)def["traitNames"]=new Obj();
    foreach(var p in def["moves"].Pairs()){
      p.Value.AsObject().Remove("graph");p.Value.AsObject().Remove("argumentHints");
    }
    foreach(var (slot,raw) in sources){
      cancellation.ThrowIfCancellationRequested();
      bool passive=ActorLayout.IsTrait(pkg,slot);
      if(!passive && (!Slots.Concat(OptionalSlots).Contains(slot)||def["base"].Str()!=""||def["moves"]?[slot]==null))throw new Exception("无效动作入口 "+slot);
      if(raw==null)throw new Exception(slot+" 缺少源图");
      var graph=ForSlot(pkg,slot,Blueprint.Parse(raw.ToJsonString()));
      bool trait=passive&&graph.Kind=="skill"&&def["base"].Str()=="";
      if(passive&&!trait&&graph.Gear?.Modifiers is Arr {Count:>0} children){
        foreach(var child in children)GearDefinition.CheckGroup(child);
        def["traitGroups"]??=new Obj();def["traitGroups"][slot]=children.Copy();
        if(graph.Nodes.Count==0&&graph.Links.Count==0)continue;
      }
      var result=passive&&!trait?BlueprintIr.Compile(graph,true):SkillIr.Compile(graph,exposeInputs:true);
      if(!result.Ok)throw new Exception(slot+" · "+graph.Name+"  "+result.Issues.FirstOrDefault(i=>i.Level==IssueLevel.Error)?.Message);
      if(slot is not ("charge" or "dash")&&result.Spec?["character"]?["motion"]?["inputs"] is {} costs&&(costs["stamina"]!=null||costs["staminaNeed"]!=null))
        throw new Exception(slot+" · 体力消耗仅可接入重击和冲刺动作。");
      if(slot is not ("dash" or "walk" or "jump")&&result.Spec?["character"]?["motion"]?["inputs"]?["defaultMove"]!=null)
        throw new Exception(slot+" · 仅冲刺、行走和跳跃可以切回通用动作。");
      if(slot!="charge"&&result.Spec?["character"]?["motion"]?["inputs"]?["chargePass"]!=null)
        throw new Exception(slot+" · 直接重击条件仅可接入重击动作。");
      if(slot!="dash"&&result.Spec?["character"]?["motion"]?["inputs"]?["dashCostDelay"]!=null)
        throw new Exception(slot+" · 冲刺体力扣除帧仅可接入冲刺动作。");
      if(slot!="dash"&&result.Spec?["character"]?["motion"]?["inputs"]?["ignoreDashCD"]!=null)
        throw new Exception(slot+" · 忽略连续冲刺冷却仅可接入冲刺动作。");
      if(!slot.StartsWith("attack",StringComparison.Ordinal)&&result.Spec?["character"]?["motion"]?["inputs"] is {} normalState&&(normalState["normalAsSkill"]!=null||normalState["normalAsCharge"]!=null))
        throw new Exception(slot+" · 普攻改用重击或战技动作状态仅可接入普通攻击。");
      if(slot!="attack1"&&result.Spec?["character"]?["motion"]?["inputs"]?["keepNormal"]!=null)
        throw new Exception(slot+" · 保留普攻段数条件仅从普通攻击第一段读取。");
      if(result.Spec?["character"]?["motion"]?["inputs"]?["minimumNormal"] is {} minimum){
        if(slot!="attack1")throw new Exception(slot+" · 本次普攻最低段仅从第一段读取。");
        if(minimum["const"] is {} chosen&&(chosen.D()!=Math.Truncate(chosen.D())||chosen.D()<0||chosen.D()>def["normals"].I()))
          throw new Exception(slot+" · 本次最低段应为 0（自动）至当前角色的最大段数。");
      }
      if(result.Spec?["character"]?["motion"]?["inputs"]?["nextNormal"] is {} next){
        if(!slot.StartsWith("attack",StringComparison.Ordinal))throw new Exception(slot+" · 只有普通攻击可以指定下次普攻段。");
        if(next["const"] is {} index&&(index.D()!=Math.Truncate(index.D())||index.D()<0||index.D()>def["normals"].I()))
          throw new Exception(slot+" · 下次普攻段应为 0（自动）至当前角色的最大段数。");
      }
      foreach(string port in new[]{"hintNormal","hintCount"}){
        if(result.Spec?["character"]?["motion"]?["inputs"]?[port] is not {} hint)continue;
        if(slot!="attack1")throw new Exception(slot+" · 连段提示仅从普通攻击第一段读取。");
        if(!PassiveHint(hint))throw new Exception(slot+" · 连段提示只能读取常量、普攻计数、动作、状态、夜魂、角色资源和纯数值运算。");
        if(hint["const"] is {} shown&&(shown.D()!=Math.Truncate(shown.D())||shown.D()<0||shown.D()>6))
          throw new Exception(slot+" · 连段提示应为 0（自动）至 6 的整数。");
      }
      if(slot!="attack1"&&result.Spec?["character"]?["motion"]?["inputs"] is {} support&&(support["supportA"]!=null||support["supportB"]!=null))
        throw new Exception(slot+" · 协同攻击起始延迟仅从普通攻击第一段读取。");
      if(slot!="burst"&&result.Spec?["character"]?["motion"]?["inputs"] is {} burstState&&
         (burstState["burstReady"]!=null||burstState["energyCost"]!=null||burstState["burstFollowup"]!=null||burstState["burstAsPlunge"]!=null))
        throw new Exception(slot+" · 爆发消耗、接续与状态替换仅可接入元素爆发。");
      if(slot!="skill"&&result.Spec?["character"]?["motion"]?["inputs"] is {} incomingAction&&(incomingAction["entrySkill"]!=null||incomingAction["swapSkill"]!=null))
        throw new Exception(slot+" · 换入后触发战技仅可接入元素战技。");
      if(slot!="skill"&&result.Spec?["character"]?["motion"]?["inputs"]?["initialCharges"]!=null)
        throw new Exception(slot+" · 战技初始次数只能接入元素战技，角色初始化完成时取样。");
      if(slot is not ("skill" or "burst")&&result.Spec?["character"]?["motion"]?["inputs"]?["cooldown"]!=null)
        throw new Exception(slot+" · 本次冷却帧只适用于元素战技和元素爆发。");
      if(slot!="skill"&&result.Spec?["character"]?["motion"]?["inputs"]?["skillToggle"]!=null)
        throw new Exception(slot+" · 仅切换形态只能接入元素战技。");
      if(slot!="skill"&&result.Spec?["character"]?["motion"]?["inputs"]?["followup"]!=null)
        throw new Exception(slot+" · 战技接续条件仅可接入元素战技。");
      if(slot!="burst"&&result.Spec?["character"]?["realm"]!=null)throw new Exception(slot+" · 「独占境界」只能绑定至自建角色的元素爆发。");
      if(result.Inputs.Count>0){
        def["publicInputs"]??=new Obj();
        def["publicInputs"][slot]=new Obj{["id"]=result.Spec["id"].Str(),["name"]=graph.Name,
          ["inputs"]=new Arr(result.Inputs.Values.Cast<J>().ToArray())};
      }
      if(trait){
        if(graph.Tracks.Count!=0||graph.Nodes.Any(n=>n.Type=="skillMotion"))throw new Exception(slot+" · 天赋图不占用动作。请选择角色初始化、资源变化等事件入口。");
        def["traits"]??=new Obj();
        def["traits"][slot]=result.Spec["character"].Copy();
        if(def["traitNames"] is Obj titles)titles[slot]=graph.Name;
      }
      else if(passive)def["passives"][slot]=result.Spec.Copy();
      else{
        def["moves"][slot]["graph"]=result.Spec["character"].Copy();
        if(result.ActionHints.Count>0)def["moves"][slot]["argumentHints"]=result.ActionHints.Copy();
      }
    }
    // A newly authored move takes precedence over the recipe placeholder.
    // Do not alter the source draft. Unbinding must restore its pending state.
    foreach(string optional in OptionalSlots)if(def["moves"]?[optional]!=null&&sources[optional]==null)throw new Exception(SlotName(optional)+"缺少源图，请重新挂载或解除挂载。");
    if(def["moves"] is Obj moves)foreach(var (_,m) in moves.Pairs()){
      if(!m["pending"].Yes())continue;
      if(m["graph"]==null&&m["ratio"].D()==0&&m["growth"].D()==0&&m["units"].D()==0&&m["recovery"].D()==0)continue;
      m.AsObject().Remove("pending");
      const string tail=" · 待搭建";
      var name=m["name"].Str();
      if(name.EndsWith(tail))m["name"]=name[..^tail.Length];
    }
    return await Bridge("avatarMember",null,new Obj{["avatar"]=def},cancellation);
  }
  public Task Read()=>Read(null);
  internal async Task Read(ReleaseActorCache checkedActors){
    Packages.Clear();Members.Clear();Errors.Clear();
    if(!Directory.Exists(folder))return;
    if(checkedActors?.BeginRefresh()!=true)checkedActors=null;
    foreach(var file in Directory.EnumerateFiles(folder,"labactor*.json").Order()){
      try{
        var pkg=ModJson.Tree(file);
        var id=Id(pkg);
        if(Path.GetFileNameWithoutExtension(file)!=id)throw new Exception("文件名与角色编号不一致");
        Members[id]=checkedActors?.Take(pkg)??await Compile(pkg);Packages[id]=pkg;
      }catch(Exception e){Errors.Add(Path.GetFileName(file)+" · "+e.Message);}
    }
  }
  string DraftFile(J pkg)=>Path.Combine(Path.GetDirectoryName(folder),"character-drafts",Id(pkg)+".json");
  internal J Draft(J pkg){
    var file=DraftFile(pkg);
    if(!File.Exists(file))return null;
    var saved=J.Parse(File.ReadAllText(file));
    if(Id(saved)!=Id(pkg)||saved["format"].Str()!=Format)throw new InvalidDataException("角色草稿与编号不符。");
    return saved;
  }
  internal void SaveDraft(J pkg){
    if(pkg["sources"] is not Obj||pkg["actor"]["name"].Str().Trim()=="")throw new InvalidDataException("请先填写角色名称。");
    string file=DraftFile(pkg);
    if(File.Exists(file))Atomic(file+".bak",File.ReadAllText(file));
    Atomic(file,pkg.ToJsonString(Pretty));
  }
  internal void CloseDraft(J original){
    var file=DraftFile(original);
    if(File.Exists(file)&&J.DeepEquals(original,Draft(original)))File.Move(file,file+".published.bak",true);
  }
  internal void Toggle(J original){
    var id=Id(original);var path=Path.Combine(folder,id+".json");
    var item=ModCatalog.Read("characters",path,original);
    Packages[id]=ModStorage.SetEnabled(Path.GetDirectoryName(folder),item,!original["enabled"].Yes());
  }
  public async Task<J> Save(J original,bool importing=false){
    var pkg=original.Copy();
    pkg.AsObject().Remove("compiledActor");
    var id=Id(pkg);
    if(importing){
      await Compile(pkg);
      if(Packages.ContainsKey(id)||File.Exists(Path.Combine(folder,id+".json"))){
        pkg=Duplicate(pkg);id=Id(pkg);
      }
    }else if(Packages.TryGetValue(id,out var old)){
      if(old["actor"]["revision"].I()!=pkg["actor"]["revision"].I())throw new Exception("角色已有更新，请重新打开。");
      pkg["actor"]["revision"]=old["actor"]["revision"].I()+1;
      pkg["enabled"]=old["enabled"].Copy();
    }
    if(!Packages.ContainsKey(id)&&!importing)pkg["actor"]["revision"]=Math.Max(pkg["actor"]["revision"].I(),checked(1+ModStorage.LastRevision(folder,"actor",id)));
    var member=await Compile(pkg);
    var file=Path.Combine(folder,id+".json");
    using var releaseGate=ReleaseStore.Enter();
    if(File.Exists(file)){
      if(!Packages.TryGetValue(id,out var previous)||!J.DeepEquals(previous,J.Parse(File.ReadAllText(file))))
        throw new Exception("磁盘上的角色已变化，请刷新后重试。");
      Atomic(file+".bak",previous.ToJsonString(Pretty));
    }
    if(Packages.ContainsKey(id)&&!File.Exists(file))throw new InvalidDataException("注册文件已移走，请先刷新。");
    ModStorage.Publish(file,pkg.ToJsonString(Pretty));
    Members[id]=member;Packages[id]=pkg;
    return pkg;
  }
}

partial class MainWin {
  ActorLibrary actors;
  J ActorCard(J member){
    var a=member["avatar"];
    var id=member["id"].Str();
    var parent=a["base"].Str();
    var c=people[parent==""?"lisa":parent].Copy();
    c["id"]=id;c["name"]=a["name"].Str();c["type"]=a["type"].Str();c["el"]=a["el"].Str();
    c["kind"]="自定义 v"+a["revision"];c["info"]=new Arr(a["stars"].I(),"自定义");
    c["default"]=ReleaseInputs.NewMember(member.Copy());c["alias"]="自定义 "+id;
    if(parent==""){
      c["params"]=new Obj();
      c["talents"]=new Arr("普通攻击",a["moves"]["skill"]["name"].Str(),a["moves"]["burst"]["name"].Str());
      var abilities=c["actions"];
      foreach(var (key,value) in db["actions"].Pairs())if(key!="aim"||a["moves"]?["aim"]?["graph"]!=null)
        abilities[key]=a["moves"][key]?["name"].Str()??value[1].Str();
      c["cons"]=new Arr(Enumerable.Range(1,6).Select(i=>(J)(a["traitSlots"] is Arr slots
        ?slots.FirstOrDefault(x=>x["cons"].I()==i)?["name"].Str()??"未定义"
        :a["passives"]["c"+i]?["name"].Str()??a["traitNames"]?["c"+i]?.Str()??(a["traits"]?["c"+i]!=null?"角色技能图":"未挂载节点组"))).ToArray());
    }
    return c;
  }
  void RefreshActors(){
    var cards=db["people"].AsArray();
    foreach(var id in people.Keys.Where(x=>x.StartsWith("labactor",StringComparison.Ordinal)).ToList())people.Remove(id);
    for(int i=cards.Count-1;i>=0;i--)if(cards[i]["id"].Str().StartsWith("labactor"))cards.RemoveAt(i);
    foreach(var (id,pkg) in actors.Packages){
      if(!pkg["enabled"].Yes())continue;
      var card=ActorCard(actors.Members[id]);
      cards.Add(card);people[id]=card;
    }
    BattleColors.Initialize(db);
    SyncActorSnapshots();
  }
  void SyncActorSnapshots(){
    foreach(var member in Team.Where(c=>c["avatar"]!=null))people[member["id"].Str()]=ActorCard(member);
  }
}
