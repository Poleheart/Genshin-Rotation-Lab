using static Rotation.RuleBook;
using static Rotation.FormulaNames;
namespace Rotation;
sealed partial class RulesPane {
 sealed class HitRow(J row){
  public J Data=>row;
  public int Frame=>row["frame"].I();
  public int Target=>row["target"].I();
  public string Who=>row["character"].Str();
  public string Skill=>row["label"].Str();
  public string Native=>F(row["native"]["final"].D(),2);
  public string Preview=>row["preview"] is J p?F(p["value"].D(),2):"—";
  public string Difference=>row["error"]!=null?"未求值":row["preview"]==null?"原生 · "+Paths.GetValueOrDefault(row["kind"].Str(),"其他"):
    row["preview"]["first"] is J d?Probes.GetValueOrDefault(d["field"].Str(),d["field"].Str()):"一致";
  public string After=>F(row["after"].D(),2);
  public string HP=>row["hasHP"].Yes()?F(row["hpDelta"].D(),2):"—";
 }
 void FromReport(){
    if(parked){reportPending=true;return;}
    var data=w.RuleReport;
    if(data?["ruleHits"]!=null)SetTrace(data,false);
    else if(!standalone)SetTrace(null,false);
    RefreshMenu();
 }
 internal void SetTrace(J data,bool isTrial){
   PlannedPaths=null;Trace=data;standalone=isTrial;SelectedHit=null;Prediction=null;
   var rows=List(data,"ruleHits").Select(h=>new HitRow(h)).ToList();
   int compared=rows.Count(x=>x.Data["preview"]!=null),different=rows.Count(x=>x.Data["preview"]?["first"]!=null);
   var errors=rows.Count(x=>x.Data["error"]!=null);
   hits.ItemsSource=rows;
   var applied=rows.Count(r=>r.Data["applied"].Yes());
   var run=data?["ruleRun"];
   title.Text=rows.Count==0?(run!=null&&!run["trace"].Yes()?"未开追踪　·　"+Counts(run):"点击「对照副本」采集本次命中"):(standalone?"独立副本":applied==0?"只读对照":"局部启用")+"  ·  直伤 "+compared+" / "+rows.Count+"    差异 "+different+(errors>0?"    未求值 "+errors:"");
   title.ToolTip=Counts(run)+"\n"+ "此处显示已运行样本。编辑后，画布使用冻结输入预览，不改变原命中表和排轴。";
   if(List(run,"diagnostics").Count>0)title.Text+="    诊断 "+List(run,"diagnostics").Count;
   if(rows.Count>0){
      hits.SelectedItem=rows.FirstOrDefault(x=>x.Data["error"]!=null||x.Data["preview"]?["first"]!=null)
        ??rows.FirstOrDefault(x=>x.Data["preview"]!=null)??rows[0];
      hits.ScrollIntoView(hits.SelectedItem);
   }else{Inspector();QueuePreview();}
 }
 internal void ShowHit(J row){
   SelectedHit=row;Prediction=null;canvas.Values=null;canvas.Difference="";
   if(!standalone&&!w.HasRecording)w.JumpRule(row["frame"].I());
   Inspector();QueuePreview();
 }
 internal async Task Preview(){
   if(parked){previewPending=true;return;}
   if(doc==null||!IsLoaded)return;
   if(book.Embedded){await ElementPreview();return;}
   delay.Stop();
   int job=++previewJob;var row=SelectedHit;
   try{
     var pkg=await book.Compile();
     if(job!=previewJob)return;
     ReviewPorts(pkg);
     var code=List(pkg,"code");
     canvas.Units=code.ToDictionary(v=>v["node"].Str(),v=>v["unit"].Str());
     canvas.ErrorNode="";canvas.Difference="";
     var hash=pkg["hash"].Str()[..10];
     if(row==null){
       Say($"通过 · {code.Count} 条只读指令    {hash}    当前方案  {MainWin.TitleOf(w.BoundRules)}");
     }else if(row["kind"].Str()!="direct.damage"){
       Say(Paths.GetValueOrDefault(row["kind"].Str(),"其他攻击")+"沿用原生结算，未接管该请求。",Gold);
     }else{
       var forecast=await Tool("preview",doc,row);
       if(job!=previewJob)return;
       Prediction=forecast;canvas.Values=forecast["values"];canvas.Difference=forecast["first"]?["node"].Str()??"";
       var delta=forecast["value"].D()-row["native"]["final"].D();
       var first=forecast["first"]?["field"].Str()??"";
       string msg=$"F{row["frame"]}  目标 {row["target"]}   ·   原生 {Text(row["native"]["final"].D())}    草稿 {Text(forecast["value"].D())}";
       Say(msg+(first==""?"    一致":"    差 "+Text(delta)+"    首个差异  "+Probes.GetValueOrDefault(first,first)),first==""?Green:Gold);
       if(row["error"] is J problem)Say(problem.Str(),Gold);
     }
   }catch(Exception e){
      if(job==previewJob){Prediction=null;canvas.Values=null;Report(e);}
   }finally{
     if(job==previewJob){canvas.RefreshValues();if(tab!=0||!inspect.IsKeyboardFocusWithin)Inspector();}
   }
 }
 void LocateDifference(){
   var first=Prediction?["first"];
   if(first!=null){Go(first["node"].Str());return;}
   var diff=hits.Items.Cast<HitRow>().FirstOrDefault(x=>x.Data["preview"]?["first"]!=null);
   if(diff==null){Say("当前样本没有差异。");return;}
   hits.SelectedItem=diff;hits.ScrollIntoView(diff);
   Go(diff.Data["preview"]["first"]["node"].Str());
 }
 internal Task Trial()=>Guard(async()=>{
   Say("正在复算当前方案的独立副本…",Blue);
   var pkg=await book.Compile();
   var data=await w.RunTrial(RuleBook.Binding(pkg));
   SetTrace(data,true);showHits=true;Reflow();await Preview();
 });
 internal Task Bind(string mode)=>Guard(async()=>{
   Say("核对依赖并试算方案…",Blue);
   var frozen=mode=="native"?null:RuleBook.Binding(await book.Compile(),mode);
   standalone=false;
   await w.BindRules(frozen);
   if(mode!="native")showHits=true;
   Reflow();await Preview();
 });
 internal Task Publish()=>Guard(async()=>{
   var pkg=await book.Publish();w.RefreshMods();
   await Preview();
   Say("已发布 "+Title(pkg["source"])+"  v"+doc["revision"].I()+"    排轴保留当前绑定。");
 });
 void TraceInspector(){
   if(tab==4){Coverage();return;}
   void Line(string label,string value,string color=White){
     var t=T(value,color,12,true);t.ToolTip=value;
     inspect.Children.Add(Docked(t,left:T(label,Dim,12)));
   }
   if(SelectedHit is not J row){
     inspect.Children.Add(Para("先用「对照副本」运行当前排轴，然后在下方点选一次命中。冻结重算不会再次施加伤害或扣次数。"));return;
   }
   var p=Prediction;
   if(!standalone&&w.HasRecording)inspect.Children.Add(Btn("在逐帧调试中定位本击",()=>w.DebugHit(row),true));
   inspect.Children.Add(T("F"+row["frame"].I()+"   ·   "+row["character"].Str()+" → 目标 "+row["target"].I(),Blue,13,true));
   inspect.Children.Add(Para(row["label"].Str()+"   /   "+Paths.GetValueOrDefault(row["kind"].Str(),"其他")));
   if(tab==1){
     Line("原生公式",Text(row["native"]["final"].D()));
     if(p!=null)Line("草稿公式",Text(p["value"].D()),Green);
     Line(row["applied"].Yes()?"采用蓝图":"采用原生",Text(row["formula"].D()),Blue);
     Line("怪物机制后",Text(row["after"].D()));
     Line("伤害记录",Text(row["dealt"].D()));
     Line("实际扣血",row["hasHP"].Yes()?Text(row["hpDelta"].D()):"计时木桩无生命池");
     if(row["error"] is J problem)inspect.Children.Add(Para(problem.Str(),Gold));
     if(row["kind"].Str()!="direct.damage"){
        inspect.Children.Add(Para(row["kind"].Str() switch {
          "untagged"=>"未标注攻击类型，部分附着请求也会产生零伤害记录。由原生处理。",
          "unsupported"=>"未声明的攻击类型 #"+row["tagId"].I()+"，已保留原生结算。",
          _=>"该路径由原生处理。"}));return;
     }
     if(List(row,"contributions").Any(v=>v["nativeSource"]!=null&&v["included"].Yes()))
       inspect.Children.Add(Para("本次由蓝图提供附加值。两列公式使用同一份输入。原装备的结果请切回原生复算。",Gold));
     inspect.Children.Add(Para("以下为原生值与草稿值。点击步骤定位到节点。"));
     foreach(var (key,label) in Probes){
       var n=Nodes(doc).FirstOrDefault(n=>n["probe"].Str()==key);
       string id=Id(n);
       string unit=book.Catalog["probes"][key].Str();
       string snapshot=row["native"][key] is J native?Show(native.D(),unit):"—";
       string next=p?["values"]?[id] is J v?Show(v.D(),unit):"未求值";
       bool changed=p?["first"]?["field"].Str()==key;
       var b=Btn("",()=>{if(n!=null)Go(id);},changed);
       string detail=snapshot==next?next:snapshot+" → "+next;
       var value=T(detail,changed?Gold:White,12);value.TextAlignment=TextAlignment.Right;
       var parts=Docked(value,left:T(label,Dim,12));parts.Background=Brushes.Transparent;
       b.Content=parts;
       b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
       b.ToolTip=label+"    原生 "+snapshot+"    草稿 "+next;
       inspect.Children.Add(b);
     }
   }else if(tab==2){
     var sources=List(row,"contributions");
     if(sources.Count==0)inspect.Children.Add(Para("没有额外附加值或规则贡献。普通面板数据可从「输入」查看。"));
     for(int i=0;i<sources.Count;i++){
       J c=sources[i];bool known=c["included"].Yes();
       bool used=List(p,"used").Any(t=>t.I()==i);
       string src=c["source"].Str() switch{"shenhe.quill"=>"申鹤 · 冰翎","yunjin.banner"=>"云堇 · 飞云旗阵","native.flat"=>"原生附加值",var k=>k};
       inspect.Children.Add(T(src,Blue,13,true));
       var portName=Find(doc,"ports",c["port"].Str())?["name"].Str()??c["port"].Str();
       Line(portName,Show(c["value"].D(),c["unit"].Str()),Green);
       Line("攻击与目标","队员 "+(c["actor"].I()+1)+" · 目标 "+c["target"].I());
       if(c["bindingId"]!=null){
          int receiver=c["receiver"].I();
          Line("提供者","队员 "+(c["owner"].I()+1));
          Line("接收者",receiver>0?"队员 "+receiver:receiver<0?"目标 "+(-1-receiver):"未记录");
          Line("生效来源",ModifierNodes.Owners.GetValueOrDefault(c["holder"].Str(),"绑定")+" #"+c["bindingId"].I(),Blue);
          if(c["generation"]!=null)Line("来源代际",c["generation"].Str());
          if(c["definition"]!=null)Line("修正定义",c["definition"].Str());
          string when=c["sample"].Str();
          Line("取值时点",(when=="closure"?"闭包":ModSignature.Samples.GetValueOrDefault(when,"未记录"))+
              (c["sampleFrame"]==null?"":" F"+c["sampleFrame"].I()));
          Line("优先级",c["priority"].I().ToString());
          if(!standalone&&w.BoundContribution(row,c) is {} actual)
            inspect.Children.Add(Btn("追溯提供者",()=>w.RevealContribution(actual),true));
       }else if(!known)Line("绑定","旧版未记录");
       if(c["blockedBy"] is J prior)
          inspect.Children.Add(Para($"最后一次 · F{prior["frame"].I()} 第 {prior["hit"].I()} 击 · 目标 {prior["target"].I()}"+(prior["pending"].Yes()?" 已预留":" 已扣除"),Gold));
       if(known&&c["nativeSource"]==null)Line("状态","原生已计入");
       else{
         if(c["nativeSource"]!=null)Line("替代来源",RuleOffer.Builtins.GetValueOrDefault(c["nativeSource"].Str(),"附加值"),Gold);
         Line("草稿",known?"已合入附加值":used?"计入":"未选用");
         Line("挂载",c["mount"].Str());
         Line("来源与槽",c["key"].Str()+(c["serial"]==null?"":" #"+c["serial"].I())+" / "+c["slot"].Str());
       }
       if(c["ticket"]!=null){
          Line("扣次组",c["quota"].Str()+"   #"+c["ticket"].I(),Blue);
          Line("触发条件",RuleOffer.Conditions.GetValueOrDefault(c["gate"].Str(),""));
          Line("处理",c["status"].Str() switch{
            "hit"=>"命中扣次","selected"=>"入选扣次","dealt"=>"实际伤害扣次","exempt"=>"免扣","preview"=>"只读，未扣次",
            "targetGone"=>"目标失效，已释放","expired"=>"实例失效","aborted"=>"求值失败，已释放","empty"=>"次数已用尽","unselected"=>"未入选，已释放",
            "noDamage"=>"无正伤害，已释放","reserved"=>"等待帧末结算",var v=>v});
       }
       if(c["before"]!=null)Line("次数",c["before"].I()+" → "+c["after"].I(),Gold);
       if(c["reason"]!=null)inspect.Children.Add(Para(c["reason"].Str()));
     }
   }else{
     if(Trace?["ruleRun"] is J run){
       Line("规则集",run["id"].Str()+" v"+run["revision"].I());
       Line("引擎",run["engine"].Str());
       Line("批次种子",run["batchSeed"]?.Str()??"随机");
       Line("追踪样本",run["sample"]!=null?"第 1 个 / "+run["iterations"].I():"独立抽取");
     }
     Line("样本种子",row["seed"].Str());Line("命中编号",row["hit"].Str());
     Line("发起 / 快照","F"+row["sourceFrame"].Str()+" / F"+row["snapshotFrame"].Str());
     foreach(var(k,label) in Fields)if(row["inputs"]?[k] is J value)Line(label,Show(value.D(),book.Catalog["fields"][k].Str()));
     inspect.Children.Add(Para("输入取自原生结算。原生已合入的修正不会再计一次。冻结重算不推演后续战斗变化。"));
   }
 }
}
