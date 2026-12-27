using static Rotation.RuleBook;
using static Rotation.FormulaNames;
namespace Rotation;

sealed partial class RuleBook {
 internal J ElementSpec{get;private set;}
 internal bool Embedded=>ElementSpec!=null;
 internal IReadOnlyDictionary<string,string> InputFields=>embeddedNames??Fields;
 Dictionary<string,string> embeddedNames;
 static readonly Dictionary<string,string> ExtraInputs=new(){
  ["incoming"]="来量（U）",["existing"]="已有附着量（U）",["cooldown"]="独立冷却剩余帧",["auraCount"]="附着种类数",
  ["icdGroup"]="原生附着冷却组",["icdTag"]="原生附着标签",["reverse"]="反向触发",["aura"]="已有附着元素数码",
  ["owner"]="附着者队位",["levelBase"]="等级系数",["element"]="触发元素数码",["multiplier"]="反应倍率",["reactBonus"]="反应加成",
  ["flat"]="基础伤害附加值",["actor"]="触发者队位",["target"]="目标编号",["frame"]="当前帧",
  ["epsilon"]="最小有效量",["incomingRaw"]="来量（点）",["existingRaw"]="已有附着（点）",
  ["pyro"]="火附着量",["hydro"]="水附着量",["cryo"]="冰附着量",["electro"]="雷附着量",["dendro"]="草附着量",
  ["quicken"]="原激化量",["fuel"]="燃烧燃料量",["burning"]="燃烧量",["frozen"]="冻结量",
  ["stacks"]="当前层数",["poise"]="削韧值",["reacted"]="已经反应",["converted"]="已转化反应",["blunt"]="钝击",["rock"]="岩攻击",
  ["bountiful"]="丰穰之核",["ready"]="结晶冷却结束"
 };
 internal static RuleBook ForElement(J source,J tools){
  CheckShape(source);
  var spec=tools["specs"][Step(source)["id"].Str()]??throw new InvalidDataException("当前步骤没有开放的公式入口。");
  var all=spec["fields"];
  return new(Home){
    Doc=source.Copy(),ElementSpec=spec,Dirty=true,startup=Task.CompletedTask,
    Catalog=new Obj{["signatures"]=tools["signatures"].Copy(),["fields"]=all.Copy(),["probes"]=new Obj()},
    embeddedNames=all.Pairs().ToDictionary(x=>x.Key,x=>ExtraInputs.GetValueOrDefault(x.Key,Fields.GetValueOrDefault(x.Key,x.Key)))
  };
 }
}

