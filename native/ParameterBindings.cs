namespace Rotation;

// Runtime sockets are always available. Less common settings can be exposed
// independently without filling the canvas with text IDs and option lists.
sealed record ParameterOption(string Id,string Label,PortType Type,Func<object> Read,Action<object> Write=null,
    double Min=-1e9,double Max=1e9,bool Whole=false,string[] Choices=null,string[] Keys=null) {
  internal bool Fixed=>Write!=null;
  internal string Display=>Read() is string text?text:Choices!=null&&Convert.ToDouble(Read())>=0&&Convert.ToDouble(Read())<Choices.Length
    ?Choices[Convert.ToInt32(Read())]:Blueprint.Fmt(Convert.ToDouble(Read()));
  internal string Help=>Label+" · "+Blueprint.PortLabel(Type)+(Fixed?" · 编译时取值":" · 使用时求值")+
    (Choices==null?"":"\n"+string.Join("　",Choices.Select((x,i)=>i+" "+x)));
}
static partial class ParameterFields {
  // The inspector and MCP change the same declaration. Refuse to silently
  // drop a live wire, especially a one-to-many parameter output.
  internal static void Visibility(BlueprintDoc doc,BlueprintNode n,string id,bool output,bool visible){
    var p=Options(n).FirstOrDefault(x=>x.Id==id);
    if(p==null||!output&&!p.Fixed)throw new InvalidOperationException("该参数没有可切换的输入或输出。");
    var list=(output?n.ParameterOutputs:n.ConfigurationInputs)?.ToList()??[];
    if(list.Contains(id)==visible)return;
    if(!visible&&doc.Links.Any(l=>output?l.From.Node==n.Id&&l.From.Port==Tap(id):l.To.Node==n.Id&&l.To.Port==id))
     throw new InvalidOperationException("此端口仍在使用，请先断开连线。");
    if(visible)list.Add(id);else list.Remove(id);
    if(output)n.ParameterOutputs=list.Count>0?list:null;else n.ConfigurationInputs=list.Count>0?list:null;
  }
  internal static string Tap(string id)=>"param."+id;
  internal static string Origin(string output)=>output?.StartsWith("param.",StringComparison.Ordinal)==true?output[6..]:null;
  internal static (PortDef[] In,PortDef[] Out) Ports(BlueprintNode n,PortDef[] ins,PortDef[] outs){
    var fields=For(n);
    if(fields.Count!=0){
      var extra=fields.Where(f=>!ins.Any(p=>p.Id==f.Id)).Select(f=>new PortDef(f.Id,f.Label,f.Type)).ToArray();
      if(extra.Length!=0)ins=[..ins,..extra];
    }
    foreach(var f in fields){
      if(f.Choices==null||f.Flag)continue;
      int i=Array.FindIndex(ins,p=>p.Id==f.Id);
      if(i>=0)ins[i]=ins[i] with{Type=PortType.Menu,MenuId=MenuCatalog.Domain(n.Type,f.Id,n.AttackVersion==2)};
    }
    if(n.Type is "input" or "constant"&&n.MenuId!=null)outs=outs.Select(p=>p.Id=="value"?p with{Type=PortType.Menu,MenuId=n.MenuId}:p).ToArray();
    if(n.Type=="output"&&n.MenuId!=null)ins=ins.Select(p=>p.Id=="value"?p with{Type=PortType.Menu,MenuId=n.MenuId}:p).ToArray();
    if(n.Type is "skillGroup" or "formulaGroup"){
      var args=n.Type=="skillGroup"?n.Arguments:FormulaOps.Parameters(n).ToList();
      for(int i=0;i<ins.Length;i++){
        var p=ins[i];
        if(p.Id.StartsWith("arg.")&&args.FirstOrDefault(x=>x.Id==p.Id[4..])?.MenuId is string id)
          ins[i]=p with{Type=PortType.Menu,MenuId=id};
      }
      var results=n.Type=="skillGroup"?n.Returns.Select(x=>(x,"out."+x.Id)):FormulaOps.Results(n.Formula);
      foreach(var (def,socket) in results){
        int i=Array.FindIndex(outs,p=>p.Id==socket);
        if(i>=0&&def.MenuId!=null)outs[i]=outs[i] with{Type=PortType.Menu,MenuId=def.MenuId};
      }
    }
    if(n.ConfigurationInputs is not {Count:>0}&&n.ParameterOutputs is not {Count:>0})return(ins,outs);
    PortDef Project(ParameterOption p,string id){
      if(p.Choices!=null&&p.Type!=PortType.Boolean)return new(id,p.Label,PortType.Menu,false,MenuCatalog.Domain(n.Type,p.Id,n.AttackVersion==2));
      if(ins.FirstOrDefault(x=>x.Id==p.Id)?.MenuId is string menu)return new(id,p.Label,PortType.Menu,false,menu);
      return new(id,p.Label,p.Type);
    }
    var options=Options(n).ToLookup(x=>x.Id);
    if(n.ConfigurationInputs!=null)
      foreach(string id in n.ConfigurationInputs.Distinct()){
        if(options[id].FirstOrDefault() is {Fixed:true} p)ins=[..ins,Project(p,id)];
      }
    if(n.ParameterOutputs!=null)
      foreach(string id in n.ParameterOutputs.Distinct()){
        if(options[id].FirstOrDefault() is {} p)outs=[..outs,Project(p,Tap(id))];
      }
    return(ins,outs);
  }
  internal static List<ParameterOption> Options(BlueprintNode n){
    var rows=For(n).Select(p=>new ParameterOption(p.Id,p.Label,p.Type,()=>p.Get(),null,p.Min,p.Max,p.Integer,p.Choices,p.Keys)).ToList();
    if(n.Rule!=null)return [];
    if(n.Type is "formulaGroup" or "skillGroup"){
      foreach(var arg in n.Type=="formulaGroup"?FormulaOps.Parameters(n):n.Arguments){
        rows.Add(new("arg."+arg.Id,arg.Name,FormulaOps.Unit(arg.Unit),()=>n.Overrides.GetValueOrDefault(arg.Id,arg.Value)));
      }
    }
    Settings(n,rows);
    return rows;
  }
}
sealed partial class BlueprintPane {
  void ToggleParameter(BlueprintNode n,string id,bool output){
    var old=output?n.ParameterOutputs:n.ConfigurationInputs;
    if(old?.Contains(id)==true&&s.Doc.Links.Any(l=>output?l.From.Node==n.Id&&l.From.Port==ParameterFields.Tap(id):l.To.Node==n.Id&&l.To.Port==id)){
      Tell("此端口仍在使用。可以先断开它的连线。",Gold);return;
    }
    s.Edit(()=>ParameterFields.Visibility(s.Doc,n,id,output,old?.Contains(id)!=true));
  }
  void ParameterOptions(BlueprintNode n){
    if(rules!=null||SocketInterfaces.IsPanel(n))return;
    var options=ParameterFields.Options(n);
    if(options.Count==0)return;
    var list=new StackPanel();
    list.Children.Add(Para("输出复用当前参数表达式，读取时不会执行节点。配置输入只接受编译时能确定的值。",Dim));
    foreach(var p in options){
      var bar=new StackPanel{Orientation=Orientation.Horizontal};
      if(p.Fixed){
        bool exposed=n.ConfigurationInputs?.Contains(p.Id)==true;
        bar.Children.Add(Btn(exposed?"− 输入":"＋ 输入",()=>ToggleParameter(n,p.Id,false),exposed,p.Help));
      }
      bool shows=n.ParameterOutputs?.Contains(p.Id)==true;
      bar.Children.Add(Btn(shows?"− 输出":"＋ 输出",()=>ToggleParameter(n,p.Id,true),shows,p.Help));
      var label=T(p.Label,p.Fixed?Gold:White,12);
      label.TextTrimming=TextTrimming.CharacterEllipsis;
      label.ToolTip=p.Help+"\n默认值 · "+p.Display;
      list.Children.Add(Docked(label,right:bar));
      if(p.Fixed&&n.ConfigurationInputs?.Contains(p.Id)==true){
        string src=ParameterSource(n,p.Id);
        list.Children.Add(Para(src==null?"默认 · "+p.Display:"← "+src+" · 断线恢复 "+p.Display,src==null?Dim:Blue));
        if(p.Choices!=null)list.Children.Add(Para(string.Join("　",p.Choices.Select((x,i)=>i+" "+x)),Dim));
      }
    }
    var expander=new Expander{Header="参数输入与输出",Foreground=B(Blue),FontSize=13,Content=list,
      IsExpanded=openParameters.Contains(n.Id),Margin=M(0,6)};
    expander.Expanded+=(_,_)=>openParameters.Add(n.Id);
    expander.Collapsed+=(_,_)=>openParameters.Remove(n.Id);
    props.Children.Add(expander);
  }
  readonly HashSet<string> openParameters=[];
}
