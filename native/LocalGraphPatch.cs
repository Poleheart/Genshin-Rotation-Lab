namespace Rotation;

sealed partial class ModCatalog {
  // The practice catalog never opens registered files, even if the same
  // character is installed and has since been edited on this computer.
  internal ModCatalog(string folder,IEnumerable<ModEntry> detached){
    Folder=folder;
    Items.AddRange(detached);
    foreach(var entry in Items)Index(entry);
  }
}

partial class MainWin {
  const string GraphPatchFormat="genshin-rotation/graph-patch";
  static string PatchExercise=>Path.Combine(Root,"examples","模组管理","两处范围调整练习.json");
  static Obj ReadPatch(string path){
    using var file=File.OpenRead(path);
    if(file.Length>1_048_576)throw new InvalidDataException("局部修订文件超过 1 MB，请按对象拆分。");
    using var reader=new StreamReader(file,Encoding.UTF8);
    var patch=J.Parse(reader.ReadToEnd()) as Obj;
    WorkCheck(patch,WorkString("format","文件类型",64,true,[GraphPatchFormat]),WorkInt("version","格式版本",1,1,true),
      WorkBool("practice","只读练习",true),WorkListArg("objects","修订对象",1,12,true));
    return patch;
  }
  static Obj PatchRequest(ModCatalog catalog,Obj patch){
    var changes=new Arr();
    foreach(var raw in patch["objects"].AsArray()){
      var row=raw as Obj;
      WorkCheck(row,WorkString("kind","对象类型",32,true),WorkString("id","对象编号",128,true),
        WorkInt("revision","对象修订",1,int.MaxValue-1,true),WorkString("sha256","原始内容摘要",64,true),
        WorkListArg("steps","步骤",1,64,true));
      var key=ReleaseKey.Read(row);
      var basis=catalog.Find(key.Kind,key.Id);
      WorkRequire(basis!=null,"找不到已注册对象  "+key,"catalog_conflict");
      WorkRequire(basis.Revision==key.Revision&&ReleaseCodec.Digest(basis.Data)==row["sha256"].Str(),
        basis.Name+" 的修订或内容已经改变，请对照当前版本重新生成修订。","catalog_conflict");
      foreach(var rawStep in row["steps"].AsArray()){
        var step=rawStep as Obj;
        WorkCheck(step,WorkString("op","操作",16,true,["graph"]),WorkString("slot","挂载位",64),
          WorkListArg("commands","图命令",1,64,true));
        foreach(var c in step["commands"].AsArray())
          WorkRequire(c is Obj cmd&&cmd["op"].Str() is "set_port" or "show_port" or "rewire",
            "局部修订只接收端口值、端口显隐和连线端点的调整。");
      }
      changes.Add(new Obj{["entryId"]=ModTicket(basis),["steps"]=row["steps"].Copy()});
    }
    return new Obj{["objects"]=changes};
  }
  async Task<WorkMod> PreviewPatch(Obj patch,CancellationToken token){
    bool practice=patch["practice"].Yes();
    var catalog=practice?new ModCatalog(Home,RevisionStudy.Example("启玄")["assets"].AsArray()
      .Select(a=>ReleaseCodec.Describe(Home,a["definition"].Copy()))):new ModCatalog(Home,plan);
    token.ThrowIfCancellationRequested();
    var batch=await BuildWorkBatch(catalog,PatchRequest(catalog,patch),token,local:true);
    if(!practice)CheckModSources(batch,new ModCatalog(Home,plan));
    return batch;
  }
  sealed partial class ReleaseDesk {
    void PatchPage(){
      var intro=Col(T("调整现有蓝图",White,16,true),Para("先核对原图编号、修订和内容，再对副本执行局部改动。"),
        Wrap(Btn("打开局部修订文件…",()=>{
          var dialog=new Microsoft.Win32.OpenFileDialog{Filter="局部修订清单|*.json"};
          if(dialog.ShowDialog(View)==true)Start(()=>LoadPatch(dialog.FileName));
        },true)),T("练习  ·  7.4 角色包",Green,15,true),
        Para("12 人里只改两处范围，如何确认另一处同名节点没有变化？"),
        Wrap(TaskButton("试一试  ·  青枰和萍末",()=>LoadPatch(PatchExercise,true))),
        Para("练习直接使用随附的 7.4 V2 示例，关闭预览即可结束。无需导入角色。"));
      body.Child=Block(Scroll(intro),PanelBg,13);
      Present("修订前检查","可修改单个端口的值、显隐或连线。",
        ["先打开一份局部修订清单，或使用左侧示例。","",
         "① 从已登记的对象中核对版本和内容。","② 按照依赖顺序编译所有改动。","③ 查看每一处改动的节点、原值和新值。","",
         "写入前可随时放弃。正式批次可以从「记录与回退」中撤回。"]);
      Hint("局部修订保留对象编号。当前排轴仍使用原来的快照。");
    }
    internal async Task LoadPatch(string filename,bool exercise=false){
      var doc=ReadPatch(filename);
      bool practice=doc["practice"].Yes();
      WorkRequire(!exercise||practice,"练习清单必须为只读。");
      using var source=new CancellationTokenSource();
      pending=source;cancel.Visibility=Visibility.Visible;cancel.IsEnabled=true;
      WorkMod patch;
      try{
        patch=await w.PreviewPatch(doc,source.Token);
        source.Token.ThrowIfCancellationRequested();
      }finally{pending=null;cancel.Visibility=Visibility.Collapsed;}
      string footer=practice?"只读练习。两处范围都是示意值，关闭后不会写入。":"核对改动后，返回「局部修订」选择写入或放弃。";
      var notes=patch.Batch.Notes.Concat(["","改动摘录"]).Concat(patch.Pages.Rows
        .Where(x=>x.Node!="").Take(10).Select(x=>x.Caption+"  ·  "+x.SlotTitle+"  ·  "+x.Property+"    "+x.Old+" → "+x.New));
      Present(practice?"练习  /  两处范围调整":"待确认  /  "+Path.GetFileName(filename),
        $"{patch.Bases.Count} 个对象   ·   {patch.Pages.Rows.Count} 处改动   ·   {patch.Review["references"]["useCount"]} 处引用",notes);
      actions.Children.Add(Btn("逐项核对",()=>w.ReviewWindow(View,patch.Pages,patch.Review,footer).ShowDialog(),true));
      if(!practice)actions.Children.Add(TaskButton("确认写入 "+patch.Bases.Count+" 个对象",()=>Commit(patch.Batch,patch)));
      actions.Children.Add(Btn(practice?"结束练习":"放弃",PatchPage));
      Hint(footer);
    }
  }
}
