using static Rotation.RuleBook;
using static Rotation.FormulaNames;
namespace Rotation;

partial class MainWin {
 RuleBook ruleBook;
 internal RuleBook Rules=>ruleBook??=new(Home);
 internal J BoundRules=>plan?["rules"];
 internal J RuleReport=>result;
 internal event Action RuleResult;
 internal void JumpRule(int frame)=>Seek(frame);
 internal async Task<J> RunTrial(J binding){
    var clone=plan.Copy();clone["rules"]=binding.Copy();
    return await Bridge("run",clone);
 }
 internal async Task BindRules(J binding){
    if(busy)throw new InvalidOperationException("正在模拟，请先等待当前样本结束。");
    var copy=plan.Copy();
    if(binding==null)copy.AsObject().Remove("rules");else copy["rules"]=binding.Copy();
    string stamp=plan.ToJsonString();
    // Validate the exact frozen plan, including equipment and public ports,
    // before replacing the active plan or creating an undo entry.
    if(binding?["mode"].Str()=="local"){
       var compare=binding.Copy();compare["mode"]="compare";compare["trace"]=true;
       var check=await RunTrial(compare);
       var entries=List(check,"ruleHits");
       var failed=entries.FirstOrDefault(x=>x["error"]!=null);
       if(failed!=null)throw new InvalidOperationException("对照未通过。"+failed["error"].Str());
       if(!entries.Any(x=>x["preview"]!=null))throw new InvalidOperationException("本次样本没有可接管的普通直伤，保留原方案。");
       if(busy||plan.ToJsonString()!=stamp)throw new InvalidOperationException("对照期间方案已更改，保留当前方案。");
    }
    var data=await Bridge("run",copy,new Obj{["series"]=true,["spatial"]=true});
    if(busy||plan.ToJsonString()!=stamp)throw new InvalidOperationException("方案在试算中已修改，保留当前方案。");
    plan=copy;Mark();Reload();actual=plan.Copy();result=data;BindReport();dirty=false;
    status.Text=binding==null?"已切回原生结算":"战斗规则 · "+TitleOf(binding);
    status.Foreground=B(Green);RuleResult?.Invoke();
 }
 internal static string TitleOf(J r)=>r==null||r["mode"].Str()=="native"?"原生 · gcsim":
    (r["mode"].Str()=="compare"?"只读对照":"局部启用")+"  /  "+r["package"]?["source"]?["name"].Str()+"  v"+r["package"]?["source"]?["revision"].I();
}

