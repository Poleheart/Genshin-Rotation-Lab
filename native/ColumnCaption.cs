namespace Rotation;

// Keep the column header itself intact for sort menus, accessibility,
// column selection and exports. Only the displayed caption is adaptive.
public sealed class ColumnCaption:TextBlock {
  DataGridColumnHeader host;
  string full="";
  double required,measured;
  public ColumnCaption(){
    VerticalAlignment=VerticalAlignment.Center;
    TextTrimming=TextTrimming.CharacterEllipsis;
    DataContextChanged+=(_,e)=>{full=e.NewValue as string??"";measured=0;Refresh();};
    Loaded+=(_,_)=>{
      for(DependencyObject p=this;p!=null;p=VisualTreeHelper.GetParent(p)){
        if(p is not DataGridColumnHeader header)continue;
        host=header;host.SizeChanged-=Resize;host.SizeChanged+=Resize;break;
      }
      Refresh();
    };
    Unloaded+=(_,_)=>{if(host!=null)host.SizeChanged-=Resize;host=null;};
  }
  void Resize(object sender,SizeChangedEventArgs e)=>Refresh();
  void Refresh(){
    if(measured!=FontSize){
      var label=new TextBlock{Text=full,FontSize=FontSize,FontFamily=FontFamily,FontWeight=FontWeight};
      label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
      required=Math.Ceiling(label.DesiredSize.Width)+1;measured=FontSize;
    }
    double width=host==null?double.PositiveInfinity:host.ActualWidth-host.Padding.Left-host.Padding.Right-1;
    string name=full.Length<=1||width>=required?full:full switch{
      "次数 / 帧"=>"次","队员" or "角色" or "触发者"=>"人","元素"=>"元","目标"=>"目",
      "每秒伤害" when width>=27=>"DPS","每秒伤害"=>"秒","伤害来源"=>"源","平均命中"=>"均",
      "暴击"=>"暴","动作判定"=>"判","结算记录"=>"记","剩余能量"=>"能","上次变化"=>"变",
      "当前生命 / 上限" or "生命值"=>"血","序号"=>"序","区域"=>"区","来源"=>"源",
      _=>StringInfo.GetNextTextElement(full)
    };
    if(Text!=name)Text=name;
    ToolTip=full;
    System.Windows.Automation.AutomationProperties.SetName(this,full);
  }
}
