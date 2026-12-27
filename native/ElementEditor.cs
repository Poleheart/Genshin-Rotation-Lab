using static Rotation.RuleBook;
using EL=Rotation.ElementLibrary;
namespace Rotation;

// The editor always works on a detached source. A failed test, an old
// revision, and closing the window never replace the bound package.
sealed partial class ElementEditor:Border {
 readonly MainWin w;
 readonly J tools;
 readonly string kind;
 readonly StackPanel nav=Col(),body=Col(),header=Col();
 readonly TextBlock message=Para("");
 readonly ScrollViewer view;
 readonly List<(string page,J data)> history=[];
 readonly List<(string page,J data)> redo=[];
 ModCatalog library;
 J baseline;
 string page="matrix";
 internal J Data{get;private set;}
 internal J Src=>EL.Source(Data);
 internal bool Changed=>!J.DeepEquals(Data,baseline);
 internal bool Working{get;private set;}
 internal ModEntry Saved{get;private set;}
 List<J> Elements=>kind==EL.Set?List(Src,"elements"):List(Data,"elements");
 List<J> Reactions=>List(Src,"reactions");
 Window ParentWindow=>Window.GetWindow(this)??w;
 internal ElementEditor(MainWin win,J catalog,J data){
   w=win;tools=catalog;
   EL.Check(data);
   kind=EL.Kind(data);
   Data=EL.Wrap(kind,EL.Source(data),List(data,"elements"));
   baseline=Data.Copy();library=new ModCatalog(Home);
   Background=B(Back);Tag="元素对象编辑器";
   body.Margin=M(14,12);view=Scroll(body);
   UIElement content=Block(view,PanelBg);
   if(kind==EL.Set){
     if(Stock!=null)page="stock";
     nav.Margin=M(7,8);
     content=Split(true,Block(Scroll(nav),Back),content,220,135,340);
   }
   Child=Docked(content,top:Block(header,Bar,7),bottom:Block(message,Back,7));
   Paint();
   Say(kind==EL.Set?"选择矩阵格子编辑反应。应用前可用当前排轴做同种子对照。":"先填写对象信息，再挂载公式节点。发布后可在元素规则集中选择。");
 }
 void Say(string text,string color=Dim){message.Text=text;message.Foreground=B(color);message.ToolTip=text;}
 void Safe(Action f){try{f();}catch(Exception e){Say(e.Message,Gold);}}
 async Task Run(Func<Task> f){
   if(Working)return;
   try{Working=true;IsEnabled=false;await f();}
   catch(Exception ex){Say(ex.Message,Gold);}
   finally{IsEnabled=true;Working=false;}
 }
 internal void Save(){
   if(Working)return;
   Safe(()=>{
     var file=EL.SaveDraft(Home,Data);
     baseline=Data.Copy();library=new ModCatalog(Home);
     Saved=library.Items.First(x=>x.File==file);w.RefreshMods();
     Say("已保存草稿    ·    "+Title(Src)+"    ·    注册库与当前排轴保持原版本。",Green);
   });
 }
 internal Task Register(bool apply=false)=>Run(async()=>{
   Say("正在校验对象与公式…");
   var current=library.Find(kind,Id(Src));
   bool unchanged=current!=null&&J.DeepEquals(Src,current.Source)&&J.DeepEquals(current.Data["elements"],Data["elements"]);
   if(unchanged&&library.Items.All(e=>e.State!=ModState.Draft||e.Key!=current.Key)){
     ModStorage.Verify(Home,current);await EL.Compile(Data);Saved=current;
   }else Saved=await EL.Publish(Home,Data);
   Data=EL.Wrap(kind,Saved.Source,List(Saved.Data,"elements"));baseline=Data.Copy();
   history.Clear();redo.Clear();library=new ModCatalog(Home);Paint();w.RefreshMods();
   string text="已发布 "+Saved.Name+"   "+Saved.Version;
   if(!apply){Say(text+"    ·    已有方案保留原版本。",Green);return;}
   try{await w.SelectElements(Saved,"local",true);Say(text+" 并已应用到当前排轴。",Green);}
   catch(Exception e){Say(text+"，应用失败    ·    "+e.Message,Gold);}
 });
 internal Task ValidateOnly(bool compare=false)=>Run(async()=>{
   Say(compare?"正在用同一种子分别试算原生和实验规则…":"正在校验公式…");
   var pkg=await EL.Compile(Data);
   if(compare){Say(MainWin.Contrast(await w.CompareElements(pkg)),Green);return;}
   int n=pkg["code"].Pairs().Sum(x=>(x.Value as Arr)?.Count??0);
   Say("校验通过    ·    "+pkg["code"].Pairs().Count()+" 个公式入口    ·    "+n+" 条指令    ·    "+pkg["hash"].Str()[..12],Green);
 });
 // Reversible structural edits include removing a route, resetting an
 // entire formula graph and switching to another reaction path.
 internal void Change(Action update,string dest=null){
   var before=(page,Data.Copy());
   try{
     update();
     if(!J.DeepEquals(before.Item2,Data)){
       if(history.Count>=30)history.RemoveAt(0);
       history.Add(before);redo.Clear();
     }
     Open(dest??page);
     Say("已修改    ·    保存草稿或发布后保留更改。",Blue);
   }catch(Exception e){Data=before.Item2;Open(before.page);Say(e.Message,Gold);}
 }
 internal void MoveHistory(bool forward=false){
   var (from,to)=forward?(redo,history):(history,redo);
   if(from.Count==0)return;
   to.Add((page,Data));(page,Data)=from[^1];from.RemoveAt(from.Count-1);Open(page);
 }
 internal void Open(string target){
   page=target;Paint();view.ScrollToHome();
 }
 void Paint(){
   header.Children.Clear();
   var top=Wrap(T(ModCatalog.Label(kind),Blue,15,true),NameField(Src,220),T("v"+Src["revision"],Dim),
      Btn("保存草稿",Save,false,"Ctrl + S"),Btn("校验",()=>_=ValidateOnly()),
      Btn("发布",()=>_=Register(),kind!=EL.Set));
   if(kind==EL.Set){
     top.Children.Add(Btn("同种子对照",()=>_=ValidateOnly(true),false,"原生与实验各运行一次，保留当前排轴。"));
     top.Children.Add(Btn("发布并应用",()=>_=Register(true),true));
   }
   var back=Btn("↶",()=>MoveHistory(),false,"撤销上次结构修改");back.IsEnabled=history.Count>0;
   var next=Btn("↷",()=>MoveHistory(true),false,"重做结构修改");next.IsEnabled=redo.Count>0;
   top.Children.Add(back);top.Children.Add(next);
   top.Children.Add(Btn("关闭",()=>ParentWindow.Close()));
   header.Children.Add(top);
   nav.Children.Clear();body.Children.Clear();
   if(kind==EL.Set){DrawSet();return;}
   Add(T("对象编号    "+Id(Src),Dim,12));
   if(kind==EL.Element)ElementForm(Src);else ReactionForm(Src);
 }
 TextBox NameField(J o,double width=double.NaN){
   var field=Box(Title(o),width,v=>o["name"]=v);
   field.TextChanged+=(_,_)=>Say("名称已修改    ·    对象编号保持不变。",Blue);
   field.MaxLength=96;field.Tag="名称";field.ToolTip="显示名称    ·    "+Id(o);
   field.LostKeyboardFocus+=(_,_)=>{if(kind==EL.Set)DrawNav();};
   return field;
 }
 void Add(UIElement element)=>body.Children.Add(element);
 void Head(string label,string hint=""){
   var row=Wrap(T(label,White,18,true));
   if(hint!="")row.Children.Add(T(hint,Dim,12));
   row.Margin=M(0,4);Add(row);
 }
 void Section(string label){
   var line=T(label,Blue,14,true);line.Margin=new Thickness(5,15,5,6);Add(line);
 }
 void Field(string label,FrameworkElement el,string hint=""){
   el.Tag=label;
   var row=Labelled(label,el,132);row.MaxWidth=635;row.HorizontalAlignment=HorizontalAlignment.Left;
   row.MinWidth=340;row.Margin=M(0,1);
   if(hint!=""){row.ToolTip=hint;el.ToolTip=hint;}
   Add(row);
 }
 static NumericField Num(J o,string key,double lo,double hi,bool integer=true,double scale=1,double width=175,double step=1){
   return new NumericField(FormulaNames.Text(o[key].D()*scale),lo,hi,integer,v=>{
     if(integer)o[key]=int.Parse(v,CultureInfo.InvariantCulture);
     else o[key]=double.Parse(v,CultureInfo.InvariantCulture)/scale;
   },width,dragScale:step);
 }
 IEnumerable<ModEntry> Available(string type)=>library.Search(type,"Published");
}