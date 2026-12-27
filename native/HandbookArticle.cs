using System.Windows.Documents;

namespace Rotation;

sealed partial class GuideReader {
  readonly List<(Border Border,string Text,string Key,bool Focus)> rows=[];
  readonly List<int> found=[];
  int active=-1;
  static TextBlock Body(string value,string color=White,double size=13,bool bold=false){
    var t=T(value,color,size,bold);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;
    t.LineHeight=Math.Ceiling(size*1.68);t.VerticalAlignment=VerticalAlignment.Top;return t;
  }
  void Render(GuideFocus at){
    current=at;
    Page=at.Live??index.ById.GetValueOrDefault(at.Id)??new GuidePage("","条目暂不可用","版本提示",
      "当前版本没有该内置条目。请检查对象编号、模组版本，或从搜索框按名称查询。");
    if(at.Live==null&&(at.Id.StartsWith("cmd/")||at.Id.StartsWith("pref/")))
      Page=session.Owner.CurrentGuideCommands().FirstOrDefault(p=>p.Id==at.Id)??Page;
    var page=Page;
    bool known=index.ById.ContainsKey(at.Id);
    if(known&&at.Live==null)session.Marks.Record(index,page.Id);
    browse=false;LayoutGuide();
    SetNav();rows.Clear();article.Children.Clear();
    article.Margin=new Thickness(14,14,14,22);
    if(at.Title!="")article.Children.Add(Block(Body("查询对象　"+at.Title,Blue,12),PanelBg,4));
    if(at.Live!=null&&page.Kind is not ("样例预览" or "版本提示"))article.Children.Add(Body("此页包含当前选择的只读快照。修改后按 F1 重新取值。",Gold,12));
    var info=Wrap(T(page.Kind,Green,12,true),T(page.Origin,Dim,12));
    if(page.Legacy)info.Children.Add(T("兼容旧图",Gold,12,true));
    article.Children.Add(info);
    var title=Body(page.Title,White,21,true);title.Margin=new Thickness(4,2,2,6);
    article.Children.Add(title);
    var summary=Block(Body(page.Summary,White,14),PanelBg,8);
    summary.Margin=new Thickness(3,2,3,10);
    summary.BorderThickness=new Thickness(3,0,0,0);summary.BorderBrush=B(page.Legacy?Gold:Green);
    article.Children.Add(summary);rows.Add((summary,page.Title+page.Summary,"",false));
    if(page.Id=="keys/editor"&&index.Pages.Any(p=>p.Kind=="操作命令")){
      var chord=Wrap();
      foreach(string id in new[]{"editor.actions.add","editor.blueprint","help.manual","editor.optimizer","editor.battlefield","editor.curves","editor.debug"}){
        if(index.ById.TryGetValue("cmd/"+id,out var cmd))chord.Children.Add(Btn(cmd.Title,()=>Visit(new(cmd.Id)),false,session.Owner.WorkspaceCommands().FirstOrDefault(c=>c.Id==id).Reason));
      }
      article.Children.Add(chord);
    }
    if(known&&at.Live==null)LessonLink(page);
    string prev="";
    FrameworkElement highlight=null;
    foreach(var row in page.Rows){
      bool focus=at.Key!=""&&row.Key==at.Key;
      if(row.Side!=""&&prev!=row.Side){
        var h=Body(row.Side=="可展开"?"可选参数":row.Side,Green,14,true);h.Margin=new Thickness(5,13,3,1);article.Children.Add(h);
      }
      prev=row.Side;
      var item=ArticleRow(row,focus);
      rows.Add((item,row.Label+row.Body+row.Key,row.Key,focus));
      article.Children.Add(item);
      if(focus)highlight??=item;
    }
    var related=Wrap();
    foreach(var id in page.Related.Distinct().Where(id=>index.ById.ContainsKey(id))){
      var link=index.ById[id];
      var b=Btn(link.Title,()=>Visit(new(link.Id)),false,link.Kind+"　"+link.Summary);
      b.Foreground=B(Blue);b.Content=Body(link.Title,Blue,12);
      related.Children.Add(b);
    }
    if(known&&page!=index.ById[at.Id]&&at.Live!=null)related.Children.Add(Btn("内置默认值",()=>Visit(new(at.Id))));
    if(related.Children.Count>0)article.Children.Add(Col(Body("继续阅读",Green,14,true),related));
    if(page.Files.Count>0){
      article.Children.Add(Body("随包样例  ·  只读预览",Green,14,true));
      foreach(string file in page.Files){
        var preview=Btn(Path.GetFileName(file),()=>Preview(page,file),false,file);
        preview.HorizontalContentAlignment=HorizontalAlignment.Left;
        article.Children.Add(preview);
      }
    }
    if(known&&at.Live==null&&Handbook.WebReference(page.Reference) is Uri web){
      var reference=Btn("外部资料  ·  "+web.Host+"  ↗",()=>{
        try{Process.Start(new ProcessStartInfo(web.AbsoluteUri){UseShellExecute=true});}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){
          notice.Text="无法打开默认浏览器。可在资料来源中核对链接。";
        }
      },false,"使用默认浏览器打开  "+web.AbsoluteUri);
      article.Children.Add(Wrap(reference));
    }
    if(known)article.Children.Add(Body("编号　"+at.Id,Dim,11));
    notice.Text=index.Recovery.Length>0?index.Recovery:session.Marks.Alert.Length>0?session.Marks.Alert:session.Build+"    /    "+Handbook.Edition+"    /    "+page.Kind+
      (at.Key!=""?"    /    "+at.Key:"");
    foreach(var b in Matches.Items.OfType<ListBoxItem>())b.Background=B(b.Tag is GuideHit h&&h.Page.Id==at.Id?"#314D61":Back);
    if(showFinder)ShowFind(false);
    text.ScrollToTop();
    if(highlight!=null)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(current==at&&highlight.IsLoaded)highlight.BringIntoView();}));
  }
  Border ArticleRow(GuideRow row,bool focus){
    var section=Col();
    if(row.Label!=""){
      var head=Wrap(Body(row.Label,row.Side==""?Blue:White,13,true));
      if(row.Key!=""&&!row.Key.Equals(row.Label,StringComparison.OrdinalIgnoreCase))head.Children.Add(Body(row.Key,Dim,11));
      section.Children.Add(head);
    }
    section.Children.Add(Body(row.Body,row.Label==""?White:Dim,13));
    var box=Block(section,focus?"#26435D":Back,4);
    box.BorderBrush=B(focus?Blue:Line);box.BorderThickness=focus?new Thickness(3,0,0,1):new Thickness(0,0,0,1);
    return box;
  }
  void Preview(GuidePage page,string file){
    if(!index.ById.TryGetValue(page.Id,out var source)||!source.Files.Contains(file)||!file.StartsWith("examples/",StringComparison.Ordinal)||file.Contains("..")||Path.IsPathRooted(file))return;
    try{
      string path=Path.GetFullPath(file,Root);
      if(!path.StartsWith(Path.GetFullPath(Path.Combine(Root,"examples"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return;
      using var stream=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read));
      char[] part=new char[14000];int n=stream.ReadBlock(part,0,part.Length);
      var body=new string(part,0,n);
      var doc=new GuidePage("",Path.GetFileName(file),"样例预览","仅展示随包文件的内容"+(stream.EndOfStream?"":"开头 14,000 个字符")+"。未导入或运行此文件。",Origin:"本机文件  /  文本")
        .Add(file,body);
      Visit(new("",Live:doc with{Related=[page.Id]}));
    }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){notice.Text="未能读取对应的随包样例。"; }
  }
  internal void Compare(){
    if(Page==null)return;
    opposite=opposite==null?Page:null;
    DrawComparison(reading.ActualWidth>720);SetNav();
    notice.Text=opposite==null?"已结束对比。":"已保留「"+opposite.Title+"」，请选择另一项。";
  }
  void DrawComparison(bool side){
    right.Child=null;
    if(Document.Parent is Panel host)host.Children.Remove(Document);
    if(opposite==null){right.Child=Document;comparison="";return;}
    var fixedPage=Col(Body("保留对照",Gold,12,true),Body(opposite.Title,White,18,true),Body(opposite.Summary));
    foreach(var row in opposite.Rows)fixedPage.Children.Add(ArticleRow(row,false));
    right.Child=Split(side,Scroll(Block(fixedPage,Back,9)),Document,.47,45,45);
    comparison=side?"wide":"compact";
  }
  void ShowFind(bool on){
    showFinder=on;searchPanel.Visibility=on?Visibility.Visible:Visibility.Collapsed;
    if(on){Find.Focus();Find.SelectAll();HighlightRows();}
    else{Find.Clear();HighlightRows();}
  }
  void HighlightRows(){
    active=-1;found.Clear();
    string q=HandbookIndex.Plain(Find.Text);
    for(int i=0;i<rows.Count;i++){
      var row=rows[i];bool match=q!=""&&HandbookIndex.Plain(row.Text).Contains(q,StringComparison.Ordinal);
      if(match)found.Add(i);
      row.Border.Background=B(match?"#5C4725":row.Focus?"#26435D":i==0?PanelBg:Back);
    }
    if(q!=""){notice.Text=found.Count+" 处相关内容";StepFind(1);}
  }
  void StepFind(int way){
    if(found.Count==0)return;
    if(active>=0)rows[found[active]].Border.Background=B("#5C4725");
    active=(active+way+found.Count)%found.Count;
    var box=rows[found[active]].Border;
    box.Background=B("#644924");box.BringIntoView();
    notice.Text="当前条目　"+(active+1)+" / "+found.Count;
  }
}
