namespace Rotation;

sealed class ReleaseUpgrade(ModCatalog catalog,J db,bool resetBreaking=false) {
  // A paired trial substitutes exactly one registration. Other versions stay
  // locked to the plan even if the local library has a newer copy.
  Released trial;
  internal async Task<J> Substitute(J original,Released candidate){
    if(trial!=null||batch.Plan!=null)throw new InvalidOperationException("每次复测须使用新的临时副本。");
    trial=candidate??throw new ArgumentNullException(nameof(candidate));
    await Plan(original);
    if(batch.Notes.Count==0)throw new InvalidDataException("方案没有引用选中的对象，未进行替换。");
    return batch.Plan;
  }
  readonly Dictionary<string,Released> compiled=new();
  readonly Dictionary<string,ModEntry> selected=new();
  readonly HashSet<string> visiting=[];
  readonly ReleaseBatch batch=new("批量升级源图",[],[],[]);
  List<string> Notes=>batch.Notes;
  void Read(ModEntry entry){
    if(!batch.Reads.Any(x=>x.File==entry.File))batch.Reads.Add(entry);
  }
  async Task<Released> Latest(string kind,J locked,string at){
    if(locked==null)return null;
    var key=new ReleaseKey(kind,locked);
    var id=kind+"/"+key.Id;
    if(trial!=null)return trial.Item.Key==id?trial:null;
    if(selected.TryGetValue(id,out var source))await UpgradeEntry(source);
    if(compiled.TryGetValue(id,out var earlier))return earlier.Key.Revision>key.Revision&&earlier.Item.State==ModState.Published?earlier:null;
    var item=catalog.Find(kind,key.Id);
    if(item==null||item.State==ModState.Disabled||item.Revision<key.Revision){
      Notes.Add(at+" · "+ModCatalog.Label(kind)+" "+key+" "+(item==null?"缺少源图":item.State==ModState.Disabled?"已停用":"库中版本更旧")+"，保留快照");
      return null;
    }
    if(item.Revision==key.Revision)return null;
    Read(item);
    return compiled[id]=await ReleaseCodec.Compile(catalog.Folder,item.Data.Copy(),db);
  }
  void Lost(string path){
    if(!resetBreaking)throw new InvalidDataException(path+" 在新版已移除。保留原修订，或检查后选择「重置不兼容参数」再预检。");
    Notes.Add(path+" 在新版已移除，放弃这一处旧绑定");
  }
  // Match by stable mount ID only. A pre-ID legacy instance may be paired
  // only when its group occurs exactly once on both sides.
  void PreserveGroups(Arr before,Arr after,string at){
    if(before==null)return;
    foreach(var old in before){
      string mount=old["mount"].Str();string id=old["id"].Str();
      bool Matches(J g)=>g["id"].Str()==id&&(mount==""||mount==g["mount"].Str());
      var matches=(after??[]).Where(Matches).ToArray();
      string path=at+" / "+old["name"]+" ["+mount+"]";
      if(matches.Length>1||before.Count(Matches)!=1)
        throw new InvalidDataException(path+" 挂载编号缺失或不唯一，请先指定各实例的独立挂载编号。");
      if(matches.Length==0){Lost(path);continue;}
      Preserve(old,matches[0],path);
    }
  }
  void Preserve(J before,J after,string path){
    foreach(string key in new[]{"mount","enabled","minPieces"})if(before[key]!=null)after[key]=before[key].Copy();
    if(before["kind"].Str()=="modifier"&&!ModReferences.SamePorts(before,after))
      throw new InvalidDataException(path+" 跨组公开效果的端口或权限改变，请先在源图重新接线。");
    ReleaseInputs.Merge(before,after,path,Notes,resetBreaking);
    PreserveGroups(before["modifiers"] as Arr,after["modifiers"] as Arr,path);
  }
  internal void PreserveActor(J before,J after,string at){
    if(before["type"].Str()!=after["type"].Str())throw new InvalidDataException(at+" 武器类型改变，请先调整装备。");
    foreach(var (slot,group) in before["publicInputs"].Pairs()){
      var target=after["publicInputs"]?[slot];
      string path=at+" / "+slot;
      if(target==null||target["id"].Str()!=group["id"].Str()){Lost(path+" 的公开接口");continue;}
      ReleaseInputs.Merge(group,target,path,Notes,resetBreaking);
    }
    foreach(var (slot,groups) in before["traitGroups"].Pairs())
      PreserveGroups(groups.AsArray(),after["traitGroups"]?[slot] as Arr,at+" / "+slot);
  }
  async Task Groups(Arr rows,string path,int depth=0){
    if(rows==null)return;
    if(depth>12)throw new InvalidDataException(path+" 挂载深度过大或有循环。");
    for(int i=0;i<rows.Count;i++){
      var row=rows[i];string at=path+" / "+row["name"]+" ["+row["mount"]+"]";
      var latest=await Latest("modifier",row,at);
      if(latest!=null){
        var next=ReleaseInputs.NewMount(latest.Runtime.Copy());
        Preserve(row,next,at);Note(at,row["revision"].I(),latest);
        rows[i]=row=next;
      }
      await Groups(row["modifiers"] as Arr,at,depth+1);
    }
  }
  void Note(string path,int old,Released next)=>Notes.Add(path+"   v"+old+" → v"+next.Key.Revision);
  async Task Graph(J raw,string at){
    if(raw?["gear"] is not Obj gear||gear["modifiers"] is not Arr {Count:>0} groups)return;
    await Groups(groups,at);
    var sources=new Obj();
    foreach(var row in GearSources.Walk(groups)){
      string key=GearSources.Key(row);
      if(sources.ContainsKey(key))continue;
      J graph=null;
      if(compiled.TryGetValue("modifier/"+row["id"].Str(),out var item)&&item.Key.Revision==row["revision"].I())graph=item.Item.Source;
      graph??=gear["sources"]?[key];
      if(graph==null&&catalog.Find("modifier",row["id"].Str(),row["revision"].I()) is {} dep){
        if(dep.Registered)Read(dep);
        graph=dep.Source;
      }
      if(graph==null){Notes.Add(at+" / "+key+" 只有快照，保留原挂载");continue;}
      var def=graph.Copy();def["gear"].AsObject().Remove("sources");sources[key]=def;
    }
    if(sources.Count==0)gear.Remove("sources");else gear["sources"]=sources;
  }
  async Task UpgradeEntry(ModEntry item){
    if(compiled.ContainsKey(item.Key))return;
    if(!visiting.Add(item.Key)||visiting.Count>32)throw new InvalidDataException("升级会形成循环 "+item.Name);
    Read(item);
    var local=ReleaseCodec.Describe(catalog.Folder,item.Data.Copy());
    if(local.Equipment){
      local.Data["graph"]=ReleaseCodec.MigrateGraph(local.Source,Notes,item.Name);
      await Graph(local.Source,item.Name);
    }else if(local.Kind=="actor"){
      foreach(var (slot,graph) in local.Data["sources"].Pairs().ToList()){
        var path=item.Name+" / "+slot;
        local.Data["sources"][slot]=ReleaseCodec.MigrateGraph(graph,Notes,path);
        await Graph(local.Data["sources"][slot],path);
      }
    }else if(local.Kind is "elementRules" or "reaction"){
      var owner=local.Kind=="reaction"?local.Data:local.Source;
      foreach(var (field,kind) in new[]{("elements","element"),("reactions","reaction")}){
        if(owner[field] is not Arr rows)continue;
        for(int i=0;i<rows.Count;i++){
          var path=item.Name+" / "+rows[i]["name"];
          if(await Latest(kind,rows[i],path) is not {} newer)continue;
          Note(path,rows[i]["revision"].I(),newer);rows[i]=newer.Item.Source.Copy();
        }
      }
    }
    if(J.DeepEquals(local.Data,item.Data)){
      compiled[item.Key]=await ReleaseCodec.Compile(catalog.Folder,local.Data,db);
      Notes.Add(item.Type+" · "+item.Name+" "+item.Version+" 无需改动");
    }else{
      int last=catalog.Items.Where(e=>e.Key==item.Key&&e.State!=ModState.Draft).Max(e=>e.Revision);
      ReleaseLinks.Assign(local,new(item.Kind,item.Id,checked(last+1)));
      var fresh=await ReleaseCodec.Compile(catalog.Folder,local.Data,db,true);
      Note(item.Name,item.Revision,fresh);
      compiled[item.Key]=fresh;batch.Edits.Add(new(item,fresh.Item));
    }
    visiting.Remove(item.Key);
  }
  internal async Task<ReleaseBatch> Library(IEnumerable<ModEntry> entries,IProgress<string> progress=null){
    foreach(var item in entries){
      if(!item.Registered||catalog.Find(item.Kind,item.Id)?.File!=item.File)throw new InvalidDataException("请选择当前修订。");
      selected.Add(item.Key,item);
    }
    if(selected.Count==0)throw new InvalidDataException("请先勾选需要升级的已注册对象。");
    foreach(var item in selected.Values){
      progress?.Report("检查旧节点与挂载 · "+item.Name);
      await UpgradeEntry(item);
    }
    return batch;
  }
  internal async Task<ReleaseBatch> Plan(J original){
    var next=original.Copy();batch.Plan=next;
    int index=0;
    foreach(var member in next["team"].AsArray()){
      string at="队员 "+(++index);
      if(member["avatar"] is {} avatar){
        at+=" · "+avatar["name"];
        if(await Latest("actor",avatar,at) is {} newer){
          var target=ReleaseInputs.NewMember(new Obj{["avatar"]=newer.Runtime.Copy()});
          PreserveActor(avatar,target["avatar"],at);Note(at,avatar["revision"].I(),newer);
          member["avatar"]=avatar=target["avatar"].Copy();
        }
        foreach(var (slot,rows) in avatar["traitGroups"].Pairs())await Groups(rows.AsArray(),at+" / "+slot);
      }
      foreach(var (id,old) in member["equipment"].Pairs().ToArray()){
        var gear=old;string path=at+" / "+old["name"];
        if(await Latest(old["kind"].Str(),old,path) is {} newer){
          gear=ReleaseInputs.NewMount(newer.Runtime.Copy());
          Preserve(old,gear,path);Note(path,old["revision"].I(),newer);
          member["equipment"][id]=gear;
        }
        await Groups(gear["modifiers"] as Arr,path);
      }
      int part=0;
      foreach(var piece in RuleBook.List(member,"pieces"))await Groups(piece["modifiers"] as Arr,at+" / 圣遗物 "+(++part));
    }
    var priorActions=EnemyLibrary.OverlayOf(next)?.Copy();
    var priorSettings=next["enemyBehavior"]?.Copy();
    if(next["enemyBlueprint"] is {} enemy){
      if(enemy["source"]==null)Notes.Add("怪物只有程序，保留原快照");
      else{
        var key=new Obj{["id"]=RuleBook.Id(enemy["source"]),["revision"]=enemy["revision"].Copy()};
        if(await Latest("enemy",key,"怪物") is {} newer){
          EnemyLibrary.Bind(next,newer.Item.Data);Note("怪物",key["revision"].I(),newer);
        }
      }
    }
    if(priorActions!=null){
      // Rebinding the stage may reset movement settings. Preserve an active
      // overlay, including a temporarily disabled mode, across the upgrade.
      next["enemyBehavior"]=priorSettings;
      if(priorActions["source"]==null)Notes.Add("行动方案只有程序，保留原快照");
      else{
        var key=new Obj{["id"]=RuleBook.Id(priorActions["source"]),["revision"]=priorActions["revision"].Copy()};
        if(await Latest("enemy",key,"行动方案") is {} newer){
          if(!newer.Item.Data["program"]["overlay"].Yes())throw new InvalidDataException("新修订已改成完整敌人，无法作为独立行动方案升级。");
          var mode=priorSettings["mode"]?.Copy();
          EnemyLibrary.Bind(next,newer.Item.Data);
          if(mode!=null)next["enemyBehavior"]["mode"]=mode;
          Note("行动方案",key["revision"].I(),newer);
        }
      }
    }
    foreach(string kind in new[]{"rules","elementRules"}){
      if(next[kind]?["package"]?["source"] is not {} source)continue;
      if(kind=="elementRules"&&trial?.Item.Kind is "element" or "reaction"){
        var field=trial.Item.Kind=="element"?"elements":"reactions";
        if(source[field] is Arr rows){
          for(int i=0;i<rows.Count;i++)if(RuleBook.Id(rows[i])==trial.Item.Id){
            Note("元素与反应 / "+trial.Item.Name,rows[i]["revision"].I(),trial);
            rows[i]=trial.Item.Source.Copy();
            var replacement=await ReleaseCodec.Compile(catalog.Folder,ElementLibrary.Wrap(ElementLibrary.Set,source),db,true);
            next[kind]["package"]=replacement.Runtime.Copy();break;
          }
        }
      }
      if(await Latest(kind,source,ModCatalog.Label(kind)) is {} newer){
        next[kind]["package"]=newer.Runtime.Copy();Note(ModCatalog.Label(kind),source["revision"].I(),newer);
      }
    }
    await Bridge("check",next);
    return batch;
  }
}
