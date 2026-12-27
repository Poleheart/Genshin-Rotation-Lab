namespace Rotation;

// Authoring helpers only. Every parameter, branch, query and binding is saved
// as an ordinary editable node. No catalog ID or template opcode reaches Go.
sealed partial class AtomicEffects {
  readonly SkillCanvas g;
  readonly BlueprintNode bind,entry;
  BlueprintNode recipient,target,rank;
  internal AtomicEffects(SkillCanvas existing)=>g=existing;
  internal AtomicEffects(string name,bool mount){
    g=new(name);
    g.Doc.Kind="modifier";g.Doc.Ability=null;
    if(!mount)return;
    entry=g.N("event","装备生效",n=>n.Event="equip");
    bind=g.N("bindMod","随本次挂载生效",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    g.Wire(entry,bind);
  }
  internal void AfterTeamReady(){
    entry.Type="listen";entry.Signal=SharedNodes.Native["core.begin"].Copy();
    entry.Name="全队就绪 · 战斗开始";
  }
  internal BlueprintNode Listen(string key){
    var schema=SharedNodes.Native["core."+key];
    return g.N("listen",schema.Name,n=>n.Signal=schema.Copy());
  }
  internal void RestoreEnergy(BlueprintNode entry,double points){
    var amount=Number(points,"恢复能量");
    var cmd=g.Cmd("skillEnergy","持有者回能","恢复元素能量",value:amount,configure:n=>n.Who="self");
    g.Wire(entry,cmd);
  }
  internal void Enable(string feature,string title)=>g.Wire(bind,g.Cmd("skillEnable",title,feature));
  internal void ConvertedAttribute()=>bind.Shared=true;
  // Work backwards from consumers so leaf inputs sit next to their sockets.
  // Only fresh recipe graphs pass through this layout, never a saved edit.
  internal BlueprintDoc Graph(){
    var doc=g.Layout();
    var uses=doc.Links.ToLookup(l=>l.From.Node);
    var nodes=doc.Nodes.ToDictionary(n=>n.Id);
    var depth=new Dictionary<string,int>();
    int Column(string id){
      if(depth.TryGetValue(id,out var col))return col;
      depth[id]=0; // A slot may be referenced from an earlier command.
      return depth[id]=uses[id].Select(l=>Column(l.To.Node)+1).DefaultIfEmpty(0).Max();
    }
    double Desired(BlueprintNode node){
      var targets=uses[node.Id].Select(l=>{
        var sink=nodes[l.To.Node];
        int row=Array.FindIndex(Blueprint.Ports(sink).In,p=>p.Id==l.To.Port);
        int output=Array.FindIndex(Blueprint.Ports(node).Out,p=>p.Id==l.From.Port);
        return sink.Y+(row-output)*Blueprint.RowH;
      }).ToArray();
      return targets.Length==0?0:targets.Average();
    }
    double right=0;
    foreach(var col in doc.Nodes.GroupBy(n=>Column(n.Id)).OrderBy(c=>c.Key)){
      foreach(var n in col)if(FormulaOps.All.ContainsKey(n.Type)||n.Type is "input" or "constant" or "refine" or "eventTag")n.Width=188;
      right-=col.Max(Blueprint.NodeWidth);
      var list=col.Select(n=>(node:n,top:Desired(n))).OrderBy(x=>x.top).ToList();
      var y=double.NegativeInfinity;
      foreach(var (n,top) in list){
        n.X=right;n.Y=Math.Max(top,y);
        y=n.Y+Blueprint.NodeHeight(n)+32;
      }
      double shift=list.Average(x=>x.node.Y-x.top);
      foreach(var (n,_) in list)n.Y-=shift;
      right-=58;
    }
    double left=doc.Nodes.Min(n=>n.X),up=doc.Nodes.Min(n=>n.Y);
    foreach(var n in doc.Nodes){n.X=30+n.X-left;n.Y=32+n.Y-up;}
    return doc;
  }
  internal BlueprintNode Number(double x,string title)=>g.N("input",title,n=>{n.Value=x;n.Exposed=true;});
  internal BlueprintNode Percent(double x,string title)=>g.N("input",title,n=>{n.Value=x;n.Unit="percent";n.Exposed=true;});
  internal BlueprintNode Op(string op,BlueprintNode a,BlueprintNode b,string name)=>g.Op(op,a,b,name);
  internal BlueprintNode AsPercent(BlueprintNode x)=>g.Op("asPercent",x,null,"按比例转为百分比");
  BlueprintNode Rank()=>rank??=g.Op("subtract",g.N("refine","当前精炼等阶"),g.Const(1,"初始等阶"),"提升等阶");
  internal BlueprintNode Refined(double first,double per,string label){
    if(per==0)return Percent(first,label);
    var start=Percent(first,"精炼 1 · "+label);
    var gain=Op("multiply",Rank(),Percent(per,"每阶 · "+label),"精炼增量");
    return AsPercent(Op("add",start,gain,label+"合计"));
  }
  BlueprintNode Property(bool enemy,string key,string label,string stat=""){
    var who=enemy?(target??=g.N("eventData","本击实际目标",n=>n.Text="target")):
      (recipient??=g.N("eventData","蓝图持有者",n=>n.Text="recipient"));
    var read=g.N("property",label,n=>{n.Text=key;n.Stat=stat;});
    g.Wire(who,read,"object","value");return read;
  }
  internal BlueprintNode Actor(string key,string stat="")=>Property(false,key,SharedNodes.Properties[key],stat);
  internal BlueprintNode Event(string field)=>g.N("eventData",SharedNodes.Context[field],n=>n.Text=field);
  internal BlueprintNode Team(string aggregate,string field,string name){
    var members=g.N("objects","全队",n=>n.Text="team");
    var summary=g.N("summarize",name,n=>{n.Text=aggregate;n.Key=field;});
    g.Wire(members,summary,"objects","objects");return summary;
  }
  internal BlueprintNode AsAmount(BlueprintNode x)=>g.Op("asAmount",x,null,"数值转基础量");
  internal BlueprintNode Flat(double first,double per,string label){
    var start=Number(first,"精炼 1 · "+label);
    return Op("add",start,Op("multiply",Rank(),Number(per,"每阶 · "+label),"精炼增量"),label+"合计");
  }
  internal BlueprintNode Enemy(string key)=>Property(true,key,"目标 · "+SharedNodes.Properties[key]);
  BlueprintNode Any(IEnumerable<BlueprintNode> tests)=>tests.Aggregate((a,b)=>Op("or",a,b,"任一条件成立"));
  internal BlueprintNode Aura(params string[] elements)=>Any(elements.Select(el=>Property(true,"aura",ActorOps.AuraName(el)+"附着",el)));
  internal BlueprintNode Tag(params string[] tags)=>Any(tags.Select(t=>g.N("eventTag",t=="hold"?"长按元素战技":ModSignature.TagLabels[t],n=>n.HitTag=t)));
  internal BlueprintNode Class(params string[] types)=>WeaponIn(Actor("weapon"),types);
  internal BlueprintNode WeaponIn(BlueprintNode weapon,params string[] types){
    var branch=g.N("menuSelect","适用武器",n=>{
      MenuCatalog.Configure(n,MenuCatalog.Weapon);n.Name="适用武器";
      foreach(string k in GearDefinition.Types)n.Overrides[k]=types.Contains(k)?1:0;
    });
    g.Wire(weapon,branch,"menu","menu");
    return Op("eq",branch,g.Const(1,"允许"),"武器类型符合");
  }
  internal BlueprintNode All(BlueprintNode a,BlueprintNode b)=>Op("and",a,b,"两个条件均成立");
  internal BlueprintNode When(BlueprintNode condition,BlueprintNode yes,BlueprintNode no,string name)=>g.Choose(condition,yes,no,name);
  BlueprintNode Definition(string step,string stat,BlueprintNode value,BlueprintNode gate,bool live){
    var title=ModSignature.HasStat(step)?BlueprintPane.StatName(stat):ModSignature.Steps[step];
    var effect=g.N("constructMod",title,n=>{
      ModSignature.Select(n,step,stat);
      if(live)n.Modifier.Sample="live";
    });
    g.Data(value,effect);
    if(gate!=null)g.Data(gate,effect,"gate");
    return effect;
  }
  internal void Define(string step,string stat,BlueprintNode value,BlueprintNode gate=null,bool live=false){
    var effect=Definition(step,stat,value,gate,live);
    g.Wire(effect,bind,ModifierNodes.AddSlot(bind,effect.Name),"effect");
  }
  internal void Panel(string stat,double amount){
    string name=BlueprintPane.StatName(stat);
    var v=ModSignature.StatUnit(stat)=="amount"?AsAmount(Number(amount,name)):Percent(amount,name);
    Define(ModSignature.Panel,stat,v);
  }
  internal void Attack(string stat,double first,double increment,BlueprintNode test,string label=null)=>
    Define(ModSignature.Attack,stat,Refined(first,increment,label??BlueprintPane.StatName(stat)),test);
}
