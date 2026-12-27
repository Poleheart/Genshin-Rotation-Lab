using System.Windows.Documents;

namespace Rotation;

sealed partial class GuideReader:Border {
  readonly GuideSession session;
  readonly bool separate;
  internal bool Pinned {get;private set;}
  internal readonly TextBox Search=Box(),Find=Box();
  internal readonly ListBox Matches=new(){BorderThickness=new Thickness(0),Background=B(Back),HorizontalContentAlignment=HorizontalAlignment.Stretch};
  internal readonly Border Document=Block(null,Back);
  readonly Border sidebar=Block(null),splitter=Block(null,Line),right=Block(null,Back);
  readonly ColumnDefinition listWidth=new(){Width=new(289)},gap=new(){Width=new(1)};
  readonly ScrollViewer text=Scroll(null);
  readonly StackPanel article=Col();
  readonly TextBlock count=T("",Dim,11),notice=T("",Dim,11);
  readonly TextBlock placeholder=T("搜节点、角色、动作或问题…",Dim,12);
  readonly ComboBox category=new(){MinWidth=83,Margin=M(3,2),MinHeight=27};
  readonly ComboBox filter=Pick(["所有条目","已收藏","最近阅读","旧版兼容","当前节点"],w:104);
  readonly Button back,next,star,pin,compare,catalog;
  readonly Grid shell=new();
  readonly DockPanel reading;
  readonly WrapPanel buttons;
  readonly List<GuideFocus> visited=[];
  int cursor=-1,revision,more=42;
  GuideFocus current,pending;
  GuidePage opposite;
  HandbookIndex index;
  bool quiet,narrow,browse,loading,showFinder;
  string comparison="";
  CancellationTokenSource working;
  Button moreButton;
  TextBlock resultTitle;
  HashSet<string> allowed;
  internal GuidePage Page {get;private set;}
  internal GuideFocus Position=>current;
  internal HandbookIndex Index=>index;
  internal int ResultCount=>Matches.Items.Count;
  internal Task Waiting {get;private set;}=Task.CompletedTask;
  static void NameControl(DependencyObject target,string name)=>System.Windows.Automation.AutomationProperties.SetName(target,name);
  internal GuideReader(GuideSession session,bool separate=false){
    this.session=session;this.separate=separate;
    Background=B(Back);ClipToBounds=true;
    Button Tool(string name,string hint,Action action){
      var b=Btn(name,action,false,hint);b.Padding=M(8,5);NameControl(b,hint);return b;
    }
    back=Tool("←","后退  Alt + ←",()=>Traverse(-1));
    next=Tool("→","前进  Alt + →",()=>Traverse(1));
    var home=Tool("首页","从第一条命中开始",()=>Visit(new("faq/flow")));
    var here=Tool("当前对象","回到最近一次 F1 查询的对象",()=>Visit(session.Latest));
    star=Tool("☆ 收藏","收藏当前内置条目",ToggleStar);
    pin=Tool("固定","固定本页，下次 F1 另开阅读区",()=>{
      Pinned=!Pinned;pin.Content=Pinned?"已固定":"固定";pin.Foreground=B(Pinned?Green:White);
      notice.Text=Pinned?"已固定。新的上下文查询将在其他阅读区打开。":"已取消固定";
    });
    compare=Tool("对比","保留本篇，在旁边阅读下一篇",Compare);
    catalog=Tool("目录","展开或隐藏目录",()=>{if(narrow)browse=!browse;else hide=!hide;LayoutGuide();});
    var options=Tool("⋯","阅读设置与最近阅读",OpenOptions);
    var launch=Tool("独立窗口","在另一个窗口打开本页",()=>session.Owner.ShowGuide(current,true));
    var findButton=Tool("页内查找","页内查找  Ctrl + F",()=>ShowFind(!showFinder));
    var copyButton=Tool("复制链接","复制条目链接。可粘贴到手册搜索框。",CopyLink);
    buttons=Wrap(back,next,home,here,star,pin,compare,findButton,copyButton);
    if(!separate)buttons.Children.Add(launch);
    buttons.Children.Add(options);
    var query=new Grid();query.Children.Add(Search);query.Children.Add(placeholder);
    placeholder.IsHitTestVisible=false;placeholder.Margin=M(11,0);Search.MaxLength=280;
    Search.ToolTip="Ctrl + K 搜索。输入两个关键词可缩小范围，按 Enter 打开第一项。";
    Find.MaxLength=100;NameControl(Search,"搜索使用手册");NameControl(Find,"当前条目查找");
    NameControl(filter,"筛选收藏与版本");NameControl(category,"手册分类");NameControl(Matches,"条目列表");
    var bar=Docked(query,left:Row(catalog,T("使用手册",Green,14,true)),right:Tool("清空","清空搜索并恢复所有分类",ClearSearch));
    var header=Col(Block(bar,Bar,4),Block(buttons,PanelBg,3));
    searchPanel=Docked(Find,left:T("查找",Dim),right:Row(Tool("上一处","上一处匹配",()=>StepFind(-1)),Tool("下一处","下一处匹配",()=>StepFind(1)),Tool("×","关闭查找",()=>ShowFind(false))));
    searchPanel.Visibility=Visibility.Collapsed;
    var caption=Docked(category,right:filter);
    resultTitle=T("正在整理离线条目…",Dim,12);
    moreButton=Tool("更多结果","再显示 50 条结果",()=>{more+=50;Lookup(false);});
    moreButton.Visibility=Visibility.Collapsed;
    sidebar.Child=Docked(Matches,Col(caption,resultTitle),Docked(count,right:moreButton));
    ScrollViewer.SetHorizontalScrollBarVisibility(Matches,ScrollBarVisibility.Disabled);
    text.Content=article;text.Background=B(Back);text.Focusable=false;
    Document.Child=text;
    right.Child=Document;
    reading=Docked(right,searchPanel);
    shell.ColumnDefinitions.Add(listWidth);shell.ColumnDefinitions.Add(gap);shell.ColumnDefinitions.Add(new());
    Place(shell,sidebar,0);Place(shell,splitter,1);Place(shell,reading,2);
    Child=Docked(shell,header,Block(notice,PanelBg,1));
    notice.ToolTip="离线随包手册。不会把当前方案、练度或搜索文字发给模型。";
    Search.TextChanged+=(_,_)=>{
      placeholder.Visibility=Search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
      if(!quiet){browse=true;hide=false;LayoutGuide();Lookup(true);}
    };
    Search.PreviewKeyDown+=(_,e)=>{
      if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){OpenFirst();e.Handled=true;}
      if(e.Key==Key.Down&&Matches.Items.Count!=0){(Matches.Items[0] as ListBoxItem)?.Focus();e.Handled=true;}
    };
    category.SelectionChanged+=(_,_)=>{if(!quiet)Lookup(true);};
    filter.SelectionChanged+=(_,_)=>{if(!quiet)Lookup(true);};
    Matches.SelectionChanged+=(_,_)=>{
      if(quiet||Matches.SelectedItem is not ListBoxItem {Tag:GuideHit h})return;
      Visit(new(h.Page.Id,h.Key));
    };
    Matches.PreviewKeyDown+=(_,e)=>{
      if(e.Key==Key.Enter&&Matches.SelectedItem is ListBoxItem {Tag:GuideHit h}){Visit(new(h.Page.Id,h.Key));e.Handled=true;}
    };
    Find.TextChanged+=(_,_)=>HighlightRows();
    Find.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){StepFind(Keyboard.Modifiers==ModifierKeys.Shift?-1:1);e.Handled=true;}};
    PreviewKeyDown+=OnReaderKey;
    Loaded+=async(_,_)=>{session.KeymapChanged+=RefreshGuide;await Ready();};
    Unloaded+=(_,_)=>{session.KeymapChanged-=RefreshGuide;working?.Cancel();};
    SizeChanged+=(_,e)=>{
      bool small=e.NewSize.Width<690;
      if(small!=narrow){narrow=small;browse=false;}
      LayoutGuide();
    };
    article.Children.Add(T("正在打开使用手册…",Dim,14));SetNav();
  }
  readonly DockPanel searchPanel;
  void LayoutGuide(){
    bool list=narrow?browse:!hide;
    catalog.Content=narrow&&browse?"正文":list?"收起目录":"目录";
    listWidth.Width=list?new GridLength(narrow?Math.Max(0,ActualWidth):Math.Clamp(ActualWidth*.31,240,334)):new GridLength(0);
    gap.Width=new GridLength(list&&!narrow?1:0);
    sidebar.Visibility=list?Visibility.Visible:Visibility.Collapsed;
    reading.Visibility=narrow&&browse?Visibility.Collapsed:Visibility.Visible;
    if(opposite!=null){
      bool side=reading.ActualWidth>720;
      if(comparison!=(side?"wide":"compact"))DrawComparison(side);
    }
  }
  bool hide;
  int keys=-1;
  void RefreshGuide()=>_=Ready();
  async Task Ready(){
    if(index!=null&&keys==session.KeyRevision){Lookup(false);return;}
    if(loading)return;loading=true;
    try{
      do{
        keys=session.KeyRevision;
        index=await session.Load();
      }while(keys!=session.KeyRevision);
      quiet=true;
      var activeKind=category.SelectedItem as string;
      var kinds=new[]{"所有分类"}.Concat(index.Pages.Select(p=>p.Kind).Distinct()).ToArray();
      category.ItemsSource=kinds;
      category.SelectedIndex=Math.Max(0,Array.IndexOf(kinds,activeKind));quiet=false;
      var first=pending??current??session.Latest??new("faq/flow");
      pending=null;Visit(first);Lookup(false);
    }catch(Exception){
      article.Children.Clear();
      article.Children.Add(Col(T("暂时无法加载手册",Gold,16,true),Para("不会修改你的方案。可以重试，或先打开简短帮助。"),
        Wrap(Btn("重新加载",async()=>{index=null;await Ready();}),Btn("简短帮助",session.Owner.ManualFallback))));
      resultTitle.Text="离线条目不可用";
    }finally{loading=false;}
  }
  void OnReaderKey(object sender,KeyEventArgs e){
    if(e.Handled)return;
    var key=e.Key==Key.System?e.SystemKey:e.Key;
    if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.K){Search.Focus();Search.SelectAll();}
    else if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.F)ShowFind(true);
    else if(Keyboard.Modifiers==ModifierKeys.Alt&&key is Key.Left or Key.Right)Traverse(key==Key.Left?-1:1);
    else if(key==Key.Escape&&showFinder)ShowFind(false);
    else if(key==Key.Escape&&narrow&&browse){browse=false;LayoutGuide();}
    else if(key==Key.Escape&&separate)Window.GetWindow(this)?.Close();
    else return;
    e.Handled=true;
  }
}
