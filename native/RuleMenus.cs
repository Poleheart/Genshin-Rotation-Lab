using static Rotation.RuleBook;
using static Rotation.FormulaNames;
namespace Rotation;
sealed partial class RulesPane {
 Popup menu;
 void Menu(string label,IEnumerable<(string Name,Action Select)> choices,bool filter=false){
   if(menu!=null)menu.IsOpen=false;
   var popup=menu=new Popup{Placement=PlacementMode.MousePoint,StaysOpen=false,AllowsTransparency=true,PlacementTarget=this};
   var entries=choices.ToList();var items=Col();var search=Box("");
   void Run(Action fn){popup.IsOpen=false;canvas.Focus();fn();}
   void Refresh(){
     items.Children.Clear();
     foreach(var row in entries.Where(e=>e.Name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
       var button=Btn("",()=>Run(row.Select));
       button.Content=T(row.Name);button.ToolTip=row.Name;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=M(4,1);
       items.Children.Add(button);
     }
   }
   search.TextChanged+=(_,_)=>Refresh();
   search.KeyDown+=(_,e)=>{
     if(e.Key==Key.Escape)popup.IsOpen=false;
     if(e.Key==Key.Enter&&items.Children.Count>0)((Button)items.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   };
   Refresh();
   var top=Col(T(label,Blue,13,true));if(filter)top.Children.Add(search);
   popup.Child=new Border{Background=B(PanelBg),BorderBrush=B(Line),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),
    Width=318,MaxHeight=Math.Min(w.ActualHeight*.76,515),Padding=M(5),Child=Docked(Scroll(items),top)};
   popup.Opened+=(_,_)=>{if(filter)search.Focus();};
   popup.IsOpen=true;
 }
 void Files(){
   var menu=new List<(string,Action)>{
     ("复制内置 · 普通直伤等价图",()=>OpenSource(CloneDefinition(book.Template))),
     ("复制当前规则集",()=>OpenSource(CloneDefinition(doc))),
     ("导入规则包…",Import),("导出草稿的编译包…",Export),
   };
   if(w.BoundRules?["package"] is J active)menu.Insert(2,("打开方案快照",()=>OpenSource(active["source"])));
   foreach(var (_,pkg) in book.Library()){
      var source=pkg["source"];
      menu.Add(("已发布   "+Title(source)+"   v"+source["revision"].I()+"   "+pkg["hash"].Str()[..Math.Min(pkg["hash"].Str().Length,7)],
        ()=>_=Guard(async()=>{await book.Import(pkg);OpenGroup(Step(doc)["output"].Str());})));
   }
   Menu("规则集 · 当前草稿自动保存",menu,true);
 }
 void OpenSource(J d){
   book.Open(d);OpenGroup(Step(doc)["output"].Str());
 }
 void Export()=>_=Guard(async()=>{
   var pkg=await book.Compile();
   var dialog=new Microsoft.Win32.SaveFileDialog{Filter="战斗规则包|*.json",FileName="direct.rule.json"};
   if(dialog.ShowDialog(w)==true){Atomic(dialog.FileName,pkg.ToJsonString(Pretty));Say("已导出源图、依赖、只读指令和校验摘要。");}
 });
 void Import()=>_=Guard(async()=>{
   var dialog=new Microsoft.Win32.OpenFileDialog{Filter="战斗规则包|*.json"};
   if(dialog.ShowDialog(w)!=true)return;
   var pkg=J.Parse(File.ReadAllText(dialog.FileName));
   await book.Import(pkg);OpenGroup(Step(doc)["output"].Str());
   Say("已载入为可编辑草稿，方案绑定保持不变。");
 });
 void AddObject(){
   List<(string,Action)> options=[("公式组",()=>NewObject("groups")),("属性",()=>NewObject("attributes"))];
   if(!book.Embedded)options.Add(("修正端口",()=>NewObject("ports")));
   Menu("添加规则对象",options);
 }
 const int MaxPorts=128;
 internal void NewObject(string kind){
   var id=ID(kind[..1]);J item;
   if(kind=="groups"){
     var node=ID("n");
     item=new Obj{["name"]="新公式组",["capability"]="pure",["result"]="amount",["output"]=node,["nodes"]=new Arr(new Obj{
       ["id"]=node,["op"]="const",["x"]=40,["y"]=80,["unit"]="amount",["name"]="基础量",["value"]=0})};
   }else if(kind=="ports"){
     var ports=List(doc,"ports");
     if(ports.Count>=MaxPorts){Say($"这份战斗规则最多可定义 {MaxPorts} 个修正端口。",Gold);return;}
     var used=ports.Select(Title).ToHashSet(StringComparer.OrdinalIgnoreCase);
     var name=Enumerable.Range(1,MaxPorts+1).Select(i=>"独立乘区 "+(i<=26?((char)('A'+i-1)).ToString():i.ToString())).First(v=>!used.Contains(v));
     item=new Obj{["name"]=name,["unit"]="percent",["combine"]="sumFactor",["public"]=true};
   }else item=new Obj{["name"]="新属性",["unit"]="number",["value"]=0};
   item["id"]=id;
   book.Edit(()=>doc[kind].AsArray().Add(item));Go(id);rightOpen=true;Reflow();
 }
 void NodeMenu(Point pos)=>canvas.Search();
 internal J AddNode(string op,Point at,string reference=null){
   var id=ID("n");
   var n=new Obj{["id"]=id,["name"]=Ops[op],["op"]=op,["x"]=Math.Round(at.X),["y"]=Math.Round(at.Y)};
   if(op=="const"){n["value"]=1;n["unit"]="number";}
   if(op=="input")n["name"]=book.InputFields[reference];
   if(op is "count" or "present")reference??=Id(List(doc,"ports").FirstOrDefault(ModSignature.IsDirect));
   if(reference!=null){
     n["ref"]=reference;
     var target=op=="input"?null:Resolve(doc,reference);if(target!=null)n["name"]=Title(target);
   }
   if(Arity(op)>0)n["args"]=new Arr(Enumerable.Range(0,Arity(op)).Select(i=>(J)"").ToArray());
   book.Edit(()=>group["nodes"].AsArray().Add(n));Select(id);
   return n;
 }
}
