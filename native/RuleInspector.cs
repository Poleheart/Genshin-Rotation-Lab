using static Rotation.RuleBook;
using static Rotation.FormulaNames;
namespace Rotation;
sealed partial class RulesPane {
 string dragID;
 Point dragStart;
 void RefreshTree(){
   tree.Children.Clear();
   ShowUsageInTree();
   foreach(var(key,label) in new[]{("groups","公式组"),("attributes","自定义属性"),("ports","修正端口")}){
     if(key=="ports"&&book.Embedded)continue;
     var list=List(doc,key);tree.Children.Add(T(label+"   "+list.Count,Dim,11,true));
     foreach(var item in list){
       string id=Id(item);
       bool chosen=canvas.Selection==id;
       string prefix=key=="groups"?(id==canvas.Group?"▾ ":"▸ "):key=="ports"?(item["public"].Yes()?"● ":"○ "):"◇ ";
       var b=Btn("",()=>Go(id),chosen,id+"\n拖动重排。编号固定，改名不会改变引用。");
       bool idle=key=="ports"&&usage!=null&&usage.Reads.TryGetValue(id,out var sites)&&sites.Count==0;
       b.Content=T(prefix+Title(item)+(idle?"   · 未接入":""),idle?Gold:key=="ports"?Green:key=="attributes"?Gold:White,12);
       b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
       b.Margin=M(4,1);b.Padding=M(3,1);b.Background=B(chosen?"#345B84":id==canvas.Group?"#393E47":"#272B31");
       b.PreviewMouseLeftButtonDown+=(_,e)=>{dragStart=e.GetPosition(tree);dragID=id;};
       b.PreviewMouseLeftButtonUp+=(_,_)=>dragID=null;
       b.PreviewMouseMove+=(_,e)=>{
          if(e.LeftButton==MouseButtonState.Pressed&&dragID==id&&(e.GetPosition(tree)-dragStart).Length>6){
            dragID=null;DragDrop.DoDragDrop(b,new DataObject("RuleBook/"+key,id),DragDropEffects.Move);
          }
       };
       b.AllowDrop=true;
       b.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("RuleBook/"+key)?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
       b.Drop+=(_,e)=>{if(e.Data.GetData("RuleBook/"+key) is string src){book.Reorder(key,src,id);e.Handled=true;}};
       tree.Children.Add(b);
     }
   }
   if(book.Embedded){ElementTree();return;}
   tree.Children.Add(T("沿用原生",Dim,11,true));
   tree.Children.Add(Para("附着与反应、护盾、怪物机制、实际扣血、事件和回调。",Dim));
 }
 void Inspector(){
   inspect.Children.Clear();
   if(doc==null)return;
   if(tab!=0){if(book.Embedded)ElementInspector();else TraceInspector();return;}
   if(canvas.PanelSelected){canvas.Editor.RulePanel(inspect,canvas.Selection);return;}
   var item=active;
   if(item==null)return;
   string id=Id(item),kind=SetOf(doc,id);
   void Label(string k,FrameworkElement e)=>inspect.Children.Add(Labelled(k,e,76));
   void TextBoxField(string k,J o,string key){
     var a=Box(o[key].Str());
     void Commit(){
       string v=a.Text.Trim();
       if(v!=o[key].Str()&&Resolve(doc,id)==item&&v!="")book.Edit(()=>o[key]=v);
     }
     a.LostKeyboardFocus+=(_,_)=>Commit();
     a.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Commit();canvas.Focus();e.Handled=true;}};
     Label(k,a);
   }
   void Choice(string label,J o,string field,IEnumerable<(string,string)> options,Action<string> more=null){
     var values=options.ToList();
     string value=o[field].Str();
     if(!values.Any(x=>x.Item1==value))values.Insert(0,(value,value==""?"请选择":"缺失 · "+value));
     Label(label,KeyPick(values,value,v=>book.Edit(()=>{
       if(v=="")o.AsObject().Remove(field);else o[field]=v;
       more?.Invoke(v);
     })));
   }
   void Numeric(string label,string key,bool optional=false){
     string unit=item["unit"].Str();
     double scale=unit=="percent"?100:1;
     var value=item[key]?.D()??0;
     if(unit=="boolean"&&!optional){inspect.Children.Add(Check(label,value!=0,v=>book.Edit(()=>item[key]=v?1:0)));return;}
     var edit=new NumericField(Text(value*scale),-1e10,1e10,false,v=>{
       if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var f)&&item==active)book.Edit(()=>item[key]=f/scale);
     },113,dragScale:unit=="factor"?.1:1);
     var toggle=Btn(item[key]==null?"添加":"移除",()=>book.Edit(()=>{
       if(item[key]==null)item[key]=item["value"].D();else item.AsObject().Remove(key);
     }));
     Label(label+(scale==100?" %":""),optional?(item[key]==null?toggle:Docked(edit,right:toggle)):edit);
   }
   void UnitField(string key="unit")=>Choice("单位",item,key,Units.Select(p=>(p.Key,p.Value)));
   var type=kind switch{"groups"=>"公式组","ports"=>"修正端口","attributes"=>"规则属性",_=>Ops.GetValueOrDefault(Op(item),"公式节点")};
   inspect.Children.Add(T(type,Blue,14,true));
   TextBoxField("名称",item,"name");
   var read=T(id,Dim,11);read.ToolTip=id;
   Label("固定编号",Docked(read,right:Btn("复制",()=>Clipboard.SetText(id),false,"复制端口或节点编号")));
   InspectUsage(id,kind);
   if(kind=="ports"){
     var stage=ModSignature.Stage(item);
     Label("结算步骤",KeyPick(ModSignature.Steps.Select(p=>(p.Key,p.Value)),stage,v=>book.Edit(()=>ModSignature.Declare(item,v))));
     if(!ModSignature.IsDirect(item)){
       if(ModSignature.HasStat(stage))
         Label("接收属性",KeyPick(ModSignature.StatsFor(stage).Select(t=>(t,BlueprintPane.StatName(t))),item["stat"].Str(),stat=>book.Edit(()=>ModSignature.Declare(item,stage,stat))));
       inspect.Children.Add(Para(ModSignature.Sides.GetValueOrDefault(ModSignature.SideOf(item))+"  ·  "+FormulaNames.Unit(item["unit"].Str())+"  ·  求和"));
       inspect.Children.Add(Check("公开给构造修正",item["public"].Yes(),v=>book.Edit(()=>item["public"]=v)));
       inspect.Children.Add(Para("此端口经原生步骤结算。绑定方案后，用「构造修正」选择该端口。直伤公式会跳过它。",Green));
       return;
     }
     Label("作用侧",KeyPick(new[]{("actor","攻击来源"),("target","命中目标")},ModSignature.SideOf(item),v=>book.Edit(()=>item["side"]=v)));
     UnitField();
     Choice("聚合方式",item,"combine",Combine.Select(x=>(x.Key,x.Value)));
     inspect.Children.Add(Wrap(Check("公开给构造修正",item["public"].Yes(),v=>book.Edit(()=>item["public"]=v)),
       Check("必填",item["required"].Yes(),v=>book.Edit(()=>item["required"]=v))));
     if(item["combine"].Str() is "product" or "sumFactor" or "maxFactor")
       inspect.Children.Add(Para("接收比例，输出倍率。没有贡献时返回 1。撤销后根据剩余贡献重新计算。"));
     else if(!item["required"].Yes())Numeric("缺省值","default");
     inspect.Children.Add(Btn("在当前组中读取",()=>AddNode("port",canvas.Center,id),true));
     if(item["combine"].Str() is "product" or "sumFactor")
       inspect.Children.Add(Para("20% 与 30% "+(item["combine"].Str()=="product"?"逐份相乘得到 ×1.56。":"同区相加得到 ×1.50。")+"用乘法接入组输出。",Dim));
     if(item["public"].Yes())inspect.Children.Add(Para("绑定当前规则后，可在「构造修正」的「已知端口」里选择。修改草稿后需重新绑定。",Dim));
   }else if(kind=="attributes"){
     UnitField();Numeric("初值","value");Numeric("下限","min",true);Numeric("上限","max",true);
     inspect.Children.Add(Btn("在当前组中读取",()=>AddNode("attr",canvas.Center,id),true));
   }else if(kind=="groups"){
     UnitField("result");
     inspect.Children.Add(Wrap(Btn("组输入  "+RuleGraph.Params(item).Count(),()=>Select(SocketInterfaces.Inputs)),Btn("组输出  "+RuleGraph.Outputs(item).Count(),()=>Select(SocketInterfaces.Outputs))));
     foreach(var output in RuleGraph.Outputs(item)){
       var src=Node(doc,RuleGraph.Base(output.Wire));
       inspect.Children.Add(Para(output.Label+" ← "+(src==null?"未连接":Title(src)),src==null?Gold:Dim));
     }
     var step=Step(doc);
     var groups=List(doc,"groups");
     var spec=book.ElementSpec;
     inspect.Children.Add(T((spec?["name"].Str()??"普通直伤")+" · 入口绑定",Blue,12,true));
     Choice(spec==null?"伤害":"结果",step,"output",groups.Where(x=>x["result"].Str()==(spec?["unit"].Str()??"amount")).Select(x=>(Id(x),Title(x))));
     Choice(spec==null?"暴击":"许可",step,"crit",groups.Where(x=>x["result"].Str()=="boolean").Select(x=>(Id(x),Title(x))));
     if(spec?["aux"]!=null)Choice("附加输出",step,"aux",groups.Where(x=>x["result"].Str()=="number").Select(x=>(Id(x),Title(x))));
     TextBoxField(spec==null?"规则集名":"公式名",doc,"name");
     inspect.Children.Add(Para("只读公式 · 允许纯计算、采样和调用其他只读组。禁止写入、抽样和事件。"));
     inspect.Children.Add(PreferenceTheme.BindNodeKeys(Para(""),TextBlock.TextProperty,
       "拖到空心 ＋ 创建接口，拖到已有主结果替换来源。双击或 Tab 进入调用组，{mute} 禁用，H 折叠。"));
   }else{
     string op=Op(item);
     if(op is "const" or "param"){UnitField();Numeric(op=="param"?"默认值":"常量","value");}
     var face=canvas.Draft.Nodes.FirstOrDefault(x=>x.Id==id);
     if(face?.Rule!=null){
       inspect.Children.Add(PreferenceTheme.BindNodeKeys(Btn("",()=>canvas.Editor.RuleSwitch(id)),
         ContentControl.ContentProperty,face.Muted?"启用节点   {mute}":"禁用节点   {mute}"));
       if(face.Muted)inspect.Children.Add(Para(canvas.Editor.RuleMuteNote(face),Gold));
       if(!canvas.Used.Contains(id))inspect.Children.Add(Para("未接入组输出。此节点不会影响结算。",Gold));
     }
     if(op=="input")Choice("读取字段",item,"ref",book.InputFields.Select(x=>(x.Key,x.Value)),v=>{if(book.Embedded)item["name"]=book.InputFields.GetValueOrDefault(v,v);});
     string source=op switch{"call"=>"groups","attr"=>"attributes","count" or "present" or "port"=>"ports",_=>null};
     if(source!=null){
       Choice("读取对象",item,"ref",List(doc,source).Where(x=>(op!="call"||Id(x)!=canvas.Group)&&(source!="ports"||ModSignature.IsDirect(x))).Select(x=>(Id(x),Title(x))),v=>{
         if(op=="call"){
           item.AsObject().Remove("bind");item.AsObject().Remove("defaults");
           RuleGraph.Rewrite(group,src=>src.StartsWith(id+"@",StringComparison.Ordinal)?"":src);
         }
       });
       if(op=="call"&&face!=null)canvas.Editor.RuleCall(inspect,face);
       if(source=="ports"){
         int count=List(doc,"ports").Count;
         var add=Btn("＋ 修正端口",()=>NewObject("ports"),true,
           count<MaxPorts?"在本规则中创建一个独立端口，保留当前节点的读取对象。":"本规则已达修正端口上限。");
         add.IsEnabled=count<MaxPorts;
         inspect.Children.Add(Docked(add,right:T($" {count} / {MaxPorts}",Dim,11)));
       }
       inspect.Children.Add(Btn("查看引用对象",()=>Go(Ref(item))));
     }
     if(Arity(op)>0){
       Choice("运算",item,"op",Ops.Where(x=>Arity(x.Key)==Arity(op)).Select(x=>(x.Key,x.Value)));
       string[] names=Inputs(op),wires=Wires(item);
       for(int i=0;i<names.Length;i++){
         int slot=i;
         Label(names[i],KeyPick(RuleSources(id).Prepend(("","断开")),
           i<wires.Length?wires[i]:"",src=>book.Link(canvas.Group,src,id,slot)));
       }
     }
     if(!book.Embedded)Choice("对照步骤",item,"probe",Probes.Select(x=>(x.Key,x.Value)).Prepend(("","不对照")));
     if(face!=null)foreach(var port in Blueprint.Ports(face).Out){
       var wire=RuleGraph.Wire(new(id,port.Id));
       if(wire!=group["output"].Str()&&FormulaOps.Unit(group["result"].Str())==port.Type)
         inspect.Children.Add(Btn(port.Label+" → 主结果",()=>book.Edit(()=>group["output"]=wire)));
     }
     if(canvas.At(id) is J value){
       inspect.Children.Add(T("草稿   "+Show(value.D(),canvas.Units.GetValueOrDefault(id)),Green,13,true));
       if(SelectedHit?["native"]?[item["probe"].Str()] is J before)inspect.Children.Add(T("原生   "+Show(before.D(),canvas.Units.GetValueOrDefault(id)),Blue,13,true));
     }
   }
   inspect.Children.Add(Wrap(Btn("复制为新对象",Duplicate,false,"Shift + D"),Btn("移除",Remove)));
   var used=Uses(doc,id).ToList();
   inspect.Children.Add(T("使用者   "+used.Count,Blue,12,true));
   foreach(var consumer in used){
     string name=Title(consumer);
     var parent=Owner(doc,Id(consumer));
     var prefix=parent!=null?Title(parent)+" / ":"";
     if(name==""){inspect.Children.Add(Para("入口 · "+(book.ElementSpec?["name"].Str()??"普通直伤")));continue;}
     inspect.Children.Add(Btn(prefix+name,()=>Go(Id(consumer))));
   }
 }
}
