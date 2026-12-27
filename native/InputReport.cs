namespace Rotation;

partial class MainWin {
 static string InputTitle(J s,string name="整批输入"){
  int samples=s["samples"].I(),complete=s["complete"].I(),lost=s["lostSamples"].I(),interrupted=s["interruptedSamples"].I();
  return $"{name}   完整执行 {complete}/{samples} 次模拟"+(lost>0?$"   目标失效 {lost} 次模拟":"")+(interrupted>0?$"   破韧中断 {interrupted} 次模拟":"");
 }
 static string InputText(J s){
  int lost=s["hold"].I()+s["nearest"].I()+s["skip"].I()+s["pause"].I();
  return $"动作请求 {s["requested"]} 次   已执行 {s["executed"]}   无需重复 {s["noop"]}   被拒绝 {s["rejected"]}   缓冲过期 {s["expired"]}   仍在等待 {s["waiting"]}\n"+
   $"尚未开始 {s["unstarted"]}   时限外预约 {s["later"]}   已施放后破韧中断 {s["interrupted"]}\n"+
   $"目标连续失效 {lost} 次   保持方向 {s["hold"]}   改选最近 {s["nearest"]}   放弃 {s["skip"]}   暂停 {s["pause"]}\n"+
   "完整执行只检查时限内的动作是否已执行或无需重复。命中与目标失效另计。批量遇到暂停时不会自动改选。";
 }
 static Expander InputReport(J s=null,string name="整批输入"){
  var pane=new Expander{Margin=M(4,3),HorizontalContentAlignment=HorizontalAlignment.Stretch};
  UpdateInputReport(pane,s,name);
  return pane;
 }
 static void UpdateInputReport(Expander pane,J s,string name="整批输入"){
  pane.Visibility=s==null?Visibility.Collapsed:Visibility.Visible;
  if(s==null){pane.Header=pane.Content=null;return;}
  bool ok=s["complete"].I()==s["samples"].I()&&s["lostSamples"].I()==0&&s["interruptedSamples"].I()==0;
  pane.Header=Para(InputTitle(s,name),ok?Green:Gold);
  pane.Content=Para(InputText(s),Dim);
 }
}
