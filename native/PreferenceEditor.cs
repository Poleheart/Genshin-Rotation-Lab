using System.Collections.Frozen;
using System.Windows.Automation;
namespace Rotation;

internal sealed class PreferenceEditor:Window {
  PreferenceSnapshot baseline=Preferences.Saved,rollback=Preferences.Current;
  readonly PreferencePreview preview;
  readonly Stack<Dictionary<string,object>> undo=[],redo=[];
  readonly Dictionary<string,Action> update=[];
  readonly Dictionary<string,string> invalid=[];
  readonly DispatcherTimer countdown=new(){Interval=TimeSpan.FromSeconds(1)};
  readonly Border timerBar=new(){Visibility=Visibility.Collapsed,Background=B("#493932")};
  readonly TextBlock timerText=T("",Gold,12,true),message=T("",Dim,12),count=T("",Dim,12),heading=T("",White,16,true);
  readonly StackPanel nav=Col(),rows=Col();
  readonly Dictionary<string,Button> categories=[];
  readonly TextBox query=Box();
  readonly Button apply,ok,undoBtn,redoBtn,resetPage,miniPreview;
  readonly ComboBox compactGroups;
  readonly ScrollViewer list;
  readonly CheckBox onlyChanged;
  readonly FrameworkElement side,smallNav;
  readonly Dictionary<string,object> draft=Preferences.Current.Edit();
  string category="外观",recording;
  Button capture;
  bool rendering,compact;
  int seconds,previousScale;
  internal IReadOnlyDictionary<string,object> Draft=>draft;
  internal string Group=>category;
  internal bool ConfirmingScale=>countdown.IsEnabled;
  internal TextBox Query=>query;
  internal string[] VisibleIds=>update.Keys.ToArray();

