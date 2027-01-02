namespace Rotation;

sealed partial class LunarisDesk {
 readonly CurvePlot plot=new();
 readonly ComboBox chartWho=Pick([],w:123);
 readonly TextBlock chartValue=T("",White,12);
 CheckBox align;
 J chartData;
 FrameworkElement ComparisonPage(){
   align=Check("对齐首击",true,_=>DrawChart());
   align.ToolTip="仅平移曲线以比较两边的第一次命中。不会改动动作、战斗时长或总伤。";
   chartWho.SelectionChanged+=(_,_)=>DrawChart();
   party.MaxHeight=184;
   var controls=Wrap(T("累计伤害",White,13,true),chartWho,T("━ 原记录",Blue,12),T("━ 本地样本",Green,12),align,Btn("全览",plot.Fit),Btn("定位原始逐击",JumpToHit),chartValue);
   return Docked(plot,Col(party,Block(controls,Bar,3)),Para("表中本地 DPS 是多次模拟均值。曲线和命中数取第一个样本。点按曲线读取累计值，滚轮缩放，右键拖动平移。"));
 }
 void DrawChart(){
   if(chartWho.SelectedIndex<0||record==null)return;
   var who=chartWho.SelectedIndex-1;
   var source=record["hits"].AsArray();
   var sample=chartData?["sample"] as Arr;
   var selected=who<0?null:report["roles"][who];
   var member=selected?["slot"].I()??-2;
   if(member>=0&&chartData?["names"] is Arr actual){
      var matches=Enumerable.Range(0,actual.Count).Where(i=>actual[i].Str()==selected["name"].Str()).ToArray();
      member=matches.Length==1?matches[0]:-1;
   }
   align.IsEnabled=sample?.Count>0&&source.Count>0;
   int At(J h)=>(int)Math.Round(60*h[0].D());
   int shift=align.IsEnabled&&align.IsChecked==true?At(source[0])-sample[0][0].I():0;
   int end=Math.Max(1,Math.Max((int)Math.Ceiling(60*report["elapsed"].D()),(int)Math.Ceiling(60*(chartData?["seconds"].D()??0))+shift));
   end=Math.Max(end,source.Count==0?0:At(source[^1]));
   if(sample?.Count>0)end=Math.Max(end,sample[^1][0].I()+shift);
   double scale=report["totalDamage"].D()>=100000?10000:1;
   double[] a=new double[end+1],b=new double[end+1];
   foreach(var h in source)if(who<0||h[1].I()==selected["avatarId"].I())a[Math.Clamp(At(h),0,end)]+=h[2].D()/scale;
   if(sample!=null)foreach(var h in sample)if(who<0||h[1].I()==member)b[Math.Clamp(h[0].I()+shift,0,end)]+=h[2].D()/scale;
   for(int i=1;i<=end;i++){a[i]+=a[i-1];b[i]+=b[i-1];}
   CurveLine Line(string name,string color,double[] values){
     var item=new CurveItem{Id=name,Name=name,Caption=name,Unit=scale==1?"伤害":"万",Kind="time"};
     return new CurveLine(null,item,new CurvePin(name,name,color),values,false);
   }
   var lines=new List<CurveLine>{Line("原始逐击",Blue,a)};
   if(sample!=null&&member!=-1)lines.Add(Line("本地 · 样本 1",Green,b));
   plot.Seek=f=>{
      f=Math.Clamp(f,0,end);
      plot.PointAt(f);
      chartValue.Text=$"{f/60d:0.00} 秒　原 {a[f]*scale:N0}"+(lines.Count<2?"":$"　本地 {b[f]*scale:N0}　差 {(b[f]-a[f])*scale:+#,##0;-#,##0;0}");
   };
   plot.Bind(lines,end,true);plot.Seek(end);
 }
 void JumpToHit(){
   var who=chartWho.SelectedIndex-1;
   var rows=record?["hits"] as Arr;
   if(rows==null||rows.Count==0)return;
   int index=-1;
   double best=double.MaxValue;
   for(int i=0;i<rows.Count;i++){
     if(who>=0&&rows[i][1].I()!=report["roles"][who]["avatarId"].I())continue;
     double distance=Math.Abs(60*rows[i][0].D()-plot.Current);
     if(distance<best){best=distance;index=i;}
   }
   if(index<0)return;
   find.Clear();tabs.SelectedIndex=4;hits.SelectedItem=details[index];hits.ScrollIntoView(details[index]);
 }
}
