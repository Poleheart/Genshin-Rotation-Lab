namespace Rotation;

partial class MainWin {
 static Window MeasurementWindow(Window owner,FieldScene scene,FieldAttack a,Action<FieldTest> focus,FieldTest first=null){
  var d=Dialog(owner,"二维战场   /   逐目标判定",1040,488);
  var rows=a.Tests.Select(t=>{
   var m=scene.Measure(a,t);
   return new{Test=t,Measure=m,Name=scene.Caption(t.Id,m.F),Frame=m.F,State=t.Label,
    Distance=m.DistanceText,Dir=m.Direction,Radius=m.Radius,
    Order=m.Tested+(m.Order is int k?" → "+k:" → —"),
    Lock=(m.Primary==t.Key?"主目标 ":"")+(m.Locked?"锁定":""),
    Window=m.From!=null?$"F{m.From} – {m.Until}":"—"};
  }).ToArray();
  var grid=Table(("目标","Name",120),("采样帧","Frame",70),("结论","State",112),("中心距与边缘距离","Distance",202),
   ("夹角","Dir",85),("半径 m","Radius",72),("候选 → 选中","Order",106),("目标状态","Lock",100),("判定窗口","Window",130));
  grid.ItemsSource=rows;
  var detail=T("",White,13);detail.Margin=M(12,8);detail.TextWrapping=TextWrapping.Wrap;
  var caption=T($"F{a.F}    {scene.Publisher(a)}   ·   {a.Name}    /   {a.Outcome}",a.Color,15,true);
  caption.Margin=M(12,10);
  var show=Btn("定位目标",Jump,true);
  void Jump(){
   var row=rows.FirstOrDefault(x=>x==grid.SelectedItem);
   if(row!=null){d.Close();focus(row.Test);}
  }
  grid.SelectionChanged+=(_,_)=>{
   var row=rows.FirstOrDefault(x=>x==grid.SelectedItem);show.IsEnabled=row!=null;
   detail.Text=row==null?"":row.Name+"    "+row.Measure.Explain();
  };
  grid.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject el&&ItemsControl.ContainerFromElement(grid,el) is DataGridRow)Jump();};
  grid.SelectedItem=rows.FirstOrDefault(x=>x.Test==first)??rows.FirstOrDefault();
  var footer=Docked(detail,right:Row(show,Btn("关闭",d.Close)));footer.MinHeight=98;
  var note=T("中心距从记录的起点量到目标中心，边缘距离再扣除受击半径。夹角以采样朝向为准。",Dim,12);
  note.Margin=M(12,6);note.TextWrapping=TextWrapping.Wrap;
  var bottom=Scroll(Col(note,footer));bottom.MaxHeight=172;
  d.Content=Docked(grid,Col(caption),Block(bottom,"#20262E"));
  return d;
 }
}
