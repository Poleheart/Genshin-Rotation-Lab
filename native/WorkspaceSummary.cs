namespace Rotation;

// Keep the document and sample in view. Member contributions form one group:
// the same breakdown, benchmark and rule state are available at any width.
partial class MainWin {
 DockPanel metricsBar;
 Button resultDetails;
 readonly List<FrameworkElement> metricGroups=[];
 TextBlock metricLabel;
 Border BuildMetricStrip(){
   resultDetails=GlyphTool("\uE712",ShowMetricDetails,"sample.details","查看完整结果、各角色占比与对比基准");
   resultDetails.IsEnabled=false;
   metrics.VerticalAlignment=VerticalAlignment.Center;
   metrics.ClipToBounds=true;
   var left=Row(planMenu,ToolRule(6));
   var right=Row(sampleState,resultDetails);
   metricsBar=Docked(metrics,left:left,right:right);
   metricsBar.Background=Brushes.Transparent;
   metricsBar.Margin=M(6,0);metricsBar.MinHeight=34;
   metricsBar.SizeChanged+=(_,e)=>{if(e.WidthChanged)ReflowMetrics();};
   var strip=Block(metricsBar,Back);
   strip.BorderThickness=new Thickness(0,0,0,1);strip.BorderBrush=B(Line);
   return strip;
 }
 static double NaturalWidth(FrameworkElement element){
   element.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   return element.DesiredSize.Width;
 }
 void ReflowMetrics(){
   if(metricsBar==null||metricsBar.ActualWidth<=0)return;
   double width=metricsBar.ActualWidth,units=UiUnits(width);
   planName.MaxWidth=Math.Clamp(width*.131,56,240);
   Display(sampleState,units>=540);
   if(metricGroups.Count==0)return;
   metricLabel.Text=units>=880?"平均每秒伤害":"DPS";
   double remaining=width-NaturalWidth(planMenu)-NaturalWidth(sampleState)-NaturalWidth(resultDetails)-23;
   // Keep each label with its value. Never leave just one team member visible.
   for(int i=0;i<metricGroups.Count;i++){
     var group=metricGroups[i];Display(group,true);
     double need=NaturalWidth(group);
     if(i==0||need<=remaining)remaining-=need;
     else Display(group,false);
   }
 }
 void ChangeBenchmark()=>RecordBaseline(baselineSample!=null);
 string BenchmarkText()=>baselineSample==null?"锁定基准":"取消基准";
 // Keep sample time separate from the distribution of completed runs.
 // In particular a capped total divided by the requested duration is still DPS.
 static string VictoryLabel(J data){
   var batch=data?["enemyBatch"];
   if(batch?["samples"].I()>1)return $"击破 {batch["defeats"]}/{batch["samples"]}"+
    (batch["median"]==null?"":$"  ·  中位 {batch["median"].D()/60:0.00} 秒");
   if(data?["enemyDefeat"] is {} end)return $"样本击破 {end["seconds"].D():0.00} 秒";
   return batch!=null?"未击破":"";
 }
 static string VictoryNotes(J data){
   var lines=new List<string>();
   if(data?["enemyDefeat"] is {} end)
    lines.Add($"回放样本在 F{end["frame"]}（{end["seconds"].D():0.000} 秒）击破。之后仍保留排轴，已击破的目标不再承伤。");
   else if(data?["enemyBatch"]!=null)lines.Add("本条回放样本结束时仍有存活目标。");
   if(data?["enemyBatch"] is {} b){
     lines.Add($"击破 {b["defeats"]} / {b["samples"]} 次（{b["defeats"].D()/Math.Max(1,b["samples"].D()):0.##%}）。");
     if(b["median"]!=null)lines.Add($"仅统计击破样本　中位 {b["median"].D()/60:0.00} 秒　平均 {b["mean"].D()/60:0.00} 秒　最快 {b["fastest"].D()/60:0.00} 秒　最慢 {b["slowest"].D()/60:0.00} 秒");
   }
   if(lines.Count>0)lines.Add($"每秒伤害按完整的 {data["seconds"]} 秒计算。");
   return string.Join("\n",lines);
 }
 void Metrics(){
   metrics.Children.Clear();metricGroups.Clear();
   resultDetails.IsEnabled=result!=null;
   if(result==null){ReflowMetrics();return;}
   void Add(FrameworkElement group){metrics.Children.Add(group);metricGroups.Add(group);}
   double d=result["dps"].D();
   metricLabel=T("平均每秒伤害",Dim,12);
   var amount=T(PreferenceTables.Damage(d),Green,18,true);
   amount.Margin=new Thickness(3,0,11,0);
   Add(Row(metricLabel,amount));
   if(actual?["rules"] is J binding&&binding["mode"].Str()!="native"){
     var badge=T(binding["mode"].Str()=="compare"?"规则 · 只读对照":"规则 · 局部启用",binding["mode"].Str()=="compare"?Blue:Gold,12,true);
     badge.ToolTip=TitleOf(binding)+"   /   Shift + R 打开战斗规则";Add(badge);
   }
   if(recording!=null)Add(FlatTool($"调试 · 样本 {recording.Sample}",()=>OpenDebug(),"sample.debug",recording.Identity));
   Add(Row(T(result["iterations"].I()>1?"平均总伤害":"总伤害",Dim,12),T(PreferenceTables.Damage(result["total"].D()),White,13,true),T(result["seconds"].Str()+" 秒",Dim,12)));
   if(VictoryLabel(result) is {Length:>0} label){
     var mark=T(label,result["enemyDefeat"]==null?Gold:Green,12,true);
     mark.ToolTip=VictoryNotes(result);
     if(result["enemyDefeat"] is {} end){
       mark.Cursor=Cursors.Hand;
       mark.ToolTip+="\n单击跳转到本条回放的击破帧。";
       mark.MouseLeftButtonDown+=(_,e)=>{Seek(end["frame"].I());e.Handled=true;};
     }
     Add(mark);
   }
   if(baseline>0)Add(T("对比 "+(d/baseline-1).ToString("+0.0%;-0.0%;0%"),Gold));
   var members=Row(ToolRule(9));
   for(int j=0;j<chart.Names.Length;j++){
     double v=result["teams"][j].D();
     var member=T(chart.Names[j]+"  "+PreferenceTables.Percent(v*100/Math.Max(1,d)),chart.Colors[j],12,true);
     member.Margin=M(7,1);member.ToolTip=chart.Names[j]+"  ·  平均每秒伤害 "+PreferenceTables.Damage(v);
     members.Children.Add(member);
   }
   Add(members);
   var pin=FlatTool(BenchmarkText(),()=>ChangeBenchmark(),"sample.baseline","同时记录平均秒伤与逐击。可在「排轴对照」中检查每项变化。");
   pin.Foreground=B(baselineSample!=null?Gold:Dim);
   Add(Row(ToolRule(),pin));
   ReflowMetrics();
 }
 void ShowMetricDetails(){
   if(result==null)return;
   double d=result["dps"].D();
   var panel=Col(T(sampleState.Text,White,13,true));
   panel.Width=Math.Clamp(336*PreferenceTheme.FontRatio,296,438);
   void Add(string title,string value,string accent=White)=>panel.Children.Add(Docked(T(title,Dim),right:T(value,accent,13,true)));
   Add("平均每秒伤害",PreferenceTables.Damage(d),Green);
   Add(result["iterations"].I()>1?"平均总伤害":"总伤害",PreferenceTables.Damage(result["total"].D()));
   Add("模拟时长",result["seconds"].Str()+" 秒");
   if(result["enemyBatch"] is {} stats){
    Add("完成击破",$"{stats["defeats"]} / {stats["samples"]} 次",Green);
    if(stats["median"]!=null){
     Add("击破中位 / 平均",$"{stats["median"].D()/60:0.00} / {stats["mean"].D()/60:0.00} 秒");
     Add("最快 / 最慢",$"{stats["fastest"].D()/60:0.00} / {stats["slowest"].D()/60:0.00} 秒");
    }
    panel.Children.Add(Para("时间只统计击破样本。每秒伤害按完整模拟时长计算。",Dim));
   }
   if(result["enemyDefeat"] is {} end)
     panel.Children.Add(FlatTool($"定位样本击破 · {end["seconds"].D():0.00} 秒  F{end["frame"]}",()=>{HideWorkspacePopup();Seek(end["frame"].I());},"sample.defeat"));
   else if(result["enemyBatch"]!=null)Add("回放样本","未击破",Gold);
   if(actual?["rules"] is J binding&&binding["mode"].Str()!="native")Add("战斗规则",TitleOf(binding),Gold);
   panel.Children.Add(MenuSeparator());
   for(int j=0;j<chart.Names.Length;j++){
     double value=result["teams"][j].D();
     Add(chart.Names[j],PreferenceTables.Damage(value)+"   /   "+PreferenceTables.Percent(value*100/Math.Max(1,d)),chart.Colors[j]);
   }
   panel.Children.Add(MenuSeparator());
   if(baseline>0)Add("与基准对比",(d/baseline-1).ToString("+0.0%;-0.0%;0%"),Gold);
   panel.Children.Add(FlatTool(BenchmarkText(),()=>{HideWorkspacePopup();ChangeBenchmark();},"sample.compare"));
   panel.Children.Add(FlatTool("打开排轴对照",()=>{HideWorkspacePopup();ActivateWorkspace("comparison");},"sample.difference"));
   if(recording!=null)panel.Children.Add(FlatTool("打开逐帧调试",()=>{HideWorkspacePopup();OpenDebug();},"sample.debug"));
   ShowWorkspacePopup(Folded?footerSample:resultDetails,ScrollCommands(panel));
 }
}
