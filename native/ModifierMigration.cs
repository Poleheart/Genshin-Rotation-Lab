namespace Rotation;

// All rewrites happen on a private graph. Stable node, wire, state and slot
// identifiers remain in place, including the ids used by external clients.
static partial class ModifierMigration {
 internal sealed record Mapping(string Graph,string Node,string Definition,string Label,string Step,string Note);
 internal sealed record Plan(BlueprintDoc Source,string Snapshot,BlueprintDoc Copy) {
   internal bool Current(BlueprintDoc doc){
     if(!ReferenceEquals(doc,Source))return false;
     // WPF's deferred Fit changes only the viewport while a dialog is open.
     var old=Blueprint.Parse(Snapshot);
     old.Zoom=doc.Zoom;old.PanX=doc.PanX;old.PanY=doc.PanY;
     return Blueprint.Serialize(old)==Blueprint.Serialize(doc);
   }
   internal readonly List<Mapping> Changes=[];
   internal readonly List<string> Keep=[],Errors=[];
   internal bool Ready=>Changes.Count>0&&Errors.Count==0;
 }
 internal static bool Old(BlueprintNode n)=>OldType(n.Type);
 internal static bool OldType(string type)=>type is "buffEffect" or "ruleEffect" or "skillStat" or "skillAttackMod"
    or "skillHealBonus" or "skillReact" or "skillFieldGrant" or "buff";
 internal static int Count(BlueprintDoc d)=>d.Nodes.Concat(d.Groups.SelectMany(g=>g.Nodes)).Count(Old);
 internal static Plan Preview(BlueprintDoc source){
   string snapshot=Blueprint.Serialize(source);
   var d=Blueprint.CopyGraph(source);
   var plan=new Plan(source,snapshot,d);
   if(Count(d)==0)return plan;
   try{
     void Check(BlueprintDoc graph,string prefix){
       var r=graph.Kind=="skill"?SkillIr.Compile(graph):BlueprintIr.Compile(graph);
       foreach(var issue in r.Issues.Where(i=>i.Level==IssueLevel.Error).Take(8))
         plan.Errors.Add(prefix+" · "+issue.NodeId+" "+issue.PortId+" · "+issue.Message);
     }
     Check(Blueprint.CopyGraph(source),"原图");
     if(plan.Errors.Count!=0)return plan;
     // V1 stack/alias relationships can span multiple old nodes. Keep that
     // family together if a rewrite would drop a bypass or exposed parameter.
     if(BuffMigration.Has(d)&&!d.Nodes.Any(n=>n.Type=="buff"&&Pinned(n))){
       d=BuffMigration.Convert(d,out _,true);
       d.Id=source.Id;d.Name=source.Name;d.Gear=source.Gear?.Clone();
       plan=new Plan(source,snapshot,d);
       foreach(var x in source.Nodes.Where(x=>x.Type=="buff"))
          plan.Changes.Add(new("主图",x.Id,x.Id,x.Name,"创建 Buff","沿用旧版持续帧、层归属和触发方式"));
     }
     ConvertNodes(plan,d.Nodes,d.Links,"主图");
     foreach(var g in d.Groups)ConvertNodes(plan,g.Nodes,g.Links,g.Name+" ("+g.Id+")");
     GroupInterface.Sync(d);
     if(plan.Changes.Count>0)Check(d,"迁移副本");
   }catch(Exception e){plan.Errors.Add(e.Message);}
   return plan;
 }
 static bool Pinned(BlueprintNode n)=>n.Muted||n.ConfigurationInputs?.Count>0||n.ParameterOutputs?.Count>0;
 static void ConvertNodes(Plan plan,List<BlueprintNode> nodes,List<BlueprintLink> wires,string graph){
   var old=nodes.Where(Old).ToArray();
   if(old.Length==0)return;
   var byId=nodes.ToDictionary(n=>n.Id);
   BlueprintLink Into(BlueprintNode n,string port)=>wires.FirstOrDefault(l=>l.To.Node==n.Id&&l.To.Port==port);
   void Link(BlueprintNode from,string output,BlueprintNode to,string input)=>wires.Add(new(){Id=Blueprint.NewLinkId(),From=new(from.Id,output),To=new(to.Id,input)});
   foreach(var n in old){
     string before=n.Type;
     void Keep(string why)=>plan.Keep.Add(graph+" · "+n.Name+" ["+n.Id+"]  "+why);
     if(n.Type=="buff"){Keep("旧效果包含禁用、配置接线或组内依赖，整组沿用旧版叠层关系。");continue;}
     if(n.ConfigurationInputs?.Count>0||n.ParameterOutputs?.Count>0){
       Keep("已公开配置或有参数输出，保留原接线。");continue;
     }
     if(n.Muted){Keep("节点已禁用，保留原旁路。");continue;}
     var input=Into(n,"value");
     BlueprintNode Add(string type,string purpose,string name,double x,double y){
       var id=PartId(n.Id,purpose);
       while(byId.ContainsKey(id))id=Blueprint.NewNodeId();
       var card=new BlueprintNode{Id=id,Type=type,Name=name,X=x,Y=y};
       byId[id]=card;nodes.Add(card);return card;
     }
     void Place(BlueprintNode card){
       // Only displace the inserted card. A distant row from an existing
       // graph must not move just because another branch has been converted.
       double width=Blueprint.NodeWidth(card)+22,height=Blueprint.NodeHeight(card)+20;
       foreach(var q in nodes.Where(q=>q!=card).OrderBy(q=>q.Y)){
         if(q.X>=card.X+width||card.X>=q.X+Blueprint.NodeWidth(q)+22||card.Y+height<=q.Y)continue;
         card.Y=Math.Max(card.Y,q.Y+Blueprint.NodeHeight(q)+20);
       }
     }
     void Value(BlueprintNode target,PortType expected,bool literal){
       var wire=input;
       if(wire==null&&literal){
         var v=Add("constant","value","原始数值",target.X-655,target.Y+25);
         v.Value=n.Value;v.Unit="number";Place(v);
         Link(v,"value",target,"value");wire=wires[^1];
       }
       if(wire==null)return;
       wire.To=new(target.Id,"value");
       var upstream=byId[wire.From.Node];
       var output=Blueprint.Ports(upstream).Out.FirstOrDefault(p=>p.Id==wire.From.Port);
       if(output==null||FormulaOps.Compatible(output.Type,expected))return;
       string convert=expected switch{PortType.Percent=>"asPercent",PortType.RuleAmount=>"asAmount",PortType.RuleFactor=>"asFactor",_=>null};
       if(convert==null||!FormulaOps.Compatible(output.Type,PortType.Number))return;
       var op=Add(convert,"unit",expected switch{PortType.Percent=>"数值转百分比",PortType.RuleAmount=>"数值转基础量",_=>"数值转倍率"},target.X-328,target.Y+20);
       wire.To=new(op.Id,"a");Link(op,"value",target,"value");Place(op);
     }
     bool closure=before is "buffEffect" or "ruleEffect";
     if(before=="skillFieldGrant"){
       bool panel=n.Text=="stat";
       var field=Add(panel?"constructMod":"fieldModifier","definition",ObjectNodes.Effects.GetValueOrDefault(n.Text,n.Name),n.X-334,n.Y+24);
       if(panel)ModSignature.Select(field,ModSignature.Panel,n.Stat);
       else{field.Text=n.Text;field.Element=n.Element;}
       n.Type="bindFieldModifier";Place(field);
       Value(field,panel?FormulaOps.Unit(ModSignature.Unit(field)):PortType.Percent,true);
       Link(field,"effect",n,"effect");
       plan.Changes.Add(new(graph,n.Id,field.Id,n.Name,"绑定领域修正",n.Key+" · "+ObjectNodes.Policies.GetValueOrDefault(n.Status,n.Status)+" · 保留滞留、驱散与补发"));
       continue;
     }
     string stage=before switch{
       "skillAttackMod"=>ModSignature.Attack,"skillReact"=>ModSignature.Reaction,
       "skillHealBonus"=>ModSignature.Received,"skillStat"=>n.Stat=="heal"?ModSignature.Given:ModSignature.Panel,
       "ruleEffect"=>ModSignature.Direct,"buffEffect"=>n.BuffKind switch{
          "stat"=>n.Stat=="heal"?ModSignature.Given:ModSignature.Panel,
          "attack"=>ModSignature.Attack,"react"=>ModSignature.Reaction,_=>null},_=>null
     };
     if(stage==null){Keep("无等价端口，沿用原实现。");continue;}
     if(before=="buffEffect"&&stage is ModSignature.Attack or ModSignature.Reaction&&string.IsNullOrWhiteSpace(n.Tags)){
       Keep("旧效果没有攻击标签。保留其原有筛选范围。");continue;
     }
     string title=ModSignature.Steps[stage];
     var def=closure?n:Add("constructMod","definition",title, n.X-334,n.Y+38);
     if(closure){
       n.Type="constructMod";
       var uses=wires.Where(x=>x.From.Node==n.Id&&x.From.Port=="effect").Select(x=>x.To).ToArray();
       bool live=uses.Length>0&&uses.All(use=>byId[use.Node].Type=="createBuff"&&
         byId[use.Node].Formula?.Links.Any(w=>w.To.Node=="result"&&w.To.Port==use.Port&&
          w.From.Node=="context"&&w.From.Port=="live."+use.Port)==true);
       n.Modifier=new(){Step=stage,Side=ModSignature.Participant(stage),Sample=live?"live":"capture"};
       if(stage==ModSignature.Direct)n.BuffKind="port";
       else if(stage==ModSignature.Given)n.Stat="heal";
     }else{
       ModSignature.Select(def,stage,n.Stat);
       def.Modifier.Sample="live";
       bool tagged=stage is ModSignature.Reaction or ModSignature.Attack;
       if(tagged&&n.HitTag!="any")def.Tags=n.HitTag;
       n.Type="bindMod";n.Text=n.Duration>0||Into(n,"duration")!=null||Into(n,"hitlag")!=null?"timer":"mount";
       n.Allowed=["first"];n.SlotLabels=new(){["first"]=title};
       n.ProviderScope=true;
       if(!tagged||Into(n,"tag")==null)n.HitTag="";
       else if(string.IsNullOrEmpty(n.HitTag))n.HitTag="any";
       Link(def,"effect",n,"first");Place(def);
     }
     Value(def,FormulaOps.Unit(ModSignature.Unit(def)),!closure);
     var note=closure?(def.Modifier.Sample=="live"?"闭包直接使用实时输入，沿用公开槽。":"沿用原有捕获方式、闭包与公开槽。")
       :"施加者实时取值，"+(n.Text=="timer"?"沿用独立计时。":"随挂载撤销。");
     if(def.Offer is {} offer)note+="  "+(offer.Port=="extra"?"基础伤害附加值":offer.Port)+" · "+FormulaNames.Unit(offer.Unit)+(offer.Limit>0?" · "+RuleOffer.Conditions.GetValueOrDefault(offer.Policy,offer.Policy)+"扣次，共 "+offer.Limit+" 次（"+offer.Quota+"）":"")+
       (string.IsNullOrEmpty(offer.Native)?"":" · "+RuleOffer.Builtins.GetValueOrDefault(offer.Native,offer.Native));
     plan.Changes.Add(new(graph,n.Id,def.Id,n.Name,title,note));
   }
 }
 static string PartId(string node,string part){
   byte[] id=System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(node+"\n"+part));
   return "n_"+Convert.ToHexString(id,0,7).ToLowerInvariant();
 }
}

