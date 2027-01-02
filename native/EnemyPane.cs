namespace Rotation;

partial class MainWin {
  EnemyLibrary enemyBook;
  EnemyLibrary EnemyBook=>enemyBook??=new(Path.Combine(Home,"enemies"));
  void OpenEnemyEditor()=>OpenEditorWorkspace("怪物工坊");
  void EnemyChanged(){
    Mark();Sidebar();
    foreach(var opt in Optimizers())opt.RefreshPlan();
    foreach(var pane in EnemyPanes())pane.Paint();
  }
  IEnumerable<EnemyPane> EnemyPanes()=>workspace.Leaves().Select(a=>a.Live?.Content).OfType<EnemyPane>();

  sealed partial class EnemyPane:Border {
    readonly MainWin w;
    readonly EnemyLibrary library;
    BlueprintPane editor;
    internal BlueprintPane Editor=>editor??=new(w,session,false,new WorkspaceCamera());
    readonly TextBlock state=T("",Dim,12);
    readonly TextBlock message=T("",Dim,12);
    readonly Button apply,back,edit,register;
    readonly Border body=new();
    BlueprintDoc doc=>library.Session.Doc;
    BlueprintSession session=>library.Session;
    bool running;
    bool Editing=>editor!=null&&body.Child==editor;
    Window Owner=>Window.GetWindow(this)??w;
    public EnemyPane(MainWin main){
      w=main;library=main.EnemyBook;
      back=Btn("返回列表",()=>Safe(BackToList),false,"返回怪物列表并保留本机草稿。没有选中节点时也可按 Esc。");
      edit=Btn("编辑蓝图",()=>Safe(EditSelection),false,"打开选中怪物的阶段和行动节点。双击列表行或按 Enter 也可以打开。");
      register=Btn("注册",()=>Safe(Register),false,"保存到本机怪物库。排轴中的已用版本保持不变。   Ctrl+S");
      apply=Btn("应用并模拟",async()=>await Run(),true,"把所选版本带入当前排轴并重新模拟。无需先注册。");
      ToolTipService.SetShowOnDisabled(apply,true);
      var menus=w.LibraryMenus("monsters",
        ("文件",[
          new("导入怪物包",()=>Safe(Import),"导入含源图和编译结果的怪物包。同编号会另存为副本。",()=>!running),
          new("导出怪物包",()=>Safe(Export),"校验所选版本并导出 .enemy.json，可在其他设备导入。",HasSelection),
          null,new("刷新",()=>Safe(ReloadList),"重新读取本机草稿和已注册的怪物。",()=>!Editing&&!running)]),
        ("新建",[
          new("新建怪物",()=>Safe(()=>Create(EnemyGraph.Template("empty"))),"从生命值节点开始，配置阶段、护盾和行动。",()=>!running),
          new("新建遭遇",()=>Safe(()=>Create(SceneGraph.Empty())),"从主目标开始，添加分身、增援、位置和计时条件。",()=>!running),
          new("从当前敌人复制行动",CopyActions,"复制当前目标的招式和决策，调整后可单独应用。",()=>!running),
          null,new("从模板新建",()=>Safe(ChooseTemplate),"按名称或机制查找阶段、行动和多目标遭遇模板。",()=>!running)]),
        ("怪物",[
          new("目标与挂载",()=>Safe(Manage),"编辑所选怪物的基础属性、挂载节点组和各阶段参数。",HasSelection),
          new("另存为副本",()=>Safe(Duplicate),"为选中版本创建独立草稿，原版本不变。",HasSelection),
          null,new("切回原敌人",()=>Safe(Restore),"移除当前排轴的行动方案或怪物快照，保留本机草稿和注册版本。",
            ()=>!running&&!w.busy&&Bound!=null,()=>EnemyLibrary.OverlayOf(w.plan)!=null?"移除行动方案":"切回原敌人")]));
      state.TextAlignment=TextAlignment.Right;
      var header=Docked(state,left:Wrap(menus,back));
      var footer=Docked(message,right:Row(edit,register,apply));
      message.TextTrimming=state.TextTrimming=TextTrimming.CharacterEllipsis;
      browser=MakeBrowser();
      body.Child=browser;
      Child=Docked(body,Block(header,Bar,3),Block(footer,Back,4));
      Loaded+=(_,_)=>{
        library.Opened+=Opened;library.CatalogChanged+=CatalogChanged;session.Changed+=Changed;
        Paint();
        if(library.Errors.Count>0)Tell("部分文件未能载入　"+string.Join("  /  ",library.Errors),Gold);
      };
      Unloaded+=(_,_)=>{library.Opened-=Opened;library.CatalogChanged-=CatalogChanged;session.Changed-=Changed;};
    }
    J Bound=>EnemyLibrary.OverlayOf(w.plan)??w.plan["enemyBlueprint"];
    bool HasSelection()=>!running&&(Editing||Selected!=null);
    internal bool CanLeave(){
      if(!Editing)return true;
      if(!Editor.ApplyChildren())return false;
      session.End();
      if(library.Error=="")return true;
      library.SaveDraft();
      if(library.Error=="")return true;
      Tell(library.Error,Gold);return false;
    }
    void Create(BlueprintDoc graph){
      if(!running&&CanLeave())OpenGraph(graph);
    }
    void OpenGraph(BlueprintDoc graph){
      library.Open(graph);
      if(!Editing)ShowGraph();
    }
    void ShowGraph(){
      body.Child=Editor;Editor.ResetEnemyView();Paint();
      Tell(library.Error==""?"正在编辑 "+doc.Name+"　·　修改自动存为本机草稿。":library.Error,library.Error==""?Dim:Gold);
    }
    void BackToList(){
      if(!Editing||!CanLeave())return;
      body.Child=browser;
      Paint(doc.Id);
      if(table.IsVisible)table.Focus();
    }
    void Manage(){
      if(!HasSelection()||!CanLeave())return;
      var input=Editing?doc:ReadSelection();
      w.EnemyWindow(Owner,input,updated=>{
        if(Editing&&doc.Id!=updated.Id)library.Open(updated);
        Paint(updated.Id);
      }).ShowDialog();
    }
    void Duplicate(){
      if(HasSelection()&&CanLeave())OpenGraph(EnemyLibrary.Copy(Editing?doc:ReadSelection(false)));
    }
    void Restore(){
      EnemyLibrary.Restore(w.plan);w.EnemyChanged();Paint();
      Tell("已恢复之前的敌人设置。重新模拟后查看结果。",Green);
    }
    internal async void CopyActions(){
      if(running||!CanLeave())return;
      try{
        if((EnemyLibrary.OverlayOf(w.plan)??w.plan["enemyBlueprint"]) is {} current&&current["program"]?["behaviors"]!=null){
          ShowSnapshot(current);Tell("当前招式已有源图。已载入排轴快照，不修改原注册版本。",Green);return;
        }
        string before=Blueprint.Serialize(doc),saved=w.plan.ToJsonString();
        var data=await Bridge("enemy-behavior",w.plan);
        if(!IsLoaded||before!=Blueprint.Serialize(doc)||saved!=w.plan.ToJsonString())return;
        if(data["profiles"] is not Arr {Count:>0}){Tell("当前敌人没有可复制的行动。",Gold);return;}
        string title=data["profiles"][0]["name"].Str();
        OpenGraph(EnemyActions.FromProfiles(data["profiles"],title+" · 行动"));
        Tell("已复制到独立行动方案。保留目标与阶段。招式帧数、速度和范围为可调估值。",Green);
      }catch(Exception e){Tell(e.Message,Gold);}
    }
    async void OpenScene(int number,int first=0){
      if(running||!CanLeave())return;
      string before=Blueprint.Serialize(doc);
      try{
        var data=await SceneGraph.Template(number,null,first);
        if(!IsLoaded||before!=Blueprint.Serialize(doc))return;
        var copy=SceneGraph.FromTemplate(data,actions:true);
        OpenGraph(copy);
        Tell("已打开独立副本。"+string.Join(" ",data["notes"].AsArray().Select(v=>v.Str())),Gold);
      }catch(Exception ex){Tell(ex.Message,Gold);}
    }
    void Tell(string text,string color=Dim){
      message.Text=text;message.Foreground=B(color);message.ToolTip=text;
    }
    void Safe(Action a){try{a();}catch(Exception e){Tell(e.Message,Gold);}}
    void ShowSnapshot(J pkg){
      var src=ReadSnapshot(pkg,true);
      OpenGraph(src);
      if(src.Id!=pkg["program"]["id"].Str())Tell("同编号已有不同的本机版本，已打开独立副本。",Gold);
    }
    void Opened(){
      if(Editing){
        if(!library.Drafts.ContainsKey(doc.Id)&&library.Error=="")body.Child=browser;
        else {Editor.ResetEnemyView();Tell("已打开 "+doc.Name+"　·　应用后才会改变排轴。",Green);}
      }
      Paint();
    }
    void CatalogChanged()=>Paint();
    void Changed(bool all){
      if(!Editing){RefreshList();return;}
      Paint();
      if(library.Error!="")Tell(library.Error,Gold);
      else if(!session.Compilation.Ok)Tell(session.Issues.FirstOrDefault(x=>x.Level==IssueLevel.Error)?.Message??"请检查连线。",Gold);
      else Tell("草稿已保存　·　应用后才会改变排轴。");
    }
    internal void Paint(string selectId=null){
      Display(back,Editing);Display(register,Editing);
      register.IsEnabled=!running;back.IsEnabled=!running;
      if(!Editing){RefreshList(selectId);return;}
      Display(edit,false);
      UpdateApply(doc.Id);
      var bound=(session.Compilation?.Spec?["overlay"].Yes()==true?EnemyLibrary.OverlayOf(w.plan):w.plan["enemyBlueprint"])?["program"];
      var pkg=library.Registered.GetValueOrDefault(doc.Id);
      var version=pkg==null?"草稿":
        (J.DeepEquals(pkg["source"],EnemyLibrary.CompileSource(doc))?"":"草稿   ·   ")+
        (EnemyLibrary.Active(pkg)?"已注册 v":"已停用 v")+pkg["revision"];
      bool same=bound!=null&&J.DeepEquals(bound,session.Compilation?.Spec);
      state.Text=doc.Name+"   ·   "+version+(same?"   ·   使用中":bound==null?"":"   ·   排轴使用 "+bound["name"]);
      state.ToolTip=state.Text;state.Foreground=B(same?Green:Dim);
    }
    void UpdateApply(string id){
      bool enabled=id!=null&&(!library.Registered.TryGetValue(id,out var pkg)||EnemyLibrary.Active(pkg));
      Display(apply,id!=null);
      apply.IsEnabled=enabled&&!running;
      apply.ToolTip=enabled?"把所选版本带入当前排轴并重新模拟。无需先注册。":"该怪物已停用，可在模组管理器启用或创建独立副本。";
    }
    J Current(){
      if(!Editing){
        var row=Selected??throw new InvalidOperationException("请先选择要使用的怪物。");
        if(row.Package!=null)return EnemyLibrary.Package(EnemyLibrary.Unpack(row.Package),row.Revision);
        return EnemyLibrary.Package(row.Draft,Math.Max(1,row.Revision));
      }
      if(!Editor.ApplyChildren())throw new InvalidOperationException("请先确认公式组编辑。");
      session.End();
      session.Refresh();
      if(!session.Compilation.Ok)throw new InvalidDataException(session.Issues.First(i=>i.Level==IssueLevel.Error).Message);
      library.SaveDraft();
      if(library.Error!="")throw new IOException(library.Error);
      int v=library.Registered.GetValueOrDefault(doc.Id)?["revision"].I()??1;
      return EnemyLibrary.Package(doc,v);
    }
    internal void Register(){
      if(!Editing||running)return;
      Current();
      var saved=library.Register(doc);w.RefreshMods();
      Paint();Tell("已注册 "+doc.Name+"　·　v"+saved["revision"]+"　·　应用后才会改变排轴。",Green);
    }
    internal async Task Run(){
      if(running||w.busy){Tell("当前模拟尚未结束。",Gold);return;}
      if(!HasSelection()||!apply.IsEnabled)return;
      running=true;apply.IsEnabled=register.IsEnabled=back.IsEnabled=edit.IsEnabled=false;
      browser.IsEnabled=false;
      try{
        var pkg=Current();
        var saved=w.plan.ToJsonString();
        string graph=Editing?Blueprint.Serialize(doc):null;
        var candidate=w.plan.Copy();
        EnemyLibrary.Bind(candidate,pkg);
        await Bridge("check",candidate);
        if(!IsLoaded||w.busy||saved!=w.plan.ToJsonString())throw new InvalidOperationException("排轴或窗口已发生变化，请重新应用。");
        if(graph!=null&&graph!=Blueprint.Serialize(doc))throw new InvalidOperationException("怪物蓝图已发生变化，请重新应用。");
        w.plan=candidate;w.EnemyChanged();
        Tell("正在模拟 "+pkg["program"]["name"]+"…");
        await w.Simulate();
        if(w.dirty)Tell(w.status.Text,Gold);
        else Tell(EnemySummary(w.result)+"　·　可在「敌人阶段」「逐帧」查看记录。",Green);
      }catch(Exception ex){Tell(ex.Message,Gold);}
      finally{
        var note=message.Text;var color=message.Foreground;
        running=false;browser.IsEnabled=true;Paint();
        message.Text=note;message.ToolTip=note;message.Foreground=color;
      }
    }
    void Import(){
      if(!CanLeave())return;
      var dialog=new Microsoft.Win32.OpenFileDialog{Filter="怪物发布包|*.json",Title="导入怪物包"};
      if(dialog.ShowDialog(Window.GetWindow(this)??w)!=true)return;
      var pkg=library.Import(J.Parse(File.ReadAllText(dialog.FileName)));
      w.RefreshMods();if(!Editing)ShowGraph();
      Tell("已导入并注册 "+pkg["program"]["name"]+"　·　同编号文件保留为独立副本。",Green);
    }
    void Export(){
      var pkg=Current();
      var name=string.Join("_",pkg["program"]["name"].Str().Split(Path.GetInvalidFileNameChars(),StringSplitOptions.RemoveEmptyEntries));
      var dialog=new Microsoft.Win32.SaveFileDialog{Filter="怪物发布包|*.enemy.json",DefaultExt=".enemy.json",FileName=name+".enemy.json"};
      if(dialog.ShowDialog(Window.GetWindow(this)??w)!=true)return;
      Atomic(dialog.FileName,pkg.ToJsonString(Pretty));Tell("已导出源图与编译结果　"+dialog.FileName,Green);
    }
    internal bool HandleKey(KeyEventArgs e){
      if(e.Handled||w.areaPopup?.IsOpen==true||source.IsDropDownOpen)return false;
      if(!Editing){
        if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){
          search.Focus();search.SelectAll();return e.Handled=true;
        }
        if(e.Key==Key.Escape&&Keyboard.Modifiers==ModifierKeys.None){
          if(e.IsRepeat)return e.Handled=true;
          if(search.Text.Length>0||source.SelectedIndex>0){search.Clear();source.SelectedIndex=0;}
          else if(Owner!=w)Owner.Close();
          else return false;
          return e.Handled=true;
        }
        if(Keyboard.Modifiers==ModifierKeys.None&&e.Key==Key.Enter&&(search.IsKeyboardFocusWithin||table.IsKeyboardFocusWithin)){
          if(!e.IsRepeat)Safe(EditSelection);
          return e.Handled=true;
        }
        return false;
      }
      if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){
        if(!e.IsRepeat&&!running)Safe(Register);return e.Handled=true;
      }
      if(e.Key==Key.Escape&&Keyboard.Modifiers==ModifierKeys.None&&!PreferenceKeys.InputActive&&Editor.CanReturnToEnemyList){
        if(!e.IsRepeat&&!running)Safe(BackToList);
        return e.Handled=true;
      }
      return Editor.HandleKey(e);
    }
  }

  static string EnemySummary(J output){
   var text=PhaseSummary(output);
   if(output?["enemySummary"] is not {} a)return text;
   return (text==""?"单次样本　":text+"\n")+
    $"敌方出招 {a["attacks"]}　接触 {a["contacts"]}　落空 {a["misses"]}　规避 {a["evaded"]}　中断 {a["cancelled"]}　我方护盾吸收 {F(a["absorbed"].D(),1)}　我方扣血 {F(a["lost"].D(),1)}";
  }
  static string PhaseSummary(J output){
    if(output?["encounter"] is {} s)
      return $"单次样本   主目标扣血 {F(s["main"].D(),1)}    其他对象 {F(s["extra"].D(),1)}    机制返伤 {F(s["feedback"].D(),1)}    削盾 {F(s["shaved"].D(),2)}    吸收 {F(s["absorbed"].D(),1)}";
    if(output?["enemySample"] is not Arr targets)return "";
    string Sum(string role)=>F(targets.Where(t=>t["role"].Str()==role).Sum(t=>t["damage"].D()),1);
    var text="单次样本　首领扣血 "+Sum("首领");
    if(targets.Any(t=>t["role"].Str()=="增援"))text+="　增援扣血 "+Sum("增援");
    return text+"　护盾吸收 "+F(targets.Sum(t=>t["absorbed"].D()),1);
  }
}

sealed partial class BlueprintPane {
  internal bool CanReturnToEnemyList=>activeChild==null&&searchLayer==null&&mode==Mode.None&&selected.Count==0;
  internal void ResetEnemyView(){
    selected.Clear();Render();
    Dispatcher.BeginInvoke(new Action(Fit),DispatcherPriority.Loaded);
  }
}
