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
