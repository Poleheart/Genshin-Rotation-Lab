namespace Rotation;

sealed partial class GuideReader {
  void ClearSearch(){
    quiet=true;
    Search.Clear();category.SelectedIndex=0;filter.SelectedIndex=0;
    quiet=false;hide=false;browse=true;LayoutGuide();Lookup(true);
  }
  void Lookup(bool reset){
    if(index==null||quiet)return;
    if(reset)more=42;
    var q=Search.Text.Trim();var kind=category.SelectedIndex>0?category.SelectedItem as string:null;
    working?.Cancel();working?.Dispose();
    working=new();
    int id=++revision;
    string context=session.Latest.Id;
    var token=working.Token;
    var recent=session.Marks.Recent.ToArray();
    var scope=filter.SelectedIndex;
    allowed=scope switch{
      1=>new(session.Marks.Favorites),
      2=>new(recent),
      3=>index.Pages.Where(p=>p.Legacy).Select(p=>p.Id).ToHashSet(),
      4=>new HashSet<string>{context},
      _=>null
    };
    var pick=allowed;
    int limit=more;
    var ix=index;
    Waiting=SearchAsync();
    async Task SearchAsync(){
      try{
        if(q.Length!=0)await Task.Delay(65,token);
        var hits=await Task.Run(()=>ix.Search(q,kind,context,limit+1,pick,token),token);
        if(token.IsCancellationRequested||id!=revision)return;
        if(scope==2&&q=="")hits=hits.OrderBy(h=>Array.IndexOf(recent,h.Page.Id)).ToList();
        quiet=true;
        try{
          var first=Matches.Items.Count==0?null:Matches.Items[0] as ListBoxItem;
          bool overflow=hits.Count>limit;
          int preserve=Matches.Items.Count;
          if(reset||first==null||first.Tag is not GuideHit keep||keep!=hits.FirstOrDefault()||Matches.Items.Count>hits.Count){Matches.Items.Clear();preserve=0;}
          for(int i=preserve;i<Math.Min(limit,hits.Count);i++)Matches.Items.Add(ResultItem(hits[i]));
          if(reset&&Matches.Items.Count>0)Matches.ScrollIntoView(Matches.Items[0]);
          var label=q==""?"目录":q.Length>12?"搜索结果":("搜索  "+q);
          resultTitle.Text=label+"    "+(overflow?"前 "+limit+" 项":hits.Count+" 项");
          moreButton.Visibility=overflow?Visibility.Visible:Visibility.Collapsed;
          count.Text="离线  ·  "+ix.Pages.Length+" 项";
          if(hits.Count==0){
            string hint=scope==1?"还没有符合条件的收藏。":scope==2&&!session.Marks.History?"最近阅读默认关闭，可从更多菜单开启。":
              "找不到对应条目。试试技能名、两个短词或节点编号。";
            var empty=Col(Para(hint),Btn("清除筛选",ClearSearch));
            if(q!="")foreach(var suggestion in ix.Suggest(q)){
              var labelButton=Btn(suggestion.Title,()=>Visit(new(suggestion.Id)));
              labelButton.HorizontalContentAlignment=HorizontalAlignment.Left;empty.Children.Add(labelButton);
            }
            Matches.Items.Add(new ListBoxItem{Focusable=false,Content=empty,Background=B(PanelBg)});
          }
        }finally{quiet=false;}
      }catch(OperationCanceledException) when(token.IsCancellationRequested){}
      catch(Exception ex) when(ex is ArgumentException or InvalidOperationException){
        if(id==revision)resultTitle.Text="搜索失败，请调整筛选后重试。";
      }
    }
  }
  ListBoxItem ResultItem(GuideHit h){
    var p=h.Page;var title=T(p.Title,White,13,true);
    string text=h.Excerpt.ReplaceLineEndings(" ");
    if(text.Length>72)text=text[..71]+"…";
    var excerpt=Para(text);excerpt.MaxHeight=40;excerpt.TextTrimming=TextTrimming.CharacterEllipsis;
    var kind=T((p.Legacy?"旧版 · ":"")+p.Kind,p.Legacy?Gold:Green,11);
    var cell=Col(Docked(title,right:kind),excerpt);
    ((DockPanel)cell.Children[0]).Background=Brushes.Transparent;
    cell.Margin=M(4,3);
    var button=new ListBoxItem{Tag=h,Content=cell,ToolTip=p.Origin+"　"+p.Id,Padding=M(2,2),
      Foreground=B(White),Background=B(current?.Id==p.Id?"#314D61":Back),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    button.PreviewMouseLeftButtonDown+=(_,e)=>{if(button.IsSelected){Visit(new(h.Page.Id,h.Key));e.Handled=true;}};
    NameControl(button,p.Title+"　"+p.Kind);
    return button;
  }
  static readonly string prefix="manual://";
  internal static string StableLink(GuidePage page,string key)=>prefix+Handbook.Edition+"/"+page.Id+
    (!string.IsNullOrEmpty(key)&&page.Rows.Any(r=>r.Key==key)?"#"+key:"");
  internal static GuideFocus ResolveLink(HandbookIndex ix,string text){
    if(!text.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return null;
    var bits=text[prefix.Length..].Split('#',2);
    var version=Regex.Match(bits[0],@"^H[0-9]+/",RegexOptions.IgnoreCase);
    string id=bits[0][version.Length..];
    string anchor=bits.Length==2?bits[1]:"";
    var message="";
    if(!ix.ById.TryGetValue(id,out var page))message="本机版本没有这个条目，请按名称或节点编号查找。";
    else if(version.Success&&!version.Value.Equals(Handbook.Edition+"/",StringComparison.OrdinalIgnoreCase))
      message="链接属于另一版手册，下面可打开本机版本的同名编号。";
    else if(anchor!=""&&!page.Rows.Any(r=>r.Key==anchor))
      message="条目存在，但当前版本没有指定字段。请在下方打开本机条目并核对字段名。";
    else return new(id,anchor);
    return new("",Live:new GuidePage("","链接与当前版本不同","版本提示",message,Origin:"内置目录  /  "+Handbook.Edition){
      Related=page==null?["faq/flow"]:[id]
    });
  }
  async void OpenFirst(){
    var requested=revision;
    await Waiting;
    if(index==null||requested!=revision)return;
    if(ResolveLink(index,Search.Text.Trim()) is {} at){Visit(at);return;}
    if(Matches.Items.Count>0&&Matches.Items[0] is ListBoxItem{Tag:GuideHit hit})Visit(new(hit.Page.Id,hit.Key));
  }
  internal void Visit(GuideFocus at){
    if(at==null)return;
    if(index==null){pending=at;return;}
    if(cursor<0||at!=current){
      if(cursor+1<visited.Count)visited.RemoveRange(cursor+1,visited.Count-cursor-1);
      visited.Add(at);if(visited.Count>70)visited.RemoveAt(0);
      cursor=visited.Count-1;
    }
    Render(at);
  }
  internal void Traverse(int delta){
    int target=cursor+delta;
    if(target<0||target>=visited.Count)return;
    cursor=target;Render(visited[cursor]);
  }
  void SetNav(){
    back.IsEnabled=cursor>0;next.IsEnabled=cursor>=0&&cursor<visited.Count-1;
    star.IsEnabled=current!=null&&index.ById.ContainsKey(current.Id);
    star.Content=star.IsEnabled&&session.Marks.Favorites.Contains(current.Id)?"★ 已收藏":"☆ 收藏";
    star.Foreground=B(star.Content.ToString().StartsWith("★")?Gold:White);
    compare.IsEnabled=Page!=null;
    compare.Content=opposite==null?"对比":"结束对比";
  }
  internal void ToggleStar(){
    if(!star.IsEnabled)return;
    session.Marks.Star(index,current.Id);SetNav();
    if(filter.SelectedIndex==1)Lookup(true);
    notice.Text=session.Marks.Alert!=""?session.Marks.Alert:star.Content+"　"+Page.Title;
  }
  void CopyLink(){
    if(index==null||current==null||!index.ById.TryGetValue(current.Id,out var published)){
      notice.Text="当前临时条目没有可复制的内置链接。";return;
    }
    var link=StableLink(published,current.Key);
    try{Clipboard.SetText(link);notice.Text="已复制　"+link;}
    catch(System.Runtime.InteropServices.ExternalException){notice.Text="剪贴板正忙　"+link;}
  }
  void OpenOptions(){
    if(index==null)return;
    var menu=new ContextMenu{Placement=PlacementMode.MousePoint};
    void Item(string label,Action fn){
      var row=new MenuItem{Header=label};row.Click+=(_,_)=>fn();menu.Items.Add(row);
    }
    Item("当前对象",()=>Visit(session.Latest));
    Item("页内查找　Ctrl + F",()=>ShowFind(!showFinder));
    Item("复制链接",CopyLink);
    if(!separate)Item("独立窗口",()=>session.Owner.ShowGuide(current,true));
    menu.Items.Add(new Separator());
    var b=session.Marks;
    Item(b.History?"关闭并清空最近阅读":"在本机记录最近 30 个条目",()=>{
      b.KeepHistory(index,!b.History);Lookup(true);
      notice.Text=b.History?"记录内置条目编号，不保存搜索词。":"已关闭并清空最近阅读。";
    });
    if(b.Recent.Count>0)Item("清空最近阅读",()=>{b.Recent.Clear();b.Save(index);Lookup(true);});
    if(b.Favorites.Count>0){
      var confirm=new MenuItem{Header="清空收藏"};
      var yes=new MenuItem{Header="确认清空 "+b.Favorites.Count+" 个收藏"};
      yes.Click+=(_,_)=>{b.Favorites.Clear();b.Save(index);SetNav();Lookup(true);};
      confirm.Items.Add(yes);menu.Items.Add(confirm);
    }
    Item("简短操作帮助",session.Owner.ManualFallback);
    menu.IsOpen=true;
  }
}
