using static Rotation.RuleBook;
using EL=Rotation.ElementLibrary;
namespace Rotation;

sealed partial class ElementEditor {
 J Stock=>Src?["original"];
 J StockBase=>tools["original"]?["original"];
 List<J> StockRows=>List(Stock,"reactions");
 static readonly string[] StockColumns=["pyro","hydro","dendro","electro","cryo","frozen","quicken","core"];
 internal void MountStock()=>Change(()=>{
   var seed=tools["original"];
   Src["original"]=seed["original"].Copy();
   var native=Src["native"].AsArray();
   foreach(var graph in List(seed,"native"))
     if(!native.Any(x=>Id(Step(x))==Id(Step(graph))))native.Add(graph.Copy());
   Src["budget"]=Math.Max(Src["budget"].I(),seed["budget"].I());
 },"stock");
 string StockName(string k)=>Find(Stock,"elements",k)?["name"].Str()??(k switch{
    "impact"=>"冲击","core"=>"草原核","quicken"=>"原激化","frozen"=>"冻结",
    "pyro.core"=>"火击中核","electro.core"=>"雷击中核",_=>k});
 string StockTint(string k)=>k switch{
    "impact"=>Gold,"core" or "quicken"=>StockTint("dendro"),"frozen"=>StockTint("cryo"),
    "pyro.core"=>StockTint("pyro"),"electro.core"=>StockTint("electro"),_=>EL.Color(Find(Stock,"elements",k))};
 string StockDirection(J r)=>StockName(r["trigger"].Str().Split('.')[0])+" → "+StockName(r["aura"].Str());
 bool DrawStockPage(){
   switch(page){
     case "stock":StockMatrix();return true;
     case "stockElements":StockElements();return true;
     case "stockProducts":StockProducts();return true;
   }
   if(page.StartsWith("order:")){StockOrder(page[6..]);return true;}
   foreach(var table in new[]{"elements","products","reactions"}){
     if(!page.StartsWith(table+":"))continue;
     var x=Find(Stock,table,page[(table.Length+1)..]);
     if(x==null)return false;
     if(table=="elements")StockElement(x);
     else if(table=="products")StockProduct(x);
     else StockReaction(x);
     return true;
   }
   return false;
 }
 Button Cell(string title,Action open,string tint,string tip,bool on=false){
   var b=Btn(title,open,false,tip);
   b.Foreground=B(tint);b.FontSize=12;b.Background=B(on?"#315F70":"#303944");
   b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
   b.Padding=M(3,4);b.Margin=M(2,2);
   b.HorizontalContentAlignment=HorizontalAlignment.Center;
   return b;
 }
 void StockMatrix(){
   var rows=StockRows.OrderByDescending(x=>x["priority"].I()).ToList();
   int active=rows.Count(r=>!r["disabled"].Yes());
   Head("原版反应矩阵",active+" / "+rows.Count+" 个入口已启用    ·    "+List(Stock,"products").Count+" 组状态与产物");
   Add(Wrap(Btn("元素附着",()=>Open("stockElements")),Btn("状态与产物",()=>Open("stockProducts")),
      Btn("伤害公式",()=>Open("native")),Btn("扩展矩阵",()=>Open("matrix")),
      Btn("移出原版规则",()=>Change(()=>Src.AsObject().Remove("original"),"matrix"),false,"切回引擎内置匹配，保留五类伤害公式与扩展矩阵。可撤销。")));
   Add(Para("行是这次攻击，列是已有附着或产物。点击反应编辑条件、消耗和倍率。点击行名查看同一次命中的判定顺序。"));
   var grid=new Grid{MinWidth=751,Margin=M(2,4),Tag="原版反应矩阵"};
   var triggers=List(Stock,"elements").Select(Id).Where(x=>x!="physical").Concat(["impact","quicken"]).ToList();
   grid.ColumnDefinitions.Add(new(){Width=new(98)});
   foreach(string _ in StockColumns)grid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
   for(int i=0;i<=triggers.Count;i++)grid.RowDefinitions.Add(new(){Height=GridLength.Auto,MinHeight=34});
   Place(grid,Block(T("触发↓ 附着→",Dim,11),Back,3),0);
   for(int j=0;j<StockColumns.Length;j++){
     string key=StockColumns[j];
     string dest=key switch{"quicken" or "core"=>"products:"+key,"frozen"=>"products:freeze",_=>"elements:"+key};
     Place(grid,Cell(StockName(key),()=>Open(dest),StockTint(key),"编辑"+StockName(key)+"的定义"),j+1);
   }
   for(int i=0;i<triggers.Count;i++){
     string key=triggers[i];
     Place(grid,Cell(StockName(key)+"   ›",()=>Open("order:"+key),StockTint(key),"查看"+StockName(key)+"触发顺序"),0,i+1);
     for(int j=0;j<StockColumns.Length;j++){
       string aura=StockColumns[j],trigger=aura=="core"?key+".core":key;
       var cell=Col();cell.VerticalAlignment=VerticalAlignment.Center;
       foreach(var r in rows.Where(x=>x["trigger"].Str()==trigger&&x["aura"].Str()==aura)){
         bool off=r["disabled"].Yes();
         var caption=(off?"停  ":"")+Title(r);
         var b=Cell(caption,()=>Open("reactions:"+Id(r)),off?Dim:StockTint(key),
            StockDirection(r)+"    "+Title(r)+"    优先级 "+r["priority"]+(off?"    已禁用":"")+"\n"+Id(r),!off);
         b.Tag=Id(r);
         b.Background=B(off?"#303139":(r["reaction"].Str().StartsWith("lunar")||r["reaction"].Str().StartsWith("stellar"))?"#433C57":"#2C424B");
         var label=T(caption,off?Dim:StockTint(key),12,true);label.Margin=M(0,0);b.Content=label;
         cell.Children.Add(b);
       }
       if(cell.Children.Count==0){
         var none=T("·","#495463",13);none.HorizontalAlignment=HorizontalAlignment.Center;cell.Children.Add(none);
       }
       var box=Block(cell,i%2==0?"#23282F":"#272D34");box.Margin=M(1,1);
       Place(grid,box,j+1,i+1);
     }
   }
   var scroller=Scroll(grid);scroller.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
   scroller.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;Add(scroller);
   Add(Para("紫色底为月反应或星反应。每个格子按主附着归类，冻结、燃烧和原激化等共存条件可在许可图中查看。岩攻击与钝击先检查碎冰。"));
   Section("触发顺序");
   var order=Wrap();
   foreach(string key in rows.Select(x=>x["trigger"].Str()).Distinct()){
     int n=rows.Count(r=>r["trigger"].Str()==key);
     order.Children.Add(Cell(StockName(key)+"   "+n,()=>Open("order:"+key),StockTint(key),key));
   }
   Add(order);
 }
 void StockOrder(string key){
   Add(Wrap(Btn("‹  原版矩阵",()=>Open("stock")),T(StockName(key)+"   /   触发顺序",StockTint(key),16,true)));
   Add(Para("同一入口按优先级从高到低依次检查。每次消耗后按剩余量继续判断，许可条件不成立时继续下一条。"));
   var list=StockRows.Where(x=>x["trigger"].Str()==key).OrderByDescending(r=>r["priority"].I()).ToList();
   for(int i=0;i<list.Count;i++){
     var x=list[i];int index=i;
     void Move(int direction){
       if(index+direction<0||index+direction>=list.Count)return;
       var y=list[index+direction];
       Change(()=>{int a=x["priority"].I();x["priority"]=y["priority"].I();y["priority"]=a;});
     }
     var up=Btn("↑",()=>Move(-1));up.IsEnabled=i>0;
     var down=Btn("↓",()=>Move(1));down.IsEnabled=i+1<list.Count;
     var name=Btn(Title(x),()=>Open("reactions:"+Id(x)),false,Id(x));name.Width=142;
     var seq=T((i+1).ToString("D2"),Dim,12);seq.Width=28;
     var label=T(StockDirection(x),StockTint(x["aura"].Str()),13,true);label.Width=128;
     var item=Wrap(seq,up,down,label,name,Check("启用",!x["disabled"].Yes(),v=>ToggleStock(x,v)),T("优先级  "+x["priority"],Dim,12));
     Add(Block(item,i%2==0?Bar:PanelBg,3));
   }
 }
 void ToggleStock(J x,bool on)=>Change(()=>{if(on)x.AsObject().Remove("disabled");else x["disabled"]=true;});
 void StockElements(){
   Head("原版元素","7 种元素与物理入口");
   Add(Para("点击元素编辑附着许可、有效附着量和衰减时长。1 U 对应 25 点原始元素量。抗性来自目标设置。"));
   foreach(var x in List(Stock,"elements")){
     var pick=Cell(Title(x),()=>Open("elements:"+Id(x)),EL.Color(x),Id(x),true);pick.Width=118;
     var policy=x["policy"].Str() switch{"refresh"=>"重复附着刷新时长","overlap"=>"保留已有衰减速度",_=>"无普通残留附着"};
     var line=Wrap(pick,T(policy,Dim),T("数码  "+x["code"],Dim,12));
     if(Id(x)!="physical")line.Children.Add(Btn("触发顺序",()=>Open("order:"+Id(x))));
     Add(line);
   }
 }
 void StockElement(J x){
   Add(Wrap(Btn("‹  原版元素",()=>Open("stockElements")),T("●",EL.Color(x),18),NameField(x,140),T("数码  "+x["code"],Dim,12)));
   ColorField(x);
   if(x["formula"]==null){
     Add(Para("此入口没有普通残留附着。风与岩可触发反应，物理钝击可触发碎冰。"));
     Add(Btn("查看触发顺序",()=>Open("order:"+(Id(x)=="physical"?"impact":Id(x)))));return;
   }
   Field("重复附着",KeyPick([("refresh","刷新时长"),("overlap","保留衰减速度")],x["policy"].Str(),p=>x["policy"]=p,184));
   Add(Para("通过原生附着冷却后，先检查附着许可。拒绝时不触发元素反应，保留直伤。25 点对应 1 U。首次附着量和时长决定衰减速度，重复附着按上方方式合并。"));
   StockFormula("elements",x);
 }
 void StockProducts(){
   Head("状态与产物",List(Stock,"products").Count+" 组");
   Add(Para("参数组在编译规则集时求值，模拟过程只使用已发布的输出。点击任一条编辑具体节点。"));
   foreach(var x in List(Stock,"products")){
     var graph=x["formula"];var attrs=List(graph,"attributes");
     var pick=Btn(Title(x),()=>Open("products:"+Id(x)),false,Id(x));pick.Width=230;pick.HorizontalContentAlignment=HorizontalAlignment.Left;
     var text=string.Join("   ·   ",attrs.Take(3).Select(y=>Title(y)+" "+FormulaNames.Text(y["value"].D())));
     var line=Wrap(pick,T(text,Dim,12));
     Add(line);
   }
 }
 void StockProduct(J x){
   Add(Wrap(Btn("‹  状态与产物",()=>Open("stockProducts")),NameField(x,260),T(Id(x),Dim,12)));
   if(Id(x) is "polestarLevels" or "vortexLevels"){
     int max=Id(x)=="polestarLevels"?12:6;
     Add(Para($"在公式的「输入」面板中改变当前层数，可预览不同层数的两个结果。编译会逐层验证 0 至 {max} 层。"));
   }else{
     Add(Para("下方是节点组使用的参数。编辑公式可以把参数接入计算节点，最终按组输出取值。帧数为正整数，半径用米。"));
     if(Id(x) is "polestar" or "vortex")Add(Btn("编辑逐层变化   ›",()=>Open("products:"+Id(x)+"Levels")));
     if(Id(x) is "polestar" or "vortex" or "cloud" or "dew" or "moondrift")
       Add(Para("直接和间接反应倍率需要相应的伤害公式已挂载。角色或蓝图另行指定的领域时长与间隔保持优先。"));
   }
   StockFormula("products",x);
 }
 void StockFormula(string table,J row){
   var graph=row["formula"];
   var original=Find(StockBase,table,Id(row))?["formula"];
   Formula(Id(Step(graph)),graph,Id(row),v=>row["formula"]=v,original);
 }
}