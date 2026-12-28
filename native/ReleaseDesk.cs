namespace Rotation;

partial class MainWin {
  sealed partial class ModManager {
    void ReleaseDialog(string file=null){
      var panel=new ReleaseDesk(w,Selected);
      if(file!=null)panel.View.Loaded+=(_,_)=>panel.Start(()=>panel.LoadBundle(file));
      panel.View.ShowDialog();
      Refresh();
    }
  }

  sealed partial class ReleaseDesk {
    internal readonly Window View;
    internal Task Last=Task.CompletedTask;
    internal string Error="";
    readonly MainWin w;
    readonly FrameworkElement workArea;
    readonly Button cancel,close;
    CancellationTokenSource pending;
    readonly Border body=new();
    readonly WrapPanel actions=Wrap(),nav=Wrap();
    readonly TextBlock title=T("发布清单",White,16,true),headline=Para(""),status=Para("");
    TextBlock tally;
    readonly TextBox report=Box();
    StackPanel rows=Col();
    readonly HashSet<string> chosen=new(StringComparer.OrdinalIgnoreCase);
    readonly string[] tabs=["打包发布","导入预检","批量升级","记录与回退","版本对照","局部修订"];
    ModCatalog library;
    int page=-1;
    bool busy,withPlan,onlyReplay,reset;
    string search="",type="";
    ReleaseMode mode;
    ReleaseBundle incoming;
    ReleaseVolume volume;
    int volumeIndex=-1;
    bool compressed;
    string filename="";
    internal ReleaseDesk(MainWin owner,ModEntry initial=null){
      w=owner;
      var width=Math.Min(1110,DesktopBounds.Visible.Width-16);
      var height=Math.Min(740,DesktopBounds.Visible.Height-32);
      View=Dialog(owner,"模组   /   迁移与发布",width,height);
      View.MinWidth=Math.Min(805,width);View.MinHeight=Math.Min(535,height);
      View.Closing+=(_,e)=>{if(busy)e.Cancel=true;};
      View.PreviewKeyDown+=(_,e)=>{if(!busy&&e.Key==Key.Escape)View.Close();};
      report.IsReadOnly=true;report.TextWrapping=TextWrapping.Wrap;report.AcceptsReturn=true;
      report.VerticalContentAlignment=VerticalAlignment.Top;
      report.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
      report.Background=B(Back);report.BorderThickness=new Thickness(0);report.Padding=M(12,9);
      report.FontSize=13;TextBlock.SetLineHeight(report,22);
      var caption=Col(title,headline);caption.Margin=M(4,6);
      var main=Docked(report,top:caption,bottom:Block(actions,PanelBg,6));
      var split=Split(true,body,Block(main,PanelBg,6),.47,339,328);
      var head=Docked(nav,left:Row(T("迁移与发布",White,17,true),T("  /  ",Dim,15)));
      close=Btn("关闭",View.Close);
      cancel=Btn("取消检查",()=>{
        pending?.Cancel();cancel.IsEnabled=false;
        Hint("正在结束本轮检查，已完成的步骤不会写入模组库。");
      });
      cancel.Visibility=Visibility.Collapsed;
      var foot=Docked(status,right:Row(cancel,close));
      workArea=Docked(split,top:Block(head,Bar,10));
      View.Content=Block(Docked(workArea,bottom:Block(foot,Bar,7)),Back,1);
      if(initial?.Registered==true)chosen.Add(initial.File);
      Change(0);
    }
    internal void Start(Func<Task> work){
      if(!busy)Last=Run(work);
    }
    async Task Run(Func<Task> work){
      if(busy)return;
      busy=true;Error="";
      workArea.IsEnabled=close.IsEnabled=false;workArea.Cursor=Cursors.Wait;
      try{
        Hint("正在检查，请稍候…");
        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
        await work();
      }catch(OperationCanceledException){
        if(page==1&&volume!=null){incoming=null;ShowVolumes();}else Ready();
        Hint("已取消检查，保留原排轴和模组库。");
      }catch(ReleaseRepair repair){
        ShowRepair(repair);
      }catch(Exception e){
        Error=e.Message;Hint("操作未完成，请检查预检结果。",true);
        if(page==4){title.Text="暂时无法对照";headline.Text=e.Message;headline.Foreground=B(Gold);report.Text="原排轴与模组库未变更。";return;}
        Present("需要处理",e.Message,["请修复后再预检。原文件与当前排轴不会因预检失败而改变。"],true);
      }finally{busy=false;workArea.IsEnabled=close.IsEnabled=true;workArea.Cursor=null;}
    }
    // Only cancellable preparation uses the background worker. Once the user
    // confirms, the store owns the transaction until commit or rollback.
    sealed class Step(CancellationToken token,IProgress<string> updates):IProgress<string>{
      public void Report(string value){token.ThrowIfCancellationRequested();updates.Report(value);}
    }
    async Task<TValue> Prepare<TValue>(Func<IProgress<string>,Task<TValue>> run,bool saving=false){
      using var source=new CancellationTokenSource();
      pending=source;cancel.Visibility=Visibility.Visible;cancel.IsEnabled=true;
      var step=new Step(source.Token,new Progress<string>(message=>{
        if(pending==source&&!source.IsCancellationRequested)Hint(message);
      }));
      try{
        var result=await Task.Run(()=>run(step),source.Token);
        if(!saving)source.Token.ThrowIfCancellationRequested();
        return result;
      }finally{pending=null;cancel.Visibility=Visibility.Collapsed;}
    }
    Button TaskButton(string text,Func<Task> job,bool accent=false,string tip=null)=>Btn(text,()=>Start(job),accent,tip);
    void Hint(string text,bool bad=false){
      status.Text=text;status.Foreground=B(bad?Gold:Dim);
    }
    void Present(string heading,string summary,IEnumerable<string> lines,bool warn=false){
      title.Text=heading;headline.Text=summary;headline.Foreground=B(warn?Gold:Blue);
      report.Text=string.Join("\n",lines);report.ScrollToHome();actions.Children.Clear();
    }
    void Ready(){
      switch(page){
        case 5:PatchPage();return;
        case 4:actions.Children.Clear();ComparePage();return;
        case 0:
          Present(onlyReplay?"仅回放包":"可编辑包",onlyReplay?"包含当前排轴和固定种子的逐帧对照。":"发布清单会自动收集依赖并核对每个对象的版本。",
            ["勾选需要一起分发的对象，再检查发布清单。","",
             "可编辑包保留选中的源图、节点连线、公开输入和计算快照。",
             "仅回放包保留试算所需的数据，不向模组库注册对象。","",
             "附上排轴将包含队伍练度、武器、圣遗物、动作参数和所用规则。请先检查自定义名称和脚本。"]);
          Hint("打包不会改动本机对象和方案。");break;
        case 1:
          Present("导入前检查","可打开发布包、旧模组和排轴方案。",
            ["并存    相同内容复用，冲突项另存。","独立副本    所有对象使用新编号。","按编号升级    发布新修订并保留旧版本。","",
              "编号、修订、依赖或计算快照不符时将停止导入。","",
              "示例可先试算。在确认导入前不会写入模组库。"]);
          Hint("请使用可信来源的文件。内容校验用于发现改动。");break;
        case 2:
          Present("选择升级范围","升级模组库和更新当前排轴分开进行。",
            ["已选源图    转换可迁移的旧节点，检查挂载并按依赖顺序发布新修订。","",
             "当前排轴    在副本上重新绑定已启用的新版对象。检查公开参数和首个差异帧后，再决定是否应用。","",
             "手动设置的值随固定编号保留。旧方案没有覆盖标记时也保留原值。"]);
          Hint("更新方案前会先保存旧修订。");break;
        case 3:
          Present("本机记录","选择一个批次或一份排轴修订。",["回退前会核对当前文件，防止覆盖后续改动。","",
            "排轴修订包含升级前后的计算快照和逐帧对照，恢复时会重新试算。"]);
          Hint("这里仅展示通过「迁移与发布」写入的记录。");break;
      }
    }
    internal void Change(int index){
      // Keep the file selection, not hundreds of independent source trees,
      // while the user browses history or reverses a batch.
      if(index!=1)incoming=null;
      page=index;nav.Children.Clear();body.Child=null;
      library=index is 0 or 2 or 4?new ModCatalog(Home,w.plan):null;
      for(int i=0;i<tabs.Length;i++){
        int tab=i;var button=Btn(tabs[i],()=>Change(tab),i==page);
        button.Padding=M(15,6);nav.Children.Add(button);
      }
      if(index is 4 or 5){Ready();return;}
      Ready();
      if(index is 0 or 2)Objects();
      else if(index==1)ImportPage();
      else Records();
    }
    IEnumerable<ModEntry> Registered()=>library.Search().Where(e=>e.Registered);
    IEnumerable<ModEntry> Filtered()=>Registered().Where(e=>(type==""||e.Kind==type)&&
      (search==""||(e.Name+" "+e.Id+" "+e.Type).Contains(search,StringComparison.OrdinalIgnoreCase)));
    void Objects(){
      rows=Col();tally=T("",Blue,12,true);
      var labels=ModCatalog.Kinds.Where(x=>x.Key is not ("skill" or "formula")).Select(p=>(p.Key,p.Value)).Prepend(("","全部类型"));
      var kindPicker=KeyPick(labels,type,value=>{type=value;DrawRows();},113);
      var query=Box(search,double.NaN,v=>{search=v.Trim();DrawRows();});query.Tag="发布搜索";
      var filters=Docked(query,left:Row(kindPicker,T("搜索",Dim,12)));
      void Select(bool add){
        foreach(var entry in Filtered())if(add)chosen.Add(entry.File);else chosen.Remove(entry.File);
        DrawRows();Ready();
      }
      var tools=Wrap(Btn("全选结果",()=>Select(true)),Btn("清空",()=>{chosen.Clear();DrawRows();Ready();}),
        Btn("排轴引用",FromPlan,false,"勾选能在本机按编号和修订精确找到的已注册对象"),tally);
      var bottom=Col();
      if(page==0){
        var attach=Check("附上当前排轴及逐帧对照",withPlan,v=>{withPlan=v;Ready();});
        var only=Check("仅回放",onlyReplay,v=>{onlyReplay=v;attach.IsEnabled=!v;attach.IsChecked=v||withPlan;rows.IsEnabled=tools.IsEnabled=!v;Ready();});
        attach.IsChecked=onlyReplay||withPlan;attach.IsEnabled=!onlyReplay;
        rows.IsEnabled=tools.IsEnabled=!onlyReplay;
        var zip=Check("分卷压缩",compressed,v=>{compressed=v;Ready();});
        zip.IsEnabled=!onlyReplay;
        only.Click+=(_,_)=>zip.IsEnabled=!onlyReplay;
        bottom.Children.Add(Wrap(attach,only,zip));
        bottom.Children.Add(Wrap(TaskButton("检查发布清单",ExportPreview,true)));
      }else{
        rows.IsEnabled=true;
        bottom.Children.Add(Check("重置不兼容参数",reset,v=>{reset=v;Ready();}));
        bottom.Children.Add(Wrap(TaskButton("检查已选源图",UpgradeLibrary),TaskButton("检查当前排轴",UpgradePlan,true)));
      }
      var list=Scroll(rows);list.Tag="发布对象列表";
      body.Child=Block(Docked(list,top:Col(filters,tools),bottom:Block(bottom,Bar,5)),PanelBg,8);
      DrawRows();
    }
    void DrawRows(){
      rows.Children.Clear();
      foreach(var entry in Filtered()){
        var check=Check(entry.Name,chosen.Contains(entry.File),v=>{
          if(v)chosen.Add(entry.File);else chosen.Remove(entry.File);
          Count();Ready();
        });
        var name=T(entry.Name,White,13,true);name.Foreground=entry.NameBrush;
        var kind=T(entry.Type+"    "+entry.Version+"    ·    "+entry.Id,Dim,11);kind.TextTrimming=TextTrimming.CharacterEllipsis;
        check.Content=Col(name,kind);check.ToolTip=entry.Description+"\n"+entry.Id;check.Tag=entry.File;
        var state=T(entry.Status,Green,12);state.Foreground=entry.StateBrush;
        var tile=Block(Docked(check,right:state),rows.Children.Count%2==0?Back:PanelBg,2);
        tile.Child.SetValue(Panel.BackgroundProperty,tile.Background);rows.Children.Add(tile);
      }
      if(rows.Children.Count==0)rows.Children.Add(Para("没有匹配的注册对象。可先在模组管理器发布对象，或在「导入预检」中打开示例包。"));
      Count();
    }
    void Count()=>tally.Text="已选 "+Registered().Count(e=>chosen.Contains(e.File))+" 项";
    void FromPlan(){
      chosen.Clear();var skipped=new HashSet<string>();
      foreach(var use in library.References.Where(x=>x.Snapshot&&x.Revision>0)){
        var hit=library.Find(use.Kind,use.Id,use.Revision);
        if(hit?.Registered==true)chosen.Add(hit.File);
        else skipped.Add(use.Key+"@"+use.Revision+"   "+use.Location);
      }
      DrawRows();Ready();
      if(skipped.Count!=0)Present("排轴引用","以下对象没有对应的注册修订，仍可用方案快照回放。",skipped,true);
    }
    List<ModEntry> Selection()=>Registered().Where(e=>chosen.Contains(e.File)).ToList();
  }
}
