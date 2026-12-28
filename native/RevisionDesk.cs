namespace Rotation;

partial class MainWin {
 sealed partial class ReleaseDesk {
  void ComparePage(){
   var options=library.Items.Where(e=>e.Registered||e.State==ModState.History||e.State==ModState.Draft)
    .OrderBy(e=>e.Kind).ThenBy(e=>e.Name).ThenByDescending(e=>e.Revision).ToArray();
   int initial=Array.FindIndex(options,x=>chosen.Contains(x.File));
   bool samples=File.Exists(RevisionStudy.Archive);
   var source=Pick(new[]{"当前方案与模组库","对照两份排轴"}.Concat(samples?["示例 · 萍末显化附着","示例 · 刻晴补招"]:[]),initial<0&&samples?2:0);
   source.Tag="study-mode";
   string FullName(ModEntry item)=>item==null?"当前排轴所用快照":$"{item.Type}  ·  {item.Name}    {item.Version}  {item.Status}   {item.Id[^Math.Min(item.Id.Length,6)..]}";
   var right=Pick(options.Select(FullName),Math.Max(initial,0));
   var left=Pick([],0);var main=Col(Labelled("候选",right,58),Labelled("基准",left,58));
   var filter=Pick(["所有部分"],0,null,110);var query=Box();var notice=Para("",Dim);
   var grid=Table(("位置","Category",72),("类型","Kind",54),("基准 → 候选","ValueChange",146),("节点与字段","Parameter",0));
   grid.Tag="source-changes";
   var seed=Box(w.plan["fixedSeed"].Str() is {Length:>0} saved?saved:"7741",89);var n=Pick(["1","2","4","8","16"],0,null,64);
   var loaded=new List<J>();var named=new List<string>();
   var label=T("仅当前排轴",Dim,12);
   List<SourceChange> all=[];List<ModEntry> versions=[];List<string> summary=[];string subject="";J a=null,b=null;
   var pairs=new Dictionary<string,string>();
   var description=Para("",Blue);
   Button link=null;
   link=Btn("指定对应节点",Pair);
   var extras=Btn("选择排轴…",LoadPlans,false,"当前方案始终保留。可以多选方案文件，复测会跳过未引用该对象的方案。");
   var run=TaskButton("同种子复测",RunSet,true);run.Tag="paired-test";
   var compare=TaskButton("查看差异",Inspect);compare.Tag="revision-diff";
   int Mode()=>source.SelectedIndex;
   ModEntry Candidate()=>options.ElementAtOrDefault(right.SelectedIndex);
   ModEntry Prior()=>versions.ElementAtOrDefault(left.SelectedIndex-1);
   void RefreshPrior(){
    var candidate=Candidate();versions=options.Where(x=>x!=candidate&&x.Key==candidate?.Key).ToList();
    left.ItemsSource=new[]{"当前排轴所用快照"}.Concat(versions.Select(FullName)).ToList();
    left.SelectedIndex=candidate!=null&&versions.Count!=0&&library.Uses(candidate).All(u=>!u.Snapshot)?1:0;
   }
   void Clear(){
    all=[];summary=[];pairs.Clear();a=null;b=null;
    filter.ItemsSource=new[]{"所有部分"};filter.SelectedIndex=0;grid.ItemsSource=null;description.Text="";link.IsEnabled=false;
    title.Text="版本对照";headline.Text="先看参数、条件和连线，再复测同一批排轴。";headline.Foreground=B(Blue);
    report.Text=Mode() switch{
     0=>"基准可以是排轴当前使用的快照，也可选同一对象的历史修订。候选一次只替换该对象，保留其他角色、练度和场景。\n\n选择排轴可加入多份本机方案。只读这些文件，跳过没有引用该对象的排轴。",
     1=>"左侧使用当前排轴。请选择一份方案和它比较。动作、队伍、装备和环境都可能有差异，不能把全部变化归因于一个角色。",
     2=>"在甘雨与萍末的同一排轴上，只改变显化共享附着冷却的方式。基准按各分支独立计时，候选按同一目标共用 90 帧。\n\n这是两种机制假设的模拟，不代表正式服实测。",
     _=>"同一队伍、练度和敌人，刻晴的战技与爆发后分别打两组和五组普攻接重击，比较下一次战技前的空档。"
    };
    notice.Text=Mode()>=2?"示例运行在独立副本，不会注册角色。":"仅复测临时副本。当前方案和模组库保持不变。";
    Hint("每轮两次模拟，按相同的固定种子配对。");
   }
   void ModeChanged(){
    main.Visibility=Mode()==0?Visibility.Visible:Visibility.Collapsed;
    label.Visibility=extras.Visibility=Mode()>=2?Visibility.Collapsed:Visibility.Visible;
    loaded.Clear();named.Clear();label.Text=Mode()==1?"请选择一份排轴":"仅当前排轴";
    if(Mode()>=2)seed.Text="7741";
    RefreshPrior();Clear();
   }
   void LoadPlans(){
    var choose=new Microsoft.Win32.OpenFileDialog{Filter="排轴方案|*.json",Multiselect=Mode()==0,Title="选择要复测的排轴"};
    if(choose.ShowDialog(View)!=true)return;
    try{
     var inputs=new List<J>();var names=new List<string>();
     if(choose.FileNames.Length>24||choose.FileNames.Sum(x=>new FileInfo(x).Length)>96_000_000)
      throw new InvalidDataException("一次最多 24 份排轴，合计不超过 96 MB。");
     foreach(var file in choose.FileNames){
      var raw=ReleaseCodec.ReadFile(file);
      if(raw is not Obj||raw["team"] is not Arr||raw["steps"] is not Arr||raw["custom"].Yes())throw new InvalidDataException("请选择结构化排轴 JSON 文件。");
      inputs.Add(raw);names.Add(Path.GetFileNameWithoutExtension(file));
     }
     loaded=inputs;named=names;label.Text=Mode()==0?"当前排轴及 "+loaded.Count+" 份文件":named[0];Clear();
    }catch(Exception ex){Hint(ex.Message,true);}
   }
   List<RevisionStudy> Studies(){
    if(Mode()>=2)return [RevisionStudy.Practice(Mode()==3)];
    if(Mode()==1){
     if(loaded.Count!=1)throw new InvalidDataException("请先选择一份排轴。");
     return [new("当前排轴与所选文件",w.plan.Copy(),loaded[0],null,null)];
    }
    var item=Candidate()??throw new InvalidDataException("本机尚未登记模组，可以先使用两个示例。");
    List<RevisionStudy> list=[new("当前排轴",w.plan.Copy(),null,Prior(),item)];
    list.AddRange(loaded.Select((p,i)=>new RevisionStudy(named[i],p,null,Prior(),item)));
    return list;
   }
   void Filter(){
    string q=query.Text.Trim();
    var visible=all.Where(x=>(filter.SelectedIndex<=0||x.Category==filter.SelectedItem?.ToString())&&x.Search.Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
    grid.ItemsSource=visible;
    description.Text=visible.Count+" / "+all.Count+" 处差异";
   }
   void Draw(){
    all=VersionInspection.Diff(a,b,pairs);
    filter.ItemsSource=new[]{"所有部分"}.Concat(all.Select(x=>x.Category).Distinct()).ToList();filter.SelectedIndex=0;
    Filter();title.Text=subject;headline.Foreground=B(Green);
    headline.Text=$"共 {all.Count} 处，布局、名称和依据 {all.Count(x=>x.Cosmetic)} 处";
    report.Text=string.Join("\n",all.GroupBy(x=>x.Category).Select(g=>g.Key+"    "+string.Join("    ",g.GroupBy(x=>x.Kind).Select(k=>k.Key+" "+k.Count()))).Concat(summary));
    Hint("选择一行查看前后值与固定编号。");
   }
   async Task Inspect(){
    var list=Studies();var comparison=list.FirstOrDefault(x=>x.Uses(x.Plan))??list[0];
    var refs=comparison.Key==null?[]:VersionInspection.Uses(library,comparison.Key);
    summary=["","关联方案",..list.Select(s=>(s.Uses(s.Plan)?"引用    ":"跳过    ")+s.Title),"","本机引用",..refs.Select(x=>x.Description)];
    if(comparison.Prior==null&&comparison.Next!=null&&!comparison.Uses(comparison.Plan)){
     title.Text="没有匹配的快照";headline.Text="请选用同一对象的另一修订，或加入使用它的方案。";
     report.Text=string.Join("\n",summary);return;
    }
    var parts=await Prepare(_=>comparison.Sources(library,w.db));
    a=parts.a;b=parts.b;subject=parts.type+"   ·   "+comparison.Title;pairs.Clear();
    Draw();
   }
   void Pair(){
    if(grid.SelectedItem is not SourceChange old||old.Kind!="移除节点")return;
    string parent=old.Path[..old.Path.LastIndexOf('/')];
    var choices=all.Where(x=>x.Kind=="新增节点"&&x.Path[..x.Path.LastIndexOf('/')]==parent).ToList();
    if(choices.Count==0){Hint("该节点组没有可配对的新增节点。");return;}
    var d=Dialog(View,"指定对应节点",530,240);
    var pick=Pick(choices.Select(x=>x.Name+"  ·  "+x.Node));
    d.Content=Block(Col(Para("原节点   "+old.Name+"  ·  "+old.Node),Labelled("对应到",pick,68),
     Para("只影响本轮对照。源图与连线不变。"),Wrap(Btn("取消",d.Close),Btn("仅在此处配对",()=>{pairs[old.Path]=choices[pick.SelectedIndex].Node;d.Close();Draw();},true))),PanelBg,15);
    d.ShowDialog();
   }
   async Task RunSet(){
    var set=Studies();
    if(!long.TryParse(seed.Text,out long key)||key<1||key>uint.MaxValue)throw new InvalidDataException("固定种子请输入 1 至 4294967295 之间的整数。");
    int samples=int.Parse(n.SelectedItem.ToString());
    var jobs=set.Where(r=>r.Uses(r.Plan)).ToList();
    if(jobs.Count==0)throw new InvalidDataException("所选排轴均未引用该对象，未运行。");
    var lines=await Prepare(async progress=>{
     List<string> text=["每轮一对样本   ·   首个种子 "+key,"",..set.Except(jobs).Select(s=>"跳过    "+s.Title+"  未引用")];
     int i=0;
     foreach(var trial in jobs){
      pending.Token.ThrowIfCancellationRequested();i++;
      try{
       var r=await trial.Run(library,w.db,samples,key,pending.Token,j=>progress.Report($"复测  {i} / {jobs.Count}    {trial.Title}    {j} / {2*samples}"));
       text.AddRange(r.Lines());text.Add("");
      }catch(OperationCanceledException){throw;}
      catch(Exception ex){text.Add(trial.Title+"    未完成    "+ex.Message);}
     }
     return text;
    });
    grid.SelectedItem=null;title.Text="成对复测   /   "+jobs.Count+" 份排轴";
    headline.Text="仅替换选定项。逐击、拾取和等待按同一轮数据比较。";headline.Foreground=B(Blue);
    int failed=lines.Count(s=>s.Contains("    未完成    "));
    if(failed>0){headline.Text="有 "+failed+" 份复测未完成，请查看对应方案的原因。";headline.Foreground=B(Gold);}
    report.Text=string.Join("\n",lines);report.ScrollToHome();Hint("复测结束。未覆盖桌面结果和原文件。");
   }
   grid.SelectionChanged+=(_,_)=>{
    if(grid.SelectedItem is not SourceChange row){link.IsEnabled=false;return;}
    link.IsEnabled=row.Kind=="移除节点";
    title.Text=row.Category+"   /   "+row.Kind;headline.Text=row.Name;
    report.Text=string.Join("\n",new[]{"基准     "+row.Before,"候选     "+row.After,"","位置    "+row.Location,"路径    "+row.Path,"节点    "+row.Node}.Concat(summary));
   };
   source.SelectionChanged+=(_,_)=>ModeChanged();
   right.SelectionChanged+=(_,_)=>{RefreshPrior();Clear();};left.SelectionChanged+=(_,_)=>Clear();
   query.TextChanged+=(_,_)=>Filter();filter.SelectionChanged+=(_,_)=>Filter();
   var searchRow=Docked(query,left:Row(filter,T("搜索",Dim)));
   var head=Col(Labelled("对照",source,58),main,Wrap(extras,label),Wrap(compare,link),searchRow,description);
   body.Child=Block(Docked(grid,top:head),PanelBg,8);
   ModeChanged();
   actions.Children.Add(Col(Wrap(T("种子",Dim),seed,T("轮数",Dim),n,run),notice));
  }
 }
}