static partial class ModifierMigration {
  internal sealed record ActorPlan(J Source,J Snapshot,J Copy,List<(string Slot,Plan Change)> Graphs){
    internal bool Ready=>Graphs.Any(x=>x.Change.Ready)&&Graphs.All(x=>x.Change.Errors.Count==0);
    internal int Count=>Graphs.Sum(x=>x.Change.Changes.Count);
    internal (string Slot,Plan Change)[] Display=>Graphs.Select(x=>(ActorLayout.Label(Snapshot,x.Slot),x.Change)).ToArray();
    internal const string Hint="仅修改本次编辑的动作、天赋和命之座源图。子节点组快照保持原版。可通过「撤销结构」整批撤销，或「另存为副本」保留原注册。";
    internal void Apply(J pkg,ActorHistory history){
      if(!Ready||!ReferenceEquals(Source,pkg)||!J.DeepEquals(pkg,Snapshot))
        throw new InvalidOperationException("角色已更改或仍有错误。请重新预览当前角色。");
      history.Apply(()=>{
        foreach(var (slot,change) in Graphs.Where(x=>x.Change.Ready))
          pkg["sources"][slot]=Copy["sources"][slot].Copy();
      });
    }
  }
  internal static async Task<ActorPlan> PreviewActor(J source){
    var plan=new ActorPlan(source,source.Copy(),source.Copy(),[]);
    foreach(var (slot,raw) in plan.Snapshot["sources"].AsObject()){
      var doc=Blueprint.Parse(raw.ToJsonString());
      if(Count(doc)==0)continue;
      var change=Preview(doc);plan.Graphs.Add((slot,change));
      if(change.Ready)ActorLibrary.Bind(plan.Copy,slot,change.Copy);
    }
    if(plan.Ready){
      try{
        await ActorLibrary.Compile(plan.Snapshot.Copy());
        await ActorLibrary.Compile(plan.Copy);
      }catch(Exception e){plan.Graphs[0].Change.Errors.Add("角色包校验失败 · "+e.Message);}
    }
    return plan;
  }
}
