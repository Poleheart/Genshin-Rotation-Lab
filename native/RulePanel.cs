namespace Rotation;

sealed partial class BlueprintPane {
  internal void RulePanel(StackPanel dest,string id){
    if(!visibleNodes.TryGetValue(id,out var panel))return;
    dest.Children.Add(T(panel.Name,Blue,14,true));
    dest.Children.Add(Para(id==SocketInterfaces.Inputs?
      "从输入端反拖到空心 ＋。调用节点上可以连接不同的值，未连接时使用默认值。":
      "接入主结果的值参与原有结算。空心 ＋ 可创建额外输出，供外层调用节点取用。",Dim));
    ArgumentRows(panel,dest);
  }
  internal void RuleCall(StackPanel dest,BlueprintNode n){
    dest.Children.Add(Btn("进入节点组   Tab",()=>rules.Enter(n),true));
    foreach(var arg in n.Arguments){
      var port=new PortTag(n.Id,"arg."+arg.Id,true);
      if(connected.ContainsKey(port)){dest.Children.Add(T(arg.Name+"   ·   已连接",Green,12));continue;}
      var number=InlineNumber(n,arg,()=>n.Overrides.GetValueOrDefault(arg.Id,arg.Value),v=>n.Overrides[arg.Id]=v,88,false);
      dest.Children.Add(Docked(T(arg.Name+(arg.Unit=="percent"?" %":""),White,12),right:Row(number,
        Btn("重置",()=>s.Edit(()=>n.Overrides.Remove(arg.Id)),false,"组默认值 "+Blueprint.Fmt(arg.Value)))));
    }
    foreach(var o in n.Rule.Out){
      var value=rules.At(RuleGraph.Wire(new(n.Id,o.Id)));
      dest.Children.Add(T(o.Label+"   ·   "+(value==null?Blueprint.PortLabel(o.Type):FormulaNames.Show(value.D(),SocketInterfaces.Unit(o.Type))),Dim,12));
    }
  }
}
sealed partial class RulesPane {
  IEnumerable<(string,string)> RuleSources(string except){
    foreach(var n in canvas.Draft.Nodes.Where(t=>t.Type!="output"&&t.Id!=except))
      foreach(var port in Blueprint.Ports(n).Out)
        yield return(RuleGraph.Wire(new(n.Id,port.Id)),n.Name+(n.Rule?.Op=="call"?" / "+port.Label:""));
  }
}
