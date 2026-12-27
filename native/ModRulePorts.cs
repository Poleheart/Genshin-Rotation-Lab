namespace Rotation;

sealed partial class ModCatalog {
  // A compatible port is not an object reference. Choosing a different rule
  // set does not rewrite equipment, nor does removing it break the graph.
  internal record PortUse(ModEntry Owner,string Port,string Unit,string Node,string Step,string Side,string Stat){
    internal bool Matches(J p)=>p["public"].Yes()&&Port==RuleBook.Id(p)&&Unit==p["unit"].Str()&&Step==ModSignature.Stage(p)&&
      Side==ModSignature.SideOf(p)&&(!ModSignature.HasStat(Step)||Stat==p["stat"].Str());
  }
  internal IEnumerable<PortUse> Offers(ModEntry owner){
    static IEnumerable<(string key,string unit,string node,J signature,string stat)> Walk(J data){
      if(data is Obj row){
        if(row["type"].Str() is "ruleEffect" or "constructMod"&&row["offer"] is Obj field)
          yield return (field["port"].Str(),field["unit"].Str(),row["id"].Str(),row["modifier"],"");
        else if(row["type"].Str()=="constructMod"&&row["modifier"] is Obj m&&m["alias"].Str()!=""){
          string stat=row["stat"].Str();
          yield return (m["alias"].Str(),ModSignature.UnitOf(ModSignature.Stage(m),stat),row["id"].Str(),m,stat);
        }
        if(row["provide"] is Obj sink&&sink["port"]!=null)
          yield return (sink["port"].Str(),sink["unit"].Str(),row["node"].Str(),row["signature"],"");
        foreach(var (key,child) in row)
          if(child is Obj or Arr&&key!="sources")foreach(var x in Walk(child))yield return x;
      }else if(data is Arr list)foreach(var part in list)foreach(var x in Walk(part))yield return x;
    }
    if(owner==null||owner.Builtin||owner.Kind is "enemy" or "rules")yield break;
    var roots=owner.Kind=="actor"?owner.Data["sources"].Pairs().Select(x=>x.Value):new[]{owner.Source};
    foreach(var src in roots)foreach(var row in Walk(src))yield return new(owner,row.key,row.unit,row.node,ModSignature.Stage(row.signature),ModSignature.SideOf(row.signature),row.stat);
  }
  internal IEnumerable<PortUse> CompatibleOffers(ModEntry rules){
    var ports=RuleBook.List(rules.Source,"ports").Where(x=>x["public"].Yes()).ToList();
    foreach(var entry in Items.Where(x=>x.Registered||x.State==ModState.Draft).Append(Current))
      foreach(var p in Offers(entry))if(ports.Any(p.Matches))yield return p;
  }
}
partial class MainWin {
  sealed partial class ModManager {
    void Connections(ModEntry item){
      if(item.Builtin)return;
      if(item.Kind=="enemy"){
        foreach(var row in RuleBook.List(item.Source["enemy"],"mounts"))
          detail.Children.Add(Wrap(T(row["enabled"].Yes()?"●":"○",row["enabled"].Yes()?Green:Dim),T(row["name"].Str(),White),T(row["id"].Str(),Dim,11)));
      }
      if(item.Kind=="rules"){
        var ports=RuleBook.List(item.Source,"ports").Where(x=>x["public"].Yes()).ToList();
        detail.Children.Add(T("公开修正端口    "+ports.Count,Blue,14,true));
        var offers=catalog.CompatibleOffers(item).ToLookup(x=>(x.Port,x.Unit));
        foreach(var port in ports){
          string id=RuleBook.Id(port),unit=port["unit"].Str();
          var body=Col(Wrap(T(RuleBook.Title(port),White),T(ModSignature.Steps.GetValueOrDefault(ModSignature.Stage(port))+"  ·  "+id+"  ·  "+unit,Dim,12)));
          foreach(var match in offers[(id,unit)]){
            var target=match.Owner;
            var link=Wrap(T(target.Type+"  "+target.Name+"  "+target.Version,Dim,12),T(match.Node,Dim,11));
            if(target.State!=ModState.Plan)link.Children.Add(Btn("定位提供者",()=>Select(target)));
            body.Children.Add(link);
          }
          detail.Children.Add(Block(body,Back,5));
        }
        detail.Children.Add(Para("按步骤、作用侧、编号与单位列出可能的提供者。是否实际入选由本次命中的规则与条件决定。"));
      }else foreach(var offer in catalog.Offers(item).Distinct()){
        var matches=catalog.Items.Where(x=>x.Kind=="rules"&&x.Registered&&RuleBook.List(x.Source,"ports").Any(offer.Matches));
        var row=Wrap(T("修正端口  "+offer.Port+"  ·  "+offer.Unit,Blue,12));
        foreach(var rules in matches)row.Children.Add(Btn(rules.Name+" "+rules.Version,()=>Select(rules)));
        detail.Children.Add(row);
      }
    }
  }
}
