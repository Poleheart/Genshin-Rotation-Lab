namespace Rotation;
sealed partial class TraceRow {
 internal string ReceiverTitle=>Recipient is int i?Run.Who(i):Target is int k?"目标 "+k:Who;
 internal string BindingTitle=>BindingId<=0?"旧版未记录":ModifierNodes.Owners.GetValueOrDefault(Holder,Holder)+
     " · 绑定 #"+BindingId+(Generation==0?"":" · 代际 "+Generation);
 internal string SampleTitle=>(Sample=="closure"?"状态闭包":ModSignature.Samples.GetValueOrDefault(Sample,"未记录"))+
      (SampleFrame==null?"":" F"+SampleFrame);
 internal string PortTitle {
   get{
     if(Port=="")return Label(Key);
     if(Port.StartsWith("field."))return "领域 · "+ObjectNodes.Effects.GetValueOrDefault(Port[6..],Port[6..]);
     foreach(var step in ModSignature.Steps)
       if(Port==step.Key)return step.Value;
       else if(Port.StartsWith(step.Key+"."))return step.Value+" · "+BlueprintPane.StatName(Port[(step.Key.Length+1)..]);
     return Run.RuleTitle("","",Port,Port);
   }
 }
}

partial class MainWin {
 // Bound to the current immutable run. Equal names or a matching frame in
 // a different recording are deliberately insufficient to jump to a node.
 internal TraceRow BoundContribution(J hit,J c){
   if(recording==null||hit==null||c?["bindingId"]==null||!ReferenceEquals(actual,recording.Plan)||
       !ReferenceEquals(result?["ruleHits"],hit.Parent)||!ReferenceEquals(hit["contributions"],c.Parent))return null;
   return recording.Bindings[c["bindingId"].I()].FirstOrDefault(row=>
     row.Kind=="offer"&&row.Hit==hit["hit"].I()&&row.Target==hit["target"].I()&&
     row.Mount==c["mount"].Str()&&row.Slot==c["slot"].Str()&&row.Port==c["port"].Str());
 }
 internal void RevealContribution(TraceRow row){
   if(row?.Run==null||recording!=row.Run)return;
   GoTrace(row);OpenDebug(p=>{p.Scope(13);p.Show(row.Source?.Document==null?0:1);});
 }

 sealed partial class DebugPane {
   void BindingView(TraceRow row){
     if(row.BindingId<=0){
       if(row.Mount!="native"&&!row.BuiltIn)Fact("绑定","旧版未记录",Dim);
       return;
     }
     Fact("生效来源",row.BindingTitle,Blue);
     Fact("修正定义",row.Definition+(row.Scope!=""?"  ·  "+row.Scope:""));
     Fact("结算端口",row.PortTitle+"   ·   "+FormulaNames.Unit(row.Unit)+"   ·   优先级 "+row.Priority);
     Fact("取值时点",row.SampleTitle,Green);
     if(row.Owner is int src)Fact("提供者",Run.Who(src));
     Fact("接收者",row.ReceiverTitle);
     if(row.Hit>0)Fact("命中","第 "+row.Hit+" 击"+(row.Target==null?"":" · 目标 "+row.Target));
     if(row.SourceFrame is int start){
       var at=Run.Hits[row.Hit].FirstOrDefault(x=>x.Kind=="hit");
       var end=Run.Hits[row.Hit].FirstOrDefault(x=>x.Kind=="dealt");
       Fact("时序",$"发射 F{start} · 命中 "+(at==null?"未采集":"F"+at.Frame)+" · 入账 "+(end==null?"未采集":"F"+end.Frame));
     }
     if(row.BlockedBy is {} prior){
       var used=Run.Hits[prior.Hit].FirstOrDefault(x=>x.Kind=="reserve"&&x.Target==prior.Target&&x.Quota==row.Quota);
       if(used!=null)Add(Ref(used,"最后一次 · "+prior.Label));
       else Fact("最后一次",prior.Label,Gold);
     }
     var bind=Run.Bindings[row.BindingId].FirstOrDefault(x=>x.Kind=="modifier"&&x.State=="bind"||x.Kind=="object"&&x.State=="grant");
     var links=Wrap(Btn("查看同一绑定",()=>{located=Run.Bindings[row.BindingId].ToList();Scope(12);},true));
     if(bind!=null&&bind!=row)links.Children.Add(Ref(bind,"绑定时 F"+bind.Frame));
     if(row.Source?.Document!=null)links.Children.Add(Btn("定位供值节点",()=>Show(1)));
     Add(links);
   }
   void HealView(TraceRow row){
     var h=row.Healing;
     string Amt(double v)=>TraceRow.Num(v,"#,##0.###");
     string Pct(double v)=>TraceRow.Num(v*100,"0.###")+"%";
     Fact("治疗来源",row.Who+" → "+row.ReceiverTitle,Blue);
     Fact("基础治疗量",Amt(h.Base));
     Fact("治疗加成",Pct(h.Given));
     Fact("受治疗加成",Pct(h.Received));
     Fact("原始治疗",Amt(h.Base)+" × (1 + "+Pct(h.Given)+" + "+Pct(h.Received)+") = "+Amt(h.Raw));
     if(h.BeforeDebt!=0||h.AfterDebt!=0)Fact("生命之契",Amt(h.BeforeDebt)+" → "+Amt(h.AfterDebt));
     Fact("限制处理后",Amt(h.Accepted));
     Fact("生命值恢复",Amt(h.Actual),Green);
     Fact("溢出治疗",Amt(h.Overflow),Gold);
     foreach(var input in Run.Events[row.Event].Where(x=>x.Kind=="modifier"&&x.State=="sample"))Add(Ref(input));
   }
 }
}
