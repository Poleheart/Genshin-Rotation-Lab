namespace Rotation;

partial class MainWin {
  sealed partial class ReleaseDesk {
    static IEnumerable<string> Summary(ReleaseBundle bundle){
      if(bundle.Plan!=null){
        yield return "示例排轴    "+bundle.Plan["title"];
        yield return bundle.Plan["duration"]+" 秒    种子 "+bundle.Proof["seed"]+"    样本 1    每秒伤害 "+F(bundle.Proof["dps"].D(),2);
        yield return "";
      }
      if(bundle.Document!=null){
        var roots=bundle.Document["roots"].AsArray().Select(ReleaseKey.Read).ToHashSet();
        foreach(var row in bundle.Document["assets"].AsArray().OrderByDescending(o=>roots.Contains(ReleaseKey.Read(o)))){
          var key=ReleaseKey.Read(row);
          yield return (roots.Contains(key)?"对象":"依赖")+"    "+ModCatalog.Label(key.Kind)+"    "+row["name"]+"    v"+key.Revision;
          yield return "    "+key.Id+"    ·    "+row["sha256"].Str()[..12];
          foreach(var child in row["dependencies"].AsArray())
            yield return "    ↳ "+child["at"]+"    v"+child["revision"]+(child["snapshotOnly"].Yes()?"   仅快照":"");
        }
        yield return "";yield return "引擎    "+bundle.Document["environment"]["engine"];
        yield return "包摘要    "+bundle.Document["sha256"];
      }
    }
    async Task ExportPreview(){
      var selected=Selection();
      var groups=onlyReplay?[]:ReleaseVolume.Divide(selected);
      if(groups.Count>1||compressed&&groups.Count>0){
        var sample=withPlan?w.plan.Copy():null;
        var parts=groups.Select((group,index)=>"第 "+(index+1)+" 卷    "+group.Count+" 项    "+group[0].Name+" ～ "+group[^1].Name);
        Present("分卷发布",selected.Count+" 个对象    ·    "+groups.Count+" 卷    ·    "+(sample==null?"未附带排轴":"第一卷含示例排轴"),
          new[]{"将依次编译并校验各卷。只有所有分卷都成功读回才会写入最终文件。","每卷都可单独导入。",""}.Concat(parts));
        actions.Children.Add(TaskButton("保存分卷包",async ()=>{
          var d=new Microsoft.Win32.SaveFileDialog{Filter="模组分卷压缩包|*.zip",FileName="模组合集.zip"};
          if(d.ShowDialog(View)!=true){Hint("已取消保存。");return;}
          VerifyDestination(d.FileName);
          var output=await Prepare(progress=>ReleaseVolume.Write(d.FileName,library,groups,sample,w.db,progress),true);
          Hint("已保存 "+output.Caption+"    "+d.FileName);
        },true));
        Hint("较大的选择会自动分卷。每卷含独立依赖，整包导入时按编号和修订去重。");
        return;
      }
      var bundle=await Prepare(progress=>ReleaseCodec.Build(library,selected,withPlan||onlyReplay?w.plan:null,onlyReplay,w.db,progress));
      var lines=bundle.Notes.Concat(Summary(bundle));
      Present(onlyReplay?"回放包可保存":"发布清单已就绪",
        bundle.Assets.Count+" 个对象及依赖   ·   "+(bundle.Plan!=null?"含示例排轴":"未附带排轴")+"   ·   "+bundle.Notes.Count+" 条提示",lines,bundle.Notes.Count!=0);
      actions.Children.Add(TaskButton(onlyReplay?"保存回放包":"保存发布包",async ()=>{
        var d=new Microsoft.Win32.SaveFileDialog{Filter="模组包|*.json",FileName=onlyReplay?"排轴.replay.json":"模组.release.json"};
        if(d.ShowDialog(View)!=true){Hint("已取消保存。");return;}
        await SaveBundle(d.FileName,bundle);Hint("已保存至 "+d.FileName);
      },true));
      if(bundle.Plan!=null)actions.Children.Add(Btn("回放明细",()=>Play(bundle.Plan)));
      Hint("请核对清单，再选择保存位置。");
    }
    static void VerifyDestination(string path){
      string full=Path.GetFullPath(path);
      string local=Path.GetRelativePath(Home,full);
      if(!Path.IsPathRooted(local)&&!local.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal))
        throw new InvalidDataException("请导出到本机模组库之外的目录。");
    }
    internal static async Task SaveBundle(string path,ReleaseBundle bundle){
      string full=Path.GetFullPath(path);VerifyDestination(full);
      var body=bundle.Document.ToJsonString(Pretty);
      string tmp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
      try{
        await File.WriteAllTextAsync(tmp,body);
        await Task.Run(()=>ReleaseCodec.VerifySeal(ReleaseCodec.ReadFile(tmp)));
        File.Move(tmp,full,true);
      }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    void ImportPage(){
      var file=Para(filename==""?"尚未选择文件":filename,White);
      var policy=Col(T("同编号的对象",Blue,13,true));
      var tags=new[]{"并存    复用相同内容，冲突项另存","全部导入为独立副本","按编号升级    保留原修订"};
      for(int i=0;i<tags.Length;i++){
        int choice=i;
        var radio=new RadioButton{Content=tags[i],Foreground=B(White),IsChecked=i==(int)mode,Margin=M(7,8),GroupName="policy"};
        radio.Checked+=(_,_)=>{mode=(ReleaseMode)choice;Ready();if(incoming!=null)Start(PreviewImport);};
        policy.Children.Add(radio);
      }
      var menu=Col(T("模组与排轴",Blue,14,true),file,Wrap(Btn("选择文件…",()=>{
        var d=new Microsoft.Win32.OpenFileDialog{Filter="模组包、源图与排轴|*.json;*.zip"};
        if(d.ShowDialog(View)==true)Start(()=>LoadBundle(d.FileName));
      },true),TaskButton("重新预检",PreviewImport)),Block(policy,Bar,8),
        Para("并存时，引用会指向本次导入的副本。已保存的排轴仍使用原来的快照。"),
        Para("仅回放包可以重新试算和查看明细，不会注册对象。"));
      if(volume!=null){
        var options=volume.Parts.Select((x,i)=>"第 "+(i+1)+" 卷    "+x["label"]+"   ("+x["count"]+")").Prepend("全部分卷   ·   "+volume.Caption);
        var pick=Pick(options,volumeIndex+1,i=>{volumeIndex=i-1;incoming=null;Ready();Hint("已切换分卷，请重新预检。");});
        pick.Tag="选择分卷";
        menu.Children.Insert(2,Col(T("选择分卷",Blue,13,true),pick));
      }
      body.Child=Block(Scroll(menu),PanelBg,14);
    }
    void ShowVolumes(){
      Present("分卷清单",volume.Caption,volume.Parts.Select((x,i)=>"第 "+(i+1)+" 卷    "+x["label"]+"    "+x["count"]+" 项"));
      actions.Children.Add(TaskButton("预检所选分卷",PreviewImport,true));
      Hint("请选择一卷或完整压缩包。");
    }
    internal async Task LoadBundle(string path,J confirmed=null){
      incoming=null;filename=path;volume=null;volumeIndex=-1;
      if(Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase)){
        volume=await Task.Run(()=>ReleaseVolume.Inspect(path));
        Change(1);
        ShowVolumes();
        return;
      }
      Change(1);
      var doc=confirmed??await Task.Run(()=>ReleaseCodec.ReadFile(path));
      incoming=await Prepare(progress=>ReleaseCodec.Open(Home,doc,w.db,progress));
      await PreviewImport();
    }
    async Task PreviewImport(){
      if(incoming==null&&volume!=null)incoming=await Prepare(progress=>volume.Load(volumeIndex,Home,w.db,progress,rememberActors:true));
      if(incoming==null&&filename!=""&&volume==null){await LoadBundle(filename);return;}
      if(incoming==null)throw new InvalidOperationException("请先选择一份发布包或旧文件。");
      var batch=await Prepare(progress=>ReleasePreview.Import(new ModCatalog(Home,w.plan),incoming,mode,w.db,progress));
      Present(incoming.Replay?"只读回放":"导入预检完成",
        "写入 "+batch.Edits.Count+" 项    复用 "+batch.Reads.Count+" 项"+(incoming.Plan==null?"":"    有示例排轴"),
        batch.Notes.Concat([""]).Concat(Summary(incoming)),incoming.Notes.Count!=0);
      if(batch.Edits.Count>0)actions.Children.Add(TaskButton("确认导入",()=>Commit(batch),true));
      ExampleButtons(batch);
      Hint(batch.Edits.Count==0?"此次预检没有待写入的对象。":"尚未写入模组库。请核对对象编号和修订。");
    }
    void ExampleButtons(ReleaseBatch batch){
      if(batch.Plan==null||incoming==null)return;
      var proof=incoming.Proof;var example=batch.Plan;
      actions.Children.Add(TaskButton("试算对照",async ()=>{
        var output=await ReleaseCodec.Proof(example);
        headline.Text=ReleaseCodec.Difference(proof,output);
        headline.Foreground=B(ReleaseCodec.FirstDifference(proof,output)>=0?Gold:Green);
        Hint("按包内种子重新试算。当前排轴未改变。");
      }));
      actions.Children.Add(Btn("回放明细",()=>Play(example)));
      if(!incoming.Replay)actions.Children.Add(TaskButton("预览换用示例",async ()=>{
        var revision=await ReleaseRevision.Compare("载入示例",w.plan,batch);
        ShowRevision(revision);
      }));
    }
    internal int ImportedActorsReused{get;private set;}
    async Task Commit(ReleaseBatch batch,WorkMod patch=null){
      if(patch!=null){
        WorkRequire(patch.Revision==w.planRevision&&patch.Batch==batch,"方案已改变，请再次检查引用。","revision_conflict");
        w.CheckModSources(patch,new ModCatalog(Home,w.plan));
      }
      var id=await Task.Run(()=>ReleaseStore.Commit(Home,batch));
      var note=id==""?"未更改本机库。":"已写入 "+batch.Edits.Count+" 项    批次 "+id[..8]+"    可在「记录与回退」中撤回。";
      string warning=null;
      try{
        var checkedActors=page==1&&patch==null?incoming?.VerifiedActors:null;
        if(checkedActors!=null)incoming.VerifiedActors=null;
        ImportedActorsReused=0;
        await w.RefreshPublishedObjects(checkedActors);
        ImportedActorsReused=checkedActors?.Hits??0;
        if(w.blueprints?.File is {} file&&!w.blueprints.Dirty&&batch.Edits.Any(x=>x.File==file)){
          if(File.Exists(file))w.blueprints.Load(file);else w.blueprints.DetachDraft();
        }
      }catch(Exception e){warning="批次已提交，请重新刷新模组库。"+e.Message;}
      chosen.Clear();Change(page);
      Present(batch.Title+"已完成",warning??note,batch.Notes,warning!=null);
      if(page==1)ExampleButtons(batch);
      Hint("已保留当前排轴和最近一次模拟结果。");
    }
    async Task UpgradeLibrary(){
      var entries=Selection();
      var batch=await Prepare(progress=>new ReleaseUpgrade(library,w.db,reset).Library(entries,progress));
      Present("源图升级预检",batch.Edits.Count+" 个新修订    "+batch.Reads.Count+" 个已核对对象",batch.Notes);
      if(batch.Edits.Count>0)actions.Children.Add(TaskButton("确认升级",()=>Commit(batch),true));
      Hint("这里只更新模组库。排轴需单独检查并应用。");
    }
    async Task UpgradePlan(){
      var preview=await new ReleaseUpgrade(new ModCatalog(Home,w.plan),w.db,reset).Plan(w.plan);
      if(J.DeepEquals(w.plan,preview.Plan)){
        Present("当前排轴无需升级","未找到可以更新的已启用修订。",preview.Notes);
        Hint("保留原队伍和计算快照。");return;
      }
      Hint("正在用固定种子逐帧对照两份方案…");
      ShowRevision(await ReleaseRevision.Compare("升级当前排轴",w.plan,preview));
    }
    void ShowRevision(ReleaseRevision revision){
      Present(revision.Title,revision.Diff,revision.Notes.Concat(["","原方案    "+revision.Before["title"],"新方案    "+revision.After["title"],
        "应用后可以在「记录与回退」中恢复原方案。"]));
      actions.Children.Add(TaskButton("应用并保留原方案",()=>ApplyRevision(revision),true));
      actions.Children.Add(Btn("回放明细",()=>Play(revision.After)));
      Hint("当前排轴未改变。");
    }
    async Task ApplyRevision(ReleaseRevision revision){
      revision.Check(Home,w.plan);
      if(w.busy)throw new InvalidOperationException("请等待当前模拟结束。");
      var candidate=revision.After.Copy();
      await Bridge("check",candidate);
      var data=await Bridge("run",candidate,new Obj{["series"]=true,["spatial"]=true});
      if(w.busy)throw new InvalidOperationException("当前排轴正在模拟。");
      using(ReleaseStore.Enter()){
        revision.Check(Home,w.plan);
        revision.Save(Home);
      }
      w.plan=candidate;w.zone=1;w.Mark();w.Reload();w.actual=candidate.Copy();w.result=data;w.BindReport();w.dirty=false;
      foreach(var pane in w.EnemyPanes())pane.Paint();
      w.RuleResult?.Invoke();w.RefreshMods();
      Change(page);Present("排轴已更新",revision.Diff,revision.Notes);
      Hint("原方案已保存，可在「记录与回退」中恢复。");
    }
  }
}
