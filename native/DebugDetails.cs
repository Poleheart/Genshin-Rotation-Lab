namespace Rotation;
partial class MainWin {
 sealed partial class DebugPane{
   void Add(params UIElement[] lines){foreach(var x in lines)page.Children.Add(x);}
   void Heading(string caption){
     var title=T(caption,Blue,13,true);title.Margin=M(5,8);Add(title);
   }
   void Fact(string name,string value,string color=White){
     if(string.IsNullOrEmpty(value))return;
     var t=Para(value,color);t.ToolTip=value;
     Add(Labelled(name,t,92));
   }
   Button Ref(TraceRow row,string label=null){
     var btn=Btn(label??$"#{row.Seq}   F{row.Frame}   {row.Operation} · {row.Desc}   {row.Result}",()=>w.GoTrace(row),false,row.Detail);
     btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.Padding=M(7,4);
     if(btn.Content is string text)btn.Content=T(text,row==RowNow?Green:White,12);
     return btn;
   }
   void Link(WrapPanel bar,string title,int seq){
     if(seq==0||seq==RowNow?.Seq)return;
     if(Run.BySeq.TryGetValue(seq,out var row))bar.Children.Add(Ref(row,title+" #"+seq));
     else bar.Children.Add(T(title+" #"+seq+" 未采集",Dim,11));
   }
   void RenderDetails(){
     for(int i=0;i<tabs.Count;i++)tabs[i].Background=B(i==tabIndex?"#365B83":Bar);
     page.Children.Clear();page.Margin=M(6,5);infoScroll.ScrollToTop();
     if(tabIndex==1&&RowNow!=null){SourceView(RowNow);return;}
     inspect.Child=infoScroll;
     if(tabIndex==3){PointView();return;}
     if(RowNow==null){
       Add(T("F"+Frame+"   ·   "+Run.Absent(Frame),Gold,15,true),Para("本帧没有符合采集条件的指令。可以单步前进到下一条，或调整采集设置。"),
         Wrap(Btn("单步",()=>w.TraceStep("step")),w.archive==null?Btn("设置",CaptureDialog):Btn("返回保存位置",()=>w.GoTrace(Run.BySeq.GetValueOrDefault(w.archive.Seq),at:w.archive.Frame))));
       return;
     }
     if(tabIndex==2){HitView(RowNow);return;}
     InstructionView(RowNow);
   }
   void FrameDetails(){
     if(w.result?["frames"].At(Frame)==null){w.GoTrace(RowNow,"记录中没有这帧的面板数据");return;}
     var dialog=Dialog(w,"逐帧数据    F"+Frame,920,650);
     var content=new Border();w.DrawFrame(content,true);
     dialog.Content=Docked(Scroll(content),bottom:Btn("关闭",dialog.Close));
     dialog.ShowDialog();
   }
   void NavigateFrame(TraceRow row){
     var rows=Run.At(row.Frame).ToArray();
     var evt=rows.GroupBy(r=>r.Event).Select(g=>g.First()).ToArray();
     var targets=rows.Where(r=>r.Hit>0).GroupBy(r=>r.Hit).Select(g=>g.First()).ToArray();
     var bar=Wrap(T("事件",Dim,12),Pick(evt.Select(x=>$"#{x.Event}  {x.Desc}"),Array.FindIndex(evt,x=>x.Event==row.Event),i=>w.GoTrace(evt[i]),162));
     if(targets.Length>0){
       bar.Children.Add(T("命中",Dim,12));
       bar.Children.Add(Pick(targets.Select(x=>$"第 {x.Hit} 击 · 目标 {x.Target}"),Array.FindIndex(targets,x=>x.Hit==row.Hit),i=>w.GoTrace(targets[i]),145));
     }
     Add(bar);
   }
   void InstructionView(TraceRow row){
     Add(Block(Col(T($"F{row.Frame}    #{row.Seq}   {row.Operation}   ·   {row.Desc}",White,15,true),
       Para(row.Who+(row.Target!=null?"   →   目标 "+row.Target:"")+"     "+row.Result,Green),
       Wrap(Btn("源节点与事件块",()=>Show(1),true),Btn("条件断点…",()=>EditPoint(null)),Btn("看同帧",()=>Scope(1)),Btn("因果链",()=>Scope(4)),Btn("来源与去向",()=>Scope(13),false,"按广播、命中、创建实例和扣次凭据串起关联记录"))),Back,5));
     NavigateFrame(row);
     if(row.BindingId>0||row.Kind is "offer" or "reserve" or "selected" or "settle")BindingView(row);
     if(row.Healing!=null)HealView(row);
     if(row.HitFrame.HasValue)Fact("命中与结算",$"命中 F{row.HitFrame}   ·   当前处理 F{row.Frame}",Gold);
     if(row.Note!=""&&row.Note!=row.Result)Add(Para(row.Note,Gold));
     if(row.Kind=="consume"&&Run.BySeq.GetValueOrDefault(row.Event) is {Node:"dew.pick"} decision)Add(Para(decision.Note,Blue));
     var references=Wrap();
     Link(references,"所属事件",row.Event);
     Link(references,"父事件",row.Parent);
     if(row.Cause!=row.Event&&row.Cause!=row.Parent)Link(references,row.Strike>0?"发射来源":row.Kind=="object"&&row.State=="blocked"?"互斥来源":row.ObjectRecord?"创建来源":"写入来源",row.Cause);
     if(row.HitIndex>=0)references.Children.Add(Btn("逐击表 #"+(row.HitIndex+1),()=>w.ShowRecordedLog(row.HitIndex,true)));
     if(references.Children.Count!=0)Add(references);
     if(row.Before!=null&&row.After!=null){
       Fact("修改前后",row.DisplayState(row.Before)+"   →   "+row.DisplayState(row.After),Green);
       if(row.Unit=="tenth")Fact("内部计数",TraceRow.Num(row.Before)+"   →   "+TraceRow.Num(row.After)+"   ·   10 计数为 1 点",Dim);
     }
     if(row.Value!=null)Fact(row.ValueTitle,row.Display(row.Value)+(row.Unit=="tenth"?"   ·   存储值 "+TraceRow.Num(row.Value):""));
     if(row.Reference!=null)Fact(row.Kind=="dealt"?"结算前":row.Native!=null?"原生值":"端口默认值",row.Left+"    差值 "+row.Delta,row.Diverges?Gold:Dim);
     if(row.Strike>0)Fact("攻击编号","#"+row.Strike+(row.Contact>0?"   ·   命中 #"+row.Contact:"")+(row.ParentHit>0?"   ·   父命中 #"+row.ParentHit:""),Blue);
     if(row.State!="")Fact("状态",row.Kind is "object" or "attack"?row.Operation:TraceRow.Label(row.State));
     if(row.Cast!="")Fact("施放",row.Cast+(row.Local is int f?"   ·   局部 F"+f:""));
     else if(row.Local!=null)Fact("局部帧","F"+row.Local);
     if(row.Source!=null)Fact("来源",row.Source.Label,Blue);
     if(row.NodeId!="")Fact("节点",row.NodeId+(row.Socket!=""?"   ·   "+row.Socket:""));
     if(row.Call!=""||row.GroupId!="")Fact("节点组",string.Join("    ",new[]{row.GroupId,row.Call}.Where(x=>x!="")));
     if(row.EventBlock!="")Fact("事件块",Run.BlockName(row)+(row.Track==""?"":"    "+row.Track));
     if(row.ObjectRecord){
       if(row.Provider!="")Fact(row.Ticket>0?"效果组":"互斥组",row.Provider);
       if(row.Recipient!=null)Fact("受益队员",Run.Who(row.Recipient.Value),Green);
       if(row.Instance>0)Fact(row.State=="blocked"?"占用方":"归属队员",Run.Who(row.Owner??row.Actor)+"    ·    实例 "+row.Instance,Blue);
       if(row.Slot!="")Fact("对象槽",row.Slot);
       if(row.Mount!="")Fact("对象路径",row.Mount);
     }
     else if(row.Mount!="")Fact("挂载",row.Mount+(row.Instance>0?"    ·    实例 "+row.Instance:"")+(row.Owner!=null?"    ·    "+Run.Who(row.Owner.Value):""));
     if(!row.ObjectRecord&&row.Slot!="")Fact("效果槽位",row.Slot+(row.Key!=""?"    ·    "+(row.BindingId>0?row.Key:TraceRow.Label(row.Key)):""));
     if(row.Signal>0)Fact("广播编号","#"+row.Signal);
     if(row.Ticket>0)Fact(row.ObjectRecord?"领域授予":"按次凭据","#"+row.Ticket+"    "+row.Quota);
     if(row.Path!="")Fact("指令路径",row.Path);
     if(row.Source?.Document==null&&row.Source!=null)Add(Para(row.Source.Reason,Gold));
     if(row.Kind=="store"||row.Kind=="access"||row.Kind=="capture"||row.Kind=="grant"||row.Kind=="effect"){
       var related=Run.Rows.Where(x=>x.Seq<row.Seq&&x.Actor==row.Actor&&x.Asset==row.Asset&&x.Mount==row.Mount&&x.Instance==row.Instance&&
         (x.Slot==""||row.Slot==""||x.Slot==row.Slot)&&x.Kind is "store" or "capture" or "grant").TakeLast(3).ToArray();
       if(related.Length!=0){Heading("实例写入");foreach(var x in related)Add(Ref(x));}
     }
     if(row.Kind=="object"&&row.State=="factor"){
       Heading("实际参与结算的授予");
       for(int i=0;i<row.Inputs.Length;i++){
         if(i<row.Grants.Length&&Run.BySeq.TryGetValue(row.Grants[i],out var src))Add(Ref(src));
         else Add(Para(row.Inputs[i],Blue));
       }
     }else if(row.Inputs.Length>0){
       Heading("实际读取的输入");
       foreach(var operand in row.Inputs){
         var input=Run.Hits[row.Hit].LastOrDefault(r=>r.Asset=="rule"&&r.Path==operand&&r.Seq<row.Seq);
         if(input!=null)Add(Ref(input));else Add(Para(operand+"   "+Run.Absent(row.Frame)));
       }
     }
     var logs=Run.LogsFor(row).Distinct().ToList();
     if(logs.Count>0){
       Heading("战斗日志");
       foreach(int i in logs.Take(5)){
         var ev=Run.LogAt(i);if(ev==null)continue;
         var btn=Btn("",()=>w.ShowRecordedLog(i,false),false,ev.Details);
         btn.Content=T($"#{i+1}  {ev.Kind} · {ev.Desc}",White,12);btn.HorizontalContentAlignment=HorizontalAlignment.Left;Add(btn);
       }
     }
     var same=Run.At(row.Frame).Where(x=>x.Mutation||x.Kind is "decision" or "timeline" or "branch").ToArray();
     if(same.Length>0){
       Heading($"同帧判定与写入    {same.Length} 条");
       foreach(var x in same.Take(24))Add(Ref(x));
       if(same.Length>24)Add(Btn("查看本帧全部指令",()=>Scope(1)));
     }
   }
   void Comparison(TraceRow prior,TraceRow now,string status){
     var card=Block(Col(T(status,Gold,13,true),Para("对照    "+(prior?.Detail??"该侧已结束")),Para("当前    "+(now?.Detail??"该侧已结束"),White)),Back,6);
     page.Children.Insert(0,card);
   }
   void HitView(TraceRow row){
     NavigateFrame(row);
     if(row.Hit==0){
       Add(Para("选中本帧的一次命中，或跳到前后命中。"),Wrap(Btn("上次命中",()=>w.TraceStep("hit",-1)),Btn("下次命中",()=>w.TraceStep("hit"))));
       return;
     }
     var all=Run.Hits[row.Hit].ToList();var h=Run.HitAt(row.HitIndex);
     var summary=all.FirstOrDefault(x=>x.Kind=="result");
     Add(Block(Col(T($"第 {row.Hit} 击   ·   目标 {row.Target}   {h?.Skill??row.Desc}",White,15,true),
       Para($"{row.Who}    {h?.Element}    {(h==null?"未采集":h.Damage.ToString("N2"))}    {h?.Reaction}",Green)),Back,6));
     var matched=all.FirstOrDefault(x=>x.Kind=="hit");var paid=all.FirstOrDefault(x=>x.Kind=="dealt");
     if(matched!=null||paid!=null){
       var time=Wrap();if(matched!=null)time.Children.Add(Ref(matched,"命中   F"+matched.Frame));
        else if(paid?.HitFrame!=null)time.Children.Add(T("命中 F"+paid.HitFrame+" · 未采集",Dim,12));
       if(paid!=null)time.Children.Add(Ref(paid,"伤害结算   F"+paid.Frame));
       if(paid?.HitFrame!=null)time.Children.Add(T("优化器按结算帧统计",Gold,12));
       Add(time);
     }
     var bar=Wrap(Btn("上次命中",()=>w.TraceStep("hit",-1)),Btn("下次命中",()=>w.TraceStep("hit")),Btn("本击指令",()=>Scope(3)),Btn("来源与去向",()=>Scope(13)));
     if(row.HitIndex>=0)bar.Children.Add(Btn("逐击表",()=>w.ShowRecordedLog(row.HitIndex,true)));
     Add(bar);
     if(summary!=null){
       var first=Run.FirstDifference(row.Hit);
       if(first!=null)Add(Ref(first,"定位差异   #"+first.Seq+"   "+first.Desc+"   "+first.Left+" → "+first.Right));
       else Add(Para("已采集的原生检查点与蓝图一致。",Green));
     }else Add(Para(Run.Full(row.Frame)?"这次命中没有进入已启用的直伤对照公式。":"本次采集未包含完整的公式结果。",Gold));
     var native=all.Where(x=>x.Kind=="modifier"&&x.State is "sample" or "filtered").ToArray();
     if(native.Length>0){
        Heading("原生输入 · 采样及筛选");
        foreach(var x in native)Add(Ref(x));
     }
     var contributions=all.Where(x=>x.Kind is "offer" or "reserve" or "settle" or "skip" or "selected").ToList();
     if(contributions.Count>0){
       Heading("附加值与乘区    ·    点击追溯来源");
       foreach(var x in contributions){
         var description=Wrap(T(x.Operation,Blue,12,true),T(x.Provider==""?x.Desc:x.Provider,White,12),T(x.PortTitle+"   "+x.Display(x.Value),Green,12,true));
         if(x.Before!=null)description.Children.Add(T("次数 "+TraceRow.Num(x.Before)+" → "+TraceRow.Num(x.After),Gold,12));
         if(x.State!="")description.Children.Add(T(TraceRow.Label(x.State),Gold,12));
         var btn=Btn("",()=>{w.GoTrace(x);Show(0);},false,x.Detail);
         btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Padding=M(2,1);btn.Content=description;Add(btn);
         if(x.BindingId>0&&x.Kind=="offer")Add(Para(x.BindingTitle+"  ·  "+x.SampleTitle,Dim));
         if(x.BlockedBy!=null)Add(Para(x.BlockedBy.Label,Gold));
         if(x.Note!=""&&x.Kind is "offer" or "reserve" or "skip")Add(Para(x.Note));
       }
     }
     var rows=all.Where(x=>x.Asset=="rule"&&(x.Reference!=null||x.Kind is "port" or "input" or "result")).OrderByDescending(x=>x.Kind=="result").ToList();
     if(rows.Count>0){
       Heading("原生与蓝图    ·    点击查看输入");
       var matrix=Table(("节点","Desc",0),("原生 / 默认","Left",104),("蓝图","Right",104),("差值","Delta",95));
       matrix.Height=Math.Min(530,rows.Count*28+48);matrix.ItemsSource=rows;
       matrix.SelectionChanged+=(_,_)=>{if(matrix.SelectedItem is TraceRow x){w.GoTrace(x);Show(0);}};
       matrix.LoadingRow+=(_,e)=>{var x=(TraceRow)e.Row.Item;e.Row.ToolTip=x.Baseline!=null?"端口默认值，与原生检查点分开记录":x.Detail;if(x.Diverges)e.Row.Foreground=B(Gold);else e.Row.ClearValue(ForegroundProperty);};
       Add(matrix,Para("公式端口左列为未接入效果时的默认值。其余有对照的行显示同一次命中的原生值。横线表示没有可比值。"));
     }
   }
 }
}
