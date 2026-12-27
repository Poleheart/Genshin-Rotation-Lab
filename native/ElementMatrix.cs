using static Rotation.RuleBook;
using EL=Rotation.ElementLibrary;
namespace Rotation;
sealed partial class ElementEditor {
 void DrawNav(){
   nav.Children.Clear();
   void Link(string key,string label,string tint=White,string tip=null){
     var b=Btn(label,()=>Open(key),key==page,tip);b.HorizontalContentAlignment=HorizontalAlignment.Left;
     b.Content=T(label,tint,13,key==page);b.Padding=M(5,4);
     if(key!=page)b.Background=B(Back);
     nav.Children.Add(b);
   }
   void Caption(string text){
     var t=T(text,Blue,12,true);t.Margin=new Thickness(8,15,4,4);nav.Children.Add(t);
   }
   Caption("结算");
   if(Stock!=null){
     Link("stock","原版反应矩阵    "+List(Stock,"reactions").Count,Green);
     Link("stockElements","原版元素    "+List(Stock,"elements").Count);
     Link("stockProducts","状态与产物    "+List(Stock,"products").Count);
   }
   Link("matrix",Stock!=null?"扩展反应矩阵":"反应矩阵");Link("routes","攻击映射    "+List(Src,"routes").Count);
   Link("flow","战斗流程");Link("native","原生公式    "+List(Src,"native").Count+" / 5");
   Caption("扩展元素    "+Elements.Count);
   foreach(var e in Elements)Link("part:"+Id(e),"●  "+Title(e),EL.Color(e),Id(e));
   nav.Children.Add(Btn("＋  挂载元素",()=>Open("elements"),page=="elements"));
   Caption("反应    "+Reactions.Count);
   foreach(var r in Reactions.OrderByDescending(x=>x["priority"].I()))
     Link("part:"+Id(r),Title(r)+"    "+r["priority"],Tint(r["trigger"].Str()),EL.ReactionSummary(r,Elements));
   nav.Children.Add(Btn("＋  挂载反应",()=>Open("reactions"),page=="reactions"));
 }
 void DrawSet(){
   DrawNav();
   if(Stock!=null&&DrawStockPage())return;
   switch(page){
     case "matrix":DrawMatrix();return;
     case "routes":Routes();return;
     case "flow":DrawFlow();return;
     case "native":Originals();return;
     case "elements":AttachPanel(EL.Element);return;
     case "reactions":AttachPanel(EL.Reaction);return;
   }
   var part=Elements.Concat(Reactions).FirstOrDefault(x=>"part:"+Id(x)==page);
   if(part==null){page="matrix";DrawNav();DrawMatrix();return;}
   bool isElement=part["code"]!=null;
   string type=isElement?EL.Element:EL.Reaction;
   var row=Wrap(T(isElement?"元素":"反应",Blue,16,true),NameField(part,208),T("v"+part["revision"],Dim),
      Btn("提取为草稿",()=>_=Extract(type,part),false,"从当前规则集保存独立草稿，可在模组管理器中发布。"),
      Btn("移出规则集",()=>RemovePart(part,isElement)));
   Add(row);Add(T(Id(part),Dim,12));
   var fresh=Available(type).FirstOrDefault(x=>x.Id==Id(part));
   if(fresh!=null&&!J.DeepEquals(fresh.Source,part))
     Add(Wrap(T("已修改或库中有其他版本",Gold,12),Btn("替换为库中 "+fresh.Version,()=>Attach(fresh,true))));
   if(isElement)ElementForm(part);else ReactionForm(part);
 }
 internal void RemovePart(J row,bool element){
   if(element){
     var refs=Reactions.Where(x=>EL.Uses(x).Contains(Id(row))).Select(Title).ToArray();
     int routes=List(Src,"routes").Count(x=>x["to"].Str()==Id(row));
     if(refs.Length>0||routes!=0){Say("请先更换或移除引用    ·    反应 "+(refs.Length==0?"无":string.Join("、",refs))+"    ·    攻击映射 "+routes+" 条。",Gold);return;}
   }
   Change(()=>Src[element?"elements":"reactions"].AsArray().Remove(row),"matrix");
 }
 Task Extract(string type,J row)=>Run(async()=>{
   var pack=EL.Wrap(type,row,type==EL.Element?[]:Elements.Where(e=>EL.Uses(row).Contains(Id(e))));
   var file=await EL.Import(Home,pack);
   library=new ModCatalog(Home);w.RefreshMods();
   var saved=library.Items.First(x=>x.File==file);
   Say("已提取为草稿    ·    "+saved.Name+"    ·    可在模组管理器中继续编辑、发布。",Green);
 });
 void AttachPanel(string type){
   var isElement=type==EL.Element;
   Head("挂载"+ModCatalog.Label(type),"以当前版本的副本加入规则集");
   Add(Wrap(Btn("＋ 新建"+ModCatalog.Label(type),()=>{if(isElement)AddElement();else AddReaction();},true),
     Btn("刷新库",()=>Safe(()=>{library=new ModCatalog(Home);Paint();}))));
   Add(Para(isElement?"规则集中可修改副本。要让攻击使用新元素，还需在「攻击映射」指定队员与来源。":
     "反应自带所需元素的快照。加入时自动补齐缺少的元素，已有不同版本时会提示。"));
   Section("已发布");
   var items=Available(type).ToList();
   if(items.Count==0)Add(Para("还没有可用的库对象。可以直接在此新建，或从模组管理器发布后再挂载。"));
   foreach(var item in items){
     bool used=(isElement?Elements:Reactions).Any(x=>Id(x)==item.Id);
     var line=Wrap(Btn(used?"查看":"挂载",()=>{if(used)Open("part:"+item.Id);else Attach(item);},!used),T(item.Name,isElement?EL.Color(item.Source):White,14,true),T(item.Version,Dim,12));
     var card=Block(Col(line,Para(item.Description)),Back,7);card.Margin=M(0,3);Add(card);
   }
 }
 internal void Attach(ModEntry item,bool replace=false)=>Change(()=>{
   if(item.State!=ModState.Published||item.Kind is not (EL.Element or EL.Reaction))throw new InvalidDataException("请选择已发布的元素或反应。");
   ModStorage.Verify(Home,item);
   var key=item.Kind==EL.Element?"elements":"reactions";
   var old=Find(Src,key,item.Id);
   if(old!=null&&!replace)throw new InvalidDataException("该编号已挂载。");
   if(item.Kind==EL.Reaction)foreach(var el in List(item.Data,"elements")){
     if(!EL.Uses(item.Source).Contains(Id(el)))continue;
     var previous=Find(Src,"elements",Id(el));
     if(previous!=null){
       if(!J.DeepEquals(previous,el))throw new InvalidDataException("反应引用的 "+Title(el)+" v"+el["revision"]+" 与规则集中的版本不同。请先统一或更新反应中的元素快照。");
       continue;
     }
     Src["elements"].AsArray().Add(el.Copy());
   }
   if(old!=null)old.ReplaceWith(item.Source.Copy());else Src[key].AsArray().Add(item.Source.Copy());
   var conflict=Elements.GroupBy(x=>x["code"].I()).FirstOrDefault(g=>g.Count()>1);
   if(conflict!=null)throw new InvalidDataException("元素数码 "+conflict.Key+" 冲突    ·    "+string.Join("、",conflict.Select(Title))+"。请为其中一个元素修改数码。");
 },"part:"+item.Id);
 internal void AddElement(){
   var element=EL.NewElement(Elements.Concat(Available(EL.Element).Select(e=>e.Source)));
   Change(()=>Src["elements"].AsArray().Add(element),"part:"+Id(element));
 }
 internal void AddReaction(string trigger="pyro",string aura=null){
   aura??=Elements.Count>0?Id(Elements[0]):"hydro";
   var priorities=Reactions.Select(x=>x["priority"].I()).ToHashSet();
   int next=10;while(priorities.Contains(next))next+=10;
   var r=EL.NewReaction(trigger,aura,next);
   Change(()=>Src["reactions"].AsArray().Add(r),"part:"+Id(r));
 }
 static bool Matches(J r,string trigger,string aura)=>r["trigger"].Str()==trigger&&r["aura"].Str()==aura||
   r["reverse"].Yes()&&r["trigger"].Str()==aura&&r["aura"].Str()==trigger;
 void DrawMatrix(){
   Head(Stock==null?"反应矩阵":"扩展反应矩阵",Elements.Count+" 种扩展元素    /    "+Reactions.Count+" 条反应");
   Add(Wrap(Btn("＋ 挂载元素",()=>Open("elements")),Btn("＋ 挂载反应",()=>Open("reactions")),Btn("攻击映射",()=>Open("routes")),
       Btn(MatrixFirst?"矩阵优先":"原生优先",()=>Open("flow"),true)));
   if(Stock==null)Add(Btn("加入原版规则",MountStock,false,"保留已建的扩展和公式，补齐原版规则。"));
   else Add(Btn("查看原版反应矩阵",()=>Open("stock")));
   Add(Para("行是本次攻击，列是目标先前的附着。点「＋」为该组合新增反应，点反应名编辑。空格沿用当前基础规则。"));
   var rows=ElementChoices().Select(x=>x.key).ToList();
   var cols=rows.Where(CanAttach).ToList();
   var grid=new Grid{Margin=M(3,7)};
   grid.ColumnDefinitions.Add(new(){Width=new(118)});
   for(int j=0;j<cols.Count;j++)grid.ColumnDefinitions.Add(new(){Width=new(108)});
   for(int k=0;k<=rows.Count;k++)grid.RowDefinitions.Add(new(){Height=GridLength.Auto,MinHeight=36});
   TextBlock NameCell(string key){
     var t=T(ElementName(key),Tint(key),13,true);t.ToolTip=ElementName(key)+"    "+key;t.TextAlignment=TextAlignment.Center;return t;
   }
   Place(grid,Block(T("触发 ↓   附着 →",Dim,12),Back,4),0);
   for(int j=0;j<cols.Count;j++)Place(grid,Block(NameCell(cols[j]),Back,4),j+1);
   var rules=Reactions.OrderByDescending(x=>x["priority"].I()).ToList();
   for(int i=0;i<rows.Count;i++){
     string trigger=rows[i];Place(grid,Block(NameCell(trigger),Back,4),0,i+1);
     for(int j=0;j<cols.Count;j++){
       string aura=cols[j];
       var cell=Col();
       if(trigger==aura)cell.Children.Add(T("—",Line));
       else{
         var options=rules.Where(r=>Matches(r,trigger,aura)).ToList();
         foreach(var r in options){
           string title=Title(r)+"  "+r["priority"];
           var button=Btn(title,()=>Open("part:"+Id(r)),true,EL.ReactionSummary(r,Elements));
           button.Content=T(title,Tint(trigger),12,true);button.Background=B("#334554");button.Padding=M(2,3);
           cell.Children.Add(button);
         }
         if(options.Count==0){
           var plus=Btn("＋",()=>AddReaction(trigger,aura),false,"新建    "+ElementName(trigger)+" → "+ElementName(aura));
           plus.Background=B(PanelBg);plus.Foreground=B("#818D9D");cell.Children.Add(plus);
         }
       }
       var holder=Block(cell,trigger==aura?Back:Bar);holder.Margin=M(1,1);Place(grid,holder,j+1,i+1);
     }
   }
   var scroller=Scroll(grid);scroller.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;scroller.MaxHeight=466;Add(scroller);
   Section("优先级    /    数字大的先尝试");
   if(rules.Count==0)Add(Para("当前矩阵为空。可在上表选择后手与附着的组合。"));
   foreach(var rule in rules){
     var id=Id(rule);
     Add(Wrap(Btn(Title(rule),()=>Open("part:"+id)),T(EL.ReactionSummary(rule,Elements),Tint(rule["trigger"].Str()),12)));
   }
   Add(T(Id(Src),Dim,12));
 }
}