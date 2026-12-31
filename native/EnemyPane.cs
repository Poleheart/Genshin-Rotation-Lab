namespace Rotation;

partial class MainWin {
  EnemyLibrary enemyBook;
  EnemyLibrary EnemyBook=>enemyBook??=new(Path.Combine(Home,"enemies"));
  void OpenEnemyEditor(){
    var box=Dialog(this,"敌人蓝图   /   敌人库与阶段编辑",Math.Min(1480,DesktopBounds.Visible.Width),Math.Min(920,DesktopBounds.Visible.Height));
    var pane=new EnemyPane(this);
    box.Content=pane;
    box.PreviewKeyDown+=(_,e)=>pane.HandleKey(e);
    box.ShowDialog();
  }
  void EnemyChanged(){
    Mark();Sidebar();
    foreach(var opt in Optimizers())opt.RefreshPlan();
    foreach(var pane in EnemyPanes())pane.Paint();
  }
  IEnumerable<EnemyPane> EnemyPanes()=>workspace.Leaves().Select(a=>a.Live?.Content).OfType<EnemyPane>();

  sealed class EnemyPane:Border {
    readonly MainWin w;
    readonly EnemyLibrary library;
    internal readonly BlueprintPane Editor;
    readonly TextBlock state=T("",Dim,11);
    readonly TextBlock message=T("",Dim,12);
    readonly Button restore;
    readonly Button apply;
    BlueprintDoc doc=>library.Session.Doc;
    BlueprintSession session=>library.Session;
    bool running;
    public EnemyPane(MainWin main){
      w=main;library=main.EnemyBook;
      Editor=new(w,session,false,new WorkspaceCamera());
      Button Menu(string title,Action<ContextMenu> fill){
        Button button=null;
        button=Btn(title+" ▾",()=>Safe(()=>{
          var menu=new ContextMenu{PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
          fill(menu);menu.IsOpen=true;
        }));
        return button;
      }
      var create=Menu("新建",menu=>{
        Entry(menu,"从当前敌人复制行动",()=>CopyActions());
        Entry(menu,"重刃教官 · 霸体、破韧与恢复",()=>library.Open(EnemyActions.PoiseTemplate()));
        Entry(menu,"列阵哨卫 · 齐射与交替",()=>library.Open(EnemyActions.CommandTemplate()));
        Entry(menu,"应变守卫 · 同级权重、记忆与兜底",()=>library.Open(EnemyActions.StrategyTemplate()));
        Entry(menu,"巡场守卫 · 追击、停步与重新索敌",()=>library.Open(EnemyActions.TargetingTemplate()));
        Entry(menu,"轮换守卫 · 招式记忆与换人",()=>library.Open(EnemyActions.MemoryTemplate()));
        Entry(menu,"试招守卫 · 命中、规避与落空追击",()=>library.Open(EnemyActions.ChainTemplate()));
        Entry(menu,"独立行动方案 · 近战与落雷",()=>library.Open(EnemyActions.Template(true)));
        Entry(menu,"演练守卫 · 距离选招与命中计数",()=>library.Open(EnemyActions.Template()));
        menu.Items.Add(new Separator());
        Entry(menu,"来古士 · 改编节点　·　3,000,000 生命值",()=>library.Open(EnemyGraph.LogicTrial()));
        menu.Items.Add(new Separator());
        Entry(menu,"空白遭遇 · 可添加独立对象",()=>library.Open(SceneGraph.Empty()));
        foreach(var (number,title) in SceneGraph.Examples){
          if(number==83){
            for(int i=0;i<3;i++){int first=i;Entry(menu,title+" · "+SceneGraph.Leaders[i]+"开场",()=>OpenScene(number,first));}
          }else Entry(menu,title+" · 遭遇",()=>OpenScene(number));
        }
        menu.Items.Add(new Separator());
        Entry(menu,"空白敌人",()=>library.Open(EnemyGraph.Template("empty")));
        Entry(menu,"血线木桩　·　10,000 生命值",()=>library.Open(EnemyGraph.Template("half")));
        Entry(menu,"护卫与转阶段　·　150,000 生命值",()=>library.Open(EnemyGraph.Template("reinforce")));
      });
      var open=Menu("敌人库",FillMenu);
      var register=Btn("注册",()=>Safe(Register),false,"保存到本机敌人库。排轴里的已用版本保持不变。");
      apply=Btn("应用并模拟",async()=>await Run(),true,"使用当前源图的快照，并重新模拟。无需先注册。");
      restore=Btn("切回原敌人",()=>Safe(()=>{
        EnemyLibrary.Restore(w.plan);w.EnemyChanged();Paint();Tell("已恢复原敌人。重新模拟后查看结果。",Green);
      }));
      var manage=Btn("目标与挂载",()=>Safe(()=>{
        if(!Editor.ApplyChildren())return;
        w.EnemyWindow(Window.GetWindow(this)??w,doc,updated=>{
          if(library.Session.Doc.Id!=updated.Id)library.Open(updated);Paint();
        }).ShowDialog();
      }));
      var bar=Wrap(create,open,manage,Btn("副本",()=>Safe(()=>library.Open(EnemyLibrary.Copy(doc)))),register,apply,restore,
        Btn("导入",()=>Safe(Import)),Btn("导出",()=>Safe(Export)),state);
      message.TextTrimming=TextTrimming.CharacterEllipsis;
      Child=Docked(Editor,Block(bar,"#272B32",3),Block(message,"#25292F",4));
      Loaded+=(_,_)=>{
        library.Opened+=Opened;session.Changed+=Changed;
        Paint();
        if(library.Errors.Count>0)Tell("部分文件未能载入　"+string.Join("  /  ",library.Errors),Gold);
        else Tell("草稿自动保存在本机。注册后可从敌人库选择，「应用并模拟」会将当前版本保存到排轴。");
      };
      Unloaded+=(_,_)=>{library.Opened-=Opened;session.Changed-=Changed;};
    }
    internal async void CopyActions(){
      if(running||!Editor.ApplyChildren())return;
      try{
        if((EnemyLibrary.OverlayOf(w.plan)??w.plan["enemyBlueprint"]) is {} current&&current["program"]?["behaviors"]!=null){
          ShowSnapshot(current);Tell("当前招式已有源图。已载入排轴快照，不修改原注册版本。",Green);return;
        }
        string before=Blueprint.Serialize(doc),saved=w.plan.ToJsonString();
        var data=await Bridge("enemy-behavior",w.plan);
        if(!IsLoaded||before!=Blueprint.Serialize(doc)||saved!=w.plan.ToJsonString())return;
        string title=data["profiles"][0]["name"].Str();
        library.Open(EnemyActions.FromProfiles(data["profiles"],title+" · 行动"));
        Tell("已复制到独立行动方案。保留目标与阶段。招式帧数、速度和范围为可调估值。",Green);
      }catch(Exception e){Tell(e.Message,Gold);}
    }
    async void OpenScene(int number,int first=0){
      if(running)return;
      string before=Blueprint.Serialize(doc);
      try{
        var data=await SceneGraph.Template(number,null,first);
        if(!IsLoaded||before!=Blueprint.Serialize(doc))return;
        var copy=SceneGraph.FromTemplate(data,actions:true);
        library.Open(copy);
        Tell("已打开独立副本。"+string.Join(" ",data["notes"].AsArray().Select(v=>v.Str())),Gold);
      }catch(Exception ex){Tell(ex.Message,Gold);}
    }
    void Tell(string text,string color=Dim){
      message.Text=text;message.Foreground=B(color);message.ToolTip=text;
    }
    void Safe(Action a){try{a();}catch(Exception e){Tell(e.Message,Gold);}}
    void Entry(ContextMenu menu,string text,Action go){
      var item=new MenuItem{Header=text};
      item.Click+=(_,_)=>Safe(go);
      menu.Items.Add(item);
    }
    void FillMenu(ContextMenu menu){
      void Head(string text)=>menu.Items.Add(new MenuItem{Header=text,IsEnabled=false});
      if(EnemyLibrary.OverlayOf(w.plan) is {} overlay)
        Entry(menu,"当前行动方案　·　"+overlay["program"]["name"],()=>ShowSnapshot(overlay));
      if(w.plan["enemyBlueprint"] is {} pkg)
        Entry(menu,"读取排轴中的版本　·　"+pkg["program"]["name"],()=>ShowSnapshot(pkg));
      Head("已注册　"+library.Options.Count());
      foreach(var item in library.Options.OrderBy(x=>x["program"]["name"].Str())){
        var g=item["program"];
        var label=g["overlay"].Yes()?"独立行动方案":F(g["hp"].D())+" 生命";
        Entry(menu,$"{g["name"]}　·　v{item["revision"]}　·　{label}　·　{g["id"]}",()=>ShowSnapshot(item));
      }
      Head("本机草稿　"+library.Drafts.Count);
      foreach(var draft in library.Drafts.Values.OrderBy(x=>x.Name))
        Entry(menu,draft.Name+"　·　"+draft.Id,()=>library.Open(draft));
    }
    void ShowSnapshot(J pkg){
      var src=EnemyLibrary.Unpack(pkg);
      if(library.Drafts.TryGetValue(src.Id,out var existing)&&!J.DeepEquals(EnemyLibrary.CompileSource(existing),pkg["source"])){
        library.Open(EnemyLibrary.Copy(src));
        Tell("本机有同编号的不同草稿。已打开快照副本。",Gold);
      }else library.Open(src);
    }
    void Opened(){
      Editor.ResetEnemyView();Paint();Tell("已打开 "+doc.Name+"　·　应用后才会改变排轴。",Green);
    }
    void Changed(bool all){
      Paint();
      if(library.Error!="")Tell(library.Error,Gold);
      else if(!session.Compilation.Ok)Tell(session.Issues.FirstOrDefault(x=>x.Level==IssueLevel.Error)?.Message??"请检查连线。",Gold);
      else Tell("草稿已保存　·　应用后才会改变排轴。");
    }
    internal void Paint(){
      var active=EnemyLibrary.OverlayOf(w.plan);
      var bound=(active??w.plan["enemyBlueprint"])?["program"];
      restore.Content=active!=null?"移除行动方案":"切回原敌人";
      restore.IsEnabled=bound!=null&&!running;
      var label=bound!=null?"使用中　"+bound["name"]:w.plan["monster"]==null?"无限生命木桩":"原生敌人";
      var registered=library.Registered.GetValueOrDefault(doc.Id);
      var version=registered==null?"未注册":(EnemyLibrary.Active(registered)?"已注册 v":"已停用 v")+registered["revision"];
      bool same=bound!=null&&J.DeepEquals(bound,session.Compilation?.Spec);
      state.Text=version+"　·　"+label+(same?"　✓":bound!=null?"　·　与草稿不同":"");
      state.Foreground=B(same?Green:Dim);
    }
    J Current(){
      if(!Editor.ApplyChildren())throw new InvalidOperationException("请先确认公式组编辑。");
      session.Refresh();
      if(!session.Compilation.Ok)throw new InvalidDataException(session.Issues.First(i=>i.Level==IssueLevel.Error).Message);
      library.SaveDraft();
      if(library.Error!="")throw new IOException(library.Error);
      int v=library.Registered.GetValueOrDefault(doc.Id)?["revision"].I()??1;
      return EnemyLibrary.Package(doc,v);
    }
    internal void Register(){
      Current();
      var saved=library.Register(doc);w.RefreshMods();
      Paint();Tell("已注册 "+doc.Name+"　·　v"+saved["revision"]+"　·　从敌人库打开，或直接应用并模拟。",Green);
    }
    internal async Task Run(){
      if(running||w.busy){Tell("当前模拟尚未结束。",Gold);return;}
      running=true;apply.IsEnabled=false;
      try{
        var pkg=Current();
        var saved=w.plan.ToJsonString();
        var candidate=w.plan.Copy();
        EnemyLibrary.Bind(candidate,pkg);
        await Bridge("check",candidate);
        if(w.busy||saved!=w.plan.ToJsonString())throw new InvalidOperationException("排轴已发生变化，请重新应用。");
        w.plan=candidate;w.EnemyChanged();
        Tell("正在模拟 "+pkg["program"]["name"]+"…");
        await w.Simulate();
        if(w.dirty)Tell(w.status.Text,Gold);
        else Tell(EnemySummary(w.result)+"　·　可在「敌人阶段」「逐帧」查看记录。",Green);
      }catch(Exception ex){Tell(ex.Message,Gold);}
      finally{running=false;apply.IsEnabled=true;Paint();}
    }
    void Import(){
      var dialog=new Microsoft.Win32.OpenFileDialog{Filter="敌人发布包|*.json",Title="导入敌人蓝图"};
      if(dialog.ShowDialog(Window.GetWindow(this)??w)!=true)return;
      var pkg=library.Import(J.Parse(File.ReadAllText(dialog.FileName)));
      Tell("已导入并注册 "+pkg["program"]["name"]+"　·　同编号文件保留为独立副本。",Green);
    }
    void Export(){
      var pkg=Current();
      var name=string.Join("_",doc.Name.Split(Path.GetInvalidFileNameChars(),StringSplitOptions.RemoveEmptyEntries));
      var dialog=new Microsoft.Win32.SaveFileDialog{Filter="敌人发布包|*.enemy.json",DefaultExt=".enemy.json",FileName=name+".enemy.json"};
      if(dialog.ShowDialog(Window.GetWindow(this)??w)!=true)return;
      Atomic(dialog.FileName,pkg.ToJsonString(Pretty));Tell("已导出源图与编译结果　"+dialog.FileName,Green);
    }
    internal bool HandleKey(KeyEventArgs e){
      if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){
        Safe(Register);return e.Handled=true;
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
  internal void ResetEnemyView(){
    selected.Clear();Render();
    Dispatcher.BeginInvoke(new Action(Fit),DispatcherPriority.Loaded);
  }
}
