namespace Rotation;

enum ReleaseMode { Parallel, Copy, Upgrade }

static class ReleasePreview {
  internal static async Task<ReleaseBatch> Import(ModCatalog local,ReleaseBundle incoming,ReleaseMode mode,J db,IProgress<string> progress=null){
    var batch=new ReleaseBatch(mode switch{
      ReleaseMode.Upgrade=>"按编号升级",ReleaseMode.Copy=>"导入独立副本",_=>"并存导入"
    },[],[],[..incoming.Notes],incoming.Original?.Copy());
    foreach(var draft in incoming.Drafts){
      if(File.Exists(draft.File))throw new InvalidDataException("同编号的草稿已经保存，请重新预检。");
      batch.Edits.Add(new(null,draft));batch.Notes.Add("草稿  "+draft.Name);
    }
    if(incoming.Assets.Count==0){batch.Plan=incoming.Plan.Copy();return batch;}
    var assets=incoming.Assets;
    var order=ReleaseCodec.ValidateClosure(assets,incoming.Document["roots"].AsArray().Select(ReleaseKey.Read));
    var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var latest=assets.Keys.GroupBy(k=>(k.Kind,k.Id)).ToDictionary(g=>g.Key,g=>g.Max(k=>k.Revision));
    var home=local.Folder;
    bool remapped=false;
    foreach(var key in order){
      var source=assets[key];var body=remapped?source.Item.Data.Copy():source.Item.Data;
      var entry=ReleaseCodec.Describe(home,body);
      progress?.Report("检查冲突 "+(batch.Resolved.Count+1)+" / "+assets.Count+"   "+entry.Name);
      if(remapped)ReleaseLinks.Definition(entry,batch.Resolved);
      var exact=local.Find(key.Kind,key.Id,key.Revision);
      var live=local.Find(key.Kind,key.Id);
      var disk=local.Items.FirstOrDefault(x=>x.Registered&&x.File.Equals(entry.File,StringComparison.OrdinalIgnoreCase));
      var family=local.Items.Where(x=>x.Key==entry.Key&&x.State!=ModState.Draft).ToList();
      string label=entry.Type+" · "+entry.Name+" "+entry.Version;
      if(mode!=ReleaseMode.Copy&&exact?.Registered==true&&J.DeepEquals(ReleaseCodec.Portable(exact),body)){
        batch.Reads.Add(exact);
        batch.Resolved.Add(key,new(exact,source.Runtime));
        batch.Notes.Add("复用  "+label+(exact.State==ModState.Disabled?"（保留停用）":""));continue;
      }
      if(disk==null&&File.Exists(entry.File))throw new InvalidDataException(label+" 的目标文件存在但无法识别。请先修复此文件。");
      bool duplicate=paths.Contains(entry.File);
      bool reserved=local.Items.Any(x=>x.State==ModState.Draft&&x.Key==entry.Key);
      bool conflict=disk!=null||duplicate||family.Count>0||reserved;
      if(!conflict&&mode!=ReleaseMode.Copy&&!remapped){
        paths.Add(entry.File);
        batch.Notes.Add("新增  "+label);
        batch.Edits.Add(new(null,entry));
        batch.Resolved.Add(key,new(entry,source.Runtime));
        continue;
      }
      if(!remapped){body=body.Copy();entry=ReleaseCodec.Describe(home,body);}
      bool fork=mode==ReleaseMode.Copy||conflict&&mode==ReleaseMode.Parallel;
      ModEntry before=null;
      if(mode==ReleaseMode.Upgrade&&conflict){
        if(disk!=null&&disk.Key!=entry.Key)throw new InvalidDataException(label+" 与另一类型或大小写不同的对象共用了文件名。请选择并存。");
        if(duplicate||latest[(key.Kind,key.Id)]!=key.Revision||live==null)fork=true;
        else{
          int last=family.Max(x=>x.Revision);
          int rev=Math.Max(checked(last+1),key.Revision);
          if(entry.Kind=="rules"){
            // Rules have an immutable file per revision. Never rewrite a
            // published rule file, even on an explicit upgrade.
            batch.Reads.Add(live);
          }else before=live;
          ReleaseLinks.Assign(entry,key with{Revision=rev});
          if(live.State==ModState.Disabled)body["enabled"]=false;
          batch.Notes.Add("升级  "+label+"   本机 "+live.Version+" → v"+rev+"，旧方案不自动改绑");
          if(reserved)batch.Notes.Add(entry.Name+" 有同编号草稿，保留草稿内容。");
        }
      }
      if(fork){
        var copy=new ReleaseKey(key.Kind,ReleaseLinks.Fresh(key.Kind),1);
        ReleaseLinks.Assign(entry,copy);
        batch.Notes.Add("另存副本  "+label+"   "+key.Id+" → "+copy.Id);
      }else if(!conflict)batch.Notes.Add("新增  "+label);
      var next=J.DeepEquals(source.Item.Data,body)
        ?new Released(ReleaseCodec.Describe(home,body),source.Runtime.Copy())
        :await ReleaseCodec.Compile(home,body,db,true);
      if(!paths.Add(next.Item.File)||before==null&&File.Exists(next.Item.File))
        throw new InvalidDataException(label+" 的新文件名与已有对象冲突，请刷新后再试。");
      if(before!=null&&entry.Equipment){
        var previous=await ReleaseCodec.Compile(home,before.Data.Copy(),db);
        var preview=next.Runtime.Copy();
        try{ReleaseInputs.Merge(previous.Runtime,preview,label,batch.Notes);}
        catch(InvalidDataException e){batch.Notes.Add("接口变化 · "+e.Message);}
      }
      batch.Edits.Add(new(before,next.Item));
      batch.Resolved.Add(key,next);
      remapped|=next.Key!=key;
    }
    var resolved=batch.Resolved.Values.ToDictionary(x=>x.Key);
    ReleaseCodec.ValidateClosure(resolved,resolved.Keys);
    batch.Plan=ReleaseLinks.Example(incoming.Plan,batch.Resolved,assets,batch.Notes);
    if(batch.Plan!=null)await Bridge("check",batch.Plan);
    return batch;
  }
}
