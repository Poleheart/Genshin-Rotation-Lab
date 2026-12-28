namespace Rotation;

partial class MainWin {
 sealed partial class InventoryTrials {
  readonly System.Windows.Controls.Primitives.UniformGrid partLeaders=new(){
   Columns=5,Rows=1,Visibility=Visibility.Collapsed
  };
  void ClearPartLeaders(){
   partLeaders.Children.Clear();partLeaders.Visibility=Visibility.Collapsed;
  }
  void MarkPartLeader(){
   var selected=Selected?["number"]?.I();
   foreach(Button b in partLeaders.Children){
    var match=selected is int id&&b.CommandParameter is int leader&&id==leader;
    b.Background=B(match?"#30577A":Bar);
    b.BorderThickness=new Thickness(0,0,0,match?2:0);
    b.BorderBrush=B(Blue);
   }
  }
  void ShowPartLeaders(J stats,string metric){
   ClearPartLeaders();
   string[] names=["花","羽","沙","杯","冠"];
   foreach(var part in stats["parts"].AsArray()){
    int slot=part["slot"].I(),tried=part["tried"].I(),count=part["available"].I();
    var number=part["best"]?.I();
    var row=number.HasValue?rows.FirstOrDefault(x=>x.Number==number.Value):null;
    bool better=part["delta"].D()>0;
    string verdict=part["locked"].Yes()?"原件禁借":count==0?"无可用":tried==0?"未试":row==null?"未达标":
     better?row.Delta:tried<count?"暂无提升":"保留原件";
    var hint=EquippedParts[slot]+"　已试 "+tried+" / "+count+" 件。";
    if(row!=null)hint+=$"查看已试首选 #{number}，{GoalName(metric)}变化 {row.Delta}。";
    if(tried<count)hint+="还有未试的物品。";
    var button=Btn("",()=>{
     if(row==null||Report==null||running!=null)return;
     list.SelectedItem=row;list.ScrollIntoView(row);
    },false,hint);
    button.Tag="swap-leader-"+slot;button.CommandParameter=number;
    var caption=T(names[slot]+$"  {tried}/{count}",White,12,true);
    var value=T(verdict,row==null?Gold:better?Green:Dim,12);
    caption.TextAlignment=value.TextAlignment=TextAlignment.Center;
    button.Content=Col(caption,value);
    button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    button.Padding=M(1,2);button.IsEnabled=row!=null;
    System.Windows.Controls.ToolTipService.SetShowOnDisabled(button,true);
    partLeaders.Children.Add(button);
   }
   partLeaders.Visibility=Visibility.Visible;MarkPartLeader();
  }
 }
}