sealed partial class RulesPane {
 internal Action<J> AcceptFormula;
 internal J ElementInputs;
 internal J ElementRecord;
 internal string ElementOwner="";
 J Inputs=>ElementInputs??=book.ElementSpec["example"].Copy();
 internal static J EditFormula(Window parent,MainWin w,J source,J catalog,string owner,J row=null){
   J result=null;
   var model=ForElement(source,catalog);
   var pane=new RulesPane(w,model){ElementOwner=owner,ElementRecord=row,ElementInputs=row?["inputs"]?.Copy()};
   var bounds=SystemParameters.WorkArea;
   var dialog=Dialog(parent,"公式节点    /    "+Title(source),Math.Min(bounds.Width-16,1480),Math.Min(bounds.Height-24,895));
   dialog.Content=pane;
   pane.AcceptFormula=d=>{result=d;dialog.Close();};
   dialog.PreviewKeyDown+=(_,e)=>{if(!e.Handled)pane.HandleKey(e);};
   dialog.Closing+=(_,e)=>{
     if(result!=null||J.DeepEquals(model.Doc,source))return;
     if(MessageBox.Show(dialog,"关闭后将放弃本次公式修改。是否放弃？","公式节点",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
   };
   dialog.ShowDialog();return result;
 }
 internal Task ConfirmFormula()=>Guard(async()=>{
   await book.Compile();
   AcceptFormula?.Invoke(doc.Copy());
 });
 IEnumerable<(string Key,string Label)> ElementRoles(){
   yield return("output",PrimaryTitle());
   yield return("crit","许可条件");
   if(book.ElementSpec["aux"]!=null)yield return("aux",book.ElementSpec["aux"].Str());
 }
 string PrimaryTitle()=>book.ElementSpec["id"].Str()=="original.product"?Find(doc,"groups",Step(doc)["output"].Str())?["outputName"].Str()??"主参数":book.ElementSpec["output"].Str();
 void ElementTree(){
   tree.Children.Add(T("结算入口",Blue,12,true));
   foreach(var (key,label) in ElementRoles()){
     string id=Step(doc)[key].Str();
     var v=Find(doc,"groups",id);
     tree.Children.Add(Btn(label,()=>Go(id),false,v==null?"缺少入口绑定":Title(v)));
   }
   tree.Children.Add(Para("许可不成立时跳过其他输出。节点只读当前快照，消耗、附着与伤害由战斗引擎提交。"));
 }
 async Task ElementPreview(){
   delay.Stop();int n=++previewJob;
   try{
     var pkg=await book.Compile();
     if(n!=previewJob)return;
     canvas.Units=List(pkg,"code").ToDictionary(v=>v["node"].Str(),v=>v["unit"].Str());
     canvas.ErrorNode="";canvas.Difference="";
     var res=await ElementLibrary.Tool("element-preview","source",doc,Inputs);
     if(n!=previewJob)return;
     Prediction=res;canvas.Values=res["values"];
     var spec=book.ElementSpec;
     var text=(ElementRecord==null?"样例输入":"F"+ElementRecord["frame"]+" 快照副本")+"    ·    ";
     if(res["allowed"].Yes()){
       text+=PrimaryTitle()+"  "+Show(res["value"].D(),spec["unit"].Str());
       if(res["exports"] is {} outputs)text+="    ·    另有 "+outputs.Pairs().Count()+" 项输出";
       if(spec["aux"]!=null)text+="    ·    "+spec["aux"].Str()+"  "+Text(res["aux"].D());
       if(ElementRecord?["native"] is {} raw)text+="    ·    原生  "+Text(raw.D())+"    差 "+Text(res["value"].D()-raw.D());
     }else{
       var stops=List(res,"stops").Select(x=>x.Str()).ToList();
       canvas.Difference=stops.FirstOrDefault()??"";
       var labels=stops.Select(id=>Nodes(doc).FirstOrDefault(x=>Id(x)==id)).Where(v=>v!=null).Select(Title).Distinct();
       text+="许可未通过    "+string.Join("、",labels);
     }
     Say(text,res["allowed"].Yes()?Green:Gold);
   }catch(Exception e){if(n==previewJob){canvas.Values=Prediction=null;Report(e);}}
   finally{if(n==previewJob){canvas.RefreshValues();if(!inspect.IsKeyboardFocusWithin)Inspector();}}
 }
 void ElementInspector(){
   var spec=book.ElementSpec;
   inspect.Children.Add(T(spec["name"].Str(),Blue,14,true));
   if(spec["id"].Str()=="original.product"){
     if(Prediction?["exports"] is {} exports){
       var result=Find(doc,"groups",Step(doc)["output"].Str());
       inspect.Children.Add(Para(PrimaryTitle()+"    "+Text(Prediction["value"].D()),Green));
       foreach(var field in List(result,"results"))
         inspect.Children.Add(Para(Title(field)+"    "+Text(exports[Id(field)].D()),White));
     }
     if(tab!=1){inspect.Children.Add(Para("产物参数在发布时按组输出计算。改动参数或接线可重新试算。"));return;}
   }
   if(tab==1){
     foreach(var (key,label) in ElementRoles()){
       var item=Find(doc,"groups",Step(doc)[key].Str());
       inspect.Children.Add(T(label,Dim,12));
       inspect.Children.Add(Btn(item==null?"未绑定":Title(item),()=>Go(Id(item))));
     }
     inspect.Children.Add(Para("选中公式组可修改入口绑定。相同快照可重复试算，不会重复触发反应。"));
     if(Prediction!=null)inspect.Children.Add(Para(message.Text,Green));
     return;
   }
   if(tab==2){
     var samples=List(w.RuleReport?["elementRun"],"records").Where(r=>r["inputs"]!=null&&r["path"].Str()==spec["id"].Str()&&
       (ElementOwner==""||r["rule"].Str()==ElementOwner||r["element"].Str()==ElementOwner||r["reaction"].Str()==ElementOwner||spec["id"].Str().StartsWith("native."))).ToList();
     inspect.Children.Add(Para("选中记录会复制该次公式输入。返回「输入」可以试改数值。"));
     inspect.Children.Add(Btn("使用样例",()=>Sample(null)));
     if(samples.Count==0)inspect.Children.Add(Para("没有相同对象的快照。请启用节点记录并模拟。",Gold));
     else{
       int pos=0;
       var list=Col();
       void More(){
         list.Children.Clear();
         if(pos>0)list.Children.Add(Btn("上一页",()=>{pos-=50;More();}));
         foreach(var item in samples.Skip(pos).Take(50))list.Children.Add(Btn("F"+item["frame"]+"   目标 "+item["target"]+"    "+Text(item["value"].D()),()=>Sample(item),false,"步骤 #"+item["seq"]));
         if(pos+50<samples.Count)list.Children.Add(Btn("下一页",()=>{pos+=50;More();}));
       }
       More();inspect.Children.Add(list);
     }
     return;
   }
   inspect.Children.Add(Para(ElementRecord==null?"样例输入，可直接试改。":"F"+ElementRecord["frame"]+" · 已复制的记录，调整不影响排轴。"));
   inspect.Children.Add(Wrap(Btn("重置",()=>Sample(ElementRecord)),Btn("样例输入",()=>Sample(null)),Btn("试算",()=>_=Preview(),true)));
   var used=Nodes(doc).Where(n=>n["op"].Str()=="input").Select(n=>n["ref"].Str()).ToHashSet();
   foreach(var (field,label) in book.InputFields.OrderByDescending(p=>used.Contains(p.Key))){
     var unit=book.Catalog["fields"][field].Str();
     var row=Inputs;
     if(unit=="boolean"){
       inspect.Children.Add(Check(label,row[field].D()!=0,on=>{row[field]=on?1:0;QueuePreview();}));
     }else{
       double scale=unit=="percent"?100:1;
       bool stack=field=="stacks";
       var num=new NumericField(Text(row[field].D()*scale),stack?0:-1e12,stack?(spec["id"].Str()=="original.polestar"?12:6):1e12,stack,v=>{
         if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var f)){row[field]=f/scale;QueuePreview();}
       },116,dragScale:unit=="factor"?.1:1);
       num.ToolTip=field;
       inspect.Children.Add(Labelled(label+(scale==100?" %":""),num,118));
     }
   }
   void Sample(J selected){
     ElementRecord=selected;
     ElementInputs=selected?["inputs"]?.Copy();
     SetTab(3);QueuePreview();
   }
 }
}
