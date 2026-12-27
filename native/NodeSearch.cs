namespace Rotation;

sealed partial class BlueprintPane {
  internal static IEnumerable<(string type,string label)> FindNodes(string kind,string filter,bool fragment){
    if(kind=="enemy"){
      foreach(var t in EnemyGraph.Parts.Keys.Concat(EnemyGraph.MathTypes).Concat(["menuValue","menuSelect"])){
        string category=EnemyGraph.Parts.ContainsKey(t)?EnemyGraph.Category(t):FormulaOps.All.GetValueOrDefault(t)?.Category??t switch{
          "formulaGroup"=>"复用","constant" or "input"=>"接口",_=>"数学"};
        var text=category+"　"+Blueprint.Title(t)+"    "+t;
        if(text.Contains(filter.Trim(),StringComparison.OrdinalIgnoreCase))yield return(t,text);
      }
      yield break;
    }
    foreach(var type in Blueprint.Types){
      if(type=="buff"||StrikeNodes.Hidden(type)||ClockNodes.Boundary(type)&&!fragment)continue;
      if(fragment&&kind=="formula"&&type!="formulaGroup"&&!FormulaOps.IsPure(type))continue;
      if(type=="capture"&&kind!="closure"||BuffClosure.Boundary(type)||kind=="closure"&&!BuffClosure.Pure(type))continue;
      string category=BuffClosure.Titles.ContainsKey(type)?"Buff":SharedNodes.Category(type)??FormulaOps.All.GetValueOrDefault(type)?.Category??type switch{
        "menuValue" or "menuSelect"=>"菜单","input" or "constant" or "output"=>"接口","formulaGroup"=>"复用","add" or "multiply"=>"数学",
        "frame" or "pending" or "cancelTask" or "equipBranch" or "pieces" or "statMod" or "mount" or "unmount" or "mounted" or "event" or "condition" or "addStack" or "resetStacks" or "buff" or "timer" or "stackGroup" or "stackCount" or "refine"=>"装备",
        _=>"技能"};
      if(fragment&&kind=="skill"&&BehaviorGraph.RootOnly(type))continue;
      if(!BehaviorGraph.Supports(kind)&&kind!="closure"&&category=="技能")continue;
      var hint=BehaviorGraph.Requirement(type);
      var label=category+"　"+Blueprint.Title(type)+(hint!=""?"  〔"+hint+"〕":"")+"    "+type+(type=="skillLaunch"?"  提交命中 skillSubmit":"");
      if(LegacyNodes.ForType(type)!=null)label+="  旧版 兼容";
      if(label.Contains(filter.Trim(),StringComparison.OrdinalIgnoreCase))yield return(type,label);
    }
  }
  void FormulaProperties(BlueprintNode n){
    props.Children.Add(Btn("编辑公式组   Tab",()=>OpenFormula(n),true));
    props.Children.Add(Para("公式快照 · "+n.Formula?.Name));
    GroupValues(FormulaOps.Parameters(n),n.Overrides,n.Id);
  }
  void GroupValues(IEnumerable<BlueprintNode> args,Dictionary<string,double> values,string nodeId=null){
    foreach(var p in args){
      bool wired=nodeId!=null&&s.Doc.Links.Any(l=>l.To.Node==nodeId&&l.To.Port=="arg."+p.Id);
      if(MenuCatalog.Find(p.MenuId) is {} spec){
        props.Children.Add(T(p.Name+" · "+spec.Name+(wired?" · 连线优先":""),wired?Gold:ColorOf(PortType.Menu),12));
        var menu=MenuPicker(p,spec,values.GetValueOrDefault(p.Id,p.Value),i=>values[p.Id]=i,false,116);
        menu.IsEnabled=!wired;
        props.Children.Add(Row(menu,Btn("恢复默认",()=>s.Edit(()=>values.Remove(p.Id)))));
        continue;
      }
      props.Children.Add(T(p.Name+" · "+Blueprint.PortLabel(FormulaOps.Unit(p.Unit))+(wired?" · 连线优先":""),wired?Gold:White,12));
      var field=new NumericField(Blueprint.Fmt(values.GetValueOrDefault(p.Id,p.Value)),
        p.Unit=="boolean"?0:-1e9,p.Unit=="boolean"?1:1e9,p.Unit is "integer" or "boolean",v=>{
          if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var val))
            s.Edit(()=>values[p.Id]=val,false);
        },104);
      field.IsEnabled=!wired;
      props.Children.Add(Row(field,Btn("恢复默认",()=>s.Edit(()=>values.Remove(p.Id)))));
    }
  }
}