  internal PreferenceEditor(MainWin owner){
    Owner=owner;Title="首选项　·　原神排轴";ShowInTaskbar=false;UseLayoutRounding=true;
    FontFamily=new FontFamily(PreferenceTheme.FontStack);FontSize=13;Background=B(Back);Foreground=B(White);
    Width=Math.Min(1128,DesktopBounds.Visible.Width);Height=Math.Min(758,DesktopBounds.Visible.Height);
    MinWidth=Math.Min(548,Width);MinHeight=Math.Min(408,Height);WindowStartupLocation=WindowStartupLocation.CenterOwner;
    previousScale=(int)draft["appearance.scale"];
    preview=new(owner.PreferenceSample()){Width=282};
    var searchRow=Docked(query,left:T("搜索",Dim,12,true),right:Btn("清空",()=>{query.Clear();query.Focus();}));
    query.ToolTip="输入名称、同义词或快捷键。例如字号、字体、字太小、Ctrl + 逗号。";
    AutomationProperties.SetName(query,"搜索首选项");
    query.TextChanged+=(_,_)=>{if(!rendering)Render();};
    var h=Docked(searchRow,left:T("首选项",White,19,true),right:count);h.Background=Brushes.Transparent;
    onlyChanged=Check("只看改过的",false,_=>Render());
    foreach(string group in PreferenceCatalog.Groups){
      var button=Btn(group,()=>Select(group));button.HorizontalContentAlignment=HorizontalAlignment.Left;
      button.Padding=M(10,8);button.Margin=M(5,2);button.ToolTip=group;
      nav.Children.Add(button);categories.Add(group,button);
    }
    compactGroups=Pick(PreferenceCatalog.Groups,0,i=>{if(!rendering)Select(PreferenceCatalog.Groups[i]);},154);
    AutomationProperties.SetName(compactGroups,"选项分类");
    smallNav=Wrap(compactGroups);
    side=Scroll(Block(nav,Back,4));side.Width=166;
    resetPage=Btn("恢复本页",()=>Reset(false),false,"先核对当前分类中会变化的值");
    var resetLook=Btn("恢复界面",()=>Reset(true),false,"仅恢复外观、战斗配色、蓝图与时间轴、数值与表格。不会改动快捷键。");
    undoBtn=Btn("撤销",()=>History(true),false,"撤销预览　Ctrl + Z");
    redoBtn=Btn("重做",()=>History(false),false,"重做预览　Ctrl + Y");
    miniPreview=Btn("同帧预览",()=>{});
    var popup=new Popup{PlacementTarget=miniPreview,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
    miniPreview.Click+=(_,_)=>{
      popup.Child=new PreferencePreview(owner.PreferenceSample()){
        Width=318,Height=Math.Clamp(ActualHeight-48,300,600),BorderBrush=B(Line),BorderThickness=new(1)};
      popup.IsOpen=true;
    };
    Closed+=(_,_)=>popup.IsOpen=false;
    var packages=Wrap(Btn("导入配置",Import),Btn("导出配置",Export),resetPage,resetLook,undoBtn,redoBtn,miniPreview);
    timerBar.Child=Docked(timerText,right:Wrap(Btn("保留缩放",KeepScale,true),Btn("还原",RevertScale)));
    var head=Docked(heading,right:onlyChanged);
    var bar=Col(smallNav,head,packages);
    list=Scroll(rows);list.CanContentScroll=false;list.Padding=M(1,1);
    list.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
    var center=Docked(list,Block(bar,PanelBg,5));
    apply=Btn("应用",()=>Save(false));ok=Btn("确定",()=>Save(true),true);
    var cancel=Btn("取消",Close);
    foreach(var b in new[]{cancel,apply,ok})b.MinWidth=66;
    var footer=Docked(message,right:Wrap(cancel,apply,ok));footer.Background=Brushes.Transparent;
    var root=Docked(center,Col(Block(h,Back,9),timerBar),Block(footer,Bar,7),side,preview);
    Content=root;
    SizeChanged+=(_,e)=>Reflow(e.NewSize.Width);
    Closed+=(_,_)=>{countdown.Stop();Preferences.Preview(rollback);};
    Loaded+=(_,_)=>{Reflow(ActualWidth);query.Focus();};
    PreviewKeyDown+=HandleKeys;
    countdown.Tick+=(_,_)=>CountdownTick();
    Render();Reflow(Width);
  }
  void Reflow(double width){
    bool small=width<752;
    side.Visibility=small?Visibility.Collapsed:Visibility.Visible;
    smallNav.Visibility=small?Visibility.Visible:Visibility.Collapsed;
    preview.Visibility=width<1000?Visibility.Collapsed:Visibility.Visible;
    miniPreview.Visibility=width<1000?Visibility.Visible:Visibility.Collapsed;
    if(compact!=small){compact=small;Render(false);}
  }
  internal void Select(string group,string locate=null){
    if(!categories.ContainsKey(group))return;
    category=group;rendering=true;query.Clear();compactGroups.SelectedIndex=Array.IndexOf(PreferenceCatalog.Groups,group);
    rendering=false;Render();
    if(locate!=null)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
      var row=rows.Children.OfType<FrameworkElement>().FirstOrDefault(x=>x.Tag as string==locate);
      if(row!=null){row.BringIntoView();row.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));}
    }));
  }
  internal void FilterModified(bool on){onlyChanged.IsChecked=on;Render();}
  bool Modified(PreferenceSpec s)=>!Equals(draft[s.Id],s.Default);
  bool Dirty(PreferenceSpec s)=>!Equals(draft[s.Id],baseline.Values[s.Id]);
  void Render(bool toTop=true){
    StopRecording();rendering=true;
    double offset=toTop?0:list.VerticalOffset;
    rows.Children.Clear();update.Clear();
    string search=query.Text.Trim();bool searching=search.Length>0;
    heading.Text=searching?"搜索结果":category;
    resetPage.IsEnabled=!searching;
    var visible=PreferenceCatalog.All.Where(s=>(searching?s.Matches(search,draft[s.Id]):s.Group==category)&&
      (onlyChanged.IsChecked!=true||Modified(s)||invalid.ContainsKey(s.Id))).ToArray();
    if(!searching){
      string note=category switch {
        "外观"=>"缩放按系统逻辑尺寸计算。按 Ctrl + 0 可立即恢复到 100%。",
        "战斗配色"=>"单击色块选色，或输入 #RRGGBB。色觉辅助保留自定颜色。战场友方和命中标记默认跟随角色或元素，改色后统一。",
        "蓝图与时间轴"=>"刻度只改变显示。F60 对应 1 秒，每格填 0 时自动选择。缩小时会合并相邻标签。",
        "数值与表格"=>"小数位填 −1 时沿用各视图的精度。伤害格式影响总览、逐击、伤害构成、目标伤害与时间轴。原始值和导出保留精度。",
        "输入"=>"关闭单击输入后，可双击数字或按 Enter 编辑。Shift 精调和 Ctrl 整档调整仍可用。",
        "快捷键"=>"单击按键后按新组合，Esc 取消录制。输入中文和数字时暂停全局快捷键。蓝图和排轴可分别使用 Shift + A。",
        "模拟性能"=>$"本机可用 {Environment.ProcessorCount} 个逻辑处理器。自动分配时最多同时计算 8 个样本，边玩边算可选 2 到 4 路。\n并行上限从下次计算生效。布局切换在应用后立即生效。",
        "保存与隐私"=>"最近文件和副本仅保存在本机。副本间隔填 0 表示关闭。米游社扫码仅在主动同步时联网，登录凭据不会写入练度库。",
        "新建排轴"=>"只用于新建的空白方案，起始队员为凯亚，动作列表为空。不会修改当前排轴、预设或打开的文件。",
        _=>""
      };
      rows.Children.Add(Block(Para(note,Dim),PanelBg,4));
    }
    string last="";
    foreach(var s in visible){
      if(last!=s.Group&&searching){
        var jump=Btn("在「"+s.Group+"」中查看　›",()=>Select(s.Group,s.Id));
        jump.HorizontalAlignment=HorizontalAlignment.Left;rows.Children.Add(jump);last=s.Group;
      }
      rows.Children.Add(RowFor(s));
    }
    if(visible.Length==0)rows.Children.Add(Block(Para(onlyChanged.IsChecked==true?"这里没有改过的选项。取消勾选「只看改过的」可查看全部。":"没有匹配的选项。可以试试「字太小」「月绽放」或「Shift + A」。",Dim),PanelBg,14));
    rendering=false;list.ScrollToVerticalOffset(offset);
    Status();
  }
  FrameworkElement RowFor(PreferenceSpec spec){
    string id=spec.Id;
    var name=T(spec.Name,White,13,true);name.ToolTip=spec.Name;
    var info=T(spec.Scope+"　·　默认 "+spec.Show(spec.Default),Dim,11);
    info.ToolTip=spec.Scope+"　·　默认 "+spec.Show(spec.Default)+"　·　"+spec.Notification;
    var field=Field(spec);
    var reset=Btn("恢复",()=>{invalid.Remove(id);Set(id,spec.Default);Render(false);},false,"恢复为 "+spec.Show(spec.Default));
    reset.MinWidth=48;
    var title=Col(name,info);
    title.MinWidth=compact?142:166;
    var line=Docked(title,right:Row(field,reset));line.Background=Brushes.Transparent;
    WrapPanel presets=null;
    if(id=="compute.workers"){
      presets=Wrap(T("常用设置",Dim,12));
      foreach(var (n,label) in new[]{(0,"自动分配"),(2,"2 路"),(4,"4 路"),(1,"串行复核")}){
        if(n>Environment.ProcessorCount)continue;
        var choice=Btn(label,()=>{Set(id,n);Render(false);});
        choice.Tag=n;
        AutomationProperties.SetAutomationId(choice,$"compute.preset.{n}");
        presets.Children.Add(choice);
      }
    }
    UIElement content=presets==null?line:Col(line,presets);
    TextBlock cacheHint=null;
    if(id==WorkspaceCachePolicy.Id){
      cacheHint=Para("",Dim);
      cacheHint.Margin=new Thickness(2,5,6,1);
      content=Col(line,cacheHint);
    }
    var border=new Border{BorderThickness=new(0,0,0,1),BorderBrush=B(Line),Background=B(PanelBg),
      Child=content,Padding=M(6,7),Tag=id,MinWidth=compact?402:435};
    AutomationProperties.SetAutomationId(field,id);AutomationProperties.SetName(field,spec.Name);
    void Refresh(){
      name.Foreground=B(Modified(spec)?Blue:White);
      name.Text=spec.Name+(Dirty(spec)?"  ·":"");
      reset.IsEnabled=Modified(spec)||invalid.ContainsKey(id);
      if(cacheHint!=null){
        cacheHint.Text=WorkspaceCachePolicy.Describe((string)draft[id]);
        field.ToolTip=cacheHint.Text;
        AutomationProperties.SetHelpText(field,cacheHint.Text);
      }
      if(presets!=null)foreach(var b in presets.Children.OfType<Button>())
        b.Background=B(Equals(b.Tag,draft[id])?"#396AA3":"#363A41");
    }
    update[id]=Refresh;Refresh();
    return border;
  }
  FrameworkElement Field(PreferenceSpec spec){
    string id=spec.Id;object value=draft[id];
    switch(spec.Kind){
      case PreferenceKind.Choice:
        return Pick(spec.Choices,Array.IndexOf(spec.Choices,(string)value),i=>Set(id,spec.Choices[i]),147);
      case PreferenceKind.Toggle:{
        CheckBox check=null;
        check=Check((bool)value?"开启":"关闭",(bool)value,b=>{check.Content=b?"开启":"关闭";Set(id,b);});check.Width=132;
        return check;
      }
      case PreferenceKind.Number:{
        string Suffix(int number)=>id!="compute.workers"?spec.Unit.Trim():number switch{0=>"自动",1=>"串行",_=>"路"};
        var suffix=T(Suffix((int)value),Dim,11);suffix.Width=41;
        var control=new NumericField(value.ToString(),spec.Min,spec.Max,true,x=>{
          int n=int.Parse(x,CultureInfo.InvariantCulture);
          suffix.Text=Suffix(n);
          Set(id,n);
        },90);
        control.ToolTip=id=="compute.workers"?"0 自动分配　·　1 串行　·　2 到 32 路并行":$"{spec.Min} – {spec.Max}{spec.Unit}　·　拖动或输入数值";
        return Row(control,suffix);
      }
      case PreferenceKind.Color:return ColorField(spec);
      default:{
        Button button=null;button=Btn((string)value,()=>{
          StopRecording();recording=id;capture=button;button.Content="按下新组合…";button.Focus();Status();
        },false,"单击后按下新组合键，Esc 取消");button.Width=145;
        button.LostKeyboardFocus+=(_,_)=>{if(button==capture){StopRecording();Status();}};
        return button;
      }
    }
  }
  FrameworkElement ColorField(PreferenceSpec spec){
    string id=spec.Id;
    var hex=Box(invalid.GetValueOrDefault(id)??(string)draft[id],104);
    hex.MaxLength=7;hex.ToolTip="按 #RRGGBB 输入，例如 #83B9FA";
    AutomationProperties.SetName(hex,spec.Name+" 色值");
    var swatch=Btn("",()=>{});swatch.Width=37;swatch.Height=26;swatch.Padding=M(3,3);
    var chip=new Border{CornerRadius=new(2),BorderThickness=new(1),BorderBrush=B(Line),Width=28,Height=19};
    swatch.Content=chip;swatch.ToolTip="选择 "+spec.Name+" 的颜色";
    var menu=new Popup{Placement=PlacementMode.Bottom,PlacementTarget=swatch,StaysOpen=false,AllowsTransparency=true};
    swatch.Click+=(_,_)=>{
      if(menu.Child!=null){menu.IsOpen=true;return;}
      var choices=new UniformGrid{Columns=6};
      foreach(string c in new[]{(string)spec.Default,"#FFFFFF","#E6E9EE","#A8B0BC","#445367","#191C20",
        "#60B5FF","#FF936C","#BC9AFF","#81E8F7","#5CE3BF","#F9CC71","#B4D971","#F5728D","#FFA957","#B8A6FF","#A3F1AB","#61E6C6",
        "#0072B2","#D55E00","#009E73","#CC79A7","#F0E442","#000000"}){
        var tile=Btn("",()=>{hex.Text=c;menu.IsOpen=false;},false,c);
        tile.Width=32;tile.Height=28;tile.Padding=M(1,1);
        tile.Content=new Border{Background=Raw(c),Width=26,Height=21,CornerRadius=new(2)};
        AutomationProperties.SetName(tile,c);choices.Children.Add(tile);
      }
      menu.Child=new Border{Child=choices,Padding=M(6,6),Background=B(Back),BorderBrush=B(Line),BorderThickness=new(1)};
      menu.IsOpen=true;
    };
    swatch.Unloaded+=(_,_)=>menu.IsOpen=false;
    void CheckColor(){
      if(!spec.Accept(System.Text.Json.Nodes.JsonValue.Create(hex.Text),out var clean)){
        invalid[id]=hex.Text;hex.BorderBrush=B("#F5728D");Status();return;
      }
      invalid.Remove(id);hex.ClearValue(Control.BorderBrushProperty);chip.Background=Raw((string)clean);
      Set(id,clean);
    }
    chip.Background=Raw((string)draft[id]);
    if(invalid.ContainsKey(id))hex.BorderBrush=B("#F5728D");
    hex.TextChanged+=(_,_)=>CheckColor();
    return Row(swatch,hex);
    static SolidColorBrush Raw(string s)=>new((Color)ColorConverter.ConvertFromString(s));
  }
  internal void Set(string id,object value){
    if(rendering)return;
    if(!PreferenceCatalog.ById[id].Accept(JsonSerializer.SerializeToNode(value),out var clean)){
      Status(PreferenceCatalog.ById[id].Name+" 的值无效。");return;
    }
    if(Equals(draft[id],clean)){Status();return;}
    var next=new Dictionary<string,object>(draft){[id]=clean};
    Change(next);
    if(onlyChanged.IsChecked==true&&!Modified(PreferenceCatalog.ById[id]))Render(false);
  }
  void Change(Dictionary<string,object> next,bool record=true){
    if(record){undo.Push(new(draft));redo.Clear();}
    int oldScale=(int)draft["appearance.scale"];
    draft.Clear();foreach(var pair in next)draft[pair.Key]=pair.Value;
    int scale=(int)draft["appearance.scale"];
    if(oldScale!=scale){
      if(Math.Abs(scale-previousScale)>=25||scale>=135||scale<=80){
        seconds=15;timerBar.Visibility=Visibility.Visible;CountdownLabel();countdown.Start();
      }else KeepScale();
    }
    var live=new Dictionary<string,object>(draft);
    foreach(var spec in PreferenceCatalog.All.Where(s=>!s.Portable&&s.Group!="输入"))live[spec.Id]=baseline.Values[spec.Id];
    if(PreferenceKeys.Conflicts(draft).Any())foreach(var key in PreferenceCatalog.Keys)live[key.Id]=baseline.Values[key.Id];
    Preferences.Preview(new(live.ToFrozenDictionary()));
    preview.Refresh();
    Status();
  }
  internal void History(bool backwards){
    var source=backwards?undo:redo;var destination=backwards?redo:undo;
    if(source.Count==0)return;
    destination.Push(new(draft));invalid.Clear();Change(source.Pop(),false);Render(false);
  }
  void CountdownLabel()=>timerText.Text=$"{seconds} 秒后还原。Ctrl + 0 恢复 100%。";
  internal void CountdownTick(){if(--seconds<=0)RevertScale();else CountdownLabel();}
  internal void KeepScale(){countdown.Stop();timerBar.Visibility=Visibility.Collapsed;previousScale=(int)draft["appearance.scale"];}
  internal void RevertScale(){
    countdown.Stop();timerBar.Visibility=Visibility.Collapsed;
    var next=new Dictionary<string,object>(draft){["appearance.scale"]=previousScale};
    Change(next);KeepScale();Render(false);Status("已还原到 "+previousScale+"%。");
  }

  void Status(string explanation=null){
    if(rendering)return;
    int pending=PreferenceCatalog.All.Count(Dirty);
    bool deferred=pending>0&&!PreferenceCatalog.All.Any(s=>(s.Portable||s.Group=="输入")&&Dirty(s));
    count.Text=$"已修改 {PreferenceCatalog.All.Count(Modified)}　·　待应用 {pending}";
    foreach(var (name,b) in categories){
      int n=PreferenceCatalog.All.Count(s=>s.Group==name&&Modified(s));
      b.Content=name+(n>0?"  "+n:"");b.Background=B(name==category&&query.Text.Length==0?"#396AA3":Back);
    }
    foreach(var paint in update.Values)paint();
    undoBtn.IsEnabled=undo.Count>0;redoBtn.IsEnabled=redo.Count>0;
    var conflict=PreferenceKeys.Conflicts(draft).FirstOrDefault();
    bool canSave=recording==null&&invalid.Count==0&&conflict.First==null;
    ok.IsEnabled=canSave;apply.IsEnabled=canSave&&(pending>0||Preferences.Notice.Length>0);
    message.Foreground=B(!canSave||explanation!=null?Gold:pending>0?Blue:Dim);
    message.Text=explanation??(recording!=null?"正在录制，按 Esc 取消。":
      invalid.Count>0?"请修正「"+PreferenceCatalog.ById[invalid.Keys.First()].Name+"」的色值，格式为 #RRGGBB。":
      conflict.First!=null?$"快捷键冲突　{draft[conflict.First.Id]}　{conflict.First.Name} / {conflict.Second.Name}":
      deferred?(compact?"待应用　·　Esc 取消":"更改尚未生效，点击「应用」或「确定」保存。"):
      pending>0?(compact?"预览中　·　取消可还原":"正在预览　·　取消将还原到最近一次应用的设置。"):
        (compact?"Ctrl + F 搜索　·　Esc 取消":"仅保存在本机　·　Ctrl + F 搜索　·　Esc 取消"));
    message.ToolTip=message.Text;
  }
  void StopRecording(){
    if(capture!=null&&recording!=null)capture.Content=draft[recording];
    capture=null;recording=null;
  }
  void HandleKeys(object sender,KeyEventArgs e){
    var key=e.Key==Key.System?e.SystemKey:e.Key;
    var mods=Keyboard.Modifiers;
    if(key is Key.ImeProcessed or Key.DeadCharProcessed)return;
    if(recording!=null){
      e.Handled=true;
      if(key==Key.Escape){StopRecording();Status();return;}
      if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift)return;
      var value=PreferenceKeys.Format(key,mods);string id=recording;
      if(!PreferenceKeys.Valid(PreferenceCatalog.ById[id],value)){
        Status("此组合已保留或不可用，请按含 Ctrl、Shift 或 Alt 的字母组合。");return;
      }
      var btn=capture;StopRecording();btn.Content=value;Set(id,value);return;
    }
    if(key==Key.Escape){
      if(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})return;
      if(Keyboard.FocusedElement is TextBox t&&t.Parent is NumericField)return;
      e.Handled=true;if(ConfirmingScale)RevertScale();else Close();return;
    }
    if(mods!=ModifierKeys.Control)return;
    switch(key){
      case Key.D0:Set("appearance.scale",100);KeepScale();Render(false);break;
      case Key.F:query.Focus();query.SelectAll();break;
      case Key.Enter:
        if(ConfirmingScale)KeepScale();else{ok.Focus();Save(true);}break;
      case Key.Z or Key.Y when Keyboard.FocusedElement is not TextBoxBase:History(key==Key.Z);break;
      default:return;
    }
    e.Handled=true;
  }
  string Diff(IEnumerable<KeyValuePair<string,object>> changes)=>string.Join("\n",changes.Select(pair=>{
    var spec=PreferenceCatalog.ById[pair.Key];
    return $"{spec.Group}　·　{spec.Name}　　 {spec.Show(draft[spec.Id])}  →  {spec.Show(pair.Value)}";
  }));
  internal Dictionary<string,object> ResetValues(bool all)=>PreferenceCatalog.All.Where(s=>
    (all?s.Portable&&s.Group!="快捷键":s.Group==category)&&(Modified(s)||invalid.ContainsKey(s.Id))).ToDictionary(s=>s.Id,s=>s.Default);
  void Reset(bool all){
    var changes=ResetValues(all);
    if(changes.Count==0){Status("所选范围已经使用默认值。");return;}
    string title=all?"恢复全部界面首选项":"恢复「"+category+"」";
    if(!Review(title,Diff(changes),"恢复并预览"))return;
    ApplyDiff(changes);
  }
  internal void ApplyDiff(Dictionary<string,object> changes){
    var next=new Dictionary<string,object>(draft);
    foreach(var pair in changes){invalid.Remove(pair.Key);next[pair.Key]=pair.Value;}
    Change(next);Render(false);
  }
  bool Review(string title,string text,string confirm){
    var dialog=Dialog(this,title,630,475);
    var body=Box(text);body.IsReadOnly=true;body.VerticalContentAlignment=VerticalAlignment.Top;
    body.TextWrapping=TextWrapping.Wrap;body.Padding=M(12,9);body.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
    var cancel=Btn("取消",()=>dialog.DialogResult=false);cancel.IsCancel=true;
    var accept=Btn(confirm,()=>dialog.DialogResult=true,true);
    dialog.Content=Docked(body,Block(T(title,White,16,true),Back,8),Block(Wrap(cancel,accept),PanelBg,7));
    return dialog.ShowDialog()==true;
  }
  internal bool Save(bool close){
    if(Keyboard.FocusedElement is TextBox{Parent:NumericField number}&&!number.CommitInput()){
      Status("请先输入有效的数字。");return false;
    }
    if(!ok.IsEnabled)return false;
    if(ConfirmingScale){Status("请先保留或还原缩放。");return false;}
    try{
      var original=baseline;var submitting=new Dictionary<string,object>(draft);
      PreferenceSave saved=null;
      for(int attempt=0;attempt<3;attempt++){
        saved=Preferences.Store.Commit(original,submitting);
        if(saved.Conflicts.Count==0)break;
        var changes=saved.Conflicts.Select(c=>$"{c.Field.Name}　　本次 {c.Field.Show(c.Mine)}　　磁盘 {c.Field.Show(c.Disk)}");
        if(!Review("其他窗口也修改了这些设置",string.Join("\n",changes)+"\n\n确认会采用本次的值，取消会保留预览和磁盘原值。","采用本次的值")){
          Status("未写入。可取消预览并重新打开首选项以查看磁盘值。");return false;
        }
        var merged=saved.Snapshot.Edit();
        foreach(var s in PreferenceCatalog.All.Where(s=>!Equals(original.Values[s.Id],submitting[s.Id])))merged[s.Id]=submitting[s.Id];
        submitting=merged;original=saved.Snapshot;
      }
      if(saved==null||saved.Conflicts.Count!=0){Status("其他窗口仍在修改设置，请稍后重试。");return false;}
      var final=saved.Snapshot;
      if(Preferences.SafeStart){
        var safe=final.Edit();
        foreach(var spec in PreferenceCatalog.All.Where(s=>s.Portable&&!Dirty(s)))safe[spec.Id]=baseline.Values[spec.Id];
        final=new(safe.ToFrozenDictionary());
      }
      baseline=rollback=final;Preferences.Accept(final);
      draft.Clear();foreach(var pair in final.Values)draft[pair.Key]=pair.Value;
      undo.Clear();redo.Clear();KeepScale();
      if(close)Close();
      else{Render(false);preview.Refresh();Status("已应用。继续调整时，取消将还原到这里。");}
      return true;
    }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException){
      Status(e is InvalidDataException?e.Message:"写入失败。请检查本机目录权限或磁盘空间，预览仍保留。");return false;
    }
  }
  void Import(){
    var pick=new Microsoft.Win32.OpenFileDialog{Filter="外观与按键配置|*.json"};
    if(pick.ShowDialog(this)!=true)return;
    try{
      var preflight=PreferenceStore.Inspect(pick.FileName,draft);
      string text="可应用 "+preflight.Accepted.Count+" 项　·　跳过 "+preflight.Warnings.Count+" 项\n\n"+Diff(preflight.Accepted);
      if(preflight.Warnings.Count>0)text+="\n\n跳过的内容\n"+string.Join("\n",preflight.Warnings);
      if(Review("导入配置预检",text,preflight.Accepted.Count>0?"导入并预览":"返回")&&preflight.Accepted.Count>0)ApplyDiff(preflight.Accepted);
    }catch(Exception e)when(e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException or ArgumentException){
      Status(e is InvalidDataException?e.Message:"配置文件无法读取，请检查格式与权限。");
    }
  }
  void Export(){
    if(!ok.IsEnabled){Status("请先处理当前错误再导出。");return;}
    var pick=new Microsoft.Win32.SaveFileDialog{Filter="外观与按键配置|*.json",FileName="原神排轴-外观与按键.json"};
    if(pick.ShowDialog(this)!=true)return;
    try{
      Atomic(pick.FileName,PreferenceStore.Export(draft));
      Status("已导出当前外观、显示和快捷键。工作区模板请在「布局」菜单中单独导出。");
    }catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException){Status("无法导出，请检查目标位置。");}
  }
}
