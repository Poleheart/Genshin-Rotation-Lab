namespace Rotation;

partial class MainWin {
 sealed partial class InventoryTrials {
  readonly Button coverage;
  sealed record CoverageRow(string Actor,string Part,int Eligible,int Shared,int Tried,int Remaining);
  internal Window CoverageWindow(){
   var st=Report["stats"];var cov=st["coverage"];var cost=st["cost"];
   var view=Dialog(this,"试配范围与充能缺口",Math.Min(770,DesktopBounds.Visible.Width-26),Math.Min(580,DesktopBounds.Visible.Height-32));
   var grid=Table(("队员","Actor",0),("部位","Part",92),("可用","Eligible",83),("多人可选","Shared",93),("已测","Tried",81),("未测","Remaining",81));
   grid.ItemsSource=cov["slots"].AsArray().Select(s=>new CoverageRow(Role(s["role"].Str()),
    EquippedParts[s["slot"].I()],s["eligible"].I(),s["shared"].I(),s["tried"].I(),s["eligible"].I()-s["tried"].I())).ToArray();
   var message=new StringBuilder();
   if(st["shortages"] is Arr shortages){
    foreach(var m in shortages)message.AppendLine(m["text"].Str());
    message.AppendLine("请核对指定装备和预留，或调整参与的部位。增加试算次数无法解决实物不足。");
   }
   foreach(var bound in cov["bounds"].AsArray()){
    var b=bound["role"].Str();var name=Role(b);
    if(bound["er"]!=null)message.AppendLine($"{name}　已测最高充能效率 {F(bound["er"].D(),3)}%　要求 {bound["needEr"]}%　"+
     (bound["erGap"].D()>0?$"仍差 {F(bound["erGap"].D(),3)} 个百分点":"达到该项要求"));
    if(bound["energy"]!=null)message.AppendLine($"{name}　各检查点最低能量的最好结果 {F(bound["energy"].D(),3)}（F{bound["energyFrame"]}）　要求 {bound["needEnergy"]}　"+
     (bound["energyGap"].D()>0?$"仍差 {F(bound["energyGap"].D(),3)} 点":"达到该项要求"));
   }
   if(cov["bounds"].AsArray().Count>0&&cov["kits"].I()>0)
    message.AppendLine("各项取已测、未升级组合中的最好值，可能来自不同组合。完整条件以候选的复算为准。");
   message.Append("同一件装备可以进入多人的候选，但每套方案只能分给一人。表中按队员和部位分别计数，升级同一件不会重复计数。");
   var note=Para(message.ToString());
   var header=Block(Col(T($"已测实物 {cov["tried"]} / {cov["eligible"]}　装备组合 {cov["kits"]}　候选 {st["assessed"]} / {st["budget"]}",White,15,true),
    Para($"本轮计算 {cost["total"]} 场　原轴 {cost["baseline"]}　候选 {cost["variants"]}　额外循环回放 {cost["cycleReplays"]}",Blue),
    Para(st["shortages"]!=null?"当前没有满足实物分配条件的组合。":st["complete"].Yes()?"已遍历所选范围，未通过套装门槛的组合不进入战斗。":"已到搜索上限，仍可能有未试过的组合。",Gold)),PanelBg,11);
   view.Content=Docked(grid,header,Block(Col(new ScrollViewer{Content=note,MaxHeight=Math.Min(view.Height*.32,170),
    VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Row(Btn("返回试配",view.Close))),PanelBg,11));
   return view;
  }
 }
}