sealed partial class RulesPane:Border {
 readonly MainWin w;
 readonly RuleBook book;
 internal readonly RuleCanvas canvas;
 readonly StackPanel tree=Col(),inspect=Col(),crumb=Col();
 readonly WrapPanel bar=Wrap();
 readonly TextBlock hint=T("",Dim,11),message=T("读取战斗规则…",Green,12,true),title=T("",Dim,12,true);
 readonly Border left=new(),right=new(),lower=new();
 readonly Grid body=new();
 readonly ColumnDefinition lhs=new(),rhs=new();
 readonly RowDefinition below=new();
 readonly DataGrid hits=Table(("帧","Frame",68),("来源","Who",92),("技能","Skill",0),("目标","Target",57),
    ("原生","Native",110),("图中结果","Preview",110),("首个差异","Difference",118),("怪物处理后","After",108),("实际扣血","HP",95));
 bool leftOpen=true,rightOpen=true,showHits=true,standalone,working;
 int tab=0,previewJob;
 J doc=>book.Doc;
 J active=>Resolve(doc,canvas.Selection);
 J group=>Find(doc,"groups",canvas.Group);
 internal J SelectedHit {get;private set;}
 internal J Prediction {get;private set;}
 internal J Trace {get;private set;}
 internal Task Ready=Task.CompletedTask;
 readonly DispatcherTimer delay=new(){Interval=TimeSpan.FromMilliseconds(250)};
 internal RulesPane(MainWin win,RuleBook model){
   w=win;book=model;showHits=!book.Embedded;canvas=new(w,book){Select=Select,Hint=t=>{hint.Text=t;hint.ToolTip=t;},Navigate=(g,node)=>OpenGroup(g,node,true)};
   ClipToBounds=true;Background=B(Back);
   body.ColumnDefinitions.Add(lhs);body.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});body.ColumnDefinitions.Add(rhs);
   body.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});body.RowDefinitions.Add(below);
   left.Child=Docked(Scroll(tree),Block(Docked(T("规则对象",Blue,13,true),right:Btn("＋",AddObject)),PanelBg,1));
   right.Child=Docked(Scroll(inspect),Block(Wrap(Btn("属性",()=>SetTab(0)),Btn("步骤",()=>SetTab(1)),Btn("来源",()=>SetTab(2)),Btn("输入",()=>SetTab(3))),Bar,1));
   left.Background=right.Background=B(PanelBg);
   left.ClipToBounds=right.ClipToBounds=true;left.Margin=new Thickness(0,0,1,0);right.Margin=new Thickness(1,0,0,0);
   Place(body,left,0);Place(body,Docked(canvas,Block(crumb,"#25292F",1)),1);Place(body,right,2);
   Grid.SetRowSpan(left,2);Grid.SetRowSpan(right,2);
   lower.Child=Docked(hits,Block(Docked(title,right:Wrap(Btn("第一处差异",LocateDifference),Btn("冻结重算",()=>_=Preview()))),Bar,0));
   lower.ClipToBounds=true;Place(body,lower,1,1);
   hits.SelectionChanged+=(_,_)=>{if(hits.SelectedItem is HitRow row)ShowHit(row.Data);};
   message.ToolTipOpening+=(_,_)=>message.ToolTip=message.Text;
   message.ToolTip="战斗规则";
   Child=Docked(body,Block(bar,Bar,1),Block(Docked(message,right:hint),PanelBg,2));
   delay.Tick+=(_,_)=>{delay.Stop();_=Preview();};
   Loaded+=(_,_)=>{parked=bookPending=reportPending=previewPending=false;Ready=Start();};
   Unloaded+=(_,_)=>{delay.Stop();previewJob++;book.Changed-=OnBook;w.RuleResult-=FromReport;};
   SizeChanged+=(_,e)=>{
     bool Cross(double from,double to,double limit)=>from<1||(from>=limit)!=(to>=limit);
     if(Cross(e.PreviousSize.Width,ActualWidth,1110))leftOpen=ActualWidth>=1110;
     if(Cross(e.PreviousSize.Width,ActualWidth,850))rightOpen=ActualWidth>=850;
     if(Cross(e.PreviousSize.Height,ActualHeight,485))showHits=!book.Embedded&&ActualHeight>=485;
     Reflow();
   };
 }
 async Task Start(){
   try{
     await book.Start();
     if(!IsLoaded)return;
     book.Changed-=OnBook;book.Changed+=OnBook;
     if(!book.Embedded){w.RuleResult-=FromReport;w.RuleResult+=FromReport;}
     if(group==null)canvas.Group=Step(doc)["output"].Str();
     if(canvas.Selection=="")canvas.Selection=canvas.Group;
     OnBook();if(!book.Embedded)FromReport();Reflow();FitSoon();
     await Preview();
     if(book.Notice!="")Say(book.Notice,Gold);
   }catch(Exception e){Say(e.Message,Gold);}
 }
 void Reflow(){
   double side=ActualWidth>=1270?209:176,details=ActualWidth>=1180?293:252;
   lhs.Width=new GridLength(leftOpen?Math.Min(side,ActualWidth*.45):0);
   rhs.Width=new GridLength(rightOpen?Math.Min(details,Math.Max(0,ActualWidth-lhs.Width.Value-92)):0);
   below.Height=new GridLength(showHits?Math.Clamp(ActualHeight*.30,100,282):0);
   hint.MaxWidth=Math.Max(0,ActualWidth*.32);
   double middle=ActualWidth-lhs.Width.Value-rhs.Width.Value;
   int[] minWidth=[0,735,505,352,0,0,430,890,990];
   for(int i=0;i<hits.Columns.Count;i++){
     var col=hits.Columns[i];
     col.Visibility=middle>=minWidth[i]?Visibility.Visible:Visibility.Collapsed;
     if(i!=2)col.MinWidth=middle>=560?new double[]{52,76,0,48,86,86,88,85,82}[i]:i is 0 or 3?40:70;
   }
   if(doc!=null&&canvas.AutoFrame)FitSoon();
 }
 void FitSoon()=>Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(canvas.AutoFit));
 void Say(string text,string color=Green){message.Text=text;message.Foreground=B(color);message.ToolTip=text;}
 void Report(Exception e){
   Say(e.Message,"#FF938D");
   var ids=System.Text.RegularExpressions.Regex.Matches(e.Message,@"[a-zA-Z0-9_.-]+").Select(x=>x.Value);
   canvas.ErrorNode=ids.FirstOrDefault(id=>Node(doc,id)!=null)??"";
   canvas.RefreshValues();
 }
 async Task Guard(Func<Task> work){
   if(working){Say("正在处理上一项请求。",Gold);return;}
   working=true;
   try{await work();}catch(Exception e){Report(e);}finally{working=false;}
 }
 bool parked,bookPending,reportPending,previewPending;
 internal void Park(){
   parked=true;
   previewPending|=delay.IsEnabled;
   delay.Stop();
 }
 internal void Resume(bool reportChanged){
   parked=false;
   if(bookPending)OnBook();
   if(reportPending||reportChanged&&!book.Embedded)FromReport();
   if(previewPending)QueuePreview();
   bookPending=reportPending=previewPending=false;
 }
 void OnBook(){
   if(parked){bookPending=true;return;}
   usage=null;
   PlannedPaths=null;
   if(group==null)canvas.Group=Id(List(doc,"groups").FirstOrDefault());
   if(active==null&&!canvas.PanelSelected)canvas.Selection=canvas.Group;
   Prediction=null;canvas.Values=null;canvas.Units.Clear();canvas.Difference=canvas.ErrorNode="";
   canvas.RefreshDoc();RefreshMenu();RefreshTree();Inspector();canvas.RefreshValues();
   if(book.Notice!="")Say(book.Notice,Gold);else QueuePreview();
 }
 void QueuePreview(){
   if(parked){previewPending=true;return;}
   previewJob++;delay.Stop();delay.Start();
 }
 void SetTab(int index){if(ActualWidth<780)leftOpen=false;rightOpen=true;tab=index;Reflow();Inspector();}
 void RefreshMenu(){
   bar.Children.Clear();crumb.Children.Clear();
   Button Button(string s,Action click,string tip="",bool accent=false){
     var btn=Btn(s,click,accent,tip==""?s:tip);btn.Padding=M(7,4);bar.Children.Add(btn);return btn;
   }
   var views=new List<MainWin.LibraryCommand>{
     new("全览",canvas.Fit,"缩放至整个规则图可见。Home"),
     new("对象",()=>Fold(true),"收放左侧规则对象。T",null,()=>leftOpen?"✓ 对象":"对象"),
     new("属性",()=>Fold(false),"收放右侧属性面板。N",null,()=>rightOpen?"✓ 属性":"属性")
   };
   if(!book.Embedded)views.Add(new("命中",()=>{showHits=!showHits;Reflow();},"显示或隐藏逐击对照。",null,()=>showHits?"✓ 命中":"命中"));
   var menus=new List<(string,MainWin.LibraryCommand[])>{
     ("编辑",[
       new("撤销",()=>book.History(true),"撤销规则修改。Ctrl + Z"),
       new("重做",()=>book.History(false),"重做规则修改。Ctrl + Y")]),
     ("视图",views.ToArray())
   };
   if(!book.Embedded){
     Button("规则集 ▾",Files,"新建、导入或导出规则，打开已发布的规则集。");
     menus.Add(("运行",[
       new("对照副本",()=>_=Trial(),"用当前草稿试算，保留当前方案。"),
       new("接管清单",()=>_=CheckPaths(),"检查各步骤和装备使用的结算路径。"),
       new("绑定只读",()=>_=Bind("compare"),"冻结规则草稿到当前方案，继续使用原生结算。"),
       new("局部启用",()=>_=Bind("local"),"对照后启用本草稿的普通直伤公式。原生结算继续处理反应、怪物机制和扣血。"),
       new("切回原生",()=>_=Bind("native"),"解绑规则并用原生结算。"),null,
       new("发布版本",()=>_=Publish(),"发布新版本，旧排轴保留原有版本。Ctrl + S"),
       new("元素与反应",()=>w.OpenModArea("元素与反应"),MainWin.EditorHelp("elements"))]));
   }
   bar.Children.Add(w.LibraryMenus("rules",menus.ToArray()));
   PreferenceTheme.BindNodeKeys(Button("＋ 节点",()=>NodeMenu(canvas.Center)),ToolTipProperty,"{search}");
   Button("校验",()=>_=Preview(),"校验当前节点图，更新试算结果。",!book.Embedded);
   if(book.Embedded){
     Button("试算输入",()=>SetTab(3),"修改这次公式试算的参数。");
     Button("应用到对象",()=>_=ConfirmFormula(),"校验并返回对象，保留当前排轴。Ctrl + S",true);
   }
   var list=List(doc,"groups");
   var select=Pick(list.Select(Title),list.IndexOf(group),i=>OpenGroup(Id(list[i])),151);
   var marker=T(book.Embedded?"公式":book.Dirty?"草稿":"已发布",book.Dirty?Gold:Green,11);
   var label=T(Title(doc)+"   v"+doc["revision"].I(),White,12,true);
   label.ToolTip=label.Text+"    /    "+(book.ElementSpec?["name"].Str()??MainWin.TitleOf(w.BoundRules));
   var route=Row(marker,select);
   if(canvas.Trail.TryPeek(out var parent))route.Children.Insert(0,Btn("‹ "+Title(Find(doc,"groups",parent.Group)),()=>canvas.Enter(null),false,"返回上级    Tab"));
   var modeHint=PreferenceTheme.BindNodeKeys(T("",Dim,11),TextBlock.TextProperty,book.Embedded?"纯公式  ·  {mute} 禁用":"只读公式  ·  {mute} 禁用");
   var path=Docked(label,left:route,right:modeHint);
   path.SizeChanged+=(_,e)=>modeHint.Visibility=e.NewSize.Width>=482?Visibility.Visible:Visibility.Collapsed;
   crumb.Children.Add(path);
 }
 void Select(string id,bool enter=false){
   var n=Node(doc,id);
   if(enter&&n!=null&&Op(n)=="call"){OpenGroup(Ref(n));return;}
   if(canvas.Selection!=id)canvas.Choose(id);
   tab=0;RefreshTree();Inspector();canvas.RefreshValues();
 }
 internal void OpenGroup(string id,string node=null,bool fromTrail=false){
   if(!fromTrail)canvas.Trail.Clear();
   if(Find(doc,"groups",id)==null){Say("找不到该节点组，检查是否已删除。",Gold);return;}
   canvas.Cancel();canvas.Group=id;
   canvas.Selection=node??id;tab=0;canvas.RefreshDoc();canvas.Choose(canvas.Selection);
   RefreshMenu();RefreshTree();Inspector();
   if(node!=null)canvas.Reveal(Node(doc,node));else FitSoon();
 }
 void Go(string id){
    var owner=Owner(doc,id);
    if(owner!=null){OpenGroup(Id(owner),id);return;}
    if(Find(doc,"groups",id)!=null){OpenGroup(id);return;}
    Select(id);
 }
 void Duplicate(){
   var x=book.Duplicate(canvas.Selection);if(x!=null)Go(Id(x));
 }
 void Remove(){
   try{book.Delete(canvas.Selection);}catch(Exception e){Report(e);}
 }
 void Fold(bool first){
   if(first){leftOpen=!leftOpen;if(leftOpen&&ActualWidth<780)rightOpen=false;}
   else{rightOpen=!rightOpen;if(rightOpen&&ActualWidth<780)leftOpen=false;}
   Reflow();
 }
 internal bool HandleKey(KeyEventArgs e){
    if(doc==null||Keyboard.FocusedElement is TextBoxBase or ComboBox||!IsLoaded)return false;
    if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S)_=book.Embedded?ConfirmFormula():Publish();
    else if(Keyboard.Modifiers==ModifierKeys.None&&e.Key==Key.N){if(!e.IsRepeat)Fold(false);}
    else if(Keyboard.Modifiers==ModifierKeys.None&&e.Key==Key.T){if(!e.IsRepeat)Fold(true);}
    else return canvas.Editor.HandleKey(e);
    e.Handled=true;return true;
 }
}
