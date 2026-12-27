namespace Rotation;

partial class MainWin {
  sealed class TopicRelease(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("release","发布与回退","预检 08 混合包，导入一套独立副本，再按批次撤回。所有写入只发生在练习库。",7,l=>new TopicRelease(l),[
      new("preview","预检混合包","对随包示例 08 做预检，核对对象数量和依赖。先不写入。","并存导入会优先复用相同内容。预检会重编译对象，环境提示和编译失败分别列出。","doc/模组迁移与发布/0"),
      new("copies","核对副本编号","选择「导入独立副本」再预检，点一行核对来源与新编号。","独立副本会改写全部对象的编号及包内引用。表中选一项，下方会显示完整编号。","doc/模组迁移与发布/0"),
      new("import","写入练习库","把预检通过的独立副本写入练习库，核对实际登记数量和批次。","按钮只在练习副本上执行。切换模式需重新预检，运行中不能二次提交。","doc/模组迁移与发布/0"),
      new("undo","预览回退","使用刚才的批次预览回退，查看即将从练习库移出的对象。","这一步还不会更改登记。先核对回退项是否都属于刚才的批次。","doc/模组迁移与发布/0"),
      new("commit","确认回退","在练习库执行回退，核对已登记对象数、文件和批次。","这套练习库初始为空。回退后移除练习副本，保留两条批次记录。","doc/模组迁移与发布/0")
    ],["08/mixed.release.json"]);
    // Never accept a directory or a receipt id from a checkpoint. A reopened
    // lesson replays the fixed bundle into its own empty, random directory.
    readonly string folder=PracticeFolder("release");
    string receipt;
    ReleaseBatch batch;
    ReleaseBatch undo;
    ReleaseBundle bundle;
    string SourceFile=>Path.Combine(Root,"examples","08","mixed.release.json");
    int Mode=>Int("mode",0,1,0);
    int Phase=>Int("phase",0,4,0);
    int Live=>Int("count",0,20000,0);
    bool Copied=>Mode==1&&State["strategy"].I(-1)==1&&Objects is {Count:>0}&&Objects.All(o=>o["old"].Str()!=o["new"].Str());
    Arr Objects=>State["changes"] as Arr;
    int Selected=>State["row"].I(-1);
    bool Reviewed=>Copied&&Selected>=0&&Selected<Objects.Count;
    bool Done=>Phase==4&&Live==0&&Flag("removed")&&State["history"].I()==2;
    internal override void Begin(){
      State["hasAxis"]=false;Lab.SetPlan(Sample("08/mixed.release")["example"]["plan"]);
    }
    internal override string Summary()=>Done?
      $"核对 {Objects.Count} 个新编号。按批次回退后，练习库从 {Objects.Count} 项恢复为空，保留导入与回退记录。":"只会把独立副本写入临时练习库。";
    internal override LessonVerdict Evaluate(string step){
      // A learner can operate the whole panel before advancing the step card.
      // Keep evidence from the batch after its controls become read-only.
      bool preview=Phase>=1&&Objects is {Count:>0}&&Flag("checked");
      if(step=="preview"||!preview)return Need(preview,
        Phase>1?"已预检混合包，预检阶段写入 0 项。":"预检通过。练习库没有新增登记。","先预检混合包，检查依赖与运行快照。");
      if(step=="copies"||!Reviewed)return Need(Reviewed,"已核对新编号。全部对象按独立副本重新映射。",
        Mode!=1?"切换到「导入独立副本」。":!Copied?"请重新预检。":"点一行查看来源与副本编号。");
      bool imported=Phase>=2&&!string.IsNullOrEmpty(State["batch"].Str())&&
        (Done||Live==Objects.Count&&State["history"].I()==1);
      if(step=="import"||!imported)return Need(imported,
        $"已按同一批次导入 {Objects.Count} 项。","请将预检后的副本写入练习库。");
      bool reviewed=Phase>=3&&State["undoCount"].I()==Objects.Count;
      if(step=="undo"||!reviewed)return Need(reviewed,
        Done?$"已在回退前核对 {Objects.Count} 项。":"回退将移出 "+Live+" 项，目前尚未改动练习库。","请先预览本批次的回退明细。");
      return Need(Done,Summary(),"确认回退这一批次。");
    }
    sealed class Progress(CancellationToken ct,Action<string> next):IProgress<string>{
      public void Report(string s){ct.ThrowIfCancellationRequested();next(s);}
    }
    async Task Prepare(bool copy,bool remember,CancellationToken ct){
      var progress=new Progress(ct,s=>Tell(s));
      ct.ThrowIfCancellationRequested();
      bundle??=await ReleaseCodec.Open(folder,ReleaseCodec.ReadFile(SourceFile),Lab.Catalog,progress);
      ct.ThrowIfCancellationRequested();
      var local=new ModCatalog(folder);
      Require(!local.Items.Any()&&local.Errors.Count==0,"练习库不为空，请回到检查点再预检。");
      var draft=await ReleasePreview.Import(local,bundle,copy?ReleaseMode.Copy:ReleaseMode.Parallel,Lab.Catalog,progress);
      ct.ThrowIfCancellationRequested();
      Require(!bundle.Replay&&draft.Resolved.Count==bundle.Assets.Count&&draft.Edits.Count>0&&
        draft.Edits.All(e=>e.Before==null&&e.After!=null&&!File.Exists(e.File)&&Inside(e.File)),"练习预检没有得到完整的新增清单。");
      if(copy)Require(draft.Resolved.All(pair=>pair.Key.Id!=pair.Value.Key.Id),"有对象没有分配新编号，已停止。");
      Require(!new ModCatalog(folder).Items.Any(),"预检产生了意外登记。");
      var changes=new Arr();
      foreach(var (key,next) in draft.Resolved){
        var original=bundle.Assets[key].Item;
        changes.Add(new Obj{["kind"]=original.Type,["name"]=original.Name,["old"]=key.Id,["new"]=next.Key.Id});
      }
      batch=draft;
      State["changes"]=changes;State["checked"]=true;State["strategy"]=copy?1:0;
      State["types"]=draft.Resolved.Keys.Select(k=>k.Kind).Distinct().Count();
      State["roots"]=bundle.Document["roots"].AsArray().Count;
      State["messages"]=string.Join("　",bundle.Notes.Take(3));
      if(!remember)State.Remove("row");
    }
    bool Inside(string path)=>Path.GetFullPath(path).StartsWith(Path.GetFullPath(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    async Task Preview(CancellationToken ct){
      if(Phase>1){Tell(Done?"本批已回退。可从课程目录重新练习。":"库中已有独立副本，请先回退或重开本课。",true);return;}
      await Prepare(Mode==1,false,ct);
      State["phase"]=1;
      Redraw();Lab.Changed();
      Tell($"预检完成。{Objects.Count} 项，{State["types"]} 种对象。写入 0 项。");
    }
    void Write(CancellationToken ct){
      ct.ThrowIfCancellationRequested();
      Require(batch!=null&&Copied&&batch.Edits.All(e=>Inside(e.File)&&e.Before==null),"请先核对独立副本清单。");
      receipt=ReleaseStore.Commit(folder,batch);
      var local=new ModCatalog(folder);
      var records=ReleaseStore.History(folder).ToList();
      Require(local.Errors.Count==0&&local.Items.Count(x=>x.Registered)==batch.Edits.Count&&
          batch.Resolved.Values.All(x=>local.Find(x.Key.Kind,x.Key.Id,x.Key.Revision)!=null)&&records.Count==1&&records[0].Id==receipt,
        "本批次的预期对象与实际登记不一致。");
      State["count"]=local.Items.Count(x=>x.Registered);State["history"]=records.Count;
      State["batch"]=receipt[..Math.Min(10,receipt.Length)];
    }
    async Task Import(CancellationToken ct){
      if(Phase!=1||!Reviewed){Tell(Phase>1?"副本已经提交过。":"请先按独立副本预检并点一行核对新编号。",true);return;}
      if(batch==null)await Prepare(true,true,ct);
      Write(ct);State["phase"]=2;Redraw();Lab.Changed();Tell("已提交独立副本。可以在练习库里预览回退。");
    }
    async Task PrepareUndo(CancellationToken ct){
      if(receipt==null){await Prepare(true,true,ct);Write(ct);}
      ct.ThrowIfCancellationRequested();
      undo=ReleaseStore.Undo(folder,receipt);
      var paths=batch.Edits.Select(e=>e.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
      Require(undo.Reverts==receipt&&undo.Edits.Count==Live&&undo.Edits.All(e=>Inside(e.File)&&File.Exists(e.File)
        &&paths.Contains(e.File)&&e.Before!=null&&e.After==null),"回退范围与本次独立副本不一致。");
      State["undoCount"]=undo.Edits.Count;
    }
    async Task PreviewUndo(CancellationToken ct){
      if(Phase!=2){Tell("请先完成一次副本导入。",true);return;}
      await PrepareUndo(ct);
      State["phase"]=3;Redraw();Lab.Changed();Tell("检查完成。副本仍在练习库中，请确认范围后再回退。");
    }
    async Task Rollback(CancellationToken ct){
      if(Phase!=3){Tell("请先用本批次预览回退。",true);return;}
      if(undo==null)await PrepareUndo(ct);
      ct.ThrowIfCancellationRequested();
      string back=ReleaseStore.Commit(folder,undo);
      var latest=new ModCatalog(folder);
      var history=ReleaseStore.History(folder).ToList();
      Require(latest.Errors.Count==0&&!latest.Items.Any(x=>x.Registered||x.State==ModState.Draft)&&batch.Edits.All(e=>!File.Exists(e.File))&&
        history.Count==2&&history[0].Id==back&&history[0].Reverts==receipt,$"练习库回退核验失败，现有对象 {latest.Items.Count}，批次 {history.Count}，诊断 {string.Join("、",latest.Errors)}");
      State["removed"]=true;State["history"]=history.Count;State["count"]=0;State["phase"]=4;
      Redraw();Lab.Changed();Tell(Summary());
    }
    protected override UIElement Draw(){
      var mode=Choice("mode","练习库的导入方式",["并存导入","导入独立副本"],0,()=>{
        batch=null;
        State.Remove("changes");State.Remove("row");State.Remove("messages");State.Remove("checked");State["phase"]=0;
        Tell("导入方式已变化，请重新预检。");Redraw();
      },151);
      mode.IsEnabled=Phase<2;
      var table=Anchor("assets",Accessible(Table(("类型","Kind",98),("源对象","Object",0),("原编号末位","From",108),("新编号末位","To",108),("状态","Status",81)),"混合包导入或回退清单"));
      table.Height=264;table.SelectionUnit=DataGridSelectionUnit.FullRow;
      var caption=Para("",Dim);
      string status=Phase switch{1=>Mode==1?"新副本":"新增",2=>"已登记",3=>"将移出",4=>"已移出",_=>""};
      if(Objects!=null){
        static string Tail(string s)=>s.Length>9?"…"+s[^8..]:s;
        table.ItemsSource=Objects.Select(o=>new{Kind=o["kind"].Str(),Object=o["name"].Str(),From=Tail(o["old"].Str()),
          To=Tail(o["new"].Str()),Status=status}).ToList();
        void Select(int n){
          if(!Lab.Active||Objects==null||n<0||n>=Objects.Count)return;
          caption.Text="原编号　"+Objects[n]["old"]+"\n新编号　"+Objects[n]["new"];
        }
        if(Selected>=0&&Selected<Objects.Count){table.SelectedIndex=Selected;Select(Selected);}
        else caption.Text="点任意一行对照完整编号。";
        table.SelectionChanged+=(_,_)=>{
          if(!Lab.Active||table.SelectedIndex<0||Objects==null)return;
          State["row"]=table.SelectedIndex;Select(table.SelectedIndex);Lab.Changed();
        };
      }
      string detail=Phase==0?"未预检":$"{State["types"]} 种　{Objects.Count} 项　·　{State["roots"]} 个入口";
      if(Phase>=2)detail+="　·　批次 "+State["batch"];
      var message=State["messages"].Str();
      var actions=Wrap(Job("import","写入练习库",Import,Phase==1&&Mode==1),
        Job("undo","预览回退",PreviewUndo,Phase==2),Job("commit","确认回退本批",Rollback,Phase==3));
      var saved=Phase is >=1 and <=3&&batch==null;
      var screen=Col(Heading("08  ·  混合包","临时练习库　·　退出练习后丢弃。回退只针对这里的副本。"),
        Wrap(Anchor("copies",mode),Job("preview","预检混合包",Preview,Phase<2),T(detail,Dim)),
        Wrap(T($"当前登记  {Live}　　批次记录  {State["history"].I()}",Green,14,true),
          T(Phase==3?"本次回退将移出 "+State["undoCount"]+" 项。":Phase==4?"已恢复至初始空库。":"",Gold)),
        actions,table,caption);
      if(message.Length>0)screen.Children.Add(Para(message,Gold));
      if(saved)screen.Children.Add(Para("已打开上次检查点。继续操作时将用同一示例重建空白练习库，独立编号和临时批次会重新分配。",Dim));
      return Scroll(screen);
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      if(Evaluate(step).Done)return;
      if(step=="preview"||Phase==0)await Preview(ct);
      if(step=="preview")return;
      if(Phase<2){
        if(!Copied){State["mode"]=1;await Preview(ct);}
        ((DataGrid)Lab.Find("assets")).SelectedIndex=0;
      }
      if(step=="copies")return;
      if(Phase==1)await Import(ct);
      if(step=="import")return;
      if(Phase==2)await PreviewUndo(ct);
      if(step=="undo")return;
      await Rollback(ct);
    }
    internal override Task Verify(CancellationToken ct){
      Require(Done&&batch!=null&&batch.Edits.All(e=>Inside(e.File)&&!File.Exists(e.File)),"练习回退未完成。");
      Require(ReleaseStore.History(folder).First().Reverts==receipt,"回退批次不匹配。");
      var incoming=ReleaseCodec.ReadFile(SourceFile);
      Require(J.DeepEquals(bundle.Document,incoming),"练习过程中原样例被更改。");
      incoming["mode"]="replay";
      bool rejected=false;
      try{ReleaseCodec.VerifySeal(incoming);}catch(InvalidDataException){rejected=true;}
      Require(rejected,"篡改的发布包不应通过预检。");
      return Task.CompletedTask;
    }
  }
}
